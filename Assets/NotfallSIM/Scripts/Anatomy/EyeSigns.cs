using System;

namespace NotfallSIM.Anatomy
{
    /// <summary>Was an den Augen zu sehen ist: Lidschluss 0..1 und Pupillendurchmesser.</summary>
    public struct EyeState
    {
        public float LidClosure, PupilRight_mm, PupilLeft_mm;
        /// <summary>Blinzeln und Augenbewegungen nur bei wachem Patienten.</summary>
        public bool Awake;
    }

    /// <summary>
    /// Augenzeichen aus dem Zustand der Simulation (ohne Unity, getestet). Lider nach dem Augenanteil der Glasgow Coma Scale
    /// (Teasdale &amp; Jennett 1974): ab 14 offen, 11–13 schläfrig (auf Ansprache offen), 9–10 fast zu (öffnet auf Schmerz), ≤ 8 geschlossen;
    /// in Narkose geschlossen. Pupillen: 3 mm im hellen Raum; Einklemmung weitet die Pupille auf der Seite der Blutung (N. oculomotorius);
    /// Opioid eng; im Kreislaufstillstand werden beide binnen einer Minute weit. Millimeterwerte: Annahmen im üblichen Bereich.
    /// </summary>
    public static class EyeSigns
    {
        public const float Normal_mm = 3.2f, Blown_mm = 6.8f, Opioid_mm = 1.9f, Arrest_mm = 6.5f, ArrestTime_s = 60;

        /// <param name="lesionSide">Seite der Raumforderung: 1 rechts, −1 links, 0 unbekannt</param>
        public static EyeState Evaluate(double gcs, bool anaesthesia, bool arrest, double arrest_s, bool anisocoria, int lesionSide, bool opioid, double bloodLoss)
        {
            var s = new EyeState();
            s.Awake = !anaesthesia && !arrest && gcs >= 11;
            s.LidClosure = anaesthesia ? 1f : arrest ? 0.55f : gcs >= 14 ? 0f : gcs >= 11 ? 0.35f : gcs >= 9 ? 0.85f : 1f;
            float p = opioid ? Opioid_mm : Normal_mm + (float)Math.Max(0, Math.Min(1, (bloodLoss - 0.15) / 0.25)) * 1.0f;   // Schock: Sympathikus weitet leicht
            s.PupilRight_mm = s.PupilLeft_mm = p;
            if (anisocoria && lesionSide >= 0) s.PupilRight_mm = Blown_mm;
            if (anisocoria && lesionSide < 0) s.PupilLeft_mm = Blown_mm;
            if (arrest)
            {
                float k = (float)Math.Max(0, Math.Min(1, arrest_s / ArrestTime_s));
                s.PupilRight_mm += (Math.Max(Arrest_mm, s.PupilRight_mm) - s.PupilRight_mm) * k;
                s.PupilLeft_mm += (Math.Max(Arrest_mm, s.PupilLeft_mm) - s.PupilLeft_mm) * k;
            }
            return s;
        }

        /// <summary>Augapfelmitten (rechts, links) und Radius aus dem Netz „eyeball“ (enthält beide Augen); Modelleinheiten.</summary>
        public static bool Centers(AnatomyData data, out float[] right, out float[] left, out float radius)
        {
            right = left = null; radius = 0;
            var m = data.Meshes.Find(x => x.Info != null && x.Info.name == "eyeball");
            if (m == null) return false;
            foreach (int side in new[] { 1, -1 })
            {
                float[] lo = { 9, 9, 9 }, hi = { -9, -9, -9 };
                for (int i = 0; i + 2 < m.Positions.Length; i += 3)
                {
                    if (m.Positions[i] * side <= 0) continue;
                    for (int k = 0; k < 3; k++) { lo[k] = Math.Min(lo[k], m.Positions[i + k]); hi[k] = Math.Max(hi[k], m.Positions[i + k]); }
                }
                float r = ((hi[0] - lo[0]) + (hi[1] - lo[1])) / 4;
                // vorn sitzt die Hornhaut auf: Mitte der Kugel von der Rückseite aus
                var c = new[] { (lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2] + r };
                if (side > 0) right = c; else left = c;
                radius += r / 2;
            }
            return true;
        }

        /// <summary>Lidrand (oben, bei offenem Auge) je Azimut aus der Form „Lidschluss“: Höhenwinkel (Grad) und Weg bis zum Unterlid (Grad).
        /// Azimut −40…44° in Schritten von 4°, nach außen positiv.</summary>
        public static void LidMargin(AnatomyMeshData skin, int shape, float[] c, int side, out float[] az, out float[] upper, out float[] gap)
        {
            const int N = 22; az = new float[N]; upper = new float[N]; gap = new float[N];
            for (int b = 0; b < N; b++) { az[b] = -40 + 4 * b; upper[b] = 99; }
            var d = skin.BlendShapes[shape]; var p = skin.Positions; const double deg = 180 / Math.PI;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < p.Length; i += 3)
                {
                    double m = Math.Sqrt(d[i] * d[i] + d[i + 1] * d[i + 1] + d[i + 2] * d[i + 2]); if (m < 1e-5) continue;
                    double x = (p[i] - c[0]) * side, y = p[i + 1] - c[1], z = p[i + 2] - c[2], r = Math.Sqrt(x * x + y * y + z * z);
                    double a = Math.Atan2(x, z) * deg, e = Math.Atan2(y, Math.Sqrt(x * x + z * z)) * deg, w = 2 * Math.Asin(Math.Min(1, m / (2 * r))) * deg;
                    for (int b = 0; b < N; b++)
                    {
                        if (Math.Abs(a - az[b]) > 4) continue;
                        if (pass == 0) gap[b] = Math.Max(gap[b], (float)w);
                        else if (w > 0.93 * gap[b]) upper[b] = Math.Min(upper[b], (float)e);
                    }
                }
            for (int b = 0; b < N; b++) if (upper[b] > 98) { upper[b] = -5; gap[b] = 0; }
            // glätten (Netzauflösung 1,2 mm ≈ 4°)
            for (int it = 0; it < 2; it++)
            {
                var u = (float[])upper.Clone(); var g = (float[])gap.Clone();
                for (int b = 1; b + 1 < N; b++) { upper[b] = (u[b - 1] + 2 * u[b] + u[b + 1]) / 4; gap[b] = (g[b - 1] + 2 * g[b] + g[b + 1]) / 4; }
            }
        }
    }
}
