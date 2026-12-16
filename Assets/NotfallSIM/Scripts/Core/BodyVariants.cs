using System;
using System.Linq;
using System.Runtime.Serialization;

namespace NotfallSIM.Core
{
    // ---------- Datenmodell (body_variants.json) ----------

    [Serializable] public class AgeGroupDef { public string id, label, note; public int ageMin, ageMax, defaultAge; }

    [Serializable] public class GrowthPoint { public int age; public bool male; public double height_cm, weight_kg; public string sourceId; [OptionalField] public string check; }

    [Serializable] public class VitalBand { public double ageMin, ageMax; public int hrMin, hrMax, rrMin, rrMax; public string sourceId; [OptionalField] public string check; }

    [Serializable] public class BaselineBand { public double ageMin, ageMax, hrMedian, rrMedian; public string sourceId; [OptionalField] public string check; }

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
        public string version, note, vitalsNote, baselineNote;
        public BaselineBand[] baselineVitals;
        public double elderlyHrResponse;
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

        /// <summary>
        /// Patient eines Falls an Altersstufe und Geschlecht aus dem Hauptmenü anpassen (null/leer = wie im Fall).
        /// Mit einer Vorgabe bekommt der Patient Referenzgröße und -gewicht für Alter und Geschlecht; ein gewählter Körperbau
        /// (BMI) setzt bei Erwachsenen das Gewicht, bei Kindern/Jugendlichen skaliert er das Referenzgewicht mit BMI/22.
        /// Kinder unter 12 bekommen das Blutvolumen je kg ihres Alters. Präklinischer Blutverlust und Blutungsraten
        /// schrumpfen mit dem Blutvolumen (nie größer als im Fall): dieselbe Verletzung blutet bei einem Kind weniger
        /// Milliliter, ist aber relativ zum Blutvolumen gleich schwer (Annahme: Blutfluss ∝ Herzzeitvolumen ∝ Blutvolumen).
        /// Betablocker-Dauermedikation entfällt unter 18 Jahren.
        /// </summary>
        public static void Apply(BodyVariantsFile d, PatientProfile p, string groupId, string sex, double bodyBmi)
        {
            if (p == null) return;
            bool hasGroup = !string.IsNullOrEmpty(groupId), hasSex = sex == "male" || sex == "female";
            if (!hasGroup && !hasSex)
            {
                if (bodyBmi > 0) p.weight_kg = BodyComposition.WeightForBmi(bodyBmi, p.height_cm);
                return;
            }
            double oldVolume = p.EstimatedBloodVolume_mL;
            if (hasSex) p.sex = sex;
            if (hasGroup)
            {
                var g = d.ageGroups.FirstOrDefault(x => x.id == groupId);
                if (g != null) p.age = g.defaultAge;
            }
            var (h, w) = Reference(d, p.age, p.IsMale);
            p.height_cm = Math.Round(h);
            p.weight_kg = Math.Round(w, 1);
            if (bodyBmi > 0)
                p.weight_kg = p.age >= 18 ? BodyComposition.WeightForBmi(bodyBmi, p.height_cm) : Math.Round(w * bodyBmi / 22, 1);
            p.bloodVolumePerKg_mL = p.age < 12 ? BloodVolumePerKg(d, p.age, p.IsMale) : 0;
            if (p.age < 18) p.betaBlocker = false;
            SetPhysiology(d, p);
            double ratio = oldVolume > 0 ? Math.Min(1, p.EstimatedBloodVolume_mL / oldVolume) : 1;
            p.initialBloodLoss_mL = Math.Round(p.initialBloodLoss_mL * ratio);
            p.bleedRateScale = ratio;
        }

        /// <summary>
        /// Patient mit gegebenen Maßen (z. B. aus der Unfall-Sandbox) an sein Alter anpassen, ohne Größe/Gewicht zu ändern:
        /// Blutvolumen je kg unter 12 J., Altersphysiologie, kein Betablocker unter 18; präklinischer Blutverlust und
        /// Blutungsraten im Verhältnis zum Blutvolumen des erwachsenen Referenzmannes (höchstens 1), weil die Blutungsraten
        /// der Datenbank für Erwachsene gelten.
        /// </summary>
        public static void ApplyForAge(BodyVariantsFile d, PatientProfile p)
        {
            if (p == null) return;
            p.bloodVolumePerKg_mL = p.age < 12 ? BloodVolumePerKg(d, p.age, p.IsMale) : 0;
            if (p.age < 18) p.betaBlocker = false;
            SetPhysiology(d, p);
            var (h, w) = Reference(d, 35, true);
            double refVolume = BodyComposition.BloodVolume_mL(w, BodyComposition.Bmi(w, h), true);
            double ratio = Math.Min(1, p.EstimatedBloodVolume_mL / refVolume);
            if (ratio < 0.999)
            {
                p.initialBloodLoss_mL = Math.Round(p.initialBloodLoss_mL * ratio);
                p.bleedRateScale = ratio;
            }
        }

        /// <summary>Erwachsene Bezugswerte der Lehrbuch-Schocktabelle (ShockTables, Verlust 0).</summary>
        public const double AdultHr = 75, AdultSbp = 120, AdultRr = 14;

        public static double MedianSbp_mmHg(double age) => Math.Min(AdultSbp, 90 + 2 * Math.Floor(age));

        /// <summary>
        /// Kinderphysiologie und Altersphysiologie in das Profil schreiben: Skalen für HF, Blutdruck und AF (Median des Alters
        /// gegen den Erwachsenen der Schocktabelle), längere Blutdruck-Kompensation bei Kindern, schwächere Tachykardie bei
        /// Älteren. Erwachsene 18–64: alles neutral (0).
        /// </summary>
        public static void SetPhysiology(BodyVariantsFile d, PatientProfile p)
        {
            p.vitalHrScale = p.vitalSbpScale = p.vitalRrScale = p.hrResponseScale = 0; p.pediatricCompensation = false;
            if (p.age >= 65) { p.hrResponseScale = d.elderlyHrResponse > 0 ? d.elderlyHrResponse : 1; return; }
            if (p.age >= 18 || d.baselineVitals == null || d.baselineVitals.Length == 0) return;
            var b = d.baselineVitals.FirstOrDefault(x => p.age >= x.ageMin && p.age < x.ageMax)
                    ?? (p.age < d.baselineVitals[0].ageMin ? d.baselineVitals[0] : d.baselineVitals[d.baselineVitals.Length - 1]);
            p.vitalHrScale = b.hrMedian / AdultHr;
            p.vitalRrScale = b.rrMedian / AdultRr;
            p.vitalSbpScale = MedianSbp_mmHg(p.age) / AdultSbp;
            p.pediatricCompensation = p.age < 12;
        }

        /// <summary>
        /// Verlustanteil, mit dem bei Kindern der Blutdruck aus der Erwachsenentabelle gelesen wird (ATLS: normal bis 30 %,
        /// Hypotonie ab 45 %): 30 % → 15 %, 45 % → 40 %, ab 58 % gleich. Herzfrequenz bleibt beim echten Verlust (frühes Zeichen).
        /// </summary>
        public static double PediatricPressureLoss(double f)
        {
            if (f <= 0) return 0;
            if (f <= 0.30) return f * 0.5;
            if (f <= 0.45) return 0.15 + (f - 0.30) / 0.15 * 0.25;
            if (f <= 0.58) return 0.40 + (f - 0.45) / 0.13 * 0.18;
            return f;
        }

        /// <summary>
        /// Falltext an den angepassten Patienten anpassen: „35-jähriger Motorradfahrer“ → „6-jährige Motorrad-Mitfahrerin“.
        /// Unter 16 Jahren wird aus Fahrer(in) Mitfahrer(in) (PKW, Motorrad). Ein Satz über Betablocker entfällt, wenn der
        /// Patient keine mehr nimmt.
        /// </summary>
        public static string AdaptDescription(string text, bool wasMale, PatientProfile p, bool hadBetaBlocker)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var m = System.Text.RegularExpressions.Regex.Match(text, @"^(\d+)-jährige(r?) ([^\s,]+)");
            if (m.Success)
            {
                string noun = m.Groups[3].Value;
                string stem = !wasMale && noun.EndsWith("in") ? noun.Substring(0, noun.Length - 2) : noun;
                if (p.age < 16)
                    stem = stem.Replace("PKW-Fahrer", "PKW-Mitfahrer").Replace("Motorradfahrer", "Motorrad-Mitfahrer");
                string repl = $"{p.age}-jährige{(p.IsMale ? "r" : "")} {stem}{(p.IsMale ? "" : "in")}";
                text = repl + text.Substring(m.Length);
            }
            if (hadBetaBlocker && !p.betaBlocker)
                text = string.Join(". ", text.Split(new[] { ". " }, StringSplitOptions.None).Where(sn => !sn.Contains("Betablocker")));
                if (text.Length > 0 && !text.EndsWith(".")) text += ".";
            return text;
        }

        /// <summary>
        /// Alarmgrenzen des Monitors für das Alter. Erwachsene: Voreinstellung. Ab 65: systolisch 110 (Warnung) bzw. 90 mmHg.
        /// Kinder/Jugendliche: Herzfrequenz und Atemfrequenz aus dem Normbereich mit denselben Abständen wie die
        /// Erwachsenen-Voreinstellung zum Erwachsenen-Normbereich (HF 60–100 → 50/120, AF 12–20 → 8/30; Annahme),
        /// systolisch an der PALS-Hypotoniegrenze.
        /// </summary>
        public static AlarmLimits AlarmLimitsFor(BodyVariantsFile d, double age)
        {
            var l = new AlarmLimits();
            if (age >= 65) { l.SysLow = 110; l.SysExtremeLow = 90; return l; }
            if (age >= 18) return l;
            var v = Vitals(d, age);
            l.HrLow = Math.Round(v.hrMin * 50 / 60.0); l.HrHigh = Math.Round(v.hrMax * 120 / 100.0);
            l.HrExtremeLow = Math.Round(v.hrMin * 40 / 60.0); l.HrExtremeHigh = Math.Round(v.hrMax * 150 / 100.0);
            l.RrLow = Math.Round(v.rrMin * 8 / 12.0); l.RrHigh = Math.Round(v.rrMax * 30 / 20.0);
            l.SysLow = HypotensionLimit_mmHg(age); l.SysExtremeLow = l.SysLow - 20;
            l.SysHigh = age < 10 ? 130 : 150;
            l.MapLow = Math.Round(l.SysLow * 65 / 90.0);
            return l;
        }

        static double Lerp(double a, double b, double t) => a + (b - a) * t;
    }
}
