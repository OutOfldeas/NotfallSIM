using System;
using System.Collections.Generic;
using NotfallSIM.Anatomy;

namespace NotfallSIM.Crash
{
    // Bandkraft als Verletzungskriterium. Ohne Unity-Abhängigkeit (wird außerhalb getestet); die Messung im Ragdoll steht in
    // CrashGauges, die Zahlen in tissues.json (Bruchlast, Steifigkeit) und ligaments.json (Geometrie, aus body.bin erzeugt).

    [Serializable]
    public class LigamentGeometry
    {
        public string mesh, label, tissueId, metric, parentSegment, childSegment;
        public float[] parentPoint, childPoint, pivot, referencePose;   // Modellkoordinaten (Meter), Ruhelage
        public float restLength, referenceLength;                       // Modellmeter
    }

    [Serializable]
    public class LigamentGeometryFile
    {
        public string version, note;
        public LigamentGeometry[] ligaments;
    }

    /// <summary>Ein Band mit Kraftkriterium: Geometrie und Mechanik aus den Datendateien.</summary>
    public class LigamentSpec
    {
        public LigamentGeometry Geometry;
        public TissueEntry Tissue;
        public double FailureLoad_N, FailureLoadSd_N, Stiffness_N_per_m;
        /// <summary>Anteil der Scherkraft im Knie, den dieses Band trägt (vorderes Kreuzband: Schub der Tibia nach vorn,
        /// hinteres: nach hinten), sonst 0.</summary>
        public double ShearShare;
        /// <summary>+1: Band hält die Tibia gegen Verschiebung nach vorn (VKB), −1: nach hinten (HKB), 0: keine Scherkraft.</summary>
        public int ShearSign;
        public string Metric => Geometry.metric;
    }

    public static class LigamentMechanics
    {
        /// <summary>Halbe Dehnung am Ende des nichtlinearen Fußbereichs (Blankevoort &amp; Huiskes 1991: ε_l = 0,03).</summary>
        public const double SpreadStrain = 0.03;
        /// <summary>Anteil der Kreuzbänder an der Rückhaltekraft gegen die Schublade (Butler, Noyes &amp; Grood 1980: vorderes
        /// Kreuzband im Mittel 86 % gegen vorderen Schub, hinteres 95 % gegen hinteren, bei 30° und 90° Beugung).</summary>
        public const double AclShearShare = 0.86, PclShearShare = 0.95;

        /// <summary>Dehnung gegenüber der Bezugslänge (negativ = schlaff).</summary>
        public static double Strain(double length, double referenceLength) => referenceLength > 0 ? (length - referenceLength) / referenceLength : 0;

        /// <summary>
        /// Bandkraft (N) aus der Dehnung, Kennlinie nach Blankevoort &amp; Huiskes (1991): quadratischer Fußbereich bis 2 ε_l,
        /// danach linear mit der Steifigkeit k_ε = Steifigkeit des Bandes (N/m) × Bezugslänge (m). Schlaff: 0.
        /// </summary>
        public static double Force(double strain, double stiffness_N_per_m, double referenceLength_m)
        {
            if (strain <= 0) return 0;
            double k = stiffness_N_per_m * referenceLength_m;
            return strain <= 2 * SpreadStrain ? k * strain * strain / (4 * SpreadStrain) : k * (strain - SpreadStrain);
        }

        /// <summary>Dehnung, bei der die Bruchlast erreicht wird (aus der Kennlinie).</summary>
        public static double FailureStrain(LigamentSpec s, double referenceLength_m)
        {
            double k = s.Stiffness_N_per_m * referenceLength_m;
            if (k <= 0) return double.PositiveInfinity;
            double f2 = k * SpreadStrain;   // Kraft am Ende des Fußbereichs (2 ε_l)
            return s.FailureLoad_N <= f2 ? Math.Sqrt(4 * SpreadStrain * s.FailureLoad_N / k) : s.FailureLoad_N / k + SpreadStrain;
        }

        /// <summary>Bandkraft im Knie aus der Scherkraft des Gelenks (N, ≥ 0): <paramref name="shearAnterior_N"/> = Kraft des
        /// Gelenks auf die Tibia nach vorn (positiv hält die Tibia gegen Schub nach hinten → hinteres Kreuzband).</summary>
        public static double ShearForce(LigamentSpec s, double shearAnterior_N)
        {
            if (s.ShearSign == 0) return 0;
            // Kraft nach vorn auf die Tibia = Femur hält sie gegen Schub nach hinten (HKB); nach hinten = gegen Schub nach vorn (VKB)
            double load = s.ShearSign > 0 ? -shearAnterior_N : shearAnterior_N;
            return Math.Max(0, load) * s.ShearShare;
        }

        /// <summary>Bänder mit Kraftkriterium: mit Messgröße, Bruchlast und Steifigkeit; die anderen werden übergangen.</summary>
        public static List<LigamentSpec> Specs(LigamentGeometryFile geometry, TissueDatabase tissues)
        {
            var list = new List<LigamentSpec>();
            if (geometry?.ligaments == null || tissues == null) return list;
            foreach (var g in geometry.ligaments)
            {
                if (string.IsNullOrEmpty(g.metric) || g.referenceLength <= 0) continue;
                var t = tissues.Get(g.tissueId);
                double f = TissueDatabase.FailureLoad_N(t), k = TissueDatabase.StructuralStiffness_N_per_m(t);
                if (f <= 0 || k <= 0) continue;
                var s = new LigamentSpec { Geometry = g, Tissue = t, FailureLoad_N = f, FailureLoadSd_N = TissueDatabase.FailureLoadSd_N(t), Stiffness_N_per_m = k };
                if (g.metric.EndsWith(".VKB")) { s.ShearSign = 1; s.ShearShare = AclShearShare; }
                else if (g.metric.EndsWith(".HKB")) { s.ShearSign = -1; s.ShearShare = PclShearShare; }
                list.Add(s);
            }
            return list;
        }
    }
}
