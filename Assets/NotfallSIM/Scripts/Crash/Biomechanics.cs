using System;
using System.Collections.Generic;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Verletzungskriterien aus der Crashtest-Biomechanik, gerechnet auf gleichmäßig abgetasteten Messreihen.
    /// Keine Unity-Abhängigkeit, damit alles außerhalb von Unity testbar ist.
    /// </summary>
    public static class Biomechanics
    {
        /// <summary>
        /// Head Injury Criterion: max über alle Zeitfenster [t1, t2] mit t2 − t1 ≤ window von
        /// (t2 − t1) · (mittlere Beschleunigung in g)^2,5. HIC15: window = 0,015 s.
        /// </summary>
        public static double Hic(IList<double> accel_g, double dt_s, double window_s = 0.015)
        {
            int n = accel_g.Count;
            if (n < 2) return 0;
            var cum = new double[n + 1];
            for (int i = 0; i < n; i++) cum[i + 1] = cum[i] + Math.Abs(accel_g[i]) * dt_s;
            int w = Math.Max(1, (int)Math.Round(window_s / dt_s));
            double best = 0;
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j <= Math.Min(n, i + w); j++)
                {
                    double T = (j - i) * dt_s;
                    double avg = (cum[j] - cum[i]) / T;
                    double hic = T * Math.Pow(avg, 2.5);
                    if (hic > best) best = hic;
                }
            return best;
        }

        /// <summary>
        /// „3-ms-Clip“: höchster Wert, der für mindestens 3 ms ununterbrochen überschritten wurde
        /// (Maximum der Fenster-Minima). Robust gegen einzelne Spitzen; für Beschleunigungen und Kräfte.
        /// FMVSS 208 verwendet die kumulative Variante — die zusammenhängende ist eine gängige Näherung.
        /// </summary>
        public static double Clip(IList<double> values, double dt_s, double duration_s = 0.003)
        {
            int n = values.Count;
            int k = Math.Max(1, (int)Math.Round(duration_s / dt_s));
            if (n < k) return 0;
            double best = 0;
            for (int i = 0; i + k <= n; i++)
            {
                double min = double.MaxValue;
                for (int j = i; j < i + k; j++) min = Math.Min(min, Math.Abs(values[j]));
                if (min > best) best = min;
            }
            return best;
        }

        /// <summary>Gleitender Mittelwert (einfacher Tiefpass gegen numerisches Rauschen der Physik-Engine).</summary>
        public static List<double> MovingAverage(IList<double> values, int samples)
        {
            var result = new List<double>(values.Count);
            double sum = 0;
            samples = Math.Max(1, samples);
            for (int i = 0; i < values.Count; i++)
            {
                sum += values[i];
                if (i >= samples) sum -= values[i - samples];
                result.Add(sum / Math.Min(i + 1, samples));
            }
            return result;
        }

        /// <summary>
        /// Kanalfilter nach SAE J211 / ISO 6487 (CFC): zweipoliger Butterworth-Tiefpass, einmal vorwärts und
        /// einmal rückwärts angewandt (vierpolig, ohne Phasenverschiebung). −3 dB bei etwa 1,65 × CFC.
        /// Übliche Klassen: Kopf 1000, Halskräfte 1000, Halsmomente 600, Brustwirbelsäule 180, Deflexion 600, Femur 600.
        /// Die Abtastrate sollte mindestens 10 × CFC betragen.
        /// </summary>
        public static List<double> Cfc(IList<double> x, double dt_s, double cfc)
        {
            double wd = 2 * Math.PI * cfc * 2.0775;
            double wa = Math.Sin(wd * dt_s / 2) / Math.Cos(wd * dt_s / 2);
            double d = 1 + Math.Sqrt(2) * wa + wa * wa;
            double a0 = wa * wa / d, a1 = 2 * a0, a2 = a0;
            double b1 = -2 * (wa * wa - 1) / d, b2 = (-1 + Math.Sqrt(2) * wa - wa * wa) / d;
            Func<IList<double>, double[]> pass = v =>
            {
                int n = v.Count;
                var y = new double[n];
                if (n == 0) return y;
                double x1 = v[0], x2 = v[0], y1 = v[0], y2 = v[0]; // Startwerte: Signal konstant fortgesetzt
                for (int i = 0; i < n; i++)
                {
                    y[i] = a0 * v[i] + a1 * x1 + a2 * x2 + b1 * y1 + b2 * y2;
                    x2 = x1; x1 = v[i]; y2 = y1; y1 = y[i];
                }
                return y;
            };
            var forward = pass(x);
            Array.Reverse(forward);
            var back = pass(forward);
            Array.Reverse(back);
            return new List<double>(back);
        }

        /// <summary>
        /// Viscous Criterion (Lau &amp; Viano 1986): max über t von V(t) · C(t), mit V = Eindrückgeschwindigkeit (m/s)
        /// und C = Eindrückung / Brustkorbtiefe. VC = 1,0 m/s entspricht etwa 25 % Risiko für AIS4+ am Thorax.
        /// </summary>
        public static double ViscousCriterion(IList<double> deflection_m, double dt_s, double chestDepth_m, double scale = 1.0)
        {
            double best = 0;
            for (int i = 1; i < deflection_m.Count - 1; i++)
            {
                double v = (deflection_m[i + 1] - deflection_m[i - 1]) / (2 * dt_s);
                double c = deflection_m[i] / chestDepth_m;
                if (v > 0 && c > 0) best = Math.Max(best, scale * v * c);
            }
            return best;
        }

        /// <summary>
        /// Neck Injury Criterion (FMVSS 208): Nij = Fz/Fzc + My/Myc, Maximum über alle Zeitpunkte und die vier
        /// Kombinationen (Zug/Druck × Flexion/Extension). Fz &gt; 0 = Zug, My &gt; 0 = Flexion.
        /// Intercepts Hybrid III 50. Perzentil Mann: Zug 6806 N, Druck 6160 N, Flexion 310 Nm, Extension 135 Nm.
        /// </summary>
        public static double Nij(IList<double> fz_N, IList<double> my_Nm,
                                 double tension = 6806, double compression = 6160, double flexion = 310, double extension = 135)
        {
            double best = 0;
            int n = Math.Min(fz_N.Count, my_Nm.Count);
            for (int i = 0; i < n; i++)
            {
                double f = fz_N[i] >= 0 ? fz_N[i] / tension : -fz_N[i] / compression;
                double m = my_Nm[i] >= 0 ? my_Nm[i] / flexion : -my_Nm[i] / extension;
                best = Math.Max(best, f + m);
            }
            return best;
        }

        // ---------- Hüfte bei Knieanprall (Rupp et al. 2002, 2003) ----------

        /// <summary>Mittlere Bruch-/Luxationskraft der Hüfte bei Kraft längs des Femurs in neutraler Sitzhaltung (N), Streuung
        /// (Rupp 2002: Acetabulumfrakturen bei 5,70 ± 1,38 kN, 17 Versuche mit festem Becken).</summary>
        public const double HipTolerance_N = 5700, HipToleranceSd_N = 1380;
        /// <summary>Neutrale Sitzhaltung des Fahrers (Grad Hüftbeugung) — Annahme: Sitzhaltung des Ragdolls.</summary>
        public const double HipNeutralFlex_deg = 90;
        /// <summary>Unter dieser Hüftbeugung (Grad) trifft Druck längs des Femurs das Pfannendach statt der Hinterwand: keine hintere
        /// Luxation, das Kriterium gilt nicht (Annahme; geprüft sind nur gebeugte Hüften, Rupp 2002/2003).</summary>
        public const double HipPosteriorFlex_deg = 60;

        /// <summary>Toleranz der Hüfte (N) je Haltung: −34 % bei 30° mehr Beugung, −18 % bei 10° Adduktion (Rupp 2003), linear
        /// dazwischen; weniger Beugung bzw. Abduktion erhöhen sie nicht (nicht gemessen), nie unter 30 %. 0 = Kriterium gilt in dieser
        /// Haltung nicht (Hüfte zu wenig gebeugt, z. B. Sturz auf die Füße).</summary>
        public static double HipTolerance(double flex_deg, double adduction_deg)
        {
            if (flex_deg < HipPosteriorFlex_deg) return 0;
            double f = 1 - 0.34 * Math.Max(0, flex_deg - HipNeutralFlex_deg) / 30;
            double a = 1 - 0.18 * Math.Max(0, adduction_deg) / 10;
            return HipTolerance_N * Math.Max(0.3, f) * Math.Max(0.3, a);
        }

        /// <summary>Größtes Verhältnis Druckkraft/Toleranz über die Zeit und der Index dazu (Kraft gefiltert, Druck positiv; Zug und Zeiten
        /// ohne gültige Toleranz zählen nicht).</summary>
        public static double MaxRatio(IList<double> force, IList<double> tolerance, out int index)
        {
            index = -1; double best = 0;
            for (int i = 0; i < Math.Min(force.Count, tolerance.Count); i++)
            {
                if (tolerance[i] <= 0) continue;
                double r = force[i] / tolerance[i];
                if (r > best) { best = r; index = i; }
            }
            return best;
        }

        // ---------- Heckanprall: Schlittenpuls (Euro NCAP Whiplash, Protokoll 4.2, Anhang III) ----------

        /// <summary>
        /// Puls des getroffenen Fahrzeugs beim Heckanprall: mittlere Beschleunigung linear zwischen den Euro-NCAP-Pulsen „mittel“
        /// (Δv 15,65 km/h, 47,85 m/s²) und „hoch“ (24,45 km/h, 63,15 m/s²), darüber und darunter weitergeführt (5–120 m/s²);
        /// Dauer = Δv / mittlere Beschleunigung. Form im Modell: Halbsinus (Spitze = π/2 · Mittel) — die Normpulse sind eher
        /// trapezförmig (Annahme).
        /// </summary>
        public static void RearPulse(double dv_kmh, out double duration_s, out double meanAccel_m_s2)
        {
            meanAccel_m_s2 = Math.Max(5, Math.Min(120, 47.85 + (dv_kmh - 15.65) * (63.15 - 47.85) / (24.45 - 15.65)));
            duration_s = dv_kmh / 3.6 / meanAccel_m_s2;
        }

        // ---------- HWS-Distorsion: Neck Injury Criterion (Boström et al. 1996) ----------

        /// <summary>
        /// Heckanprall: T1 wird im Fenster vor allem nach vorn beschleunigt (höchstens 45° neben der Blickrichtung, mindestens 1 m/s).
        /// Eingabe: Geschwindigkeitsänderung von T1 seit Beginn, Anteil nach vorn und Betrag (m/s).
        /// </summary>
        public static bool RearImpact(IList<double> forward_m_s, IList<double> change_m_s, double dt_s, double window_s = 0.15)
        {
            int n = Math.Min(Math.Min(forward_m_s.Count, change_m_s.Count), (int)Math.Round(window_s / dt_s) + 1), best = -1;
            for (int i = 0; i < n; i++) if (best < 0 || change_m_s[i] > change_m_s[best]) best = i;
            return best >= 0 && change_m_s[best] >= 1 && forward_m_s[best] >= 0.707 * change_m_s[best];
        }

        /// <summary>
        /// NIC = 0,2 · a_rel + v_rel² (m²/s²), a_rel = a_x(T1) − a_x(Kopf am Hinterhauptskondylus), v_rel = Integral davon, x = vorn
        /// im Rahmen des Thorax. Gewertet in der Retraktion (v_rel ≥ 0: T1 schneller nach vorn als der Kopf, Heckanprall) bis
        /// <paramref name="window_s"/>; Beschleunigungen CFC 60 (Euro NCAP). Eingabe: Relativgeschwindigkeit v_T1 − v_Kopf (m/s).
        /// </summary>
        public static double Nic(IList<double> vRel_m_s, double dt_s, double window_s = 0.15)
        {
            int n = Math.Min(vRel_m_s.Count, (int)Math.Round(window_s / dt_s) + 1);
            if (n < 3) return 0;
            var a = new List<double>(n);
            for (int i = 0; i < n; i++)
            {
                int i0 = Math.Max(0, i - 1), i1 = Math.Min(n - 1, i + 1);
                a.Add((vRel_m_s[i1] - vRel_m_s[i0]) / ((i1 - i0) * dt_s));
            }
            var af = Cfc(a, dt_s, 60);
            double v = 0, best = 0;
            for (int i = 0; i < n; i++)
            {
                if (i > 0) v += 0.5 * (af[i] + af[i - 1]) * dt_s;
                if (v < 0) continue;
                best = Math.Max(best, 0.2 * af[i] + v * v);
            }
            return best;
        }

        /// <summary>Größter positiver Wert (Druck in den Messdosen für Femur, Tibia, LWS), 0 bei reinem Zug.</summary>
        public static double MaxPos(IList<double> v)
        {
            double best = 0;
            foreach (var x in v) best = Math.Max(best, x);
            return best;
        }

        public static double MaxAbs(IList<double> v)
        {
            double best = 0;
            foreach (var x in v) best = Math.Max(best, Math.Abs(x));
            return best;
        }

        /// <summary>Standardnormalverteilung Φ(x) (Abramowitz/Stegun 7.1.26, Fehler &lt; 1,5·10⁻⁷).</summary>
        public static double NormalCdf(double x)
        {
            double z = Math.Abs(x) / Math.Sqrt(2);
            double t = 1 / (1 + 0.3275911 * z);
            double erf = 1 - (((((1.061405429 * t - 1.453152027) * t) + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t * Math.Exp(-z * z);
            return x >= 0 ? 0.5 * (1 + erf) : 0.5 * (1 - erf);
        }
    
        /// <summary>
        /// Resultierende Beschleunigung (g) gleichmäßig im Abstand <paramref name="dt"/> aus Geschwindigkeiten mit wechselnder
        /// Schrittweite (lineare Interpolation der Geschwindigkeit, dann Differenzen). Für HIC nach der Gewalt-Sandbox,
        /// deren Schritt zwischen 0,1 und 1 ms wechselt; CFC-Filter brauchen gleichmäßige Abtastung.
        /// </summary>
        /// <summary>Messreihe mit wechselnder Schrittweite gleichmäßig im Abstand <paramref name="dt"/> (lineare Interpolation).</summary>
        public static List<double> Resample(IList<double> t, IList<double> x, double dt)
        {
            var result = new List<double>();
            if (t.Count < 2 || dt <= 0) return result;
            int k = 0;
            for (double tt = t[0]; tt <= t[t.Count - 1] + 1e-12; tt += dt)
            {
                while (k < t.Count - 2 && t[k + 1] < tt) k++;
                double span = t[k + 1] - t[k], u = span > 0 ? Math.Max(0, Math.Min(1, (tt - t[k]) / span)) : 1;
                result.Add(x[k] + (x[k + 1] - x[k]) * u);
            }
            return result;
        }

        public static List<double> ResampleAccel_g(IList<double> t, IList<double> vx, IList<double> vy, IList<double> vz, double dt)
        {
            var result = new List<double>();
            if (t.Count < 2 || dt <= 0) return result;
            int k = 0;
            double t0 = t[0], tEnd = t[t.Count - 1];
            double px = vx[0], py = vy[0], pz = vz[0];
            for (double tt = t0 + dt; tt <= tEnd + 1e-12; tt += dt)
            {
                while (k < t.Count - 2 && t[k + 1] < tt) k++;
                double span = t[k + 1] - t[k], u = span > 0 ? Math.Max(0, Math.Min(1, (tt - t[k]) / span)) : 1;
                double x = vx[k] + (vx[k + 1] - vx[k]) * u, y = vy[k] + (vy[k + 1] - vy[k]) * u, z = vz[k] + (vz[k + 1] - vz[k]) * u;
                double ax = (x - px) / dt, ay = (y - py) / dt, az = (z - pz) / dt;
                result.Add(Math.Sqrt(ax * ax + ay * ay + az * az) / 9.81);
                px = x; py = y; pz = z;
            }
            return result;
        }
}
}
