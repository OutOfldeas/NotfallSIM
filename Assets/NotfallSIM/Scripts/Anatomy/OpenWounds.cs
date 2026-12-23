using System;
using System.Collections.Generic;
using System.Linq;

namespace NotfallSIM.Anatomy
{
    /// <summary>Fläche des Bluts, das in einer Wunde steht: Ecken, Herkunftsecke der Haut, UV1 (Dicke m, Abstand zum Rand m).</summary>
    public class WoundLevel
    {
        public float[] Pos; public int[] Src, Tris; public float[] Thickness, Edge;
        public double Volume_mL;     // Modelleinheiten³ · 1e6 (ohne Körperskalierung)
    }

    /// <summary>
    /// Offene Wunden der Verletzungsdatenbank als echte Schnitte (ohne Unity, getestet): Platz-, Riss-Quetsch- und Stichwunden sowie
    /// die Durchspießung bei offener Fraktur bekommen eine Schnittvorgabe (<see cref="SkinCutSpec"/>) statt eines aufgelegten Bilds.
    /// Länge = Durchmesser des Zeichens in injury_visuals.json, Richtung = Streckachse. Tiefe aus dem Gewebe des Anatomiemodells:
    /// Platzwunden reichen bis auf den Knochen (Kopfschwarte), Stiche 4,5 cm tief dargestellt (der Kanal läuft weiter).
    /// Zeichen stumpfer Gewalt: gezackter, geschürfter Rand und Gewebebrücken; Stich und Schnitt: glatte Ränder ohne Brücken.
    /// </summary>
    public static class OpenWounds
    {
        public const double StabShown_m = 0.045, FractureWoundDepth_m = 0.026;

        public static bool IsOpen(SkinMark m) => m != null && !m.amputation && (m.kind == "platzwunde" || m.kind == "riss_quetschwunde" || m.kind == "stichwunde" || m.kind == "offene_fraktur");
        public static bool Blunt(SkinMark m) => m != null && (m.kind == "platzwunde" || m.kind == "riss_quetschwunde" || m.kind == "offene_fraktur");

        /// <summary>Schnittvorgabe am getroffenen Hautort (Modelleinheiten), null ohne Hautort.</summary>
        public static SkinCutSpec Plan(AnatomyData data, SkinMark m, SkinPatch p, float scale)
        {
            if (!IsOpen(m) || p?.HitPoint == null || p.HiddenByShorts || p.HitTriangle < 0) return null;
            var skin = data.Meshes[0];
            int si = SkinMarks.DominantSegment(skin.Bones, skin.Weight0, skin.Indices[3 * p.HitTriangle]);
            var sg = data.Header.segments[si];
            var axis = m.stretchAxis != null && m.stretchAxis.Length == 3 ? (float[])m.stretchAxis.Clone() : new[] { sg.end[0] - sg.joint[0], sg.end[1] - sg.joint[1], sg.end[2] - sg.joint[2] };
            var n = Norm(p.HitNormal); axis = SkinTear.InPlane(axis, n) ?? SkinTear.InPlane(new[] { 0f, 1f, 0f }, n) ?? SkinTear.InPlane(new[] { 1f, 0f, 0f }, n);
            double len = 2 * m.radius_m / scale; float h = (float)(len / 2); var c = p.HitPoint;
            var inside = new[] { c[0] - n[0] * 0.05f, c[1] - n[1] * 0.05f, c[2] - n[2] * 0.05f };
            var s = new SkinCutSpec
            {
                Start = new[] { c[0] - axis[0] * h, c[1] - axis[1] * h, c[2] - axis[2] * h }, End = new[] { c[0] + axis[0] * h, c[1] + axis[1] * h, c[2] + axis[2] * h },
                Inside = inside, Segments = Segments(data, m)
            };
            var col = TissueColumn.Sample(data, c, new[] { -n[0], -n[1], -n[2] }, 0.12);
            if (m.kind == "stichwunde") { s.Depth_m = StabShown_m / scale; s.HalfGape_m = 0.55 * SkinCut.DefaultGape(len); s.Refine_m = 0.0009; s.Seed = (m.id ?? "").Length; return s; }
            if (m.kind == "offene_fraktur")
            {
                s.Depth_m = FractureWoundDepth_m / scale; s.HalfGape_m = Math.Min(0.017, 0.95 * m.radius_m / Math.Max(1f, m.stretch)) / scale; s.ThroughBone = true;
                SkinTear.Blunt(s, len); s.Bridges = 4; s.Ragged_m = 0.0034; return s;
            }
            s.Depth_m = !double.IsInfinity(col.BoneAt_m) && col.BoneAt_m < 0.03 ? col.BoneAt_m + 0.0005 : col.Subcutis_m + 0.006;
            s.HalfGape_m = 0.60 * SkinCut.DefaultGape(len);
            return SkinTear.Blunt(s, len);
        }

        static int[] Segments(AnatomyData data, SkinMark m)
        {
            var l = (m.segments ?? new string[0]).Select(data.SegmentIndex).Where(i => i >= 0).ToArray();
            return l.Length > 0 ? l : null;
        }

        /// <summary>
        /// Blutspiegel in einem Schnitt: waagrechte Fläche zwischen den Wundwänden in der Tiefe <paramref name="level"/> · größte Tiefe
        /// (0 = Hautrand, 1 = Wundgrund). Über die Breite mehrere Ecken, damit sich der Rand hochwölben kann; Dicke bis zum Wundgrund.
        /// </summary>
        public static WoundLevel Level(SkinCutResult r, double level)
        {
            if (r?.Geometry == null || r.WallColumns < 3 || r.WallRow == null) return null;
            const int J = 10; int C = r.WallColumns, R = r.WallRowCount, W = J + 1; var P = r.Mesh.Positions;
            double D = r.Geometry.Depth * level;
            var pos = new List<float>(); var src = new List<int>(); var th = new List<float>(); var ed = new List<float>(); var tr = new List<int>(); double vol = 0;
            var prev = new double[3]; double prevA = 0;
            for (int c = 0; c < C; c++)
            {
                double dep = r.TissueColor[4 * (r.WallStart + c * R) + 3], a = dep > 1e-6 ? Math.Min(1, D / dep) : 1;
                int k = 1; while (k < R - 1 && r.WallRow[k] < a) k++; double w = (a - r.WallRow[k - 1]) / Math.Max(1e-9, r.WallRow[k] - r.WallRow[k - 1]); w = Math.Max(0, Math.Min(1, w));
                var q = new double[2][];
                for (int s = 0; s < 2; s++)
                {
                    int i = r.WallStart + (s * C + c) * R + k; q[s] = new double[3];
                    for (int j = 0; j < 3; j++) q[s][j] = P[3 * (i - 1) + j] * (1 - w) + P[3 * i + j] * w;
                }
                double hx = q[0][0] - q[1][0], hy = q[0][1] - q[1][1], hz = q[0][2] - q[1][2], width = Math.Sqrt(hx * hx + hy * hy + hz * hz), area = 0, qa = Math.Sqrt(Math.Max(0, 1 - Math.Pow(a, 2.4)));
                int rim = r.Source[r.WallStart + c * R], rim2 = r.Source[r.WallStart + (C + c) * R];
                for (int j = 0; j <= J; j++)
                {
                    double x = 2.0 * j / J - 1, f = 0.5 + 0.5 * x, full = Math.Pow(Math.Max(0, 1 - Math.Pow(Math.Abs(x) * qa, 2)), 1 / 2.4), t = dep * full - D;
                    for (int d = 0; d < 3; d++) pos.Add((float)(q[1][d] * (1 - f) + q[0][d] * f));
                    src.Add(f < 0.5 ? rim2 : rim); th.Add((float)t); ed.Add((float)((1 - Math.Abs(x)) * width / 2)); area += Math.Max(0, t) * width / J * (j == 0 || j == J ? 0.5 : 1);
                }
                var ctr = new[] { (q[0][0] + q[1][0]) / 2, (q[0][1] + q[1][1]) / 2, (q[0][2] + q[1][2]) / 2 };
                if (c > 0) vol += (area + prevA) / 2 * Math.Sqrt(Sq(ctr[0] - prev[0]) + Sq(ctr[1] - prev[1]) + Sq(ctr[2] - prev[2]));
                prev = ctr; prevA = area;
            }
            // Umlaufsinn: Fläche zeigt aus der Wunde heraus
            var g = r.Geometry; bool flip = false;
            {
                int m0 = C / 2 * W; Func<int, int, double> V = (i, d) => pos[3 * i + d];
                double ax = V(m0 + J, 0) - V(m0, 0), ay = V(m0 + J, 1) - V(m0, 1), az = V(m0 + J, 2) - V(m0, 2), bx = V(m0 + W, 0) - V(m0, 0), by = V(m0 + W, 1) - V(m0, 1), bz = V(m0 + W, 2) - V(m0, 2);
                flip = (ay * bz - az * by) * g.N[0] + (az * bx - ax * bz) * g.N[1] + (ax * by - ay * bx) * g.N[2] < 0;
            }
            for (int c = 0; c + 1 < C; c++)
                for (int j = 0; j < J; j++)
                {
                    int i00 = c * W + j, i01 = i00 + 1, i10 = i00 + W, i11 = i10 + 1;
                    if (flip) tr.AddRange(new[] { i00, i10, i01, i01, i10, i11 }); else tr.AddRange(new[] { i00, i01, i10, i01, i11, i10 });
                }
            return new WoundLevel { Pos = pos.ToArray(), Src = src.ToArray(), Tris = tr.ToArray(), Thickness = th.ToArray(), Edge = ed.ToArray(), Volume_mL = vol * 1e6 };
        }

        /// <summary>Saum um den Wundrand: stumpf gequetschte Haut ist geschürft und unterblutet, ein Stich nur schmal gerötet.</summary>
        public static List<DamageStamp> Margin(SkinCutResult r, SkinMark m, float scale)
        {
            var list = new List<DamageStamp>(); var g = r?.Geometry; if (g == null) return list;
            bool blunt = Blunt(m); double e = blunt ? -0.02 : 0.05;
            Func<double, float[]> At = t => new[] { (float)(g.A[0] + g.U[0] * g.Length * t), (float)(g.A[1] + g.U[1] * g.Length * t), (float)(g.A[2] + g.U[2] * g.Length * t) };
            var n = new[] { (float)g.N[0], (float)g.N[1], (float)g.N[2] }; float seed = (m.id ?? "").Length * 1.9f;
            if (blunt)
            {
                list.Add(new DamageStamp { Kind = DamageKind.Contusion, P0 = At(0.1), P1 = At(0.9), Normal = n, HalfWidth = 0.021f / scale, Window = 0.03f / scale, Intensity = 0.85f, Seed = seed, Region = m.region });
                list.Add(new DamageStamp { Kind = DamageKind.Abrasion, P0 = At(e), P1 = At(1 - e), Normal = n, Slide = new[] { (float)g.M[0], (float)g.M[1], (float)g.M[2] }, HalfWidth = 0.0105f / scale, Window = 0.03f / scale, Intensity = 0.9f, Depth = 0.45f, Seed = seed + 0.7f, Region = m.region });
            }
            else list.Add(new DamageStamp { Kind = DamageKind.Contusion, P0 = At(e), P1 = At(1 - e), Normal = n, HalfWidth = 0.007f / scale, Window = 0.02f / scale, Intensity = 0.55f, Seed = seed, Region = m.region });
            return list;
        }

        static double Sq(double x) => x * x;
        static float[] Norm(float[] a) { double l = Math.Sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2]); return l < 1e-9 ? new[] { 0f, 0f, 1f } : new[] { (float)(a[0] / l), (float)(a[1] / l), (float)(a[2] / l) }; }
    }
}
