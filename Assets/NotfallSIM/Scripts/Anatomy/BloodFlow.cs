using System;
using System.Collections.Generic;
using System.Linq;

namespace NotfallSIM.Anatomy
{
    [Serializable]
    public class RivuletParams
    {
        public double muLow_mPas, shearLow_per_s, muHigh_mPas, shearHigh_per_s; // scherverdünnend (Potenzgesetz zwischen zwei Messpunkten)
        public string viscositySourceId;
        public double volumePerRivulet_mL;   // je so viel Verlust ein weiteres Rinnsal
        public double widthMin_mm, widthMax_mm, widthAtRate_mL_min;
        public double maxLength_m;
        public string note;
    }

    /// <summary>Ein Rinnsal: Pfad über die Haut (Hautvertices) und daraus ein Band zum Zeichnen.</summary>
    public class Rivulet
    {
        public int[] Path;                // Hautvertices von der Quelle abwärts
        public bool Drips;                // endet an einer nach unten zeigenden Stelle: tropft ab
        public float Length;              // Modelleinheiten
        public float[] EdgeSlope;         // Gefälle (Sinus) je Pfadkante
        public float[] EdgeEnd;           // Bogenlänge am Ende jeder Kante, 0..1

        /// <summary>Gefälle an der Stelle along (0..1) des Pfads.</summary>
        public float SlopeAt(float along)
        {
            if (EdgeSlope == null || EdgeSlope.Length == 0) return 0;
            for (int i = 0; i < EdgeEnd.Length; i++) if (along <= EdgeEnd[i]) return EdgeSlope[i];
            return EdgeSlope[EdgeSlope.Length - 1];
        }
        public float[] Pos, Nrm;          // Band: 2 Vertices je Pfadpunkt (links/rechts)
        public float[] Across, Along;     // quer 0 links … 1 rechts; Bogenlänge 0..1
        public int[] Src;                 // Hautvertex je Bandvertex (Gewichte, Blendshapes)
        public int[] Triangles;
    }

    /// <summary>
    /// Blut auf der Haut (ohne Unity, getestet): Rinnsale folgen dem steilsten Abstieg entlang der Schwerkraft über das
    /// Hautnetz (mit leichter, reproduzierbarer Streuung), bis die Haut nach unten zeigt (Abtropfen) oder kein Weg mehr
    /// abwärts führt. Breite aus dem Blutfluss.
    /// </summary>
    public static class BloodFlow
    {
        /// <summary>Mindestgefälle (Sinus der Neigung) für weiteres Fließen; darunter sammelt sich das Blut (Annahme ≈ 5°).</summary>
        public const double MinSlope = 0.08;

        /// <param name="gravity">Schwerkraft je Hautvertex in Modellkoordinaten (Einheitsvektor), z. B. je Segment aus der Lagerung.</param>
        public static Rivulet Trace(float[] pos, float[] normals, List<int>[] adj, int start, Func<int, float[]> gravity,
                                    float maxLength, int seed, bool[] allowed = null)
        {
            var rng = new Random(seed);
            var path = new List<int> { start };
            var slopes = new List<float>(); var ends = new List<float>();
            var visited = new HashSet<int> { start };
            float length = 0;
            bool drips = false;
            int v = start;
            while (length < maxLength)
            {
                var g = gravity(v);
                // nach unten zeigende Haut: hier löst sich der Tropfen
                if (normals[3 * v] * g[0] + normals[3 * v + 1] * g[1] + normals[3 * v + 2] * g[2] > 0.6f) { drips = true; break; }
                int best = -1; double bestScore = 0;
                foreach (int w in adj[v])
                {
                    if (visited.Contains(w) || (allowed != null && !allowed[w])) continue;
                    float dx = pos[3 * w] - pos[3 * v], dy = pos[3 * w + 1] - pos[3 * v + 1], dz = pos[3 * w + 2] - pos[3 * v + 2];
                    float len = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    if (len <= 0) continue;
                    double down = (dx * g[0] + dy * g[1] + dz * g[2]) / len;   // Gefälle entlang der Kante
                    if (down <= MinSlope) continue;                                // fast eben: Blut bleibt stehen
                    double score = down * (0.75 + 0.5 * rng.NextDouble());     // leichtes Mäandern
                    if (score > bestScore) { bestScore = score; best = w; }
                }
                if (best < 0) break;                                           // Mulde: Blut sammelt sich
                {
                    float dx = pos[3 * best] - pos[3 * v], dy = pos[3 * best + 1] - pos[3 * v + 1], dz = pos[3 * best + 2] - pos[3 * v + 2];
                    float len = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    slopes.Add((dx * g[0] + dy * g[1] + dz * g[2]) / len);
                }
                length += Dist(pos, v, best);
                ends.Add(length);
                visited.Add(best); path.Add(best); v = best;
            }
            return new Rivulet { Path = path.ToArray(), Drips = drips, Length = length, EdgeSlope = slopes.ToArray(),
                                 EdgeEnd = ends.Select(x => length > 0 ? x / length : 1).ToArray() };
        }

        /// <summary>Viskosität (Pa·s) bei der Scherrate: Potenzgesetz durch zwei Messpunkte (scherverdünnendes Blut), außerhalb begrenzt.</summary>
        public static double Viscosity_Pa_s(RivuletParams p, double shear_per_s)
        {
            double n = Math.Log(p.muHigh_mPas / p.muLow_mPas) / Math.Log(p.shearHigh_per_s / p.shearLow_per_s);
            double mu = p.muLow_mPas * Math.Pow(Math.Max(1e-9, shear_per_s) / p.shearLow_per_s, n);
            return Math.Max(p.muHigh_mPas, Math.Min(p.muLow_mPas, mu)) / 1000;
        }

        /// <summary>
        /// Mittlere Geschwindigkeit eines Blutfilms auf geneigter Haut (laminarer Rieselfilm nach Nußelt):
        /// h = (3 μ q / (ρ g sinθ))^(1/3), u = q / h, q = Q / Breite; Wandscherrate ρ g sinθ h / μ, μ daraus iterativ.
        /// Die Filmdicke ist durch die Dicke einer ruhenden Lache begrenzt (dort bleibt das Blut stehen).
        /// </summary>
        public static double FilmSpeed_m_s(RivuletParams p, double flow_m3_s, double width_m, double sinSlope, double density, double maxThickness_m, out double thickness_m)
        {
            thickness_m = 0;
            if (flow_m3_s <= 0 || width_m <= 0) return 0;
            double q = flow_m3_s / width_m, s = Math.Max(0, sinSlope);
            if (s < 1e-4) { thickness_m = maxThickness_m; return 0; }
            double mu = p.muHigh_mPas / 1000, h = 0;
            for (int i = 0; i < 30; i++)
            {
                h = Math.Pow(3 * mu * q / (density * 9.81 * s), 1.0 / 3);
                mu = Viscosity_Pa_s(p, density * 9.81 * s * h / mu);
            }
            h = Math.Min(h, maxThickness_m);
            thickness_m = h;
            return h > 0 ? q / h : 0;
        }

        /// <summary>Breite eines Rinnsals (mm) aus dem Blutfluss: wächst mit der dritten Wurzel des Flusses.</summary>
        public static double Width_mm(RivuletParams p, double rate_mL_min)
        {
            if (rate_mL_min <= 0 || p.widthAtRate_mL_min <= 0) return p.widthMin_mm;
            double w = p.widthMax_mm * Math.Pow(rate_mL_min / p.widthAtRate_mL_min, 1.0 / 3);
            return Math.Max(p.widthMin_mm, Math.Min(p.widthMax_mm, w));
        }

        public const int StripColumns = 6;

        /// <summary>
        /// Rinnsal als gewölbter Wulst auf der Haut: Pfad geglättet und alle <paramref name="step"/> neu abgetastet, quer
        /// <see cref="StripColumns"/> Felder mit Linsenprofil (Höhe = 0,42 · halbe Breite, höchstens <paramref name="maxHeight"/>: Benetzung mit etwa
        /// 40° Randwinkel), alle Ecken auf die Haut gelegt. Breite schwankt leicht und nimmt zur Front ab. Maße in Modelleinheiten.
        /// </summary>
        /// <param name="adj">Nachbarn der Hautecken (zum Anlegen an die Haut); null = nur die Pfadecken</param>
        public static void BuildStrip(Rivulet r, float[] pos, float[] normals, float width, List<int>[] adj = null, float step = 0.0022f, float maxHeight = 0.0007f)
        {
            var p = r.Path;
            r.Pos = new float[0]; r.Nrm = new float[0]; r.Across = new float[0]; r.Along = new float[0]; r.Src = new int[0]; r.Triangles = new int[0];
            if (p.Length < 2) return;
            // Hautecken um den Pfad (zwei Ringe), Lage auf der Haut = Tangentialebene der nächsten Ecke
            var cand = new HashSet<int>(p);
            if (adj != null) for (int ring = 0; ring < 2; ring++) foreach (int v in cand.ToArray()) foreach (int w in adj[v]) cand.Add(w);
            var near = cand.ToArray();
            Func<float[], int> Snap = q =>
            {
                int best = near[0]; float bd = float.MaxValue;
                foreach (int v in near) { float dx = pos[3 * v] - q[0], dy = pos[3 * v + 1] - q[1], dz = pos[3 * v + 2] - q[2], d = dx * dx + dy * dy + dz * dz; if (d < bd) { bd = d; best = v; } }
                float h = (q[0] - pos[3 * best]) * normals[3 * best] + (q[1] - pos[3 * best + 1]) * normals[3 * best + 1] + (q[2] - pos[3 * best + 2]) * normals[3 * best + 2];
                for (int j = 0; j < 3; j++) q[j] -= h * normals[3 * best + j];
                return best;
            };
            var pts = p.Select(v => new[] { pos[3 * v], pos[3 * v + 1], pos[3 * v + 2] }).ToList();
            for (int it = 0; it < 14; it++)
            {
                var old = pts.Select(x => (float[])x.Clone()).ToList();
                for (int i = 1; i + 1 < pts.Count; i++) { for (int j = 0; j < 3; j++) pts[i][j] = 0.5f * old[i][j] + 0.25f * (old[i - 1][j] + old[i + 1][j]); if (it % 4 == 3) Snap(pts[i]); }
            }
            var arc = new float[pts.Count]; for (int i = 1; i < arc.Length; i++) arc[i] = arc[i - 1] + (float)Math.Sqrt(Sq(pts[i][0] - pts[i - 1][0]) + Sq(pts[i][1] - pts[i - 1][1]) + Sq(pts[i][2] - pts[i - 1][2]));
            float total = arc[arc.Length - 1]; if (total < 1e-5f) return;
            int n = Math.Max(3, (int)Math.Ceiling(total / step) + 1), C = StripColumns, W = C + 1, k0 = 0; var c = new float[n][]; var src = new int[n];
            for (int i = 0; i < n; i++)
            {
                float a0 = total * i / (n - 1); while (k0 < pts.Count - 2 && arc[k0 + 1] < a0) k0++;
                float u = Math.Min(1, Math.Max(0, (a0 - arc[k0]) / Math.Max(1e-9f, arc[k0 + 1] - arc[k0])));
                c[i] = new[] { pts[k0][0] + (pts[k0 + 1][0] - pts[k0][0]) * u, pts[k0][1] + (pts[k0 + 1][1] - pts[k0][1]) * u, pts[k0][2] + (pts[k0 + 1][2] - pts[k0][2]) * u };
                src[i] = Snap(c[i]);
            }
            r.Pos = new float[3 * W * n]; r.Nrm = new float[3 * W * n]; r.Across = new float[W * n]; r.Along = new float[W * n]; r.Src = new int[W * n];
            for (int i = 0; i < n; i++)
            {
                int a = Math.Max(0, i - 2), b = Math.Min(n - 1, i + 2); float along = i / (float)(n - 1), sm = along * total;
                var t = new[] { c[b][0] - c[a][0], c[b][1] - c[a][1], c[b][2] - c[a][2] };
                // Normale über drei Nachbarpunkte gemittelt: weiche Lichter statt Facetten
                var nv = new float[3]; for (int q = a; q <= b; q++) for (int j = 0; j < 3; j++) nv[j] += normals[3 * src[q] + j]; Unit(nv);
                var side = Cross(nv, t); Unit(side);
                float half = width / 2 * (1 - 0.35f * along * along) * (0.82f + 0.36f * Wave(sm / 0.011f, src[0])), h0 = Math.Min(0.42f * half, maxHeight);
                for (int k = 0; k < W; k++)
                {
                    float x = 2f * k / C - 1; int o = W * i + k; var q = new float[3];
                    for (int j = 0; j < 3; j++) q[j] = c[i][j] + x * half * side[j];
                    int sv = Snap(q); float h = h0 * (1 - x * x), slope = -2 * h0 * x / half; var m = new float[3];
                    for (int j = 0; j < 3; j++) { r.Pos[3 * o + j] = q[j] + h * nv[j]; m[j] = nv[j] - slope * side[j]; }
                    Unit(m); for (int j = 0; j < 3; j++) r.Nrm[3 * o + j] = m[j];
                    r.Across[o] = k / (float)C; r.Along[o] = along; r.Src[o] = sv;
                }
            }
            // Umlaufsinn: quer × längs zeigt nach außen (side = n × t)
            var tris = new List<int>();
            for (int i = 0; i < n - 1; i++)
                for (int k = 0; k < C; k++) { int a = W * i + k, b = a + 1, d = a + W, e = d + 1; tris.AddRange(new[] { a, d, b, b, d, e }); }
            r.Triangles = tris.ToArray();
            for (int t = 0; t < r.Triangles.Length; t += 3)
            {
                int i0 = r.Triangles[t], i1 = r.Triangles[t + 1], i2 = r.Triangles[t + 2];
                var e1 = new[] { r.Pos[3 * i1] - r.Pos[3 * i0], r.Pos[3 * i1 + 1] - r.Pos[3 * i0 + 1], r.Pos[3 * i1 + 2] - r.Pos[3 * i0 + 2] };
                var e2 = new[] { r.Pos[3 * i2] - r.Pos[3 * i0], r.Pos[3 * i2 + 1] - r.Pos[3 * i0 + 1], r.Pos[3 * i2 + 2] - r.Pos[3 * i0 + 2] };
                var fn = Cross(e1, e2);
                if (fn[0] * r.Nrm[3 * i0] + fn[1] * r.Nrm[3 * i0 + 1] + fn[2] * r.Nrm[3 * i0 + 2] < 0) { r.Triangles[t + 1] = i2; r.Triangles[t + 2] = i1; }
            }
        }

        static float Sq(float x) => x * x;
        static void Unit(float[] v) { float l = (float)Math.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]); if (l > 1e-12f) { v[0] /= l; v[1] /= l; v[2] /= l; } }
        /// <summary>Stetige Zufallsfolge 0..1.</summary>
        static float Wave(float x, int seed)
        {
            int i = (int)Math.Floor(x); float f = x - i; f = f * f * (3 - 2 * f);
            Func<int, float> h = k => { unchecked { uint v = (uint)(k * 374761393 + seed * 668265263); v = (v ^ (v >> 13)) * 1274126177u; return ((v ^ (v >> 16)) & 0xffffff) / 16777215f; } };
            return h(i) * (1 - f) + h(i + 1) * f;
        }

        static float Dist(float[] p, int a, int b)
        {
            float dx = p[3 * a] - p[3 * b], dy = p[3 * a + 1] - p[3 * b + 1], dz = p[3 * a + 2] - p[3 * b + 2];
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        static float[] Cross(float[] a, float[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
    }
}
