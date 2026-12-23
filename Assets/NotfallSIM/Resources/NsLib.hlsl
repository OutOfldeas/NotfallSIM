// Gemeinsame Bausteine der NotfallSIM-Shader (Haut, Gewebe, Blut): Rauschen, Oberflächengradient, Blutoptik, Beleuchtung.
// Einbinden nach Core.hlsl und Lighting.hlsl. Alle Farben hier sind lineare Reflexionsgrade (kein sRGB).
// Eigene Namen mit „ns“: gleichnamige Funktionen der Core-Bibliothek ergeben sonst einen Shaderfehler (pink).
#ifndef NOTFALLSIM_LIB_INCLUDED
#define NOTFALLSIM_LIB_INCLUDED

// Sichtbare Größe der Leuchten (Tangens des halben Öffnungswinkels): OP-Leuchte 0,3 m Radius in 1,25 m ≈ 0,24, Deckenfeld ≈ 0,14.
// 0 = Punktlicht. Gesetzt von TraumaRoom; ohne Wert verhält sich alles wie bisher.
float _NsLightSize;

#include "NsLib0.hlsl"

// ---------------------------------------------------------------- Normale aus einer Höhe in Ruhekoordinaten
// Mikkelsen 2010: Oberflächengradient aus Bildschirmableitungen. Der Höhengradient wird im Ruheraum gerechnet und über die
// Ableitungen der Ruhelage übertragen — richtig bei jeder Pose, ohne Objektmatrix.

struct NsFrame { float3 r1, r2, dRx, dRy; float inv, px; };

NsFrame nsFrame(float3 posWS, float3 n, float3 rest)
{
    NsFrame f; float3 dx = ddx(posWS), dy = ddy(posWS);
    f.r1 = cross(dy, n); f.r2 = cross(n, dx); float det = dot(dx, f.r1); f.inv = abs(det) > 1e-14 ? 1 / det : 0;
    f.dRx = ddx(rest); f.dRy = ddy(rest); f.px = max(length(f.dRx), length(f.dRy));     // Pixelgröße in Ruhekoordinaten (m)
    return f;
}
float3 nsGrad(NsFrame f, float3 gRest) { return (dot(gRest, f.dRx) * f.r1 + dot(gRest, f.dRy) * f.r2) * f.inv; }
float3 nsGradH(NsFrame f, float h) { return (ddx(h) * f.r1 + ddy(h) * f.r2) * f.inv; }
// Struktur der Größe s (m) ausblenden, sobald ein Pixel mehr als etwa ihre Hälfte überdeckt (sonst Flimmern)
float nsLod(NsFrame f, float s) { return saturate(1.6 - 2.4 * f.px / s); }

// ---------------------------------------------------------------- Blutoptik (tools/graphics/blood_color.py)
// Kubelka–Munk je Farbkanal, angepasst an die spektrale Rechnung mit gemessenem Hämoglobin (Prahl) und µs' = 13 cm⁻¹ (Saiko 2025)

static const float3 NS_K_OXY = float3(1.14, 42.1, 63.7), NS_K_DEOXY = float3(7.75, 33.2, 34.3), NS_S_BLOOD = float3(0.959, 0.546, 0.741);   // 1/mm

// Blutschicht der Dicke mm: R = Rückstreuung der Schicht, T2 = Durchlass hin und zurück (Faktor auf den Untergrund).
// so2 Sättigung 0..1; dry 0 frisch … 1 eingetrocknet: Wasser weg (gleiche Hb-Menge, kaum Streuung), Hämoglobin desoxygeniert/braun
void nsBlood(float mm, float so2, float dry, out float3 R, out float3 T2)
{
    float3 K = lerp(NS_K_DEOXY, NS_K_OXY, so2 * (1 - 0.8 * dry)); K.r += 1.5 * dry;
    float3 S = NS_S_BLOOD * lerp(float3(1, 1, 1), float3(0.85, 0.55, 0.45), dry);      // Risse und Zellreste streuen: dunkles Braunrot statt Schwarz
    float3 a = 1 + K / S, b = sqrt(a * a - 1), x = b * S * max(mm, 0), t = tanh(min(x, 20));
    float3 r0 = t / (a * t + b), tr = b / (a * t + b) * 2 * exp(-min(x, 40)) / (1 + exp(-2 * min(x, 40)));
    // Grenzfläche Blut–Luft (n = 1,39): innere Reflexion hält Licht in der Schicht, dicke Schichten werden dunkler
    R = 0.45 * r0 / (1 - 0.55 * r0);
    T2 = tr * tr * lerp(1, 0.8, saturate(mm * 20));
}
float3 nsBloodOver(float3 base, float mm, float so2, float dry) { float3 R, T2; nsBlood(mm, so2, dry, R, T2); return R + base * T2; }

// Hämoglobin in der Haut (mm Vollblut-Äquivalent) schwächt den Reflexionsgrad der blutleeren Haut
float3 nsHb(float3 bloodless, float mm, float so2) { return bloodless * exp(-lerp(NS_K_DEOXY, NS_K_OXY, so2) * mm); }

// ---------------------------------------------------------------- Oberfläche und Licht

struct NsSurface
{
    float3 albedo;      // Reflexionsgrad
    float3 n;           // Normale für den Glanz (mit Feinstruktur)
    float3 nd;          // Normale für das gestreute Licht (weicher)
    float3 sss;         // Streuung unter der Oberfläche: Varianz des Winkels je Kanal (Krümmung² · Profilvarianz)
    float rough, rough2, mix2, f0;   // zwei Glanzkeulen (Anteil der zweiten), Reflexion bei senkrechtem Blick
    float coat, coatRough; float3 nc; // Flüssigkeitsfilm darüber (Blut, Schweiß, Gewebewasser)
    float occ;          // eigene Verdeckung (Wundhöhle, Ohr, Lidfalte)
    float3 trans;       // Durchlicht dünner Teile
};

NsSurface nsSurface(float3 albedo, float3 n)
{
    NsSurface s; s.albedo = albedo; s.n = n; s.nd = n; s.sss = 0; s.rough = 0.5; s.rough2 = 0.6; s.mix2 = 0; s.f0 = 0.04; s.coat = 0; s.coatRough = 0.1; s.nc = n; s.occ = 1; s.trans = 0; return s;
}

// Lambert, gefaltet mit einer Kugel-Gauß-Keule der Varianz v (Streuung unter der Haut + Größe der Leuchte);
// Näherung nach Hill / Pettineo 2018. v → 0 ergibt saturate(N·L).
float3 nsDiffuse(float3 mu, float3 v)
{
    v = max(v, 0.002); float3 l = 1 / v, e1 = exp(-l), e2 = e1 * e1;
    float3 scale = 1 + 2 * e2 - v, bias = (e1 - e2) * v - e2, x = sqrt(max(1 - scale, 1e-5));
    float3 x0 = 0.36 * mu, x1 = x / 1.44, q = x0 + x1, y = saturate(mu);
    y = lerp(y, q * q / x, step(abs(x0), x1));
    return max(0, scale * y + bias);
}

// GGX mit Smith-Sichtbarkeit; Leuchtenscheibe über den nächsten Punkt zum Spiegelstrahl (Karis 2013)
float nsSpec(float3 n, float3 v, float3 l, float rough, float f0, float size)
{
    float a = max(rough * rough, 0.002), an = a;
    if (size > 0)
    {
        float3 r = reflect(-v, n), c = dot(l, r) * r - l; l = normalize(l + c * saturate(size / max(length(c), 1e-5)));
        an = saturate(a + size * 0.33);
    }
    float3 h = normalize(l + v); float nl = saturate(dot(n, l)), nv = max(dot(n, v), 1e-3), nh = saturate(dot(n, h)), lh = saturate(dot(l, h));
    float a2 = a * a, d = nh * nh * (a2 - 1) + 1, D = a2 / (d * d + 1e-9);              // ohne 1/π: Lichtstärken in URP enthalten es
    D *= size > 0 ? Sq(a / an) : 1;
    float k = rough * rough * 0.5 + 1e-4, vis = 0.25 / ((nl * (1 - k) + k) * (nv * (1 - k) + k));
    float F = f0 + (1 - f0) * pow(1 - lh, 5);
    return min(D * vis * F * nl, 60);
}

float3 nsLight(NsSurface s, float3 v, Light l, float size, float ao)
{
    float3 L = l.direction; float att = l.distanceAttenuation, sh = l.shadowAttenuation;
    float3 dif = nsDiffuse(dot(s.nd, L), s.sss + size * size * 0.25);
    // Rot streut aus dem beleuchteten Bereich in die Schattenkante hinein
    float3 shc = lerp(sh, sqrt(sh), saturate(s.sss * 6 + float3(0.25, 0.04, 0) * step(1e-5, s.sss.r)));
    float3 c = s.albedo * dif * shc * (1 - s.f0);
    c += s.trans * saturate(0.25 - dot(s.nd, L)) * lerp(sh, 1, 0.6);
    float sp = lerp(nsSpec(s.n, v, L, s.rough, s.f0, size), nsSpec(s.n, v, L, s.rough2, s.f0, size), s.mix2);
    float3 res = c + sp * sh * (1 - 0.7 * s.coat);
    if (s.coat > 0.001) res += s.coat * nsSpec(s.nc, v, L, s.coatRough, 0.027, size) * sh;
    return res * l.color * att * ao;
}

// Umgebungsreflexion: Gesamtreflexion der rauen Fläche (Näherung Karis 2014)
float nsEnvBrdf(float f0, float rough, float nv)
{
    float4 r = rough * float4(-1, -0.0275, -0.572, 0.022) + float4(1, 0.0425, 1.04, -0.04); float a = min(r.x * r.x, exp2(-9.28 * nv)) * r.x + r.y;
    return max(0, f0 * (-1.04 * a + r.z) + 1.04 * a + r.w);
}

float3 nsShade(NsSurface s, float3 posWS, float4 posCS)
{
    float3 v = normalize(GetWorldSpaceViewDir(posWS)); float2 uv = GetNormalizedScreenSpaceUV(posCS);
    #if defined(_SCREEN_SPACE_OCCLUSION) && !defined(NS_TRANSPARENT)
        AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(uv);
    #else
        AmbientOcclusionFactor ao; ao.directAmbientOcclusion = 1; ao.indirectAmbientOcclusion = 1;
    #endif
    float occ = min(s.occ, ao.indirectAmbientOcclusion), dao = ao.directAmbientOcclusion * lerp(0.55, 1, s.occ);
    // helle Haut hellt ihre eigenen Mulden auf (Mehrfachreflexion, Jimenez 2016)
    float3 A = 2.0404 * s.albedo - 0.3324, B = -4.7951 * s.albedo + 0.6417, C = 2.7552 * s.albedo + 0.6903, mo = max(occ, ((occ * A + B) * occ + C) * occ);
    float3 col = s.albedo * SampleSH(s.nd) * mo;
    float nv = saturate(dot(s.n, v)), so = saturate(pow(nv + occ, exp2(-16 * s.rough - 1)) - 1 + occ), rEnv = lerp(s.rough, s.rough2, s.mix2);
    col += GlossyEnvironmentReflection(reflect(-v, s.n), posWS, rEnv, 1, uv) * nsEnvBrdf(s.f0, rEnv, nv) * so * (1 - 0.7 * s.coat);
    if (s.coat > 0.001)
    {
        float nvc = saturate(dot(s.nc, v)); so = saturate(pow(nvc + occ, exp2(-16 * s.coatRough - 1)) - 1 + occ);
        col += s.coat * GlossyEnvironmentReflection(reflect(-v, s.nc), posWS, s.coatRough, 1, uv) * nsEnvBrdf(0.027, s.coatRough, nvc) * so;
    }
    Light ml = GetMainLight(TransformWorldToShadowCoord(posWS), posWS, half4(1, 1, 1, 1));
    col += nsLight(s, v, ml, 0.005, dao);
    #if defined(_ADDITIONAL_LIGHTS)
    // LIGHT_LOOP_BEGIN deckt Forward und Forward+/Cluster ab und braucht die Variable inputData
    InputData inputData = (InputData)0;
    inputData.positionWS = posWS; inputData.normalWS = s.nd; inputData.normalizedScreenSpaceUV = uv;
    uint nsCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(nsCount)
        Light al = GetAdditionalLight(lightIndex, posWS, half4(1, 1, 1, 1));
        col += nsLight(s, v, al, _NsLightSize, dao);
    LIGHT_LOOP_END
    #endif
    return col;
}
#endif
