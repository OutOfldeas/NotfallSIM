// Haarbüschel in der Ruhelage der Kopfhaut: verwirft Pixel zwischen den Haaren, gibt eine Zufallszahl des Büschels zurück.
#ifndef NOTFALLSIM_HAIR_INCLUDED
#define NOTFALLSIM_HAIR_INCLUDED
float nsHairClip(float3 root, float4 h)
{
    float3 cg, tc; float3 c = nsCells(root * _Strands, cg, tc);
    float len = saturate(0.55 + 0.6 * frac(c.z * 9.7)), up = h.x / max(len, 0.05);                 // jedes Büschel anders lang
    float rad = lerp(0.62, 0.10, saturate(up)) * lerp(0.35, 1, saturate(h.y * 1.5));
    clip(h.x < 0.001 ? h.y - 0.18 - 0.5 * c.z : (h.y > 0.12 + 0.7 * c.z && up < 1 ? rad - c.x : -1));   // unterste Schale: dichter Grund, ausgefranster Rand
    return c.z;
}
#endif
