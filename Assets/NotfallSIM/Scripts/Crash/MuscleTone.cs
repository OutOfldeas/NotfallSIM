using System;
using System.Linq;

namespace NotfallSIM.Crash
{
    // ---------- Datenmodell (muscle_tone.json) ----------

    [Serializable]
    public class MuscleActivationParams
    {
        public double baseline;            // Haltetonus (Anteil MVC)
        public string baselineSourceId;
        public double reflexLatency_s;     // Muskelantwort nach Beginn der Belastung
        public string reflexLatencySourceId;
        public double reflexRise_s;        // Anstieg vom Grundtonus auf das Reflexniveau
        public double reflexLevel;         // Aktivierung im Reflex (Anteil MVC)
        public string reflexLevelSourceId;
        public double bracedLevel;         // Aktivierung beim Abstützen (Anteil MVC)
        public string bracedLevelSourceId;
        public double standingBaseline;    // Haltetonus im ruhigen Stand (Anteil MVC)
        public string standingBaselineSourceId;
        public double postureLatency_s;    // automatische Haltungsantwort nach der Störung
        public string postureLatencySourceId;
        public string note, standingNote;
        [System.Runtime.Serialization.OptionalField] public double standingAnkleStiffness_mgh;   // innere Sprunggelenksteifigkeit im Stand, Anteil m·g·h (beide Füße)
        [System.Runtime.Serialization.OptionalField] public string standingAnkleStiffnessSourceId, standingAnkleNote;
    }

    [Serializable]
    public class MuscleJoint
    {
        public string segment, label;       // Segment des Ragdolls (das Gelenk zum Elternsegment)
        public double male_Nm, female_Nm;   // willkürliches isometrisches Maximalmoment
        public string sourceId, note;
        [System.Runtime.Serialization.OptionalField] public double landing_male_Nm, landing_female_Nm;   // Landung (Füße voran): Moment der bremsenden Richtung, 0 = wie oben
        [System.Runtime.Serialization.OptionalField] public string landingLabel, landingNote;
    }

    [Serializable]
    public class MuscleToneSource
    {
        public string id, citation, url, note;
    }

    [Serializable]
    public class MuscleToneFile
    {
        public string version, note, landingNote;
        public double angleAtMaxTorque_deg;
        public MuscleActivationParams activation;
        public MuscleJoint[] joints;
        public MuscleToneSource[] sources;
    }

    /// <summary>Zustand des Insassen beim Aufprall.</summary>
    public enum OccupantState
    {
        Bewusstlos,   // nur passiver Tonus
        Entspannt,    // unvorbereitet: Grundtonus, Reflex nach der Latenz
        Angespannt    // sieht den Aufprall kommen und stützt sich ab: Aktivierung von Beginn an
    }

    /// <summary>
    /// Muskeltonus im Ragdoll (ohne Unity, getestet): Aktivierung über die Zeit je Zustand und Haltemoment je Gelenk.
    /// </summary>
    public static class MuscleTone
    {
        public static string Label(OccupantState s) =>
            s == OccupantState.Bewusstlos ? "bewusstlos" : s == OccupantState.Entspannt ? "entspannt (unvorbereitet)" : "angespannt (abgestützt)";

        /// <summary>Aktivierung (Anteil MVC) t Sekunden nach Beginn des Crashs.</summary>
        public static double Activation(MuscleActivationParams a, OccupantState s, double t)
        {
            switch (s)
            {
                case OccupantState.Bewusstlos: return 0;
                case OccupantState.Angespannt: return a.bracedLevel;
                default:
                    if (t < a.reflexLatency_s) return a.baseline;
                    double f = a.reflexRise_s > 0 ? Math.Min(1, (t - a.reflexLatency_s) / a.reflexRise_s) : 1;
                    return a.baseline + (a.reflexLevel - a.baseline) * f;
            }
        }

        /// <summary>
        /// Aktivierung einer stehenden Person t Sekunden nach Beginn der Einwirkung: Haltetonus des ruhigen Stands, nach der
        /// Latenz der automatischen Haltungsantwort Anstieg auf das Reflexniveau. Angespannt und bewusstlos wie beim Insassen.
        /// </summary>
        public static double StandingActivation(MuscleActivationParams a, OccupantState s, double t)
        {
            switch (s)
            {
                case OccupantState.Bewusstlos: return 0;
                case OccupantState.Angespannt: return Math.Max(a.bracedLevel, a.standingBaseline);
                default:
                    if (t < a.postureLatency_s) return a.standingBaseline;
                    double f = a.reflexRise_s > 0 ? Math.Min(1, (t - a.postureLatency_s) / a.reflexRise_s) : 1;
                    return a.standingBaseline + (a.reflexLevel - a.standingBaseline) * f;
            }
        }

        /// <summary>Maximalmoment eines Gelenks (Nm), junge Erwachsene nach Geschlecht. Keine Skalierung auf Körpergröße
        /// oder -gewicht, weil die Quellen die Bezugswerte ihrer Probanden hier nicht liefern.</summary>
        public static double MaxTorque(MuscleToneFile f, string segment, bool male, bool landing = false)
        {
            var j = f.joints.FirstOrDefault(x => x.segment == segment);
            if (j == null) return 0;
            double l = male ? j.landing_male_Nm : j.landing_female_Nm;
            if (landing && l > 0) return l;
            return male ? j.male_Nm : j.female_Nm;
        }

        /// <summary>Innere Steifigkeit eines Sprunggelenks im Stand (Nm/rad): Anteil × m·g·h, auf zwei Füße verteilt; 0 bewusstlos.</summary>
        public static double StandingAnkleStiffness(MuscleActivationParams a, OccupantState s, double mass_kg, double comAboveAnkles_m) =>
            s == OccupantState.Bewusstlos ? 0 : a.standingAnkleStiffness_mgh * mass_kg * 9.81 * comAboveAnkles_m / 2;

        /// <summary>Haltemoment, Federsteifigkeit (Nm/rad) des Antriebs bei Aktivierung a.</summary>
        public static (double maxTorque_Nm, double stiffness_Nm_per_rad) Drive(MuscleToneFile f, string segment, bool male, double activation, bool landing = false)
        {
            double t = MaxTorque(f, segment, male, landing) * activation;
            double angle = f.angleAtMaxTorque_deg * Math.PI / 180;
            return (t, angle > 0 ? t / angle : 0);
        }
    }
}
