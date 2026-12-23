using System.Collections.Generic;
using System.IO;
using System.Linq;
using NotfallSIM.Core;
using NotfallSIM.Data;
using NotfallSIM.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NotfallSIM.UI
{
    /// <summary>
    /// Hauptmenü: festes Szenario oder Zufallsfall wählen, Physiologie-Modus und CT-Standort einstellen,
    /// Schockraum starten oder zur Unfall-Sandbox wechseln. Die Auswahl entsteht zur Laufzeit aus den Datendateien.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] RectTransform root;

        static readonly Color Bg = new Color(0.05f, 0.07f, 0.09f, 0.94f);
        static readonly Color Option = new Color(0.20f, 0.23f, 0.27f);
        static readonly Color Selected = new Color(0.12f, 0.45f, 0.38f);
        static readonly Color Primary = new Color(0.16f, 0.32f, 0.55f);
        static readonly Color Dim = new Color(0.75f, 0.78f, 0.82f);

        readonly List<(Button button, string key)> _choices = new List<(Button, string)>();
        List<ScenarioDefinition> _scenarios;
        MechanismDatabaseFile _mechanisms;
        string _choice;
        TextMeshProUGUI _brief, _warning;
        Button _modeTextbook, _modeRegistry, _ctRadiology, _ctRoom, _bodyButton, _accessButton, _ageButton, _sexButton;

        // Patient: Altersstufe und Geschlecht (leer = wie im Fall), Ids wie in body_variants.json
        static readonly string[] AgeIds = { "", "kind", "jugendlich", "erwachsen", "aelter" };
        static readonly string[] AgeLabels = { "Wie im Fall", "Kind", "Jugendlich", "Erwachsen", "Älter" };
        static readonly string[] SexIds = { "", "male", "female" };
        static readonly string[] SexLabels = { "Wie im Fall", "Männlich", "Weiblich" };
        static int AgeIndex => System.Math.Max(0, System.Array.IndexOf(AgeIds, SessionSetup.AgeGroup ?? ""));
        static int SexIndex => System.Math.Max(0, System.Array.IndexOf(SexIds, SessionSetup.Sex ?? ""));
        static bool PatientOverridden => AgeIndex > 0 || SexIndex > 0;

        /// <summary>Patient des Falls mit den Einstellungen des Menüs (Vorschau; dieselbe Rechnung wie beim Start).</summary>
        static PatientProfile Preview(PatientProfile src)
        {
            var p = new PatientProfile { sex = src.sex, age = src.age, weight_kg = src.weight_kg, height_cm = src.height_cm,
                                         betaBlocker = src.betaBlocker, initialBloodLoss_mL = src.initialBloodLoss_mL };
            var bv = InjuryDatabase.LoadBodyVariants();
            if (bv != null) BodyVariants.Apply(bv, p, SessionSetup.AgeGroup, SessionSetup.Sex, SessionSetup.BodyBmi);
            else if (SessionSetup.BodyBmi > 0) p.weight_kg = BodyComposition.WeightForBmi(SessionSetup.BodyBmi, p.height_cm);
            return p;
        }

        static string PreviewText(ScenarioDefinition s, PatientProfile pp) =>
            pp.age != s.patient.age || pp.IsMale != s.patient.IsMale
                ? BodyVariants.AdaptDescription(s.description, s.patient.IsMale, pp, s.patient.betaBlocker) : s.description;

        static string OverrideLine()
        {
            var bv = InjuryDatabase.LoadBodyVariants();
            string age = AgeIndex > 0 ? AgeLabels[AgeIndex] : null;
            if (age != null && bv != null)
            {
                var g = System.Array.Find(bv.ageGroups, x => x.id == AgeIds[AgeIndex]);
                if (g != null) age += $" ({g.defaultAge} J.)";
            }
            string sex = SexIndex > 0 ? SexLabels[SexIndex].ToLowerInvariant() : null;
            return string.Join(", ", new[] { age, sex }.Where(x => x != null));
        }
        int _bodyIndex;

        public void Configure(RectTransform uiRoot) => root = uiRoot;

        void Start()
        {
            Time.timeScale = 1;
            _scenarios = Directory.GetFiles(Path.Combine(InjuryDatabase.Root, "scenarios"), "*.json")
                .Select(f => JsonUtility.FromJson<ScenarioDefinition>(File.ReadAllText(f))).OrderBy(s => s.title).ToList();
            _mechanisms = InjuryDatabase.LoadMechanisms();
            _bodyIndex = System.Math.Max(0, System.Array.FindIndex(BodyComposition.BodyTypes, t => t.bmi == SessionSetup.BodyBmi));
            if (Toolkit.UiHost.Available)
            {
                try { BuildToolkit(); return; }
                catch (System.Exception e) { Debug.LogWarning("[Menü] Neue Oberfläche fehlgeschlagen, nutze die alte: " + e); }
            }
            BuildLegacy();
        }

        // ---------------------------------------------------------------- alte Oberfläche (uGUI), Rückfall

        void BuildLegacy()
        {

            var left = RuntimeUi.Panel(root, "Auswahl", Bg);
            RuntimeUi.Place(left, new Vector2(0, 0), new Vector2(0.45f, 1), new Vector2(40, 40), new Vector2(-15, -40));
            RuntimeUi.Column(left, 8, 24);
            RuntimeUi.Label(left, "<b>NotfallSIM</b>", 40, Color.white, 54);
            RuntimeUi.Label(left, "SZENARIO", 16, Dim, 24);
            foreach (var s in _scenarios) AddChoice(left, s.title, "scenario:" + s.id);
            RuntimeUi.Label(left, "ZUFALLSFALL AUS UNFALLMECHANISMUS", 16, Dim, 30);
            foreach (var m in _mechanisms.mechanisms) AddChoice(left, m.label, "random:" + m.id);

            var right = RuntimeUi.Panel(root, "Start", Bg);
            RuntimeUi.Place(right, new Vector2(0.45f, 0), new Vector2(1, 1), new Vector2(15, 40), new Vector2(-40, -40));
            RuntimeUi.Column(right, 10, 24);
            _brief = RuntimeUi.Label(right, "", 22, Color.white, 300);
            RuntimeUi.Label(right, "PHYSIOLOGIE", 16, Dim, 24);
            _modeTextbook = RuntimeUi.Button(right, "Lehrbuch (ATLS-Schockklassen)", Option, () => { SessionSetup.Mode = PhysiologyMode.Textbook; Refresh(); });
            _modeRegistry = RuntimeUi.Button(right, "Realität (Registerdaten, individuelle Streuung)", Option, () => { SessionSetup.Mode = PhysiologyMode.Registry; Refresh(); });
            RuntimeUi.Label(right, "CT-STANDORT", 16, Dim, 24);
            _ctRadiology = RuntimeUi.Button(right, "Radiologie (Transport nötig)", Option, () => { SessionSetup.CtInTraumaRoom = false; Refresh(); });
            _ctRoom = RuntimeUi.Button(right, "Im Schockraum", Option, () => { SessionSetup.CtInTraumaRoom = true; Refresh(); });
            RuntimeUi.Label(right, "KÖRPERBAU", 16, Dim, 24);
            _bodyButton = RuntimeUi.Button(right, "", Option, () =>
            {
                _bodyIndex = (_bodyIndex + 1) % BodyComposition.BodyTypes.Length;
                SessionSetup.BodyBmi = BodyComposition.BodyTypes[_bodyIndex].bmi;
                Refresh();
            });
            _accessButton = RuntimeUi.Button(right, "", Option, () => { SessionSetup.NoPrehospitalAccess = !SessionSetup.NoPrehospitalAccess; Refresh(); });
            RuntimeUi.Label(right, "PATIENT", 16, Dim, 24);
            _ageButton = RuntimeUi.Button(right, "", Option, () => { SessionSetup.AgeGroup = AgeIds[(AgeIndex + 1) % AgeIds.Length]; Refresh(); });
            _sexButton = RuntimeUi.Button(right, "", Option, () => { SessionSetup.Sex = SexIds[(SexIndex + 1) % SexIds.Length]; Refresh(); });
            _bodyIndex = System.Math.Max(0, System.Array.FindIndex(BodyComposition.BodyTypes, t => t.bmi == SessionSetup.BodyBmi));
            RuntimeUi.Label(right, "", 10, Dim, 12);
            RuntimeUi.Button(right, "Schockraum starten", Selected, StartTraumaRoom, 60, 26);
            RuntimeUi.Button(right, "Unfall-Sandbox (Ragdoll-Crash)", Primary, () =>
            {
                // gewählten Zufallsfall-Mechanismus in der Sandbox vorwählen (vorher startete sie immer mit PKW frontal)
                string m = _choice != null && _choice.StartsWith("random:") ? _choice.Substring(7) : null;
                SessionSetup.SandboxMechanism = m == "messerangriff" ? "gewalt" : m;
                Load(SessionSetup.CrashScene);
            }, 56, 22);
            _warning = RuntimeUi.Label(right, "", 18, new Color(1f, 0.48f, 0.44f), 50);
            RuntimeUi.Label(right, "<size=80%>Experimentelles Lernwerkzeug, kein Medizinprodukt. Werte aus einem vereinfachten, literaturgestützten Modell im Entwurfsstatus.\n<size=70%>Anatomie: BodyParts3D, © The Database Center for Life Science, CC BY-SA 2.1 Japan (bearbeitet).</size></size>", 16, Dim, 84);

            _choice = _choices.Count > 0 ? _choices[0].key : null;
            Refresh();
        }

        // ---------------------------------------------------------------- neue Oberfläche (UI Toolkit, Entwurf 16.12.2026)

        UnityEngine.UIElements.VisualElement _detail, _cases, _mechTiles;
        UnityEngine.UIElements.Label _warnTk, _bodyValue;
        readonly List<(UnityEngine.UIElements.VisualElement el, string key, string cls)> _tkChoices = new List<(UnityEngine.UIElements.VisualElement, string, string)>();

        void BuildToolkit()
        {
            // alte Leinwand der Szene ausblenden — nicht deaktivieren: an ihr hängt dieses Skript
            var oldCanvas = root != null ? root.GetComponent<Canvas>() : null;
            if (oldCanvas != null) oldCanvas.enabled = false;
            var ns = Toolkit.UiHost.Create(null, "Hauptmenü (neu)");

            // Kopfzeile
            var header = Toolkit.Ui.Row(ns, "ns-header");
            var logo = Toolkit.Ui.Div(header, "ns-logo");
            Toolkit.Ui.Text(logo, "+", "ns-logo-cross");
            Toolkit.Ui.Text(header, "NotfallSIM", "ns-h2");
            Toolkit.Ui.Text(header, "Polytrauma-Simulator für den Schockraum", "ns-header-sub");
            Toolkit.Ui.Div(header, "ns-spacer");
            UnityEngine.UIElements.Button gfx = null;
            gfx = Toolkit.Ui.Button(header, "", () => { NotfallSIM.Rendering.GraphicsQuality.Cycle(); gfx.text = GfxLabel; });
            gfx.text = GfxLabel;
            Toolkit.Ui.Button(header, "Unfall-Sandbox", OpenSandbox);

            // Inhalt: Fälle links, ausgewählter Fall rechts
            var main = Toolkit.Ui.Row(ns);
            main.style.flexGrow = 1; main.style.paddingLeft = 32; main.style.paddingRight = 32; main.style.paddingTop = 28; main.style.paddingBottom = 28;

            var left = new UnityEngine.UIElements.ScrollView(UnityEngine.UIElements.ScrollViewMode.Vertical);
            left.style.width = 540; left.style.flexShrink = 0; left.style.marginRight = 24;
            main.Add(left);
            Toolkit.Ui.Section(left, "Fälle");
            _cases = Toolkit.Ui.Div(left);
            foreach (var sc in _scenarios)
            {
                string key = "scenario:" + sc.id;
                var card = Toolkit.Ui.Row(_cases, "ns-card");
                card.RegisterCallback<UnityEngine.UIElements.ClickEvent>(_ => { _choice = key; RefreshToolkit(); });
                var body = Toolkit.Ui.Div(card, "ns-card-body");
                Toolkit.Ui.Text(body, sc.title, "ns-card-title");
                Toolkit.Ui.Text(body, PatientLine(sc), "ns-card-sub");
                if (!string.IsNullOrEmpty(sc.focus)) Toolkit.Ui.Text(card, sc.focus, "ns-tag");
                _tkChoices.Add((card, key, "ns-card--selected"));
            }
            Toolkit.Ui.Gap(left, 14);
            Toolkit.Ui.Section(left, "Zufallsfall aus Unfallmechanismus");
            _mechTiles = Toolkit.Ui.Row(left);
            _mechTiles.style.flexWrap = UnityEngine.UIElements.Wrap.Wrap;
            int mi = 0;
            foreach (var m in _mechanisms.mechanisms)
            {
                string key = "random:" + m.id;
                var t = new UnityEngine.UIElements.Button(() => { _choice = key; RefreshToolkit(); }) { text = m.label };
                t.AddToClassList("ns-tile");
                if (++mi % 3 == 0) t.AddToClassList("ns-tile--last");
                _mechTiles.Add(t);
                _tkChoices.Add((t, key, "ns-tile--selected"));
            }

            var right = Toolkit.Ui.Div(main, "ns-panel");
            right.style.flexGrow = 1;
            _detail = new UnityEngine.UIElements.ScrollView(UnityEngine.UIElements.ScrollViewMode.Vertical);
            _detail.AddToClassList("ns-scroll");
            _detail.style.flexGrow = 1; _detail.style.flexBasis = 0;
            right.Add(_detail);

            // Einstellungen für den Durchlauf
            Toolkit.Ui.Div(right, "ns-divider");
            var grid1 = Toolkit.Ui.Row(right); grid1.style.marginBottom = 16;
            var a = Toolkit.Ui.Segmented(grid1, "Physiologie", new[] { "Lehrbuch (ATLS)", "Realität (Register)" },
                () => SessionSetup.Mode == PhysiologyMode.Textbook ? 0 : 1, i => SessionSetup.Mode = i == 0 ? PhysiologyMode.Textbook : PhysiologyMode.Registry);
            var b = Toolkit.Ui.Segmented(grid1, "CT-Standort", new[] { "Radiologie (Transport)", "Im Schockraum" },
                () => SessionSetup.CtInTraumaRoom ? 1 : 0, i => SessionSetup.CtInTraumaRoom = i == 1);
            Half(a.Root, true); Half(b.Root, false);
            var grid2 = Toolkit.Ui.Row(right); grid2.style.marginBottom = 20;
            var bodyBox = Toolkit.Ui.Div(grid2);
            _bodyValue = Toolkit.Ui.Stepper(bodyBox, "Körperbau", () => StepBody(-1), () => StepBody(1));
            var c = Toolkit.Ui.Segmented(grid2, "Präklinischer Zugang", new[] { "Liegt", "Keiner – im Schockraum legen" },
                () => SessionSetup.NoPrehospitalAccess ? 1 : 0, i => SessionSetup.NoPrehospitalAccess = i == 1);
            Half(bodyBox, true); Half(c.Root, false);
            var grid3 = Toolkit.Ui.Row(right); grid3.style.marginBottom = 20;
            var ageSeg = Toolkit.Ui.Segmented(grid3, "Altersstufe", AgeLabels, () => AgeIndex, i => { SessionSetup.AgeGroup = AgeIds[i]; RefreshToolkit(); });
            var sexSeg = Toolkit.Ui.Segmented(grid3, "Geschlecht", SexLabels, () => SexIndex, i => { SessionSetup.Sex = SexIds[i]; RefreshToolkit(); });
            ageSeg.Root.style.flexGrow = 3; ageSeg.Root.style.flexBasis = 0; ageSeg.Root.style.marginRight = 24;
            sexSeg.Root.style.flexGrow = 2; sexSeg.Root.style.flexBasis = 0;

            var actions = Toolkit.Ui.Row(right);
            actions.style.alignItems = UnityEngine.UIElements.Align.Center;
            Toolkit.Ui.Button(actions, "▶  Schockraum starten", StartTraumaRoom, "ns-btn--primary");
            Toolkit.Ui.Button(actions, "Fall in der Unfall-Sandbox erzeugen", OpenSandbox, "ns-btn--large").style.marginLeft = 12;
            Toolkit.Ui.Div(actions, "ns-spacer");
            var note = Toolkit.Ui.Text(actions, "Lernsimulation, kein Medizinprodukt\nAnatomie: BodyParts3D, CC BY-SA 2.1 JP", "ns-faint");
            note.style.unityTextAlign = TextAnchor.MiddleRight;
            _warnTk = Toolkit.Ui.Text(right, "", "ns-small");
            _warnTk.style.color = new Color(1f, 0.55f, 0.5f);
            _warnTk.style.marginTop = 8;

            _choice = _scenarios.Count > 0 ? "scenario:" + _scenarios[0].id : (_mechanisms.mechanisms.Length > 0 ? "random:" + _mechanisms.mechanisms[0].id : null);
            RefreshToolkit();
        }

        static string GfxLabel => "Grafik: " + NotfallSIM.Rendering.GraphicsQuality.Labels[(int)NotfallSIM.Rendering.GraphicsQuality.Current];

        static void Half(UnityEngine.UIElements.VisualElement e, bool first)
        {
            e.style.flexGrow = 1; e.style.flexBasis = 0;
            if (first) e.style.marginRight = 24;
        }

        void StepBody(int d)
        {
            int n = BodyComposition.BodyTypes.Length;
            _bodyIndex = ((_bodyIndex + d) % n + n) % n;
            SessionSetup.BodyBmi = BodyComposition.BodyTypes[_bodyIndex].bmi;
            RefreshToolkit();
        }

        static string PatientLine(ScenarioDefinition s) =>
            $"{s.patient.age} J., {(s.patient.sex == "female" ? "weiblich" : "männlich")}, {s.patient.weight_kg:0} kg" + (s.patient.betaBlocker ? " · Betablocker" : "");

        void RefreshToolkit()
        {
            foreach (var c in _tkChoices) Toolkit.Ui.SetSelected(c.el, c.cls, c.key == _choice);
            if (_bodyValue != null) _bodyValue.text = BodyComposition.BodyTypes[_bodyIndex].label;
            _detail.Clear();
            if (_choice == null) return;
            if (_choice.StartsWith("scenario:"))
            {
                var s = _scenarios.First(x => "scenario:" + x.id == _choice);
                var pp = Preview(s.patient);
                double w = pp.weight_kg;
                Toolkit.Ui.Text(_detail, "AUSGEWÄHLTER FALL", "ns-eyebrow");
                Toolkit.Ui.Gap(_detail, 8);
                Toolkit.Ui.Text(_detail, s.title, "ns-h1");
                Toolkit.Ui.Gap(_detail, 10);
                Toolkit.Ui.Text(_detail, PreviewText(s, pp), "ns-text");
                Toolkit.Ui.Gap(_detail, 16);
                var chips = Toolkit.Ui.Row(_detail);
                chips.style.flexWrap = UnityEngine.UIElements.Wrap.Wrap;
                foreach (var ch in new[] { pp.age + " J.", pp.sex == "female" ? "weiblich" : "männlich", $"{w:0.#} kg · {pp.height_cm:0} cm",
                                           BodyComposition.Describe(w, pp.height_cm, pp.age, pp.sex != "female") }
                         .Concat(pp.betaBlocker ? new[] { "Betablocker" } : new string[0])
                         .Concat(PatientOverridden ? new[] { $"Blutvolumen ca. {pp.EstimatedBloodVolume_mL / 1000:0.0} L" } : new string[0]))
                    Toolkit.Ui.Text(chips, ch, "ns-chip");
                Toolkit.Ui.Gap(_detail, 12);
                Toolkit.Ui.Section(_detail, "Lernziele");
                foreach (var g in s.learningGoals ?? new string[0]) Toolkit.Ui.Bullet(_detail, g);
            }
            else
            {
                var m = _mechanisms.mechanisms.First(x => "random:" + x.id == _choice);
                Toolkit.Ui.Text(_detail, "ZUFALLSFALL", "ns-eyebrow");
                Toolkit.Ui.Gap(_detail, 8);
                Toolkit.Ui.Text(_detail, m.label, "ns-h1");
                Toolkit.Ui.Gap(_detail, 10);
                Toolkit.Ui.Text(_detail, "Patient, Verletzungsmuster und präklinischer Blutverlust werden bei jedem Start neu gewürfelt. " +
                                         "Welche Verletzungen vorliegen, zeigt erst das Debriefing — leite sie aus Mechanismus, Untersuchung und Bildgebung ab.", "ns-text");
                if (PatientOverridden)
                {
                    Toolkit.Ui.Gap(_detail, 12);
                    Toolkit.Ui.Text(_detail, "Patient: " + OverrideLine(), "ns-chip");
                }
            }
        }

        void OpenSandbox()
        {
            // gewählten Zufallsfall-Mechanismus in der Sandbox vorwählen
            string m = _choice != null && _choice.StartsWith("random:") ? _choice.Substring(7) : null;
            SessionSetup.SandboxMechanism = m == "messerangriff" ? "gewalt" : m;
            Load(SessionSetup.CrashScene);
        }

        void AddChoice(Transform parent, string label, string key)
        {
            var b = RuntimeUi.Button(parent, label, Option, () => { _choice = key; Refresh(); }, 44, 19);
            _choices.Add((b, key));
        }

        void Refresh()
        {
            foreach (var c in _choices) c.button.GetComponent<Image>().color = c.key == _choice ? Selected : Option;
            _modeTextbook.GetComponent<Image>().color = SessionSetup.Mode == PhysiologyMode.Textbook ? Selected : Option;
            _modeRegistry.GetComponent<Image>().color = SessionSetup.Mode == PhysiologyMode.Registry ? Selected : Option;
            _ctRadiology.GetComponent<Image>().color = !SessionSetup.CtInTraumaRoom ? Selected : Option;
            _ctRoom.GetComponent<Image>().color = SessionSetup.CtInTraumaRoom ? Selected : Option;
            var bodyText = _bodyButton.GetComponentInChildren<TMPro.TMP_Text>();
            if (bodyText != null) bodyText.text = "Körperbau: " + BodyComposition.BodyTypes[_bodyIndex].label + "  (klicken zum Wechseln)";
            _bodyButton.GetComponent<Image>().color = _bodyIndex > 0 ? Selected : Option;
            var accText = _accessButton.GetComponentInChildren<TMPro.TMP_Text>();
            if (accText != null) accText.text = SessionSetup.NoPrehospitalAccess ? "Präklinischer Zugang: keiner – im Schockraum legen" : "Präklinischer Zugang: liegt";
            _accessButton.GetComponent<Image>().color = SessionSetup.NoPrehospitalAccess ? Selected : Option;
            var ageText = _ageButton.GetComponentInChildren<TMPro.TMP_Text>();
            if (ageText != null) ageText.text = "Altersstufe: " + AgeLabels[AgeIndex] + "  (klicken zum Wechseln)";
            _ageButton.GetComponent<Image>().color = AgeIndex > 0 ? Selected : Option;
            var sexText = _sexButton.GetComponentInChildren<TMPro.TMP_Text>();
            if (sexText != null) sexText.text = "Geschlecht: " + SexLabels[SexIndex] + "  (klicken zum Wechseln)";
            _sexButton.GetComponent<Image>().color = SexIndex > 0 ? Selected : Option;

            if (_choice == null) { _brief.text = ""; return; }
            if (_choice.StartsWith("scenario:"))
            {
                var s = _scenarios.First(x => "scenario:" + x.id == _choice);
                var pp = Preview(s.patient);
                double w = pp.weight_kg;
                _brief.text = $"<b>{s.title}</b>\n{PreviewText(s, pp)}\n\n<color=#BFC6CE>{pp.age} J., {(pp.sex == "female" ? "weiblich" : "männlich")}, {w:0.#} kg, {pp.height_cm:0} cm · {BodyComposition.Describe(w, pp.height_cm, pp.age, pp.sex != "female")}" +
                              (pp.betaBlocker ? " · Betablocker" : "") + (PatientOverridden ? $" · Blutvolumen ca. {pp.EstimatedBloodVolume_mL / 1000:0.0} L" : "") + "</color>\n\n<size=85%><b>Lernziele</b>\n• " + string.Join("\n• ", s.learningGoals) + "</size>";
            }
            else
            {
                var m = _mechanisms.mechanisms.First(x => "random:" + x.id == _choice);
                _brief.text = $"<b>Zufallsfall: {m.label}</b>\nPatient, Verletzungsmuster und präklinischer Blutverlust werden bei jedem Start neu gewürfelt. " +
                              "Welche Verletzungen vorliegen, zeigt erst das Debriefing — leite sie aus Mechanismus, Untersuchung und Bildgebung ab." +
                              (PatientOverridden ? "\n\n<color=#BFC6CE>Patient: " + OverrideLine() + "</color>" : "");
            }
        }

        void StartTraumaRoom()
        {
            if (_choice == null) return;
            SessionSetup.Active = true;
            SessionSetup.ScenarioId = _choice.StartsWith("scenario:") ? _choice.Substring(9) : null;
            SessionSetup.RandomMechanism = _choice.StartsWith("random:") ? _choice.Substring(7) : null;
            Load(SessionSetup.TraumaRoomScene);
        }

        void Load(string scene)
        {
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                string msg = $"Szene „{scene}“ fehlt in der Build-Liste. Im Editor: NotfallSIM › Alle Szenen erstellen " +
                             "oder NotfallSIM › Szenen in Build-Liste eintragen.";
                if (_warning != null) _warning.text = msg;
                if (_warnTk != null) _warnTk.text = msg;
                return;
            }
            SceneManager.LoadScene(scene);
        }
    }
}
