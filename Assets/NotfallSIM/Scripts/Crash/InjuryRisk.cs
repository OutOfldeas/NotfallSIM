using System;
using System.Collections.Generic;
using System.Linq;
using NotfallSIM.Core;
using NotfallSIM.Data;

namespace NotfallSIM.Crash
{
    // ---------- Datenmodell (injury_risk.json) ----------

    [Serializable]
    public class RiskCurve
    {
        public string type;   // "lognormal": Φ((ln x − mu)/sigma) · "loglogistic": 1/(1 + (x50/x)^shape) · "weibull": 1 − exp(−ln2·(x/x50)^shape)
                              // · "normal": Φ((x − mu)/sigma) · "logistic": 1/(1 + e^(−(x − mu)/sigma)) · "none": nur Anzeige, Risiko 0
        public double mu, sigma;
        public double x50, shape;
    }

    /// <summary>Ein Messwert am Ragdoll (z. B. HIC15 am Kopf) mit Risikokurve für eine AIS-Stufe.</summary>
    [Serializable]
    public class RiskMetric
    {
        public string id;          // z. B. "HIC15", "Thorax.a3ms", "Becken.F"
        public string label;
        public string unit;
        public string region;      // Körperregion wie in injuries.json (für Heatmap)
        public string ais;         // z. B. "AIS3+"
        public double limit;       // Grenzwert aus Regelwerken (0 = keiner), nur zur Anzeige
        public string limitSource;
        public RiskCurve curve;
        public SourceRef[] sources;
        public string evidenceStatus;
        public string reviewNotes;
    }

    /// <summary>Welcher Messwert mit welchem Anteil zu einer Verletzung der Datenbank führt.</summary>
    [Serializable]
    public class RiskInjuryLink
    {
        public string injuryId;
        public string metric;
        public double share;              // Anteil des AIS-Risikos, der auf diese Verletzung entfällt (didaktisch)
        public double severityMin, severityMax; // Schweregrad wächst mit dem Risiko des Messwerts
        public double onsetMin_s, onsetMax_s;
        public string conditionMetric;    // optional, z. B. "Abdomen.lateral" (−1 links … +1 rechts)
        public double conditionMin, conditionMax;
        /// <summary>Optional: Verknüpfung entfällt, wenn diese Messgröße gemessen wurde (Ersatzkriterium, z. B. Kniewinkel nur
        /// ohne Bandkraft — sonst zählte dasselbe Ereignis zweimal).</summary>
        [System.Runtime.Serialization.OptionalField] public string unlessMetric;
    }

    [Serializable]
    public class InjuryRiskDatabaseFile
    {
        public string version;
        public string note;
        public RiskMetric[] metrics;
        public RiskInjuryLink[] injuries;
    }

    // ---------- Kalibrierung (calibration.json) ----------

    [Serializable]
    public class CalibrationReferenceValue
    {
        public string metric;
        public double value;
    }

    /// <summary>Ein dokumentierter Crashtest, den die Sandbox nachstellen soll.</summary>
    [Serializable]
    public class CalibrationReference
    {
        public string id;
        public string description;
        public string mechanismId;     // wie in der Sandbox
        public double speed_kmh;
        public bool belted, airbag;
        public double height_m, mass_kg; // Dummygröße (Hybrid III 50 %: 1,75 m, 78 kg; 95 %: 1,88 m, 101 kg)
        public CalibrationReferenceValue[] values;
        public SourceRef[] sources;
    }

    [Serializable]
    public class CalibrationFactor
    {
        public string metric;
        public double factor;   // Messwert × Faktor = kalibrierter Wert
        public double simulated; // Mittelwert der Sandbox beim Kalibrierlauf (vor Faktor)
        public double reference; // Mittelwert der Referenzen
    }

    [Serializable]
    public class CalibrationFile
    {
        public string version;
        public string note;
        public string calibratedAt;    // leer = noch nie kalibriert
        [System.Runtime.Serialization.OptionalField] public int modelVersion;       // Modellstand, für den die Faktoren gelten (InjuryRisk.ModelVersion)
        public double minFactor, maxFactor;
        public CalibrationReference[] references;
        public CalibrationFactor[] factors;
    }

    [Serializable]
    public class CrashMeasurement
    {
        public string metric;
        public double value;
    }

    public class MetricRisk
    {
        public RiskMetric Metric;
        public double Value;
        public double Probability;
        /// <summary>Anpassung an Alter/Geschlecht (z. B. „Alter 78: Toleranz ×0,77“), leer = keine.</summary>
        public string Note = "";
    }

    /// <summary>Eingaben aus der Unfall-Sandbox.</summary>
    public class CrashSetup
    {
        public string MechanismId;  // Schlüssel in mechanisms.json (Beschreibung, Rettungszeit)
        public bool Male = true;
        public int Age = 35;
        public double Weight_kg = 80, Height_cm = 180;
        public bool Unrestrained;
        public int Speed_kmh;
        public int FallHeight_m;
        public int Rescue_min = 30;
        /// <summary>Angegurteter Fahrzeuginsasse (für den Geschlechtsfaktor nach Bose 2011).</summary>
        public bool Belted;
        /// <summary>Körpervielfalt (body_variants.json); null = Risikokurven des Erwachsenen ohne Anpassung.</summary>
        public Core.BodyVariantsFile Variants;
    }

    public class CrashResult
    {
        public ScenarioDefinition Scenario;
        public List<MetricRisk> Risks = new List<MetricRisk>();
        public Dictionary<string, double> InjuryProbability = new Dictionary<string, double>();
    }

    public static class InjuryRisk
    {
        /// <summary>Stand von Ragdoll, Kontakt, Gurt und Airbag. Erhöhen, sobald eine Änderung daran alte Kalibrierfaktoren ungültig macht.</summary>
        public const int ModelVersion = 2;

        /// <summary>Messwerte in menschlichen Größen: Der Brustkorb folgt Leichenversuchen (Kent 2004) und die Risikokurve gilt für Menschen
        /// (Kent &amp; Patrie 2005). Ein Dummy ist steifer — an seine Eindrückung wird nicht angeglichen.</summary>
        static readonly HashSet<string> HumanMetrics = new HashSet<string> { "Thorax.D", "Thorax.VC" };

        /// <summary>Gespeicherte Faktoren, wenn sie für diesen Unfall gelten, sonst null: gleicher Modellstand und eine Unfallart, die
        /// ein Referenztest nachstellt (Faktoren eines Frontalaufpralls mit Airbag sagen nichts über einen Kopfaufschlag auf Asphalt).</summary>
        public static CalibrationFile Usable(CalibrationFile cal, string mechanismId) =>
            cal != null && !string.IsNullOrEmpty(cal.calibratedAt) && cal.factors != null && cal.factors.Length > 0 && cal.modelVersion == ModelVersion
            && cal.references != null && cal.references.Any(r => r.mechanismId == mechanismId) ? cal : null;

        /// <summary>Wendet Kalibrierfaktoren an (Messwert × Faktor). Ohne Faktor bleibt der Wert unverändert.</summary>
        public static List<CrashMeasurement> Calibrate(IEnumerable<CrashMeasurement> raw, CalibrationFile cal)
        {
            var f = (cal?.factors ?? new CalibrationFactor[0]).Where(x => x.factor > 0).ToDictionary(x => x.metric, x => x.factor);
            return raw.Select(m => new CrashMeasurement { metric = m.metric, value = f.TryGetValue(m.metric, out double k) ? m.value * k : m.value }).ToList();
        }

        /// <summary>
        /// Berechnet Kalibrierfaktoren = Referenz / Simulation je Messwert (begrenzt auf [minFactor, maxFactor]).
        /// <paramref name="simulatedRuns"/>: Messwerte mehrerer Läufe des nachgestellten Referenztests (ohne Kalibrierung).
        /// </summary>
        public static CalibrationFactor[] ComputeFactors(CalibrationFile cal, CalibrationReference reference, IList<IList<CrashMeasurement>> simulatedRuns)
        {
            var result = new List<CalibrationFactor>();
            foreach (var rv in reference.values)
            {
                if (HumanMetrics.Contains(rv.metric)) continue;
                var sims = simulatedRuns.Select(run => run.FirstOrDefault(m => m.metric == rv.metric)).Where(m => m != null).Select(m => m.value).ToList();
                if (sims.Count == 0) continue;
                double sim = sims.Average();
                double factor = sim > 1e-9 ? Math.Max(cal.minFactor, Math.Min(cal.maxFactor, rv.value / sim)) : 1;
                result.Add(new CalibrationFactor { metric = rv.metric, factor = Math.Round(factor, 3), simulated = Math.Round(sim, 3), reference = rv.value });
            }
            return result.ToArray();
        }

        public static double Probability(RiskCurve c, double x)
        {
            if (c.type == "lognormal")
                return x <= 0 ? 0 : Biomechanics.NormalCdf((Math.Log(x) - c.mu) / c.sigma);
            if (c.type == "loglogistic") // geht bei kleinen Werten gegen 0, anders als die logistische Kurve
                return x <= 0 ? 0 : 1 / (1 + Math.Pow(c.x50 / x, c.shape));
            if (c.type == "normal") // Organmodell: Anteil der Spender, deren Gewebe bei dieser Ausnutzung versagt
                return x <= 0 ? 0 : Biomechanics.NormalCdf((x - c.mu) / c.sigma);
            if (c.type == "logistic") // mu = Wert bei 50 %, sigma = Breite
                return x <= 0 ? 0 : 1 / (1 + Math.Exp(-(x - c.mu) / c.sigma));
            if (c.type == "weibull") // x50 = Wert bei 50 %, shape = Formparameter k: P = 1 − exp(−ln2 · (x/x50)^k)
                return x <= 0 ? 0 : 1 - Math.Exp(-Math.Log(2) * Math.Pow(x / c.x50, c.shape));
            if (c.type == "none") return 0;
            throw new ArgumentException("Unbekannter Kurventyp " + c.type);
        }

        /// <summary>
        /// Risikokurven an die Person anpassen (die Kurven gelten für Erwachsene, meist Männer mittleren Alters):
        /// HIC15 mit der Grenze des Alters skaliert (Kind 1 J. 390, 3 J. 570, sonst 700: Messwert × 700/Grenze);
        /// Thorax-Eindrückung/-Kraft/VC bei Erwachsenen durch die Alterstoleranz nach Kent/Patrie geteilt (Bezug 35 J.);
        /// Kinder unter 12: Thoraxrisiko (Rippenfrakturen) × Faktor des elastischen Brustkorbs; angegurtete Frauen:
        /// Chance (odds) × 1,47 (Bose 2011) auf alle Messwerte.
        /// </summary>
        public static void AdjustForPerson(List<MetricRisk> risks, CrashSetup s)
        {
            var d = s?.Variants;
            if (d == null || d.injuryScaling == null) return;
            foreach (var r in risks)
            {
                string id = r.Metric.id;
                var notes = new List<string>();
                double p = r.Probability;
                if (id == "HIC15")
                {
                    double lim = Core.BodyVariants.HicLimit(d, s.Age);
                    if (lim > 0 && Math.Abs(lim - 700) > 1e-9) { p = Probability(r.Metric.curve, r.Value * 700 / lim); notes.Add($"Kind: Grenze HIC {lim:0}"); }
                }
                bool thorax = id == "Thorax.D" || id == "Thorax.F" || id == "Thorax.VC";
                if (thorax && s.Age >= 18)
                {
                    double tol = Core.BodyVariants.ThoraxToleranceFactor(d, s.Age, false);
                    if (Math.Abs(tol - 1) > 0.005) { p = Probability(r.Metric.curve, r.Value / tol); notes.Add($"Alter {s.Age}: Toleranz ×{tol:0.00}"); }
                }
                if (thorax && s.Age < 12 && d.injuryScaling.childThorax != null)
                {
                    p *= d.injuryScaling.childThorax.ribFractureFactor;
                    notes.Add($"Kind: elastischer Brustkorb ×{d.injuryScaling.childThorax.ribFractureFactor:0.##}");
                }
                if (!s.Male && s.Belted && d.injuryScaling.femaleSevereInjuryOdds != null)
                {
                    p = Core.BodyVariants.ApplyOdds(p, d.injuryScaling.femaleSevereInjuryOdds.oddsRatio);
                    notes.Add("Frau angegurtet: Chance ×" + d.injuryScaling.femaleSevereInjuryOdds.oddsRatio.ToString("0.00"));
                }
                r.Probability = Math.Max(0, Math.Min(1, p));
                r.Note = string.Join("; ", notes);
            }
        }

        public static List<MetricRisk> Evaluate(InjuryRiskDatabaseFile db, IEnumerable<CrashMeasurement> measurements)
        {
            var values = measurements.ToDictionary(m => m.metric, m => m.value);
            return db.metrics.Where(m => values.ContainsKey(m.id))
                .Select(m => new MetricRisk { Metric = m, Value = values[m.id], Probability = Probability(m.curve, values[m.id]) })
                .ToList();
        }

        /// <summary>
        /// Aus Messwerten wird ein Szenario: Risiko je Messwert → Wahrscheinlichkeit je Verletzung
        /// (mehrere Messwerte kombiniert: 1 − Π(1 − p)) → Verletzungen würfeln (Ausschlussgruppen beachten)
        /// → Schweregrad wächst mit dem Risiko → Patient, präklinischer Verlust, Bewertungsziele wie beim Generator.
        /// Anders als beim Zufallsgenerator darf ein leichter Unfall auch ohne Verletzung enden.
        /// </summary>
        public static CrashResult BuildScenario(InjuryRiskDatabaseFile risk, MechanismDatabaseFile mechDb, IEnumerable<InjuryDefinition> injuryDefs,
                                                IList<CrashMeasurement> measurements, CrashSetup setup, uint seed)
            => BuildScenario(risk, mechDb, injuryDefs, measurements, setup, seed, null, null, null);

        /// <summary>
        /// Wie oben, dazu direkte Verletzungen aus dem Aufprallmodell (stumpfe/spitze Gewalt, <see cref="ImpactModel.Evaluate"/>):
        /// Sie werden nach den Messwert-Verletzungen mit ihrer Wahrscheinlichkeit gewürfelt (Schweregrad aus dem Modell, sofort vorhanden).
        /// <paramref name="title"/> und <paramref name="description"/> ersetzen die Texte aus mechanisms.json (null = von dort).
        /// </summary>
        public static CrashResult BuildScenario(InjuryRiskDatabaseFile risk, MechanismDatabaseFile mechDb, IEnumerable<InjuryDefinition> injuryDefs,
                                                IList<CrashMeasurement> measurements, CrashSetup setup, uint seed,
                                                IList<DirectInjury> direct, string title, string descriptionOverride)
        {
            var defs = injuryDefs.ToDictionary(d => d.id);
            var result = new CrashResult { Risks = Evaluate(risk, measurements) };
            AdjustForPerson(result.Risks, setup);
            var metricP = result.Risks.ToDictionary(r => r.Metric.id, r => r.Probability);
            var values = measurements.ToDictionary(m => m.metric, m => m.value);

            // Wahrscheinlichkeit und Schweregrad je Verletzung
            var severityFactor = new Dictionary<string, double>();
            var link = new Dictionary<string, RiskInjuryLink>();
            foreach (var l in risk.injuries)
            {
                if (!metricP.TryGetValue(l.metric, out double p)) continue;
                if (!string.IsNullOrEmpty(l.unlessMetric) && values.ContainsKey(l.unlessMetric)) continue;
                if (!string.IsNullOrEmpty(l.conditionMetric))
                {
                    if (!values.TryGetValue(l.conditionMetric, out double c) || c < l.conditionMin || c > l.conditionMax) continue;
                }
                double pi = Math.Min(1, l.share * p);
                double prev = result.InjuryProbability.TryGetValue(l.injuryId, out double q) ? q : 0;
                result.InjuryProbability[l.injuryId] = 1 - (1 - prev) * (1 - pi);
                if (!severityFactor.ContainsKey(l.injuryId) || p > severityFactor[l.injuryId]) { severityFactor[l.injuryId] = p; link[l.injuryId] = l; }
            }

            var rng = new SeededRandom(seed);
            var chosen = new List<ScenarioInjury>();
            // Feste Reihenfolge (wie in injury_risk.json) für reproduzierbare Fälle
            foreach (var id in risk.injuries.Select(l => l.injuryId).Distinct())
            {
                double pick = rng.Next(), onsetDraw = rng.Next();
                if (!result.InjuryProbability.TryGetValue(id, out double p) || pick >= p) continue;
                if (ScenarioGenerator.Conflicts(mechDb, chosen, id)) continue;
                var l = link[id];
                double sev = l.severityMin + (l.severityMax - l.severityMin) * severityFactor[id];
                chosen.Add(new ScenarioInjury
                {
                    injuryId = id, severity = ScenarioGenerator.Round2(sev),
                    onsetTime_s = ScenarioGenerator.R(l.onsetMin_s + (l.onsetMax_s - l.onsetMin_s) * onsetDraw)
                });
            }

            // Direkte Verletzungen (Aufprallmodell): eigene Wahrscheinlichkeit, Schweregrad aus Kraft bzw. Stichtiefe
            foreach (var d in direct ?? new DirectInjury[0])
            {
                if (!defs.ContainsKey(d.InjuryId)) continue;
                double prev = result.InjuryProbability.TryGetValue(d.InjuryId, out double q0) ? q0 : 0;
                result.InjuryProbability[d.InjuryId] = 1 - (1 - prev) * (1 - d.Probability);
                double pick = rng.Next();
                if (pick >= d.Probability || chosen.Any(c => c.injuryId == d.InjuryId)) continue;
                if (ScenarioGenerator.Conflicts(mechDb, chosen, d.InjuryId)) continue;
                chosen.Add(new ScenarioInjury { injuryId = d.InjuryId, severity = ScenarioGenerator.Round2(Math.Max(0.1, Math.Min(1, d.Severity))), onsetTime_s = 0, texts = d.Texts });
            }

            var mech = mechDb.mechanisms.FirstOrDefault(m => m.id == setup.MechanismId);
            double loss = ScenarioGenerator.PrehospitalLoss(chosen, defs, setup.Rescue_min, mechDb.prehospital);
            string description = descriptionOverride != null ? descriptionOverride : mech != null
                ? ScenarioGenerator.FillTemplate(mech.descriptionTemplate, setup.Age, setup.Male, setup.Unrestrained, setup.Speed_kmh, setup.FallHeight_m, setup.Rescue_min)
                : "Unfall aus der Crash-Simulation.";
            var patient = new PatientProfile
            {
                sex = setup.Male ? "male" : "female", age = setup.Age, weight_kg = setup.Weight_kg, height_cm = setup.Height_cm,
                betaBlocker = false, initialBloodLoss_mL = loss
            };
            if (setup.Variants != null)
            {
                // Kind/Jugendlicher/Älterer: Blutvolumen je kg, Altersphysiologie, Blutungsraten im Verhältnis zum Erwachsenen
                Core.BodyVariants.ApplyForAge(setup.Variants, patient);
                loss = patient.initialBloodLoss_mL;
                if (descriptionOverride == null) description = Core.BodyVariants.AdaptDescription(description, setup.Male, patient, false);
            }
            if (loss >= mechDb.prehospital.reportThreshold_mL) description += $" Präklinisch geschätzter Blutverlust ca. {loss:0} mL.";
            if (chosen.Count == 0) description += " Kaum Beschwerden.";

            result.Scenario = new ScenarioDefinition
            {
                id = $"crash_{setup.MechanismId}_{seed}",
                title = title ?? "Crash: " + (mech?.label ?? setup.MechanismId),
                description = description,
                mechanism = (title ?? mech?.label ?? setup.MechanismId) + " (physikalisch simuliert)",
                patient = patient,
                injuries = chosen.ToArray(),
                learningGoals = mechDb.learningGoals,
                expectedCourse = chosen.Count == 0 ? "Keine relevanten Verletzungen."
                    : "Verletzungen: " + string.Join(", ", chosen.Select(si => defs[si.injuryId].name)) + ".",
                defaultTimeScale = 1,
                assessment = ScenarioGenerator.Criteria(mechDb, chosen, defs).ToArray()
            };
            return result;
        }
    }
}
