// Rauschen und Zellen der NotfallSIM-Shader, ohne Beleuchtung (auch für Schatten- und Tiefen-Passes).
#ifndef NOTFALLSIM_NOISE_INCLUDED
#define NOTFALLSIM_NOISE_INCLUDED

// ---------------------------------------------------------------- Rauschen (Ganzzahl-Hash pcg3d, Jarzynski & Olano 2020)

uint3 nsPcg(uint3 v)
{
    v = v * 1664525u + 1013904223u;
    v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
    v ^= v >> 16u;
    v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
    return v;
}
float3 nsHash(int3 p) { return float3(nsPcg(asuint(p)) >> 8u) * (1.0 / 16777215.0); }

// Wertrauschen 0..1
float nsNoise(float3 x)
{
    int3 i = int3(floor(x)); float3 f = x - floor(x); f = f * f * (3 - 2 * f);
    float a = lerp(nsHash(i).x, nsHash(i + int3(1, 0, 0)).x, f.x), b = lerp(nsHash(i + int3(0, 1, 0)).x, nsHash(i + int3(1, 1, 0)).x, f.x);
    float c = lerp(nsHash(i + int3(0, 0, 1)).x, nsHash(i + int3(1, 0, 1)).x, f.x), d = lerp(nsHash(i + int3(0, 1, 1)).x, nsHash(i + int3(1, 1, 1)).x, f.x);
    return lerp(lerp(a, b, f.y), lerp(c, d, f.y), f.z);
}

// Wertrauschen mit Ableitung: x = Wert, yzw = Gradient nach x
float4 nsNoiseD(float3 x)
{
    int3 i = int3(floor(x)); float3 w = x - floor(x), u = w * w * (3 - 2 * w), du = 6 * w * (1 - w);
    float a = nsHash(i).x, b = nsHash(i + int3(1, 0, 0)).x, c = nsHash(i + int3(0, 1, 0)).x, d = nsHash(i + int3(1, 1, 0)).x;
    float e = nsHash(i + int3(0, 0, 1)).x, f = nsHash(i + int3(1, 0, 1)).x, g = nsHash(i + int3(0, 1, 1)).x, h = nsHash(i + int3(1, 1, 1)).x;
    float k0 = a, k1 = b - a, k2 = c - a, k3 = e - a, k4 = a - b - c + d, k5 = a - c - e + g, k6 = a - b - e + f, k7 = -a + b + c - d + e - f - g + h;
    return float4(k0 + k1 * u.x + k2 * u.y + k3 * u.z + k4 * u.x * u.y + k5 * u.y * u.z + k6 * u.z * u.x + k7 * u.x * u.y * u.z,
                  du * float3(k1 + k4 * u.y + k6 * u.z + k7 * u.y * u.z, k2 + k5 * u.z + k4 * u.x + k7 * u.z * u.x, k3 + k6 * u.x + k5 * u.y + k7 * u.x * u.y));
}

float nsFbm(float3 x) { return 0.5 * nsNoise(x) + 0.3 * nsNoise(x * 2.07 + 3.1) + 0.2 * nsNoise(x * 4.31 + 7.7); }

// Zellen (Voronoi): x = Abstand zum nächsten, y = zum zweitnächsten Kern, z = Zufallszahl der Zelle; g = Gradient von (y − x)
float3 nsCells(float3 x, out float3 g, out float3 toCore)
{
    int3 i = int3(floor(x)); float3 f = x - floor(x);
    float d1 = 8, d2 = 8, id = 0; float3 v1 = 0, v2 = 0;
    for (int c = -1; c <= 1; c++) for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++)
    {
        int3 o = int3(a, b, c); float3 h = nsHash(i + o); float3 r = f - (float3(o) + 0.15 + 0.7 * h); float d = dot(r, r);
        if (d < d1) { d2 = d1; v2 = v1; d1 = d; v1 = r; id = h.y; } else if (d < d2) { d2 = d; v2 = r; }
    }
    d1 = sqrt(d1); d2 = sqrt(d2);
    g = v2 / max(d2, 1e-4) - v1 / max(d1, 1e-4); toCore = v1;
    return float3(d1, d2, id);
}
#endif
