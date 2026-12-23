using System.Collections.Generic;
using UnityEngine;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Virtueller Messaufnehmer an einem Ragdoll-Segment, wie beim Crashtest-Dummy:
    /// resultierende Beschleunigung (aus der Geschwindigkeitsänderung je Physikschritt) und
    /// Kontaktkraft (Summe der Kontaktimpulse je Schritt / Schrittweite). Kontakte innerhalb
    /// des eigenen Ragdolls und mit Sitzpolstern zählen nicht.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class CrashSensor : MonoBehaviour
    {
        [SerializeField] string region;
        public string Region => region;

        public readonly List<double> Accel_g = new List<double>();
        public readonly List<double> Force_kN = new List<double>();
        /// <summary>Querkomponente der Kontakte (− Anprall von links, + von rechts) und ihre Summe, je mit Impuls × Kraft gewichtet — für Abdomen.lateral.</summary>
        public double LateralImpulse, TotalImpulse;
        /// <summary>Härtester Einzelkontakt (Impuls eines Schritts) und sein Partner — zur Diagnose unplausibler Messwerte.</summary>
        public float PeakImpulse_Ns; public string PeakPartner; public bool PeakPartnerSoft;
        public double Dt_s { get; private set; }

        /// <summary>Kontakte je Flächenart (für Verletzungszeichen): Impuls, Spitzenkraft, Gleiten, Ort des stärksten Schritts.</summary>
        public class SurfaceContact
        {
            public double Impulse_Ns, PeakForce_N, MaxSlide_m_s, StepImpulse, BestStep;
            public Vector3 BestPointWorld, StepPointWorld, BestPointLocal;
            /// <summary>Messschritt des stärksten Schritts (Zeit = Beginn der Messung + Index · dt).</summary>
            public int BestStepIndex;
            /// <summary>Zeit des stärksten Schritts seit Beginn der Messung (s) — auch bei wechselnder Schrittweite (Gewalt).</summary>
            public double BestTime_s;
            /// <summary>Gleitweg (m) und impulsgewichtete Gleitrichtung im Segment (für die Schürfspur).</summary>
            public double SlideDistance_m, StepSlide;
            public Vector3 SlideVecLocal;
            /// <summary>Längsachse des Gegenstands im stärksten Schritt (Kapsel/Box, Segmentkoordinaten); Null = unbekannt.</summary>
            public Vector3 PartnerAxisLocal, StepPartnerAxis;
        }
        public readonly Dictionary<string, SurfaceContact> Contacts = new Dictionary<string, SurfaceContact>();

        // Rückrechnung in die Ruhelage des Anatomiemodells: Modell = Gelenk + frame.InverseTransformPoint(p) / k
        Transform _frame; Vector3 _modelJoint, _modelEnd; float _k;
        public bool HasModelFrame => _frame != null;
        public void SetModelFrame(Transform frame, Vector3 modelJoint, Vector3 modelEnd, float k) { _frame = frame; _modelJoint = modelJoint; _modelEnd = modelEnd; _k = k; }
        public string ModelSegment;

        /// <summary>Maßstab Körper / Anatomiemodell (Modellmaß · k = Meter am Körper).</summary>
        public float ModelScale => _k;

        /// <summary>Richtung in Modellkoordinaten (nur Drehung).</summary>
        public bool ToModelDirection(Vector3 worldDir, out Vector3 dir)
        {
            dir = Vector3.zero;
            if (_frame == null) return false;
            dir = _frame.InverseTransformDirection(worldDir).normalized;
            return true;
        }

        /// <summary>Punkt in Modellkoordinaten und der nächste Punkt auf der Segmentachse (von dort nach außen).</summary>
        public bool ToModel(Vector3 world, out Vector3 point, out Vector3 inside)
        {
            point = inside = Vector3.zero;
            if (_frame == null || _k <= 0) return false;
            point = _modelJoint + _frame.InverseTransformPoint(world) / _k;
            Vector3 ax = _modelEnd - _modelJoint;
            float t = ax.sqrMagnitude > 1e-9f ? Mathf.Clamp01(Vector3.Dot(point - _modelJoint, ax) / ax.sqrMagnitude) : 0;
            inside = _modelJoint + ax * t;
            return true;
        }

        /// <summary>Distaler Teil des Knochens (Ober-/Unterschenkel, <see cref="BoneShaft"/>); seine Kontakte zählen hier mit.</summary>
        public Rigidbody Far;
        /// <summary>Länge des ganzen Segments bei geteiltem Knochen (m), sonst 0.</summary>
        public float Length_m;
        /// <summary>Kollider des Segments, auch die des distalen Teils.</summary>
        public IEnumerable<Collider> Colliders
        {
            get
            {
                foreach (var c in GetComponentsInChildren<Collider>()) if (c.attachedRigidbody == _rb) yield return c;
                if (Far != null) foreach (var c in Far.GetComponentsInChildren<Collider>()) yield return c;
            }
        }

        Rigidbody _rb;
        Transform _body;
        Vector3 _prevV;
        float _stepImpulse, _stepCushion;
        /// <summary>Anteil der Kontaktkraft aus flächiger Polsterung (Airbag), je Schritt (kN) — drückt den Bauch nicht örtlich ein.</summary>
        public readonly List<double> CushionForce_kN = new List<double>();
        /// <summary>Kontaktkraft ohne den Airbag. Die Kriterien für örtliche Lasten (Stempel, Rohr, Tür, Lenkradkranz) gelten nicht für
        /// ihn, er stützt flächig ab; Brustkorb- und Kopfbelastung durch den Airbag stehen in Deflexion und Beschleunigung.</summary>
        public List<double> LocalForce_kN()
        {
            var r = new List<double>(Force_kN.Count);
            for (int i = 0; i < Force_kN.Count; i++) r.Add(System.Math.Max(0, Force_kN[i] - (i < CushionForce_kN.Count ? CushionForce_kN[i] : 0)));
            return r;
        }
        bool _recording;

        public void Configure(string regionName, Transform bodyRoot) { region = regionName; _body = bodyRoot; }

        void Awake() { _rb = GetComponent<Rigidbody>(); }

        /// <param name="dt">Physikschritt (CrashRig rechnet die Physik selbst, siehe <see cref="CrashRig.Run"/>).</param>
        /// <param name="expectedSteps">Erwartete Schrittzahl, damit die Listen nicht wachsen müssen.</param>
        double _elapsed;
        float _lastDt;   // Länge des vorigen Physikschritts

        /// <summary>Größte Drehgeschwindigkeit des Segments (rad/s) während der Aufzeichnung.</summary>
        public float PeakSpin_rad_s { get; private set; }

        public void StartRecording(float dt, int expectedSteps = 0)
        {
            _elapsed = 0; PeakSpin_rad_s = 0;
            Accel_g.Clear(); Force_kN.Clear(); CushionForce_kN.Clear(); _stepCushion = 0; LateralImpulse = TotalImpulse = 0; Contacts.Clear(); PeakImpulse_Ns = 0; PeakPartner = null;
            if (expectedSteps > Accel_g.Capacity) { Accel_g.Capacity = expectedSteps; Force_kN.Capacity = expectedSteps; }
            _prevV = CrashPhysics.Velocity(_rb);
            _stepImpulse = 0;
            Dt_s = _lastDt = dt;
            _recording = true;
        }

        public void StopRecording() => _recording = false;

        /// <summary>
        /// Ein Messschritt vor jedem Physikschritt der Länge <paramref name="dt"/>: Beschleunigung und Kontaktkraft des vorigen Schritts, geteilt
        /// durch dessen Länge. In der Gewalt-Sandbox wechselt sie zwischen 1 und 0,1 ms; mit der neuen Länge geteilt zählte ein Treffer am Ende
        /// eines groben Schritts zehnfach (Schläger auf den Oberarm 21,9 kN, in Unity gemessen 23.12.2026).
        /// </summary>
        public void Step(float dt)
        {
            if (!_recording) return;
            float next = dt; dt = _lastDt; _lastDt = next;
            Vector3 v = CrashPhysics.Velocity(_rb);
            Accel_g.Add(((v - _prevV) / dt).magnitude / 9.81);
            PeakSpin_rad_s = Mathf.Max(PeakSpin_rad_s, _rb.angularVelocity.magnitude);
            Force_kN.Add(_stepImpulse / dt / 1000.0);
            CushionForce_kN.Add(_stepCushion / dt / 1000.0);
            _stepCushion = 0;
            _prevV = v;
            _stepImpulse = 0;
            foreach (var c in Contacts.Values)
            {
                if (c.StepImpulse <= 0) continue;
                c.PeakForce_N = System.Math.Max(c.PeakForce_N, c.StepImpulse / dt);
                if (c.StepImpulse > c.BestStep) { c.BestStep = c.StepImpulse; c.BestPointWorld = c.StepPointWorld; c.BestPointLocal = transform.InverseTransformPoint(c.StepPointWorld); c.BestStepIndex = Accel_g.Count; c.BestTime_s = _elapsed; c.PartnerAxisLocal = c.StepPartnerAxis; }
                c.SlideDistance_m += c.StepSlide * dt;
                c.StepImpulse = 0; c.StepSlide = 0;
            }
            _elapsed += dt;
        }

        /// <summary>Längsachse eines Kolliders in Weltkoordinaten (Kapsel: ihre Richtung, Box: längste Kante); Null bei Kugeln.</summary>
        static Vector3 LongAxis(Collider col)
        {
            var t = col.transform;
            if (col is CapsuleCollider cc) return (cc.direction == 0 ? t.right : cc.direction == 1 ? t.up : t.forward).normalized;
            if (col is BoxCollider bc)
            {
                var s = Vector3.Scale(bc.size, t.lossyScale);
                return (s.x >= s.y && s.x >= s.z ? t.right : s.y >= s.z ? t.up : t.forward).normalized;
            }
            return Vector3.zero;
        }

        /// <summary>Bodenkontakt ab dieser Annäherungsgeschwindigkeit als Anprall gezählt (Annahme).</summary>
        public const float GroundImpactSpeed_m_s = 0.5f;

        void OnCollisionEnter(Collision c) => Collect(c, transform);
        void OnCollisionStay(Collision c) => Collect(c, transform);
        /// <summary>Kontakt am distalen Teil: Orte und Richtungen so, als wäre der Knochen ganz (dort sitzt das Zeichen auf der Haut).</summary>
        public void Relay(Collision c, Transform from) => Collect(c, from);

        // Bei 10 kHz kommen Kontakte tausendfach je Sekunde: Komponentensuche je Kollider nur einmal
        static readonly Dictionary<Collider, (CrashSensor sensor, CrashSurface surface)> _lookup = new Dictionary<Collider, (CrashSensor, CrashSurface)>();
        public static void ClearLookup() => _lookup.Clear();

        static CrashSensor SensorOf(Collider c)
        {
            var s = c.GetComponentInParent<CrashSensor>();
            if (s != null) return s;
            var r = c.GetComponentInParent<SensorRelay>();
            return r != null ? r.Target : null;
        }

        void Collect(Collision c, Transform from)
        {
            if (!_recording) return;
            if (!_lookup.TryGetValue(c.collider, out var hit))
                _lookup[c.collider] = hit = (SensorOf(c.collider), c.collider.GetComponentInParent<CrashSurface>());
            var otherSensor = hit.sensor;
            // Diagnose: woran schlägt dieses Körperteil am härtesten an (auch der eigene Körper, z. B. Kopf auf Schulter)?
            float imp0 = c.impulse.magnitude;
            if (imp0 > PeakImpulse_Ns)
            {
                PeakImpulse_Ns = imp0;
                PeakPartner = otherSensor != null ? (otherSensor._body == _body ? "eigener Körper: " : "andere Person: ") + (otherSensor.ModelSegment ?? otherSensor.name) : c.collider.name;
                PeakPartnerSoft = SoftContact.Object(c.collider.GetEntityId()) != null || SoftContact.Body(c.collider.GetEntityId()) != null;
            }
            if (otherSensor != null && otherSensor._body == _body) return; // eigenes Ragdoll
            var surface = hit.surface;
            if (surface != null && !surface.countsForInjury) return;
            float impulse = c.impulse.magnitude;
            if (impulse <= 0) return;
            _stepImpulse += impulse;
            if (surface != null && surface.kind == "airbag") _stepCushion += impulse;
            string kind = surface != null ? surface.kind : otherSensor != null ? "insasse" : "vehicle";   // anderes Ragdoll: Mitinsasse bzw. Fußgänger
            // Aufliegen ist kein Anprall: der ruhende Kopf (≈ 45 N) erreicht die Prellmarkenschwelle (5,9 Ns) schon nach
            // 0,13 s. Bodenkontakt zählt für Zeichen und Verletzungen nur, wenn das Körperteil auftrifft (≥ 0,5 m/s); Gleiten
            // (Schürfung) wird weiter erfasst.
            if (kind == "ground" && c.contactCount > 0)
            {
                var cp0 = c.GetContact(0);
                Vector3 rel0 = c.relativeVelocity;
                if (Mathf.Abs(Vector3.Dot(rel0, cp0.normal)) < GroundImpactSpeed_m_s)
                {
                    float slide0 = (rel0 - Vector3.Dot(rel0, cp0.normal) * cp0.normal).magnitude;
                    if (slide0 < 0.3f) return;
                }
            }
            if (!Contacts.TryGetValue(kind, out var sc)) Contacts[kind] = sc = new SurfaceContact();
            sc.Impulse_Ns += impulse;
            sc.StepImpulse += impulse;
            if (c.contactCount > 0)
            {
                var cp = c.GetContact(0);
                sc.StepPointWorld = from == transform ? cp.point : transform.TransformPoint(from.InverseTransformPoint(cp.point));
                Vector3 rel = c.relativeVelocity;
                Vector3 slideVec = rel - Vector3.Dot(rel, cp.normal) * cp.normal;          // Gleiten entlang der Fläche
                float slide = slideVec.magnitude;
                sc.MaxSlide_m_s = System.Math.Max(sc.MaxSlide_m_s, slide);
                sc.StepSlide = System.Math.Max(sc.StepSlide, slide);
                sc.SlideVecLocal += from.InverseTransformDirection(slideVec) * impulse;
                if (kind.StartsWith("object:")) sc.StepPartnerAxis = from.InverseTransformDirection(LongAxis(c.collider));
            }
            if (c.contactCount > 0)
            {
                // Seite aus der Kraftrichtung (Normale zeigt vom Gegenstand auf dieses Körperteil), gewichtet mit Impuls × Kraft: Sitz und
                // Gurt drücken lange, aber schwach. Vorher zählte nur, auf welcher Hälfte der Angriffspunkt lag — bei Lehne und Sitz
                // entschieden Millimeter, und der Seitenaufprall von links galt als „von rechts“.
                float w = impulse * impulse / SoftContact.StepDt;
                LateralImpulse -= Vector3.Dot(c.GetContact(0).normal, transform.right) * w;
                TotalImpulse += w;
            }
        }
    }
}

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Innere Messgrößen wie bei Dummy-Messdosen: Brustkorbdeflexion (Sternum gegen Wirbelsäule),
    /// Halskraft und -moment (oberes Halsgelenk) sowie axiale Kräfte in Femur, Tibia und LWS (Druck positiv).
    /// </summary>
    public class CrashGauges : MonoBehaviour
    {
        public readonly System.Collections.Generic.List<double> ChestDeflection_m = new System.Collections.Generic.List<double>();
        public readonly System.Collections.Generic.List<double> NeckFz_N = new System.Collections.Generic.List<double>();
        public readonly System.Collections.Generic.List<double> NeckMy_Nm = new System.Collections.Generic.List<double>();
        public readonly System.Collections.Generic.List<double> FemurAxialR_N = new System.Collections.Generic.List<double>();
        /// <summary>Axiale Kraft im Knie längs des Unterschenkels (wie die proximale Messdose bei Yoganandan 2015) und in der
        /// Lendenwirbelsäule längs des Rumpfes (Stemper 2017).</summary>
        public readonly System.Collections.Generic.List<double> TibiaAxialR_N = new System.Collections.Generic.List<double>();
        public readonly System.Collections.Generic.List<double> TibiaAxialL_N = new System.Collections.Generic.List<double>();
        public readonly System.Collections.Generic.List<double> LumbarFz_N = new System.Collections.Generic.List<double>();
        /// <summary>Hüfte links (Femurkraft), Toleranz der Hüfte je Haltung (Rupp 2003) und Adduktion (Grad) je Schritt, beide Seiten.</summary>
        public readonly System.Collections.Generic.List<double> FemurAxialL_N = new System.Collections.Generic.List<double>();
        public readonly System.Collections.Generic.List<double> HipTolR_N = new System.Collections.Generic.List<double>(), HipTolL_N = new System.Collections.Generic.List<double>();
        public readonly System.Collections.Generic.List<double> HipAddR_deg = new System.Collections.Generic.List<double>(), HipAddL_deg = new System.Collections.Generic.List<double>();
        /// <summary>Relativgeschwindigkeit T1 − Kopf (Hinterhauptskondylen) nach vorn im Thoraxrahmen (m/s) — für den NIC.</summary>
        public readonly System.Collections.Generic.List<double> NeckVRel_m_s = new System.Collections.Generic.List<double>();
        /// <summary>Geschwindigkeitsänderung von T1 seit Beginn: Anteil nach vorn (Blickrichtung zu Beginn) und Betrag (m/s) — Heckanprall?</summary>
        public readonly System.Collections.Generic.List<double> T1Forward_m_s = new System.Collections.Generic.List<double>(), T1Change_m_s = new System.Collections.Generic.List<double>();
        Vector3 _t1V0, _t1Forward;
        /// <summary>Größte Inversion im Sprunggelenk (Grad, anatomisch).</summary>
        public double AnkleInvR_deg, AnkleInvL_deg;
        /// <summary>Je Band (Reihenfolge wie <see cref="Ragdoll.Ligaments"/>): Kraft aus der Dehnung (N) und Scherkraft des Gelenks auf
        /// das Kindsegment nach vorn (N, ungefiltert; nur Kreuzbänder) je Schritt sowie die größte Dehnung.</summary>
        public readonly System.Collections.Generic.List<System.Collections.Generic.List<double>> LigamentForce_N = new System.Collections.Generic.List<System.Collections.Generic.List<double>>();
        public readonly System.Collections.Generic.List<System.Collections.Generic.List<double>> LigamentShear_N = new System.Collections.Generic.List<System.Collections.Generic.List<double>>();
        public readonly System.Collections.Generic.List<double> LigamentMaxStrain = new System.Collections.Generic.List<double>();

        /// <summary>Größte Gelenkwinkel (Grad): Knie seitlich gebogen (Valgus/Varus) und überstreckt, Schulter über den Anschlag.</summary>
        public double KneeBendR_deg, KneeBendL_deg, KneeHyperR_deg, KneeHyperL_deg, ShoulderExceedR_deg, ShoulderExceedL_deg;
        /// <summary>Beugung des rechten Knies in beide Richtungen (Grad) — zum Prüfen des Vorzeichens in Unity (Protokoll).</summary>
        public double KneeTwistMinR_deg, KneeTwistMaxR_deg;
        Ragdoll _rd;
        JointRest _neckRest;
        bool _recording;

        public void Begin(Ragdoll ragdoll)
        {
            _rd = ragdoll;
            _neckRest = _rd.NeckJoint != null ? _rd.NeckJoint.GetComponent<JointRest>() : null;
            ChestDeflection_m.Clear(); NeckFz_N.Clear(); NeckMy_Nm.Clear(); FemurAxialR_N.Clear();
            TibiaAxialR_N.Clear(); TibiaAxialL_N.Clear(); LumbarFz_N.Clear();
            FemurAxialL_N.Clear(); HipTolR_N.Clear(); HipTolL_N.Clear(); HipAddR_deg.Clear(); HipAddL_deg.Clear(); NeckVRel_m_s.Clear(); T1Forward_m_s.Clear(); T1Change_m_s.Clear();
            AnkleInvR_deg = AnkleInvL_deg = 0;
            LigamentForce_N.Clear(); LigamentShear_N.Clear(); LigamentMaxStrain.Clear();
            foreach (var _ in ragdoll.Ligaments)
            {
                LigamentForce_N.Add(new System.Collections.Generic.List<double>()); LigamentShear_N.Add(new System.Collections.Generic.List<double>());
                LigamentMaxStrain.Add(double.NegativeInfinity);
            }
            KneeBendR_deg = KneeBendL_deg = KneeHyperR_deg = KneeHyperL_deg = ShoulderExceedR_deg = ShoulderExceedL_deg = 0;
            KneeTwistMinR_deg = KneeTwistMaxR_deg = 0;
            _recording = true;
        }

        public void Stop() => _recording = false;

        /// <summary>Für Messungen im Testlauf (Befehl „mess“): wird in jedem Messschritt aufgerufen.</summary>
        public static event System.Action<CrashGauges> Sampled;

        /// <summary>Ein Messschritt vor jedem Physikschritt (früher FixedUpdate).</summary>
        public void Step()
        {
            if (!_recording || _rd == null || _rd.Sternum == null) return;
            Sampled?.Invoke(this);
            var thorax = _rd.Thorax.transform;
            // Deflexion: wie weit das Sternum gegenüber der Ruhelage nach hinten gedrückt ist (positiv = eingedrückt)
            double offset = Vector3.Dot(_rd.Sternum.position - _rd.Thorax.position, thorax.forward);
            ChestDeflection_m.Add(System.Math.Max(0, _rd.SternumRestOffset - offset));

            // Joint.currentForce/currentTorque wirken auf den Körper, an dem das Gelenk hängt (das Kindsegment), in Weltkoordinaten —
            // in Unity nachgemessen (Testlauf „gelenkprobe“, 23.12.2026). Vorher war das Gegenteil angenommen: Zug und Druck, Flexion und
            // Extension, vorderes und hinteres Kreuzband waren vertauscht, die Femurkraft zählte auch als Zug.
            var head = _rd.Head.transform;
            NeckFz_N.Add(-Vector3.Dot(_rd.NeckJoint.currentForce, head.up));     // > 0: Zug (der Hals zieht den Kopf zum Rumpf)
            NeckMy_Nm.Add(-Vector3.Dot(MomentOnChild(_rd.NeckJoint, _neckRest), head.right)); // > 0: Flexion (der Hals hält gegen das Nicken)
            // Druck > 0: Das Elternsegment drückt gegen die Achse des Kindsegments (Becken → Femur, Femur → Tibia) …
            FemurAxialR_N.Add(-Vector3.Dot(_rd.HipJointRight.currentForce, _rd.Segments["Oberschenkel rechts"].transform.up));
            if (_rd.HipJointLeft) FemurAxialL_N.Add(-Vector3.Dot(_rd.HipJointLeft.currentForce, _rd.Segments["Oberschenkel links"].transform.up));
            if (_rd.KneeJointRight) TibiaAxialR_N.Add(-Vector3.Dot(_rd.KneeJointRight.currentForce, _rd.Segments["Unterschenkel rechts"].transform.up));
            if (_rd.KneeJointLeft) TibiaAxialL_N.Add(-Vector3.Dot(_rd.KneeJointLeft.currentForce, _rd.Segments["Unterschenkel links"].transform.up));
            // … in der LWS liegt das Kind oben: Das Becken drückt das Abdomen nach oben
            // (die Kraft der nachgebenden Wirbelsäule kommt dazu, sie steckt nicht im Gelenk)
            if (_rd.LumbarJoint) LumbarFz_N.Add(Vector3.Dot(_rd.LumbarJoint.currentForce, _rd.Segments["Abdomen"].transform.up) + (_rd.Column(_rd.LumbarJoint)?.Law.Force_N ?? 0));
            // Toleranz der Hüfte aus der anatomischen Stellung (ohne Bewegungsumfang: neutrale Toleranz)
            JointAngles ha;
            bool okR = PassiveJointDriver.AnatomicalAngles(_rd.HipJointRight, out ha);
            HipTolR_N.Add(okR ? Biomechanics.HipTolerance(ha.Flex, -ha.Abd) : Biomechanics.HipTolerance_N); HipAddR_deg.Add(okR ? -ha.Abd : 0);
            bool okL = PassiveJointDriver.AnatomicalAngles(_rd.HipJointLeft, out ha);
            HipTolL_N.Add(okL ? Biomechanics.HipTolerance(ha.Flex, -ha.Abd) : Biomechanics.HipTolerance_N); HipAddL_deg.Add(okL ? -ha.Abd : 0);
            JointAngles fa;
            if (PassiveJointDriver.AnatomicalAngles(_rd.AnkleJointRight, out fa)) AnkleInvR_deg = System.Math.Max(AnkleInvR_deg, fa.Abd);
            if (PassiveJointDriver.AnatomicalAngles(_rd.AnkleJointLeft, out fa)) AnkleInvL_deg = System.Math.Max(AnkleInvL_deg, fa.Abd);
            // Bänder: Länge zwischen den Ansatzpunkten → Dehnung → Kraft; Kreuzbänder zusätzlich die Scherkraft im Knie
            for (int i = 0; i < _rd.Ligaments.Count && i < LigamentForce_N.Count; i++)
            {
                var lg = _rd.Ligaments[i];
                double eps = LigamentMechanics.Strain(lg.Length, lg.ReferenceLength_m);
                LigamentMaxStrain[i] = System.Math.Max(LigamentMaxStrain[i], eps);
                LigamentForce_N[i].Add(LigamentMechanics.Force(eps, lg.Spec.Stiffness_N_per_m, lg.ReferenceLength_m));
                // Kraft des Femurs auf die Tibia: nach hinten gerichtet hält sie das vordere, nach vorn das hintere Kreuzband
                LigamentShear_N[i].Add(lg.Spec.ShearSign != 0 && lg.Joint != null ? Vector3.Dot(lg.Joint.currentForce, lg.Child.transform.forward) : 0);
            }
            // NIC: T1 = unteres Halsgelenk (am Thorax), Kopf = oberes Halsgelenk (Hinterhauptskondylen)
            var lower = _rd.LowerNeckJoint != null ? _rd.LowerNeckJoint : _rd.NeckJoint;
            Vector3 t1 = lower.transform.TransformPoint(lower.anchor), oc = _rd.NeckJoint.transform.TransformPoint(_rd.NeckJoint.anchor);
            Vector3 vT1 = _rd.Thorax.GetPointVelocity(t1);
            NeckVRel_m_s.Add(Vector3.Dot(vT1 - _rd.Head.GetPointVelocity(oc), thorax.forward));
            if (T1Change_m_s.Count == 0) { _t1V0 = vT1; _t1Forward = thorax.forward; }
            T1Forward_m_s.Add(Vector3.Dot(vT1 - _t1V0, _t1Forward)); T1Change_m_s.Add((vT1 - _t1V0).magnitude);

            // Gelenkwinkel gegenüber der Lage beim Anlegen des Gelenks (darauf beziehen sich die Grenzen) im Gelenkrahmen. VERIFY in Unity: Vorzeichen der Beugung
            // (welche Seite ist Überstreckung) — ins Protokoll gehen Minimum und Maximum am rechten Knie.
            double tw, sy, sz;
            if (Angles(_rd.KneeJointRight, out tw, out sy, out sz))
            {
                KneeBendR_deg = System.Math.Max(KneeBendR_deg, System.Math.Abs(sy));
                KneeHyperR_deg = System.Math.Max(KneeHyperR_deg, Hyper(_rd.KneeJointRight, tw));
                KneeTwistMinR_deg = System.Math.Min(KneeTwistMinR_deg, tw); KneeTwistMaxR_deg = System.Math.Max(KneeTwistMaxR_deg, tw);
            }
            if (Angles(_rd.KneeJointLeft, out tw, out sy, out sz))
            {
                KneeBendL_deg = System.Math.Max(KneeBendL_deg, System.Math.Abs(sy));
                KneeHyperL_deg = System.Math.Max(KneeHyperL_deg, Hyper(_rd.KneeJointLeft, tw));
            }
            if (Angles(_rd.ShoulderJointRight, out tw, out sy, out sz)) ShoulderExceedR_deg = System.Math.Max(ShoulderExceedR_deg, Exceed(_rd.ShoulderJointRight, tw, sy, sz));
            if (Angles(_rd.ShoulderJointLeft, out tw, out sy, out sz)) ShoulderExceedL_deg = System.Math.Max(ShoulderExceedL_deg, Exceed(_rd.ShoulderJointLeft, tw, sy, sz));
        }

        /// <summary>
        /// Moment, das das Elternsegment im Gelenk insgesamt auf das Kind ausübt (Nm, Welt): Anschläge (currentTorque), passives Moment
        /// (PassiveJointDriver) und Antrieb (Tonus, Muskeln). Unity zählt den Antrieb nicht zu currentTorque, deshalb hier nachgerechnet.
        /// </summary>
        public static Vector3 MomentOnChild(ConfigurableJoint j, JointRest r)
        {
            Vector3 m = j.currentTorque;
            if (r == null || j.connectedBody == null) return m;
            m += r.PassiveMoment;
            var d = j.slerpDrive;
            var child = j.GetComponent<Rigidbody>();
            var dq = Quaternion.Inverse(r.Rest) * Quaternion.Inverse(j.connectedBody.rotation) * child.rotation;
            double rx, ry, rz; JointStops.RotationVector(dq.x, dq.y, dq.z, dq.w, out rx, out ry, out rz);
            return m + SlerpTone.Torque(d, Mathf.Deg2Rad * (child.rotation * new Vector3((float)rx, (float)ry, (float)rz)), child.angularVelocity - j.connectedBody.angularVelocity);
        }

        static double Hyper(ConfigurableJoint j, double tw)
        {
            var r = j.GetComponent<JointRest>();
            return r == null ? 0 : JointStops.Hyperextension(tw, r.ExtensionSign, r.FlexAtRest_deg);
        }

        /// <summary>Überschreitung des Bewegungsumfangs: anatomisch (joint_ranges.json, beide Seiten getrennt), ohne Datei gegen die
        /// Unity-Grenzen.</summary>
        static double Exceed(ConfigurableJoint j, double tw, double sy, double sz)
        {
            var r = j.GetComponent<JointRest>();
            if (r != null && r.Range != null) return JointRange.Exceedance(r.Range, r.Male, r.Anatomical(tw, sy, sz));
            return JointStops.Exceedance(tw, sy, sz, -j.lowAngularXLimit.limit, j.highAngularXLimit.limit, j.angularYLimit.limit, j.angularZLimit.limit);
        }

        /// <summary>Beugung und Seitendrehungen (Grad) des Gelenks gegenüber seiner Bezugslage (<see cref="JointRest"/>).</summary>
        bool Angles(ConfigurableJoint j, out double twist, out double swingY, out double swingZ)
        {
            twist = swingY = swingZ = 0;
            if (j == null || j.connectedBody == null) return false;
            var rest = j.GetComponent<JointRest>();
            if (rest == null) return false;
            rest.Decompose(j.connectedBody.rotation, j.transform.rotation, j.axis, j.secondaryAxis, out twist, out swingY, out swingZ);
            return true;
        }
    }
}
