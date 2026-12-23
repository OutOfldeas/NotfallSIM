using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NotfallSIM.Interaction;
using NotfallSIM.Simulation;
using TMPro;
using UnityEngine;

namespace NotfallSIM.Anatomy
{
    /// <summary>
    /// Der Patient im Schockraum: anatomisches Modell in Rückenlage auf der Trage, anklickbare Körperregionen,
    /// Atmung und Hautfarbe aus der Physiologie, Röntgenblick mit Knochen, Organen, Gefäßen und Nerven.
    /// Nach Szenarioende werden die tatsächlichen Verletzungen im Röntgenblick rot hervorgehoben.
    /// </summary>
    [DefaultExecutionOrder(100)] // nach SimulationManager.Start (Szenario und Körpergröße stehen dann fest)
    public class AnatomyPatient : MonoBehaviour
    {
        [SerializeField] SimulationManager sim;
        [SerializeField] float mattressTop = 0.84f;
        [SerializeField] TMP_Text hoverLabel;
        [SerializeField] TMP_Text xrayButtonLabel;
        [SerializeField] string[] layerButtonIds = new string[0];
        [SerializeField] UnityEngine.UI.Image[] layerButtons = new UnityEngine.UI.Image[0];

        static readonly Color SkinTone = new Color(0.86f, 0.67f, 0.55f), Pale = new Color(0.86f, 0.80f, 0.76f), Cyanotic = new Color(0.60f, 0.64f, 0.78f);

        AnatomyRig _rig;
        Material _skin, _shorts, _xray, _highlight; Material[] _skinMats;
        readonly Dictionary<string, Material> _layerMats = new Dictionary<string, Material>();
        readonly Dictionary<string, bool> _layerOn = new Dictionary<string, bool> { { "bone", true }, { "organ", true }, { "vessel", true }, { "nerve", true }, { "muscle", false }, { "ligament", true } }; // Muskeln verdecken sonst die Organe
        readonly HashSet<AnatomyPart> _injured = new HashSet<AnatomyPart>();
        bool _xrayOn, _injuriesShown, _collidersBuilt;
        float _breathPhase;
        int _bsRight = -1, _bsLeft = -1, _bsAbd = -1;
        Camera _cam;
        InjuryVisuals _visuals;
        PatientDress.Parts _dress;   // Augen, Haar, Unterhose
        OpenCavity _cavity;          // Organe in einer eröffneten Körperhöhle
        double _arrestAt = double.NaN; int _lesionSide; bool _opioid;
        Transform _regionsRoot;
        NotfallSIM.Rooms.Stretcher _stretcher;
        string _positionId = "flach";
        int _eventsSeen;

        public bool XRay => _xrayOn;
        /// <summary>Hat die Szene Bedienelemente (Röntgenblick-Knopf, Hover-Text) angeschlossen?</summary>
        public bool HasUi => hoverLabel != null || xrayButtonLabel != null;

        public void Configure(SimulationManager simulation, TMP_Text hover, TMP_Text xrayLabel, string[] layerIds = null, UnityEngine.UI.Image[] layerImages = null)
        {
            sim = simulation; hoverLabel = hover; xrayButtonLabel = xrayLabel;
            layerButtonIds = layerIds ?? new string[0]; layerButtons = layerImages ?? new UnityEngine.UI.Image[0];
        }

        void Start()
        {
            _cam = Camera.main;
            if (!AnatomyBuilder.Available)
            {
                Debug.LogWarning("[Patient] anatomy/body.bin fehlt — einfacher Platzhalter-Patient.");
                BuildFallback();
                return;
            }
            float height = 1.75f;
            if (sim != null && sim.Scenario != null && sim.Scenario.patient != null && sim.Scenario.patient.height_cm > 40)
                height = (float)sim.Scenario.patient.height_cm / 100f;

            _skin = AnatomyBuilder.SkinMaterial(SkinTone);
            _shorts = AnatomyBuilder.Lit(new Color(0.12f, 0.15f, 0.22f), 0.15f);
            var xs = Resources.Load<Shader>("XRay") ?? Shader.Find("NotfallSIM/XRay");
            _xray = xs != null ? new Material(xs) : AnatomyBuilder.Lit(new Color(0.4f, 0.7f, 1f, 0.2f), 0.5f);
            _highlight = AnatomyBuilder.Lit(new Color(0.95f, 0.1f, 0.1f), 0.5f, true);
            _highlight.EnableKeyword("_EMISSION");
            if (_highlight.HasProperty("_EmissionColor")) _highlight.SetColor("_EmissionColor", new Color(1.2f, 0.05f, 0.05f));

            var pp = sim != null && sim.Scenario != null ? sim.Scenario.patient : null;
            double bmi = pp != null && pp.weight_kg > 0 ? pp.Bmi : 0;
            _rig = AnatomyBuilder.Build(transform, height, true, _skin, _shorts, LayerMaterial, bmi, pp == null || pp.IsMale);
            Pose();
            foreach (var p in _rig.Parts) p.Renderer.enabled = false;
            // Verstellbare Trage: Gelenke an denselben Punkten wie der Körper (Mitte der LWS, Hüften)
            _stretcher = NotfallSIM.Rooms.Stretcher.Find();
            if (_stretcher != null)
                _stretcher.Build((_rig.Bone("Abdomen").position + _rig.Bone("Thorax").position) / 2, (_rig.Bone("Oberschenkel rechts").position + _rig.Bone("Oberschenkel links").position) / 2);
            // Verletzungszeichen vor den Klickflächen: eine Amputation verändert die Haut
            _visuals = gameObject.AddComponent<InjuryVisuals>();
            _visuals.Init(sim, _rig, mattressTop, () => _xrayOn);

            _dress = PatientDress.Add(_rig.Skin, _rig.Data, _rig.Data.Meshes[0], 1f);   // nach den Schwellungen (Haar folgt der Kopfschwarte)
            if (_visuals != null) _dress.HairBlood(_visuals.HeadWounds(), 0.45f);
            if (sim != null && sim.Scenario?.injuries != null)
                foreach (var si in sim.Scenario.injuries)
                    if (si.injuryId.Contains("haematom") || si.injuryId.StartsWith("sdh")) _lesionSide = si.injuryId.Contains("links") ? -1 : 1;

            var mesh = _rig.Skin.sharedMesh;
            _bsRight = mesh.GetBlendShapeIndex("AtmungThoraxRechts");
            _bsLeft = mesh.GetBlendShapeIndex("AtmungThoraxLinks");
            _bsAbd = mesh.GetBlendShapeIndex("AtmungAbdomen");
            BuildRegions();
            MarkInjuries();
            if (sim != null) sim.OnScenarioEnded += () => { if (!_xrayOn) ToggleXRay(); ShowInjuries(true); };
            StartCoroutine(BuildPartCollidersGradually());
        }

        Material LayerMaterial(AnatomyMeshInfo info)
        {
            string key = info.layer + "|" + string.Join(",", info.color.Select(c => c.ToString("0.00")));
            if (!_layerMats.TryGetValue(key, out var m))
            {
                var c = new Color(info.color[0], info.color[1], info.color[2]);
                m = AnatomyBuilder.Lit(c, info.layer == "bone" ? 0.25f : 0.55f, true);
                _layerMats[key] = m;
            }
            return m;
        }

        /// <summary>Rückenlage: Kopf Richtung +z, Bauch nach oben, Arme neben dem Körper auf der Liegefläche.</summary>
        void Pose()
        {
            var root = _rig.Root.transform;
            root.localRotation = Quaternion.Euler(0, 0, 180) * Quaternion.Euler(90, 0, 0);
            // Arme und Beine so gedreht, dass Ellenbogen, Handrücken, Waden und Fersen aufliegen (aus dem Hautnetz gerechnet; vorher
            // schwebten Hände 2 und Fersen 4 cm über der Matratze). Beine leicht gespreizt und außenrotiert wie bei schlaffer Muskulatur.
            foreach (var side in new[] { "rechts", "links" })
            {
                float s = side == "rechts" ? 1 : -1;
                _rig.Bone("Oberarm " + side).localRotation = Quaternion.Euler(ArmDown_deg, 0, -4 * s);
                _rig.Bone("Unterarm " + side).localRotation = Quaternion.Euler(ForearmDown_deg, 0, 0);
                _rig.Bone("Oberschenkel " + side).localRotation = LegFlat(s, 0);
            }
            // Auf die Matratze legen. Nach der Drehung gilt: Welt-y = Modell-z (vorn oben), Welt-z = Modell-y (Kopf).
            // Der hinterste Hautpunkt (Rücken/Gesäß) liegt damit auf der Liegefläche.
            var pos = _rig.Data.Meshes[0].Positions;
            float minZ = float.MaxValue;
            for (int i = 2; i < pos.Length; i += 3) minZ = Mathf.Min(minZ, pos[i]);
            root.localPosition = new Vector3(0, mattressTop - minZ * _rig.Scale - Sink_m, 0);
            HeadPad(root.localPosition.y);
        }

        const float ArmDown_deg = 10.5f, ForearmDown_deg = 7.5f, Sink_m = 0.015f;   // Gesäß sinkt 1,5 cm ein, dann liegt der Rücken auf

        /// <summary>Bein flach (raise = 0) oder in dieser Haltung um raise Grad angehoben; s = +1 rechts, −1 links.</summary>
        static Quaternion LegFlat(float s, float raise_deg) => Quaternion.Euler(-raise_deg, 0, 0) * Quaternion.Euler(0.8f, 14 * s, 6 * s);

        /// <summary>Flaches Kopfpolster unter dem Hinterkopf (Neutralstellung der HWS); ohne lag der Kopf 3 cm über der Matratze in der Luft.</summary>
        void HeadPad(float rootY)
        {
            var md = _rig.Data.Meshes[0]; int hi = _rig.Data.SegmentIndex("Kopf"); if (hi < 0) return;
            float low = float.MaxValue, at = 0;
            for (int i = 0; i < md.Positions.Length / 3; i++)
            {
                if ((md.Weight0[i] >= 128 ? md.Bones[2 * i] : md.Bones[2 * i + 1]) != hi) continue;
                if (md.Positions[3 * i + 2] < low) { low = md.Positions[3 * i + 2]; at = md.Positions[3 * i + 1]; }
            }
            float h = rootY + low * _rig.Scale - mattressTop + 0.006f;   // Hinterkopf sinkt 6 mm ein
            if (h < 0.008f) return;
            var pad = NotfallSIM.Rooms.TraumaRoom.Box(_rig.Bone("Thorax"), "Kopfpolster", Vector3.zero, new Vector3(0.34f, h, 0.24f), AnatomyBuilder.Lit(new Color(0.78f, 0.82f, 0.86f), 0.25f));
            pad.transform.SetPositionAndRotation(transform.TransformPoint(new Vector3(0, mattressTop + h / 2, at * _rig.Scale)), transform.rotation);
        }

        /// <summary>Lagerung sichtbar machen — mit denselben Winkeln, mit denen die Physiologie die Höhe der Blutungsorte rechnet
        /// (MockPhysiologyEngine.Positions). Oberkörper je zur Hälfte an beiden Enden der Lendenwirbelsäule (an einem einzigen
        /// Gelenk schob sich die Bauchhaut ineinander), Beine um die Hüfte, Arme um die Schulter.
        /// Die Trage stellt Rücken- und Beinteil mit denselben Winkeln (Stretcher); ein einzelnes Bein liegt auf einem Keil.
        /// Ein hochgehaltener Arm hat keine Auflage (wird gehalten bzw. am Infusionsständer hochgelagert).</summary>
        void ApplyPosition(string id)
        {
            if (!NotfallSIM.Engines.MockPhysiologyEngine.Positions.TryGetValue(id ?? "", out var a)) return;
            _positionId = id;
            // Modellachsen: x rechts, y kopfwärts, z ventral. Positiver x-Winkel kippt kopfwärts nach ventral (= nach oben).
            _rig.Bone("Abdomen").localRotation = _rig.Bone("Thorax").localRotation = Quaternion.Euler((float)a[0] / 2, 0, 0);
            _rig.Bone("Oberschenkel rechts").localRotation = LegFlat(1, (float)a[1]);
            _rig.Bone("Oberschenkel links").localRotation = LegFlat(-1, (float)a[2]);
            // Arme: Hand liegt auf Sitz- bzw. Beinteil. Winkel (Schulter, Ellenbogen) aus dem Hautnetz gerechnet, für 30° und 45°
            float up = (float)a[0] / 30, legs = Mathf.Min((float)a[1], (float)a[2]) / 45;
            float shoulder = ArmDown_deg + 1f * up + 1.5f * legs, elbow = ForearmDown_deg - 26.5f * up - 13.5f * legs;
            foreach (var side in new[] { "rechts", "links" })
            {
                float s = side == "rechts" ? 1 : -1, raised = (float)a[side == "rechts" ? 3 : 4];
                _rig.Bone("Oberarm " + side).localRotation = Quaternion.Euler(raised > 0 ? -raised : shoulder, 0, -4 * s);
                _rig.Bone("Unterarm " + side).localRotation = Quaternion.Euler(raised > 0 ? 0 : elbow, 0, 0);
            }
            if (_stretcher != null)
                _stretcher.Apply((float)a[0], (float)a[1], (float)a[2], _rig.Bone("Oberschenkel rechts").position, _rig.Bone("Oberschenkel links").position);
            Physics.SyncTransforms();
        }

        /// <summary>Neue Lagerung aus dem Protokoll übernehmen: Pose, Klickflächen, Kollider gewichteter Teile, Blut neu verlegen.</summary>
        void FollowPositioning()
        {
            var ev = sim.Events;
            if (ev == null || ev.Count == _eventsSeen) return;
            string latest = null;
            for (int i = _eventsSeen; i < ev.Count; i++)
            {
                if (ev[i].Tag != null && ev[i].Tag.StartsWith("intervention:Positioning:"))
                    latest = ev[i].Tag.Split(':')[2];
                if (ev[i].Tag != null && ev[i].Tag.StartsWith("intervention:Medication:") && ev[i].Tag.IndexOf("fentanyl", System.StringComparison.OrdinalIgnoreCase) >= 0) _opioid = true;
                OperativeIncision(ev[i]);
            }
            _eventsSeen = ev.Count;
            if (latest == null || latest == _positionId) return;
            ApplyPosition(latest);
            BuildRegions();
            foreach (var p in _rig.Parts)
                if (p.Skinned != null && p.Collider != null)
                {
                    var baked = new Mesh { name = p.Info.name + " (Lagerung)" };
                    p.Skinned.BakeMesh(baked);
                    p.Collider.sharedMesh = baked;
                }
            if (_visuals != null) _visuals.Repose();
        }

        bool _thoracotomyDone, _laparotomyDone, _binder;

        /// <summary>
        /// Druckverband am Arm: offene Wunden dieses Arms werden zusammengedrückt (Blendshape „Wundverschluss …“). Genäht wird
        /// im Schockraum nicht — die Naht folgt in OP oder Notaufnahme.
        /// </summary>
        void CompressWounds(NotfallSIM.Core.LogEntry e)
        {
            if (e.Tag == null || !e.Tag.StartsWith("intervention:")) return;
            string id = e.Tag.Substring(e.Tag.LastIndexOf(':') + 1);
            if (id == "kompression_hals")
            {
                // Hals: zwischen C7/T1 und Kinn (kein eigenes Segment im Modell) — Band über der Halswirbelsäule, ≤ 8 cm seitlich
                var c7 = _rig.Data.Header.joints.FirstOrDefault(j => j.name == "C7/T1");
                var md = _rig.Cut?.Mesh;
                if (c7 == null || md == null) return;
                float y0 = c7.pos[1] - 0.02f, y1 = c7.pos[1] + 0.11f;
                if (LiveSkinCut.AddClosure(_rig, "Wundverschluss Hals", i => md.Positions[3 * i + 1] > y0 && md.Positions[3 * i + 1] < y1 && Mathf.Abs(md.Positions[3 * i]) < 0.08f))
                    Debug.Log("[Schnitt] Kompression: Halswunde zusammengedrückt");
                return;
            }
            if (id == "tourniquet") { TourniquetBands(); return; }
            if (id == "beckengurt") { if (!_binder) { _binder = true; Bandage.PelvicBinder(_rig); } return; }
            string side = id == "druckverband_arm_li" ? "links" : id == "druckverband_arm_re" ? "rechts" : null;
            if (side == null) return;
            if (LiveSkinCut.AddClosure(_rig, "Wundverschluss Arm " + side, new[] { "Oberarm " + side, "Unterarm " + side }))
                Debug.Log($"[Schnitt] Druckverband: Wunde am Arm {side} komprimiert");
            // Binde über der Wunde (ohne offene Wunde: Mitte des Unterarms), 8 cm breit
            string seg = "Unterarm " + side; float at = 0.5f; Vector3? spot = null;
            var cut = _rig.Cut;
            if (cut?.Closed != null && cut.Mesh == _rig.Data.Meshes.First(m => m.Info.layer == "skin"))
            {
                var md = cut.Mesh; var h = _rig.Data.Header;
                System.Func<int, string> segOf = i => h.segments[md.Weight0[i] >= 128 ? md.Bones[2 * i] : md.Bones[2 * i + 1]].name;
                System.Func<int, bool> wound = i => cut.Closed[3 * i] * cut.Closed[3 * i] + cut.Closed[3 * i + 1] * cut.Closed[3 * i + 1] + cut.Closed[3 * i + 2] * cut.Closed[3 * i + 2] > 1e-6f;
                int nU = 0, nO = 0; var mid = Vector3.zero;
                for (int i = 0; i < md.Positions.Length / 3; i++)
                    if (wound(i)) { string sn = segOf(i); if (sn.EndsWith("arm " + side)) mid += new Vector3(md.Positions[3 * i], md.Positions[3 * i + 1], md.Positions[3 * i + 2]); if (sn == "Unterarm " + side) nU++; else if (sn == "Oberarm " + side) nO++; }
                if (nU + nO > 0)
                {
                    spot = mid / (nU + nO);
                    seg = nO > nU ? "Oberarm " + side : "Unterarm " + side;
                    at = Bandage.AxisPosition(_rig, seg, i => wound(i) && segOf(i) == seg);
                }
            }
            Bandage.Dressing(_rig, seg, Mathf.Clamp(at, 0.15f, 0.85f), spot, 0.026f);   // Blut schlägt über der Wunde durch
        }

        /// <summary>
        /// Tourniquet sichtbar: schmaler Gurt proximal an jeder Extremität, deren arterielle Blutung es stoppt (Oberschenkel bei
        /// Unterschenkel, Kniekehle, Oberschenkel; Oberarm bei der A. brachialis).
        /// </summary>
        void TourniquetBands()
        {
            var tq = Interventions().FirstOrDefault(i => i.id == "tourniquet");
            if (tq == null || sim?.Scenario?.injuries == null) return;
            var targets = new HashSet<string>(tq.target.Split(','));
            var db = NotfallSIM.Data.InjuryDatabase.Load();
            var segs = new HashSet<string>();
            foreach (var si in sim.Scenario.injuries)
            {
                NotfallSIM.Data.InjuryDefinition def;
                try { def = db.Get(si.injuryId); } catch (KeyNotFoundException) { continue; }
                foreach (var e in def.effects.Where(x => x.effectType == "Hemorrhage" && targets.Contains(x.compartment)))
                {
                    string c = e.compartment;
                    bool left = c.StartsWith("Left");
                    segs.Add(c.Contains("UpperArm") ? (left ? "Oberarm links" : "Oberarm rechts") : (left ? "Oberschenkel links" : "Oberschenkel rechts"));
                }
            }
            foreach (var sg in segs) Bandage.Tourniquet(_rig, sg, sg.StartsWith("Oberschenkel") ? 0.42f : 0.30f);
        }

        static List<NotfallSIM.Data.InterventionDefinition> _interventions;
        static List<NotfallSIM.Data.InterventionDefinition> Interventions()
        {
            if (_interventions != null) return _interventions;
            var f = Path.Combine(NotfallSIM.Data.InjuryDatabase.Root, "interventions.json");
            _interventions = File.Exists(f) ? JsonUtility.FromJson<NotfallSIM.Data.InterventionDatabaseFile>(File.ReadAllText(f)).interventions.ToList() : new List<NotfallSIM.Data.InterventionDefinition>();
            return _interventions;
        }

        /// <summary>
        /// Operativer Zugang, sobald er ausgeführt ist: Reanimationsthorakotomie sofort, sonst bei „Wirksam: …“ nach der Vorlaufzeit.
        /// Clamshell-Thorakotomie bzw. mediane Laparotomie (<see cref="Incisions"/>) öffnen die Haut des Patienten.
        /// </summary>
        void OperativeIncision(NotfallSIM.Core.LogEntry e)
        {
            CompressWounds(e);
            string msg = e.Message ?? "";
            bool done = msg.StartsWith("Wirksam:") || msg.StartsWith("Reanimationsthorakotomie");
            if (!done) return;
            List<SkinCutSpec> specs = null;
            string what = null;
            if (!_thoracotomyDone && msg.IndexOf("thorakotomie", System.StringComparison.OrdinalIgnoreCase) >= 0)
            { _thoracotomyDone = true; specs = Incisions.Clamshell(_rig.Data); what = "Clamshell-Thorakotomie"; }
            else if (!_laparotomyDone && msg.IndexOf("Laparotomie", System.StringComparison.OrdinalIgnoreCase) >= 0)
            { _laparotomyDone = true; specs = Incisions.Laparotomy(_rig.Data); what = "Laparotomie"; }
            if (specs != null) OpenAccess(specs, what);
        }

        /// <summary>Zugang nach Namen („laparotomie“, „thorakotomie“) ohne Vorlaufzeit (Vorschaubilder, Tests).</summary>
        public void OpenAccess(string which) => OpenAccess(which.StartsWith("thora") ? Incisions.Clamshell(_rig.Data) : Incisions.Laparotomy(_rig.Data), which);

        void OpenAccess(List<SkinCutSpec> specs, string what)
        {
            var cuts = new List<SkinCutResult>();
            foreach (var sp in specs) { var r = LiveSkinCut.Apply(_rig, sp); if (r != null) cuts.Add(r); }
            Debug.Log($"[Schnitt] {what}: {cuts.Count} von {specs.Count} Schnitten in die Haut übernommen");
            if (cuts.Count == 0) return;
            _cavity = OpenCavity.Show(_rig, cuts, _cavity); if (_cavity != null) _cavity.SetVisible(!_xrayOn);
            BuildRegions(); if (_visuals != null) _visuals.Repose();
        }

        /// <summary>
        /// Klickflächen genau auf der sichtbaren Haut: Die gelagerte Haut wird einmal „eingefroren“ (BakeMesh), jedes
        /// Hautdreieck gehört zur Region seines dominanten Segments, je Region ein MeshCollider mit BodyRegion.
        /// (Vorher Kapseln/Quader je Segment — die überlappten sich, z. B. traf ein Klick auf die Hand das Becken.)
        /// </summary>
        void BuildRegions()
        {
            var h = _rig.Data.Header;
            var md = _rig.Data.Meshes[0];
            var baked = new Mesh();
            _rig.Skin.BakeMesh(baked, true);              // Haut in Lagerung, Skalierung eingerechnet
            var v = baked.vertices;
            var tris = _rig.Skin.sharedMesh.triangles;    // alle Teilmeshes
            var byRegion = new Dictionary<string, List<int>>();
            for (int t = 0; t < tris.Length; t += 3)
            {
                int vi = tris[t];
                int seg = md.Weight0[vi] >= 128 ? md.Bones[2 * vi] : md.Bones[2 * vi + 1];
                string region = SkinMarks.ExamRegion(h.segments[seg].region);
                if (!byRegion.TryGetValue(region, out var list)) byRegion[region] = list = new List<int>();
                list.Add(tris[t]); list.Add(tris[t + 1]); list.Add(tris[t + 2]);
            }
            if (_regionsRoot != null) { _regionsRoot.gameObject.SetActive(false); Destroy(_regionsRoot.gameObject); }
            var parent = new GameObject("Klickflächen").transform;
            _regionsRoot = parent;
            parent.SetParent(transform, false);
            parent.SetPositionAndRotation(_rig.Skin.transform.position, _rig.Skin.transform.rotation);
            foreach (var kv in byRegion)
            {
                var map = new Dictionary<int, int>();
                var verts = new List<Vector3>();
                var idx = new int[kv.Value.Count];
                for (int k = 0; k < idx.Length; k++)
                {
                    int o = kv.Value[k];
                    if (!map.TryGetValue(o, out int ni)) { ni = verts.Count; map[o] = ni; verts.Add(v[o]); }
                    idx[k] = ni;
                }
                var mesh = new Mesh { name = "Klickfläche " + kv.Key };
                if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(verts);
                mesh.SetTriangles(idx, 0);
                mesh.RecalculateBounds();
                var go = new GameObject("Region " + kv.Key);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                go.AddComponent<BodyRegion>().Configure(sim, kv.Key);
            }
            Destroy(baked);
        }

        void MarkInjuries()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "NotfallSIM", "anatomy", "anatomy.json");
            if (sim == null || sim.Scenario == null || !File.Exists(path)) return;
            var map = JsonUtility.FromJson<AnatomyInjuryMapFile>(File.ReadAllText(path));
            var present = new HashSet<string>(sim.Scenario.injuries.Select(i => i.injuryId));
            foreach (var e in map.injuries.Where(x => present.Contains(x.injuryId)))
                foreach (var pat in e.meshes)
                    foreach (var p in _rig.Parts.Where(p => Regex.IsMatch(p.Info.name, pat)))
                        _injured.Add(p);
        }

        // ---------------------------------------------------------------- Bedienung (Buttons)

        public void ToggleXRay()
        {
            if (_rig == null) return;
            _xrayOn = !_xrayOn;
            // Werkstoffe merken statt neu zusammenzustellen: Wundwände (Teilnetz 2) und verdeckte Hose gingen sonst nach dem Röntgenblick verloren
            if (_xrayOn) { _skinMats = _rig.Skin.sharedMaterials; _rig.Skin.sharedMaterials = new[] { _xray, _xray }; }
            else
            {
                var ms = (_skinMats ?? new[] { _skin, _shorts }).ToList(); if (_rig.Skin.sharedMesh.subMeshCount > 2 && ms.Count < 3) ms.Add(AnatomyBuilder.WoundWallMaterial());
                _rig.Skin.sharedMaterials = ms.ToArray();
            }
            _rig.Skin.shadowCastingMode = _xrayOn ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            if (_dress != null) foreach (var r in _dress.Renderers()) if (r != null) r.forceRenderingOff = _xrayOn;   // nicht enabled: das kostet das Umgebungslicht (CrashRig.SetVisible)
            if (_cavity != null) _cavity.SetVisible(!_xrayOn);
            if (_xrayOn && !_collidersBuilt) BuildPartColliders();
            ApplyLayers();
            if (xrayButtonLabel) xrayButtonLabel.text = _xrayOn ? "Röntgenblick aus" : "Röntgenblick";
            if (!_xrayOn && hoverLabel) hoverLabel.text = "";
        }

        /// <summary>„bone“, „organ“ (inkl. Gehirn), „vessel“ (Arterien und Venen), „nerve“, „muscle“.</summary>
        public void ToggleLayer(string layer)
        {
            if (!_layerOn.ContainsKey(layer)) return;
            _layerOn[layer] = !_layerOn[layer];
            ApplyLayers();
        }

        public void ToggleInjuries() => ShowInjuries(!_injuriesShown);

        public void ShowInjuries(bool on)
        {
            _injuriesShown = on && sim != null && sim.Ended; // erst nach Szenarioende — sonst wäre die Diagnose verraten
            foreach (var p in _injured) p.Renderer.sharedMaterial = _injuriesShown ? _highlight : LayerMaterial(p.Info);
            ApplyLayers();
        }

        static string Group(string layer) => layer == "artery" || layer == "vein" ? "vessel" : layer == "brain" ? "organ" : layer;

        void ApplyLayers()
        {
            foreach (var p in _rig.Parts)
            {
                bool amputated = _visuals != null && _visuals.HiddenParts.Contains(p);
                p.Renderer.enabled = _xrayOn && !amputated && (_layerOn[Group(p.Info.layer)] || (_injuriesShown && _injured.Contains(p)));
                if (p.Collider) p.Collider.enabled = p.Renderer.enabled; // ausgeblendete Ebenen verdecken den Mauszeiger nicht
            }
            // Ebenen-Knöpfe: ausgeschaltete Ebene abgedunkelt
            for (int i = 0; i < layerButtons.Length && i < layerButtonIds.Length; i++)
                if (layerButtons[i] && _layerOn.TryGetValue(layerButtonIds[i], out var on))
                    layerButtons[i].color = on ? new Color(0.25f, 0.27f, 0.30f) : new Color(0.10f, 0.11f, 0.12f);
        }

        /// <summary>Kollider für den Namen unter der Maus (Ebene „Ignore Raycast“, stören die Untersuchung nicht).
        /// Werden nach dem Start verteilt über mehrere Bilder erzeugt, damit der erste Röntgenblick nicht ruckelt;
        /// ein vorzeitiges Einschalten baut den Rest sofort.</summary>
        void BuildPartColliders()
        {
            foreach (var p in _rig.Parts) AddPartCollider(p);
            _collidersBuilt = true;
        }

        void AddPartCollider(AnatomyPart p)
        {
            if (p.Collider) return;
            p.Renderer.gameObject.layer = 2;
            p.Collider = p.Renderer.gameObject.AddComponent<MeshCollider>();
            if (p.Skinned != null)
            {
                // Muskeln: Form in der aktuellen Lagerung (Arme auf der Trage), ohne Transform-Skalierung wie ein MeshFilter
                var baked = new Mesh { name = p.Info.name + " (Lagerung)" };
                p.Skinned.BakeMesh(baked);
                p.Collider.sharedMesh = baked;
            }
            else p.Collider.sharedMesh = p.Filter.sharedMesh;
            p.Collider.enabled = p.Renderer.enabled;
        }

        System.Collections.IEnumerator BuildPartCollidersGradually()
        {
            int k = 0;
            foreach (var p in _rig.Parts)
            {
                if (_collidersBuilt) yield break;
                AddPartCollider(p);
                if (++k % 12 == 0) yield return null;
            }
            _collidersBuilt = true;
        }

        // ---------------------------------------------------------------- Laufzeit

        void Update()
        {
            if (_rig == null || sim == null || sim.Engine == null) return;
            if (_xrayOn && hoverLabel && _cam) Hover();
            FollowPositioning();
            if (sim.Paused) return; // Pause: Atmung steht
            var v = sim.Vitals;

            // Atmung: Brustkorb rechts/links und Bauch; beim Spannungspneu hebt sich die betroffene Seite kaum
            float rr = v.CardiacArrest ? 0 : (float)v.RespirationRate_bpm;
            _breathPhase = (_breathPhase + Time.deltaTime * rr / 60f) % 1f;
            float b = (1 - Mathf.Cos(2 * Mathf.PI * _breathPhase)) / 2;
            float depth = v.Intubated ? 1f : Mathf.Lerp(1f, 0.6f, Mathf.Clamp01((rr - 20) / 20));
            float tp = Mathf.Clamp01((float)sim.Engine.InjuryLevel("spannungspneu_links"));
            if (_bsRight >= 0) _rig.Skin.SetBlendShapeWeight(_bsRight, 100 * b * depth);
            if (_bsLeft >= 0) _rig.Skin.SetBlendShapeWeight(_bsLeft, 100 * b * depth * (1 - 0.9f * tp));
            if (_bsAbd >= 0) _rig.Skin.SetBlendShapeWeight(_bsAbd, 100 * b * depth * 0.8f);

            if (_cavity != null) _cavity.Beat(v.HeartRate_bpm, v.CardiacArrest);
            // Augen: Lider nach Bewusstseinslage, Pupillen (Einklemmung, Opioid, Stillstand)
            if (_dress?.Eyes != null)
            {
                double t = v.SimTime_s;
                if (v.CardiacArrest && double.IsNaN(_arrestAt)) _arrestAt = t; else if (!v.CardiacArrest) _arrestAt = double.NaN;
                _dress.Eyes.Set(EyeSigns.Evaluate(v.GCS, v.Intubated, v.CardiacArrest, v.CardiacArrest ? t - _arrestAt : 0, v.Anisocoria, _lesionSide, _opioid, v.BloodLossFraction));
            }

            // Hautfarbe aus der Durchblutung (skin.json): Blässe, Schweiß, Marmorierung, Zyanose aus kapillärem Desoxy-Hb
            if (_skin.HasProperty("_Pallor") && AnatomyBuilder.SkinData != null)
            {
                var st = SkinPerfusion.Evaluate(AnatomyBuilder.SkinData, v);
                _skin.SetFloat("_Pallor", st.Pallor);
                _skin.SetFloat("_Sweat", st.Sweat);
                _skin.SetFloat("_Mottling", st.Mottling);
                _skin.SetFloat("_Cyanosis", st.Cyanosis);
                _dress?.Eyes?.SetColor(st.Pallor, 0.15f);
                return;
            }
            float pale = Mathf.Clamp01(((float)v.BloodLossFraction - 0.15f) / 0.3f);
            float cyan = Mathf.Clamp01((92f - (float)v.SpO2_percent) / 20f);
            if (v.CardiacArrest) { pale = 1; cyan = Mathf.Max(cyan, 0.5f); }
            _skin.color = Color.Lerp(Color.Lerp(SkinTone, Pale, pale * 0.8f), Cyanotic, cyan * 0.7f);
        }

        void Hover()
        {
            Vector2 mouse;
#if ENABLE_INPUT_SYSTEM
            var m = UnityEngine.InputSystem.Mouse.current;
            if (m == null) return;
            mouse = m.position.ReadValue();
#else
            mouse = Input.mousePosition;
#endif
            var ray = _cam.ScreenPointToRay(mouse);
            if (Physics.Raycast(ray, out var hit, 10f, 1 << 2))
            {
                var part = _rig.Parts.FirstOrDefault(p => p.Renderer.gameObject == hit.collider.gameObject);
                hoverLabel.text = part != null && part.Renderer.enabled ? HoverText(part) : "";
            }
            else hoverLabel.text = "";
        }

        // ---------------------------------------------------------------- Gewebeeigenschaften

        static TissueDatabase _tissues;
        static bool _tissuesTried;
        readonly Dictionary<AnatomyPart, string> _hoverText = new Dictionary<AnatomyPart, string>();

        /// <summary>Gewebedatenbank (StreamingAssets/NotfallSIM/tissues.json); null, wenn die Datei fehlt.</summary>
        public static TissueDatabase Tissues
        {
            get
            {
                if (_tissuesTried) return _tissues;
                _tissuesTried = true;
                string path = Path.Combine(Application.streamingAssetsPath, "NotfallSIM", "tissues.json");
                try
                {
                    if (File.Exists(path)) _tissues = new TissueDatabase(JsonUtility.FromJson<TissueDatabaseFile>(File.ReadAllText(path)));
                    else Debug.LogWarning("[Patient] tissues.json fehlt — keine Gewebeeigenschaften im Röntgenblick.");
                }
                catch (System.Exception e) { Debug.LogWarning("[Patient] tissues.json nicht lesbar: " + e.Message); }
                return _tissues;
            }
        }

        /// <summary>Gewebe eines Anatomieteils (null ohne Datenbank oder Zuordnung).</summary>
        public static TissueEntry TissueOf(AnatomyPart part) => Tissues?.For(part.Info.name, part.Info.layer);

        /// <summary>Name der Struktur, darunter klein die belegten mechanischen Eigenschaften des Gewebes.</summary>
        string HoverText(AnatomyPart part)
        {
            if (_hoverText.TryGetValue(part, out var text)) return text;
            var tissue = TissueOf(part);
            text = tissue == null ? part.Info.label : part.Info.label + "\n<size=72%><color=#C8D2DC>" + TissueDatabase.Summary(tissue) + "</color></size>";
            _hoverText[part] = text;
            return text;
        }

        // ---------------------------------------------------------------- Platzhalter ohne body.bin

        void Region(string name, PrimitiveType type, Vector3 pos, Vector3 euler, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos; go.transform.localEulerAngles = euler; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = _skin;
            go.AddComponent<BodyRegion>().Configure(sim, name);
        }

        void BuildFallback()
        {
            _skin = AnatomyBuilder.Lit(SkinTone, 0.3f);
            float y = mattressTop + 0.1f;
            var limb = new Vector3(90, 0, 0);
            Region("Kopf", PrimitiveType.Sphere, new Vector3(0, y + 0.03f, 0.82f), Vector3.zero, new Vector3(0.21f, 0.21f, 0.24f));
            Region("Thorax", PrimitiveType.Cube, new Vector3(0, y, 0.46f), Vector3.zero, new Vector3(0.44f, 0.20f, 0.42f));
            Region("Abdomen", PrimitiveType.Cube, new Vector3(0, y, 0.13f), Vector3.zero, new Vector3(0.38f, 0.17f, 0.26f));
            Region("Becken", PrimitiveType.Cube, new Vector3(0, y, -0.14f), Vector3.zero, new Vector3(0.40f, 0.19f, 0.28f));
            Region("Oberschenkel rechts", PrimitiveType.Capsule, new Vector3(-0.11f, y, -0.52f), limb, new Vector3(0.15f, 0.22f, 0.15f));
            Region("Oberschenkel links", PrimitiveType.Capsule, new Vector3(0.11f, y, -0.52f), limb, new Vector3(0.15f, 0.22f, 0.15f));
            Region("Unterschenkel rechts", PrimitiveType.Capsule, new Vector3(-0.11f, y, -0.95f), limb, new Vector3(0.12f, 0.21f, 0.12f));
            Region("Unterschenkel links", PrimitiveType.Capsule, new Vector3(0.11f, y, -0.95f), limb, new Vector3(0.12f, 0.21f, 0.12f));
            Region("Arm rechts", PrimitiveType.Capsule, new Vector3(-0.29f, y, 0.32f), limb, new Vector3(0.10f, 0.30f, 0.10f));
            Region("Arm links", PrimitiveType.Capsule, new Vector3(0.29f, y, 0.32f), limb, new Vector3(0.10f, 0.30f, 0.10f));
        }
    }
}
