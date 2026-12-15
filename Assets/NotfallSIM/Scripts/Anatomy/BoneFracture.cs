using System;
using System.Collections.Generic;
using System.Linq;

namespace NotfallSIM.Anatomy
{
    /// <summary>Form der Bruchfläche (AO: einfache Frakturen A1 spiral, A2 schräg ≥ 30°, A3 quer &lt; 30°).</summary>
    public enum FracturePattern { Transverse, Oblique, Spiral }

    /// <summary>Ein Knochenstück nach dem Teilen: Ecken (Modellraum) und Dreiecke, Bruchfläche bereits verschlossen.</summary>
    public class BonePiece
    {
        public float[] Positions;   // x,y,z je Ecke
        public int[] Indices;
        public int CapTriangles;    // davon Bruchfläche (am Ende angehängt)
        public int VertexCount => Positions.Length / 3;
    }

    /// <summary>
    /// Teilt ein Knochennetz (BodyParts3D) an einer gezackten Bruchfläche in ein proximales und ein distales Stück und
    /// verschließt die Bruchenden (ohne Unity, getestet). Die Bruchfläche ist eine Ebene quer zur Knochenachse, für
    /// Schrägfrakturen um <see cref="ObliqueAngle_deg"/> gekippt, für Spiralfrakturen eine Schraubenfläche; dazu eine Zackung
    /// von einigen Millimetern (Darstellung, keine Bruchmechanik).
    /// </summary>
    public static class BoneFracture
    {
        public const float ObliqueAngle_deg = 40f;
        /// <summary>Steigung der Spiralfraktur: eine halbe Windung auf dieser Länge (m).</summary>
        public const float SpiralHalfTurn_m = 0.07f;
        public const float Jag_m = 0.003f;

        /// <summary>
        /// Abstand zur Bruchfläche (&gt; 0 distal). <paramref name="axis"/>: Einheitsvektor proximal → distal;
        /// <paramref name="side"/>: Einheitsvektor quer dazu (Kipprichtung der Schrägfraktur, Bezug der Spirale).
        /// </summary>
        public static float Signed(float[] p, float[] pivot, float[] axis, float[] side, FracturePattern pattern, float scale, float seed)
        {
            float dx = p[0] - pivot[0], dy = p[1] - pivot[1], dz = p[2] - pivot[2];
            float along = dx * axis[0] + dy * axis[1] + dz * axis[2];
            float sx = dx * side[0] + dy * side[1] + dz * side[2];
            var third = Cross(axis, side);
            float tx = dx * third[0] + dy * third[1] + dz * third[2];
            float f = along;
            if (pattern == FracturePattern.Oblique) f = along - sx * (float)Math.Tan(ObliqueAngle_deg * Math.PI / 180);
            else if (pattern == FracturePattern.Spiral) f = along - (float)(Math.Atan2(tx, sx) / Math.PI) * SpiralHalfTurn_m / scale;
            // Zackung: zwei Frequenzen um die Achse und entlang der Fläche
            double ang = Math.Atan2(tx, sx);
            float jag = (float)(0.6 * Math.Sin(7 * ang + seed) + 0.4 * Math.Sin(17 * ang + 2.3 * seed + 40 * sx * scale)) * Jag_m / scale;
            return f + jag;
        }

        /// <summary>
        /// Unterteilt nur die Dreiecke nahe der Bruchfläche (Abstand &lt; <paramref name="band"/>) in vier, so oft wie
        /// <paramref name="levels"/>; Nachbardreiecke mit einer geteilten Kante werden mitgeteilt (in zwei bzw. drei), damit
        /// keine Risse entstehen. Die Knochennetze haben Kanten von etwa 1 cm — ohne Unterteilung folgt die Bruchlinie den Dreiecken.
        /// </summary>
        public static (float[] pos, int[] idx) Refine(float[] pos, int[] idx, Func<float[], float> signed, float band, int levels)
        {
            var P = new List<float>(pos); var I = new List<int>(idx);
            for (int l = 0; l < levels; l++)
            {
                var mid = new Dictionary<long, int>();
                Func<int, int, int> M = (a, b) =>
                {
                    long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (mid.TryGetValue(k, out int m)) return m;
                    m = P.Count / 3;
                    P.Add((P[3 * a] + P[3 * b]) / 2); P.Add((P[3 * a + 1] + P[3 * b + 1]) / 2); P.Add((P[3 * a + 2] + P[3 * b + 2]) / 2);
                    mid[k] = m; return m;
                };
                // 1) Kanten nahe der Fläche markieren
                var split = new HashSet<long>();
                Func<int, float> d = v => Math.Abs(signed(new[] { P[3 * v], P[3 * v + 1], P[3 * v + 2] }));
                for (int t = 0; t < I.Count / 3; t++)
                {
                    int a = I[3 * t], b = I[3 * t + 1], c = I[3 * t + 2];
                    if (Math.Min(d(a), Math.Min(d(b), d(c))) > band) continue;
                    foreach (var e in new[] { (a, b), (b, c), (c, a) }) split.Add(EKey(e.Item1, e.Item2));
                }
                // 2) je Dreieck nach Zahl der geteilten Kanten
                var R = new List<int>(I.Count * 2);
                for (int t = 0; t < I.Count / 3; t++)
                {
                    int a = I[3 * t], b = I[3 * t + 1], c = I[3 * t + 2];
                    bool ab = split.Contains(EKey(a, b)), bc = split.Contains(EKey(b, c)), ca = split.Contains(EKey(c, a));
                    int cnt = (ab ? 1 : 0) + (bc ? 1 : 0) + (ca ? 1 : 0);
                    if (cnt == 0) { R.Add(a); R.Add(b); R.Add(c); continue; }
                    if (cnt == 3)
                    {
                        int x = M(a, b), y = M(b, c), z = M(c, a);
                        R.AddRange(new[] { a, x, z, x, b, y, z, y, c, x, y, z });
                        continue;
                    }
                    // eine oder zwei geteilte Kanten: so drehen, dass ab geteilt ist
                    for (int r = 0; r < 3 && !ab; r++) { int tmp = a; a = b; b = c; c = tmp; ab = split.Contains(EKey(a, b)); bc = split.Contains(EKey(b, c)); ca = split.Contains(EKey(c, a)); }
                    if (cnt == 1) { int x = M(a, b); R.AddRange(new[] { a, x, c, x, b, c }); }
                    else if (bc) { int x = M(a, b), y = M(b, c); R.AddRange(new[] { a, x, c, x, y, c, x, b, y }); }
                    else { int x = M(a, b), z = M(c, a); R.AddRange(new[] { a, x, z, x, b, c, x, c, z }); }
                }
                I = R;
            }
            return (P.ToArray(), I.ToArray());
        }

        static long EKey(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

        /// <summary>Teilt das Netz; Dreiecke nach der Lage ihres Schwerpunkts. Gibt (proximal, distal) zurück.</summary>
        public static (BonePiece proximal, BonePiece distal) Split(float[] pos, int[] idx, float[] pivot, float[] axis, float[] side,
                                                                   FracturePattern pattern, float scale, float seed = 1)
        {
            // nahe der Fläche fein unterteilen (Kanten ≈ 2,5 mm statt 1 cm), damit die Zackung sichtbar wird
            var refined = Refine(pos, idx, q => Signed(q, pivot, axis, side, pattern, scale, seed), 0.012f / scale, 2);
            pos = refined.pos; idx = refined.idx;
            var tris = new List<int>[2] { new List<int>(), new List<int>() };
            for (int t = 0; t < idx.Length / 3; t++)
            {
                var c = new float[3];
                for (int k = 0; k < 3; k++) for (int j = 0; j < 3; j++) c[j] += pos[3 * idx[3 * t + k] + j] / 3;
                int s = Signed(c, pivot, axis, side, pattern, scale, seed) > 0 ? 1 : 0;
                tris[s].Add(idx[3 * t]); tris[s].Add(idx[3 * t + 1]); tris[s].Add(idx[3 * t + 2]);
            }
            return (Build(pos, tris[0], pivot, axis, outward: Neg(axis)), Build(pos, tris[1], pivot, axis, outward: axis));
        }

        /// <summary>Stück aus den Dreiecken: Ecken neu nummeriert, Ränder (Kanten mit nur einem Dreieck) mit einem Fächer zum
        /// Randmittelpunkt verschlossen, der leicht nach außen versetzt wird (unebene Bruchfläche).</summary>
        static BonePiece Build(float[] pos, List<int> tris, float[] pivot, float[] axis, float[] outward)
        {
            var map = new Dictionary<int, int>();
            var p = new List<float>();
            var ind = new List<int>(tris.Count);
            foreach (int v in tris)
            {
                if (!map.TryGetValue(v, out int m)) { m = map.Count; map[v] = m; p.Add(pos[3 * v]); p.Add(pos[3 * v + 1]); p.Add(pos[3 * v + 2]); }
                ind.Add(m);
            }
            int body = ind.Count / 3;
            foreach (var loop in BoundaryLoops(ind))
            {
                if (loop.Count < 3) continue;
                var c = new float[3];
                foreach (int v in loop) for (int j = 0; j < 3; j++) c[j] += p[3 * v + j] / loop.Count;
                // Mittelpunkt leicht hinaus (Fragmentspitze), Größe aus dem Randumfang
                float perim = 0;
                for (int i = 0; i < loop.Count; i++) perim += Dist(p, loop[i], loop[(i + 1) % loop.Count]);
                for (int j = 0; j < 3; j++) c[j] += outward[j] * perim * 0.04f;
                int ci = p.Count / 3; p.AddRange(c);
                // Umlaufsinn: Randkanten laufen im Netz a→b; für das Loch-Dreieck gilt b→a, also (b, a, Mitte)
                for (int i = 0; i < loop.Count; i++)
                {
                    int a = loop[i], b = loop[(i + 1) % loop.Count];
                    ind.Add(b); ind.Add(a); ind.Add(ci);
                }
            }
            return new BonePiece { Positions = p.ToArray(), Indices = ind.ToArray(), CapTriangles = ind.Count / 3 - body };
        }

        /// <summary>Geschlossene Randzüge (gerichtete Kanten a→b, die kein Dreieck als b→a hat), in Laufrichtung.</summary>
        public static List<List<int>> BoundaryLoops(IList<int> ind)
        {
            var directed = new HashSet<long>();
            for (int t = 0; t < ind.Count / 3; t++)
                for (int k = 0; k < 3; k++) directed.Add(Key(ind[3 * t + k], ind[3 * t + (k + 1) % 3]));
            var next = new Dictionary<int, int>();
            for (int t = 0; t < ind.Count / 3; t++)
                for (int k = 0; k < 3; k++)
                {
                    int a = ind[3 * t + k], b = ind[3 * t + (k + 1) % 3];
                    if (!directed.Contains(Key(b, a)) && !next.ContainsKey(a)) next[a] = b;
                }
            var loops = new List<List<int>>();
            var seen = new HashSet<int>();
            foreach (int start in next.Keys.ToList())
            {
                if (seen.Contains(start)) continue;
                var loop = new List<int>();
                int v = start;
                while (!seen.Contains(v) && next.ContainsKey(v)) { seen.Add(v); loop.Add(v); v = next[v]; }
                if (v == start && loop.Count >= 3) loops.Add(loop);
            }
            return loops;
        }

        /// <summary>Teil eines Stücks nahe der Bruchstelle (Abstand zur Fläche &lt; <paramref name="length"/>): das Knochenende, das
        /// bei der offenen Fraktur durch die Haut ragt. Ränder bleiben offen (sie liegen im Körper).</summary>
        public static BonePiece EndPiece(BonePiece piece, float[] pivot, float[] axis, float length, bool distalSide)
        {
            var keep = new List<int>();
            for (int t = 0; t < piece.Indices.Length / 3; t++)
            {
                bool all = true;
                for (int k = 0; k < 3; k++)
                {
                    int v = piece.Indices[3 * t + k];
                    float a = (piece.Positions[3 * v] - pivot[0]) * axis[0] + (piece.Positions[3 * v + 1] - pivot[1]) * axis[1] + (piece.Positions[3 * v + 2] - pivot[2]) * axis[2];
                    if ((distalSide ? a : -a) > length) { all = false; break; }
                }
                if (all) { keep.Add(piece.Indices[3 * t]); keep.Add(piece.Indices[3 * t + 1]); keep.Add(piece.Indices[3 * t + 2]); }
            }
            var map = new Dictionary<int, int>(); var p = new List<float>(); var ind = new List<int>();
            foreach (int v in keep)
            {
                if (!map.TryGetValue(v, out int m)) { m = map.Count; map[v] = m; p.Add(piece.Positions[3 * v]); p.Add(piece.Positions[3 * v + 1]); p.Add(piece.Positions[3 * v + 2]); }
                ind.Add(m);
            }
            return new BonePiece { Positions = p.ToArray(), Indices = ind.ToArray() };
        }

        /// <summary>Volumen eines geschlossenen Netzes (Divergenzsatz), für Tests.</summary>
        public static double Volume(BonePiece b)
        {
            double v = 0; var P = b.Positions;
            for (int t = 0; t < b.Indices.Length / 3; t++)
            {
                int i = 3 * b.Indices[3 * t], j = 3 * b.Indices[3 * t + 1], k = 3 * b.Indices[3 * t + 2];
                v += P[i] * (P[j + 1] * P[k + 2] - P[j + 2] * P[k + 1]) - P[i + 1] * (P[j] * P[k + 2] - P[j + 2] * P[k]) + P[i + 2] * (P[j] * P[k + 1] - P[j + 1] * P[k]);
            }
            return v / 6;
        }

        static long Key(int a, int b) => ((long)a << 32) | (uint)b;
        static float Dist(List<float> p, int a, int b) { float dx = p[3 * a] - p[3 * b], dy = p[3 * a + 1] - p[3 * b + 1], dz = p[3 * a + 2] - p[3 * b + 2]; return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz); }
        static float[] Neg(float[] a) => new[] { -a[0], -a[1], -a[2] };
        static float[] Cross(float[] a, float[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
    }
}
