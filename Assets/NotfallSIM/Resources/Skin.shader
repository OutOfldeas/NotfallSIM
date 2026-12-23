// Haut des Patienten (URP, ohne Shader Graph). Werte aus skin.json, gesetzt von AnatomyPatient; Merkmale je Ecke aus body.bin
// (tools/anatomy/detail_skin.py): Farbe = Lippen/Warzenhof, Kopfhaar, Brauen/Bart, Nagel; UV4 = Dicke, Öffnung, Rötung, Handfläche.
// - Farbe aus der Durchblutung: blutleere Haut · Absorption des Hämoglobins (mm Vollblut, Sättigung). Blässe = weniger Blut,
//   Rötung = mehr, Zyanose = weniger Sauerstoff, Hämatom = Blutschicht unter der Lederhaut (streut bläulich).
// - Streuung unter der Haut: Profil nach d'Eon & Luebke 2007 (Varianz 1,38 / 0,068 / 0,025 mm² für R/G/B), abhängig von der
//   Krümmung. An Stirn und Oberschenkel fast hart, an Nase, Ohr und Lid weich — nicht überall Wachs.
// - Glanz: zwei GGX-Keulen, F0 0,028 (Weyrich 2006), Schweiß als Film mit Perlen; Leuchten als Scheiben statt Punkte.
// - Feinstruktur: Hautfelderung (0,45 mm), Poren, Venen, Leberflecke aus der Ruhelage; verschwindet, bevor sie flimmert.
Shader "NotfallSIM/Skin"
{
    Properties
    {
        _BaseColor ("Hautton", Color) = (0.761, 0.588, 0.510, 1)
        _PaleColor ("(unbenutzt, frühere Blässefarbe)", Color) = (0.87, 0.80, 0.75, 1)
        _CyanColor ("Zyanotisch", Color) = (0.56, 0.60, 0.76, 1)
        _MottleColor ("Marmoriert", Color) = (0.52, 0.30, 0.42, 1)
        _HairColor ("Haar", Color) = (0.17, 0.12, 0.085, 1)
        _Pallor ("Blässe", Range(0, 1)) = 0
        _Cyanosis ("Zyanose", Range(0, 1)) = 0
        _Mottling ("Marmorierung", Range(0, 1)) = 0
        _Sweat ("Schweiß", Range(0, 1)) = 0
        _Wrap ("(unbenutzt, frühere Streuung)", Vector) = (0.55, 0.25, 0.15, 0)
        _F0 ("F0", Float) = 0.028
        _Rough ("Rauheit (2 Keulen)", Vector) = (0.42, 0.65, 0, 0)
        _PoreScale ("Hautfelder je Meter", Float) = 2200
        _PoreStrength ("Stärke der Hautfelderung", Range(0, 1)) = 0.35
        _KneeR ("Knie rechts", Vector) = (0.074, -0.415, 0, 0)
        _KneeL ("Knie links", Vector) = (-0.075, -0.414, 0, 0)
        _Head ("Gesicht", Vector) = (0, 0.70, 0.08, 0)
        _HandR ("Hand rechts", Vector) = (0.27, -0.08, 0.05, 0)
        _HandL ("Hand links", Vector) = (-0.27, -0.08, 0.05, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _PaleColor, _CyanColor, _MottleColor, _HairColor;
            half _Pallor, _Cyanosis, _Mottling, _Sweat;
            float4 _Wrap, _Rough;
            float _F0, _PoreScale, _PoreStrength;
            float4 _KneeR, _KneeL, _Head, _HandR, _HandL;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include_with_pragmas "NsPragmas.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "NsLib.hlsl"

            // TEXCOORD2: Normale in der Ruhelage (für die Hautschäden: nur Haut, die zur Form schaut), TEXCOORD5: Krümmung (1/m)
            struct Attributes
            {
                float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 c0 : COLOR; float3 rest : TEXCOORD0; float3 restN : TEXCOORD2;
                float4 c1 : TEXCOORD4; float2 curv : TEXCOORD5;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float3 rest : TEXCOORD2; float4 restN : TEXCOORD3; float4 c0 : TEXCOORD4; float4 c1 : TEXCOORD5;
            };

            Varyings vert (Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.rest = i.rest; o.restN = float4(i.restN, i.curv.x); o.c0 = i.c0; o.c1 = i.c1;
                return o;
            }

            // ---- Hautschäden (SkinDamage.cs): Formen in der Ruhelage, je 5 float4:
            // (P0, Art) (P1, halbe Breite) (Normale, Fenster) (Gleitrichtung, Stärke) (Zeit, Tiefe, Zufall, –)
            // Außerhalb des Material-CBUFFER: Felder können keine Materialeigenschaften sein (Shader ist dann nicht SRP-Batcher-fähig).
            float4 _Damage[320];
            float _DamageCount;    // Anzahl Formen
            float _DamageTime;     // Zeitachse der Wiedergabe (s); Formen erscheinen ab ihrer Zeit. Schockraum: groß
            float _DamageAgeMin;   // Minuten seit dem Unfall (Hämatomfarbe, Eintrocknen)

            struct Damage { float er, hb, ab, abDepth, dots, shreds, wet, height, tense; };

            // Ketten (Gurt, Striemen, Schürfspur) bestehen aus Stücken: zuerst der kleinste Abstand über alle Stücke einer Art, erst danach
            // das Muster — sonst zeichnet jede Nahtstelle eine Lücke oder einen Bogen.
            struct Chain { float u, inten, end, seed, depth, age; float3 dir, n; };

            void EvalDamage(float3 rest, float3 restN, inout Damage dm)
            {
                int count = (int)_DamageCount; Chain belt = (Chain)0, tram = (Chain)0, scr = (Chain)0; belt.u = tram.u = scr.u = 9;
                [loop] for (int i = 0; i < count; i++)
                {
                    float4 A = _Damage[5 * i], B = _Damage[5 * i + 1], C = _Damage[5 * i + 2], D = _Damage[5 * i + 3], E = _Damage[5 * i + 4];
                    float since = _DamageTime - E.x;
                    if (since < 0) continue;
                    float3 n = C.xyz;
                    float3 r = rest - A.xyz;
                    int kind = (int)(A.w + 0.5);
                    if (kind == 4)          // Schwellung (Fraktur, Galea, Bauch): kugelförmiger Bereich, umfasst die ganze Gliedmaße
                    {
                        float us = length(r) / max(B.w, 1e-5);
                        if (us > 1.4) continue;
                        float inten4 = D.w, seed4 = E.z;
                        float ms = 1 - smoothstep(0.3, 1.05, us + (nsFbm(rest * 18 + seed4) - 0.5) * 0.35);
                        // gespannte Haut: Poren und Falten verstreichen, Oberfläche glänzt, leicht blass-rosig
                        dm.tense = max(dm.tense, ms * inten4);
                        // Frakturhämatom: wird erst nach Stunden durch die Haut sichtbar, fleckig, sinkt nach unten (Schwerkraft)
                        float ageS = _DamageAgeMin + since / 60;
                        float appear = smoothstep(25, 240, ageS);
                        float below = saturate(0.6 - (rest.y - A.y) / max(B.w, 1e-5));
                        float blot = smoothstep(0.35, 0.8, nsFbm(rest * 22 + seed4 + 11));
                        dm.hb = max(dm.hb, E.y * inten4 * appear * ms * blot * (0.35 + 0.65 * below) * 0.75);
                        continue;
                    }
                    float hn = dot(r, n);
                    if (abs(hn) > C.w) continue;
                    // Gegenseite (z. B. Innenseite des Oberarms neben einer Prellmarke am Brustkorb) bleibt frei
                    if (dot(restN, restN) > 0.25 && dot(restN, n) < 0) continue;
                    float3 rp = r - hn * n;
                    float3 sg = B.xyz - A.xyz; sg -= dot(sg, n) * n;
                    float l2 = dot(sg, sg), tu = l2 > 1e-10 ? dot(rp, sg) / l2 : 0, u = length(rp - saturate(tu) * sg) / max(B.w, 1e-5);
                    if (u > 1.7) continue;
                    float inten = D.w * (1 - smoothstep(0.55 * C.w, C.w, abs(hn))), seed = E.z, age = _DamageAgeMin + since / 60;
                    if (kind == 0)          // Prellung: fleckig unterblutet, Mitte satt, Rand läuft aus; einzelne Punktblutungen
                    {
                        float grow = 1 - exp(-age / 8);                                                  // Blut tritt über Minuten ins Gewebe aus; in der Wiedergabe nur Rötung
                        float e = u + (nsFbm(rest * 42 + seed) - 0.5) * 0.75, core = 1 - smoothstep(0.10, 1.0, e), blot = 0.45 + 0.75 * nsFbm(rest * 85 + seed);
                        float3 dg, dt; float3 dc = nsCells(rest * 480 + seed, dg, dt); float pet = smoothstep(0.26, 0.12, dc.x) * step(0.70, dc.z) * smoothstep(1.25, 0.6, u);
                        dm.er = max(dm.er, core * inten * (0.8 + 0.4 * blot));
                        dm.hb = max(dm.hb, saturate(core * blot * 1.15 + 0.30 * pet) * inten * grow);
                        dm.height += 0.0032 * smoothstep(1.0, 0.1, u) * inten * grow;                     // Schwellung
                        continue;
                    }
                    float past = l2 > 1e-10 ? max(max(-tu, tu - 1), 0) * sqrt(l2) / max(B.w, 1e-5) : 0;  // über das Ende hinaus (in halben Breiten)
                    Chain q; q.u = u; q.inten = inten; q.end = past; q.seed = 0; q.depth = E.y; q.age = age; q.dir = kind == 1 ? D.xyz : sg; q.n = n;
                    if (kind == 3) { if (u < belt.u) belt = q; } else if (kind == 2) { if (u < tram.u) tram = q; } else if (u < scr.u) scr = q;
                }
                if (tram.u < 1.6)           // Doppelstriemen: zwei unterblutete Streifen (Blut weicht zur Seite), Mitte blass, Enden offen
                {
                    float grow = 1 - exp(-tram.age / 8), wob = (nsNoise(rest * 130) - 0.5) * 0.16 + (nsNoise(rest * 420) - 0.5) * 0.10, z = (tram.u - 0.78 + wob) / 0.17;
                    float m = exp(-z * z) * (0.55 + 0.75 * nsFbm(rest * 150)) * (1 - smoothstep(0.05, 0.45, tram.end)) * tram.inten;
                    dm.er = max(dm.er, m); dm.hb = max(dm.hb, m * (0.5 + 0.5 * grow)); dm.height += 0.0010 * exp(-z * z * 0.5) * tram.inten * grow * (1 - smoothstep(0.05, 0.45, tram.end));
                }
                if (belt.u < 1.6)           // Gurtmarke: Band mit kräftigeren, geschürften Rändern; über Knochen und Falten ungleichmäßig
                {
                    float grow = 1 - exp(-belt.age / 8), e = belt.u + (nsNoise(rest * 120) - 0.5) * 0.12 + (nsNoise(rest * 430) - 0.5) * 0.07 + 0.5 * belt.end, m = 1 - smoothstep(0.78, 1.06, e), edge = smoothstep(0.45, 0.90, e) * m;
                    float patchy = smoothstep(0.24, 0.66, nsFbm(rest * 24 + 3)), fine = 0.6 + 0.8 * nsNoise(rest * 170);
                    float3 d = normalize(belt.dir + 1e-6); float rib = 0.85 + 0.15 * sin(dot(rest, d) * 4200);        // Abdruck des Gewebes (Schussfäden alle 1,5 mm)
                    dm.er = max(dm.er, saturate(m * (0.45 + 0.55 * edge) * (0.40 + 0.60 * patchy) * rib * belt.inten * 1.2));
                    dm.hb = max(dm.hb, saturate(m * (0.42 + 0.58 * edge) * smoothstep(0.15, 0.75, patchy) * fine * belt.inten) * grow * 0.75);
                    float burn = edge * smoothstep(0.42, 0.75, nsFbm(rest * 95 + 7)) * patchy * saturate(belt.depth * 3);
                    dm.ab = max(dm.ab, burn * belt.inten * 0.9); dm.abDepth = max(dm.abDepth, 0.22 * burn); dm.wet = max(dm.wet, 0.25 * burn);
                }
                if (scr.u < 1.7)            // Schürfung: Kratzspuren in Gleitrichtung, Blutpunkte, zusammengeschobene Hautfetzen am Ende
                {
                    float3 sd = normalize(scr.dir + 1e-6), ac = cross(scr.n, sd); float x = dot(rest, ac), y = dot(rest, sd);
                    // Kratzer unterschiedlicher Breite, die einzeln früher oder später beginnen und enden
                    float s1 = nsNoise(float3(x * 520, y * 11, 1)), s2 = nsNoise(float3(x * 1400, y * 26, 5)), run = (nsNoise(float3(x * 330, 2, y * 5)) - 0.5) * 1.1;
                    float e = scr.u + (nsFbm(rest * 34) - 0.5) * 0.55 + run * 0.35 + scr.end * 0.25, m = 1 - smoothstep(0.42, 1.0, e), st = smoothstep(0.34, 0.74, 0.62 * s1 + 0.38 * s2);
                    float cov = m * saturate(0.25 + 0.85 * st) * scr.inten, depth = scr.depth * (0.45 + 0.60 * st) * smoothstep(1.0, 0.15, e) * scr.inten;
                    float3 dg, dt; float3 dc = nsCells(rest * 640, dg, dt); float dots = smoothstep(0.32, 0.14, dc.x) * step(0.55, dc.z) * m * saturate(depth * 1.7);
                    float shred = smoothstep(0.62, 0.86, e) * (1 - smoothstep(0.90, 1.10, e)) * smoothstep(0.54, 0.70, nsNoise(rest * 420));
                    dm.ab = max(dm.ab, cov); dm.abDepth = max(dm.abDepth, depth); dm.dots = max(dm.dots, dots * scr.inten); dm.shreds = max(dm.shreds, shred * scr.inten);
                    dm.er = max(dm.er, saturate(1.45 - e) * 0.55 * scr.inten);                                      // Randrötung
                    float dry = saturate(scr.age / 120); dm.wet = max(dm.wet, cov * (1 - dry) * (0.35 + 0.65 * depth));
                    dm.height -= (0.0005 * depth + 0.0003 * st) * cov;                                              // Oberhaut fehlt, Rillen
                }
            }

            // Haare als gerichtetes Rauschen: q.x längs, q.yz quer zum Haar (in Haarbreiten); d = Dichte 0..1
            float HairMask(float3 q, float d, float lod)
            {
                float a = nsNoise(float3(q.x * 0.05, q.y, q.z)), b = nsNoise(float3(q.x * 0.05 + 31, q.y * 1.9 + 7, q.z * 1.9));
                return lerp(d * 0.8, smoothstep(1 - d, 1.25 - d, 0.55 * a + 0.45 * b + 0.12), lod);
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 p = i.rest, ng = normalize(i.normalWS), rn = normalize(i.restN.xyz + 1e-6);
                NsFrame fr = nsFrame(i.positionWS, ng, p);
                float lips = i.c0.x, scalp = i.c0.y, hairF = i.c0.z, nail = smoothstep(0.35, 0.65, i.c0.w), nailRim = smoothstep(0.08, 0.35, i.c0.w) * (1 - nail);
                float thick = i.c1.x * 30, open = i.c1.y, flush = i.c1.z, palm = i.c1.w;
                float face = step(0.6, p.y), n40 = nsNoise(p * 40), n9 = nsNoise(p * 9);
                float bare = 1 - nail;
                hairF *= 1 - smoothstep(0.15, 0.60, lips * face);
                // Mundspalte: geschlossene Lippen, dunkle Linie in einer Kerbe. Verlauf am Netz gemessen (Kerbe zwischen den Lippen, auf 0,5 mm)
                float mx = abs(p.x), my = p.y - (0.6480 + 0.0006 * exp(-Sq((mx - 0.006) / 0.004)) - 0.0010 * exp(-Sq((mx - 0.020) / 0.005)) + (nsNoise(float3(p.x * 420, 3, 3)) - 0.5) * 0.0004);
                float slit = face * step(0.07, p.z) * smoothstep(0.0270, 0.0235, mx), gap = slit * lerp(0.35 * exp(-Sq(my / 0.0011)), exp(-Sq(my / 0.00036)), nsLod(fr, 0.0008)), groove = slit * exp(-Sq(my / 0.0016));

                Damage dm = (Damage)0;
                if (_DamageCount > 0) EvalDamage(p, rn, dm);
                float tense = saturate(dm.tense);

                // ---- Relief in der Ruhelage: Hautfelderung, Poren, Sehnen- und Fettrelief, Venen
                float3 g = 0; float lodF = nsLod(fr, 1.0 / _PoreScale), keep = (1 - 0.85 * tense) * bare;
                float broad = 0;                                                        // nicht aufgelöstes Relief verbreitert den Glanz
                if (lodF > 0.01)
                {
                    float3 cg, tc; float3 c = nsCells(p * _PoreScale, cg, tc); float e = saturate((c.y - c.x) / 0.3);
                    g += cg * (6 * e * (1 - e) / 0.3) * 0.055 * _PoreStrength * lodF * (1 - 0.5 * lips);
                }
                broad += (1 - lodF) * 0.03;
                float lodP = nsLod(fr, 0.0011) * face * (1 - lips) * (1 - scalp);
                if (lodP > 0.01)
                {
                    float3 cg, tc; float3 c = nsCells(p * 850, cg, tc); float r = c.x / (0.10 + 0.10 * c.z);
                    g += (r < 1 ? tc * (1 - r * r) * 3.2 : 0) * lodP * saturate(0.4 + flush);
                }
                float4 m1 = nsNoiseD(p * 230), m2 = nsNoiseD(p * 74 + 5);
                g += m1.yzw * 0.016 * nsLod(fr, 0.004) + m2.yzw * 0.020;
                // Hautvenen: Handrücken, Unterarm, Fußrücken
                float limb = saturate((abs(p.x) - 0.19) * 30) * step(p.y, 0.24) + step(p.y, -0.70) * saturate(rn.y * 2 + 0.6);
                float vein = 0;
                if (limb > 0.01)
                {
                    float3 q = p * float3(62, 19, 62) + 1.6 * float3(nsNoise(p * 21), nsNoise(p * 21 + 4), nsNoise(p * 21 + 9)); float r0 = nsNoise(q);
                    vein = Sq(smoothstep(0.80, 1.0, 1 - abs(2 * r0 - 1))) * limb * (1 - palm) * (1 - 0.7 * _Pallor) * keep;
                }
                float hgt = dm.height + 0.00016 * vein - 0.0009 * groove;
                float3 grad = nsGrad(fr, g * keep) + nsGradH(fr, hgt);
                float3 n = normalize(ng - grad);

                // ---- Durchblutung (mm Vollblut in der Oberfläche)
                float so2 = lerp(0.75, 0.2, saturate(_Cyanosis));
                float hb0 = 0.0105, mm = hb0 * (0.76 + 0.30 * n40 + 0.18 * nsNoise(p * 140)) * (1 + 0.65 * flush);
                float3 bloodless = _BaseColor.rgb / nsHb(1, hb0, 0.75);
                mm *= 1 - 0.80 * _Pallor;
                float handFace = saturate(exp(-dot(p - _Head.xyz, p - _Head.xyz) / 0.004) + exp(-dot(p - _HandR.xyz, p - _HandR.xyz) / 0.006) + exp(-dot(p - _HandL.xyz, p - _HandL.xyz) / 0.006));
                float cyan = _Cyanosis * saturate(0.45 + 0.55 * handFace);
                // Marmorierung: netzförmig, von den Knien aus mit der Schwere größer
                float dk = min(distance(p.xy, _KneeR.xy), distance(p.xy, _KneeL.xy)), reach = saturate(1 - dk / (0.06 + 0.45 * _Mottling));
                float ridge = 1 - abs(2 * nsNoise(p * 28 + 2.5 * float3(n9, nsNoise(p * 9 + 3.1), nsNoise(p * 9 + 6.7))) - 1);
                float mottle = smoothstep(0.62, 0.95, ridge) * (0.35 + 0.65 * smoothstep(0.35, 0.75, nsNoise(p * 6))) * reach * _Mottling;
                // Lippen und Warzenhof: dünne bzw. pigmentierte Haut über dichtem Gefäßnetz — Blässe und Zyanose zeigen sich hier zuerst
                float isLip = lips * face, areola = lips * (1 - face);
                bloodless = lerp(bloodless, float3(0.52, 0.43, 0.42), isLip); bloodless *= lerp(1, float3(0.74, 0.62, 0.58), areola);
                float crease = 1 - abs(2 * nsNoise(float3(p.x * 1100 + 1.5 * nsNoise(p * 300), p.y * 70, p.z * 260)) - 1);   // Lippenfurchen
                bloodless *= 1 - 0.10 * isLip * smoothstep(0.75, 1, crease) * nsLod(fr, 0.0012);
                mm = lerp(mm, 0.0205 * (1 - 0.8 * _Pallor) * (0.8 + 0.4 * nsNoise(p * float3(900, 160, 400))), isLip * 0.92); mm += areola * 0.006;
                // Nagelbett: Gefäße unter der Nagelplatte, Halbmond und freier Rand blasser
                bloodless = lerp(bloodless, float3(0.66, 0.57, 0.54), nail); mm = lerp(mm, 0.012 * (1 - 0.85 * _Pallor), nail);
                mm += 0.022 * saturate(dm.er) * (1 - 0.6 * _Pallor);
                bloodless *= lerp(1, float3(1.02, 1.0, 0.97), palm);
                // Pigment: großflächig leicht wechselnd, vereinzelt Leberflecke
                bloodless *= 0.955 + 0.09 * n9;
                { float3 cg, tc; float3 c = nsCells(p * 26, cg, tc); float rr = 0.012 + 0.030 * frac(c.z * 7.3); bloodless *= lerp(1, float3(0.42, 0.30, 0.24), smoothstep(rr, rr * 0.55, c.x) * step(0.86, c.z) * bare * (1 - scalp) * (1 - isLip)); }
                float3 albedo = nsHb(bloodless, mm + 0.010 * cyan + 0.022 * mottle, lerp(so2, 0.25, saturate(mottle * 1.5)));
                albedo *= lerp(1, float3(0.90, 0.885, 0.83), _Pallor * bare);                       // fahl, leicht gelblich-grau statt weiß
                 albedo = lerp(albedo, albedo * lerp(1, _CyanColor.rgb / 0.45, 0.6), cyan * 0.45);
                albedo *= 1 - 0.25 * nailRim;
                // Hämatom und Venen: Blut unter der Lederhaut. Der obere Teil der Haut streut bläulich zurück, das Blut darunter schluckt Grün und Blau.
                float ageB = 1 - exp(-_DamageAgeMin / 65), deep = saturate(dm.hb) * 0.15 + vein * 0.010;
                if (deep > 0.0005)
                {
                    float3 under = nsHb(bloodless * 0.82, mm * 0.4 + deep, lerp(0.6, 0.15, max(ageB, saturate(vein * 2))));
                    albedo = lerp(albedo, float3(0.040, 0.044, 0.055) + under * 0.90, saturate(dm.hb * 1.5 + vein * 0.55));
                }
                // Schürfung: Oberhaut fehlt, Lederhaut mit Blutpunkten; später Kruste; weißliche Fetzen am Ende der Spur
                float ab = saturate(dm.ab), abD = saturate(dm.abDepth), crust = saturate((_DamageAgeMin - 60) / 240), film = 0;
                if (ab > 0.002)
                {
                    float3 raw = nsHb(float3(0.66, 0.52, 0.47), (0.012 + 0.05 * abD) * (1 - 0.6 * _Pallor), 0.8);
                    film = 0.05 * smoothstep(0.35, 0.85, abD * (0.6 + 0.8 * nsNoise(p * 420))) + 0.10 * saturate(dm.dots);
                    raw = nsBloodOver(raw, film, 0.85, crust);
                    raw = lerp(raw, float3(0.72, 0.62, 0.50), saturate(dm.shreds) * 0.8);
                    albedo = lerp(albedo, raw, ab);
                }
                albedo = lerp(albedo, albedo * float3(1.03, 0.93, 0.91), tense * 0.35);

                // ---- Haar auf der Haut: Bartstoppeln, Brauen, kurzes Kopfhaar
                float beardZ = hairF * step(p.y, 0.712), brow = hairF * step(0.712, p.y); float3 hairC = _HairColor.rgb;
                if (beardZ > 0.01)
                {
                    float3 cg, tc; float3 c = nsCells(p * 1050, cg, tc); float l = nsLod(fr, 0.0010), dots = smoothstep(0.20, 0.10, c.x) * step(0.15, c.z) * (0.45 + 0.55 * frac(c.z * 13.1));
                    albedo *= lerp(1, float3(0.80, 0.82, 0.85), beardZ * 0.7);                       // Haar unter der Oberfläche: grau-bläulicher Schatten
                    albedo = lerp(albedo, hairC * 0.6, beardZ * lerp(0.05, dots * 0.62, l));
                }
                float hairCov = 0;
                if (brow > 0.01)
                {
                    // Einzelhaare 6–8 mm lang: innen steil nach oben, außen anliegend; zwei Lagen mit etwas anderer Richtung
                    float sx = p.x < 0 ? -1 : 1, ax = abs(p.x), an = lerp(1.05, -0.35, smoothstep(0.012, 0.052, ax)); float3 pb = p - float3(sx * 0.032, 0.735, p.z); float l = nsLod(fr, 0.0005);
                    float3 d1 = float3(sx * cos(an), sin(an), 0), w1 = float3(-d1.y, d1.x, 0), d2 = float3(sx * cos(an - 0.35), sin(an - 0.35), 0), w2 = float3(-d2.y, d2.x, 0); float dens = smoothstep(0.10, 0.85, brow) * (0.42 + 0.22 * smoothstep(0.052, 0.030, ax));
                    float h1 = nsNoise(float3(dot(pb, d1) * 210, dot(pb, w1) * 2900, 1)), h2 = nsNoise(float3(dot(pb, d2) * 230 + 9, dot(pb, w2) * 2500 + 40, 5));
                    float one = max(smoothstep(1.00 - dens, 1.13 - dens, h1), smoothstep(1.03 - dens, 1.16 - dens, h2) * 0.85);
                    hairCov = lerp(dens * 0.75, saturate(one * 0.85 + 0.15 * dens), l);
                }
                if (scalp > 0.01)
                {
                    float3 q = float3(p.y * 700 + p.z * 300, atan2(p.x, p.z + 0.01) * 190, p.y * 120); hairCov = max(hairCov, HairMask(q, saturate(scalp * 1.1), nsLod(fr, 0.0009)));
                }
                albedo = lerp(albedo, hairC * (0.6 + 0.5 * n40), hairCov);
                albedo *= 1 - 0.86 * gap;

                // ---- Oberfläche
                NsSurface s = nsSurface(albedo, n);
                s.f0 = _F0 * (1 - 0.8 * gap);
                float r1 = _Rough.x * lerp(1.0, 0.86, face * (1 - scalp)) * (0.93 + 0.14 * n40) + broad;
                r1 = lerp(r1, 0.44, isLip); r1 = lerp(r1, 0.52, palm); r1 = lerp(r1, 0.40, tense * 0.5); r1 = lerp(r1, 0.62, ab * (1 - saturate(dm.wet))); r1 = lerp(r1, 0.5, hairCov);
                s.rough = r1; s.rough2 = _Rough.y; s.mix2 = 0.18;
                s.rough = lerp(s.rough, 0.24, nail); s.f0 = lerp(s.f0, 0.045, nail);
                s.nd = normalize(lerp(n, ng, 0.55 * (1 - saturate(dm.hb + ab)))); s.nd = lerp(s.nd, ng, tense * 0.4);
                float k = min(abs(i.restN.w) * 0.001, 0.45);                                      // Krümmung 1/mm
                s.sss = k * k * float3(1.38, 0.068, 0.025) * (1 - hairCov);
                s.trans = albedo * exp(-max(thick, 0.6) * float3(0.32, 1.5, 2.1)) * 0.55 * step(thick, 24) * (1 - hairCov) * (1 - 0.5 * _Pallor);
                s.occ = lerp(0.35 + 0.65 * open, open, 0.6) * (1 - 0.35 * nailRim) * (1 - 0.25 * hairCov) * (1 - 0.7 * gap) * (1 - 0.30 * groove);
                // Film: Schweiß (Perlen aus der Nähe), nasse Schürfung, frisches Blut
                float wet = max(saturate(dm.wet) * ab, saturate(film * 14) * (1 - crust) * ab); float sweat = _Sweat * (1 - palm) * bare * (1 - hairCov);
                float3 nc = n;
                if (sweat > 0.01)
                {
                    float3 cg, tc; float3 c = nsCells(p * 330, cg, tc); float r = c.x / (0.10 + 0.20 * c.z), l = nsLod(fr, 0.0014), on = step(1 - 0.55 * sweat, frac(c.z * 5.7));
                    if (r < 1 && on > 0) { nc = normalize(ng - nsGrad(fr, -tc * (1.6 / max(0.10 + 0.20 * c.z, 0.05))) * l * 0.55); s.coat = 1; }
                    // zwischen den Perlen ein dünner Film, fleckig; vor allem Stirn, Oberlippe, Hals und Brust
                    float where = lerp(0.35, 1, smoothstep(0.20, 0.62, p.y)), film2 = where * smoothstep(0.30, 0.72, nsFbm(p * 26 + 2)) * sweat; s.coat = max(s.coat * l * where, film2 * 0.48);
                }
                s.coat = max(s.coat, max(wet, isLip * 0.05)); s.nc = normalize(lerp(nc, ng, wet * 0.5)); s.coatRough = lerp(0.23, 0.09, saturate(max(wet, s.coat * 1.4 - 0.4)));
                return half4(nsShade(s, i.positionWS, i.positionCS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            float4 vert (Attributes i) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(i.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(i.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDir = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }
            half4 frag () : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; };
            float4 vert (Attributes i) : SV_POSITION { return TransformObjectToHClip(i.positionOS.xyz); }
            half frag () : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert (Attributes i) { Varyings o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 frag (Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
