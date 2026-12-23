using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NotfallSIM.Crash
{
    /// <summary>Was die Sandbox einstellt.</summary>
    public class CrashParams
    {
        public string MechanismId = "pkw_frontal"; // pkw_frontal, pkw_seite, motorrad, fussgaenger, sturz_hoehe
        public float Speed_kmh = 50;              // beim Sturz: Höhe in m
        public bool Belted = true;
        public bool Airbag = true;                // nur PKW frontal
        public float Height_m = 1.80f, Mass_kg = 80;
        public bool Male = true;
        public int Age = 35;                      // Alter (Risikokurven nach Alter, Patient im Schockraum)
        /// <summary>Fahrzeuge als verformbares Gerüst (SoftBody/SoftImpact): frontal und seitlich rechnet das Gerüst den Stoß,
        /// in den übrigen Modi formt es die Delle, deren Tiefe das jeweilige Stoßmodell liefert.</summary>
        public bool SoftVehicle = true;   // wieder Standard: HIC 236 statt > 20 000, seit Gelenkanschläge, Airbag und Gurt nachgeben (Unity 14.11.2026)
        public string MotoConfig = "413-6,7/13,4";  // ISO-13232-Anprallkonfiguration bzw. "alleinsturz" (vehicle_model.json › motorcycleConfigs)
        public int Seed = 1;
        /// <summary>Sturz: Landelage fest (Index in <see cref="CrashRig.FallLandingLabels"/>) oder −1 = zufällig.</summary>
        public int FallLanding = -1;
        public OccupantState Occupant = OccupantState.Entspannt;   // Muskeltonus (muscle_tone.json)
        public bool SoftContact = true;           // nachgiebiger Kontakt am Körper (SoftContact, impact_model.json) statt starrer Kollision
        /// <summary>Frei gestellter Unfall (MechanismId "szenario"): Fahrzeuge, Insassen, Fußgänger, Hindernisse.</summary>
        public TrafficScenario Traffic;
        /// <summary>Welche Person des Szenarios Patient wird (Index in <see cref="CrashRig.Humans"/>).</summary>
        public int Patient;
    }

    /// <summary>
    /// Vorlauf vor dem Aufprall: Fahrzeuge fahren einige Sekunden (Insasse bzw. stehender Fußgänger wird bis zum
    /// Aufprall mitgeführt bzw. gehalten), beim Sturz fällt der Körper frei aus der eingestellten Höhe (mit Luftwiderstand).
    /// Gerechnet mit grobem Schritt (1 ms) ohne Messung; der Aufprall danach wie bisher mit 0,1 ms.
    /// </summary>
    public class CrashApproach
    {
        public float Duration_s;                                   // Fahrzeuge: Dauer des Vorlaufs
        public readonly List<(Rigidbody rb, Vector3 v)> Carry = new List<(Rigidbody, Vector3)>();  // kinematisch bewegt
        public bool HoldRagdoll;                                   // Ragdoll kinematisch mitführen, am Ende freigeben
        public Vector3 RagdollVelocity;                            // Geschwindigkeit des Ragdolls im Vorlauf und bei Freigabe
        public bool Fall;                                          // freier Fall bis FallReleaseY (Becken)
        public float FallReleaseY, TerminalVelocity_m_s = 55;
    }

    /// <summary>
    /// Baut eine Unfallsituation (Fahrzeug bzw. Untergrund + Ragdoll), lässt sie mit feinem Zeitschritt
    /// laufen und liefert die Messwerte für <see cref="InjuryRisk"/>.
    ///
    /// Vereinfachungen (didaktisch, siehe docs/LITERATUR.md):
    /// - PKW frontal als Schlittentest: das Fahrzeug folgt einem Halbsinus-Puls (Dauer aus Masse und Frontsteifigkeit);
    ///   über die Knautschzone hinaus drücken Armaturenbrett und Lenkrad ein (vehicle_model.json › frontal).
    /// - PKW seitlich: Feder-Masse-Modell (<see cref="SideImpactState"/>), die Fahrertür dringt ein und bleibt eingedrückt.
    /// - Fußgänger: Fahrzeugfront mit konstanter Geschwindigkeit, danach Bremsung; Frontteile nachgiebig mit Federweg.
    /// - Sturz: freier Fall aus der Höhe mit Luftwiderstand (Endgeschwindigkeit 55 bzw. 75 m/s, Füße voran).
    /// - Vorlauf: Fahrzeuge fahren 3 s; Insasse und Fußgänger werden dabei kinematisch gehalten (keine Haltungsänderung).
    /// - Motorrad: Maschine stoppt am Hindernis, Fahrer fliegt weiter. Helm dämpft die Kopfbeschleunigung pauschal.
    /// </summary>
    public partial class CrashRig : MonoBehaviour
    {
        /// <summary>Sturz aus der Höhe: Lage beim Aufprall (0 Füße voran, 1 Seite, 2 Rücken), sonst −1.</summary>
        public int FallOrientation { get; private set; } = -1;
        /// <summary>Landelagen beim Sturz (Index = <see cref="FallOrientation"/>, <see cref="CrashParams.FallLanding"/>).</summary>
        public static readonly string[] FallLandingLabels = { "Füße voran", "Seitenlage", "Rückenlage", "Gesäß voran" };
        [Tooltip("Physikschritt während des Aufpralls (s). Crashtests messen mit ≥ 10 kHz; 0,5 ms ist ein Kompromiss.")]
        [SerializeField] float crashStep_s = 0.0001f; // 10 kHz: nötig für den Kopffilter CFC 1000 (SAE J211)
        [Tooltip("VERIFY: umschalten, falls die Knie nach hinten durchknicken.")]
        [SerializeField] bool invertKneeFlexion = false;
        [Tooltip("Pauschale Dämpfung der Kopfbeschleunigung durch den Helm (didaktische Setzung).")]
        [SerializeField] float helmetHeadFactor = 0.6f;
        /// <summary>Abstand Hinterkopf–Kopfstütze (m), Annahme.</summary>
        public const float HeadRestBackset_m = 0.06f;

        public Ragdoll Ragdoll { get; private set; }
        public bool Running { get; private set; }
        /// <summary>Zeit im berechneten Crash (s) — während der Berechnung bzw. der Wiedergabe.</summary>
        public float SimTime => Playing ? PlaybackTime : _simTime;
        public Transform CameraTarget => Ragdoll?.Pelvis.transform;
        /// <summary>Fahrtrichtung eines Fahrzeugs, das auf die Person zufährt (Fußgänger, PKW trifft Motorrad) — die Kamera stellt sich seitlich dazu; sonst null.</summary>
        public Vector3 OpponentTravel { get; private set; }

        readonly List<GameObject> _spawned = new List<GameObject>();
        /// <summary>Fahrzeugteile, die beim nachgiebigen Kontakt als Gegenstand mit eigener Steifigkeit angemeldet werden.</summary>
        readonly List<GameObject> _softParts = new List<GameObject>();

        /// <summary>Nachgiebige Fahrzeugteile anmelden (nach <see cref="RegisterSoftBody"/>, das die Anmeldungen leert). Anzahl.</summary>
        /// <summary>
        /// Der Airbag stützt den Brustkorb flächig; das Sternum ist hier ein eigener leichter Körper für die Brustkorbdeflexion
        /// (Gurt, Lenkrad). Träfe der Airbag ihn allein, drückte er ihn bis zum Anschlag ein (90 mm, 1 700 g am Sternum).
        /// Hände und Unterarme: Der Sack entfaltet sich zwischen den Armen am Lenkrad (Annahme).
        /// </summary>
        void AirbagSparesSternum()
        {
            if (_airbags.Count == 0) return;
            foreach (var rd in AllRagdolls())
            {
                if (rd == null) continue;
                var spared = rd.Segments.Keys.Where(k => k.StartsWith("Hand") || k.StartsWith("Unterarm")).SelectMany(rd.CollidersOf).ToList();
                if (rd.Sternum != null) spared.AddRange(rd.Sternum.GetComponentsInChildren<Collider>());
                foreach (var bag in _airbags) bag.Ignore(spared);
            }
        }

        int RegisterSoftVehicleParts()
        {
            var vm = LoadVehicleModel();
            if (vm == null) return 0;
            // Fußgängerfront (nur die dafür vorgesehenen Teile) und Innenraum/Außenhaut (alle Fahrzeugteile nach Namen):
            // ohne Anmeldung wäre jedes Teil starr — ein Kopfanprall an Tür, Dach oder Lenkrad ergäbe HIC > 20 000
            var done = new HashSet<Collider>();
            int n = 0;
            Action<Collider, VehiclePart> reg = (col, part) =>
            {
                if (col == null || part == null || col.isTrigger || !done.Add(col)) return;
                var def = new SandboxObject
                {
                    id = "fahrzeug:" + part.part, label = part.part, kind = "stumpf", mode = "statisch", shape = "box",
                    stiffness_N_m = part.stiffness_N_m, clearance_m = part.clearance_m, narrow = part.narrow, sourceId = part.sourceId,
                    crush = part.crush != null && part.crush.Valid ? part.crush : null
                };
                // Fahrzeug kinematisch bzw. Boden: unendlich schwer (keine Masse im Kontakt); Motorrad (bewegt): mit seiner Masse.
                // Kontaktfläche aus der Geometrie
                var rbo = col.attachedRigidbody != null && !col.attachedRigidbody.isKinematic ? col.attachedRigidbody : null;
                SoftContact.RegisterObject(col, def, rbo, 0, col.transform.lossyScale, 0);
                n++;
            };
            if (vm.pedestrianFront != null)
                foreach (var go in _softParts)
                    if (go != null) reg(go.GetComponent<Collider>(), Array.Find(vm.pedestrianFront, x => x.part == go.name));
            if (vm.interior != null)
            {
                var bodies = new HashSet<Transform>(AllRagdolls().Where(r => r != null && r.Root != null).Select(r => r.Root.transform));
                foreach (var go in _spawned)
                {
                    if (go == null || bodies.Contains(go.transform)) continue;
                    foreach (var col in go.GetComponentsInChildren<Collider>())
                    {
                        string name = col.name;
                        // nur Fahrzeugteile (kinematisch), Boden und Motorrad (bewegt, aber ebenfalls ein Fahrzeug)
                        if (col.attachedRigidbody != null && !col.attachedRigidbody.isKinematic && !col.attachedRigidbody.name.StartsWith("Motorrad")) continue;
                        var part = Array.Find(vm.interior, x => x.part == name)
                                   ?? vm.interior.Where(x => name.StartsWith(x.part)).OrderByDescending(x => x.part.Length).FirstOrDefault();
                        // Frontscheibe von innen wie von außen
                        if (part == null && name == "Windschutzscheibe" && vm.pedestrianFront != null) part = Array.Find(vm.pedestrianFront, x => x.part == name);
                        reg(col, part);
                    }
                }
            }
            SoftContact.WatchAll(_spawned.Where(g => g != null).SelectMany(g => g.GetComponentsInChildren<Collider>(true)));
            return n;
        }

        // ------------------------------------------------------------------ Aufbau

        public void Clear()
        {
            _softParts.Clear();
            _pedVisual = null;
            OpponentTravel = Vector3.zero;
            _visuals.Clear();
            VehicleReport = null;
            // Sofort deaktivieren: Destroy greift erst am Ende des Frames, die neuen Teile entstehen am selben Ort.
            foreach (var go in _spawned) if (go) { go.SetActive(false); Destroy(go); }
            _spawned.Clear();
            _airbags.Clear();
            if (Ragdoll != null && Ragdoll.Root) { Ragdoll.Root.SetActive(false); Destroy(Ragdoll.Root); }
            foreach (var h in Humans) if (h.Rd != null && h.Rd.Root) { h.Rd.Root.SetActive(false); Destroy(h.Rd.Root); }
            Humans.Clear();
            _trafficVehicles.Clear();
            Shoulder = null; Lap = null;   // Gurt des vorigen Laufs: seine Körper gibt es nicht mehr
            Ragdoll = null;
        }

        GameObject Part(Transform parent, string name, Vector3 localPos, Vector3 size, Color color, bool counts = true, bool visible = true, float tiltX = 0, float tiltZ = 0)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(tiltX, 0, tiltZ);
            go.transform.localScale = size;
            go.AddComponent<CrashSurface>().countsForInjury = counts;
            var r = go.GetComponent<Renderer>();
            if (visible) { r.material = CrashPhysics.Mat(color); InteriorLook.Apply(go, name, size); } else r.enabled = false;
            return go;
        }

        GameObject Vehicle(string name, Vector3 pos)
        {
            var root = new GameObject(name);
            root.transform.position = pos;
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            _spawned.Add(root);
            return root;
        }

        [Tooltip("Vorlauf der Fahrzeuge vor dem Aufprall (s).")]
        [SerializeField] float approachTime_s = 3f;
        [Tooltip("Physikschritt im Vorlauf (s) — grob, ohne Messung.")]
        [SerializeField] float approachStep_s = 0.001f;

        /// <summary>Erzeugte Fahrzeugmodelle (sichtbar, verformbar; Verformung wird mit aufgezeichnet).</summary>
        readonly List<VehicleVisual> _visuals = new List<VehicleVisual>();

        /// <summary>Verformbares Gerüst für alle Fahrzeuge dieses Aufbaus (<see cref="CrashParams.SoftVehicle"/>).</summary>
        bool _softVehicles;

        VehicleVisual CarModel(Transform parent, CarProfile p, Color paint, Vector3 localPos, float yaw, Func<DeformState> source = null, double mass_kg = 1500)
        {
            var v = VehicleVisual.Car(parent, p, paint, localPos, Quaternion.Euler(0, yaw, 0));
            v.Source = source;
            // Gerüst statt berechneter Form: die Tiefe kommt weiter aus dem Stoßmodell (source), die Form aus Punkten und Balken
            if (_softVehicles && source != null) AttachDent(v, mass_kg);
            _visuals.Add(v);
            return v;
        }

        // ---- Fußgänger: Dellen in Stoßfänger und Haube aus der größten Kontaktkraft je Körperteil (Kraft / Steifigkeit, höchstens
        //      der Federweg des Teils, vehicle_model.json › pedestrianFront), Ort = Lage des Körperteils in diesem Moment
        VehicleVisual _pedVisual;
        float _pedBumper, _pedBumperX;
        readonly Dictionary<string, float> _pedTop = new Dictionary<string, float>();

        void StepPedestrianDents()
        {
            if (_pedVisual == null || _pedVisual.Dent == null || Ragdoll == null || _pedVisual.Go == null) return;
            var vm = LoadVehicleModel();
            if (vm == null || vm.pedestrianFront == null) return;
            var tr = _pedVisual.Go.transform;
            int id = 0;
            foreach (var kv in Ragdoll.Segments)
            {
                id++;
                var cols = Ragdoll.CollidersOf(kv.Key).ToList();   // an Beinen und Armen hängt der Kollider an einem Kindobjekt
                if (cols.Count == 0) continue;
                foreach (var part in vm.pedestrianFront)
                {
                    bool bumper = part.part == "Stoßfänger", hood = part.part == "Motorhaube" || part.part == "Haubenvorderkante";
                    if (!bumper && !hood) continue;
                    float f = cols.Max(col => SoftContact.PeakWith(col, "fahrzeug:" + part.part).Force_N);
                    if (f <= 0) continue;
                    float depth = (float)part.Depth_m(f);
                    var local = tr.InverseTransformPoint(kv.Value.worldCenterOfMass);
                    if (bumper)
                    {
                        if (depth > _pedBumper) { _pedBumper = depth; _pedBumperX = local.x; }
                    }
                    else
                    {
                        string key = kv.Key + part.part;
                        float old; _pedTop.TryGetValue(key, out old);
                        if (depth <= old + 0.002f) continue;
                        _pedTop[key] = depth;
                        // Kopf drückt kleiner und tiefer ein als Rumpf oder Becken
                        _pedVisual.Dent.SetTop(id * 4 + (part.part == "Motorhaube" ? 0 : 1), local.x, local.z, kv.Key == "Kopf" ? 0.12 : 0.22, depth);
                    }
                }
            }
        }

        SoftDent AttachDent(VehicleVisual v, double mass_kg = 1500)
        {
            var car = SoftCar.Build(v.Profile, mass_kg);
            v.SoftSkin = new SoftSkin(v.Shape, car.Body);
            v.Dent = new SoftDent(car);
            return v.Dent;
        }

        /// <summary>Normaler PKW-Umriss (Fußgänger-Front, Unfallgegner), Länge L, Front bei z = L/2.</summary>
        static CarProfile SedanProfile(float L = 4.4f, float W = 1.75f, bool wheels = true) =>
            CarProfile.Make(L, W, 2.65f, 0.25f, 0.95f, 0.95f, -L / 2 + 0.7f, 1.0f, -1.0f, 0.15f, 1.38f, L / 2 - 1.45f, 0.92f, 0.84f, wheels);

        /// <summary>
        /// PKW-Umriss um den Innenraum eines Insassen (Sitzhöhe des Ragdolls), Koordinaten wie das Fahrzeug:
        /// vordere Hüfte bei zFront, Boden bei floorY, Armaturenbrett bei dashZ. Die Mitte der Länge liegt bei <paramref name="centerZ"/>.
        /// </summary>
        static CarProfile CabinProfile(float L, float W, float wheelbase, float floorY, float hipY, float zFront, float dashZ, float centerZ, bool rearRow, bool wheels)
        {
            float belt = hipY + 0.15f, roof = hipY + 1.05f;
            Func<float, float> z = v => v - centerZ;   // Fahrzeug- → Modellkoordinaten
            return CarProfile.Make(L, W, wheelbase, Mathf.Max(0.02f, floorY - 0.03f), belt, belt - 0.05f,
                z(rearRow ? zFront - 1.6f : zFront - 1.05f), belt + 0.05f, z(rearRow ? zFront - 1.05f : zFront - 0.5f), z(zFront + 0.36f), roof,
                z(dashZ + 0.14f), hipY + 0.42f, Mathf.Min(0.95f, hipY + 0.05f), wheels);
        }

        /// <summary>Nur sichtbares Teil (ohne Kollider), z. B. Fahrzeugfront, Barriere, Unfallgegner.</summary>
        GameObject Visual(Transform parent, string name, Vector3 localPos, Vector3 size, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.GetComponent<Collider>().enabled = false;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().material = CrashPhysics.Mat(color);
            InteriorLook.Apply(go, name, size);
            if (parent == null) _spawned.Add(go);
            return go;
        }

        /// <summary>Körper (und ihre Kinder) vor dem Start verschieben.</summary>
        static void Shift(IEnumerable<Rigidbody> bodies, Vector3 offset)
        {
            foreach (var rb in bodies) rb.transform.position += offset;
        }

        /// <summary>Fahrzeug samt Insasse fährt im Vorlauf mit v auf den Aufprallort zu; die Szene startet um v·t zurück.</summary>
        void Drive(CrashApproach a, Vector3 v, bool withRagdoll)
        {
            var bodies = _spawned.Where(g => g != null).Select(g => g.GetComponent<Rigidbody>()).Where(rb => rb != null && rb.isKinematic).ToList();
            foreach (var rb in bodies) a.Carry.Add((rb, v));
            a.RagdollVelocity = v;
            Shift(bodies, -v * approachTime_s);
            if (withRagdoll) Ragdoll.Root.transform.position += -v * approachTime_s;
        }

        void Ground()
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "Boden";
            GlassCrumbs.GroundY = 0;
            g.transform.position = new Vector3(0, -0.25f, 0);
            g.transform.localScale = new Vector3(1000, 0.5f, 1000);   // Anfahrt bis 100 m
            g.AddComponent<CrashSurface>().kind = "ground";
            g.GetComponent<Renderer>().material = CrashPhysics.Mat(new Color(0.32f, 0.34f, 0.36f));
            _spawned.Add(g);
        }

        /// <summary>Fahrbahn unter dem Fahrzeugboden im Schlittenmodus (m): Bodenhöhe eines üblichen PKW.</summary>
        const float RoadDrop_m = 0.27f;
        /// <summary>Fahrbahn tiefer zeichnen; die unsichtbare Kollisionsfläche des Bodens bleibt, wo sie war.</summary>
        void LowerRoad()
        {
            var g = _spawned.Find(x => x != null && x.name == "Boden"); if (g != null) g.GetComponent<Renderer>().enabled = false;
            Visual(null, "Fahrbahn", new Vector3(0, -0.25f - RoadDrop_m, 0), new Vector3(1000, 0.5f, 1000), new Color(0.32f, 0.34f, 0.36f));
            GlassCrumbs.GroundY = -RoadDrop_m;
        }

        /// <summary>Baut die Szene für die gewählten Parameter und gibt die Dauer der Simulation zurück.</summary>
        public float Build(CrashParams p, out Action<float, float> drive) => Build(p, out drive, out _);

        /// <summary>Wie oben, dazu der Vorlauf (Anfahrt bzw. freier Fall). Die Szene steht danach am Anfang des Vorlaufs.</summary>
        public float Build(CrashParams p, out Action<float, float> drive, out CrashApproach approach)
        {
            Clear();
            _softVehicles = p.SoftVehicle;
            Ground();
            float H = p.Height_m;
            float v = p.Speed_kmh / 3.6f;
            drive = null;
            approach = new CrashApproach { Duration_s = approachTime_s, HoldRagdoll = true };
            var rng = new System.Random(p.Seed);
            FallOrientation = -1;

            switch (p.MechanismId)
            {
                case "pkw_frontal":
                case "pkw_seite":
                case "pkw_heck":
                {
                    var d = RagdollBuilder.Dims(H);
                    float hipY = d.KneeToSole + 0.05f;       // Füße (Haut inkl. Ferse) knapp über dem Fahrzeugboden
                    float seatTop = hipY - d.ThighRadius;    // Oberschenkel liegen auf der Sitzfläche
                    bool frontal = p.MechanismId == "pkw_frontal", rear = p.MechanismId == "pkw_heck";
                    var car = Vehicle("Fahrzeug", Vector3.zero);
                    var t = car.transform;
                    // Innenraum von der linken Seitenwand (x = −0,45, Fahrerplatz bei x = 0) bis zur rechten (x = 1,35)
                    Part(t, "Fußraum Boden", new Vector3(0.45f, -0.025f, 0.2f), new Vector3(1.7f, 0.05f, 2f), new Color(0.2f, 0.2f, 0.22f));
                    Part(t, "Sitzpolster", new Vector3(0, seatTop - 0.06f, -0.02f), new Vector3(0.52f, 0.12f, 0.52f), new Color(0.15f, 0.15f, 0.17f), counts: false);
                    Part(t, "Lehne", new Vector3(0, hipY + 0.3f, -0.08f * H - 0.06f), new Vector3(0.52f, 0.75f, 0.1f), new Color(0.15f, 0.15f, 0.17f), counts: false);
                    // Armaturenbrett, Lenkrad und Fahrertür sind eigene (kinematische) Körper: sie können eindrücken
                    var dash = Vehicle("Armaturenbrett", Vector3.zero);
                    Part(dash.transform, "Armaturenbrett", new Vector3(0.45f, hipY + 0.08f, d.HipToKnee + 0.2f), new Vector3(1.68f, 0.3f, 0.16f), new Color(0.25f, 0.25f, 0.28f));
                    Part(t, "Windschutzscheibe", new Vector3(0, hipY + 0.82f, 0.62f), new Vector3(1.4f, 0.04f, 0.9f), Color.clear, visible: false, tiltX: -55);
                    Part(t, "Dach", new Vector3(0, hipY + 1.0f, -0.1f), new Vector3(1.4f, 0.05f, 1.4f), Color.clear, visible: false);
                    var door = Vehicle("Fahrertür", Vector3.zero);
                    // bis zum Schweller hinunter, sonst rutscht der Fuß unter der Tür aus dem Wagen
                    Part(door.transform, "Fahrertür", new Vector3(-0.42f, hipY + 0.05f, 0.1f), new Vector3(0.06f, 1.1f, 1.3f), new Color(0.55f, 0.1f, 0.1f), visible: false);
                    // Karosserie um den Innenraum (Front bei z = 2,1 wie bisher, linke Seite an der Fahrertür); Verformung siehe unten
                    const float sledL = 4.6f, sledW = 1.8f, sledCenterZ = 2.1f - sledL / 2, sledCenterX = -0.45f + sledW / 2;
                    var sledProfile = CabinProfile(sledL, sledW, 2.75f, 0f, hipY, 0f, d.HipToKnee + 0.2f, sledCenterZ, false, false);
                    // Fahrzeugboden bei y = 0, Fahrbahn darunter (nur gezeichnet, Kollider unverändert): Räder und Schweller in üblicher Höhe
                    sledProfile.Wheels = true; sledProfile.WheelY = sledProfile.WheelRadius - RoadDrop_m; LowerRoad();
                    float sledFront = 0, sledLeft = 0;
                    var sledVisual = CarModel(t, sledProfile, new Color(0.2f, 0.32f, 0.55f), new Vector3(sledCenterX, 0, sledCenterZ), 0,
                             () => new DeformState { Front = sledFront, FrontPos = 0, Left = sledLeft, LeftPos = 0.1f - sledCenterZ });
                    Part(t, "Mittelkonsole", new Vector3(0.38f, hipY - 0.05f, 0.2f), new Vector3(0.12f, 0.3f, 0.8f), new Color(0.2f, 0.2f, 0.22f), visible: false);
                    // leere Sitze daneben und dahinter (nur gezeichnet)
                    var seatCol = new Color(0.15f, 0.15f, 0.17f);
                    Visual(t, "Sitzpolster", new Vector3(0.76f, seatTop - 0.06f, -0.02f), new Vector3(0.52f, 0.12f, 0.52f), seatCol);
                    Visual(t, "Lehne", new Vector3(0.76f, hipY + 0.3f, -0.08f * H - 0.06f), new Vector3(0.52f, 0.75f, 0.1f), seatCol);
                    Visual(t, "Kopfstütze", new Vector3(0.76f, hipY + 0.78f, -0.08f * H - 0.06f), new Vector3(0.26f, 0.2f, 0.1f), seatCol);
                    Visual(t, "Sitzpolster", new Vector3(0.38f, seatTop - 0.06f, -0.92f), new Vector3(1.3f, 0.12f, 0.52f), seatCol);
                    Visual(t, "Rückbank", new Vector3(0.38f, hipY + 0.26f, -0.98f - 0.08f * H), new Vector3(1.3f, 0.68f, 0.1f), seatCol);
                    Ragdoll = RagdollBuilder.Build(new Vector3(0, hipY, 0), Quaternion.identity, RagdollPose.Seated, H, p.Mass_kg, p.Male, invertKneeFlexion);
                    Footwell(dash.transform, 0, 0.8f, 0, ToeZ(Ragdoll, t) + FootwellGap_m, hipY + 0.1f);
                    // Lenkrad dort, wo die Hände sind
                    Vector3 hr = Ragdoll.HandTipRight, hl = Ragdoll.HandTipLeft;
                    var wheel = new Vector3(0, (hr.y + hl.y) / 2, Mathf.Max(hr.z, hl.z) - 0.02f);
                    float wheelD = Mathf.Clamp(Mathf.Abs(hr.x - hl.x) - 0.08f, 0.32f, 0.42f);
                    var wheelBody = Vehicle("Lenkrad", Vector3.zero);
                    Part(wheelBody.transform, "Lenkrad", wheel, new Vector3(wheelD, wheelD, 0.05f), new Color(0.1f, 0.1f, 0.1f), tiltX: -20);
                    var rbDash = dash.GetComponent<Rigidbody>(); var rbWheel = wheelBody.GetComponent<Rigidbody>(); var rbDoor = door.GetComponent<Rigidbody>();
                    // Kopfstütze hinter dem Kopf, Abstand zum Hinterkopf (Backset) 6 cm — Annahme (übliche Spanne gut eingestellter
                    // Kopfstützen); nachgiebig wie Sitzschaum (vehicle_model.json › interior)
                    var headCol = Ragdoll.Head.GetComponent<SphereCollider>();
                    Vector3 headC = headCol ? headCol.transform.TransformPoint(headCol.center) : Ragdoll.Head.worldCenterOfMass;
                    float headR = headCol ? headCol.radius * headCol.transform.lossyScale.x : 0.09f;
                    Part(t, "Kopfstütze", new Vector3(0, headC.y, headC.z - headR - HeadRestBackset_m - 0.05f), new Vector3(0.26f, 0.2f, 0.1f),
                         new Color(0.15f, 0.15f, 0.17f), counts: false);
                    var vm = LoadVehicleModel();
                    _beltFat = (float)Anatomy.BodyFatShape.Extra_m("Abdomen", Core.BodyComposition.Bmi(p.Mass_kg, H * 100), p.Male);
                    if (p.Belted) Belt(car.GetComponent<Rigidbody>(), H);

                    var rbCar = car.GetComponent<Rigidbody>();
                    float t0 = 0.02f;
                    if (frontal)
                    {
                        // Halbsinus-Verzögerung (linearer Federstoß gegen die Barriere): Dauer π·√(m/k), Δv = v
                        float T = vm != null ? (float)FrontalImpact.Pulse_s(vm.frontal) : 0.1f;
                        float crush = 0;
                        // Verformbares Fahrzeug (Punkte und Balken, SoftBody.cs): Bewegung der Fahrgastzelle und Eindringen der
                        // Spritzwand kommen aus der mitgerechneten Struktur statt aus dem vorgegebenen Halbsinus
                        SoftCrashRun soft = null;
                        if (p.SoftVehicle)
                        {
                            var sc = SoftCar.Build(sledProfile, vm != null ? vm.frontal.mass_kg : 1500);
                            sc.SetSeat(-sledCenterZ);
                            soft = new SoftCrashRun(sc, v);
                            sledVisual.Dent = null;
                            sledVisual.SoftSkin = new SoftSkin(sledVisual.Shape, sc.Body);
                            sledVisual.SoftSource = soft.Snapshot;
                            var run = soft;
                            VehicleReport = () => $"Fahrzeugstruktur (verformbar, {sc.Body.Count} Punkte, {sc.Body.Beams} Balken): Knautschweg {run.MaxCrush * 100:0} cm, " +
                                                  $"Verzögerung der Zelle bis {run.PeakDecel_g:0} g (10-ms-Mittel), Spritzwand {run.MaxIntrusion * 100:0.0} cm eingedrungen";
                        }
                        float softVel = v;
                        // Zündung 15 ms nach dem Kontakt (Auslösezeit im Frontalaufprall 50 km/h: 10–30 ms)
                        float fireAt = t0 + 0.015f;
                        var airbag = p.Airbag ? AddAirbag(rbCar, wheelBody.transform, wheel, new Vector3(0.5f, 0.5f, 0.2f), 0.25f,
                                                          new[] { car, wheelBody, dash, door }.SelectMany(g => g.GetComponentsInChildren<Collider>()), AirbagGas.Driver()) : null;
                        // Betonbarriere (ohne Kollider: der Puls ersetzt die Verformung); die Front knautscht sichtbar mit
                        Visual(null, "Barriere", new Vector3(0, 0.75f - RoadDrop_m, 2.1f + v * t0 + 1f), new Vector3(3.5f, 1.5f, 2f), new Color(0.55f, 0.55f, 0.52f));
                        Drive(approach, new Vector3(0, 0, v), true);
                        drive = (time, dt) =>
                        {
                            float u = Mathf.Clamp01((time - t0) / T);
                            float vel = v - v * (1 - Mathf.Cos(Mathf.PI * u)) / 2;
                            float intr;
                            if (soft != null)
                            {
                                if (time < t0) vel = v;
                                else if (soft.Time < 0.25)
                                {
                                    soft.Advance(dt);
                                    softVel = vel = (float)soft.Speed;
                                }
                                else vel = softVel = Mathf.MoveTowards(softVel, 0, 6f * dt);   // Rückprall rollt mit 6 m/s² aus (Annahme)
                                crush = (float)soft.Crush;
                                intr = (float)soft.Intrusion;
                            }
                            else
                            {
                                if (time >= t0) crush += vel * dt;   // Knautschweg = Weg des Fahrzeugs nach dem Kontakt (endet bei v·T/2)
                                // Über die Knautschzone hinaus drücken Armaturenbrett/Fußraum und Lenkrad nach hinten (−z)
                                intr = vm != null ? (float)FrontalImpact.Intrusion_m(vm.frontal, crush) : 0;
                            }
                            sledFront = crush;
                            var carPos = rbCar.position + new Vector3(0, 0, vel * dt);
                            rbCar.MovePosition(carPos);
                            rbDash.MovePosition(carPos + new Vector3(0, 0, -intr));
                            rbWheel.MovePosition(carPos + new Vector3(0, 0, -intr * 0.6f));
                            rbDoor.MovePosition(carPos);
                            airbag?.Step(time, fireAt);
                        };
                        return 0.6f;
                    }
                    else if (rear)
                    {
                        // Heckanprall (Auffahrunfall): Das stehende Fahrzeug wird nach vorn (+z) beschleunigt, eingestellt ist sein Δv.
                        // Puls wie die Euro-NCAP-Schlittenpulse (Biomechanics.RearPulse), Form Halbsinus. Der Unfallgegner (nur
                        // sichtbar) fährt mit 2·Δv auf (gleiche Masse, plastischer Stoß — Annahme) und fährt danach mit.
                        float dvR = v;
                        Biomechanics.RearPulse(dvR * 3.6, out double TR_d, out double aMean);
                        float TR = (float)TR_d, vB = 2 * dvR;
                        const float bulletLen = 4.4f;
                        float rearZ = sledCenterZ - sledL / 2;
                        var bullet = Vehicle("Unfallgegner", new Vector3(sledCenterX, -RoadDrop_m, rearZ - bulletLen / 2 - vB * t0));
                        CarModel(bullet.transform, SedanProfile(bulletLen), new Color(0.25f, 0.45f, 0.3f), Vector3.zero, 0);
                        var rbBullet = bullet.GetComponent<Rigidbody>();
                        approach.Carry.Add((rbBullet, new Vector3(0, 0, vB)));
                        approach.RagdollVelocity = Vector3.zero;   // Fahrzeug steht (Ampel, Stau)
                        Shift(new[] { rbBullet }, new Vector3(0, 0, -vB * approachTime_s));
                        VehicleReport = () => $"Heckanprall: Δv {dvR * 3.6f:0} km/h in {TR * 1000:0} ms (Mittel {aMean / 9.81:0.0} g, Spitze {aMean * Mathf.PI / 2 / 9.81:0.0} g, Halbsinus)";
                        drive = (time, dt) =>
                        {
                            float u = Mathf.Clamp01((time - t0) / TR);
                            float vel = dvR * (1 - Mathf.Cos(Mathf.PI * u)) / 2;
                            var carPos = rbCar.position + new Vector3(0, 0, vel * dt);
                            rbCar.MovePosition(carPos);
                            rbDash.MovePosition(carPos); rbWheel.MovePosition(carPos); rbDoor.MovePosition(carPos);
                            float vb = time < t0 ? vB : vB - (vB - dvR) * (1 - Mathf.Cos(Mathf.PI * u)) / 2;
                            rbBullet.MovePosition(rbBullet.position + new Vector3(0, 0, vb * dt));
                        };
                        return 0.5f;
                    }
                    else
                    {
                        // Seitenaufprall links: getroffenes Fahrzeug wird nach rechts (+x) beschleunigt.
                        // Ohne vehicle_model.json: Halbsinus, Δv = halbe Aufprallgeschwindigkeit, Dauer 60 ms.
                        // Das stoßende Fahrzeug (nur sichtbar) kommt von links und trifft bei t0 die Fahrertür.
                        const float T = 0.06f;
                        float dv = v / 2;
                        const float doorX = -0.45f, bulletLen = 4.4f;
                        var bullet = Vehicle("Unfallgegner", new Vector3(doorX - v * t0 - bulletLen / 2, -RoadDrop_m, 0.1f));
                        float bulletCrush = 0;
                        // Unfallgegner als PKW, fährt nach +x (Modell um 90° gedreht); seine Front knautscht um ihren Anteil
                        var bulletVisual = CarModel(bullet.transform, SedanProfile(bulletLen), new Color(0.25f, 0.45f, 0.3f), Vector3.zero, 90,
                                 () => new DeformState { Front = bulletCrush });
                        var rbBullet = bullet.GetComponent<Rigidbody>();
                        approach.Carry.Add((rbBullet, new Vector3(v, 0, 0)));
                        approach.RagdollVelocity = Vector3.zero;   // Fahrzeug steht (Kreuzung)
                        Shift(new[] { rbBullet }, new Vector3(-v * approachTime_s, 0, 0));
                        // Bewegung und Türeindringen aus dem Federmodell (abgeglichen, Reichert 2018); bei verformbarem Fahrzeug
                        // formt das Gerüst beider Fahrzeuge die Delle mit dieser Tiefe (CarModel › SoftDent). Der gekoppelte Stoß
                        // zweier Gerüste (SoftImpact.cs › SoftSideRun) ist noch nicht abgeglichen und wird hier nicht benutzt.
                        if (vm != null)
                        {
                            // Feder-Masse-Modell (vehicle_model.json › side): Front des Gegners und Seitenstruktur in Reihe, plastisch;
                            // die Tür dringt um den Anteil der Seite am Knautschweg ein und bleibt eingedrückt.
                            var side = new SideImpactState(vm.side, v);
                            drive = (time, dt) =>
                            {
                                if (time >= t0) side.Step(dt);
                                double vS = side.StruckVelocity, vB = side.BulletVelocity, doorIn = side.Door;
                                sledLeft = (float)doorIn;
                                bulletCrush = (float)(side.MaxCrush * (1 - side.SideShare));
                                var carPos = rbCar.position + new Vector3((float)(vS * dt), 0, 0);
                                rbCar.MovePosition(carPos);
                                rbBullet.MovePosition(rbBullet.position + new Vector3((float)((time < t0 ? v : vB) * dt), 0, 0));
                                rbDoor.MovePosition(carPos + new Vector3((float)doorIn, 0, 0));   // Tür nach innen (+x)
                                rbDash.MovePosition(carPos); rbWheel.MovePosition(carPos);
                            };
                        }
                        else
                        drive = (time, dt) =>
                        {
                            float u = Mathf.Clamp01((time - t0) / T);
                            float vel = dv * (1 - Mathf.Cos(Mathf.PI * u)) / 2;
                            var carPos = rbCar.position + new Vector3(vel * dt, 0, 0);
                            rbCar.MovePosition(carPos);
                            float vb = time < t0 ? v : v - (v - dv) * (1 - Mathf.Cos(Mathf.PI * u)) / 2;
                            rbBullet.MovePosition(rbBullet.position + new Vector3(vb * dt, 0, 0));
                            rbDoor.MovePosition(carPos); rbDash.MovePosition(carPos); rbWheel.MovePosition(carPos);
                        };
                        return 0.5f;
                    }
                }

                case "motorrad":
                    return BuildMotorcycle(p, approach, out drive);

                case "fussgaenger":
                {
                    var dp = RagdollBuilder.Dims(H);
                    float hipY = dp.KneeToSole + dp.HipToKnee + 0.01f; // Füße knapp über dem Boden
                    // Fahrzeug kommt von rechts (+x) und fährt nach −x
                    var car = Vehicle("Fahrzeug", new Vector3(0.13f * H + 0.12f, 0, 0));
                    var t = car.transform;
                    var c = new Color(0.55f, 0.1f, 0.1f);
                    // Nachgiebige Front (vehicle_model.json › pedestrianFront): beim nachgiebigen Kontakt mit Steifigkeit und Federweg
                    _softParts.Add(Part(t, "Stoßfänger", new Vector3(0.1f, 0.48f, 0), new Vector3(0.2f, 0.22f, 1.7f), c, visible: false));
                    _softParts.Add(Part(t, "Haubenvorderkante", new Vector3(0.3f, 0.72f, 0), new Vector3(0.5f, 0.2f, 1.7f), c, visible: false));
                    _softParts.Add(Part(t, "Motorhaube", new Vector3(1.0f, 0.82f, 0), new Vector3(1.1f, 0.08f, 1.7f), c, tiltZ: 6, visible: false));
                    _softParts.Add(Part(t, "Windschutzscheibe", new Vector3(1.75f, 1.08f, 0), new Vector3(0.7f, 0.05f, 1.5f), new Color(0.6f, 0.75f, 0.85f), tiltZ: 32, visible: false));
                    Part(t, "Dach", new Vector3(2.6f, 1.35f, 0), new Vector3(1.2f, 0.05f, 1.5f), c, visible: false);
                    // Sichtbares Modell: fährt nach −x (um −90° gedreht), Front bei x = 0
                    // Dellen: Stoßfänger (Beine) als Front, Haube von oben — Tiefe aus Kontaktkraft / Steifigkeit des Teils
                    _pedBumper = 0; _pedBumperX = 0; _pedTop.Clear();
                    _pedVisual = CarModel(t, SedanProfile(), c, new Vector3(2.2f, 0, 0), -90,
                                          () => new DeformState { Front = _pedBumper, FrontPos = _pedBumperX });
                    if (_pedVisual.Dent != null) _pedVisual.Dent.EndWidth = 0.6;
                    Ragdoll = RagdollBuilder.Build(new Vector3(0, hipY, 0), Quaternion.identity, RagdollPose.Standing, H, p.Mass_kg, p.Male, invertKneeFlexion);
                    var rbCar = car.GetComponent<Rigidbody>();
                    // Fahrzeug fährt einige Sekunden auf den stehenden Fußgänger zu (der bis kurz vorher gehalten wird)
                    OpponentTravel = Vector3.left;
                    approach.Carry.Add((rbCar, new Vector3(-v, 0, 0)));
                    approach.RagdollVelocity = Vector3.zero;
                    Shift(new[] { rbCar }, new Vector3(v * approachTime_s, 0, 0));
                    const float brakeAt = 0.25f, decel = 8f;
                    drive = (time, dt) =>
                    {
                        float vel = time < brakeAt ? v : Mathf.Max(0, v - decel * (time - brakeAt));
                        rbCar.MovePosition(rbCar.position + new Vector3(-vel * dt, 0, 0));
                    };
                    return 2.0f;
                }

                case "szenario":
                    return BuildTraffic(p, out approach);

                default: // sturz_hoehe — Speed_kmh bedeutet hier Höhe in m (tiefster Körperpunkt über dem Boden)
                {
                    float h = Mathf.Max(1, p.Speed_kmh);
                    // 0 Füße voran, 1 Seite, 2 Rücken, 3 Gesäß; fest eingestellt oder zufällig
                    int orientation = p.FallLanding >= 0 && p.FallLanding < FallLandingLabels.Length ? p.FallLanding : rng.Next(FallLandingLabels.Length);
                    FallOrientation = orientation;
                    Quaternion rot = orientation == 0 ? Quaternion.Euler(0, 0, 8)
                                   : orientation == 1 ? Quaternion.Euler(0, 0, 80)
                                   : orientation == 2 ? Quaternion.Euler(-75, 0, 0)
                                   : Quaternion.Euler(-15, 0, 0);   // Gesäß: Oberkörper 15° zurückgelehnt
                    var df = RagdollBuilder.Dims(H);
                    float d2r = Mathf.Deg2Rad;
                    // Hüfthöhe über dem tiefsten Punkt. Füße voran: Knie und Hüfte gebeugt (RagdollPose.Landing), damit das Bein
                    // beim Aufsetzen nachgeben kann — gestreckt lief die ganze Last längs durch Unterschenkel und LWS (39/33 kN).
                    float lowest = orientation == 0
                        ? df.HipToKnee * Mathf.Cos(RagdollBuilder.LandingHipFlex_deg * d2r)
                          + df.KneeToSole * Mathf.Cos((RagdollBuilder.LandingKneeFlex_deg - RagdollBuilder.LandingHipFlex_deg) * d2r) + 0.02f
                        : orientation == 3 ? 0.07f * H     // Sitzbeinhöcker unter der Hüftmitte
                        : 0.15f * H;
                    var pose = orientation == 0 ? RagdollPose.Landing : orientation == 3 ? RagdollPose.FallSitting : RagdollPose.Standing;
                    // Freier Fall aus der Höhe h; die Messung beginnt 25 cm über dem Boden (wie bisher der Start).
                    Ragdoll = RagdollBuilder.Build(new Vector3(0, lowest + h, 0), rot, pose, H, p.Mass_kg, p.Male, invertKneeFlexion);
                    approach.HoldRagdoll = false;
                    approach.Fall = true;
                    approach.FallReleaseY = lowest + 0.25f;
                    // Endgeschwindigkeit: Bauch-/Seitenlage ca. 55 m/s, Füße voran schlanker ca. 75 m/s
                    approach.TerminalVelocity_m_s = orientation == 0 ? 75 : 55;
                    approach.Duration_s = Mathf.Sqrt(2 * h / 9.81f) + 1;   // Obergrenze
                    return 1.5f;
                }
            }
        }

        // ---- Fußraum
        /// <summary>Abstand der Fußspitzen zum Trittblech (m), Annahme: Füße auf Pedalen bzw. Fußstütze.</summary>
        const float FootwellGap_m = 0.02f;

        /// <summary>
        /// Trittblech unter 45° vor den Fußspitzen und Stirnwand darüber, am Körper des Armaturenbretts (dringt mit ihm ein). Ohne Fußraum
        /// hingen Unterschenkel und Füße beim Aufprall nur am Knie: Sie schwangen bis auf Fensterhöhe, das Knie wurde 14° überstreckt und
        /// der Femur auf Zug belastet (in Unity gemessen).
        /// </summary>
        void Footwell(Transform body, float x, float width, float floorY, float toeZ, float topY)
        {
            if (float.IsInfinity(toeZ)) return;   // Ragdoll ohne Füße (Ersatzkörper ohne Anatomiedaten)
            const float rise = 0.30f, thick = 0.04f;
            float n = thick / 2 * 0.7071f; var c = new Color(0.12f, 0.12f, 0.13f);
            Part(body, "Fußraum", new Vector3(x, floorY + rise / 2 - n, toeZ + rise / 2 + n), new Vector3(width, thick, rise * 1.4142f), c, tiltX: -45);
            float h = Mathf.Max(0.05f, topY - floorY - rise);
            Part(body, "Fußraum", new Vector3(x, floorY + rise + h / 2 - 0.01f, toeZ + rise + thick / 2), new Vector3(width, h, thick), c);
            // Seitenwand und Mitteltunnel neben den Füßen
            foreach (int side in new[] { -1, 1 })
                Part(body, "Fußraum Seite", new Vector3(x + side * width / 2, floorY + 0.22f, toeZ), new Vector3(0.03f, 0.44f, 0.7f), c);
        }

        /// <summary>Vorderste Stelle der Füße (z) im Rahmen des Fahrzeugs.</summary>
        static float ToeZ(Ragdoll rd, Transform car)
        {
            float z = float.NegativeInfinity;
            foreach (var kv in rd.Segments)
            {
                if (!kv.Key.StartsWith("Fuß")) continue;
                foreach (var b in kv.Value.GetComponentsInChildren<BoxCollider>())
                    for (int i = 0; i < 8; i++)
                    {
                        var c = b.center + Vector3.Scale(b.size, new Vector3((i & 1) - 0.5f, ((i >> 1) & 1) - 0.5f, ((i >> 2) & 1) - 0.5f));
                        z = Mathf.Max(z, car.InverseTransformPoint(b.transform.TransformPoint(c)).z);
                    }
            }
            return z;
        }

        /// <summary>Airbags dieses Aufbaus (alle Fahrzeuge).</summary>
        readonly List<AirbagUnit> _airbags = new List<AirbagUnit>();

        /// <summary>Airbag am Einbauort <paramref name="local"/> (Fahrzeugkoordinaten); <paramref name="mount"/> = Lenkrad bzw. Armaturenbrett.</summary>
        AirbagUnit AddAirbag(Rigidbody car, Transform mount, Vector3 local, Vector3 size, float travel, IEnumerable<Collider> own, AirbagGas gas)
        {
            var bag = new AirbagUnit(car, mount, local, size, travel, () => CrashStart + _simTime, _spawned, gas);
            bag.Ignore(own);
            _airbags.Add(bag);
            return bag;
        }

        /// <summary>Dreipunktgurt vereinfacht: Schulter- und Beckengurt als zwei Bänder am Fahrzeug (<see cref="BeltStrap"/>).</summary>
        [System.NonSerialized] public BeltStrap Shoulder;
        [System.NonSerialized] public BeltStrap Lap;
        /// <summary>Gurtkraft über die Zeit (Schulter- und Beckengurt) für Gurtmarken.</summary>
        public double ShoulderBeltImpulse_Ns, LapBeltImpulse_Ns;

        void Belt(Rigidbody car, float H)
        {
            Shoulder = BeltStrap.Shoulder(Ragdoll, car);
            Lap = BeltStrap.Lap(Ragdoll, car);
            ShowBelt(Ragdoll, car.transform, _beltFat);
        }

        float _beltFat;
        /// <summary>Sichtbares Gurtband (nur anatomisches Ragdoll mit Haut); <paramref name="fat_m"/> = Fett über dem Bezugskörper am Rumpf.</summary>
        static void ShowBelt(Ragdoll rd, Transform car, float fat_m)
        {
            Rigidbody pelvis; if (rd?.Skin == null || !rd.Segments.TryGetValue("Becken", out pelvis) || !Anatomy.AnatomyBuilder.Available) return;
            var state = rd.Skin.GetComponent<Anatomy.SkinCutState>(); if (state == null) return;
            BeltVisual.Add(rd.Skin, Anatomy.AnatomyBuilder.Load(), state.Scale, pelvis.transform, car, rd.Root.transform, fat_m);
        }

        // ------------------------------------------------------------------ Ablauf

        /// <summary>
        /// Startet den Crash in zwei Phasen:
        /// 1. <b>Berechnen</b>: Die Physik läuft mit <see cref="crashStep_s"/> (10 kHz) als manuelle Simulation
        ///    (<see cref="SimulationMode.Script"/>), verteilt auf Frames mit höchstens <see cref="computeBudget_ms"/> Rechenzeit.
        ///    Echtzeit mit 10 000 Physikschritten pro Sekunde schafft kein Rechner — so ruckelt nichts, und die Messung bleibt gleich.
        /// 2. <b>Abspielen</b>: Die aufgezeichneten Posen laufen flüssig in Echtzeit oder Zeitlupe (<see cref="Replay"/>).
        /// </summary>
        /// <param name="slowMotion">Zeitlupenfaktor der Wiedergabe (1 = Echtzeit).</param>
        /// <param name="progress">Fortschritt der Berechnung 0..1 (für die Anzeige).</param>
        /// <param name="playback">false = nur rechnen (Kalibrierung).</param>
        public IEnumerator Run(CrashParams p, float slowMotion, Action<List<CrashMeasurement>> done, Action<float> progress = null, bool playback = true)
        {
            Running = true;
            var run = p.MechanismId == "szenario" ? RunTraffic(p, slowMotion, done, progress, playback) : RunSingle(p, slowMotion, done, progress, playback);
            // Bricht die Rechnung mit einem Fehler ab, bliebe die Sandbox sonst für immer bei „wird berechnet“ stehen
            try { while (run.MoveNext()) yield return run.Current; }
            finally { if (Running) { Running = false; SoftContact.Enabled = false; SetVisible(true); RestorePhysics(); } }
        }

        IEnumerator RunSingle(CrashParams p, float slowMotion, Action<List<CrashMeasurement>> done, Action<float> progress, bool playback)
        {
            Running = true;
            Action<float, float> drive; CrashApproach approach;   // vorab deklariert (mcs-Fehler bei out var in Iteratoren)
            float duration = Build(p, out drive, out approach);
            float dt = crashStep_s;
            int steps = Mathf.CeilToInt(duration / dt);

            var savedMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            _savedMode = savedMode; _modeSaved = true;
            CrashSensor.ClearLookup();
            BeginRecording();
            SetVisible(false);   // Zwischenstände der Berechnung nicht zeigen
            Physics.SyncTransforms();
            // Nachgiebiger Kontakt auch beim Fahrzeugunfall: Körper mit Gewebesteifigkeit und Fettschicht statt starr
            bool soft = p.SoftContact && RegisterSoftBody(p, Anatomy.BodyFatShape.Model());
            AirbagSparesSternum();
            if (soft) RegisterSoftVehicleParts();
            SoftContact.Enabled = soft;
            foreach (var rd in AllRagdolls()) rd.Passive?.BeginCrash(true, () => CrashStart + _simTime);
            var tone = LoadMuscleTone();
            var muscles = tone != null ? new MuscleToneDriver(Ragdoll, tone, p.Occupant, p.Male) : null;
            if (muscles != null && p.MechanismId == "sturz_hoehe" && FallOrientation == 0) { muscles.Landing = true; muscles.Refresh(); muscles.Apply(0); }
            var watch = new System.Diagnostics.Stopwatch();

            // ---- Phase 1: Vorlauf (Anfahrt bzw. freier Fall), grober Schritt, keine Messung
            CrashStart = 0;
            RecordFrame(0);
            if (approach != null)
            {
                var ragdollBodies = Ragdoll.Root.GetComponentsInChildren<Rigidbody>();
                var carry = new List<(Rigidbody rb, Vector3 start, Vector3 v)>();
                foreach (var c in approach.Carry) carry.Add((c.rb, c.rb.position, c.v));
                if (approach.HoldRagdoll)
                    foreach (var rb in ragdollBodies) { rb.isKinematic = true; carry.Add((rb, rb.position, approach.RagdollVelocity)); }
                float da = approachStep_s, ta = 0, lastFrame = 0, vt = approach.TerminalVelocity_m_s;
                int aSteps = Mathf.RoundToInt(approach.Duration_s / da), k = 0;
                bool arrived = aSteps <= 0;
                while (!arrived)
                {
                    watch.Restart();
                    do
                    {
                        k++; ta = k * da;
                        foreach (var c in carry) c.rb.MovePosition(c.start + c.v * ta);   // ohne Rundungsdrift
                        if (approach.Fall)
                            foreach (var rb in ragdollBodies)
                            {
                                // Luftwiderstand: a = −g·(|v|/v_end)² in Bewegungsrichtung (je Masse gleich, also kein Drehmoment)
                                var vel = CrashPhysics.Velocity(rb);
                                float sp = vel.magnitude;
                                if (sp > 0.01f) rb.AddForce(-vel / sp * 9.81f * (sp / vt) * (sp / vt), ForceMode.Acceleration);
                            }
                        Ragdoll.Passive?.Apply();   // passive Gelenkmomente (nur freie Körper, z. B. im Fall)
                        Ragdoll.Chest?.Apply(da);
                        SoftContact.BeforeStep(da);
                        Physics.Simulate(da);
                        if (ta - lastFrame >= recordInterval_s - 1e-6f) { RecordFrame(ta); lastFrame = ta; }
                        arrived = k >= aSteps || (approach.Fall && Ragdoll.Pelvis.position.y <= approach.FallReleaseY);
                    } while (!arrived && watch.Elapsed.TotalMilliseconds < computeBudget_ms);
                    progress?.Invoke(0.1f * Mathf.Clamp01((float)k / Mathf.Max(1, aSteps)));
                    yield return null;
                }
                if (approach.HoldRagdoll)
                    foreach (var rb in ragdollBodies) { rb.isKinematic = false; CrashPhysics.SetVelocity(rb, approach.RagdollVelocity); }
                CrashStart = ta;
                if (_frameTimes[_frameTimes.Count - 1] < ta) RecordFrame(ta);
            }

            foreach (var s in Ragdoll.Sensors) s.StartRecording(dt, steps + 1);
            DebugTrace = new List<string>(steps + 1);
            ShoulderBeltImpulse_Ns = LapBeltImpulse_Ns = 0;
            var gauges = gameObject.AddComponent<CrashGauges>();
            gauges.Begin(Ragdoll);

            // ---- Phase 2: Aufprall mit 0,1 ms und Messung (Zeit t ab Ende des Vorlaufs, wie früher ab Start)
            int step = 0, everyFrame = Mathf.Max(1, Mathf.RoundToInt(recordInterval_s / dt));
            while (step < steps)
            {
                watch.Restart();
                // mindestens ein Schritt je Frame, sonst so viele, wie ins Zeitbudget passen
                do
                {
                    float t = step * dt;
                    _simTime = t;
                    // Reihenfolge wie früher in FixedUpdate: Antrieb, Muskeln, Messung des letzten Schritts, dann Physik
                    drive?.Invoke(t, dt);
                    muscles?.Apply(t);
                    Ragdoll.Passive?.Apply();
                    Ragdoll.Chest?.Apply(dt);
                    Shoulder?.Apply(dt);
                    Lap?.Apply(dt);
                    foreach (var s in Ragdoll.Sensors) s.Step(dt);
                    if (Shoulder != null) ShoulderBeltImpulse_Ns += Shoulder.Force_N * dt;
                    if (Lap != null) LapBeltImpulse_Ns += Lap.Force_N * dt;
                    gauges.Step();
                    SoftContact.BeforeStep(dt);
                    Physics.Simulate(dt);
                    if (DebugTrace != null)
                    {
                        var hv = CrashPhysics.Velocity(Ragdoll.Head); var tv = CrashPhysics.Velocity(Ragdoll.Segments["Thorax"]);
                        var sbt = new System.Text.StringBuilder($"{t * 1000:0.0} ms Kopf v=({hv.x:0.00},{hv.y:0.00},{hv.z:0.00}) p=({Ragdoll.Head.position.x:0.000},{Ragdoll.Head.position.y:0.000},{Ragdoll.Head.position.z:0.000}) Thorax v=({tv.x:0.00},{tv.y:0.00},{tv.z:0.00})");
                        foreach (var go in _spawned) if (go) { var rbk = go.GetComponent<Rigidbody>(); if (rbk) sbt.Append($" {go.name} x={rbk.position.x:0.000} z={rbk.position.z:0.000}"); }
                        if (Shoulder != null) sbt.Append($" Gurt S {Shoulder.Force_N:0} N, Brust {Ragdoll.Chest?.Deflection_m * 1000:0.0} mm");
                        if (Lap != null) sbt.Append($" B {Lap.Force_N:0} N");
                        if (Ragdoll.NeckJoint) sbt.Append($" Hals oben {Ragdoll.NeckJoint.currentForce.magnitude:0} N {Ragdoll.NeckJoint.currentTorque.magnitude:0} Nm");
                        if (Ragdoll.LowerNeckJoint) sbt.Append($" unten {Ragdoll.LowerNeckJoint.currentForce.magnitude:0} N {Ragdoll.LowerNeckJoint.currentTorque.magnitude:0} Nm");
                        DebugTrace.Add(sbt.ToString());
                    }
                    step++;
                    if (step % everyFrame == 0 || step == steps) RecordFrame(CrashStart + step * dt);
                } while (step < steps && watch.Elapsed.TotalMilliseconds < computeBudget_ms);
                progress?.Invoke(0.1f + 0.9f * step / steps);
                yield return null;
            }
            foreach (var s in Ragdoll.Sensors) s.StopRecording();
            SoftContact.Enabled = false;
            foreach (var rd in AllRagdolls()) rd.Passive?.BeginCrash(false);
            gauges.Stop();
            LastGauges = gauges;
            AbdomenLoad abdomen;
            var measured = Measure(p, gauges, Ragdoll, out abdomen);
            LastAbdomenLoad = abdomen;
            Destroy(gauges);
            PrepareGlass();
            PrepareFractures(Ragdoll, measured);
            Running = false;

            if (playback) yield return Replay(slowMotion, () => done(measured));
            else
            {
                SetVisible(true);
                RestorePhysics();
                done(measured);
            }
        }

        // ------------------------------------------------------------------ Aufzeichnung und Wiedergabe

        [Tooltip("Maximale Rechenzeit für die Crashphysik pro Frame (ms). Kleiner = flüssigere Anzeige, längere Berechnung.")]
        [SerializeField] float computeBudget_ms = 12f;
        [Tooltip("Abstand der aufgezeichneten Posen (s). 2 ms reichen für flüssige Zeitlupe bis ×0,05.")]
        [SerializeField] float recordInterval_s = 0.002f;

        readonly List<Transform> _tracked = new List<Transform>();
        readonly List<RigidbodyInterpolation> _savedInterp = new List<RigidbodyInterpolation>();
        readonly List<Rigidbody> _trackedBodies = new List<Rigidbody>();
        readonly List<float> _frameTimes = new List<float>();
        readonly List<Vector3[]> _framePos = new List<Vector3[]>();
        readonly List<Quaternion[]> _frameRot = new List<Quaternion[]>();
        readonly List<(Renderer r, bool off)> _renderers = new List<(Renderer, bool)>();
        SimulationMode _savedMode; bool _modeSaved;
        float _simTime;

        /// <summary>Beginn der Aufprallphase in der Aufzeichnung (s): davor Anfahrt bzw. freier Fall.</summary>
        public float CrashStart { get; private set; }

        /// <summary>Ist ein berechneter Crash zum (erneuten) Abspielen vorhanden?</summary>
        public bool HasRecording => _frameTimes.Count > 1 && Ragdoll != null;
        public bool Playing { get; private set; }
        public bool PlaybackPaused { get; set; }
        /// <summary>Wiedergabezeit bzw. Dauer des aufgezeichneten Crashs (s).</summary>
        public float PlaybackTime { get; private set; }
        public float RecordedDuration => _frameTimes.Count > 0 ? _frameTimes[_frameTimes.Count - 1] : 0;
        /// <summary>Zeitlupenfaktor der laufenden Wiedergabe (änderbar).</summary>
        public float PlaybackSpeed { get; set; } = 1;

        void BeginRecording()
        {
            _tracked.Clear(); _trackedBodies.Clear(); _savedInterp.Clear();
            _frameTimes.Clear(); _framePos.Clear(); _frameRot.Clear();
            foreach (var v in _visuals) v.ClearRecording();
            BeginGlass();
            var bodies = new List<Rigidbody>();
            foreach (var rd in AllRagdolls()) bodies.AddRange(rd.Root.GetComponentsInChildren<Rigidbody>(true));
            foreach (var go in _spawned) if (go) bodies.AddRange(go.GetComponentsInChildren<Rigidbody>(true));
            foreach (var rb in bodies.Distinct())
            {
                _trackedBodies.Add(rb); _tracked.Add(rb.transform); _savedInterp.Add(rb.interpolation);
                rb.interpolation = RigidbodyInterpolation.None;   // Interpolation würde die Wiedergabe überschreiben
            }
        }

        void RecordFrame(float time)
        {
            var pos = new Vector3[_tracked.Count];
            var rot = new Quaternion[_tracked.Count];
            for (int i = 0; i < _tracked.Count; i++)
            {
                if (!_tracked[i]) continue;
                pos[i] = _tracked[i].position; rot[i] = _tracked[i].rotation;
            }
            _frameTimes.Add(time); _framePos.Add(pos); _frameRot.Add(rot);
            StepGlass(time);
            StepPedestrianDents();
            foreach (var v in _visuals) v.Record(time);
        }

        /// <summary>Pose zum Zeitpunkt t (s) aus den Aufzeichnungen, linear bzw. sphärisch interpoliert.</summary>
        public void ShowPose(float t)
        {
            if (_frameTimes.Count == 0) return;
            t = Mathf.Clamp(t, 0, RecordedDuration);
            int hi = _frameTimes.BinarySearch(t);
            if (hi < 0) hi = ~hi;
            hi = Mathf.Clamp(hi, 1, _frameTimes.Count - 1);
            int lo = hi - 1;
            float span = _frameTimes[hi] - _frameTimes[lo];
            float u = span > 0 ? Mathf.Clamp01((t - _frameTimes[lo]) / span) : 1;
            var p0 = _framePos[lo]; var p1 = _framePos[hi]; var r0 = _frameRot[lo]; var r1 = _frameRot[hi];
            for (int i = 0; i < _tracked.Count; i++)
                if (_tracked[i]) _tracked[i].SetPositionAndRotation(Vector3.LerpUnclamped(p0[i], p1[i], u), Quaternion.SlerpUnclamped(r0[i], r1[i], u));
            foreach (var v in _visuals) { v.Show(lo, hi, u); v.ShowEffects(t); }
            foreach (var bag in _airbags) bag.Show(t);
            PlaybackTime = t;
            if (Ragdoll != null && Ragdoll.Skin != null) Anatomy.SkinDamageView.SetTime(Ragdoll.Skin, t, 0);
        }

        /// <summary>Spielt den berechneten Crash ab (auch erneut, mit anderer Zeitlupe). Pause und Spulen über
        /// <see cref="PlaybackPaused"/> und <see cref="Seek"/>.</summary>
        public IEnumerator Replay(float slowMotion, Action finished = null)
        {
            if (!HasRecording) { finished?.Invoke(); yield break; }
            if (!_modeSaved) { _savedMode = Physics.simulationMode; _modeSaved = true; }
            Physics.simulationMode = SimulationMode.Script;   // keine Physik während der Wiedergabe
            Playing = true; PlaybackPaused = false;
            PlaybackSpeed = Mathf.Clamp(slowMotion, 0.02f, 1f);
            ShowPose(0);
            SetVisible(true);
            float t = 0;
            _stopPlayback = false;
            while (t < RecordedDuration && !_stopPlayback)
            {
                // Vorlauf in Echtzeit, Zeitlupe erst kurz vor dem Aufprall
                if (!PlaybackPaused) t += Time.deltaTime * (t < CrashStart - 0.15f || t > CrashStart + SlowMotionWindow_s ? 1f : PlaybackSpeed);
                else t = PlaybackTime;    // Seek während der Pause übernehmen
                ShowPose(t);
                yield return null;
            }
            ShowPose(RecordedDuration);
            Playing = false;
            RestorePhysics();
            finished?.Invoke();
        }

        /// <summary>Kurzbericht der Fahrzeugstruktur für das Ergebnis (null, wenn das Fahrzeug nicht verformbar gerechnet wurde).</summary>
        public Func<string> VehicleReport;
        /// <summary>Diagnose: je Physikschritt eine Zeile (Kopf, Thorax, Fahrzeugteile, Gurt, Hals); null = aus.</summary>
        public List<string> DebugTrace;

        /// <summary>Messreihen des letzten Einzelunfalls (Hals, Femur, Tibia, LWS, Brustkorb) zur Auswertung im Testlauf.</summary>
        public CrashGauges LastGauges { get; private set; }

        bool _stopPlayback;

        /// <summary>Zeitlupe nur bis so lange nach dem Aufprall, danach Echtzeit (Gewalt: kurze Einwirkung, langes Ausrollen).</summary>
        public float SlowMotionWindow_s = float.PositiveInfinity;

        /// <summary>Wiedergabe beenden: springt im nächsten Bild in die Endlage, Abschluss wie sonst.</summary>
        public void StopPlayback() { if (Playing) _stopPlayback = true; }

        /// <summary>Während der Wiedergabe springen (s, relativ).</summary>
        public void Seek(float delta_s) { if (Playing) ShowPose(PlaybackTime + delta_s); }

        void SetVisible(bool on)
        {
            if (!on)
            {
                _renderers.Clear();
                // nur Bewegtes ausblenden (Ragdoll, Haut, Fahrzeuge, Airbag); Boden und Hindernisse bleiben sichtbar
                var all = new List<Renderer>();
                foreach (var rd in AllRagdolls()) all.AddRange(rd.Root.GetComponentsInChildren<Renderer>(true));
                foreach (var tr in _tracked) if (tr) all.AddRange(tr.GetComponentsInChildren<Renderer>(true));
                // forceRenderingOff statt enabled: Nach enabled aus/an bekommt das Hautnetz in Unity 6000.6 kein Umgebungslicht mehr, die
                // Beine wurden braun bis schwarz (in Unity gesehen; erst GameObject aus/an half)
                foreach (var r in all.Distinct()) { _renderers.Add((r, r.forceRenderingOff)); r.forceRenderingOff = true; }
            }
            else
            {
                foreach (var e in _renderers) if (e.r) e.r.forceRenderingOff = e.off;
                _renderers.Clear();
            }
        }

        /// <summary>Nach Berechnung/Wiedergabe: normale Physik und Interpolation wieder an (Ragdoll liegt in der Endlage).</summary>
        void RestorePhysics()
        {
            for (int i = 0; i < _trackedBodies.Count; i++)
                if (_trackedBodies[i]) _trackedBodies[i].interpolation = _savedInterp[i];
            if (_modeSaved) { Physics.simulationMode = _savedMode; _modeSaved = false; }
        }

        /// <summary>
        /// Wertet die Sensoren aus — gefiltert nach SAE J211 (CFC) wie bei Dummy-Messungen:
        /// HIC15 (Kopf, CFC 1000), Brustwirbelsäule 3 ms (CFC 180), Deflexion und VC (CFC 600),
        /// Nij (Kraft CFC 1000, Moment CFC 600), axiale Femurkraft und Kontaktkräfte (CFC 600).
        /// Rohwerte ohne Kalibrierung — die wendet die Sandbox an.
        /// </summary>
        List<CrashMeasurement> Measure(CrashParams p, CrashGauges g, Ragdoll rd, out AbdomenLoad abdomenLoad)
        {
            abdomenLoad = null;
            var result = new List<CrashMeasurement>();
            var byRegion = rd.Sensors.GroupBy(s => s.Region).ToDictionary(x => x.Key, x => x.ToList());
            double dt = rd.Sensors[0].Dt_s;
            Action<string, double> add = (id, v) => result.Add(new CrashMeasurement { metric = id, value = v });

            var head = byRegion["Kopf"][0];
            var headAcc = Biomechanics.Cfc(head.Accel_g, dt, 1000);
            if (p.MechanismId == "motorrad") for (int i = 0; i < headAcc.Count; i++) headAcc[i] *= helmetHeadFactor;
            add("HIC15", Biomechanics.Hic(headAcc, dt, 0.015));

            var spine = rd.Segments["Thorax"].GetComponent<CrashSensor>();
            add("Thorax.a3ms", Biomechanics.Clip(Biomechanics.Cfc(spine.Accel_g, dt, 180), dt));

            var defl = Biomechanics.Cfc(g.ChestDeflection_m, dt, 600);
            add("Thorax.D", Biomechanics.MaxAbs(defl) * 1000);
            add("Thorax.VC", Biomechanics.ViscousCriterion(defl, dt, 0.229));
            add("Nij", Biomechanics.Nij(Biomechanics.Cfc(g.NeckFz_N, dt, 1000), Biomechanics.Cfc(g.NeckMy_Nm, dt, 600)));
            // Axiale Last auf Unterschenkel/Fuß und LWS nur dort, wo sie der Verletzungsmechanismus ist: Sturz auf die Füße bzw.
            // das Gesäß, Fußraum beim Frontalaufprall. In Unity gesehen: Fußgänger 40 km/h ergab 15 kN im Knie und 6,2 kN in der
            // LWS (Kalkaneus- und LWK-Fraktur fast sicher) — dort wirken Quer- und Kontaktkräfte, die Gelenkkraft ist kein Maß
            // Beim Sturz nur, wenn der Körper mit den Füßen voran aufkommt: bei Seiten- oder Rückenlage trifft der Boden Unterschenkel
            // und Rumpf quer (in Unity gesehen: Rückenlage aus 6 m ergab 38 kN „axial“ im Knie und 71 kN in der LWS)
            bool feetFirst = p.MechanismId == "sturz_hoehe" && FallOrientation == 0;
            // Gesäß voran: Becken bremst, der Rumpf staucht die LWS längs (typisch: LWK-Kompressionsfraktur); Beine unbelastet
            bool seatFirst = p.MechanismId == "sturz_hoehe" && FallOrientation == 3;
            bool axialLegs = feetFirst || p.MechanismId == "pkw_frontal", axialSpine = feetFirst || seatFirst;
            // Femur längs: Knieanprall des Insassen (FMVSS 208) bzw. Landung auf den Füßen — nicht beim Fußgänger und nicht bei
            // seitlicher Landung (in Unity gesehen: Fußgänger 43 kN, Sturz in Seitenlage 11 kN → Femurschaftfraktur 51 %)
            bool axialFemur = p.MechanismId != "fussgaenger" && (p.MechanismId != "sturz_hoehe" || feetFirst);
            if (axialFemur) add("Oberschenkel rechts.Fax", Biomechanics.MaxPos(Biomechanics.Cfc(g.FemurAxialR_N, dt, 600)) / 1000);
            // Hüfte (Knieanprall, Rupp 2002/2003): Kraft längs des Femurs gegen die Toleranz der jeweiligen Haltung; die Adduktion
            // im Moment der größten Belastung entscheidet zwischen reiner Luxation und Luxationsfraktur
            if (axialFemur)
            {
                int iR, iL;
                double rR = Biomechanics.MaxRatio(Biomechanics.Cfc(g.FemurAxialR_N, dt, 600), g.HipTolR_N, out iR);
                add("Hüfte rechts.Belastung", rR); add("Hüfte rechts.Adduktion", iR >= 0 && iR < g.HipAddR_deg.Count ? g.HipAddR_deg[iR] : 0);
                if (g.FemurAxialL_N.Count > 10)
                {
                    double rL = Biomechanics.MaxRatio(Biomechanics.Cfc(g.FemurAxialL_N, dt, 600), g.HipTolL_N, out iL);
                    add("Hüfte links.Belastung", rL); add("Hüfte links.Adduktion", iL >= 0 && iL < g.HipAddL_deg.Count ? g.HipAddL_deg[iL] : 0);
                }
            }
            // Knochen, die in der Rechnung brechen können: Biegemoment und Bruch (0/1)
            foreach (var sh in rd.Shafts)
            {
                add(sh.Segment + ".Biegung", sh.Load.Peak_Nm / sh.Load.Tolerance_Nm); add(sh.Segment + ".Bruch", sh.Broken ? 1 : 0);
            }
            foreach (var grp in rd.Columns.GroupBy(c => c.Spec.metric + (c.Segment.EndsWith("rechts") ? " rechts" : c.Segment.EndsWith("links") ? " links" : "")))
                add(grp.Key + ".Bruch", grp.Any(c => c.Law.Broken) ? 1 : 0);
            Debug.Log("[Crash] Knochen — " + string.Join("; ", rd.Shafts.Select(sh => $"{sh.Segment} {sh.Load.Peak_Nm:0}/{sh.Load.Tolerance_Nm:0} Nm{(sh.Broken ? $" gebrochen bei {(sh.BrokenAt_s - CrashStart) * 1000:0} ms" : "")}")
                      .Concat(rd.Columns.Select(c => $"{c.Spec.label}{(c.Segment.StartsWith("Fuß") ? c.Segment.Substring(3) : "")} {c.Law.Peak_N / 1000:0.0} kN, {c.Law.Crush_m * 1000:0.0} mm bleibend{(c.Law.Broken ? $" ab {(c.BrokenAt_s - CrashStart) * 1000:0} ms" : "")}"))
                      .Concat(rd.Flesh.Count == 0 ? new string[0] : new[] { $"Weichteile der Beine höchstens {rd.Flesh.Max(f => f.PeakTravel_m) * 1000:0} mm verschoben, {rd.Flesh.Max(f => f.PeakForce_N) / 1000:0.0} kN auf den Knochen" })));
            if (rd.AnkleJointRight) add("Sprunggelenk rechts.Inversion", g.AnkleInvR_deg);
            if (rd.AnkleJointLeft) add("Sprunggelenk links.Inversion", g.AnkleInvL_deg);
            // NIC gilt nur für den Heckanprall (dafür ist er abgeleitet): frontal drückt der Airbag den Kopf zurück, beim Motorrad kam 200 heraus
            if (g.NeckVRel_m_s.Count > 10 && Biomechanics.RearImpact(g.T1Forward_m_s, g.T1Change_m_s, dt)) add("HWS.NIC", Biomechanics.Nic(g.NeckVRel_m_s, dt));
            // Bänder: größte Bandkraft / Bruchlast (Dehnung; Kreuzbänder auch Scherkraft im Knie). Scherkraft nicht bei Stürzen in
            // Seiten-/Rückenlage — dort sind die Gelenkkräfte vom Bodenkontakt quer verfälscht (siehe oben)
            bool kneeShear = p.MechanismId != "sturz_hoehe" || feetFirst;
            var ligLog = new System.Text.StringBuilder();
            for (int i = 0; i < rd.Ligaments.Count && i < g.LigamentForce_N.Count; i++)
            {
                var lg = rd.Ligaments[i];
                var fe = g.LigamentForce_N[i];
                if (fe.Count < 10 || string.IsNullOrEmpty(lg.Spec.Metric)) continue;
                var sh = kneeShear && lg.Spec.ShearSign != 0 ? Biomechanics.Cfc(g.LigamentShear_N[i], dt, 600) : null;
                double best = 0, bestEl = 0, bestSh = 0;
                for (int t = 0; t < fe.Count; t++)
                {
                    double fs = sh != null && t < sh.Count ? LigamentMechanics.ShearForce(lg.Spec, sh[t]) : 0;
                    best = System.Math.Max(best, System.Math.Max(fe[t], fs));
                    bestEl = System.Math.Max(bestEl, fe[t]); bestSh = System.Math.Max(bestSh, fs);
                }
                add(lg.Spec.Metric, best / lg.Spec.FailureLoad_N);
                ligLog.Append($"{lg.Spec.Metric}: Dehnung max {g.LigamentMaxStrain[i] * 100:0.#} %, Kraft {bestEl:0} N" +
                              (lg.Spec.ShearSign != 0 ? $", aus Scherkraft {bestSh:0} N" : "") + $" / {lg.Spec.FailureLoad_N:0} N; ");
            }
            if (ligLog.Length > 0) Debug.Log("[Crash] Bänder — " + ligLog);
            if (p.MechanismId == "sturz_hoehe")
                Debug.Log($"[Crash] Sturz: {(FallOrientation >= 0 && FallOrientation < FallLandingLabels.Length ? FallLandingLabels[FallOrientation] : "?")}; Gelenkkraft längs Unterschenkel " +
                          $"{Biomechanics.MaxPos(Biomechanics.Cfc(g.TibiaAxialR_N, dt, 600)) / 1000:0.0}/{Biomechanics.MaxPos(Biomechanics.Cfc(g.TibiaAxialL_N, dt, 600)) / 1000:0.0} kN, " +
                          $"längs LWS {Biomechanics.MaxPos(Biomechanics.Cfc(g.LumbarFz_N, dt, 600)) / 1000:0.0} kN (3-ms-Wert {Biomechanics.Clip(Biomechanics.Cfc(g.LumbarFz_N, dt, 600), dt) / 1000:0.0} kN)" +
                          (feetFirst ? "" : seatFirst ? " — nur LWS als axiale Last gewertet" : " — nicht als axiale Last gewertet"));
            if (axialLegs && g.TibiaAxialR_N.Count > 10) add("Unterschenkel rechts.Fax", Biomechanics.MaxPos(Biomechanics.Cfc(g.TibiaAxialR_N, dt, 600)) / 1000);
            if (axialLegs && g.TibiaAxialL_N.Count > 10) add("Unterschenkel links.Fax", Biomechanics.MaxPos(Biomechanics.Cfc(g.TibiaAxialL_N, dt, 600)) / 1000);
            if (axialSpine && g.LumbarFz_N.Count > 10) add("LWS.Fz", Biomechanics.MaxPos(Biomechanics.Cfc(g.LumbarFz_N, dt, 600)) / 1000);
            // Gelenkanschläge (JointStops): seitliche Biegung und Überstreckung des Knies, Überdehnung der Schulter
            if (rd.KneeJointRight) { add("Knie rechts.Biegung", g.KneeBendR_deg); add("Knie rechts.Überstreckung", g.KneeHyperR_deg); }
            if (rd.KneeJointLeft) { add("Knie links.Biegung", g.KneeBendL_deg); add("Knie links.Überstreckung", g.KneeHyperL_deg); }
            if (rd.ShoulderJointRight) add("Schulter rechts.Überdehnung", g.ShoulderExceedR_deg);
            if (rd.ShoulderJointLeft) add("Schulter links.Überdehnung", g.ShoulderExceedL_deg);
            if (rd.KneeJointRight) Debug.Log($"[Crash] Knie rechts: Beugung {g.KneeTwistMinR_deg:0}…{g.KneeTwistMaxR_deg:0}° (Grenzen {rd.KneeJointRight.lowAngularXLimit.limit:0}/{rd.KneeJointRight.highAngularXLimit.limit:0}°), seitlich {g.KneeBendR_deg:0}°, Überstreckung {g.KneeHyperR_deg:0}°, Beugung beim Anlegen {rd.KneeJointRight.GetComponent<JointRest>()?.FlexAtRest_deg:0}°");

            foreach (var region in new[] { "Thorax", "Abdomen", "Becken", "Oberschenkel rechts", "Unterschenkel rechts" })
                add(region + ".F", byRegion[region].Max(s => Biomechanics.Clip(Biomechanics.Cfc(s.LocalForce_kN(), dt, 600), dt)));

            // Seite des Anpralls am Rumpf: −1 links … +1 rechts
            double lat = 0, tot = 0;
            foreach (var r in new[] { "Thorax", "Abdomen", "Becken" })
                foreach (var s in byRegion[r]) { lat += s.LateralImpulse; tot += s.TotalImpulse; }
            double lateral = tot > 0 ? lat / tot : 0;
            add("Abdomen.lateral", lateral);
            // Grenzwert 2,5 kN gilt für die ES-2-Bauchmessung beim Seitenaufprall. Frontal gibt es keinen Kraftgrenzwert —
            // dort nur anzeigen (Organrisiko über das Organmodell)
            var orgModel = LoadOrganModel();
            if (orgModel != null && Math.Abs(lateral) <= orgModel.abdomen.lateralThreshold)
                foreach (var mm in result) if (mm.metric == "Abdomen.F") mm.metric = "Abdomen.Ffrontal";

            // Organmodell: Kontaktkraft am Bauch → Kompression → Dehnung von Leber, Milz, Nieren gegen ihre Versagensdehnung
            var organs = LoadOrganModel();
            var tissues = Anatomy.AnatomyPatient.Tissues;
            if (organs != null && tissues != null)
            {
                var abd = byRegion["Abdomen"];
                var force_N = new List<double>();
                // Der Airbag stützt den Rumpf flächig ab; die Bauchsteifigkeit des Organmodells stammt aus örtlichem Eindrücken
                // (Stange, Gurt, Lenkradkranz). Seine Kraft zählt deshalb nicht als Organkompression (Annahme) — sonst
                // ergaben 6,7 kN Airbagkraft 25 cm „Eindrückung“ und sichere Leber- und Nierenrisse beim angegurteten Fahrer.
                for (int i = 0; i < abd[0].Force_kN.Count; i++)
                    force_N.Add(abd.Sum(s => i < s.Force_kN.Count ? Math.Max(0, s.Force_kN[i] - (i < s.CushionForce_kN.Count ? s.CushionForce_kN[i] : 0)) : 0) * 1000);
                // Eindrückung aus dem nachgiebigen Kontakt (Steifigkeit, die mit der Tiefe zunimmt, und Dämpfung — bei schnellem
                // Anprall gibt der Bauch weniger nach als statisch); ohne nachgiebigen Kontakt aus Kraft / statischer Steifigkeit
                float indent = 0;
                if (SoftContact.Enabled || p.SoftContact)
                    foreach (var s in abd) foreach (var c in s.GetComponentsInChildren<Collider>()) indent = Mathf.Max(indent, SoftContact.MaxIndentation(c));
                double fLocal = force_N.Count > 0 ? force_N.Max() : 0, fAll = 0;
                for (int i = 0; i < abd[0].Force_kN.Count; i++) fAll = Math.Max(fAll, abd.Sum(s => i < s.Force_kN.Count ? s.Force_kN[i] : 0) * 1000);
                double share = fAll > 0 ? fLocal / fAll : 0;   // Airbaganteil zählt nicht als örtliche Eindrückung
                abdomenLoad = OrganMechanics.Evaluate(organs, tissues, Biomechanics.Cfc(force_N, dt, 600), dt, lateral, p.Height_m, indent * share,
                                                       SoftContact.Model != null ? ImpactModel.Relaxation_s(ImpactModel.Region(SoftContact.Model, "Abdomen")) : 0);
                result.AddRange(OrganMechanics.Measurements(abdomenLoad));
            }
            return result;
        }

        /// <summary>Organbelastung des letzten Crashs (für die Ergebnisanzeige); null ohne organ_model.json/tissues.json.</summary>
        public AbdomenLoad LastAbdomenLoad { get; private set; }

        /// <summary>Alle Ragdolls der Szene (Szenario: alle Personen, sonst das eine).</summary>
        IEnumerable<Ragdoll> AllRagdolls()
        {
            if (Humans.Count > 0) { foreach (var h in Humans) if (h.Rd != null) yield return h.Rd; }
            else if (Ragdoll != null) yield return Ragdoll;
        }

        static MuscleToneFile _muscleTone;
        internal static MuscleToneFile LoadMuscleTone()
        {
            if (_muscleTone != null) return _muscleTone;
            string path = System.IO.Path.Combine(Data.InjuryDatabase.Root, "muscle_tone.json");
            if (!System.IO.File.Exists(path)) { Debug.LogWarning("[Crash] muscle_tone.json fehlt — Ragdoll ohne Muskeltonus."); return null; }
            return _muscleTone = JsonUtility.FromJson<MuscleToneFile>(System.IO.File.ReadAllText(path));
        }

        static VehicleModelFile _vehicleModel;
        static bool _vehicleTried;
        /// <summary>Fahrzeugmodelle (vehicle_model.json); null ohne Datei — dann die alten festen Pulse.</summary>
        /// <summary>Bei jedem Spielstart neu laden — sonst bleibt bei abgeschaltetem „Domain Reload“ die alte Datei im Speicher.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetModelCache() { _vehicleModel = null; _vehicleTried = false; _organModel = null; }

        public static VehicleModelFile LoadVehicleModel()
        {
            if (_vehicleModel != null || _vehicleTried) return _vehicleModel;
            _vehicleTried = true;
            string path = System.IO.Path.Combine(Data.InjuryDatabase.Root, "vehicle_model.json");
            if (System.IO.File.Exists(path)) _vehicleModel = JsonUtility.FromJson<VehicleModelFile>(System.IO.File.ReadAllText(path));
            return _vehicleModel;
        }

        static OrganModelFile _organModel;
        static OrganModelFile LoadOrganModel()
        {
            if (_organModel != null) return _organModel;
            string path = System.IO.Path.Combine(Data.InjuryDatabase.Root, "organ_model.json");
            if (!System.IO.File.Exists(path)) { Debug.LogWarning("[Crash] organ_model.json fehlt — Milz/Leber ohne Organmodell."); return null; }
            return _organModel = JsonUtility.FromJson<OrganModelFile>(System.IO.File.ReadAllText(path));
        }

        void OnDisable()
        {
            if (_modeSaved) Physics.simulationMode = _savedMode;   // Szenenwechsel mitten im Crash
            _modeSaved = false;
        }
    }

    /// <summary>
    /// Muskeltonus während des Crashs: Gelenkantriebe halten die Ausgangshaltung mit einem Moment bis
    /// Maximalmoment × Aktivierung (MuscleTone). Der passive Tonus aus dem RagdollBuilder bleibt erhalten.
    /// </summary>
    public class MuscleToneDriver
    {
        readonly MuscleToneFile _f;
        OccupantState _state;
        /// <summary>Zustand wechseln (z. B. Insasse sieht die Gefahr und spannt sich an).</summary>
        public void SetState(OccupantState state) { if (state == _state) return; _state = state; _lastActivation = double.NaN; }
        /// <summary>Antriebe beim nächsten Apply neu setzen (z. B. nach Umschalten auf Landung).</summary>
        public void Refresh() => _lastActivation = double.NaN;
        public OccupantState State => _state;
        /// <summary>Stehende Person (Haltetonus des Stands, Haltungsantwort statt Insassenreflex).</summary>
        public bool Standing { get => _standing; set { _standing = value; _lastActivation = double.NaN; } }
        bool _standing;
        /// <summary>Landung auf den Füßen: Hüfte mit dem Moment der Streckung (muscle_tone.json › landing_*).</summary>
        public bool Landing;
        readonly bool _male;
        double _lastActivation = double.NaN;
        class Driven { public string Segment; public ConfigurableJoint Joint; public float Passive, PassiveDamper; }
        readonly List<Driven> _joints = new List<Driven>();
        /// <summary>Masse des Ragdolls und Höhe seines Schwerpunkts über den Sprunggelenken (Ausgangshaltung) — für die innere
        /// Sprunggelenksteifigkeit im Stand (Loram & Lakie 2002).</summary>
        readonly double _mass_kg, _comAboveAnkles_m;

        public MuscleToneDriver(Ragdoll rd, MuscleToneFile f, OccupantState state, bool male)
        {
            _f = f; _state = state; _male = male;
            foreach (var kv in rd.Segments)
            {
                var j = kv.Value.GetComponent<ConfigurableJoint>();
                if (j == null || f.joints.All(x => x.segment != kv.Key)) continue;
                _joints.Add(new Driven { Segment = kv.Key, Joint = j, Passive = SlerpTone.Stiffness(j.slerpDrive), PassiveDamper = SlerpTone.Damping(j.slerpDrive) });
            }
            Vector3 com = Vector3.zero; double ankleY = 0; int nAnkle = 0;
            foreach (var rb in rd.Bodies) { _mass_kg += rb.mass; com += rb.mass * rb.worldCenterOfMass; }
            if (_mass_kg > 0) com /= (float)_mass_kg;
            foreach (var d in _joints)
                if (d.Segment.StartsWith("Fuß")) { ankleY += Vector3.Dot(d.Joint.transform.TransformPoint(d.Joint.anchor), rd.Body.up); nAnkle++; }
            if (nAnkle > 0) _comAboveAnkles_m = System.Math.Max(0, Vector3.Dot(com, rd.Body.up) - ankleY / nAnkle);
            Apply(0);
        }

        /// <summary>Gelenkantriebe für die Aktivierung zum Zeitpunkt t (s). Nur neu setzen, wenn sich die Aktivierung ändert —
        /// meist ist sie konstant, und 10 000 Antriebe pro Sekunde neu zu setzen kostet viel.</summary>
        public void Apply(float t)
        {
            double a = Standing ? MuscleTone.StandingActivation(_f.activation, _state, t) : MuscleTone.Activation(_f.activation, _state, t);
            if (a == _lastActivation) return;
            _lastActivation = a;
            foreach (var d in _joints)
            {
                var drive = MuscleTone.Drive(_f, d.Segment, _male, a, Landing);
                double tmax = drive.Item1, k = drive.Item2;
                float passive = d.Passive;
                // Stehen: Sprunggelenk mit seiner inneren Steifigkeit (Fuß, Achillessehne; elastisch, nicht begrenzt wie der Muskel)
                if (Standing && d.Segment.StartsWith("Fuß"))
                    passive += (float)MuscleTone.StandingAnkleStiffness(_f.activation, _state, _mass_kg, _comAboveAnkles_m);
                float spring = passive + (float)k;
                // aktiv: Moment begrenzt (Muskelkraft sättigt); passiv wie bisher unbegrenzt
                d.Joint.slerpDrive = SlerpTone.Drive(spring, d.PassiveDamper + 0.1f * (spring - d.Passive), a > 0 ? passive + (float)tmax : float.MaxValue);
            }
        }
    }
}
