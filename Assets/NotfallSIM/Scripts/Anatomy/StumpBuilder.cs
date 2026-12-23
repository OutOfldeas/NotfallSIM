using System;
using System.Collections.Generic;
using System.Linq;

namespace NotfallSIM.Anatomy
{
    /// <summary>Querschnitt durch das Anatomiemodell als Karte: Gewebeart je Bildpunkt und Abstand zur nächsten Gewebegrenze.</summary>
    public class SectionMap
    {
        public int Size; public double Pixel;              // Bildpunkte je Seite, Kantenlänge (Modelleinheiten)
        public double[] Origin, U, V, N;                    // Ecke der Karte, Achsen in der Ebene, Normale (distal)
        public byte[] Kind;                                 // SectionKind
        public byte[] Part;                                 // Zufallszahl der Struktur (Muskel), 0..255
        public float[] Edge;                                // Abstand zur nächsten Grenze (Modelleinheiten)
        public List<(string Label, string Layer, double[] Center, double Radius)> Vessels = new List<(string, string, double[], double)>();
        public string[] Muscles = new string[0];
    }

    public enum SectionKind : byte { Fat = 0, Muscle = 1, Septum = 2, Bone = 3, Vessel = 4, Nerve = 5 }

    /// <summary>Oberfläche des Stumpfs: Netz in Modellkoordinaten mit Herkunftsecke der Haut je Ecke.</summary>
    public class StumpMesh
    {
        public float[] Pos; public int[] Src, Tris; public float[] SkinDistance;   // Abstand vom Hautrand entlang der Fläche
        public SectionMap Map;
    }

    /// <summary>
    /// Amputationsstumpf aus dem echten Querschnitt des Anatomiemodells (ohne Unity, getestet): Die Netze der Muskeln, Knochen,
    /// Gefäße und Nerven werden mit der Amputationsebene geschnitten; daraus entsteht eine Karte der Gewebearten. Die Fläche ist nicht
    /// eben: Muskeln ziehen sich verschieden weit zurück und wölben sich, das Fett quillt, der Rand ist gezackt (traumatische
    /// Amputation, keine Operation). Höhen: Darstellungsannahmen im Millimeter- bis Zentimeterbereich.
    /// </summary>
    public static class StumpBuilder
    {
        // ---------------------------------------------------------------- Schnitt durch ein Netz

        /// <summary>Geschlossene Schnittlinien eines Netzes mit der Ebene (o, n), als Punktfolgen im Raum.</summary>
        public static List<List<double[]>> Slice(float[] pos, int[] idx, double[] o, double[] n)
        {
            int nv = pos.Length / 3; var f = new double[nv];
            for (int i = 0; i < nv; i++) { f[i] = (pos[3 * i] - o[0]) * n[0] + (pos[3 * i + 1] - o[1]) * n[1] + (pos[3 * i + 2] - o[2]) * n[2]; if (Math.Abs(f[i]) < 1e-8) f[i] = 1e-8; }
            var pts = new Dictionary<long, double[]>(); var next = new Dictionary<long, long>();
            Func<int, int, long> X = (a, b) =>
            {
                long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (!pts.ContainsKey(k)) { double t = f[a] / (f[a] - f[b]); pts[k] = new[] { pos[3 * a] + (pos[3 * b] - pos[3 * a]) * t, pos[3 * a + 1] + (pos[3 * b + 1] - pos[3 * a + 1]) * t, pos[3 * a + 2] + (pos[3 * b + 2] - pos[3 * a + 2]) * t }; }
                return k;
            };
            for (int t = 0; t + 2 < idx.Length; t += 3)
            {
                int a = idx[t], b = idx[t + 1], c = idx[t + 2]; bool sa = f[a] > 0, sb = f[b] > 0, sc = f[c] > 0; if (sa == sb && sb == sc) continue;
                // gerichtete Kante: immer von der Kante „+ nach −“ zur Kante „− nach +“, dadurch gleicher Umlaufsinn
                long from = 0, to = 0; var tri = new[] { a, b, c };
                for (int j = 0; j < 3; j++) { int p = tri[j], q = tri[(j + 1) % 3]; if (f[p] > 0 == f[q] > 0) continue; if (f[p] > 0) from = X(p, q); else to = X(p, q); }
                next[from] = to;
            }
            var loops = new List<List<double[]>>(); var seen = new HashSet<long>();
            foreach (var s in next.Keys.ToArray())
            {
                if (seen.Contains(s)) continue; var l = new List<double[]>(); long k = s;
                while (seen.Add(k)) { l.Add(pts[k]); if (!next.TryGetValue(k, out k)) break; }
                if (l.Count >= 3) loops.Add(l);
            }
            return loops;
        }

        // ---------------------------------------------------------------- Karte

        /// <param name="rim">Hautrand (Modellkoordinaten), legt Ausschnitt fest</param>
        /// <param name="segments">nur Teile, die (auch) zu diesen Segmenten gehören; null = alle</param>
        public static SectionMap Section(AnatomyData data, double[] o, double[] n, IList<double[]> rim, HashSet<int> segments, int size = 320)
        {
            Basis(n, out var u, out var v); var m = new SectionMap { Size = size, U = u, V = v, N = n };
            double lu = double.MaxValue, hu = double.MinValue, lv = double.MaxValue, hv = double.MinValue;
            foreach (var p in rim) { double a = Dot(Sub(p, o), u), b = Dot(Sub(p, o), v); lu = Math.Min(lu, a); hu = Math.Max(hu, a); lv = Math.Min(lv, b); hv = Math.Max(hv, b); }
            double w = Math.Max(hu - lu, hv - lv) + 0.012; m.Pixel = w / size;
            m.Origin = Add(Add(o, u, (lu + hu - w) / 2), v, (lv + hv - w) / 2);
            m.Kind = new byte[size * size]; m.Part = new byte[size * size]; var names = new List<string>();
            // Reihenfolge: Muskeln, dann Knochen, Gefäße, Nerven (liegen darin oder darüber)
            foreach (var layer in new[] { "muscle", "bone", "nerve", "vein", "artery" })
                foreach (var md in data.Meshes)
                {
                    if (md.Info == null || md.Info.layer != layer || md.Positions == null || md.Info.name == null) continue;
                    Crash.MeshPick.Bounds(md.Positions, out var mn, out var mx);
                    var c = Add(Add(m.Origin, u, w / 2), v, w / 2); bool far = false; for (int j = 0; j < 3; j++) far |= mn[j] > c[j] + w * 0.75 || mx[j] < c[j] - w * 0.75;
                    if (far || segments != null && !(md.Info.weights && md.Bones != null) && layer == "bone" && !segments.Contains(md.Info.segment)) continue;
                    var loops = Slice(md.Positions, md.Indices, o, n); if (loops.Count == 0) continue;
                    var kind = layer == "muscle" ? SectionKind.Muscle : layer == "bone" ? SectionKind.Bone : layer == "nerve" ? SectionKind.Nerve : SectionKind.Vessel;
                    byte part = (byte)(40 + 53 * names.Count % 200); int hit = 0;
                    foreach (var l in loops) hit += Fill(m, l, (byte)kind, part);
                    if (hit == 0) continue; if (layer == "muscle") names.Add(string.IsNullOrEmpty(md.Info.label) ? md.Info.name : md.Info.label);
                    if (layer == "artery" || layer == "vein" || layer == "nerve")
                        foreach (var l in loops)
                        {
                            var ctr = new double[3]; foreach (var p in l) for (int j = 0; j < 3; j++) ctr[j] += p[j] / l.Count; double area = 0;
                            for (int i = 0; i < l.Count; i++) { var p = Sub(l[i], ctr); var q = Sub(l[(i + 1) % l.Count], ctr); area += Dot(Cross(p, q), n) / 2; }
                            if (Math.Abs(area) > 1e-7) m.Vessels.Add((string.IsNullOrEmpty(md.Info.label) ? md.Info.name : md.Info.label, layer, ctr, Math.Sqrt(Math.Abs(area) / Math.PI)));
                        }
                }
            m.Muscles = names.Distinct().ToArray();
            // Bindegewebe: Fett in schmalen Spalten (< 3 mm) zwischen Muskeln und Knochen ist Septum bzw. Faszie
            var d = Distance(m.Kind, size, k => k == (byte)SectionKind.Muscle || k == (byte)SectionKind.Bone); int r = (int)Math.Round(0.0011 / m.Pixel);
            for (int i = 0; i < m.Kind.Length; i++) if (m.Kind[i] == 0 && d[i] <= Math.Max(1, r)) m.Kind[i] = (byte)SectionKind.Septum;
            // Abstand zur Grenze der Art bzw. Struktur
            var diff = new bool[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int i = y * size + x; bool e = false;
                    if (x + 1 < size) e |= m.Kind[i] != m.Kind[i + 1] || m.Part[i] != m.Part[i + 1]; if (y + 1 < size) e |= m.Kind[i] != m.Kind[i + size] || m.Part[i] != m.Part[i + size]; diff[i] = e;
                }
            var ed = Distance(diff, size); m.Edge = new float[size * size]; for (int i = 0; i < ed.Length; i++) m.Edge[i] = (float)(ed[i] * m.Pixel);
            return m;
        }

        /// <summary>Vieleck in die Karte füllen (gerade/ungerade, Bildzeile für Bildzeile). Gibt die Zahl der Bildpunkte zurück.</summary>
        static int Fill(SectionMap m, List<double[]> loop, byte kind, byte part)
        {
            int S = m.Size, count = 0; var a = loop.Select(p => new[] { Dot(Sub(p, m.Origin), m.U) / m.Pixel - 0.5, Dot(Sub(p, m.Origin), m.V) / m.Pixel - 0.5 }).ToArray();
            int y0 = Math.Max(0, (int)Math.Floor(a.Min(p => p[1]))), y1 = Math.Min(S - 1, (int)Math.Ceiling(a.Max(p => p[1]))); var xs = new List<double>();
            for (int y = y0; y <= y1; y++)
            {
                xs.Clear();
                for (int i = 0; i < a.Length; i++) { var p = a[i]; var q = a[(i + 1) % a.Length]; if (p[1] > y == q[1] > y) continue; xs.Add(p[0] + (q[0] - p[0]) * (y - p[1]) / (q[1] - p[1])); }
                xs.Sort();
                for (int k = 0; k + 1 < xs.Count; k += 2) for (int x = Math.Max(0, (int)Math.Ceiling(xs[k])); x <= xs[k + 1] && x < S; x++) { m.Kind[y * S + x] = kind; m.Part[y * S + x] = part; count++; }
            }
            return count;
        }

        static float[] Distance(byte[] k, int s, Func<byte, bool> on) { var b = new bool[k.Length]; for (int i = 0; i < k.Length; i++) b[i] = on(k[i]); return Distance(b, s); }

        /// <summary>Abstand (Bildpunkte) zum nächsten gesetzten Punkt; zwei Durchgänge mit Nachbarversatz (Danielsson).</summary>
        static float[] Distance(bool[] on, int s)
        {
            var dx = new int[s * s]; var dy = new int[s * s]; const int Far = 9999; for (int i = 0; i < on.Length; i++) { dx[i] = dy[i] = on[i] ? 0 : Far; }
            Action<int, int, int, int> Try = (x, y, ox, oy) =>
            {
                int xx = x + ox, yy = y + oy; if (xx < 0 || yy < 0 || xx >= s || yy >= s) return; int i = y * s + x, j = yy * s + xx; if (dx[j] == Far) return; int ax = dx[j] + ox, ay = dy[j] + oy;
                if (dx[i] == Far || ax * ax + ay * ay < dx[i] * dx[i] + dy[i] * dy[i]) { dx[i] = ax; dy[i] = ay; }
            };
            for (int y = 0; y < s; y++) { for (int x = 0; x < s; x++) { Try(x, y, -1, 0); Try(x, y, 0, -1); Try(x, y, -1, -1); Try(x, y, 1, -1); } for (int x = s - 1; x >= 0; x--) Try(x, y, 1, 0); }
            for (int y = s - 1; y >= 0; y--) { for (int x = s - 1; x >= 0; x--) { Try(x, y, 1, 0); Try(x, y, 0, 1); Try(x, y, 1, 1); Try(x, y, -1, 1); } for (int x = 0; x < s; x++) Try(x, y, -1, 0); }
            var d = new float[s * s]; for (int i = 0; i < d.Length; i++) d[i] = dx[i] == Far ? s : (float)Math.Sqrt((double)dx[i] * dx[i] + (double)dy[i] * dy[i]); return d;
        }

        /// <summary>Art, Struktur und Grenzabstand an einem Raumpunkt (senkrecht auf die Karte).</summary>
        public static SectionKind At(SectionMap m, double[] p, out byte part, out double edge)
        {
            int x = (int)(Dot(Sub(p, m.Origin), m.U) / m.Pixel), y = (int)(Dot(Sub(p, m.Origin), m.V) / m.Pixel); x = Math.Max(0, Math.Min(m.Size - 1, x)); y = Math.Max(0, Math.Min(m.Size - 1, y));
            int i = y * m.Size + x; part = m.Part[i]; edge = m.Edge[i]; return (SectionKind)m.Kind[i];
        }

        // ---------------------------------------------------------------- Fläche

        /// <summary>Randkanten der verbleibenden Haut zu einem geschlossenen Ring ordnen (längster Ring; kleine Inseln am Riss entfallen).</summary>
        /// <param name="edges">Kanten (a, b) in Laufrichtung (<see cref="SkinMarks.Amputation.RimEdges"/>)</param>
        public static List<int> Rim(int[] edges)
        {
            var next = new Dictionary<int, int>(); for (int i = 0; i + 1 < edges.Length; i += 2) next[edges[i]] = edges[i + 1];
            var best = new List<int>(); var seen = new HashSet<int>();
            foreach (int s in next.Keys.ToArray())
            {
                if (seen.Contains(s)) continue; var l = new List<int>(); int v = s; while (seen.Add(v)) { l.Add(v); if (!next.TryGetValue(v, out v)) break; }
                if (l.Count > best.Count) best = l;
            }
            return best;
        }

        /// <summary>
        /// Fläche zwischen dem Hautrand: Ringe vom Rand zur Mitte (Abstand etwa <paramref name="step"/>), Höhe je Ecke aus dem Gewebe.
        /// Der Umlaufsinn des Rings folgt dem Netz; die Fläche zeigt nach distal.
        /// </summary>
        public static StumpMesh Surface(SectionMap m, float[] pos, IList<int> rim, float scale, double step = 0.0016)
        {
            int n = rim.Count; if (n < 8) return null; step /= scale; double mm = 0.001 / scale;
            var R = rim.Select(v => new double[] { pos[3 * v], pos[3 * v + 1], pos[3 * v + 2] }).ToArray(); var c = new double[3]; foreach (var p in R) for (int j = 0; j < 3; j++) c[j] += p[j] / n;
            double mean = R.Average(p => Math.Sqrt(Dot(Sub(p, c), Sub(p, c)))); int rings = Math.Max(8, (int)(mean / step)); var N = m.N; double h0 = Dot(Sub(c, m.Origin), N);
            var P = new List<float>(); var S = new List<int>(); var D = new List<float>(); var T = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                double q = (double)r / rings; int cnt = r == rings ? 1 : n;
                for (int i = 0; i < cnt; i++)
                {
                    var a = R[i]; double rad = Math.Sqrt(Dot(Sub(a, c), Sub(a, c))); var p = new double[3]; for (int j = 0; j < 3; j++) p[j] = a[j] + (c[j] - a[j]) * q;
                    double dist = q * rad, hr = Dot(Sub(a, m.Origin), N) - h0;                                       // Abstand vom Hautrand, Zackung des Rands
                    var kind = At(m, p, out byte part, out double e); double x = Dot(Sub(p, m.Origin), m.U) / mm, y = Dot(Sub(p, m.Origin), m.V) / mm;
                    double rnd = part / 255.0, h = 0, smooth = Math.Min(1, e / (2.4 * mm)); smooth = smooth * smooth * (3 - 2 * smooth);
                    if (kind == SectionKind.Muscle) h = ((-9 + 13 * rnd) * smooth + 2.6 * Math.Sqrt(Math.Min(1, e / (6 * mm)))) * mm;     // zurückgezogen, Bauch gewölbt
                    else if (kind == SectionKind.Fat) h = (1.2 * Math.Min(1, dist / (3 * mm)) + 1.8 * Noise(x * 0.24, y * 0.24, 3)) * mm;
                    else if (kind == SectionKind.Septum) h = -2.2 * mm;
                    else if (kind == SectionKind.Bone) h = -3.0 * mm;
                    h += (3.4 * (Noise(x * 0.055, y * 0.055, 1) - 0.5) + 2.0 * (Noise(x * 0.17, y * 0.17, 2) - 0.5)) * mm * Math.Min(1, dist / (5 * mm));
                    double skin = Math.Min(1, dist / (2.2 * mm)); h = h * skin - 0.9 * mm * Math.Sin(Math.PI * Math.Min(1, dist / (4 * mm)));   // Hautkante leicht erhaben
                    double keep = Math.Exp(-dist / (9 * mm)), cur = Dot(Sub(p, m.Origin), N) - h0;                       // Zackung läuft nach innen aus
                    double target = hr * keep + h; for (int j = 0; j < 3; j++) p[j] += N[j] * (target - cur);
                    P.Add((float)p[0]); P.Add((float)p[1]); P.Add((float)p[2]); S.Add(rim[i]); D.Add((float)dist);
                }
            }
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < n; i++)
                {
                    int a = r * n + i, b = r * n + (i + 1) % n;
                    if (r + 1 == rings) { T.AddRange(new[] { b, a, rings * n }); continue; }
                    int d = a + n, e = b + n; T.AddRange(new[] { b, a, d, b, d, e });
                }
            // nach distal ausrichten
            double sum = 0; for (int t = 0; t < T.Count; t += 3) { Func<int, double[]> G = i => new double[] { P[3 * i], P[3 * i + 1], P[3 * i + 2] }; sum += Dot(Cross(Sub(G(T[t + 1]), G(T[t])), Sub(G(T[t + 2]), G(T[t]))), N); }
            if (sum < 0) for (int t = 0; t < T.Count; t += 3) { int q = T[t + 1]; T[t + 1] = T[t + 2]; T[t + 2] = q; }
            return new StumpMesh { Pos = P.ToArray(), Src = S.ToArray(), SkinDistance = D.ToArray(), Tris = T.ToArray(), Map = m };
        }

        /// <summary>
        /// Gefäß- oder Nervenstumpf: Röhre aus der Ebene heraus, leicht gebogen, offenes Lumen (Gefäß) bzw. ausgefranstes Ende (Nerv).
        /// Gibt Ecken, Dreiecke und Gewebeart (2 Bindegewebe) zurück; Innenfläche Art 5 (dunkel, blutgefüllt).
        /// </summary>
        public static BoneEnd Tube(double[] center, double[] axis, double radius, double length, bool hollow, int seed)
        {
            Basis(axis, out var u, out var v); var rnd = new Random(seed); double bend = (rnd.NextDouble() - 0.5) * 1.2, dir = rnd.NextDouble() * 6.283; const int K = 7, S = 12;
            var p = new List<float>(); var k = new List<float>(); var t = new List<int>();
            Func<double, double[]> C = q => Add(Add(center, axis, length * (q - 0.35)), Add(Mul(u, Math.Cos(dir)), v, Math.Sin(dir)), bend * length * q * q * 0.5);
            Action<double, double, float> Ring = (q, r, kind) => { var c = C(q); for (int s = 0; s < S; s++) { double a = 2 * Math.PI * s / S, w = r * (1 + 0.12 * Math.Sin(3 * a + seed)); var x = Add(Add(c, u, Math.Cos(a) * w), v, Math.Sin(a) * w); p.Add((float)x[0]); p.Add((float)x[1]); p.Add((float)x[2]); k.Add(kind); } };
            for (int i = 0; i <= K; i++) Ring((double)i / K, radius * (hollow && i == K ? 1.10 : 1), 2);
            int rings = K + 1;
            if (hollow) { Ring(1.0, radius * 0.66, 2); Ring(0.94, radius * 0.60, 5); Ring(0.70, radius * 0.5, 5); rings += 3; } else { Ring(1.03, radius * 0.6, 2); rings++; }
            for (int r = 0; r + 1 < rings; r++) for (int s = 0; s < S; s++) { int a = r * S + s, b = r * S + (s + 1) % S; t.AddRange(new[] { a, b, a + S, a + S, b, b + S }); }
            int ci = p.Count / 3; var cc = C(hollow ? 0.70 : 1.05); p.Add((float)cc[0]); p.Add((float)cc[1]); p.Add((float)cc[2]); k.Add(hollow ? 5 : 2);
            for (int s = 0; s < S; s++) t.AddRange(new[] { (rings - 1) * S + s, (rings - 1) * S + (s + 1) % S, ci });
            return new BoneEnd { Positions = p.ToArray(), Indices = t.ToArray(), Kind = k.ToArray() };
        }

        // ---------------------------------------------------------------- Kleinzeug

        static double Noise(double x, double y, int seed)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(y); double u = x - i, v = y - j; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
            Func<int, int, double> h = (a, b) => { unchecked { uint k = (uint)(a * 374761393 + b * 668265263 + seed * 974711); k = (k ^ (k >> 13)) * 1274126177u; return ((k ^ (k >> 16)) & 0xffffff) / 16777215.0; } };
            return (h(i, j) * (1 - u) + h(i + 1, j) * u) * (1 - v) + (h(i, j + 1) * (1 - u) + h(i + 1, j + 1) * u) * v;
        }

        static void Basis(double[] n, out double[] u, out double[] v)
        {
            var a = Math.Abs(n[1]) < 0.9 ? new double[] { 0, 1, 0 } : new double[] { 1, 0, 0 }; u = Cross(a, n); double l = Math.Sqrt(Dot(u, u)); u = Mul(u, 1 / l); v = Cross(n, u);
        }
        static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        static double[] Sub(double[] a, double[] b) => new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };
        static double[] Add(double[] a, double[] b, double s) => new[] { a[0] + b[0] * s, a[1] + b[1] * s, a[2] + b[2] * s };
        static double[] Mul(double[] a, double s) => new[] { a[0] * s, a[1] * s, a[2] * s };
        static double[] Cross(double[] a, double[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
    }
}
