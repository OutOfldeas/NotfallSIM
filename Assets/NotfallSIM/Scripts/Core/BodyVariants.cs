using System;
using System.Linq;
using System.Runtime.Serialization;

namespace NotfallSIM.Core
{
    // ---------- Datenmodell (body_variants.json) ----------

    [Serializable] public class AgeGroupDef { public string id, label, note; public int ageMin, ageMax, defaultAge; }

    [Serializable] public class GrowthPoint { public int age; public bool male; public double height_cm, weight_kg; public string sourceId; [OptionalField] public string check; }

    [Serializable] public class VitalBand { public double ageMin, ageMax; public int hrMin, hrMax, rrMin, rrMax; public string sourceId; [OptionalField] public string check; }

    [Serializable] public class BloodVolumeBand { public double ageMin, ageMax, male_mL_kg, female_mL_kg; public string sourceId; [OptionalField] public string check; }

    [Serializable] public class NoteRef { public string note; [OptionalField] public string sourceId; [OptionalField] public string[] sourceIds; }

    [Serializable] public class AgeLine { public double age1, tol1, age2, tol2; public string sourceId; [OptionalField] public string note; }

    [Serializable] public class AgeLimit { public int age; public double limit; public string sourceId; [OptionalField] public string check; }

    [Serializable] public class OddsFactor { public double oddsRatio; public string sourceId, note; }

    [Serializable] public class ChildThorax { public double ribFractureFactor, pulmonaryContusionFactor; public string sourceId; [OptionalField] public string check; }

    [Serializable]
    public class InjuryScaling
    {
        public AgeLine thoraxDeflection, ribFracture;
        public AgeLimit[] headHic15;
        public OddsFactor femaleSevereInjuryOdds;
        public ChildThorax childThorax;
    }

    [Serializable] public class BodySource { public string id, citation, url, note; }

    [Serializable]
    public class BodyVariantsFile
    {
        public string version, note, vitalsNote;
        public AgeGroupDef[] ageGroups;
        public GrowthPoint[] growth;
        public VitalBand[] vitals;
        public NoteRef hypotension, weightEstimate, segmentMasses;
        public BloodVolumeBand[] bloodVolume;
        public InjuryScaling injuryScaling;
        public BodySource[] sources;
    }

    /// <summary>
    /// Körpervielfalt nach Alter und Geschlecht (ohne Unity, getestet): Altersstufe, Referenzgröße und -gewicht,
    /// Normbereiche der Vitalzeichen, Hypotonie-Grenze, Blutvolumen je kg, Schätzgewicht nach APLS und die
    /// Altersabhängigkeit der Verletzungsgrenzen. Formeln hier, Zahlen mit Quelle in body_variants.json.
    /// </summary>
    public static class BodyVariants
    {
        public static AgeGroupDef Group(BodyVariantsFile d, double age) =>
            d.ageGroups.FirstOrDefault(g => age >= g.ageMin && age < g.ageMax + 1)
            ?? (age < d.ageGroups[0].ageMin ? d.ageGroups[0] : d.ageGroups[d.ageGroups.Length - 1]);

        /// <summary>Referenzgröße und -gewicht (Median) für Alter und Geschlecht, linear zwischen den Stützstellen.</summary>
        public static (double height_cm, double weight_kg) Reference(BodyVariantsFile d, double age, bool male)
        {
            var pts = d.growth.Where(p => p.male == male).OrderBy(p => p.age).ToArray();
            if (age <= pts[0].age) return (pts[0].height_cm, pts[0].weight_kg);
            for (int i = 1; i < pts.Length; i++)
                if (age <= pts[i].age)
                {
                    double t = (age - pts[i - 1].age) / (pts[i].age - pts[i - 1].age);
                    return (Lerp(pts[i - 1].height_cm, pts[i].height_cm, t), Lerp(pts[i - 1].weight_kg, pts[i].weight_kg, t));
                }
            var last = pts[pts.Length - 1];
            return (last.height_cm, last.weight_kg);
        }

        /// <summary>Patientenprofil mit Referenzmaßen für Alter und Geschlecht.</summary>
        public static PatientProfile Profile(BodyVariantsFile d, int age, bool male)
        {
            var (h, w) = Reference(d, age, male);
            return new PatientProfile { sex = male ? "male" : "female", age = age, height_cm = Math.Round(h), weight_kg = Math.Round(w, 1) };
        }

        public static VitalBand Vitals(BodyVariantsFile d, double age) =>
            d.vitals.FirstOrDefault(v => age >= v.ageMin && age < v.ageMax) ?? d.vitals[d.vitals.Length - 1];

        /// <summary>Systolische Hypotonie-Grenze (mmHg) nach PALS/ATLS, ab 65 Jahren 110 mmHg (geriatrische Triage).</summary>
        public static double HypotensionLimit_mmHg(double age)
        {
            if (age < 28 / 365.0) return 60;
            if (age < 1) return 70;
            if (age < 10) return 70 + 2 * Math.Floor(age);
            if (age >= 65) return 110;
            return 90;
        }

        public static double BloodVolumePerKg(BodyVariantsFile d, double age, bool male)
        {
            var b = d.bloodVolume.FirstOrDefault(v => age >= v.ageMin && age < v.ageMax) ?? d.bloodVolume[d.bloodVolume.Length - 1];
            return male ? b.male_mL_kg : b.female_mL_kg;
        }

        /// <summary>
        /// Blutvolumen (mL): Kinder nach Alter je kg; ab 12 Jahren wie bei Erwachsenen mit Lemmens-Korrektur bei hohem BMI
        /// (<see cref="BodyComposition.BloodVolume_mL"/>).
        /// </summary>
        public static double BloodVolume_mL(BodyVariantsFile d, double age, double weight_kg, double height_cm, bool male) =>
            age < 12 ? BloodVolumePerKg(d, age, male) * weight_kg
                     : BodyComposition.BloodVolume_mL(weight_kg, BodyComposition.Bmi(weight_kg, height_cm), male);

        /// <summary>Schätzgewicht (kg) nach APLS: &lt; 1 Jahr 0,5·Monate + 4; 1–5 Jahre 2·Alter + 8; 6–12 Jahre 3·Alter + 7.</summary>
        public static double ApplsWeight_kg(double ageYears)
        {
            if (ageYears < 1) return 0.5 * Math.Floor(ageYears * 12) + 4;
            int a = (int)Math.Floor(ageYears);
            if (a <= 5) return 2 * a + 8;
            return 3 * Math.Min(a, 12) + 7;
        }

        /// <summary>Wert einer Alterslinie (zwei Stützstellen), linear, außerhalb begrenzt auf ±50 % der Spanne.</summary>
        public static double AgeLineValue(AgeLine l, double age)
        {
            double t = (age - l.age1) / (l.age2 - l.age1);
            t = Math.Max(-0.5, Math.Min(1.5, t));
            return Math.Max(0.02, Lerp(l.tol1, l.tol2, t));
        }

        /// <summary>
        /// Faktor auf eine Thorax-Toleranz (Brustkorbeindrückung) gegenüber 35 Jahren, aus Kent/Patrie (Erwachsene).
        /// Kinder: Wert für 18 Jahre — der elastische kindliche Brustkorb wird über <see cref="ChildThorax"/> abgebildet.
        /// </summary>
        public static double ThoraxToleranceFactor(BodyVariantsFile d, double age, bool ribFracture)
        {
            var l = ribFracture ? d.injuryScaling.ribFracture : d.injuryScaling.thoraxDeflection;
            return AgeLineValue(l, Math.Max(18, age)) / AgeLineValue(l, 35);
        }

        /// <summary>HIC15-Grenze für das Alter (Stufen der Dummy-Familie, dazwischen die nächstjüngere).</summary>
        public static double HicLimit(BodyVariantsFile d, double age)
        {
            var steps = d.injuryScaling.headHic15.OrderBy(s => s.age).ToArray();
            double lim = steps[0].limit;
            foreach (var s in steps) if (age >= s.age) lim = s.limit;
            return lim;
        }

        /// <summary>Wahrscheinlichkeit mit einem Chancenverhältnis (odds ratio) verschoben: p' = OR·o / (1 + OR·o), o = p/(1−p).</summary>
        public static double ApplyOdds(double p, double oddsRatio)
        {
            if (p <= 0) return 0;
            if (p >= 1) return 1;
            double o = oddsRatio * p / (1 - p);
            return o / (1 + o);
        }

        /// <summary>Risiko schwerer Verletzung angepasst an das Geschlecht (Bose 2011, angegurtete Insassen).</summary>
        public static double SexAdjustedRisk(BodyVariantsFile d, double p, bool male, bool belted) =>
            male || !belted ? p : ApplyOdds(p, d.injuryScaling.femaleSevereInjuryOdds.oddsRatio);

        static double Lerp(double a, double b, double t) => a + (b - a) * t;
    }
}
