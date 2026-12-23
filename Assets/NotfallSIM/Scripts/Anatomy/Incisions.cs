using System;
using System.Collections.Generic;
using System.Linq;

namespace NotfallSIM.Anatomy
{
    /// <summary>
    /// Operative Zugänge im Schockraum als Schnitte (Modellkoordinaten, ohne Unity, getestet):
    /// <list type="bullet">
    /// <item>Notfall-Laparotomie: mediane Laparotomie vom Xiphoid bis 2 cm über die Symphyse, durch die Bauchwand (Tiefe: Hinterfläche der Rektusmuskeln + 2 mm) bis vor die Organe.</item>
    /// <item>Clamshell-Thorakotomie: beidseits anterolateral vom Sternum (4. Zwischenrippenraum am Sternalrand) zur mittleren
    /// Axillarlinie — im Modell nur bis zur vorderen Axillarlinie, weil der angelegte Arm dort mit der Brustwand verschmolzen ist, bis vor Lunge und Herz; je Seite ein ebener Schnitt — der Zwischenrippenraum
    /// steigt nach lateral an, Tiefe = Hinterfläche der Rippen + 3 mm (Zwischenrippenmuskeln und Pleura,
    /// Annahme). Das quere Durchtrennen des Sternums ist nicht dargestellt (zwei Öffnungen).</item>
    /// </list>
    /// Lage aus Rippen, Knorpeln, Xiphoid und Hüftbeinen des Anatomiemodells. Die Laparotomie wird mit Haken offen gehalten
    /// (4 cm je Seite, Annahme); der Thorakotomieschnitt mit Rippensperrer (3 cm je Seite, Annahme).
    /// </summary>
    public static class Incisions
    {
        public const double OpenHalfGape_m = 0.04;
        /// <summary>Thorakotomie mit Rippensperrer: 3 cm je Seite (Annahme); Mulden hinter den Organen, damit man nicht durch den Körper sieht.</summary>
        public const double ThoraxHalfGape_m = 0.03, LaparotomyCavity_m = 0.07, ThoraxCavity_m = 0.09;

        static IEnumerable<float[]> Verts(AnatomyData d, params string[] names)
        {
            foreach (var n in names)
            {
                var m = d.Meshes.FirstOrDefault(x => x.Info != null && x.Info.name == n);
                if (m == null) continue;
                for (int i = 0; i + 2 < m.Positions.Length; i += 3) yield return new[] { m.Positions[i], m.Positions[i + 1], m.Positions[i + 2] };
            }
        }

        static float[] OnSkin(AnatomyData d, float[] from, float[] dir)
        {
            var skin = d.Meshes.FirstOrDefault(m => m.Info != null && m.Info.layer == "skin");
            if (skin == null) return null;
            if (!Crash.MeshPick.Raycast(skin.Positions, skin.Indices, from[0], from[1], from[2], dir[0], dir[1], dir[2], out double t, out _, out _, out _, out _)) return null;
            return new[] { (float)(from[0] + dir[0] * t), (float)(from[1] + dir[1] * t), (float)(from[2] + dir[2] * t) };
        }

        /// <summary>Höhe (y) des 4. Zwischenrippenraums vorn bei |x| (Mitte zwischen Unterrand 4. und Oberrand 5. Rippe/Knorpel).</summary>
        public static float? Ics4Front(AnatomyData d, int side, float absX)
        {
            string s = side < 0 ? "left" : "right";
            var r4 = Verts(d, s + " fourth costal cartilage", s + " fourth rib").Where(v => Math.Abs(v[0] - side * absX) < 0.006f && v[2] > 0).ToList();
            var r5 = Verts(d, s + " fifth costal cartilage", s + " fifth rib").Where(v => Math.Abs(v[0] - side * absX) < 0.006f && v[2] > 0).ToList();
            if (r4.Count == 0 || r5.Count == 0) return null;
            return (r4.Min(v => v[1]) + r5.Max(v => v[1])) / 2;
        }

        /// <summary>Höhe des 4. Zwischenrippenraums seitlich in der Tiefe z (mittlere Axillarlinie: z der Schultergelenke).</summary>
        public static float? Ics4Lateral(AnatomyData d, int side, float z)
        {
            string s = side < 0 ? "left" : "right";
            var r4 = Verts(d, s + " fourth rib").Where(v => Math.Abs(v[2] - z) < 0.006f && side * v[0] > 0.08f).ToList();
            var r5 = Verts(d, s + " fifth rib").Where(v => Math.Abs(v[2] - z) < 0.006f && side * v[0] > 0.08f).ToList();
            if (r4.Count == 0 || r5.Count == 0) return null;
            return (r4.Min(v => v[1]) + r5.Max(v => v[1])) / 2;
        }

        static float[] Extend(float[] a, float[] b, double by)
        {
            var d = new[] { b[0] - a[0], b[1] - a[1], b[2] - a[2] };
            double l = Math.Sqrt(d[0] * d[0] + d[1] * d[1] + d[2] * d[2]);
            return l < 1e-6 ? b : new[] { (float)(b[0] + d[0] / l * by), (float)(b[1] + d[1] / l * by), (float)(b[2] + d[2] / l * by) };
        }

        public static List<SkinCutSpec> Laparotomy(AnatomyData d)
        {
            var list = new List<SkinCutSpec>();
            var xi = Verts(d, "xiphoid process").ToList();
            var hip = Verts(d, "left hip bone", "right hip bone").Where(v => Math.Abs(v[0]) < 0.03f).ToList();
            if (xi.Count == 0 || hip.Count == 0) return list;
            float yTop = xi.Min(v => v[1]), ySym = hip.Max(v => v[1]) + 0.02f;
            var a = OnSkin(d, new[] { 0f, yTop, 0.5f }, new[] { 0f, 0f, -1f });
            var b = OnSkin(d, new[] { 0f, ySym, 0.5f }, new[] { 0f, 0f, -1f });
            if (a == null || b == null) return list;
            // Tiefe der Bauchwand: Hinterfläche der Rektusmuskeln neben der Mittellinie (Linea alba hat im Modell keine eigene
            // Struktur) + 2 mm für hinteres Blatt und Peritoneum (Annahme); Mittel über die Schnittlänge
            var walls = new List<double>();
            for (int k = 1; k < 8; k++)
            {
                float y = yTop + (ySym - yTop) * k / 8f;
                foreach (float x in new[] { -0.03f, 0.03f })
                {
                    var p = OnSkin(d, new[] { x, y, 0.5f }, new[] { 0f, 0f, -1f });
                    if (p == null) continue;
                    var col = TissueColumn.Sample(d, p, new[] { 0f, 0f, -1f }, 0.12);
                    var rect = col.Intervals.FirstOrDefault(iv => iv.Kind == TissueKind.Muscle && iv.Name != null && iv.Name.Contains("rectus abdominis"));
                    if (rect != null) walls.Add(rect.To_m + 0.002);
                }
            }
            double wall = walls.Count > 0 ? walls.Average() : 0.03;
            list.Add(new SkinCutSpec { Start = a, End = b, Inside = new[] { 0f, (yTop + ySym) / 2, -0.05f }, Depth_m = wall, HalfGape_m = OpenHalfGape_m, StopAtOrgan = true, ThroughBone = true, Cavity_m = LaparotomyCavity_m, Refine_m = 0.0025 });
            return list;
        }

        public static List<SkinCutSpec> Clamshell(AnatomyData d)
        {
            var list = new List<SkinCutSpec>();
            float? ySt = Ics4Front(d, -1, 0.03f);
            if (ySt == null) return list;
            var sternum = OnSkin(d, new[] { 0f, ySt.Value, 0.5f }, new[] { 0f, 0f, -1f });
            int ti = d.SegmentIndex("Thorax");
            var thorax = ti >= 0 ? new[] { ti } : null;   // Haut des anliegenden Oberarms nicht mitschneiden
            foreach (int side in new[] { -1, 1 })
            {
                // Ende in der vorderen Axillarlinie: Der Arm liegt an, im Modell sind Achsel und Brustwand dort verschmolzen
                // (bei der Operation wird der Arm abduziert und der Schnitt bis zur mittleren Axillarlinie geführt)
                float? yA = Ics4Front(d, side, 0.12f);
                if (yA == null || sternum == null) continue;
                float yMal = yA.Value;
                var mal = OnSkin(d, new[] { side * 0.12f, yMal, 0.5f }, new[] { 0f, 0f, -1f });
                if (mal == null) continue;
                var centre = new[] { side * 0.04f, (ySt.Value + yMal) / 2, -0.03f };
                // Tiefe der Brustwand: Hinterfläche der Rippen/Knorpel entlang des Schnitts + 3 mm (Zwischenrippenmuskeln, Pleura; Annahme)
                var walls = new List<double>();
                for (int k = 1; k < 8; k++)
                {
                    float w = k / 8f;
                    var q = new[] { sternum[0] + (mal[0] - sternum[0]) * w, sternum[1] + (mal[1] - sternum[1]) * w, sternum[2] + (mal[2] - sternum[2]) * w };
                    var dir = new[] { centre[0] - q[0], centre[1] - q[1], centre[2] - q[2] };
                    var col = TissueColumn.Sample(d, StabChannel.SkinEntry(d, q, dir), dir, 0.08);
                    var bone = col.Intervals.FirstOrDefault(iv => iv.Kind == TissueKind.Bone && iv.From_m < 0.05);
                    if (bone != null) walls.Add(bone.To_m + 0.003);
                }
                double wall = walls.Count > 0 ? walls.Average() : 0.03;
                list.Add(new SkinCutSpec { Start = sternum, End = mal, Inside = centre, Depth_m = wall, HalfGape_m = ThoraxHalfGape_m, StopAtOrgan = true, ThroughBone = true, Segments = thorax, Cavity_m = ThoraxCavity_m, Refine_m = 0.0025 });
            }
            return list;
        }
    }
}
