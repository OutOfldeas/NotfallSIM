using System;

namespace NotfallSIM.Anatomy
{
    /// <summary>
    /// Krümmung je Hautecke (1/m, Betrag) aus der Ruhelage, für die Streuung unter der Haut: Licht streut in Haut wenige Zehntel
    /// Millimeter bis gut einen Millimeter weit, sichtbar wird das nur, wo die Haut in dieser Größenordnung gekrümmt ist (Nase, Ohr,
    /// Lid, Finger). Ohne Unity, getestet.
    /// </summary>
    public static class SkinCurvature
    {
        /// <summary>Mittel über die Kanten: |n_i − n_j| / |p_i − p_j|, einmal über die Nachbarn geglättet. Nur Dreiecke bis triCount.</summary>
        public static float[] Compute(float[] pos, int[] idx, int triCount)
        {
            int n = pos.Length / 3;
            var nr = SkinMarks.VertexNormals(pos, idx, triCount);
            var c = new float[n]; var w = new int[n];
            for (int pass = 0; pass < 2; pass++)
            {
                var acc = new float[n]; Array.Clear(w, 0, n);
                for (int t = 0; t < triCount; t++)
                    for (int k = 0; k < 3; k++)
                    {
                        int a = idx[3 * t + k], b = idx[3 * t + (k + 1) % 3];
                        if (pass == 0)
                        {
                            float px = pos[3 * a] - pos[3 * b], py = pos[3 * a + 1] - pos[3 * b + 1], pz = pos[3 * a + 2] - pos[3 * b + 2];
                            float nx = nr[3 * a] - nr[3 * b], ny = nr[3 * a + 1] - nr[3 * b + 1], nz = nr[3 * a + 2] - nr[3 * b + 2];
                            float v = (float)Math.Sqrt((nx * nx + ny * ny + nz * nz) / Math.Max(1e-10f, px * px + py * py + pz * pz));
                            acc[a] += v; acc[b] += v;
                        }
                        else { acc[a] += c[b]; acc[b] += c[a]; }
                        w[a]++; w[b]++;
                    }
                for (int i = 0; i < n; i++)
                {
                    float m = w[i] > 0 ? acc[i] / w[i] : 0;
                    c[i] = pass == 0 ? Math.Min(m, 600) : 0.5f * c[i] + 0.5f * m;
                }
            }
            return c;
        }
    }
}
