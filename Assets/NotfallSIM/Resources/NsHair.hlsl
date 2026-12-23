// Haarbüschel in der Ruhelage der Kopfhaut: verwirft Pixel zwischen den Haaren, gibt eine Zufallszahl des Büschels zurück.
#ifndef NOTFALLSIM_HAIR_INCLUDED
#define NOTFALLSIM_HAIR_INCLUDED
// Büschel kleiner als ein Pixel: 0 = einzeln zu sehen, 1 = nur noch als Fläche (sonst flimmern Haaransatz und Umriss)
float nsHairFar(float3 root) { return saturate((max(length(ddx(root)), length(ddy(root))) * _Strands - 0.35) / 0.65); }
float nsHairClip(float3 root, float4 h)
{
    float far = nsHairFar(root); float3 cg, tc; float3 c = nsCells(root * _Strands, cg, tc); c.z = lerp(c.z, 0.5, far);
    float len = lerp(saturate(0.55 + 0.6 * frac(c.z * 9.7)), 0.8, far), up = h.x / max(len, 0.05);                 // jedes Büschel anders lang
    float rad = lerp(0.62, 0.10, saturate(up)) * lerp(0.35, 1, saturate(h.y * 1.5));
    // auf Abstand steht eine Schale, solange Büschel im Mittel mehr als die Hälfte der Fläche decken
    clip(h.x < 0.001 ? h.y - 0.18 - 0.5 * c.z : (h.y > 0.12 + 0.7 * c.z && up < 1 ? rad - lerp(c.x, 0.34, far) : -1));   // unterste Schale: dichter Grund, ausgefranster Rand
    return c.z;
}
#endif
