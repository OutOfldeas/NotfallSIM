using System;
using System.Collections.Generic;
using System.Linq;

namespace NotfallSIM.Anatomy
{
    /// <summary>Beschriebener Wundort (Klinikersprache), z. B. „im 5. Zwischenrippenraum links in der vorderen Axillarlinie“.</summary>
    public class WoundSiteInfo
    {
        /// <summary>Ort mit Präposition: „im 5. Zwischenrippenraum links in der vorderen Axillarlinie“, „im linken Oberbauch“.</summary>
        public string Ort;
        /// <summary>Durchtritt durch die Brustwand im Akkusativ: „den 5. ICR“ bzw. „die 5. Rippe“; null außerhalb des Thorax.</summary>
        public string Durch;
        /// <summary>Getroffener Lungenlappen („Unterlappen“), sonst null.</summary>
        public string Lappen;
        public int Icr;           // Zwischenrippenraum (1–11), 0 = keiner
        public int Rib;           // Einstich über dieser Rippe, 0 = keiner
        public override string ToString() => Ort + (Durch != null ? $" (durch {Durch})" : "") + (Lappen != null ? $", {Lappen}" : "");
    }

    /// <summary>
    /// Wundort aus dem Hauteintritt im Anatomiemodell (BodyParts3D, Ruhelage; x nach rechts, y nach oben, z nach vorn).
    /// Thorax: Zwischenrippenraum aus den Rippen- und Knorpelnetzen in der Projektion des Einstichs, Orientierungslinie
    /// aus Brustbein (parasternal), Schlüsselbeinmitte (Medioklavikularlinie), Winkel (Axillarlinien 62°/90°/118° von vorn,
    /// Annahme), unterem Skapulawinkel (Skapularlinie) und Wirbelsäule (paravertebral). Bauch: neun Regionen
    /// (Medioklavikularlinien, Subkostalebene am tiefsten Punkt der 10. Rippe, Ebene des Beckenkamms), Flanke, Lendenregion.
    /// Hals: vorn/seitlich/Nacken. Oberschenkel: Seite und Drittel. Ohne Unity, getestet.
    /// </summary>
    public static class WoundSite
    {
        static readonly string[] Ordinal = { "", "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth", "ninth", "tenth", "eleventh", "twelfth" };
        const double AalDeg = 62, MalDeg = 90, PalDeg = 118;

        static AnatomyMeshData Mesh(AnatomyData d, string name) => d.Meshes.FirstOrDefault(m => m.Info != null && m.Info.name == name);

        static IEnumerable<(float x, float y, float z)> Verts(AnatomyMeshData m)
        {
            if (m?.Positions == null) yield break;
            for (int i = 0; i + 2 < m.Positions.Length; i += 3) yield return (m.Positions[i], m.Positions[i + 1], m.Positions[i + 2]);
        }

        static (float x, float y, float z) Mean(AnatomyMeshData m)
        {
            double x = 0, y = 0, z = 0; int n = 0;
            foreach (var v in Verts(m)) { x += v.x; y += v.y; z += v.z; n++; }
            return n == 0 ? (0f, 0f, 0f) : ((float)(x / n), (float)(y / n), (float)(z / n));
        }

        static double Deg(double x, double z, double cz) => Math.Atan2(Math.Abs(x), z - cz) * 180 / Math.PI;

        /// <param name="entry">Hauteintritt (Modellkoordinaten)</param>
        /// <param name="region">Region des getroffenen Körperteils (Sensor): „Thorax“, „Abdomen“, „Becken“, „Hals“, „Kopf“, „Oberschenkel rechts“ …</param>
        /// <param name="reached">erreichte Strukturen des Stichkanals (für den Lungenlappen), darf null sein</param>
        public static WoundSiteInfo Describe(AnatomyData data, float[] entry, string region, IEnumerable<ChannelHit> reached = null)
        {
            if (data == null || entry == null || entry.Length < 3) return null;
            float x = entry[0], y = entry[1], z = entry[2];
            string seite = x >= 0 ? "rechts" : "links";
            WoundSiteInfo info;
            region = region ?? "";
            if (region.StartsWith("Oberschenkel") || region.StartsWith("Unterschenkel")) info = Limb(data, entry, region);
            else if (region == "Hals" || region == "Kopf") info = Neck(data, x, y, z, seite);
            else if (region == "Abdomen" || region == "Becken") info = Abdomen(data, x, y, z, seite);
            else info = Thorax(data, x, y, z, seite);
            if (info == null) return null;
            var lobe = reached?.FirstOrDefault(h => h.Label != null && h.Label.Contains("lappen") && h.Label.Contains("Lunge"));
            if (lobe != null) info.Lappen = lobe.Label.Split(' ')[0];
            return info;
        }

        // ---------------------------------------------------------------- Thorax

        static WoundSiteInfo Thorax(AnatomyData d, float x, float y, float z, string seite)
        {
            var sternum = Mesh(d, "body of sternum");
            var spine = Mesh(d, "sixth thoracic vertebra");
            if (sternum == null || spine == null) return null;
            float cz = (Mean(sternum).z + Mean(spine).z) / 2;
            string side = x >= 0 ? "right" : "left";
            double th = Deg(x, z, cz);
            bool front = z > cz;

            string linie = Line(d, x, z, cz, th, front);
            bool sternal = linie == "über dem Brustbein";
            if (sternal) x = (x >= 0 ? 1 : -1) * (Verts(sternum).Max(v => Math.Abs(v.x)) + 0.008f);   // Höhe am Sternalrand zählen
            // Rippen in der Projektion des Einstichs: vorn und hinten senkrecht nach innen (gleiches x), seitlich waagerecht (gleiches z)
            // — so wie Zwischenrippenräume an der Brustwand getastet und gezählt werden
            var ribs = new List<(int n, double yc, double lo, double hi)>();
            for (int n = 1; n <= 12; n++)
            {
                var ys = new List<double>();
                foreach (var name in new[] { $"{side} {Ordinal[n]} rib", $"{side} {Ordinal[n]} costal cartilage" })
                    foreach (var v in Verts(Mesh(d, name)))
                        if (Math.Sign(v.x) == Math.Sign(x == 0 ? 1e-6f : x) && Projects(v.x, v.z, x, z, cz, th)) ys.Add(v.y);
                if (ys.Count < 3) continue;
                ys.Sort();
                // Dicke ohne Ausreißer (10.–90. Perzentil): die Rippe fällt nach lateral ab, ein breites Fenster machte sie zu dick
                ribs.Add((n, ys[ys.Count / 2], ys[(int)(ys.Count * 0.1)], ys[(int)(ys.Count * 0.9)]));
            }

            var info = new WoundSiteInfo();
            var on = ribs.FirstOrDefault(r => y >= r.lo && y <= r.hi);
            var above = ribs.Where(r => r.yc > y).OrderBy(r => r.yc).FirstOrDefault();
            var below = ribs.Where(r => r.yc < y).OrderByDescending(r => r.yc).FirstOrDefault();
            if (sternal)
            {
                info.Ort = on.n > 0 ? $"über dem Brustbein in Höhe der {on.n}. Rippe" : above.n > 0 ? $"über dem Brustbein in Höhe des {above.n}. ICR" : "über dem Brustbein";
                info.Durch = "das Brustbein";
                info.Rib = on.n; info.Icr = on.n > 0 ? 0 : above.n;
                return info;
            }
            if (on.n > 0)
            {
                info.Rib = on.n;
                info.Ort = $"über der {on.n}. Rippe {seite} {linie}";
                info.Durch = $"die {on.n}. Rippe";
            }
            else if (above.n > 0 && below.n > 0)
            {
                info.Icr = above.n;
                info.Ort = $"im {above.n}. Zwischenrippenraum {seite} {linie}";
                info.Durch = $"den {above.n}. ICR";
            }
            else if (above.n == 0)
            {
                var clav = Mesh(d, $"{side} clavicle");
                bool supra = clav != null && y > Verts(clav).Min(v => v.y);
                info.Ort = supra ? $"supraklavikulär {seite}" : $"im 1. Zwischenrippenraum {seite} {linie}";
                if (!supra) { info.Icr = 1; info.Durch = "den 1. ICR"; }
            }
            else
                info.Ort = $"unterhalb des Rippenbogens {seite} {linie}";
            return info;
        }

        static bool Projects(float vx, float vz, float x, float z, float cz, double th)
        {
            const float w = 0.006f;
            if (th < 50) return vz > cz && Math.Abs(vx - x) < w;
            if (th > 130) return vz < cz && Math.Abs(vx - x) < w;
            return Math.Abs(vz - z) < w;
        }

        /// <summary>Orientierungslinie am Thorax (mit Präposition), zwischen zwei Linien „zwischen …“.</summary>
        static string Line(AnatomyData d, float x, float z, float cz, double th, bool front)
        {
            var sternum = Mesh(d, "body of sternum");
            float half = Verts(sternum).Max(v => Math.Abs(v.x));
            if (front && Math.Abs(x) < half) return "über dem Brustbein";
            string side = x >= 0 ? "right" : "left";
            var clav = Mesh(d, $"{side} clavicle");
            double mcl = clav != null ? (Verts(clav).Min(v => Math.Abs(v.x)) + Verts(clav).Max(v => Math.Abs(v.x))) / 2 : 0.08;
            var scap = Mesh(d, $"{side} scapula");
            (float x, float y, float z) tip = scap != null ? Verts(scap).OrderBy(v => v.y).First() : (0.1f, 0f, -0.1f);
            var spine = Mesh(d, "sixth thoracic vertebra");
            float spineHalf = spine != null ? Verts(spine).Max(v => Math.Abs(v.x)) : 0.035f;
            if (!front && Math.Abs(x) < spineHalf * 0.5f) return "über der Wirbelsäule";
            // Winkel der Linien auf Höhe des Einstichs (vorne über x, hinten über x, seitlich fest)
            double zf = front ? z : Math.Max(z, cz + 0.01);
            double zb = !front ? z : Math.Min(z, cz - 0.01);
            var lines = new List<(string key, double deg)>
            {
                ("PS", Deg(half + 0.015, zf, cz)),
                ("MCL", Deg(mcl, zf, cz)),
                ("VAL", AalDeg), ("MAL", MalDeg), ("HAL", PalDeg),
                ("SKL", Deg(Math.Abs(tip.x), zb, cz)),
                ("PV", Deg(spineHalf + 0.02, zb, cz)),
            };
            lines = lines.OrderBy(l => l.deg).ToList();
            int k = 0;
            for (int i = 1; i < lines.Count; i++) if (Math.Abs(lines[i].deg - th) < Math.Abs(lines[k].deg - th)) k = i;
            int nb = th > lines[k].deg ? k + 1 : k - 1;
            if (nb >= 0 && nb < lines.Count)
            {
                double gap = Math.Abs(lines[nb].deg - lines[k].deg);
                if (Math.Abs(th - lines[k].deg) > 0.3 * gap) return Between(lines[Math.Min(k, nb)].key, lines[Math.Max(k, nb)].key);
            }
            return On(lines[k].key);
        }

        static readonly Dictionary<string, string> OnLine = new Dictionary<string, string>
        {
            { "PS", "parasternal" }, { "MCL", "in der Medioklavikularlinie" }, { "VAL", "in der vorderen Axillarlinie" },
            { "MAL", "in der mittleren Axillarlinie" }, { "HAL", "in der hinteren Axillarlinie" }, { "SKL", "in der Skapularlinie" },
            { "PV", "paravertebral" },
        };
        static readonly Dictionary<string, string> BetweenLines = new Dictionary<string, string>
        {
            { "PS-MCL", "zwischen Parasternal- und Medioklavikularlinie" },
            { "MCL-VAL", "zwischen Medioklavikular- und vorderer Axillarlinie" },
            { "VAL-MAL", "zwischen vorderer und mittlerer Axillarlinie" },
            { "MAL-HAL", "zwischen mittlerer und hinterer Axillarlinie" },
            { "HAL-SKL", "zwischen hinterer Axillar- und Skapularlinie" },
            { "SKL-PV", "zwischen Skapular- und Paravertebrallinie" },
        };
        static string On(string k) => OnLine.TryGetValue(k, out var s) ? s : "paravertebral";
        static string Between(string a, string b) => BetweenLines.TryGetValue(a + "-" + b, out var s) ? s : On(a);

        // ---------------------------------------------------------------- Bauch

        static WoundSiteInfo Abdomen(AnatomyData d, float x, float y, float z, string seite)
        {
            var l2 = Mesh(d, "second lumbar vertebra");
            var r10 = Mesh(d, x >= 0 ? "right tenth rib" : "left tenth rib");
            var hip = Mesh(d, x >= 0 ? "right hip bone" : "left hip bone");
            var clav = Mesh(d, x >= 0 ? "right clavicle" : "left clavicle");
            if (l2 == null || r10 == null || hip == null) return null;
            // Mitte zwischen Wirbelkörper und Bauchwand (Bauchwand ~ 12 cm vor dem Wirbelkörper, Annahme für die Winkel)
            float cz = Mean(l2).z + 0.06f;
            double th = Deg(x, z, cz);
            double mcl = clav != null ? (Verts(clav).Min(v => Math.Abs(v.x)) + Verts(clav).Max(v => Math.Abs(v.x))) / 2 : 0.08;
            double sub = Verts(r10).Min(v => v.y);                 // Subkostalebene (tiefster Punkt des Rippenbogens)
            double crest = Verts(hip).Max(v => v.y) - 0.015;       // Beckenkamm (Intertuberkularebene, etwa)
            string adj = x >= 0 ? "rechten" : "linken";
            var info = new WoundSiteInfo();
            if (th > 115)
                info.Ort = Math.Abs(x) < 0.02 ? "über der Lendenwirbelsäule" : y < crest ? $"am Gesäß {seite}" : $"in der Lendenregion {seite}";
            else if (th > 70)
                info.Ort = y < crest ? $"in der Leiste {seite}" : $"in der {adj} Flanke";
            else if (y >= sub)
                info.Ort = Math.Abs(x) < mcl ? "im Epigastrium" : $"im {adj} Oberbauch";
            else if (y >= crest)
                info.Ort = Math.Abs(x) < mcl * 0.5 ? "periumbilikal" : $"im {adj} Mittelbauch";
            else
                info.Ort = Math.Abs(x) < mcl * 0.5 ? "im Unterbauch suprapubisch" : $"im {adj} Unterbauch";
            return info;
        }

        // ---------------------------------------------------------------- Hals

        static WoundSiteInfo Neck(AnatomyData d, float x, float y, float z, string seite)
        {
            var c5 = Mesh(d, "fifth cervical vertebra");
            float cz = c5 != null ? Mean(c5).z + 0.035f : 0.02f;
            double th = Deg(x, z, cz);
            string ort = th < 35 ? (Math.Abs(x) < 0.01 ? "vorn in der Halsmitte" : $"vorn am Hals {seite}")
                       : th < 115 ? $"seitlich am Hals {seite}" : $"im Nacken {seite}";
            return new WoundSiteInfo { Ort = ort };
        }

        // ---------------------------------------------------------------- Bein

        static WoundSiteInfo Limb(AnatomyData d, float[] p, string region)
        {
            string side = region.EndsWith("rechts") ? "rechts" : "links";
            bool thigh = region.StartsWith("Oberschenkel");
            var j = d.Header?.joints;
            float[] a = j?.FirstOrDefault(q => q.name == (thigh ? "Hüfte " : "Knie ") + side)?.pos;
            float[] b = j?.FirstOrDefault(q => q.name == (thigh ? "Knie " : "Sprunggelenk ") + side)?.pos;
            if (a == null || b == null) return null;
            double ax = b[0] - a[0], ay = b[1] - a[1], az = b[2] - a[2], L2 = ax * ax + ay * ay + az * az;
            double t = ((p[0] - a[0]) * ax + (p[1] - a[1]) * ay + (p[2] - a[2]) * az) / Math.Max(L2, 1e-9);
            double cx = a[0] + t * ax, cz = a[2] + t * az;
            double rx = p[0] - cx, rz = p[2] - cz;
            // rechts liegt +x außen; innen = Richtung Körpermitte
            double outward = side == "rechts" ? rx : -rx;
            string face = Math.Abs(rz) >= Math.Abs(outward) ? (rz > 0 ? "Vorderseite" : "Rückseite") : (outward > 0 ? "Außenseite" : "Innenseite");
            string third = t < 1 / 3.0 ? "proximales" : t < 2 / 3.0 ? "mittleres" : "distales";
            string adj = side == "rechts" ? "rechten" : "linken";
            return new WoundSiteInfo { Ort = $"an der {face} des {adj} {(thigh ? "Oberschenkels" : "Unterschenkels")}, {third} Drittel" };
        }
    }
}
