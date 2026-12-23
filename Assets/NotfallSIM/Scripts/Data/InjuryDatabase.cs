using System;
using System.Collections.Generic;
using System.IO;
using NotfallSIM.Core;
using UnityEngine;

namespace NotfallSIM.Data
{
    /// <summary>
    /// Lädt Verletzungsdefinitionen und Szenarien aus StreamingAssets/NotfallSIM.
    /// Die JSON-Dateien sind die "Wahrheit" — Code enthält keine medizinischen Zahlenwerte.
    /// </summary>
    public class InjuryDatabase
    {
        public static string Root => Path.Combine(Application.streamingAssetsPath, "NotfallSIM");

        readonly Dictionary<string, InjuryDefinition> _byId = new Dictionary<string, InjuryDefinition>();
        public string Version { get; private set; }

        public static InjuryDatabase Load()
        {
            var db = new InjuryDatabase();
            string json = File.ReadAllText(Path.Combine(Root, "injuries.json"));
            var file = JsonUtility.FromJson<InjuryDatabaseFile>(json);
            db.Version = file.version;
            int open = 0;
            foreach (var inj in file.injuries)
            {
                db._byId[inj.id] = inj;
                if (inj.evidenceStatus != "validated") open++;
            }
            if (open > 0 && _reported != open) { _reported = open; Debug.Log($"[DB] {open} von {file.injuries.Length} Verletzungen mit Werten, die noch nicht ärztlich validiert sind (Status „draft“)."); }
            return db;
        }
        static int _reported;   // Meldung einmal je Start statt bei jedem Laden

        public static ImagingDatabaseFile LoadImaging() =>
            JsonUtility.FromJson<ImagingDatabaseFile>(File.ReadAllText(Path.Combine(Root, "imaging.json")));

        public static InterventionDatabaseFile LoadInterventions() =>
            JsonUtility.FromJson<InterventionDatabaseFile>(File.ReadAllText(Path.Combine(Root, "interventions.json")));

        /// <summary>Rohdatei ohne Index, z. B. für den SceneBuilder im Editor.</summary>
        public static InjuryDatabaseFile LoadInjuryFile() =>
            JsonUtility.FromJson<InjuryDatabaseFile>(File.ReadAllText(Path.Combine(Root, "injuries.json")));

        public static DifferentialDatabaseFile LoadDifferentials() =>
            JsonUtility.FromJson<DifferentialDatabaseFile>(File.ReadAllText(Path.Combine(Root, "differentials.json")));

        public static FindingsDatabaseFile LoadFindings() =>
            JsonUtility.FromJson<FindingsDatabaseFile>(File.ReadAllText(Path.Combine(Root, "findings.json")));

        static Core.BodyVariantsFile _bodyVariants;
        /// <summary>Körpervielfalt nach Alter und Geschlecht (body_variants.json), einmal gelesen; null, wenn die Datei fehlt.</summary>
        public static Core.BodyVariantsFile LoadBodyVariants()
        {
            if (_bodyVariants != null) return _bodyVariants;
            string f = Path.Combine(Root, "body_variants.json");
            if (!File.Exists(f)) { Debug.LogWarning("[Daten] body_variants.json fehlt"); return null; }
            return _bodyVariants = JsonUtility.FromJson<Core.BodyVariantsFile>(File.ReadAllText(f));
        }

        public static MechanismDatabaseFile LoadMechanisms() =>
            JsonUtility.FromJson<MechanismDatabaseFile>(File.ReadAllText(Path.Combine(Root, "mechanisms.json")));

        public IEnumerable<InjuryDefinition> All => _byId.Values;

        /// <summary>Fallbezogene Befundtexte (Wundort aus der Simulation) in diese Datenbank-Instanz übernehmen. Jede Sitzung lädt
        /// ihre eigene Instanz, daher bleibt die Änderung auf diesen Fall beschränkt.</summary>
        public void ApplyCaseTexts(ScenarioDefinition scenario)
        {
            if (scenario?.injuries == null) return;
            foreach (var si in scenario.injuries)
                if (si.texts != null && si.texts.Length > 0 && _byId.TryGetValue(si.injuryId, out var def))
                    _byId[si.injuryId] = CaseTexts.Apply(def, si.texts);
        }

        public static ScenarioDefinition LoadScenario(string scenarioId)
        {
            string json = File.ReadAllText(Path.Combine(Root, "scenarios", scenarioId + ".json"));
            return JsonUtility.FromJson<ScenarioDefinition>(json);
        }

        public InjuryDefinition Get(string id) =>
            _byId.TryGetValue(id, out var d) ? d : throw new KeyNotFoundException($"Verletzung '{id}' nicht in DB");

        /// <summary>Übersetzt eine Szenario-Verletzung in Engine-Events (eine Verletzung kann mehrere Effekte haben).</summary>
        public IEnumerable<InjuryEvent> ToEvents(ScenarioInjury si)
        {
            var def = Get(si.injuryId);
            foreach (var e in def.effects)
            {
                if (!Enum.TryParse(e.effectType, out InjuryEffectType type))
                {
                    Debug.LogWarning($"[DB] Unbekannter Effekttyp '{e.effectType}' bei '{def.id}'");
                    continue;
                }
                yield return new InjuryEvent
                {
                    InjuryId = def.id,
                    Effect = type,
                    Compartment = e.compartment,
                    Severity = si.severity,
                    BaseRate_mL_min = e.baseRate_mL_min,
                    MaxTotalLoss_mL = e.maxTotalLoss_mL, Lesion = e.lesion,
                    ProgressionRate_per_min = e.progressionRate_per_min,
                    InitialLevel = e.initialLevel
                };
            }
        }
    }
}
