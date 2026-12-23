using System;

namespace NotfallSIM.Anatomy
{
    /// <summary>
    /// Wann und wie die Haut aufreißt (ohne Unity, getestet). Liefert Schnittvorgaben (<see cref="SkinCutSpec"/>, Modelleinheiten)
    /// für <see cref="SkinCut"/>:
    /// <list type="bullet">
    /// <item>Platzwunde: stumpfe Kraft über Knochen dicht unter der Haut — ab 4000 N mit stumpfem Gegenstand (Sharkey 2012,
    /// Kopfschwarte Schwein), ab 1800 N mit einer Kante (Gadd 1970: 400–1800 N für die vollständige Durchtrennung der Kopfschwarte
    /// mit Metall- und Glaskanten, obere Grenze für stumpfe Kanten). „Dicht“ = Knochen höchstens <c>thinTissue_m</c> unter der Haut im
    /// Anatomiemodell. Riss bis auf den Knochen, entlang der Kante bzw. der Spaltlinie.</item>
    /// <item>Stich/Pfählung: Spalt so breit wie die Klinge bzw. der Durchmesser; runde Gegenstände hinterlassen einen Spalt entlang
    /// der Spaltlinie (Langers gestanzte runde Löcher wurden länglich).</item>
    /// <item>Spaltlinien (Langer): Richtung der Fasern des ersten Muskels unter der Haut (Langer-Linien verlaufen meist parallel zu
    /// den Muskelfasern darunter). Ein Schnitt quer dazu klafft mehr als einer entlang — Verhältnis ist eine Annahme.</item>
    /// </list>
    /// </summary>
    public static class SkinTear
    {
        static double Dot(float[] a, float[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        static float[] Norm(float[] a) { double l = Math.Sqrt(Dot(a, a)); return l < 1e-9 ? null : new[] { (float)(a[0] / l), (float)(a[1] / l), (float)(a[2] / l) }; }
        static float[] Sub(float[] a, float[] b) => new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };

        /// <summary>Richtung in der Hautebene (senkrecht zu <paramref name="outward"/>), null wenn (fast) parallel zur Normale.</summary>
        public static float[] InPlane(float[] dir, float[] outward)
        {
            if (dir == null || outward == null) return null;
            var n = Norm(outward); if (n == null) return null;
            double d = Dot(dir, n);
            var p = new[] { (float)(dir[0] - d * n[0]), (float)(dir[1] - d * n[1]), (float)(dir[2] - d * n[2]) };
            double l = Math.Sqrt(Dot(p, p)), l0 = Math.Sqrt(Dot(dir, dir));
            return l < 0.3 * l0 ? null : Norm(p);
        }

        /// <summary>Spaltlinie: Faserrichtung des ersten Muskels unter der Haut, in die Hautebene gelegt; null = unbekannt.</summary>
        public static float[] LangerDir(TissueColumn col, float[] outward)
        {
            if (col == null) return null;
            foreach (var iv in col.Intervals)
                if (iv.Kind == TissueKind.Muscle && iv.Fiber != null) return InPlane(iv.Fiber, outward);
            return null;
        }

        /// <summary>Klaffen relativ zum Querschnitt: 1 quer zur Spaltlinie, <paramref name="along"/> entlang (dazwischen sin²).</summary>
        public static double GapeFactor(float[] cutDir, float[] langer, double along)
        {
            var c = Norm(cutDir);
            if (c == null || langer == null) return 1;
            double cs = Dot(c, langer);
            return along + (1 - along) * (1 - cs * cs);
        }

        static SkinCutSpec Spec(float[] center, float[] dir, double length, float[] inside, double depth, double halfGape)
        {
            float h = (float)(length / 2);
            return new SkinCutSpec
            {
                Start = new[] { center[0] - dir[0] * h, center[1] - dir[1] * h, center[2] - dir[2] * h },
                End = new[] { center[0] + dir[0] * h, center[1] + dir[1] * h, center[2] + dir[2] * h },
                Inside = inside, Depth_m = depth, HalfGape_m = halfGape,
            };
        }

        /// <summary>Kraftschwelle der Platzwunde für eine Kontaktfläche (cm², 0 = unbekannt → stumpf).</summary>
        public static double LacerationThreshold(CrashMarkRules r, double area_cm2)
        {
            bool edge = area_cm2 > 0 && r.edgeArea_cm2 > 0 && area_cm2 <= r.edgeArea_cm2 && r.edgeLacerationForce_N > 0;
            return edge ? r.edgeLacerationForce_N : r.lacerationForce_N;
        }

        /// <summary>Liegt Knochen so dicht unter der Haut, dass stumpfe Kraft die Haut gegen ihn aufplatzen lässt?</summary>
        public static bool ThinOverBone(CrashMarkRules r, TissueColumn col) =>
            col != null && r.thinTissue_m > 0 && col.BoneAt_m <= r.thinTissue_m;

        /// <summary>
        /// Platzwunde aus einem stumpfen Kontakt (Modelleinheiten) oder null. Richtung: entlang der Kante (Längsachse des Gegenstands),
        /// sonst entlang der Spaltlinie, sonst <paramref name="fallbackAxis"/>. Länge wächst mit √(F/Schwelle) (Annahme), Tiefe bis zum
        /// Knochen; klafft halb so weit wie ein Schnitt gleicher Länge (Gewebebrücken, Annahme).
        /// </summary>
        public static SkinCutSpec Laceration(CrashMarkRules r, ContactSummary c, TissueColumn col, double area_cm2, float[] fallbackAxis)
        {
            if (r == null || c?.ModelPoint == null || c.ModelInside == null || col == null) return null;
            double thr = LacerationThreshold(r, area_cm2);
            if (thr <= 0 || c.PeakForce_N < thr || !ThinOverBone(r, col)) return null;
            var outward = Sub(c.ModelPoint, c.ModelInside);
            var langer = LangerDir(col, outward);
            var dir = InPlane(c.PartnerAxis, outward) ?? langer ?? InPlane(fallbackAxis, outward) ?? InPlane(new[] { 0f, 1f, 0f }, outward) ?? InPlane(new[] { 1f, 0f, 0f }, outward);
            double len = Math.Min(r.tearMaxLength_m > 0 ? r.tearMaxLength_m : 0.08, (r.tearLength_m > 0 ? r.tearLength_m : 0.03) * Math.Sqrt(c.PeakForce_N / thr));
            double depth = double.IsInfinity(col.BoneAt_m) ? col.Subcutis_m + 0.003 : col.BoneAt_m;
            double gape = 0.5 * SkinCut.DefaultGape(len) * GapeFactor(dir, langer, r.gapeAlongLanger > 0 ? r.gapeAlongLanger : 1);
            var t = Spec(c.ModelPoint, dir, len, c.ModelInside, depth, gape);
            return Blunt(t, len);
        }

        /// <summary>Darstellung stumpfer Gewalt: gezackter Rand, Gewebebrücken, feines Netz am Rand (Rechtsmedizin: Zeichen der Riss-Quetschwunde).</summary>
        public static SkinCutSpec Blunt(SkinCutSpec s, double length)
        {
            s.Ragged_m = Math.Min(0.0026, 0.05 * length); s.Bridges = (int)Math.Round(Math.Max(3, Math.Min(9, length / 0.007))); s.Refine_m = 0.0012; s.Seed = (int)Math.Abs(s.Start[0] * 9973 + s.Start[1] * 7919) % 997;
            return s;
        }

        /// <summary>
        /// Einstich als Spalt: Breite = Klingenbreite in der erreichten Tiefe (Spitzenwinkel, höchstens <paramref name="maxWidth_m"/>)
        /// bzw. Durchmesser eines runden Gegenstands; Richtung entlang der Spaltlinie (Annahme auch für Klingen: Stellung der Klinge unbekannt).
        /// Tiefe in Modelleinheiten.
        /// </summary>
        public static SkinCutSpec Puncture(float[] point, float[] inside, double width, double depth, TissueColumn col, double gapeAlong)
        {
            if (point == null || inside == null || width < 0.003) return null;
            var outward = Sub(point, inside);
            var langer = LangerDir(col, outward);
            var dir = langer ?? InPlane(new[] { 0f, 1f, 0f }, outward) ?? InPlane(new[] { 1f, 0f, 0f }, outward);
            if (dir == null) return null;
            // Durchstich: Ränder klaffen wenig (Spalt entlang der Linie), Annahme wie beim Schnitt entlang der Linie
            double gape = SkinCut.DefaultGape(width) * GapeFactor(dir, langer, gapeAlong);
            var q = Spec(point, dir, width, inside, depth, gape); q.Refine_m = 0.0009; return q;
        }

        /// <summary>Breite einer Klinge in der Tiefe aus dem Spitzenwinkel (keilförmige Spitze), höchstens maxWidth.</summary>
        public static double BladeWidth(double depth_m, double tipAngle_deg, double maxWidth_m) =>
            Math.Min(maxWidth_m, 2 * depth_m * Math.Tan(tipAngle_deg * Math.PI / 360));

        /// <summary>Öffnung eines Schnitts nach der Spaltlinie (setzt <see cref="SkinCutSpec.HalfGape_m"/>).</summary>
        public static void ApplyLanger(SkinCutSpec spec, TissueColumn col, double gapeAlong)
        {
            if (spec?.Start == null || spec.End == null || col == null) return;
            var mid = new[] { (spec.Start[0] + spec.End[0]) / 2, (spec.Start[1] + spec.End[1]) / 2, (spec.Start[2] + spec.End[2]) / 2 };
            var outward = spec.Inside != null ? Sub(mid, spec.Inside) : null;
            var langer = LangerDir(col, outward);
            var d = Sub(spec.End, spec.Start);
            double len = Math.Sqrt(Dot(d, d));
            double baseGape = spec.HalfGape_m >= 0 ? spec.HalfGape_m : SkinCut.DefaultGape(len);
            spec.HalfGape_m = baseGape * GapeFactor(d, langer, gapeAlong);
        }
    }
}
