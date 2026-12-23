using System;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Brustkorb zwischen Brustbein und Wirbelsäule: Aufbau nach dem Masse-Feder-Dämpfer-Modell von Lobdell et al. (1973,
    /// „Impact Response of the Human Thorax“, Human Impact Response, Plenum), Parameter nach der Zusammenstellung von
    /// Thunnissen et al. (IRCOBI 1994, Tabelle 2):
    /// <list type="bullet">
    /// <item>Brustbein (wirksame Masse) 0,45 kg, Wirbelsäule 27,2 kg, Weichteile vor dem Brustbein 281 kN/m</item>
    /// <item>Lobdell: Rippenkorb 26,3 kN/m, ab 31,8 mm zusätzlich 78,8 kN/m, Dämpfung 0,525 kNs/m (Entlasten 1,23). Das passt nur
    /// zu Stößen mit 5–7 m/s: Bei Gurttempo (≈ 1 m/s) bräuchte es 3,0 kN für 46 mm, gemessen sind 1,14 kN (Kent 2004).</item>
    /// <item>Deshalb hier <b>an beide Datensätze angepasst</b> (keine Messwerte einzelner Bauteile): weichere Federn 6,2 kN/m und ab
    /// 42,6 mm zusätzlich 115 kN/m, Dämpfung 315·v^1,72 N (wächst stärker als das Tempo), Entlasten im Verhältnis Lobdells.
    /// Bei 23 mm trägt die Feder ≈ 1/4 der Kraft — wie Kents Restkraft nach Relaxation (0,1–0,3; Kent 2003).
    /// Ungeprüft: Gurttempo über 46 mm, Stöße über 7,2 m/s.</item>
    /// <item>Viskoelastisches Glied parallel: Feder 13,2 kN/m in Reihe mit Dämpfer 0,18 kNs/m (Maxwell)</item>
    /// </list>
    /// Eindrückung d &gt; 0 = Brustbein Richtung Wirbelsäule, Geschwindigkeit v &gt; 0 = eindrückend.
    /// </summary>
    public static class ThoraxModel
    {
        public const double SternumMass_kg = 0.45, SpineMass_kg = 27.2, SkinStiffness_N_per_m = 281e3;
        public const double PrimaryStiffness_N_per_m = 6.2e3, SecondaryStiffness_N_per_m = 115e3, SecondaryOnset_m = 0.0426;
        /// <summary>Dämpfungskraft beim Eindrücken = Coefficient · v^Exponent (N, v in m/s); Entlasten × 1230/525 (Lobdell).</summary>
        public const double DampingCoefficient = 315, DampingExponent = 1.72, DecompressionRatio = 1230.0 / 525.0;
        public const double MaxwellStiffness_N_per_m = 13.2e3, MaxwellDamping_Ns_per_m = 180;

        /// <summary>
        /// Kent, Lessley &amp; Sherwood 2004 (Stapp Car Crash J 48, 15 Leichen, ≈ 1 m/s): Reaktionskraft hinter dem Rücken für 4,6 cm
        /// Brustbein-Eindrückung — Stempel (Ø 15,2 cm) 1,14 kN, einzelner Schräggurt 2,28 kN.
        /// </summary>
        public const double KentHubForce_N = 1140, KentBeltForce_N = 2280, KentDeflection_m = 0.046;

        /// <summary>
        /// Anteil der Schultergurtkraft, der das Brustbein des Stempel-Modells eindrückt: gleiche Eindrückung wie der Stempel bei
        /// doppelter Kraft → 0,5. Der Rest geht über Schlüsselbein, Schulter und Rippen in den Thorax.
        /// </summary>
        public const double BeltSternumShare = KentHubForce_N / KentBeltForce_N;

        /// <summary>Federkraft des Rippenkorbs (N) bei Eindrückung d (m), ohne Dämpfung.</summary>
        public static double Elastic(double d) =>
            PrimaryStiffness_N_per_m * d + (d > SecondaryOnset_m ? SecondaryStiffness_N_per_m * (d - SecondaryOnset_m) : 0);

        /// <summary>Nur der zweite Federanteil (N) — den gibt im Ragdoll der Treiber, die erste Feder hält Unity.</summary>
        public static double Secondary(double d) => d > SecondaryOnset_m ? SecondaryStiffness_N_per_m * (d - SecondaryOnset_m) : 0;

        /// <summary>Wirksame Dämpfung F/v (Ns/m) bei der Geschwindigkeit v (m/s, positiv = eindrückend).</summary>
        public static double Damping(double v) =>
            (v > 0 ? 1 : DecompressionRatio) * DampingCoefficient * Math.Pow(Math.Abs(v), DampingExponent - 1);

        /// <summary>Kraft (N) beim Eindrücken mit konstanter Geschwindigkeit bis zur Eindrückung d (Prüfmaschine wie bei Kent).</summary>
        public static double RampForce(double speed_m_s, double deflection_m, double dt = 1e-5)
        {
            double fm = 0;
            for (double d = 0; d < deflection_m; d += speed_m_s * dt) fm = MaxwellStep(fm, speed_m_s, dt);
            return Elastic(deflection_m) + Damping(speed_m_s) * speed_m_s + fm;
        }

        /// <summary>
        /// Kraft im Maxwell-Glied nach einem Schritt dt (implizit in der Kraft, stabil für jedes dt):
        /// dF/dt = k·v − F·k/c.
        /// </summary>
        public static double MaxwellStep(double force, double v, double dt) =>
            (force + MaxwellStiffness_N_per_m * v * dt) / (1 + MaxwellStiffness_N_per_m * dt / MaxwellDamping_Ns_per_m);

        /// <summary>
        /// Pendelversuch wie bei Kroell/Lobdell nachrechnen: Stoßkörper (Masse, Geschwindigkeit) über die Weichteilfeder
        /// auf das Brustbein, Wirbelsäule frei. Liefert größte Stoßkraft (N), größte Eindrückung (m) und die Hysterese
        /// (Anteil der Arbeit beim Eindrücken, der nicht zurückkommt).
        /// </summary>
        public static void SimulateImpact(double impactorMass_kg, double speed_m_s, out double maxForce_N, out double maxDeflection_m,
                                          out double hysteresis, double dt = 1e-6)
        {
            double x1 = 0, x2 = 0, x3 = 0, v1 = speed_m_s, v2 = 0, v3 = 0, fm = 0, t = 0;
            double wIn = 0, wOut = 0;
            maxForce_N = 0; maxDeflection_m = 0;
            while (t < 0.1)
            {
                double d = x2 - x3, vd = v2 - v3;
                double f12 = Math.Max(0, SkinStiffness_N_per_m * (x1 - x2));
                fm = MaxwellStep(fm, vd, dt);
                double f23 = Elastic(d) + Damping(vd) * vd + fm;
                if (d <= 0 && f23 < 0) f23 = 0;
                v1 -= f12 / impactorMass_kg * dt;
                v2 += (f12 - f23) / SternumMass_kg * dt;
                v3 += f23 / SpineMass_kg * dt;
                double dx1 = v1 * dt, dx2 = v2 * dt, dx3 = v3 * dt;
                // Arbeit des Stoßkörpers an der Brust (Kraft × Weg der Eindrückung, getrennt nach Richtung)
                double dd = dx2 - dx3;
                if (dd > 0) wIn += f23 * dd; else wOut -= f23 * dd;
                x1 += dx1; x2 += dx2; x3 += dx3; t += dt;
                maxForce_N = Math.Max(maxForce_N, f12);
                maxDeflection_m = Math.Max(maxDeflection_m, d);
                if (t > 0.005 && f12 == 0 && vd < 0 && d < 0.002) break;
            }
            hysteresis = wIn > 0 ? Math.Max(0, 1 - wOut / wIn) : 0;
        }
    }
}
