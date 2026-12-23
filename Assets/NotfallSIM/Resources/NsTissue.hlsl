// Gewebearten der offenen Wunde: Reflexionsgrad (linear), Relief und Glanz. Einbinden nach NsLib.hlsl.
// p = Ruhelage in Metern (Modell), Strukturgrößen nach der Anatomie: Fettläppchen 2–6 mm, Muskelfaszikel 1–2 mm dick, Lederhaut mit
// Gefäßen im Abstand von etwa 1 mm. Farben: Reflexionsgrade der blutleeren Gewebe mal Absorption des Hämoglobins/Myoglobins (nsHb).
#ifndef NOTFALLSIM_TISSUE_INCLUDED
#define NOTFALLSIM_TISSUE_INCLUDED

struct NsTissue { float3 albedo; float3 g; float h, rough, wet, sss, hold; };   // g = Höhengradient (1), h = −1 (Mulde) … 1 (Kuppe), hold = Blut haftet

void nsMix(inout NsTissue a, NsTissue b, float t)
{
    a.albedo = lerp(a.albedo, b.albedo, t); a.g = lerp(a.g, b.g, t); a.h = lerp(a.h, b.h, t); a.rough = lerp(a.rough, b.rough, t);
    a.wet = lerp(a.wet, b.wet, t); a.sss = lerp(a.sss, b.sss, t); a.hold = lerp(a.hold, b.hold, t);
}

// Lederhaut: dichte Kollagenfasern, blass-rosa; durchtrennte kleine Gefäße als Blutpunkte. d = 0 Oberfläche … 1 Grenze zum Fett
NsTissue nsDermis(float3 p, NsFrame f, float d)
{
    NsTissue t; float4 n1 = nsNoiseD(p * float3(900, 900, 900)); float3 cg, tc; float3 c = nsCells(p * 700, cg, tc);
    float dots = smoothstep(0.24, 0.10, c.x) * step(0.72, c.z) * nsLod(f, 0.0012);
    t.albedo = nsHb(float3(0.76, 0.62, 0.55) * (0.90 + 0.2 * n1.x), 0.006 + 0.006 * nsNoise(p * 260) + 0.10 * dots, 0.75);
    t.albedo = lerp(float3(0.36, 0.20, 0.15), t.albedo, smoothstep(0.03, 0.10, d));                 // Oberhaut: dünner dunklerer Saum
    t.g = n1.yzw * 0.10 * nsLod(f, 0.0011); t.h = 0.2; t.rough = 0.42; t.wet = 0.75; t.sss = 1; t.hold = 0.8; return t;
}

// Unterhautfett: gelbe, pralle Läppchen, dazwischen Septen mit feinen Gefäßen
NsTissue nsFat(float3 p, NsFrame f)
{
    NsTissue t; float3 wb = float3(nsNoise(p * 130), nsNoise(p * 130 + 5), nsNoise(p * 130 + 11)) * 0.7;
    float3 g1, k1, g2, k2; float3 a = nsCells(p * 235 + wb, g1, k1), b = nsCells(p * 720 + wb * 2, g2, k2);
    float ea = a.y - a.x, eb = b.y - b.x, l1 = nsLod(f, 0.004), l2 = nsLod(f, 0.0013);
    float dome = saturate(ea / 0.55), dm2 = saturate(eb / 0.5), sept = smoothstep(0.10, 0.02, ea) * l1, ves = smoothstep(0.80, 0.97, 1 - abs(2 * nsNoise(p * 210 + 2.3 * wb) - 1)) * smoothstep(0.30, 0.05, ea);
    float3 y = lerp(float3(0.80, 0.50, 0.105), float3(0.87, 0.62, 0.20), a.z) * (0.88 + 0.2 * dm2 * l2 + 0.05);
    t.albedo = lerp(y, float3(0.74, 0.55, 0.42), sept * 0.75);
    t.albedo = nsHb(t.albedo, 0.0015 + 0.003 * nsNoise(p * 90) + 0.045 * ves + 0.007 * smoothstep(0.30, 0.0, ea), 0.85);
    t.g = (g1 * (1 - dome) * 1.15 * step(ea, 0.55) * l1 + g2 * (1 - dm2) * 0.42 * step(eb, 0.5) * l2); t.h = dome * 1.7 - 0.9 + (dm2 - 0.5) * 0.3;
    t.rough = 0.36; t.wet = 1; t.sss = 1.4; t.hold = lerp(0.75, 0.22, dome); return t;
}

// Faszie/Septum: weißlich, sehnig, feine parallele Fasern
NsTissue nsFascia(float3 p, NsFrame f, float3 fib)
{
    NsTissue t; float3 d = normalize(fib + 1e-4); float3 q = p - d * dot(p, d) * 0.96; float4 n = nsNoiseD(q * 1500);
    t.albedo = nsHb(float3(0.80, 0.77, 0.71) * (0.86 + 0.26 * n.x), 0.003 + 0.02 * Sq(nsNoise(p * 160)), 0.7);
    t.g = (n.yzw - d * dot(n.yzw, d)) * 0.16 * nsLod(f, 0.0007); t.h = 0.25; t.rough = 0.34; t.wet = 1; t.sss = 0.6; t.hold = 0.45; return t;
}

// Muskel: Faszikel 1–2 mm; quer geschnitten Felder, längs Stränge; Perimysium heller, einzelne Bündel gequetscht (dunkler)
NsTissue nsMuscle(float3 p, NsFrame f, float3 fib)
{
    NsTissue t; float3 d = length(fib) > 0.2 ? normalize(fib) : float3(0, 1, 0);
    float3 wb = float3(nsNoise(p * 75), nsNoise(p * 75 + 3), nsNoise(p * 75 + 8)) * 0.0012; float3 r = p + wb, q = r - d * dot(r, d) * 0.955;   // Bündel ≈ 22-mal so lang wie dick
    float3 g1, k1, g2, k2; float3 a = nsCells(q * 520, g1, k1), b = nsCells(q * 1900, g2, k2); float ea = a.y - a.x, eb = b.y - b.x, l1 = nsLod(f, 0.0019), l2 = nsLod(f, 0.0006);
    float dome = saturate(ea / 0.42), peri = smoothstep(0.13, 0.03, ea) * l1;
    float hb = lerp(0.030, 0.062, a.z) * (0.85 + 0.35 * nsNoise(p * 60));
    t.albedo = nsHb(float3(0.50, 0.42, 0.37) * (0.90 + 0.22 * saturate(eb * 2.2) * l2), hb, 0.70); t.albedo += float3(0.012, 0.007, 0.006);
    t.albedo = lerp(t.albedo, float3(0.50, 0.27, 0.22), peri * 0.42);
    float3 pg = (g1 * (1 - dome) * 0.85 * step(ea, 0.42) * l1 + g2 * 0.20 * step(eb, 0.4) * l2);
    t.g = pg - d * dot(pg, d); t.h = dome * 1.5 - 0.85; t.rough = 0.40; t.wet = 1; t.sss = 0.5; t.hold = 0.9; return t;
}

// Knochen: mark = 0 Rinde mit Knochenhaut (elfenbein, feine Gefäßkanäle), mark = 1 Mark/Spongiosa (rot-gelb, Bälkchen)
NsTissue nsBone(float3 p, NsFrame f, float mark)
{
    NsTissue t; float3 g1, k1; float3 a = nsCells(p * lerp(1300, 900, mark), g1, k1); float ea = a.y - a.x, l = nsLod(f, 0.0011); float4 n = nsNoiseD(p * 420);
    float pore = smoothstep(0.20, 0.08, a.x) * step(0.75, a.z) * l;
    float3 cort = nsHb(float3(0.80, 0.745, 0.60) * (0.92 + 0.14 * n.x), 0.0025 + 0.05 * pore + 0.008 * Sq(nsNoise(p * 120)), 0.7);
    float strut = smoothstep(0.16, 0.05, ea); float3 mar = lerp(nsHb(float3(0.66, 0.45, 0.22), 0.05 + 0.05 * nsNoise(p * 300), 0.6), float3(0.74, 0.62, 0.45), strut * 0.75 * l);
    t.albedo = lerp(cort, mar, mark); t.g = lerp(n.yzw * 0.07 * nsLod(f, 0.0024), g1 * -0.9 * smoothstep(0.3, 0.1, ea) * l, mark); t.h = lerp(0.3, strut * 1.2 - 0.8, mark);
    t.rough = lerp(0.40, 0.45, mark); t.wet = lerp(0.65, 1, mark); t.sss = 0.6; t.hold = lerp(0.40, 1, mark); return t;
}

// Organoberfläche: glatte, nasse Serosa über der Farbe der Struktur (sRGB aus dem Modell), verzweigte feine Gefäße, stellenweise Blut
NsTissue nsOrgan(float3 p, NsFrame f, float3 c)
{
    NsTissue t; float n = nsNoise(p * 55), w = nsNoise(p * 42); float r1 = 1 - abs(2 * nsNoise(p * 105 + 2.2 * w) - 1), r2 = 1 - abs(2 * nsNoise(p * 330 + 3 * w + 7) - 1); float4 m = nsNoiseD(p * 210);
    float ves = smoothstep(0.94, 1.0, r1) + 0.55 * smoothstep(0.93, 1.0, r2) * nsLod(f, 0.0016), blot = smoothstep(0.56, 0.74, nsFbm(p * 34 + 5));
    t.albedo = nsHb(pow(max(c, 0.02), 2.2) * (0.86 + 0.24 * n), 0.004 + 0.020 * ves + 0.006 * w, 0.8); t.g = m.yzw * 0.022; t.h = 0.3; t.rough = 0.34; t.wet = 0.85; t.sss = 1.1; t.hold = lerp(0.06, 1.1, blot); return t;
}
#endif
