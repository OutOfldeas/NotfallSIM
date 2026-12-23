using System;
using System.Collections.Generic;

namespace NotfallSIM.Anatomy
{
    /// <summary>Feiner vernetzte Haut: neue Ecken sind Kantenmitten (Eltern A und B, beide mit kleinerem Index).</summary>
    public class SkinRefineResult
    {
        public AnatomyMeshData Mesh;
        /// <summary>Je Ecke die beiden Eltern; für alte Ecken i, i. Werte je Ecke der Reihe nach mitteln.</summary>
        public int[] A, B;
    }

    /// <summary>
    /// Vernetzt die Haut um eine Schnittlinie feiner (ohne Unity, getestet). Das Hautnetz hat Kanten von etwa 4 mm; ein Wundrand braucht
    /// etwa 1 mm, sonst wirkt er wie mit der Schere aus Papier geschnitten. Kanten, die länger sind als erlaubt, werden geteilt, bis
    /// alle kurz genug sind — die erlaubte Länge wächst mit dem Abstand von der Linie. Alle Dreiecke an einer geteilten Kante werden
    /// mitgeteilt, das Netz bleibt also dicht. Neue Ecken liegen auf der gewölbten Fläche (Phong-Tessellierung, Boubekeur &amp; Alexa 2008).
    /// </summary>
    public static class SkinRefine
    {
        static long Key(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

        /// <param name="start">Anfang der Linie (Modelleinheiten)</param>
        /// <param name="edge">größte Kantenlänge an der Linie; mit dem Abstand d erlaubt: edge + 0,2·(d − 6 mm)</param>
        /// <param name="reach">bis zu diesem Abstand wird geteilt</param>
        public static SkinRefineResult Near(AnatomyMeshData md, float[] start, float[] end, double edge, double reach = 0.03, int maxPasses = 5)
        {
            if (md == null || start == null || end == null) return null;
            double ax = start[0], ay = start[1], az = start[2], ux = end[0] - ax, uy = end[1] - ay, uz = end[2] - az, l2 = Math.Max(1e-12, ux * ux + uy * uy + uz * uz);
            return Near(md, (x, y, z) =>
            {
                double t = Math.Max(0, Math.Min(1, ((x - ax) * ux + (y - ay) * uy + (z - az) * uz) / l2));
                double dx = x - ax - t * ux, dy = y - ay - t * uy, dz = z - az - t * uz; return Math.Sqrt(dx * dx + dy * dy + dz * dz);
            }, edge, reach, maxPasses);
        }

        /// <param name="Dist">Abstand eines Punkts zur Linie oder Ebene (Modelleinheiten)</param>
        public static SkinRefineResult Near(AnatomyMeshData md, Func<double, double, double, double> Dist, double edge, double reach = 0.03, int maxPasses = 5)
        {
            if (md == null || edge <= 0) return null;
            int n0 = md.Positions.Length / 3;
            var P = new List<float>(md.Positions); var A = new List<int>(n0); var B = new List<int>(n0);
            for (int i = 0; i < n0; i++) { A.Add(i); B.Add(i); }
            var sub = md.Info.submeshes != null && md.Info.submeshes.Length > 0 ? md.Info.submeshes : new[] { md.Indices.Length };
            var N = new List<float>(SkinMarks.VertexNormals(md.Positions, md.Indices, md.Indices.Length / 3));
            // Dreiecke nahe der Linie je Teilnetz (Haut, Unterhose); der Rest bleibt unberührt
            int parts = Math.Min(2, sub.Length); var near = new List<int>[parts]; var far = new List<int>[sub.Length]; int off = 0; bool any = false;
            for (int s = 0; s < sub.Length; s++)
            {
                far[s] = new List<int>(sub[s]); if (s < parts) near[s] = new List<int>();
                for (int k = off; k + 2 < off + sub[s]; k += 3)
                {
                    int a = md.Indices[k], b = md.Indices[k + 1], c = md.Indices[k + 2]; bool close = false;
                    if (s < parts)
                    {
                        var q = md.Positions;
                        close = Dist((q[3 * a] + q[3 * b] + q[3 * c]) / 3.0, (q[3 * a + 1] + q[3 * b + 1] + q[3 * c + 1]) / 3.0, (q[3 * a + 2] + q[3 * b + 2] + q[3 * c + 2]) / 3.0) < reach + 0.012;
                    }
                    var to = close ? near[s] : far[s]; to.Add(a); to.Add(b); to.Add(c); any |= close;
                }
                off += sub[s];
            }
            if (!any) return null;
            for (int pass = 0; pass < maxPasses; pass++)
            {
                var split = new HashSet<long>();
                for (int s = 0; s < parts; s++)
                    for (int k = 0; k < near[s].Count; k += 3)
                        for (int j = 0; j < 3; j++)
                        {
                            int a = near[s][k + j], b = near[s][k + (j + 1) % 3]; long key = Key(a, b); if (split.Contains(key)) continue;
                            double dx = P[3 * a] - P[3 * b], dy = P[3 * a + 1] - P[3 * b + 1], dz = P[3 * a + 2] - P[3 * b + 2], len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                            double d = Dist((P[3 * a] + P[3 * b]) / 2.0, (P[3 * a + 1] + P[3 * b + 1]) / 2.0, (P[3 * a + 2] + P[3 * b + 2]) / 2.0);
                            if (d < reach && len > edge + 0.2 * Math.Max(0, d - 0.006)) split.Add(key);
                        }
                if (split.Count == 0) break;
                var mid = new Dictionary<long, int>();
                Func<int, int, int> M = (a, b) =>
                {
                    long key = Key(a, b); if (mid.TryGetValue(key, out int m)) return m;
                    m = P.Count / 3; mid[key] = m; A.Add(a); B.Add(b);
                    var x = new double[3]; for (int q = 0; q < 3; q++) x[q] = (P[3 * a + q] + P[3 * b + q]) / 2.0;
                    double da = 0, db = 0; for (int q = 0; q < 3; q++) { da += (x[q] - P[3 * a + q]) * N[3 * a + q]; db += (x[q] - P[3 * b + q]) * N[3 * b + q]; }
                    double nx = 0, ny = 0, nz = 0;
                    for (int q = 0; q < 3; q++) P.Add((float)(x[q] - 0.75 * 0.5 * (da * N[3 * a + q] + db * N[3 * b + q])));
                    nx = N[3 * a] + N[3 * b]; ny = N[3 * a + 1] + N[3 * b + 1]; nz = N[3 * a + 2] + N[3 * b + 2]; double l = Math.Sqrt(nx * nx + ny * ny + nz * nz); if (l < 1e-9) l = 1;
                    N.Add((float)(nx / l)); N.Add((float)(ny / l)); N.Add((float)(nz / l));
                    return m;
                };
                for (int s = 0; s < parts; s++) near[s] = Split(near[s], split, M);
                // Nachbarn außerhalb des Bereichs, die eine geteilte Kante tragen, mitteilen
                for (int s = 0; s < sub.Length; s++)
                {
                    List<int> keep = null;
                    for (int k = 0; k < far[s].Count; k += 3)
                    {
                        int a = far[s][k], b = far[s][k + 1], c = far[s][k + 2];
                        bool hit = split.Contains(Key(a, b)) || split.Contains(Key(b, c)) || split.Contains(Key(c, a));
                        if (hit && keep == null) { keep = far[s].GetRange(0, k); }
                        if (keep == null) continue;
                        if (hit) keep.AddRange(Split(new List<int> { a, b, c }, split, M)); else { keep.Add(a); keep.Add(b); keep.Add(c); }
                    }
                    if (keep != null) far[s] = keep;
                }
            }
            int n = P.Count / 3; if (n == n0) return null;
            var idx = new List<int>(); var ns = new int[sub.Length];
            for (int s = 0; s < sub.Length; s++) { int c = idx.Count; idx.AddRange(far[s]); if (s < parts) idx.AddRange(near[s]); ns[s] = idx.Count - c; }
            bool weighted = md.Bones != null && md.Weight0 != null;      // starre Netze (Organe) ohne Gewichte
            var bones = weighted ? new byte[2 * n] : null; var w0 = weighted ? new byte[n] : null; if (weighted) { Array.Copy(md.Bones, bones, 2 * n0); Array.Copy(md.Weight0, w0, n0); }
            byte[] det = null; if (md.Detail != null) { det = new byte[8 * n]; Array.Copy(md.Detail, det, Math.Min(md.Detail.Length, 8 * n0)); }
            for (int i = n0; i < n; i++)
            {
                int a = A[i], b = B[i];
                if (!weighted) { }
                else if (bones[2 * a] == bones[2 * b] && bones[2 * a + 1] == bones[2 * b + 1]) { bones[2 * i] = bones[2 * a]; bones[2 * i + 1] = bones[2 * a + 1]; w0[i] = (byte)((w0[a] + w0[b] + 1) / 2); }
                else if (bones[2 * a] == bones[2 * b + 1] && bones[2 * a + 1] == bones[2 * b]) { bones[2 * i] = bones[2 * a]; bones[2 * i + 1] = bones[2 * a + 1]; w0[i] = (byte)((w0[a] + 255 - w0[b] + 1) / 2); }
                else { bones[2 * i] = bones[2 * a]; bones[2 * i + 1] = bones[2 * a + 1]; w0[i] = w0[a]; }
                if (det != null) for (int q = 0; q < 8; q++) det[8 * i + q] = (byte)((det[8 * a + q] + det[8 * b + q] + 1) / 2);
            }
            var shapes = new List<float[]>();
            if (md.BlendShapes != null) foreach (var bs in md.BlendShapes) shapes.Add(Spread(bs, 3, n, A, B));
            var info = SkinCut.Clone(md.Info); info.vertexCount = n; info.submeshes = ns; info.indexCount = idx.Count;
            return new SkinRefineResult { A = A.ToArray(), B = B.ToArray(), Mesh = new AnatomyMeshData { Info = info, Positions = P.ToArray(), Indices = idx.ToArray(), Bones = bones, Weight0 = w0, Detail = det, BlendShapes = shapes } };
        }

        /// <summary>Netz glätten ohne Schrumpfen (Taubin 1995: abwechselnd λ = 0,5 und μ = −0,53); offene Ränder bleiben liegen.</summary>
        public static void Smooth(float[] pos, int[] idx, int rounds)
        {
            int n = pos.Length / 3; var nb = new HashSet<int>[n]; var cnt = new Dictionary<long, int>(); for (int i = 0; i < n; i++) nb[i] = new HashSet<int>();
            for (int k = 0; k + 2 < idx.Length; k += 3) for (int j = 0; j < 3; j++) { int a = idx[k + j], b = idx[k + (j + 1) % 3]; nb[a].Add(b); nb[b].Add(a); long e = Key(a, b); cnt.TryGetValue(e, out int c); cnt[e] = c + 1; }
            var fix = new bool[n]; foreach (var e in cnt) if (e.Value == 1) { fix[(int)(e.Key >> 32)] = true; fix[(int)(e.Key & 0xffffffff)] = true; }
            for (int r = 0; r < 2 * rounds; r++)
            {
                float w = r % 2 == 0 ? 0.5f : -0.53f; var q = (float[])pos.Clone();
                for (int i = 0; i < n; i++)
                {
                    if (fix[i] || nb[i].Count == 0) continue; float x = 0, y = 0, z = 0; foreach (int j in nb[i]) { x += q[3 * j]; y += q[3 * j + 1]; z += q[3 * j + 2]; }
                    float c = 1f / nb[i].Count; pos[3 * i] += w * (x * c - q[3 * i]); pos[3 * i + 1] += w * (y * c - q[3 * i + 1]); pos[3 * i + 2] += w * (z * c - q[3 * i + 2]);
                }
            }
        }

        /// <summary>Werte je Ecke auf die neuen Ecken übertragen (Mittel der Eltern).</summary>
        public static float[] Spread(float[] v, int size, int n, IList<int> A, IList<int> B)
        {
            if (v == null) return null;
            int n0 = v.Length / size; var r = new float[n * size]; Array.Copy(v, r, v.Length);
            for (int i = n0; i < n; i++) for (int q = 0; q < size; q++) r[size * i + q] = (r[size * A[i] + q] + r[size * B[i] + q]) / 2;
            return r;
        }

        /// <summary>Wundwerte: neue Ecken gehören zur Haut (Festwert).</summary>
        public static float[] Pad(float[] v, int size, int n, float value)
        {
            if (v == null) return null;
            var r = new float[n * size]; Array.Copy(v, r, v.Length); for (int i = v.Length; i < r.Length; i++) r[i] = value; return r;
        }

        static List<int> Split(List<int> I, HashSet<long> split, Func<int, int, int> M)
        {
            var R = new List<int>(I.Count * 2);
            for (int t = 0; t < I.Count; t += 3)
            {
                int a = I[t], b = I[t + 1], c = I[t + 2]; bool ab = split.Contains(Key(a, b)), bc = split.Contains(Key(b, c)), ca = split.Contains(Key(c, a)); int cnt = (ab ? 1 : 0) + (bc ? 1 : 0) + (ca ? 1 : 0);
                if (cnt == 0) { R.Add(a); R.Add(b); R.Add(c); continue; }
                if (cnt == 3) { int x = M(a, b), y = M(b, c), z = M(c, a); R.AddRange(new[] { a, x, z, x, b, y, z, y, c, x, y, z }); continue; }
                for (int r = 0; r < 3 && !ab; r++) { int q = a; a = b; b = c; c = q; ab = split.Contains(Key(a, b)); bc = split.Contains(Key(b, c)); ca = split.Contains(Key(c, a)); }
                if (cnt == 1) { int x = M(a, b); R.AddRange(new[] { a, x, c, x, b, c }); }
                else if (bc) { int x = M(a, b), y = M(b, c); R.AddRange(new[] { a, x, c, x, y, c, x, b, y }); }
                else { int x = M(a, b), z = M(c, a); R.AddRange(new[] { a, x, z, x, b, c, x, c, z }); }
            }
            return R;
        }
    }
}
