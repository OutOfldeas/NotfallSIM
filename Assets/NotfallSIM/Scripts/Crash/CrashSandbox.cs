using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NotfallSIM.Data;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Steuerung der Unfall-Sandbox: Mechanismus und Geschwindigkeit wählen, Crash in Zeitlupe abspielen,
    /// Messwerte und Verletzungsrisiken anzeigen, Körperteile nach Risiko einfärben und den Fall
    /// (verdeckt) in den Schockraum übergeben.
    /// </summary>
    public partial class CrashSandbox : MonoBehaviour
    {
        [SerializeField] CrashRig rig;
        [SerializeField] TMP_Text settingsText;
        [SerializeField] TMP_Text resultText;
        [SerializeField] GameObject toTraumaRoomButton;
        [SerializeField] Camera cam;
        [SerializeField] string traumaRoomScene = "Schockraum";

        readonly CrashParams _p = new CrashParams();
        bool Busy => rig.Running || rig.Playing;
        Action _pending;
        GameObject _beltRow;

        /// <summary>
        /// Knopf während der Wiedergabe: Wiedergabe abbrechen (Endlage, Ergebnis wie sonst) und die Aktion danach ausführen,
        /// statt den Klick still zu verwerfen. Während der Rechnung wird nur gemerkt. true = jetzt nicht ausführen.
        /// </summary>
        bool Defer(Action again)
        {
            if (!Busy) return false;
            _pending = again;
            if (rig.Playing && !rig.Running) rig.StopPlayback();
            return true;
        }
        GameObject _replayButton;
        float _slowMo = 0.2f;
        CrashResult _result;

        static readonly Dictionary<string, (string label, float speed, float min, float max, float step, string unit)> Mechanisms =
            new Dictionary<string, (string, float, float, float, float, string)>
            {
                { "pkw_frontal", ("PKW frontal", 50, 10, 120, 10, "km/h") },
                { "pkw_seite",   ("PKW seitlich (Fahrerseite)", 50, 10, 100, 10, "km/h") },
                { "pkw_heck",    ("PKW Heckanprall (Δv des eigenen Fahrzeugs)", 16, 4, 40, 2, "km/h") },
                { "motorrad",    ("Motorrad gegen PKW", 50, 10, 120, 10, "km/h") },
                { "fussgaenger", ("Fußgänger", 40, 10, 90, 10, "km/h") },
                { "sturz_hoehe", ("Sturz aus der Höhe", 6, 1, 30, 1, "m") },
                { "gewalt",      ("Stumpfe/spitze Gewalt", 0, 0, 0, 0, "m/s") },
                { "szenario",    ("Szenario: mehrere Fahrzeuge/Personen", 50, 0, 150, 10, "km/h") },
            };

        ImpactSandbox _impact;
        bool Gewalt => _p.MechanismId == "gewalt";
        public float SlowMotion => _slowMo;
        /// <summary>Einstellungstext neu anzeigen (z. B. nach Tempo-Taste in der Gewalt-Sandbox).</summary>
        public void RefreshSettings() => ShowSettings();

        public void Configure(CrashRig crashRig, TMP_Text settings, TMP_Text results, GameObject toTraumaRoom, Camera camera)
        {
            rig = crashRig; settingsText = settings; resultText = results; toTraumaRoomButton = toTraumaRoom; cam = camera;
        }

        void Start()
        {
            _impact = GetComponent<ImpactSandbox>();
            if (_impact == null) _impact = gameObject.AddComponent<ImpactSandbox>();
            _impact.Init(rig, this, cam);
            MakeGewaltButton();
            MakeScenarioButton();
            _bodyText = MakeBodyButton();
            _personText = MakePersonButton();
            _contactText = MakeContactButton();
            _configText = MakeConfigButton();
            _landingText = MakeLandingButton();
            _softText = MakeSoftButton();
            SandboxLayout.Attach(settingsText, resultText);
            rig.InjuryOracle = RolledInjuries;
            // Zeile „Gurt / Airbag“: nur bei PKW-Insassen sinnvoll
            var belt = settingsText.transform.parent.GetComponentsInChildren<UnityEngine.UI.Button>(true)
                .FirstOrDefault(b => { var l = b.GetComponentInChildren<TMP_Text>(true); return l != null && l.text.StartsWith("Gurt"); });
            if (belt != null) _beltRow = belt.transform.parent != settingsText.transform.parent ? belt.transform.parent.gameObject : belt.gameObject;
            BuildScenarioPanel();
            // Auswahl aus dem Hauptmenü übernehmen (Zufallsfall „Fußgänger von PKW erfasst“ → Fußgänger)
            string start = Simulation.SessionSetup.SandboxMechanism;
            Simulation.SessionSetup.SandboxMechanism = null;
            SelectMechanism(start != null && Mechanisms.ContainsKey(start) ? start : "pkw_frontal");
            if (toTraumaRoomButton) toTraumaRoomButton.SetActive(false);
            resultText.text = "Mechanismus wählen und „Crash starten“ drücken.";
            _replayButton = MakeReplayButton();
            _minusText = FindButtonText("– langsamer");
            _plusText = FindButtonText("+ schneller");
            RelabelSpeedButtons();
        }

        /// <summary>„Wiederholen“-Knopf neben „In den Schockraum“ (auch in älteren Szenen, daher zur Laufzeit).</summary>
        GameObject MakeReplayButton()
        {
            if (toTraumaRoomButton == null) return null;
            var go = Instantiate(toTraumaRoomButton, toTraumaRoomButton.transform.parent);
            go.name = "Wiederholen";
            go.transform.SetSiblingIndex(toTraumaRoomButton.transform.GetSiblingIndex());
            var b = go.GetComponent<UnityEngine.UI.Button>();
            if (b != null)
            {
                for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
                    b.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
                b.onClick.AddListener(Replay);
            }
            var t = go.GetComponentInChildren<TMP_Text>();
            if (t != null) t.text = "Crash wiederholen (R)";
            go.SetActive(false);
            return go;
        }

        /// <summary>Mechanismus-Knopf „Stumpfe/spitze Gewalt“ unter „Sturz aus der Höhe“ (auch in älteren Szenen, daher zur Laufzeit).</summary>
        void MakeGewaltButton()
        {
            var texts = FindObjectsByType<TMP_Text>();
            if (texts.Any(t => t.text == "Stumpfe/spitze Gewalt")) return;
            var fall = texts.FirstOrDefault(t => t.text == "Sturz aus der Höhe");
            var src = fall != null ? fall.GetComponentInParent<UnityEngine.UI.Button>() : null;
            if (src == null) return;
            var go = Instantiate(src.gameObject, src.transform.parent);
            go.name = "Stumpfe/spitze Gewalt";
            go.transform.SetSiblingIndex(src.transform.GetSiblingIndex() + 1);
            var b = go.GetComponent<UnityEngine.UI.Button>();
            for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
                b.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
            b.onClick.AddListener(() => SelectMechanism("gewalt"));
            go.GetComponentInChildren<TMP_Text>().text = "Stumpfe/spitze Gewalt";
        }

        TMP_Text _bodyText;
        int _bodyIndex = 2;   // normal (BMI 24)

        /// <summary>Knopf „Körperbau“ unter dem Insassen-Knopf (zur Laufzeit, auch in älteren Szenen).</summary>
        TMP_Text MakeBodyButton()
        {
            var texts = FindObjectsByType<TMP_Text>();
            var occ = texts.FirstOrDefault(t => t.text != null && t.text.StartsWith("Insasse"));
            var src = occ != null ? occ.GetComponentInParent<UnityEngine.UI.Button>() : null;
            if (src == null) return null;
            var go = Instantiate(src.gameObject, src.transform.parent);
            go.name = "Körperbau";
            go.transform.SetSiblingIndex(src.transform.GetSiblingIndex() + 1);
            var b = go.GetComponent<UnityEngine.UI.Button>();
            for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
                b.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
            b.onClick.AddListener(CycleBody);
            var label = go.GetComponentInChildren<TMP_Text>();
            ApplyBody(label);
            return label;
        }

        // ---------- Person: Alter und Geschlecht (body_variants.json) ----------

        TMP_Text _personText;
        static readonly (string label, string group, string sex)[] Persons =
        {
            ("Mann, erwachsen", "erwachsen", "male"), ("Frau, erwachsen", "erwachsen", "female"),
            ("Jugendlicher", "jugendlich", "male"), ("Jugendliche", "jugendlich", "female"),
            ("Kind (Junge)", "kind", "male"), ("Kind (Mädchen)", "kind", "female"),
            ("Älterer Mann", "aelter", "male"), ("Ältere Frau", "aelter", "female")
        };
        int _personIndex = -1;

        /// <summary>Knopf „Person“ zwischen Insasse und Körperbau (zur Laufzeit). Start mit der Auswahl aus dem Hauptmenü.</summary>
        TMP_Text MakePersonButton()
        {
            var texts = FindObjectsByType<TMP_Text>();
            var occ = texts.FirstOrDefault(t => t.text != null && t.text.StartsWith("Insasse"));
            var src = occ != null ? occ.GetComponentInParent<UnityEngine.UI.Button>() : null;
            if (src == null) return null;
            var go = Instantiate(src.gameObject, src.transform.parent);
            go.name = "Person";
            go.transform.SetSiblingIndex(src.transform.GetSiblingIndex() + 1);
            var b = go.GetComponent<UnityEngine.UI.Button>();
            for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
                b.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
            b.onClick.AddListener(CyclePerson);
            string g = Simulation.SessionSetup.AgeGroup, sx = Simulation.SessionSetup.Sex;
            if (string.IsNullOrEmpty(g)) g = "erwachsen";
            if (string.IsNullOrEmpty(sx)) sx = "male";
            _personIndex = System.Math.Max(0, System.Array.FindIndex(Persons, x => x.group == g && x.sex == sx));
            var label = go.GetComponentInChildren<TMP_Text>();
            _personText = label;
            ApplyBody(_bodyText);
            return label;
        }

        public void CyclePerson()
        {
            if (Defer(CyclePerson)) return;
            _personIndex = (_personIndex + 1) % Persons.Length;
            ApplyBody(_bodyText);
            if (Gewalt) _impact.ResetBody(); else Preview();
        }

        /// <summary>Körpervielfalt für die Risikokurven (null, wenn die Datei fehlt).</summary>
        static Core.BodyVariantsFile Variants => InjuryDatabase.LoadBodyVariants();

        TMP_Text _contactText;

        /// <summary>Knopf „Kontakt: nachgiebig/starr“ unter dem Körperbau (zur Laufzeit).</summary>
        TMP_Text MakeContactButton()
        {
            var src = _bodyText != null ? _bodyText.GetComponentInParent<UnityEngine.UI.Button>() : null;
            if (src == null) return null;
            var go = Instantiate(src.gameObject, src.transform.parent);
            go.name = "Kontaktmodell";
            go.transform.SetSiblingIndex(src.transform.GetSiblingIndex() + 1);
            var b = go.GetComponent<UnityEngine.UI.Button>();
            for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
                b.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
            b.onClick.AddListener(ToggleSoftContact);
            var label = go.GetComponentInChildren<TMP_Text>();
            ContactLabel(label);
            return label;
        }

        /// <summary>Kontaktmodell beim Fahrzeugunfall: nachgiebig (Gewebe, Fett) oder starr (wie bis Version 0.9).</summary>
        public void ToggleSoftContact()
        {
            if (Busy || Gewalt) return;
            _p.SoftContact = !_p.SoftContact;
            ContactLabel(_contactText);
            ShowSettings();
        }

        TMP_Text _softText;

        /// <summary>Knopf „Fahrzeug: verformbar / einfach“ (alle Modi mit Fahrzeug): Gerüst aus Punkten und Balken oder bisherige
        /// Rechnung (Frontal: Verzögerungsverlauf, Seite: Federmodell, sonst berechnete Delle ohne Gerüst).</summary>
        TMP_Text MakeSoftButton()
        {
            var src = _contactText != null ? _contactText.GetComponentInParent<UnityEngine.UI.Button>() : null;
            if (src == null) return null;
            var go = Instantiate(src.gameObject, src.transform.parent);
            go.name = "Fahrzeugstruktur";
            go.transform.SetSiblingIndex(src.transform.GetSiblingIndex() + 1);
            var b = go.GetComponent<UnityEngine.UI.Button>();
            for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
                b.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
            b.onClick.AddListener(ToggleSoftVehicle);
            var label = go.GetComponentInChildren<TMP_Text>();
            label.text = SoftLabel;
            go.SetActive(false);
            return label;
        }

        string SoftLabel => _p.SoftVehicle ? "Fahrzeug: verformbar (Gerüst)" : "Fahrzeug: einfach (alt)";

        public void ToggleSoftVehicle()
        {
            if (Defer(ToggleSoftVehicle)) return;
            _p.SoftVehicle = !_p.SoftVehicle;
            if (_softText != null) _softText.text = SoftLabel;
            ShowSettings();
            Preview();
        }

        TMP_Text _configText;

        /// <summary>Knopf „Konfiguration: …“ (ISO 13232 bzw. Alleinsturz), nur beim Motorrad sichtbar (zur Laufzeit).</summary>
        TMP_Text MakeConfigButton()
        {
            var src = _contactText != null ? _contactText.GetComponentInParent<UnityEngine.UI.Button>() : null;
            if (src == null) return null;
            var go = Instantiate(src.gameObject, src.transform.parent);
            go.name = "Motorrad-Konfiguration";
            go.transform.SetSiblingIndex(src.transform.GetSiblingIndex() + 1);
            var b = go.GetComponent<UnityEngine.UI.Button>();
            for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
                b.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
            b.onClick.AddListener(CycleMotoConfig);
            var label = go.GetComponentInChildren<TMP_Text>();
            ConfigLabel(label);
            go.SetActive(false);
            return label;
        }

        TMP_Text _landingText;

        /// <summary>Knopf „Landung: …“ (zufällig, Füße, Seite, Rücken, Gesäß), nur beim Sturz sichtbar.</summary>
        TMP_Text MakeLandingButton()
        {
            var src = _contactText != null ? _contactText.GetComponentInParent<UnityEngine.UI.Button>() : null;
            if (src == null) return null;
            var go = Instantiate(src.gameObject, src.transform.parent);
            go.name = "Sturz-Landelage";
            go.transform.SetSiblingIndex(src.transform.GetSiblingIndex() + 1);
            var b = go.GetComponent<UnityEngine.UI.Button>();
            for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
                b.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
            b.onClick.AddListener(CycleLanding);
            var label = go.GetComponentInChildren<TMP_Text>();
            LandingLabel(label);
            go.SetActive(false);
            return label;
        }

        /// <summary>Landelage beim Sturz: zufällig → Füße voran → Seitenlage → Rückenlage → Gesäß voran → zufällig.</summary>
        public void CycleLanding()
        {
            if (Defer(CycleLanding)) return;
            int n = CrashRig.FallLandingLabels.Length;
            _p.FallLanding = _p.FallLanding + 1 >= n ? -1 : _p.FallLanding + 1;
            LandingLabel(_landingText);
            ShowSettings();
            Preview();
        }

        string LandingName => _p.FallLanding >= 0 && _p.FallLanding < CrashRig.FallLandingLabels.Length ? CrashRig.FallLandingLabels[_p.FallLanding] : "zufällig";
        void LandingLabel(TMP_Text t) { if (t != null) t.text = "Landung: " + LandingName; }

        /// <summary>Nächste Anprallkonfiguration; setzt die dazu passende Geschwindigkeit (bei „PKW trifft Motorrad“ die des PKW).</summary>
        public void CycleMotoConfig()
        {
            if (Defer(CycleMotoConfig)) return;
            var list = CrashRig.LoadVehicleModel()?.motorcycleConfigs;
            if (list == null || list.Length == 0) return;
            int i = System.Array.FindIndex(list, c => c.id == _p.MotoConfig);
            var cfg = list[(i + 1) % list.Length];
            _p.MotoConfig = cfg.id;
            double v = cfg.contact == "bikeside" ? cfg.carSpeed_m_s : cfg.bikeSpeed_m_s;
            if (v > 0) _p.Speed_kmh = Mathf.Round((float)v * 3.6f);
            ConfigLabel(_configText);
            ShowSettings();
            Preview();
        }

        void ConfigLabel(TMP_Text t)
        {
            var cfg = CrashRig.MotorcycleConfigFor(_p.MotoConfig);
            if (t != null) t.text = "Konfiguration: " + (cfg?.label ?? _p.MotoConfig);
        }

        void ContactLabel(TMP_Text t)
        {
            if (t != null) t.text = _p.SoftContact ? "Kontakt: nachgiebig (Gewebe, Fett)" : "Kontakt: starr (alt)";
        }

        /// <summary>Körperbau wechseln: Gewicht aus BMI und Größe (Ragdoll-Masse, Blutvolumen, Dosis, Brustwand im Schockraum).</summary>
        public void CycleBody()
        {
            if (Defer(CycleBody)) return;
            _bodyIndex = _bodyIndex % (Core.BodyComposition.BodyTypes.Length - 1) + 1;   // ohne „wie im Fall“
            ApplyBody(_bodyText);
            if (Gewalt) _impact.ResetBody(); else Preview();
        }

        void ApplyBody(TMP_Text t)
        {
            var bt = Core.BodyComposition.BodyTypes[_bodyIndex];
            var bv = Variants;
            if (_personIndex >= 0 && bv != null)
            {
                // Person (Alter, Geschlecht): Referenzmaße, Körperbau darauf (Kinder: Referenzgewicht × BMI/22)
                var person = Persons[_personIndex];
                var pp = new Core.PatientProfile();
                Core.BodyVariants.Apply(bv, pp, person.group, person.sex, bt.bmi);
                _p.Age = pp.age; _p.Male = pp.IsMale; _p.Height_m = (float)(pp.height_cm / 100); _p.Mass_kg = (float)pp.weight_kg;
                if (_personText != null) _personText.text = $"Person: {person.label} · {pp.age} J., {pp.height_cm:0} cm";
            }
            else _p.Mass_kg = (float)Core.BodyComposition.WeightForBmi(bt.bmi, _p.Height_m * 100);
            if (t != null) t.text = $"Körperbau: {bt.label} · {_p.Mass_kg:0} kg";
        }

        /// <summary>Ergebnis der Gewalt-Sandbox übernehmen (Szenario und Zeichen für den Schockraum, Anzeige).</summary>
        public void SetGewaltResult(CrashResult result, List<Anatomy.CrashMark> marks, string text)
        {
            if (result != null) { _result = result; _crashMarks = marks ?? new List<Anatomy.CrashMark>(); }
            resultText.text = text;
            if (toTraumaRoomButton) toTraumaRoomButton.SetActive(_result != null && Gewalt);
            if (_replayButton) _replayButton.SetActive(rig.HasRecording && result != null);
            ShowSettings();
        }

        /// <summary>Zeichen aus den Kontakten des letzten berechneten Aufpralls (für die Gewalt-Sandbox).</summary>
        public List<Anatomy.CrashMark> GenerateContactMarks() => GenerateMarks(BeltApplies && _p.Belted);

        /// <summary>Gurt (und Airbag) gibt es nur im PKW — beim Motorrad, Fußgänger, Sturz bleibt die Einstellung ohne Wirkung.</summary>
        bool BeltApplies => _p.MechanismId.StartsWith("pkw");

        // ---------------------------------------------------------------- UI-Aktionen (im SceneBuilder verdrahtet)

        public void SelectMechanism(string id)
        {
            if (Defer(() => SelectMechanism(id))) return;
            bool wasGewalt = Gewalt;
            bool toFall = id == "sturz_hoehe" && _p.MechanismId != "sturz_hoehe";
            _p.MechanismId = id;
            _p.Speed_kmh = Mechanisms[id].speed;
            // Sturz: Wer fällt, aktiviert die Beinmuskeln vor dem Aufsetzen (Voraktivierung, steigt mit der Fallhöhe); ein Fall
            // aus 3 m dauert 0,78 s — weit über der Reaktionszeit. „Bewusstlos“ bleibt wählbar.
            if (toFall) _p.Occupant = OccupantState.Angespannt;
            ShowScenarioPanel(id == "szenario");
            if (_beltRow != null) _beltRow.SetActive(id.StartsWith("pkw") || id == "szenario");
            if (_softText != null) _softText.GetComponentInParent<UnityEngine.UI.Button>(true).gameObject.SetActive(id != "sturz_hoehe" && id != "gewalt");
            if (_landingText != null) _landingText.GetComponentInParent<UnityEngine.UI.Button>(true).gameObject.SetActive(id == "sturz_hoehe");
            if (_configText != null)
            {
                _configText.GetComponentInParent<UnityEngine.UI.Button>(true).gameObject.SetActive(id == "motorrad");
                if (id == "motorrad") { var cfg = CrashRig.MotorcycleConfigFor(_p.MotoConfig); double v0 = cfg == null ? 0 : cfg.contact == "bikeside" ? cfg.carSpeed_m_s : cfg.bikeSpeed_m_s; if (v0 > 0) _p.Speed_kmh = Mathf.Round((float)v0 * 3.6f); }
            }
            if (id == "szenario") EnsureScenario();
            ApplyCameraPreset();
            RelabelSpeedButtons();
            _result = null;
            resultText.text = "Mechanismus gewählt — „Crash starten“ drücken.";   // altes Ergebnis nicht stehen lassen
            if (toTraumaRoomButton) toTraumaRoomButton.SetActive(false);
            if (_replayButton) _replayButton.SetActive(false);
            if (id == "gewalt")
            {
                if (_impact.Activate(_p)) { ShowSettings(); return; }
                resultText.text = "Gewalt-Sandbox: impact_model.json oder objects.json fehlt.";
                _p.MechanismId = "pkw_frontal";
            }
            else if (wasGewalt)
            {
                _impact.Deactivate();
                resultText.text = "Mechanismus wählen und „Crash starten“ drücken.";
            }
            Preview();
        }

        // Fallhöhen in sinnvollen Stufen (ein Stockwerk ≈ 3 m)
        static readonly float[] Heights = { 1, 1.5f, 2, 3, 4, 5, 6, 8, 10, 12, 15, 18, 21, 25, 30 };

        /// <summary>Geschwindigkeit bzw. beim Sturz die Fallhöhe ändern.</summary>
        public void ChangeSpeed(float direction)
        {
            if (Defer(() => ChangeSpeed(direction))) return;
            if (Scenario) { ScenarioSpeed(direction); return; }
            if (Gewalt) { _impact.ChangeSpeed(direction); ShowSettings(); return; }
            var m = Mechanisms[_p.MechanismId];
            if (_p.MechanismId == "sturz_hoehe")
            {
                int i = 0;
                for (int k = 0; k < Heights.Length; k++) if (Mathf.Abs(Heights[k] - _p.Speed_kmh) < Mathf.Abs(Heights[i] - _p.Speed_kmh)) i = k;
                _p.Speed_kmh = Heights[Mathf.Clamp(i + (direction > 0 ? 1 : -1), 0, Heights.Length - 1)];
            }
            else _p.Speed_kmh = Mathf.Clamp(_p.Speed_kmh + Mathf.Sign(direction) * m.step, m.min, m.max);
            Preview();
        }

        /// <summary>Beschriftung der −/+-Knöpfe je Mechanismus (Höhe statt Geschwindigkeit).</summary>
        void RelabelSpeedButtons()
        {
            bool fall = _p.MechanismId == "sturz_hoehe";
            if (Gewalt) { SetButtonText(_minusText, "", "– langsamer"); SetButtonText(_plusText, "", "+ schneller"); return; }
            SetButtonText(_minusText, "– langsamer", fall ? "– niedriger" : "– langsamer");
            SetButtonText(_plusText, "+ schneller", fall ? "+ höher" : "+ schneller");
        }

        TMP_Text _minusText, _plusText;
        static void SetButtonText(TMP_Text t, string name, string text) { if (t != null) t.text = text; }
        static TMP_Text FindButtonText(string name)
        {
            var go = GameObject.Find(name);
            return go != null ? go.GetComponentInChildren<TMP_Text>() : null;
        }

        public void ToggleBelt() { if (Defer(ToggleBelt)) return; if (Scenario) { ScenarioBelt(); return; } _p.Belted = !_p.Belted; Preview(); }

        public void ToggleAirbag() { if (Defer(ToggleAirbag)) return; _p.Airbag = !_p.Airbag; Preview(); }

        /// <summary>Insasse: entspannt (unvorbereitet) → angespannt (abgestützt) → bewusstlos.</summary>
        public void CycleOccupant()
        {
            if (Defer(CycleOccupant)) return;
            _p.Occupant = _p.Occupant == OccupantState.Entspannt ? OccupantState.Angespannt
                        : _p.Occupant == OccupantState.Angespannt ? OccupantState.Bewusstlos : OccupantState.Entspannt;
            ShowSettings();
        }

        /// <summary>
        /// Stellt jeden Referenztest aus calibration.json dreimal nach, berechnet Faktoren (Referenz / Simulation,
        /// gemittelt über die Referenzen) und speichert sie. Nur im Editor sinnvoll (StreamingAssets ist dort beschreibbar).
        /// </summary>
        public void Calibrate()
        {
            if (Busy) return;
            StartCoroutine(CalibrateRoutine());
        }

        IEnumerator CalibrateRoutine()
        {
            var cal = LoadCalibration();
            if (cal == null || cal.references == null || cal.references.Length == 0) { resultText.text = "Keine Referenztests in calibration.json."; yield break; }
            var perMetric = new Dictionary<string, List<double>>();
            var log = new StringBuilder("<b>Kalibrierung</b>\n");
            foreach (var reference in cal.references)
            {
                var runs = new List<IList<CrashMeasurement>>();
                for (int i = 0; i < 3; i++)
                {
                    resultText.text = log + $"Referenz {reference.id}: Lauf {i + 1}/3 …";
                    var rp = new CrashParams
                    {
                        MechanismId = reference.mechanismId, Speed_kmh = (float)reference.speed_kmh, Belted = reference.belted, Airbag = reference.airbag,
                        Height_m = (float)reference.height_m, Mass_kg = (float)reference.mass_kg, Male = true, Seed = 1000 + i,
                        Occupant = OccupantState.Bewusstlos   // Crashtest-Dummys haben keine Muskeln
                    };
                    yield return rig.Run(rp, 1f, m => runs.Add(m), f => resultText.text = log + $"Referenz {reference.id}: Lauf {i + 1}/3 … {f:P0}", playback: false);
                }
                foreach (var f in InjuryRisk.ComputeFactors(cal, reference, runs))
                {
                    if (!perMetric.ContainsKey(f.metric)) perMetric[f.metric] = new List<double>();
                    perMetric[f.metric].Add(f.factor);
                    log.AppendLine($"{f.metric}: Sandbox {f.simulated:0.##} · Referenz {f.reference:0.##} → Faktor {f.factor:0.##}");
                }
            }
            cal.factors = perMetric.Select(kv => new CalibrationFactor { metric = kv.Key, factor = Math.Round(kv.Value.Average(), 3) }).ToArray();
            cal.calibratedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"); cal.modelVersion = InjuryRisk.ModelVersion;
            try
            {
                File.WriteAllText(Path.Combine(InjuryDatabase.Root, "calibration.json"), JsonUtility.ToJson(cal, true));
                log.AppendLine("\nGespeichert in StreamingAssets/NotfallSIM/calibration.json — bitte committen.");
            }
            catch (Exception e) { log.AppendLine("\nSpeichern fehlgeschlagen: " + e.Message); }
            log.AppendLine("<size=80%>Faktoren gleichen nur systematische Abweichungen aus. Große Faktoren (&gt; 2 oder &lt; 0,5) heißen: das Modell selbst verbessern.</size>");
            resultText.text = log.ToString();
            Preview();
        }

        static CalibrationFile LoadCalibration()
        {
            string path = Path.Combine(InjuryDatabase.Root, "calibration.json");
            return File.Exists(path) ? JsonUtility.FromJson<CalibrationFile>(File.ReadAllText(path)) : null;
        }

        public void SetSlowMotion(float factor)
        {
            _slowMo = factor;
            if (rig.Playing) rig.PlaybackSpeed = Mathf.Clamp(factor, 0.02f, 1f);   // wirkt sofort auf die laufende Wiedergabe
            ShowSettings();
        }

        /// <summary>Den zuletzt berechneten Crash erneut abspielen (mit der aktuell gewählten Zeitlupe).</summary>
        public void Replay()
        {
            if (Busy || !rig.HasRecording) return;
            StartCoroutine(rig.Replay(_slowMo));   // Körperteile bleiben nach Risiko eingefärbt
        }

        public void StartCrash()
        {
            if (Defer(StartCrash)) return;
            if (Gewalt) { resultText.text = "In der Gewalt-Sandbox startet jede Einwirkung selbst: Körper schleudern oder Gegenstand wählen und klicken."; return; }
            _p.Seed = UnityEngine.Random.Range(1, 100000);
            _result = null;
            if (toTraumaRoomButton) toTraumaRoomButton.SetActive(false);
            if (_replayButton) _replayButton.SetActive(false);
            resultText.text = "Crash wird berechnet …";
            StartCoroutine(rig.Run(_p, _slowMo, OnMeasured,
                f => resultText.text = f < 1 ? $"Crash wird berechnet … {f:P0}\n<size=80%>10 000 Physikschritte pro Sekunde Unfallzeit; danach flüssige Wiedergabe.</size>"
                                              : "Wiedergabe …"));
        }

        public void GoToMainMenu()
        {
            if (Defer(GoToMainMenu)) return;
            Time.timeScale = 1;
            SceneManager.LoadScene(Simulation.SessionSetup.MainMenuScene);
        }

        public void GoToTraumaRoom()
        {
            if (_result == null) return;
            CrashHandoff.Pending = _result.Scenario;
            Anatomy.InjuryVisuals.PendingCrashMarks = _crashMarks;   // sichtbare Zeichen gehen mit in den Schockraum
            Anatomy.InjuryVisuals.PendingDamage = _damage.Count > 0 ? new List<Anatomy.DamageStamp>(_damage) : null;
            // geöffnete Haut (Schnitte, Platzwunden, Stichspalten) wie sie ist in den Schockraum
            var cutState = rig.Ragdoll?.Skin != null ? rig.Ragdoll.Skin.GetComponent<Anatomy.SkinCutState>() : null;
            Anatomy.AnatomyBuilder.PendingSkin = cutState != null ? cutState.Snapshot() : null;
            SceneManager.LoadScene(traumaRoomScene);
        }

        // ---------------------------------------------------------------- Ablauf

        void Preview()
        {
            if (Scenario) _p.Traffic = _sc;
            rig.Build(_p, out _); // Ausgangslage zeigen, Physik ruht bis zum Start
            if (rig.Ragdoll != null) foreach (var rb in rig.Ragdoll.Segments.Values) rb.isKinematic = true;
            // Geänderte Einstellung: das alte Ergebnis gehört nicht mehr dazu
            if (_result != null && !Gewalt)
            {
                _result = null; _heat.Clear();
                resultText.text = "Einstellung geändert — „Crash starten“ drücken.";
                if (toTraumaRoomButton) toTraumaRoomButton.SetActive(false);
                if (_replayButton) _replayButton.SetActive(false);
            }
            ApplyCameraPreset();
            ShowSettings();
        }

        void ShowSettings() => settingsText.text = SettingsText() + StandLine;

        /// <summary>Welcher Code läuft (git-Commit) — klein und grau, damit Screenshots den Stand zeigen.</summary>
        static string StandLine => NotfallSIM.UI.BuildInfo.Label.Length > 0 ? $"\n<size=70%><color=#9aa3ad>{NotfallSIM.UI.BuildInfo.Label}</color></size>" : "";

        string SettingsText()
        {
            if (Gewalt && _impact != null) return _impact.SettingsText() + $"\nZeitlupe: {(_slowMo >= 1 ? "aus" : $"×{_slowMo:0.##}")}";
            if (Scenario) return ScenarioSettingsText() + $"\nInsassen: {MuscleTone.Label(_p.Occupant)} · Airbag: {(_p.Airbag ? "ja" : "nein")}\nZeitlupe: {(_slowMo >= 1 ? "aus" : $"×{_slowMo:0.##}")}";
            var m = Mechanisms[_p.MechanismId];
            bool car = _p.MechanismId.StartsWith("pkw");
            bool fall = _p.MechanismId == "sturz_hoehe";
            float h = _p.Speed_kmh;
            string fallInfo = fall ? $" <size=80%>(Fallzeit {Mathf.Sqrt(2 * h / 9.81f):0.0} s · Aufprall {Mathf.Sqrt(2 * 9.81f * h) * 3.6f:0} km/h)</size>" : "";
            string moto = "";
            if (_p.MechanismId == "motorrad")
            {
                var cfg = CrashRig.MotorcycleConfigFor(_p.MotoConfig);
                if (cfg != null)
                    moto = $"\nKonfiguration: {cfg.label} <size=80%>({cfg.id})</size>" +
                           (cfg.contact == "bikeside" ? "\n<size=80%>Geschwindigkeit = PKW; Motorrad steht</size>"
                            : cfg.contact == "none" ? "\n<size=80%>kein Unfallgegner</size>"
                            : $"\nPKW: {cfg.carSpeed_m_s * 3.6:0} km/h");
            }
            return $"<b>{m.label}</b>{moto}\n{(fall ? "Höhe" : "Geschwindigkeit")}: {_p.Speed_kmh:0.#} {m.unit}{fallInfo}" +
                                (fall ? $"\nLandung: {LandingName}" : "") +
                                (car ? $"\nGurt: {(_p.Belted ? "angelegt" : "nicht angelegt")}" : "") +
                                (_p.MechanismId == "pkw_frontal" ? $"\nAirbag: {(_p.Airbag ? "ja" : "nein")}" : "") +
                                $"\nInsasse: {MuscleTone.Label(_p.Occupant)}" +
                                $"\nPerson: {(_p.Male ? "männlich" : "weiblich")}, {_p.Age} J., {_p.Height_m * 100:0} cm, {_p.Mass_kg:0} kg" +
                                $"\nZeitlupe: {(_slowMo >= 1 ? "aus" : $"×{_slowMo:0.##}")}";
        }

        /// <summary>
        /// Welche Verletzungen für diese Person gewürfelt werden — wie in <see cref="OnMeasured"/> bzw. im Szenario (gleiche
        /// Kalibrierung, gleicher Startwert), damit die sichtbaren Frakturen beim Abspielen zum Schockraum passen.
        /// </summary>
        ICollection<string> RolledInjuries(Ragdoll rd, List<CrashMeasurement> raw)
        {
            string root = InjuryDatabase.Root;
            var risk = JsonUtility.FromJson<InjuryRiskDatabaseFile>(File.ReadAllText(Path.Combine(root, "injury_risk.json")));
            var mech = InjuryDatabase.LoadMechanisms();
            var db = InjuryDatabase.Load();
            uint seed = (uint)_p.Seed;
            string mechanism = _p.MechanismId;
            if (Scenario)
            {
                int i = rig.Humans.FindIndex(x => x.Rd == rd);
                if (i < 0) return new string[0];
                seed = (uint)(_p.Seed + 7919 * i);
                mechanism = rig.Humans[i].MechanismId;
            }
            var measurements = InjuryRisk.Calibrate(raw, InjuryRisk.Usable(LoadCalibration(), mechanism));
            var setup = new CrashSetup { MechanismId = mechanism, Male = _p.Male, Age = _p.Age, Weight_kg = _p.Mass_kg, Height_cm = _p.Height_m * 100,
                                         Belted = BeltApplies && _p.Belted, Variants = Variants };
            var res = InjuryRisk.BuildScenario(risk, mech, db.All, measurements, setup, seed);
            return res.Scenario.injuries.Select(x => x.injuryId).ToList();
        }

        void OnMeasured(List<CrashMeasurement> raw)
        {
            if (Scenario) { ShowScenarioResult(); return; }
            var stored = LoadCalibration(); var cal = InjuryRisk.Usable(stored, _p.MechanismId);
            var measurements = InjuryRisk.Calibrate(raw, cal);
            string root = InjuryDatabase.Root;
            var risk = JsonUtility.FromJson<InjuryRiskDatabaseFile>(File.ReadAllText(Path.Combine(root, "injury_risk.json")));
            var mech = InjuryDatabase.LoadMechanisms();
            var db = InjuryDatabase.Load();
            var mechDef = mech.mechanisms.FirstOrDefault(x => x.id == _p.MechanismId);
            var setup = new CrashSetup
            {
                MechanismId = _p.MechanismId, Male = _p.Male, Age = _p.Age, Weight_kg = _p.Mass_kg, Height_cm = _p.Height_m * 100,
                Belted = BeltApplies && _p.Belted, Variants = Variants,
                Unrestrained = BeltApplies && !_p.Belted, Speed_kmh = (int)_p.Speed_kmh, FallHeight_m = (int)_p.Speed_kmh,
                Rescue_min = mechDef != null ? (int)(Mathf.Round((float)(mechDef.rescueMin + mechDef.rescueMax) / 10f) * 5) : 30
            };
            _lastRescue_min = setup.Rescue_min;
            if (mechDef == null && _p.MechanismId == "pkw_heck")
            {
                // Heckanprall steht nicht in mechanisms.json (kein Zufallsszenario): Text hier, Fahrzeug frei zugänglich (Rettung 10 min, Annahme)
                setup.Rescue_min = 10;
                string desc = Data.ScenarioGenerator.FillTemplate("{age}-jährige{r} PKW-{driver}, Heckanprall (Auffahrunfall) im stehenden Fahrzeug, Δv ca. {speed} km/h, {belt}. Rettungszeit ca. {rescue} min.",
                                                                  setup.Age, setup.Male, setup.Unrestrained, setup.Speed_kmh, setup.FallHeight_m, setup.Rescue_min);
                _lastRescue_min = setup.Rescue_min;
                _result = InjuryRisk.BuildScenario(risk, mech, db.All, measurements, setup, (uint)_p.Seed, null, "Crash: PKW-Heckanprall", desc);
            }
            else _result = InjuryRisk.BuildScenario(risk, mech, db.All, measurements, setup, (uint)_p.Seed);
            Colorize();

            var sb = new StringBuilder();
            sb.AppendLine("<b>Messwerte und Verletzungsrisiko</b>" + (cal != null ? $" <size=80%>(kalibriert {cal.calibratedAt})</size>" : stored != null && !string.IsNullOrEmpty(stored.calibratedAt) && stored.modelVersion != InjuryRisk.ModelVersion ? $" <size=80%>(Kalibrierung vom {stored.calibratedAt} nicht verwendet: Modell seitdem geändert)</size>" : " <size=80%>(unkalibriert)</size>"));
            foreach (var r in _result.Risks)
            {
                string limit = r.Metric.limit > 0 ? $" <size=80%>(Grenzwert {r.Metric.limit:0.#}{Unit(r.Metric)}, {r.Metric.limitSource})</size>" : "";
                string adj = string.IsNullOrEmpty(r.Note) ? "" : $" <size=80%><color=#F59E3B>[{r.Note}]</color></size>";
                sb.AppendLine($"{r.Metric.label}: <b>{r.Value:0.#}{Unit(r.Metric)}</b> → {r.Metric.ais} {r.Probability:P0}{adj}{limit}");
            }
            var headS = rig.Ragdoll.Sensors.FirstOrDefault(x => x.name == "Kopf" && x.PeakPartner != null);
            if (headS != null)
                sb.AppendLine($"<size=80%>Härtester Kopfkontakt: {headS.PeakPartner} ({headS.PeakImpulse_Ns / Mathf.Max(1e-4f, (float)headS.Dt_s) / 1000:0.0} kN, {(headS.PeakPartnerSoft ? "nachgiebig" : "starr")})</size>");
            // Diagnose ins Protokoll (Editor.log): Verlauf der Kopfbeschleunigung um die Spitze, härtester Kontakt je Segment
            {
                var dg = new StringBuilder("[Diagnose] " + _p.MechanismId + " " + _p.Speed_kmh + " km/h\n");
                foreach (var sn in rig.Ragdoll.Sensors)
                {
                    if (sn.Accel_g.Count == 0) continue;
                    int ip = 0; for (int i = 1; i < sn.Accel_g.Count; i++) if (sn.Accel_g[i] > sn.Accel_g[ip]) ip = i;
                    dg.Append($"{sn.name}: a_max {sn.Accel_g[ip]:0} g bei {ip * sn.Dt_s * 1000:0.0} ms, Kontakt: {sn.PeakPartner ?? "keiner"} {sn.PeakImpulse_Ns / Mathf.Max(1e-4f, (float)sn.Dt_s) / 1000:0.0} kN {(sn.PeakPartnerSoft ? "nachgiebig" : "starr")}");
                    if (sn.name == "Kopf")
                    {
                        dg.Append(" | Verlauf:");
                        for (int i = Mathf.Max(0, ip - 12); i < Mathf.Min(sn.Accel_g.Count, ip + 13); i++) dg.Append($" {sn.Accel_g[i]:0}");
                        if (rig.DebugTrace != null)
                            for (int i = Mathf.Max(0, ip - 6); i < Mathf.Min(rig.DebugTrace.Count, ip + 5); i++) dg.Append("\n   " + rig.DebugTrace[i]);
                    }
                    dg.Append('\n');
                }
                Debug.Log(dg.ToString());
            }
            var lat = measurements.FirstOrDefault(x => x.metric == "Abdomen.lateral");
            if (lat != null && Mathf.Abs((float)lat.value) > 0.2f)
                sb.AppendLine($"Rumpfanprall überwiegend von {(lat.value < 0 ? "links" : "rechts")}");
            var organLoad = rig.LastAbdomenLoad;
            if (organLoad != null && organLoad.PeakCompression > 0.01)
            {
                sb.AppendLine();
                sb.AppendLine($"<b>Organbelastung</b> <size=80%>(Bauch {(organLoad.Lateral ? "seitlich" : "frontal")} um {organLoad.PeakDeflection_m * 1000:0} mm = {organLoad.PeakCompression:P0} eingedrückt, Dehnrate {organLoad.StrainRate_per_s:0.#}/s)</size>");
                foreach (var o in organLoad.Organs.Where(x => x.Exposure > 0))
                    sb.AppendLine($"{o.Organ.label}: Dehnung {o.Strain:P0} von {o.FailureStrain:P0} bis zum Riss → {o.Probability:P0}");
            }
            _crashMarks = GenerateMarks(BeltApplies && _p.Belted);
            OpenTears(_crashMarks);
            if (_crashMarks.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("<b>Sichtbare Verletzungszeichen</b> <size=80%>(aus Kontaktimpuls, Spitzenkraft, Gleiten und Gurtkraft)</size>");
                foreach (var cm in _crashMarks.Take(8)) sb.AppendLine(cm.Finding);
                if (_crashMarks.Count > 8) sb.AppendLine($"… und {_crashMarks.Count - 8} weitere");
            }
            if (rig.VehicleReport != null)
            {
                sb.AppendLine();
                sb.AppendLine("<b>Fahrzeug</b>");
                sb.AppendLine(rig.VehicleReport());
            }
            string glass = rig.GlassReport();
            if (glass.Length > 0)
            {
                sb.AppendLine();
                sb.AppendLine("<b>Ereignisse</b> <size=80%>(Scheiben: vorn Verbundglas, sonst Einscheibensicherheitsglas; sichtbare Frakturen)</size>");
                sb.Append(glass);
            }
            sb.AppendLine();
            sb.AppendLine("<b>Wahrscheinlichkeit je Verletzung</b>");
            foreach (var kv in _result.InjuryProbability.OrderByDescending(x => x.Value).Where(x => x.Value >= 0.01))
                sb.AppendLine($"{db.Get(kv.Key).name}: {kv.Value:P0}");
            sb.AppendLine();
            sb.AppendLine("<size=80%>Welche Verletzungen gewürfelt wurden, zeigt erst der Schockraum. Werte aus einem starren Ragdoll — qualitativ, nicht mit Crashtest-Dummys vergleichbar.</size>");
            resultText.text = sb.ToString();
            if (toTraumaRoomButton) toTraumaRoomButton.SetActive(true);
            if (_replayButton) _replayButton.SetActive(true);
        }

        List<Anatomy.CrashMark> _crashMarks = new List<Anatomy.CrashMark>();
        List<Anatomy.DamageStamp> _damage = new List<Anatomy.DamageStamp>();

        /// <summary>Hautschäden der Gewalt-Sandbox löschen (neuer Körper).</summary>
        public void ClearSkinDamage() { _damage.Clear(); if (rig.Ragdoll?.Skin != null) Anatomy.SkinDamageView.Apply(rig.Ragdoll.Skin, _damage); }

        /// <summary>Hautschäden als Formen für den Haut-Shader (Ragdoll sofort, Schockraum beim Wechsel). Gewalt: Würfe sammeln sich,
        /// frühere sind von Anfang an sichtbar.</summary>
        void UpdateSkinDamage(Anatomy.CrashMarkRules rules, List<Anatomy.ContactSummary> contacts, bool belted)
        {
            if (!Anatomy.AnatomyBuilder.Available || rig.Ragdoll?.Skin == null) return;
            var data = Anatomy.AnatomyBuilder.Load();
            float scale = _p.Height_m / data.Header.modelHeight;
            List<Anatomy.DamageStamp> fresh;
            try { fresh = Anatomy.SkinDamage.FromCrash(data, rules, contacts, belted ? rig.ShoulderBeltImpulse_Ns : 0, belted ? rig.LapBeltImpulse_Ns : 0, scale); }
            catch (System.Exception e) { Debug.LogWarning("[Haut] Schäden nicht berechnet: " + e.Message); return; }
            // Gurt: der Zeitpunkt der größten Gurtkraft ist nicht gespeichert — mit dem Aufprall erscheinen lassen
            foreach (var st in fresh) if (st.Kind == Anatomy.DamageKind.Belt) st.Time_s = rig.CrashStart + 0.03f;
            if (Gewalt) { foreach (var old in _damage) old.Time_s = -1; _damage.AddRange(fresh); }
            else _damage = fresh;
            _damage = Anatomy.SkinDamage.Limit(_damage);
            Anatomy.SkinDamageView.Apply(rig.Ragdoll.Skin, _damage);
            var skinMat = rig.Ragdoll.Skin.sharedMaterials.Length > 0 ? rig.Ragdoll.Skin.sharedMaterials[0] : null;
            Debug.Log($"[Haut] {_damage.Count} Hautschäden: " + string.Join(", ", _damage.GroupBy(x => x.Kind).Select(g => $"{g.Key} {g.Count()}")) +
                      $" — Shader {(skinMat != null ? skinMat.shader.name : "?")}, Wiedergabe {rig.PlaybackTime:0.000} s" +
                      string.Concat(_damage.Take(3).Select(d => $"\n  {d.Kind} {d.Segment} t {d.Time_s:0.000} s, P0 ({d.P0[0]:0.000}, {d.P0[1]:0.000}, {d.P0[2]:0.000}), n ({d.Normal[0]:0.0}, {d.Normal[1]:0.0}, {d.Normal[2]:0.0}), Breite {d.HalfWidth * 2 * scale * 100:0.0} cm, Fenster {d.Window * scale * 100:0.0} cm")));
        }

        /// <summary>Platzwunden der Zeichen in der Haut der Ragdoll wirklich öffnen (Wundwände bis auf den Knochen).</summary>
        public void OpenTears(IEnumerable<Anatomy.CrashMark> marks)
        {
            var state = rig.Ragdoll?.Skin != null ? rig.Ragdoll.Skin.GetComponent<Anatomy.SkinCutState>() : null;
            if (state == null) return;
            var model = VesselModel();
            var severed = new List<string>();
            foreach (var m in marks)
                if (m.Tear != null && state.Open(m.Tear))
                {
                    m.Finding += state.SeveredText();
                    var labels = state.SeveredLabels();
                    severed.AddRange(labels);
                    var mapped = ImpactModel.FromSeveredVessels(model, labels, _ => 1);
                    if (mapped.Count > 0 && m.Mark != null) { m.Mark.injuryId = mapped[0].InjuryId; m.Mark.bleeding = true; }
                }
            AddVesselInjuries(model, severed);
        }

        ImpactModelFile _vesselModel;
        /// <summary>Rettungszeit des zuletzt aufgebauten Szenarios (min) — für nachträglich ergänzte Verletzungen.</summary>
        int _lastRescue_min = 30;
        ImpactModelFile VesselModel()
        {
            if (_vesselModel != null) return _vesselModel;
            var f = Path.Combine(InjuryDatabase.Root, "impact_model.json");
            return _vesselModel = File.Exists(f) ? JsonUtility.FromJson<ImpactModelFile>(File.ReadAllText(f)) : null;
        }

        /// <summary>
        /// Gefäße, die eine aufgeplatzte Wunde durchtrennt, bluten auch nach einem Unfall: die passende Verletzung kommt mit
        /// Schweregrad = Ruhedurchfluss / Grundrate ins Szenario (wenn sie nicht schon darin ist).
        /// </summary>
        void AddVesselInjuries(ImpactModelFile model, List<string> severed)
        {
            if (_result?.Scenario?.injuries == null || severed.Count == 0) return;
            var db = InjuryDatabase.Load();
            System.Func<string, double> baseRate = id =>
            {
                try { return db.Get(id).effects.Where(e => e.effectType == "Hemorrhage").Select(e => e.baseRate_mL_min).DefaultIfEmpty(0).Max(); }
                catch (KeyNotFoundException) { return 0; }
            };
            var add = new List<ScenarioInjury>();
            foreach (var d in ImpactModel.FromSeveredVessels(model, severed, baseRate))
            {
                if (_result.Scenario.injuries.Any(x => x.injuryId == d.InjuryId) || add.Any(x => x.injuryId == d.InjuryId)) continue;
                add.Add(new ScenarioInjury { injuryId = d.InjuryId, severity = ScenarioGenerator.Round2(Math.Max(0.1, Math.Min(1, d.Severity))), onsetTime_s = 0 });
                _result.InjuryProbability[d.InjuryId] = 1;
                Debug.Log($"[Wunde] {d.InjuryId} ({d.Reason})");
            }
            // Mit Kriterien und präklinischem Blutverlust für dieselbe Rettungszeit wie beim Aufbau des Szenarios
            var defs = db.All.ToDictionary(x => x.id);
            ScenarioGenerator.AddInjuries(_result.Scenario, add, defs, InjuryDatabase.LoadMechanisms(), _lastRescue_min);
        }

        /// <summary>Zeichen aus den Kontakten der Messaufnehmer (crash_marks.json); leer ohne Daten oder ohne Anatomiemodell.</summary>
        List<Anatomy.CrashMark> GenerateMarks(bool belted)
        {
            string path = Path.Combine(InjuryDatabase.Root, "crash_marks.json");
            if (!File.Exists(path) || rig.Ragdoll == null) return new List<Anatomy.CrashMark>();
            var rules = JsonUtility.FromJson<Anatomy.CrashMarkRules>(File.ReadAllText(path));
            var header = Anatomy.AnatomyBuilder.Available ? Anatomy.AnatomyBuilder.Load().Header : null;
            var contacts = new List<Anatomy.ContactSummary>();
            foreach (var sensor in rig.Ragdoll.Sensors)
            {
                if (!sensor.HasModelFrame) continue;
                // Unfallopfer tragen Schuhe: keine Schürf- und Prellmarken an den Füßen (Annahme). In der Gewalt-Sandbox ist der Körper nackt
                if (!Gewalt && sensor.ModelSegment != null && sensor.ModelSegment.StartsWith("Fuß")) continue;
                foreach (var kv in sensor.Contacts)
                {
                    var c = kv.Value;
                    if (c.Impulse_Ns <= 0 || !sensor.ToModel(sensor.transform.TransformPoint(c.BestPointLocal), out var pt, out var inside)) continue;
                    string seg = sensor.ModelSegment;
                    string region = Anatomy.SkinMarks.ExamRegion(header != null ? header.segments.FirstOrDefault(x => x.name == seg)?.region ?? sensor.Region : sensor.Region);
                    float[] slideDir = null;
                    if (c.SlideVecLocal.sqrMagnitude > 1e-12f && sensor.ToModelDirection(sensor.transform.TransformDirection(c.SlideVecLocal), out var sd))
                        slideDir = new[] { sd.x, sd.y, sd.z };
                    float[] partnerAxis = null;
                    if (c.PartnerAxisLocal.sqrMagnitude > 1e-6f && sensor.ToModelDirection(sensor.transform.TransformDirection(c.PartnerAxisLocal), out var pa))
                        partnerAxis = new[] { pa.x, pa.y, pa.z };
                    contacts.Add(new Anatomy.ContactSummary
                    {
                        Segment = seg, Region = region, Surface = kv.Key, Impulse_Ns = c.Impulse_Ns, PeakForce_N = c.PeakForce_N, MaxSlide_m_s = c.MaxSlide_m_s,
                        ModelPoint = new[] { pt.x, pt.y, pt.z }, ModelInside = new[] { inside.x, inside.y, inside.z },
                        Time_s = (Gewalt ? 0 : rig.CrashStart) + c.BestTime_s,   // Gewalt misst ab t = 0, die übrigen ab dem Aufprall
                        SlideDistance_m = c.SlideDistance_m, SlideDir = slideDir, PartnerAxis = partnerAxis
                    });
                }
            }
            // Sternum und Thorax sind zwei Körper: zusammenfassen, stärkster Ort zählt
            var merged = contacts.GroupBy(c => c.Segment + "|" + c.Surface).Select(g =>
            {
                var best = g.OrderByDescending(x => x.Impulse_Ns).First();
                best.Impulse_Ns = g.Sum(x => x.Impulse_Ns); best.PeakForce_N = g.Max(x => x.PeakForce_N); best.MaxSlide_m_s = g.Max(x => x.MaxSlide_m_s);
                best.SlideDistance_m = g.Max(x => x.SlideDistance_m);
                return best;
            }).ToList();
            UpdateSkinDamage(rules, merged, belted);
            if (rules.gapeAlongLanger > 0) Anatomy.SkinCutState.GapeAlongLanger = rules.gapeAlongLanger;
            // Platzwunden: Abstand zum Knochen aus dem Anatomiemodell, Kante aus der Kontaktfläche des Gegenstands (objects.json)
            var anatomy = Anatomy.AnatomyBuilder.Available ? Anatomy.AnatomyBuilder.Load() : null;
            System.Func<float[], float[], Anatomy.TissueColumn> tissue = null;
            if (anatomy != null) tissue = (pt, dir) => Anatomy.TissueColumn.Sample(anatomy, Anatomy.StabChannel.SkinEntry(anatomy, pt, dir), dir, 0.12);
            var objFile = Path.Combine(InjuryDatabase.Root, "objects.json");
            var objs = File.Exists(objFile) ? JsonUtility.FromJson<SandboxObjectFile>(File.ReadAllText(objFile)) : null;
            System.Func<string, double> area = surf =>
            {
                if (objs?.objects == null || surf == null || !surf.StartsWith("object:")) return 0;
                var o = objs.objects.FirstOrDefault(x => "object:" + x.id == surf);
                return o != null ? o.contactArea_cm2 : 0;
            };
            System.Func<string, float[]> axis = seg =>
            {
                var sg = header?.segments.FirstOrDefault(x => x.name == seg);
                return sg?.joint != null && sg.end != null ? new[] { sg.end[0] - sg.joint[0], sg.end[1] - sg.joint[1], sg.end[2] - sg.joint[2] } : null;
            };
            var marks = Anatomy.CrashMarks.Generate(rules, merged, belted ? rig.ShoulderBeltImpulse_Ns : 0, belted ? rig.LapBeltImpulse_Ns : 0, tissue, area, axis);
            marks.AddRange(rig.GlassMarks(rig.Ragdoll));   // Glaswürfel einer zerfallenen Seitenscheibe
            return marks;
        }

        static string Unit(RiskMetric m) => string.IsNullOrEmpty(m.unit) ? "" : " " + m.unit;

        /// <summary>Körperteile nach höchstem Risiko ihrer Region einfärben (grün → gelb → rot).</summary>
        void Colorize()
        {
            var byRegion = _result.Risks.GroupBy(r => r.Metric.region).ToDictionary(g => g.Key, g => g.Max(r => r.Probability));
            _heat.Clear();
            foreach (var s in rig.Ragdoll.Sensors)
            {
                double p = byRegion.TryGetValue(s.Region, out double q) ? q : 0;
                _heat[s.name] = p < 0.5 ? Color.Lerp(new Color(0.3f, 0.75f, 0.4f), new Color(0.95f, 0.8f, 0.2f), (float)p * 2)
                                        : Color.Lerp(new Color(0.95f, 0.8f, 0.2f), new Color(0.85f, 0.15f, 0.15f), (float)(p - 0.5) * 2);
            }
            ShowHeatView(_heatView);
        }

        readonly Dictionary<string, Color> _heat = new Dictionary<string, Color>();
        bool _heatView;   // aus: Haut mit sichtbaren Brüchen und Wunden; an: Segmente nach Risiko eingefärbt (Taste H)

        /// <summary>Zwischen Haut (Brüche, Fehlstellungen sichtbar) und Risikofarben der Segmente umschalten.</summary>
        void ShowHeatView(bool on)
        {
            _heatView = on;
            if (rig == null || rig.Ragdoll == null) return;
            bool heat = on && _heat.Count > 0;
            if (rig.Ragdoll.Skin) rig.Ragdoll.Skin.forceRenderingOff = heat;   // nicht enabled, siehe CrashRig.SetVisible
            else heat = _heat.Count > 0;   // Ragdoll aus Grundkörpern: es gibt nur die Segmente
            foreach (var kv in rig.Ragdoll.Heat)
            {
                if (kv.Value == null) continue;
                if (heat && _heat.TryGetValue(kv.Key, out var c)) rig.Ragdoll.ShowHeat(kv.Key, c);
                else if (rig.Ragdoll.Skin) kv.Value.enabled = false;
            }
        }

        // ---------------------------------------------------------------- Kamera

        UI.OrbitCamera _orbit;

        /// <summary>
        /// Gleiche Kamerasteuerung wie im Schockraum (rechte Maus drehen, Mausrad zoomen, WASD/Q/E verschieben,
        /// F zurück), der Blickpunkt folgt dem Becken des Ragdolls. Gilt auch für ältere Szenen ohne OrbitCamera.
        /// </summary>
        UI.OrbitCamera Orbit()
        {
            if (_orbit != null || cam == null) return _orbit;
            _orbit = cam.GetComponent<UI.OrbitCamera>();
            if (_orbit == null) _orbit = cam.gameObject.AddComponent<UI.OrbitCamera>(); // kein ??: Unity-„Fake-null“ im Editor
            _orbit.SetRoom(new Bounds(new Vector3(0, 50.15f, 0), new Vector3(400, 100, 400))); // nur: nicht unter den Boden
            _orbit.MaxDistance = 15f;
            return _orbit;
        }

        /// <summary>Ausgangsansicht je Mechanismus: seitlich auf den Aufprall bzw. von der Seite auf den Insassen.</summary>
        Vector3 _camOffset;

        void ApplyCameraPreset()
        {
            var o = Orbit();
            if (o == null) return;
            bool standing = Gewalt && _impact != null && _impact.StandingChoice;
            Vector3 offset = Scenario ? new Vector3(-6f, 7f, -6f)
                           : _p.MechanismId == "pkw_seite" ? new Vector3(0.4f, 1.4f, 3.2f)
                           : standing ? new Vector3(2.4f, 0.35f, 0.9f)
                           : Gewalt ? new Vector3(2.0f, 1.8f, 0.3f) : new Vector3(3.4f, 1.1f, 0.6f);
            // Ein Fahrzeug fährt auf die Person zu: seitlich zur Fahrtrichtung stehen, sonst verdeckt es den Anprall
            // und die Kamera landet am Ende im Fahrzeug
            var d = rig != null ? rig.OpponentTravel : Vector3.zero;
            if (d.sqrMagnitude > 0.5f) offset = Vector3.Cross(Vector3.up, d) * 4.2f + d * 1.2f + Vector3.up * 1.5f;
            if ((offset - _camOffset).sqrMagnitude < 1e-4f) return;   // nur bei anderer Lage neu ausrichten — eigene Ansicht bleibt
            _camOffset = offset;
            o.ConfigureFromOffset(new Vector3(0, standing ? 1.0f : 0.2f, 0), offset);   // stehend: Blick auf Brusthöhe
        }

        /// <summary>Ansicht neu ausrichten (Gewalt-Sandbox: liegend/stehend gewechselt).</summary>
        public void RefreshCamera() => ApplyCameraPreset();

        void Update()
        {
            var o = Orbit();
            if (o != null && rig != null) o.Follow(Gewalt ? null : rig.CameraTarget); // nach jedem Neuaufbau neu anhängen; Gewalt: feste Ansicht zum Zielen
            PlaybackKeys();
            if (_pending != null && !Busy) { var a = _pending; _pending = null; a(); }
        }

        /// <summary>Wiedergabe: Leertaste Pause, Komma/Punkt spulen (±5 ms, mit Umschalt ±50 ms), R wiederholen.</summary>
        void PlaybackKeys()
        {
            if (rig == null) return;
            bool space, back, fwd, replay, shift, heat;
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return;
            space = kb.spaceKey.wasPressedThisFrame; back = kb.commaKey.wasPressedThisFrame; fwd = kb.periodKey.wasPressedThisFrame;
            replay = kb.rKey.wasPressedThisFrame; heat = kb.hKey.wasPressedThisFrame; shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
#else
            space = Input.GetKeyDown(KeyCode.Space); back = Input.GetKeyDown(KeyCode.Comma); fwd = Input.GetKeyDown(KeyCode.Period);
            replay = Input.GetKeyDown(KeyCode.R); heat = Input.GetKeyDown(KeyCode.H); shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#endif
            if (heat && _heat.Count > 0) ShowHeatView(!_heatView);
            if (replay) { Replay(); return; }
            if (!rig.Playing) return;
            if (space) rig.PlaybackPaused = !rig.PlaybackPaused;
            float stepS = shift ? 0.05f : 0.005f;
            if (back) { rig.PlaybackPaused = true; rig.Seek(-stepS); }
            if (fwd) { rig.PlaybackPaused = true; rig.Seek(stepS); }
            float rel = rig.PlaybackTime - rig.CrashStart;
            string phase = rel < 0 ? (_p.MechanismId == "sturz_hoehe" ? "freier Fall" : Gewalt ? "Flug" : "Anfahrt") : "Aufprall";
            settingsText.text = SettingsText() + $"\n<b>Wiedergabe {phase}: t = {rel * 1000:+0;-0;0} ms</b>" +
                                (rig.PlaybackPaused ? " (Pause)" : "") +
                                "\n<size=80%>Leertaste Pause · , / . spulen (Umschalt: schneller) · R wiederholen · H Risikofarben</size>";
        }
    }
}
