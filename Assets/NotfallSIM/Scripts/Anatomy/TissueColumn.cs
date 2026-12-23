using System;
using System.Collections.Generic;
using System.Linq;

namespace NotfallSIM.Anatomy
{
    /// <summary>Gewebeart einer Schicht in der Tiefe (für die Wundwand).</summary>
    public enum TissueKind { Fat = 0, Muscle = 1, Septum = 2, Bone = 3, Organ = 4 }

    /// <summary>Strecke eines Strahls in einer Struktur des Anatomiemodells.</summary>
    public class TissueInterval
    {
        public double From_m, To_m;      // Tiefe unter der Haut (Modelleinheiten)
        public TissueKind Kind;
        public string Name, Label;
        public float[] Color;            // RGBA aus dem Modell
        public float[] Fiber;            // Faserrichtung (Längsachse des Muskels), sonst null
        public double FiberLength_m;     // Faszikellänge (Annahme: halbe Länge der Längsachse, höchstens 15 cm)
    }

    /// <summary>
    /// Gewebe unter einem Hautpunkt entlang eines Strahls nach innen: Haut + Fett bis zur ersten Struktur, dann Muskeln,
    /// Knochen und Organe des Anatomiemodells mit Ein- und Austritt; Lücken zwischen Muskeln = Bindegewebe (Septum/Faszie).
    /// Ohne Unity, getestet.
    /// </summary>
    public class TissueColumn
    {
        public List<TissueInterval> Intervals = new List<TissueInterval>();
        /// <summary>Dicke von Haut und Fett (Tiefe der ersten Struktur).</summary>
        public double Subcutis_m;
        /// <summary>Tiefe des ersten Knochens (dort hält eine Klinge an), sonst unendlich.</summary>
        public double BoneAt_m = double.PositiveInfinity;

        public TissueInterval At(double depth) => Intervals.FirstOrDefault(i => depth >= i.From_m && depth <= i.To_m);

        /// <summary>Art in einer Tiefe: Fett (oberhalb der ersten Struktur), Struktur oder Septum (zwischen Strukturen).</summary>
        public TissueKind KindAt(double depth)
        {
            if (depth < Subcutis_m) return TissueKind.Fat;
            var i = At(depth);
            return i != null ? i.Kind : TissueKind.Septum;
        }

        /// <summary>Säule zwischen zwei gemessenen: Schichten der näheren, Dicke von Haut und Fett sowie Knochentiefe gemittelt.</summary>
        public static TissueColumn Between(TissueColumn a, TissueColumn b, double w)
        {
            var n = w < 0.5 ? a : b; double sub = a.Subcutis_m * (1 - w) + b.Subcutis_m * w, shift = sub - n.Subcutis_m; var r = new TissueColumn { Subcutis_m = sub, BoneAt_m = double.IsInfinity(a.BoneAt_m) || double.IsInfinity(b.BoneAt_m) ? n.BoneAt_m : a.BoneAt_m * (1 - w) + b.BoneAt_m * w };
            foreach (var i in n.Intervals) r.Intervals.Add(new TissueInterval { From_m = i.From_m + shift, To_m = i.To_m + shift, Kind = i.Kind, Name = i.Name, Label = i.Label, Color = i.Color, Fiber = i.Fiber, FiberLength_m = i.FiberLength_m });
            return r;
        }

        static readonly string[] Layers = { "muscle", "bone", "organ" };
        static readonly Dictionary<AnatomyMeshData, (float[] min, float[] max, float[] axis, double len)> Cache = new Dictionary<AnatomyMeshData, (float[], float[], float[], double)>();

        static (float[] min, float[] max, float[] axis, double len) Info(AnatomyMeshData m)
        {
            lock (Cache)
            {
                if (Cache.TryGetValue(m, out var c)) return c;
                Crash.MeshPick.Bounds(m.Positions, out var mn, out var mx);
                // Längsachse (Hauptachse der Ecken) als Faserrichtung — Annahme, für flächige Muskeln nur grob
                int n = m.Positions.Length / 3;
                double cx = 0, cy = 0, cz = 0;
                for (int i = 0; i < n; i++) { cx += m.Positions[3 * i]; cy += m.Positions[3 * i + 1]; cz += m.Positions[3 * i + 2]; }
                cx /= n; cy /= n; cz /= n;
                double xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
                for (int i = 0; i < n; i++)
                {
                    double x = m.Positions[3 * i] - cx, y = m.Positions[3 * i + 1] - cy, z = m.Positions[3 * i + 2] - cz;
                    xx += x * x; xy += x * y; xz += x * z; yy += y * y; yz += y * z; zz += z * z;
                }
                double ax = 1, ay = 1, az = 1;
                for (int it = 0; it < 30; it++)   // Potenzmethode
                {
                    double nx = xx * ax + xy * ay + xz * az, ny = xy * ax + yy * ay + yz * az, nz = xz * ax + yz * ay + zz * az;
                    double l = Math.Sqrt(nx * nx + ny * ny + nz * nz); if (l < 1e-12) break;
                    ax = nx / l; ay = ny / l; az = nz / l;
                }
                double lo = double.MaxValue, hi = double.MinValue;
                for (int i = 0; i < n; i++)
                {
                    double p = (m.Positions[3 * i] - cx) * ax + (m.Positions[3 * i + 1] - cy) * ay + (m.Positions[3 * i + 2] - cz) * az;
                    lo = Math.Min(lo, p); hi = Math.Max(hi, p);
                }
                c = (mn, mx, new[] { (float)ax, (float)ay, (float)az }, hi - lo);
                Cache[m] = c;
                return c;
            }
        }

        /// <summary>Gewebesäule unter einem Hautpunkt (Richtung nach innen) bis maxDepth.</summary>
        public static TissueColumn Sample(AnatomyData data, float[] p, float[] dirIn, double maxDepth)
        {
            var col = new TissueColumn { Subcutis_m = 0.01 };
            if (data == null || p == null || dirIn == null) return col;
            double len = Math.Sqrt(dirIn[0] * dirIn[0] + dirIn[1] * dirIn[1] + dirIn[2] * dirIn[2]);
            if (len < 1e-9) return col;
            double dx = dirIn[0] / len, dy = dirIn[1] / len, dz = dirIn[2] / len;
            foreach (var m in data.Meshes)
            {
                if (m.Info == null || Array.IndexOf(Layers, m.Info.layer) < 0 || m.Positions == null || m.Indices == null) continue;
                var info = Info(m);
                if (!Crash.MeshPick.HitsBox(info.min, info.max, 0.002f, p[0], p[1], p[2], dx, dy, dz)) continue;
                if (!Crash.MeshPick.Raycast(m.Positions, m.Indices, p[0], p[1], p[2], dx, dy, dz, out double t0, out _, out _, out _, out _)) continue;
                if (t0 > maxDepth) continue;
                double e = t0 + 1e-4;
                double t1 = Crash.MeshPick.Raycast(m.Positions, m.Indices, p[0] + dx * e, p[1] + dy * e, p[2] + dz * e, dx, dy, dz, out double tx, out _, out _, out _, out _)
                            ? e + tx : t0 + 0.005;   // offenes Netz: 5 mm angenommen
                var kind = m.Info.layer == "muscle" ? TissueKind.Muscle : m.Info.layer == "bone" ? TissueKind.Bone : TissueKind.Organ;
                col.Intervals.Add(new TissueInterval
                {
                    From_m = t0, To_m = Math.Min(t1, maxDepth + 0.05), Kind = kind, Name = m.Info.name, Label = m.Info.label, Color = m.Info.color,
                    Fiber = kind == TissueKind.Muscle ? info.axis : null, FiberLength_m = Math.Min(0.15, 0.5 * info.len),
                });
            }
            col.Intervals = col.Intervals.OrderBy(i => i.From_m).ToList();
            // Überlappungen (Modellungenauigkeit): die tiefer beginnende Struktur beginnt am Ende der vorigen
            for (int k = 1; k < col.Intervals.Count; k++)
                if (col.Intervals[k].From_m < col.Intervals[k - 1].To_m) col.Intervals[k].From_m = Math.Min(col.Intervals[k].To_m, col.Intervals[k - 1].To_m);
            col.Intervals.RemoveAll(i => i.To_m <= i.From_m);
            if (col.Intervals.Count > 0) col.Subcutis_m = Math.Max(0.003, col.Intervals[0].From_m);
            var bone = col.Intervals.FirstOrDefault(i => i.Kind == TissueKind.Bone);
            if (bone != null) col.BoneAt_m = bone.From_m;
            return col;
        }
    }
}
