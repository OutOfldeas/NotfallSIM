using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NotfallSIM.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Gewalt-Sandbox: Der Körper liegt am Boden oder steht (Knopf „Haltung“). Mit der linken Maus lässt er sich an jedem Körperteil packen, ziehen und schleudern;
    /// alternativ wird ein Gegenstand gewählt und per Klick geworfen, geschlagen bzw. gestochen (Ziel = Klickpunkt) oder
    /// (Wand, Tischkante, Bordstein, Bewehrungsstab) aufgestellt, um den Körper dagegen zu schleudern.
    ///
    /// Hybrid: Ziehen läuft live (normale Physik, starre Kontakte); sobald der Körper losgelassen wird oder ein Gegenstand fliegt,
    /// wird der Aufprall mit nachgiebigem Kontakt und 10 kHz berechnet und abgespielt (<see cref="CrashRig.RunImpact"/>).
    /// Verletzungen sammeln sich über alle Würfe (<see cref="ImpactModel.Evaluate"/>) und gehen in den Schockraum.
    /// </summary>
    public partial class ImpactSandbox : MonoBehaviour
    {
        CrashRig _rig;
        CrashSandbox _host;
        /// <summary>Alle bisher in Wunden durchtrennten Gefäße und Nerven (Anatomiemodell), über die Einwirkungen gesammelt.</summary>
        readonly List<string> _severed = new List<string>();
        Camera _cam;
        ImpactModelFile _model;
        SandboxObjectFile _objects;
        CrashParams _p;

        public bool Active { get; private set; }
        /// <summary>Person steht bei „Neuer Körper“ (sonst Rückenlage).</summary>
        public bool StandingChoice { get; private set; }
        /// <summary>Person steht gerade (bis sie umfällt).</summary>
        public bool Standing => _rig != null && _rig.GewaltStanding;
        SandboxObject _tool;                       // null = Körper ziehen
        readonly Dictionary<string, float> _speed = new Dictionary<string, float>();
        readonly List<BluntContact> _blunt = new List<BluntContact>();
        readonly List<CutResult> _cuts = new List<CutResult>();
        double _maxHic;
        readonly Dictionary<string, double> _maxMeasure = new Dictionary<string, double>();   // höchster Wert je Messgröße über alle Einwirkungen
        readonly List<string> _actions = new List<string>();
        readonly List<Anatomy.CrashMark> _marks = new List<Anatomy.CrashMark>();
        int _run, _stabMarks;
        float _savedFixedDt = -1;
        string _lastSummary = "";

        // Ziehen
        Rigidbody _grabbed, _hand;
        ConfigurableJoint _grabJoint;
        Vector3 _handTarget, _handVel;
        float _grabDepth;
        const float MaxHandSpeed = 25f;

        // UI
        RectTransform _panel;
        readonly Dictionary<string, Image> _toolButtons = new Dictionary<string, Image>();
        static readonly Color ToolColor = new Color(0.22f, 0.27f, 0.33f), ToolSelected = new Color(0.15f, 0.5f, 0.75f), SharpColor = new Color(0.42f, 0.24f, 0.24f);

        public void Init(CrashRig rig, CrashSandbox host, Camera cam) { _rig = rig; _host = host; _cam = cam; }

        static T LoadJson<T>(string file) where T : class
        {
            string path = Path.Combine(InjuryDatabase.Root, file);
            return File.Exists(path) ? JsonUtility.FromJson<T>(File.ReadAllText(path)) : null;
        }

        /// <summary>Gewalt-Modus einschalten: Daten laden, Körper hinlegen, Werkzeugleiste zeigen.</summary>
        public bool Activate(CrashParams p)
        {
            _model = _model ?? LoadJson<ImpactModelFile>("impact_model.json");
            _objects = _objects ?? LoadJson<SandboxObjectFile>("objects.json");
            if (_model == null || _objects == null) { Debug.LogWarning("[Gewalt] impact_model.json oder objects.json fehlt."); return false; }
            _p = p;
            Active = true;
            if (_savedFixedDt < 0) { _savedFixedDt = Time.fixedDeltaTime; Time.fixedDeltaTime = 0.01f; }   // ruhigeres Ziehen
            foreach (var o in _objects.objects) if (!_speed.ContainsKey(o.id)) _speed[o.id] = (float)o.defaultSpeed_m_s;
            ResetBody();
            BuildPanel();
            if (_panel) _panel.gameObject.SetActive(true);
            return true;
        }

        public void Deactivate()
        {
            if (!Active) return;
            Release(false);
            Active = false;
            HidePreview();
            ClearMarkers();
            _rig.EndGewalt();
            if (_panel) _panel.gameObject.SetActive(false);
            if (_savedFixedDt > 0) { Time.fixedDeltaTime = _savedFixedDt; _savedFixedDt = -1; }
        }

        void OnDisable() { if (_savedFixedDt > 0) { Time.fixedDeltaTime = _savedFixedDt; _savedFixedDt = -1; } }

        /// <summary>Neuer, unverletzter Körper; alle Gegenstände weg.</summary>
        public void ResetBody()
        {
            if (_rig.Running || _rig.Playing) return;
            Release(false);
            _p.Seed = UnityEngine.Random.Range(1, 100000);
            _rig.BuildGewalt(_p, _model, StandingChoice);
            SkinChanged();
            ClearMarkers();
            _blunt.Clear(); _cuts.Clear(); _severed.Clear(); _maxHic = 0; _maxMeasure.Clear(); _actions.Clear(); _marks.Clear(); _allPenetrations.Clear(); _run = 0; _stabMarks = 0; _lastSummary = ""; _host?.ClearSkinDamage();
            _host.SetGewaltResult(null, null, (StandingChoice ? "Person steht bereit." : "Körper liegt bereit.") + "\n\n" + Help());
            _host.RefreshCamera();
        }

        /// <summary>Zwischen liegender und stehender Person wechseln (neuer Körper).</summary>
        public void ToggleStanding()
        {
            if (_rig.Running || _rig.Playing) return;
            StandingChoice = !StandingChoice;
            if (_postureText) _postureText.text = PostureLabel();
            ResetBody();
            _host.RefreshSettings();
        }

        string PostureLabel() => StandingChoice ? "Haltung: stehend" : "Haltung: liegend";
        TMP_Text _postureText;

        public void RemoveObjects()
        {
            if (_rig.Running || _rig.Playing) return;
            if (_rig.Penetrations != null) _allPenetrations.AddRange(_rig.Penetrations.Results);
            _rig.ClearObjects();
            _stabMarks = 0;   // Stichwunden bleiben in der Liste, nur die Zählung für neue Kanäle beginnt neu
        }

        static string Help() =>
            "<size=85%><b>Bedienung</b>\n" +
            "· Werkzeug „Körper ziehen“: Körperteil mit der linken Maus packen, ziehen, schwungvoll loslassen.\n" +
            "· Gegenstand wählen und mit der Maus auf die Haut zielen: Zielring, Bahn und Hinweis zeigen, was passiert. Klick führt aus (Tempo mit +/− oder den Knöpfen).\n" +
            "· Nach jeder Einwirkung steht eine Marke an der getroffenen Stelle: Stichtiefe, Kraft, neue Verletzungen.\n" +
            "· Messer, Glasscherbe: mit gedrückter Umschalttaste klicken = Schnitt (Klinge wird mit Andruck über die Haut gezogen).\n" +
            "· Wand, Tischkante, Bordstein, Bewehrungsstab: auf den Boden klicken zum Aufstellen, dann den Körper dagegen schleudern.\n" +
            "· „Haltung“: liegend oder stehend. Stehend wird die Person bis zur Einwirkung gehalten; danach wirkt nur ihr Muskeltonus " +
            "(Haltungsantwort nach 100 ms, kein Ausfallschritt). Steht sie danach noch, fängt sie sich und wird wieder gehalten.\n" +
            "· Verletzungen sammeln sich über alle Würfe. „Neuer Körper“ beginnt von vorn.</size>";

        public string SettingsText()
        {
            string tool = _tool == null ? "Körper ziehen und schleudern" : _tool.label;
            string speed = _tool != null && _tool.mode != "statisch" ? $"\nGeschwindigkeit: {_speed[_tool.id]:0.#} m/s ({_speed[_tool.id] * 3.6f:0} km/h)" : "";
            string mass = _tool != null && _tool.mode != "statisch" ? $" · {_tool.mass_kg:0.#} kg{(_tool.mode == "gefuehrt" ? " wirksame Masse" : "")}" : "";
            string posture = Standing ? $"stehend ({MuscleTone.Label(_p.Occupant)})" : StandingChoice ? "am Boden (umgefallen)" : "liegend";
            return $"<b>Stumpfe/spitze Gewalt</b>\nPerson: {posture}\nWerkzeug: {tool}{mass}{speed}\nEinwirkungen bisher: {_run}";
        }

        public void ChangeSpeed(float direction)
        {
            if (_tool == null || _tool.mode == "statisch") return;
            float v = _speed[_tool.id], step = v >= 10 ? 2 : 1;
            _speed[_tool.id] = Mathf.Clamp(v + Mathf.Sign(direction) * step, (float)_tool.minSpeed_m_s, (float)_tool.maxSpeed_m_s);
        }

        void SelectTool(SandboxObject o)
        {
            _tool = o;
            if (o == null) HidePreview();
            foreach (var kv in _toolButtons)
                kv.Value.color = kv.Key == (o != null ? o.id : "") ? ToolSelected : (_objects.objects.FirstOrDefault(x => x.id == kv.Key)?.Sharp == true ? SharpColor : ToolColor);
        }

        // ---------------------------------------------------------------- Werkzeugleiste

        void BuildPanel()
        {
            if (_panel != null) return;
            var canvas = FindCanvas();
            if (canvas == null) return;
            _panel = UI.RuntimeUi.Panel(canvas.transform, "Gewalt-Werkzeuge", new Color(0.08f, 0.1f, 0.13f, 0.9f));
            UI.RuntimeUi.Place(_panel, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-470, 16), new Vector2(470, 16));
            var fit = _panel.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _panel.pivot = new Vector2(0.5f, 0);
            UI.RuntimeUi.Column(_panel, 6, 10);
            UI.RuntimeUi.Label(_panel, "<b>WERKZEUG</b>  <size=80%>stumpf grau · spitz rot</size>", 16, new Color(0.7f, 0.75f, 0.8f), 22);
            var items = new List<ToolItem> { new ToolItem { id = "", label = "Körper ziehen", tool = null } };
            foreach (var o in _objects.objects) items.Add(new ToolItem { id = o.id, label = o.label, tool = o, sharp = o.Sharp });
            const int perRow = 5;
            for (int i = 0; i < items.Count; i += perRow)
            {
                var row = Row(_panel);
                foreach (var it in items.Skip(i).Take(perRow))
                {
                    var tool = it.tool;
                    var b = UI.RuntimeUi.Button(row, it.label, it.sharp ? SharpColor : ToolColor, () => SelectTool(tool), 40, 15);
                    _toolButtons[it.id] = b.GetComponent<Image>();
                }
            }
            var actions = Row(_panel);
            UI.RuntimeUi.Button(actions, "Gegenstände entfernen", ToolColor, RemoveObjects, 40, 15);
            UI.RuntimeUi.Button(actions, "Neuer Körper", ToolColor, ResetBody, 40, 15);
            var pb = UI.RuntimeUi.Button(actions, PostureLabel(), ToolColor, ToggleStanding, 40, 15);
            _postureText = pb.GetComponentInChildren<TMP_Text>();
            SelectTool(null);
        }

        class ToolItem { public string id, label; public SandboxObject tool; public bool sharp; }

        static Transform Row(Transform parent)
        {
            var go = new GameObject("Reihe", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 6; h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = true;
            go.AddComponent<LayoutElement>().preferredHeight = 40;
            return go.transform;
        }

        Canvas FindCanvas()
        {
            var t = _host != null ? _host.GetComponentInChildren<Canvas>() : null;
            if (t != null) return t;
            var all = FindObjectsByType<Canvas>();
            return all.FirstOrDefault(c => c.isRootCanvas);
        }

        // ---------------------------------------------------------------- Eingabe

        void Update()
        {
            if (!Active || _rig == null || _rig.Ragdoll == null || _cam == null) return;
            if (_rig.Running || _rig.Playing) { HidePreview(); return; }
            bool down, held, up, shift, faster, slower; Vector2 mouse;
#if ENABLE_INPUT_SYSTEM
            var m = UnityEngine.InputSystem.Mouse.current;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (m == null) return;
            down = m.leftButton.wasPressedThisFrame; held = m.leftButton.isPressed; up = !held && _grabbed != null; mouse = m.position.ReadValue();
            shift = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            faster = kb != null && (kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame || kb.rightBracketKey.wasPressedThisFrame);
            slower = kb != null && (kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame || kb.slashKey.wasPressedThisFrame);
#else
            down = Input.GetMouseButtonDown(0); held = Input.GetMouseButton(0); up = !held && _grabbed != null; mouse = Input.mousePosition;
            shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            faster = Input.GetKeyDown(KeyCode.Plus) || Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.KeypadPlus);
            slower = Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus);
#endif
            if (faster || slower) { ChangeSpeed(faster ? 1 : -1); _host.RefreshSettings(); }
            var ray = _cam.ScreenPointToRay(mouse);
            if (_grabbed != null)
            {
                if (up) { Release(true); return; }
                _handTarget = ray.origin + ray.direction * _grabDepth;
                return;
            }
            bool overUi = OverUi();
            AimHit aim = overUi ? null : AimAt(ray);
            if (_tool != null && !overUi) ShowPreview(aim, shift, mouse); else HidePreview();
            if (!down || overUi || aim == null) return;
            if (_tool != null && _tool.mode == "statisch") { Use(_tool, aim); return; }   // Aufstellen: Person bleibt gehalten
            _rig.HoldStanding(false);
            if (_tool == null) Grab(aim, ray);
            else if (shift && _tool.HasEdge) Slash(_tool, aim);
            else Use(_tool, aim);
        }

        /// <summary>
        /// Schnitt: Die Klinge liegt mit der Schneide auf der Haut (lokale x-Achse in den Körper) und wird mit
        /// Andruck entlang ihrer Länge 20 cm über den Klickpunkt gezogen. Andruck 40 N (Annahme: deutlich über der
        /// Schnittschwelle glatter Klingen von ca. 19 N, Bolliger 2020).
        /// </summary>
        void Slash(SandboxObject o, AimHit aim)
        {
            const float press_N = 40f, stroke_m = 0.2f;
            var plan = MakePlan(o, aim, true);
            float s = Mathf.Clamp(_speed[o.id], 0.5f, 3f);   // Schnitte sind langsamer als Stiche
            string where = aim.Segment != null ? SegmentName(aim.Segment) : "Boden";
            Vector3 dir = plan.Dir, tan = plan.Tangent;
            ExpectHit(aim, o, true);
            var info = _rig.SpawnObject(o, plan.Start, plan.Rot, plan.Velocity, false, 1e9);   // 1e9: beim Schneiden kein Durchstich
            bool released = false;
            Action<float, float> perStep = (t, dt) =>
            {
                if (released || info == null || info.Collider == null || info.Body == null) return;
                if (t * s >= stroke_m || t > 1.5f)
                {
                    released = true;
                    info.Collider.enabled = false;
                    CrashPhysics.SetVelocity(info.Body, -dir * 1.5f);
                    _retracted.Add(info);
                    return;
                }
                info.Body.AddForce(dir * press_N, ForceMode.Force);                        // Andruck
                var v = CrashPhysics.Velocity(info.Body);
                CrashPhysics.SetVelocity(info.Body, v - Vector3.Dot(v, tan) * tan + tan * s); // Zuggeschwindigkeit halten (Hand führt)
                info.Body.angularVelocity = Vector3.zero;
            };
            StartImpact($"Schnitt mit {o.label} über {where}", perStep);
        }

        static bool OverUi()
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            return es != null && es.IsPointerOverGameObject();
        }

        Rigidbody Segment(Collider c)
        {
            var rb = c != null ? c.attachedRigidbody : null;
            return _rig.Ragdoll.Owner(rb);
        }

        void Grab(AimHit hit, Ray ray)
        {
            var seg = hit.Segment;
            if (seg == null) return;
            var shaft = _rig.Ragdoll.Shaft(seg.name);   // hinter der Bruchstelle am distalen Teil anfassen
            if (shaft != null && Vector3.Dot(shaft.Far.transform.InverseTransformPoint(hit.Point), shaft.Dir) > shaft.Pivot_m) seg = shaft.Far;
            var handGo = new GameObject("Hand");
            handGo.transform.position = hit.Point;
            _hand = handGo.AddComponent<Rigidbody>();
            _hand.isKinematic = true;
            _grabbed = seg;
            _grabJoint = seg.gameObject.AddComponent<ConfigurableJoint>();
            _grabJoint.connectedBody = _hand;
            _grabJoint.autoConfigureConnectedAnchor = false;
            _grabJoint.anchor = seg.transform.InverseTransformPoint(hit.Point);
            _grabJoint.connectedAnchor = Vector3.zero;
            _grabJoint.xMotion = _grabJoint.yMotion = _grabJoint.zMotion = ConfigurableJointMotion.Locked;
            _grabJoint.angularXMotion = _grabJoint.angularYMotion = _grabJoint.angularZMotion = ConfigurableJointMotion.Free;
            _grabDepth = Vector3.Dot(hit.Point - ray.origin, ray.direction);
            _handTarget = hit.Point;
            _handVel = Vector3.zero;
            foreach (var rb in _rig.Ragdoll.Bodies) rb.WakeUp();
        }

        void FixedUpdate()
        {
            if (_hand == null) return;
            Vector3 cur = _hand.position;
            Vector3 step = Vector3.ClampMagnitude(_handTarget - cur, MaxHandSpeed * Time.fixedDeltaTime);
            if (cur.y + step.y < 0.05f) step.y = 0.05f - cur.y;   // nicht in den Boden
            _hand.MovePosition(cur + step);
            _handVel = Vector3.Lerp(_handVel, step / Time.fixedDeltaTime, 0.5f);
        }

        /// <summary>Loslassen; mit Schwung oder aus der Höhe wird der Aufprall berechnet.</summary>
        void Release(bool compute)
        {
            if (_grabJoint != null)
            {
                // sofort wirkungslos (Destroy greift erst am Frame-Ende, die Berechnung beginnt sofort)
                _grabJoint.xMotion = _grabJoint.yMotion = _grabJoint.zMotion = ConfigurableJointMotion.Free;
                Destroy(_grabJoint);
            }
            if (_hand != null) Destroy(_hand.gameObject);
            var seg = _grabbed;
            _grabJoint = null; _hand = null; _grabbed = null;
            SkinChanged();
            if (!compute || seg == null) return;
            float speed = CrashPhysics.Velocity(seg).magnitude;
            float height = _rig.Ragdoll.Segments.Values.Min(rb => rb.position.y);
            if (speed < 1.5f && height < 0.35f && !_rig.GewaltStanding) return;   // nur abgelegt (stehend immer rechnen: fällt sie?)
            string seg0 = SegmentName(seg);
            StartImpact($"Körper an {seg0} gepackt und mit {speed:0.#} m/s geschleudert" + (height >= 0.35f ? $" (aus {height:0.#} m Höhe)" : ""), null);
        }

        string SegmentName(Rigidbody rb)
        {
            var own = rb != null && _rig.Ragdoll != null ? _rig.Ragdoll.Owner(rb) : null;
            if (own != null) rb = own;
            var s = rb != null ? rb.GetComponent<CrashSensor>() : null;
            return s != null ? (s.ModelSegment ?? s.Region) : rb != null ? rb.name : "?";
        }

        void Use(SandboxObject o, AimHit aim)
        {
            float s = _speed[o.id];
            double skin = o.Sharp ? ImpactModel.SkinPenetrationForce(_model, o, true) : 0;
            var seg = aim.Segment;
            string where = seg != null ? SegmentName(seg) : "Boden";
            var plan = MakePlan(o, aim, false);
            switch (o.mode)
            {
                case "statisch":
                {
                    _rig.SpawnObject(o, plan.Start, plan.Rot, Vector3.zero, false, skin);
                    _actions.Add($"{o.label} aufgestellt");
                    SelectTool(null);
                    return;
                }
                case "werfen":
                {
                    ExpectHit(aim, o);
                    _rig.SpawnObject(o, plan.Start, plan.Rot, plan.Velocity, true, skin);
                    StartImpact($"{o.label} mit {s:0.#} m/s auf {where} geworfen", null);
                    return;
                }
                default: // gefuehrt: Schlag bzw. Stich aus 35 cm, wirksame Masse von Arm und Gegenstand
                {
                    Vector3 dir = plan.Dir;
                    ExpectHit(aim, o);
                    var info = _rig.SpawnObject(o, plan.Start, plan.Rot, plan.Velocity, false, skin);
                    float contactAt = -1;
                    bool released = false;
                    Action<float, float> perStep = (t, dt) =>
                    {
                        if (released || info == null || info.Collider == null) return;
                        if (contactAt < 0 && _rig.CrashStart > 0) contactAt = _rig.CrashStart;
                        bool done = (contactAt >= 0 && t > contactAt + (o.Sharp ? 0.15f : 0.03f)) || t > 0.6f;
                        if (!done) return;
                        released = true;
                        if (o.Sharp && info.Body != null && _rig.Penetrations != null && _rig.Penetrations.IsActive(info))
                        {
                            // Hand lässt los: Klinge allein (Masse ~150 g) bleibt im Stichkanal
                            info.Body.mass = 0.15f; info.Mass_kg = 0.15f;
                            info.Body.useGravity = true;
                            return;
                        }
                        // zurückziehen: kein Kontakt mehr, in der Wiedergabe sichtbar; nach der Berechnung entfernt
                        info.Collider.enabled = false;
                        if (info.Body != null) { CrashPhysics.SetVelocity(info.Body, -dir * 2.5f); info.Body.angularVelocity = Vector3.zero; }
                        _retracted.Add(info);
                    };
                    StartImpact($"{o.label} mit {s:0.#} m/s gegen {where}", perStep);
                    return;
                }
            }
        }

        void StartImpact(string action, Action<float, float> perStep)
        {
            _run++;
            _actions.Add(action);
            _host.SetGewaltResult(null, null, $"Aufprall wird berechnet …\n<size=80%>{action}</size>");
            var muscles = _rig.GewaltMuscles;
            Action<float, float> step = muscles == null ? perStep : (t, dt) => { muscles.Apply(t); perStep?.Invoke(t, dt); };
            StartCoroutine(_rig.RunImpact(_host.SlowMotion, rec => OnImpact(rec, action),
                f => _host.SetGewaltResult(null, null, f < 1
                    ? $"Aufprall wird berechnet … {f:P0}\n<size=80%>{action}\n0,1-ms-Schritte während jedes Kontakts, sonst 1 ms.</size>"
                    : $"Berechnet — Wiedergabe läuft …\n<size=80%>{action}\nLeertaste Pause · R wiederholen · Ergebnis folgt nach der Wiedergabe</size>"),
                step));
        }

        // ---------------------------------------------------------------- Auswertung

        readonly List<SoftContact.ObjectInfo> _retracted = new List<SoftContact.ObjectInfo>();

        /// <summary>Wunde mit durchtrenntem Gefäß: blutet im Schockraum als Teil dieser Verletzung (Blutung und Lache folgen der Physiologie).</summary>
        void BleedFrom(Anatomy.CrashMark m, Anatomy.SkinCutState cutState)
        {
            var mapped = ImpactModel.FromSeveredVessels(_model, cutState.SeveredLabels(), _ => 1);
            if (mapped.Count == 0 || m.Mark == null) return;
            m.Mark.injuryId = mapped[0].InjuryId;
            m.Mark.bleeding = true;
        }

        void OnImpact(ImpactRecord rec, string action)
        {
            foreach (var r in _retracted) _rig.RemoveObject(r);
            _retracted.Clear();
            bool wasStanding = _rig.GewaltStanding;
            bool stillStanding = _rig.SettleStanding();
            if (wasStanding) action += stillStanding ? " — Person bleibt stehen" : " — Person stürzt";
            if (wasStanding && _actions.Count > 0) _actions[_actions.Count - 1] = action;
            _blunt.AddRange(rec.Blunt);
            _cuts.AddRange(rec.Cuts);
            _maxHic = Math.Max(_maxHic, rec.Hic15);
            foreach (var m in rec.Measurements)
            {
                // seitliche Richtung: vom stärksten Bauchanprall; sonst Maximum
                if (m.metric == "Abdomen.lateral") continue;
                if (!_maxMeasure.TryGetValue(m.metric, out double old) || m.value > old)
                {
                    _maxMeasure[m.metric] = m.value;
                    if (m.metric == "Abdomen.C") { var lat = rec.Measurements.FirstOrDefault(x => x.metric == "Abdomen.lateral"); if (lat != null) _maxMeasure["Abdomen.lateral"] = lat.value; }
                }
            }
            var rng = new System.Random(_p.Seed);
            var pens = _rig.Penetrations != null ? _rig.Penetrations.Results.ToList() : new List<PenetrationResult>();
            var direct = ImpactModel.Evaluate(_model, _blunt, _allPenetrations.Concat(pens), _cuts, () => rng.NextDouble());

            // sichtbare Zeichen: Prellmarken/Platzwunden aus den Kontakten dieses Wurfs, Stichwunden aus neuen Stichkanälen
            var marks = _host.GenerateContactMarks();
            foreach (var m in marks) { m.Mark.id = $"g{_run}_{m.Mark.id}"; _marks.Add(m); }
            _host.OpenTears(marks);   // Platzwunden über Knochen öffnen die Haut wirklich
            var cutState = _rig.Ragdoll?.Skin != null ? _rig.Ragdoll.Skin.GetComponent<Anatomy.SkinCutState>() : null;
            var newPens = pens.Skip(_stabMarks).ToList();
            for (int i = _stabMarks; i < pens.Count; i++)
            {
                var pr = pens[i];
                if (pr.Depth_m < 0.003) continue;
                var label = _objects.objects.FirstOrDefault(x => x.id == pr.ObjectId)?.label ?? "Gegenstand";
                var sm = Anatomy.CrashMarks.Stab(pr.Segment, pr.Region, pr.ModelPoint, pr.ModelInside, label, pr.Depth_m, pr.Embedded, _run * 100 + i);
                if (sm != null) _marks.Add(sm);
                // Einstich als Spalt in der Haut: Klingenbreite in der Tiefe (Spitzenwinkel) bzw. Durchmesser, entlang der Spaltlinie
                var od = _objects.objects.FirstOrDefault(x => x.id == pr.ObjectId);
                if (cutState != null && od != null && pr.ModelPoint != null && pr.ModelInside != null)
                {
                    double k = Math.Max(pr.ModelScale, 1e-4f);
                    double width = od.HasEdge ? Anatomy.SkinTear.BladeWidth(pr.Depth_m, od.tipAngle_deg, 0.025)
                                              : 2 * Math.Sqrt(od.contactArea_cm2 * 1e-4 / Math.PI);
                    var entry = Anatomy.StabChannel.SkinEntry(cutState.Data, pr.ModelPoint,
                        new[] { pr.ModelInside[0] - pr.ModelPoint[0], pr.ModelInside[1] - pr.ModelPoint[1], pr.ModelInside[2] - pr.ModelPoint[2] });
                    var dirIn = new[] { pr.ModelInside[0] - entry[0], pr.ModelInside[1] - entry[1], pr.ModelInside[2] - entry[2] };
                    var col = Anatomy.TissueColumn.Sample(cutState.Data, entry, dirIn, 0.12);
                    var spec = Anatomy.SkinTear.Puncture(entry, pr.ModelInside, width / k, pr.Depth_m / k, col, Anatomy.SkinCutState.GapeAlongLanger);
                    if (spec != null && cutState.Open(spec))
                    {
                        _severed.AddRange(cutState.SeveredLabels());
                        if (sm != null) { sm.Finding += cutState.SeveredText(); BleedFrom(sm, cutState); }
                    }
                }
            }
            _stabMarks = pens.Count;
            int ci = 0;
            foreach (var c in rec.Cuts)
            {
                var label = _objects.objects.FirstOrDefault(x => x.id == c.ObjectId)?.label ?? "Klinge";
                var cm = Anatomy.CrashMarks.Cut(c.Segment, c.Region, c.ModelStart, c.ModelEnd, c.ModelInside, label, c.Length_m, c.Depth_m, _run * 100 + ci++);
                if (cm != null) _marks.Add(cm);
                // Haut der Ragdoll wirklich öffnen (Wundränder klaffen, Wundwände mit Lederhaut, Fett, Faszie, Muskel)
                if (cutState != null && c.Depth_m >= 0.001 && cutState.Cut(c.ModelStart, c.ModelEnd, c.ModelInside, c.Depth_m))
                {
                    _severed.AddRange(cutState.SeveredLabels());
                    if (cm != null) { cm.Finding += cutState.SeveredText(); BleedFrom(cm, cutState); }
                }
            }

            var db = InjuryDatabase.Load();
            // Gefäße aus der geöffneten Wunde (Anatomiemodell) statt der angenommenen Gefäßtiefen der Schnittregeln
            if (cutState != null && _model.woundVessels != null)
            {
                var ruleIds = new HashSet<string>((_model.cutting?.rules ?? new CutRule[0]).SelectMany(r => new[] { r.injuryRight, r.injuryLeft }));
                direct.RemoveAll(d => ruleIds.Contains(d.InjuryId) && d.Reason != null && d.Reason.StartsWith("Schnitt "));
                System.Func<string, double> baseRate = id =>
                {
                    try { return db.Get(id).effects.Where(e => e.effectType == "Hemorrhage").Select(e => e.baseRate_mL_min).DefaultIfEmpty(0).Max(); }
                    catch (KeyNotFoundException) { return 0; }
                };
                foreach (var d in ImpactModel.FromSeveredVessels(_model, _severed, baseRate))
                    if (!direct.Any(x => x.InjuryId == d.InjuryId)) direct.Add(d);
            }
            // Wundort aus dem Einstich in die Befundtexte des Falls (statt „4. ICR vordere Axillarlinie“ aus der Datenbank)
            ImpactModel.AnnotateStabSites(direct, _rig.Penetrations?.Anatomy, db.Get);
            var mech = InjuryDatabase.LoadMechanisms();
            var risk = JsonUtility.FromJson<InjuryRiskDatabaseFile>(File.ReadAllText(Path.Combine(InjuryDatabase.Root, "injury_risk.json")));
            var setup = new CrashSetup { MechanismId = "gewalt", Male = _p.Male, Age = _p.Age, Variants = InjuryDatabase.LoadBodyVariants(), Weight_kg = _p.Mass_kg, Height_cm = _p.Height_m * 100, Rescue_min = 15 };
            string description = $"{(_p.Male ? "Mann" : "Frau")}, ca. 35 Jahre, nach Gewalteinwirkung {(Standing ? "stehend angetroffen" : "liegend aufgefunden")}: " +
                                 string.Join("; ", _actions) + ".";
            // HIC aus dem stärksten Kopfanprall aller Einwirkungen → Schädel-Hirn-Verletzungen über die Risikokurven (injury_risk.json)
            var measurements = _maxMeasure.Select(kv => new CrashMeasurement { metric = kv.Key, value = kv.Value }).ToList();
            var result = InjuryRisk.BuildScenario(risk, mech, db.All, measurements, setup, (uint)_p.Seed, direct,
                                                  "Stumpfe/spitze Gewalt", description);

            var sb = new StringBuilder();
            sb.AppendLine($"<b>Einwirkung {_run}</b>: {action}");
            sb.AppendLine($"<size=80%>{rec.Duration_s:0.00} s berechnet ({rec.FineSteps} feine, {rec.CoarseSteps} grobe Schritte)</size>");
            if (rec.Hic15 >= 1 || _maxHic >= 1)
            {
                var hicRisk = result.Risks.FirstOrDefault(r => r.Metric.id == "HIC15");
                sb.AppendLine($"Kopf: HIC15 {rec.Hic15:0} (höchster bisher {_maxHic:0})" + (hicRisk != null ? $" → {hicRisk.Metric.ais} {hicRisk.Probability:P0}" : ""));
            }
            var top = rec.Blunt.GroupBy(b => b.Segment).Select(g => g.OrderByDescending(x => x.PeakForce_N).First())
                               .OrderByDescending(b => b.PeakForce_N).Take(6).ToList();
            if (top.Count > 0)
            {
                sb.AppendLine("<b>Stärkste Kontakte</b>");
                foreach (var b in top)
                    sb.AppendLine($"{b.Segment}: {b.PeakForce_N / 1000:0.0} kN auf {b.Area_cm2:0} cm² ({Surface(b.Surface)})" +
                                  (b.MaxIndentation_m > 0.002 ? $", eingedrückt {b.MaxIndentation_m * 1000:0} mm" : ""));
            }
            if (rec.Abdomen != null && rec.Abdomen.PeakCompression > 0.01)
            {
                sb.AppendLine($"<b>Bauch</b> <size=80%>(um {rec.Abdomen.PeakDeflection_m * 1000:0} mm = {rec.Abdomen.PeakCompression:P0} eingedrückt, Dehnrate {rec.Abdomen.StrainRate_per_s:0.#}/s)</size>");
                foreach (var o in rec.Abdomen.Organs.Where(x => x.Exposure > 0))
                    sb.AppendLine($"{o.Organ.label}: Dehnung {o.Strain:P0} von {o.FailureStrain:P0} bis zum Riss → {o.Probability:P0}");
            }
            if (pens.Count > 0)
            {
                sb.AppendLine("<b>Stichkanäle</b>");
                foreach (var pr in pens)
                {
                    sb.AppendLine($"{pr.Segment}: {pr.Depth_m * 100:0.#} cm tief" + (pr.BonePierced ? ", durch den Knochen" : pr.HitBone ? ", auf Knochen gestoppt" : "") + (pr.Embedded ? ", steckt" : ""));
                    string through = ChannelThrough(pr);
                    if (through.Length > 0) sb.AppendLine($"<size=80%>   in der Bahn (Anatomiemodell): {through}</size>");
                }
            }
            if (rec.Cuts.Count > 0)
            {
                sb.AppendLine("<b>Schnitte</b>");
                foreach (var c in rec.Cuts)
                    sb.AppendLine($"{c.Segment}: {c.Length_m * 100:0.#} cm lang, ca. {c.Depth_m * 1000:0} mm tief (Andruck bis {c.PeakLoad_N:0} N)");
            }
            sb.AppendLine();
            sb.AppendLine("<b>Direkte Verletzungen (alle Einwirkungen)</b>");
            if (direct.Count == 0) sb.AppendLine("keine über der Schwelle");
            foreach (var d in direct.OrderByDescending(x => x.Probability))
                sb.AppendLine($"{db.Get(d.InjuryId)?.name ?? d.InjuryId}: {d.Probability:P0} <size=80%>({d.Reason})</size>");
            if (_marks.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("<b>Sichtbare Zeichen</b>");
                foreach (var cm in _marks.Take(8)) sb.AppendLine(cm.Finding);
                if (_marks.Count > 8) sb.AppendLine($"… und {_marks.Count - 8} weitere");
            }
            sb.AppendLine();
            sb.AppendLine("<size=80%>Kontaktkraft aus nachgiebigem Gewebe (Allsop, Melvin, Hardy); Kontaktfläche aus der Geometrie; Frakturen nach Kraft/Fläche bzw. Biegemoment; Stiche nach Ní Annaidh, O'Callaghan, Bolliger; Schnitte nach Bolliger 2020; HIC nach SAE J211. Qualitativ — siehe docs/LITERATUR.md.</size>");
            _lastSummary = sb.ToString();
            PlaceMarker(rec, newPens, direct, db);
            SkinChanged();
            _host.SetGewaltResult(result, _marks.ToList(), _lastSummary);
        }

        // Stichkanäle früherer Gegenstände (nach „Gegenstände entfernen“) behalten
        readonly List<PenetrationResult> _allPenetrations = new List<PenetrationResult>();

        string Surface(string s) =>
            s == null ? "?" : s == "ground" ? "Boden"
            : s.StartsWith("object:") ? (_objects.objects.FirstOrDefault(x => x.id == s.Substring(7))?.label ?? s.Substring(7)) : s;
    }
}
