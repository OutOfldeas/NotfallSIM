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

    /// <summary>Sichtbares Knochenende mit Rinde und Mark (Fraktur, Amputation): je Ecke die Gewebeart 3 Rinde, 5 Mark.</summary>
    public class BoneEnd
    {
        public float[] Positions, Kind;
        public int[] Indices;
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
            // unregelmäßig um den Umfang (mehrere Wellenzahlen), dazu feine Splitter
            float jag = (float)(0.44 * Math.Sin(3 * ang + seed) + 0.30 * Math.Sin(5 * ang + 2.3 * seed) + 0.17 * Math.Sin(9 * ang + 4.1 * seed) + 0.13 * Math.Sin(17 * ang + 1.7 * seed + 40 * sx * scale)) * Jag_m / scale;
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
            // Dreiecke genau an der Fläche teilen: beide Stücke haben dieselbe glatte Bruchkante statt der Zacken des Netzes
            var P = new List<float>(pos); int n = pos.Length / 3; var fv = new float[n];
            for (int v = 0; v < n; v++) { fv[v] = Signed(new[] { pos[3 * v], pos[3 * v + 1], pos[3 * v + 2] }, pivot, axis, side, pattern, scale, seed); if (Math.Abs(fv[v]) < 1e-7f) fv[v] = 1e-7f; }
            var tris = new List<int>[2] { new List<int>(), new List<int>() }; var cut = new Dictionary<long, int>();
            Func<int, int, int> X = (a, b) =>
            {
                long k = EKey(a, b); if (cut.TryGetValue(k, out int m)) return m;
                float t = fv[a] / (fv[a] - fv[b]); m = P.Count / 3; for (int j = 0; j < 3; j++) P.Add(pos[3 * a + j] + (pos[3 * b + j] - pos[3 * a + j]) * t); cut[k] = m; return m;
            };
            for (int t = 0; t < idx.Length; t += 3)
            {
                int a = idx[t], b = idx[t + 1], c = idx[t + 2]; bool sa = fv[a] > 0, sb = fv[b] > 0, sc = fv[c] > 0;
                if (sa == sb && sb == sc) { tris[sa ? 1 : 0].AddRange(new[] { a, b, c }); continue; }
                int lone = sa == sb ? 2 : sa == sc ? 1 : 0; int x = idx[t + lone], y = idx[t + (lone + 1) % 3], z = idx[t + (lone + 2) % 3], xy = X(x, y), xz = X(x, z), sx = fv[x] > 0 ? 1 : 0;
                tris[sx].AddRange(new[] { x, xy, xz }); tris[1 - sx].AddRange(new[] { xy, y, z, xy, z, xz });
            }
            pos = P.ToArray();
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

        /// <summary>
        /// Knochenende zum Ansehen: Rinde bis <paramref name="length"/> hinter die Bruchstelle, an der Bruchfläche ein Ring der Dicke
        /// <paramref name="cortex"/> (Tibiaschaft vorn 4–5 mm) und dahinter die Markhöhle, 4 mm eingesunken. Maße in Modelleinheiten.
        /// </summary>
        public static BoneEnd MarrowEnd(BonePiece piece, float[] pivot, float[] axis, float length, bool distalSide, float cortex)
        {
            var body = new BonePiece { Positions = piece.Positions, Indices = piece.Indices.Take(piece.Indices.Length - 3 * piece.CapTriangles).ToArray() };
            var e = EndPiece(body, pivot, axis, length, distalSide);
            var p = new List<float>(e.Positions); var ind = new List<int>(e.Indices); var kind = new List<float>(Enumerable.Repeat(3f, e.VertexCount));
            float inSign = distalSide ? 1 : -1;       // Richtung in den Knochen hinein
            foreach (var loop in BoundaryLoops(e.Indices))
            {
                float along = 0; var c = new float[3];
                foreach (int v in loop) { for (int j = 0; j < 3; j++) c[j] += p[3 * v + j] / loop.Count; }
                for (int j = 0; j < 3; j++) along += (c[j] - pivot[j]) * axis[j];
                if (loop.Count < 6 || Math.Abs(along) > 0.6f * length) continue;            // Rand im Körper bleibt offen
                float rad = 0; foreach (int v in loop) rad += Dist(p, v, c) / loop.Count;
                float cx = Math.Min(cortex, 0.42f * rad), deep = Math.Min(0.9f * rad, cortex);
                // Ringe: Bruchkante | innere Rindenkante | Markwand | Mark innen; dann Mitte
                var inset = new[] { 0f, cx, cx * 1.08f, cx + 0.45f * (rad - cx) }; var sink = new[] { 0f, 0.06f * cx, deep, deep * 1.15f }; var kd = new[] { 3f, 3f, 5f, 5f }; int n = loop.Count, b0 = p.Count / 3;
                for (int r = 0; r < 4; r++)
                    for (int i = 0; i < n; i++)
                    {
                        int v = loop[i]; float d = Math.Max(1e-6f, Dist(p, v, c)), w = Math.Min(0.92f, inset[r] / d * (rad > 0 ? d / rad : 1)); float mean = 0; for (int j = 0; j < 3; j++) mean += (p[3 * v + j] - c[j]) * axis[j];
                        for (int j = 0; j < 3; j++) p.Add(p[3 * v + j] + (c[j] - p[3 * v + j]) * w + axis[j] * (inSign * sink[r] + mean * w * (r < 2 ? 1 : 0.3f)));   // Zackung bleibt über die Rinde erhalten
                        kind.Add(kd[r]);
                    }
                int ci = p.Count / 3; for (int j = 0; j < 3; j++) p.Add(c[j] + axis[j] * inSign * deep * 1.3f); kind.Add(5);
                for (int i = 0; i < n; i++)
                {
                    int k = (i + 1) % n;
                    for (int r = 0; r < 3; r++) { int a0 = b0 + r * n + i, a1 = b0 + r * n + k, b1 = a0 + n, b2 = a1 + n; ind.AddRange(new[] { a1, a0, b1, a1, b1, b2 }); }
                    ind.AddRange(new[] { b0 + 3 * n + k, b0 + 3 * n + i, ci });
                }
            }
            return new BoneEnd { Positions = p.ToArray(), Indices = ind.ToArray(), Kind = kind.ToArray() };
        }

        static float Dist(List<float> p, int v, float[] c) { float dx = p[3 * v] - c[0], dy = p[3 * v + 1] - c[1], dz = p[3 * v + 2] - c[2]; return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz); }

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
