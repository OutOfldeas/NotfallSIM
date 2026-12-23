using System;
using System.Collections.Generic;
using UnityEngine;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Röhrenknochen, der in der Physik brechen kann: Ober- und Unterschenkel bestehen aus zwei Körpern, die ein Gelenk an der Bruchstelle
    /// hält. Im Unfall ist es eine steife Feder — die Biegung des ganzen Schafts, gemessen im Dreipunktversuch — und ihr Moment das
    /// Biegemoment; ein starres Gelenk gäbe jeden Stoß ungemildert weiter. Erreicht es die Toleranz, halten nur noch Muskeln und Haut:
    /// Das Bein knickt ein, der Stoßfänger bremst nicht länger das ganze Bein. Vorher trug der Knochen nach dem Bruch volle Last weiter.
    /// Beide Teile haben ihren Ursprung am proximalen Gelenk des Segments, Punkte im Segment gelten also für beide.
    /// </summary>
    public class BoneShaft
    {
        public string Segment;
        public ShaftSpec Spec;
        public Rigidbody Near, Far;
        public ConfigurableJoint Joint;
        public Vector3 Dir;          // Knochenachse proximal → distal (im Segment)
        public float Length_m, Pivot_m;
        public ShaftLoad Load;
        public float BrokenAt_s = -1;
        public Vector3 PivotLocal => Dir * Pivot_m;
        public bool Broken => Load.Broken;

        public float Stiffness_Nm_rad;

        bool _free;

        public void Begin(bool crash) { if (crash) Load.Rearm(); else SetFree(false); }

        /// <summary>Quer nachgiebig nur bei feinen Schritten (<see cref="BoneColumn.FineStep_s"/>), sonst gesperrt.</summary>
        void SetFree(bool free)
        {
            if (Broken || Joint == null || _free == free) return;
            _free = free;
            Joint.angularXMotion = Joint.angularYMotion = free ? ConfigurableJointMotion.Free : ConfigurableJointMotion.Locked;   // z = Drehung um die Knochenachse
        }

        /// <summary>Vor jedem Rechenschritt: Biegemoment aus dem Knick zwischen beiden Teilen; bricht der Knochen, bleibt nur der Weichteilrest.</summary>
        public void Step(float time, float dt)
        {
            if (Broken || Joint == null || Near.isKinematic && Far.isKinematic) return;
            SetFree(dt <= BoneColumn.FineStep_s);
            if (!_free) return;
            Vector3 dn = Near.transform.TransformDirection(Dir), df = Far.transform.TransformDirection(Dir), ax = Vector3.Cross(dn, df);
            float s = ax.magnitude, angle = Mathf.Atan2(s, Vector3.Dot(dn, df));
            Vector3 bend = s > 1e-7f ? ax * (angle / s) : Vector3.zero, w = Far.angularVelocity - Near.angularVelocity;
            if (Load.Step(Stiffness_Nm_rad * angle)) { BrokenAt_s = time; Release(); return; }
            Vector3 m = Stiffness_Nm_rad * bend + (float)Spec.damping_Nms_rad * (w - Vector3.Dot(w, df) * df);
            if (!Far.isKinematic) Far.AddTorque(-m);
            if (!Near.isKinematic) Near.AddTorque(m);
        }

        void Release()
        {
            float free = (float)Spec.freeAngle_deg;
            Joint.angularXMotion = Joint.angularYMotion = Joint.angularZMotion = ConfigurableJointMotion.Limited;
            Joint.lowAngularXLimit = new SoftJointLimit { limit = -free };
            Joint.highAngularXLimit = Joint.angularYLimit = Joint.angularZLimit = new SoftJointLimit { limit = free };
            Joint.angularXLimitSpring = Joint.angularYZLimitSpring = new SoftJointLimitSpring { spring = (float)Spec.stop_Nm_rad, damper = (float)Spec.residualDamping_Nms_rad };
            Joint.rotationDriveMode = RotationDriveMode.Slerp;
            Joint.slerpDrive = SlerpTone.Drive((float)Spec.residual_Nm_rad, (float)Spec.residualDamping_Nms_rad);
            Joint.projectionAngle = 180;
        }
    }

    /// <summary>
    /// Gelenk, das längs nachgibt (Wirbelsäule, Rückfuß): Feder mit begrenzter Kraft (<see cref="AxialColumn"/>). Nur bei feinen Schritten im
    /// Unfall beweglich, sonst gesperrt: Der leichte Fuß an 1 kN/mm schwingt mit rund 200 Hz, Schritte von 1 ms wären dafür zu grob.
    /// </summary>
    public class BoneColumn
    {
        public const float FineStep_s = 0.0003f;
        public ColumnSpec Spec;
        public string Segment;
        public ConfigurableJoint Joint;
        public Rigidbody Child, Parent;
        public AxialColumn Law;
        public float BrokenAt_s = -1;
        bool _free;
        Vector3 _inChild, _inParent;   // Stauchrichtung (Bewegung des Kindes) in beiden Körpern

        /// <summary>Beim Bauen, in der Ausgangslage des Gelenks.</summary>
        public void Init()
        {
            Vector3 n = Child.transform.TransformDirection(Vector3.Cross(Joint.axis, Joint.secondaryAxis).normalized);
            if (Vector3.Dot(n, Child.transform.up) * Spec.up > 0) n = -n;
            _inChild = Child.transform.InverseTransformDirection(n); _inParent = Parent.transform.InverseTransformDirection(n);
        }

        public void Begin(bool crash) { if (crash) Law.Rearm(); else SetFree(false); }

        void SetFree(bool free)
        {
            if (_free == free) return;
            _free = free;
            // Der gestauchte Knochen bleibt kürzer: Bezugslage nachführen, sonst reißt das Sperren die Teile wieder auseinander
            if (!free && Law.Broken)
            {
                Vector3 b = Parent.transform.InverseTransformPoint(Child.transform.TransformPoint(Joint.anchor));
                Joint.autoConfigureConnectedAnchor = false; Joint.connectedAnchor = b;
            }
            Law.Rest();
            Joint.zMotion = free ? ConfigurableJointMotion.Free : ConfigurableJointMotion.Locked;   // z = Längsachse (Quer × vorn)
        }

        public void Apply(float time, float dt)
        {
            if (Joint == null || Child.isKinematic && Parent.isKinematic) return;
            SetFree(dt <= FineStep_s);
            if (!_free) return;
            Vector3 a = Child.transform.TransformPoint(Joint.anchor), b = Parent.transform.TransformPoint(Joint.connectedAnchor), u = a - b;
            // Quer ist das Gelenk gesperrt, der Weg selbst zeigt also die Richtung. Die Achsen beider Körper laufen auseinander, sobald sich das
            // Gelenk dreht (Fuß gestreckt); sie bestimmen nur das Vorzeichen und die Richtung bei verschwindendem Weg
            Vector3 n = (Child.transform.TransformDirection(_inChild) + Parent.transform.TransformDirection(_inParent)).normalized;
            float x = Vector3.Dot(u, n), len = u.magnitude;
            if (len > 0.0005f) { n = u / (x > 0 ? len : -len); x = x > 0 ? len : -len; }
            float v = Vector3.Dot(Child.GetPointVelocity(a) - Parent.GetPointVelocity(a), n);
            bool before = Law.Broken;
            float f = (float)Law.Step(x, v);
            if (!before && Law.Broken) BrokenAt_s = time;
            if (!Child.isKinematic) Child.AddForceAtPosition(-f * n, a);
            if (!Parent.isKinematic) Parent.AddForceAtPosition(f * n, a);
        }
    }

    /// <summary>
    /// Weichteile eines Knochens (<see cref="FleshSpec"/>): zwei Massenpunkte auf der Knochenachse, zusammen mit dem Knochen dieselbe Masse,
    /// derselbe Schwerpunkt und dieselbe Trägheit wie das Segment nach de Leva. Nur bei feinen Schritten im Unfall eigenständig, sonst sitzt
    /// die ganze Masse wieder am Körper. Beim Wechsel bleiben Impuls und Drehimpuls erhalten.
    /// </summary>
    public class FleshMass
    {
        readonly Rigidbody _rb;
        readonly FleshSpec _spec;
        readonly float _mass, _point, _damping;                   // ganze Masse, Masse je Punkt
        readonly Vector3 _tensor, _boneTensor;
        readonly Vector3[] _local = new Vector3[2], _p = new Vector3[2], _v = new Vector3[2];
        bool _free;
        /// <summary>Größter Weg der Weichteile gegen den Knochen (m) und größte Kraft auf ihn (N) in dieser Einwirkung.</summary>
        public float PeakTravel_m { get; private set; }
        public float PeakForce_N { get; private set; }

        /// <param name="dir">Knochenachse im Körper; die Hauptachse längs des Knochens ist y (RagdollBuilder.ApplyInertia).</param>
        public FleshMass(Rigidbody rb, FleshSpec spec, Vector3 dir)
        {
            _rb = rb; _spec = spec; _mass = rb.mass; _tensor = rb.inertiaTensor;
            float share = (float)spec.share, across = (_tensor.x + _tensor.z) / 2, reach = Mathf.Sqrt(across / _mass);
            _point = _mass * share / 2;
            _damping = (float)spec.Damping_Ns_m(_point);
            // Punkte im Abstand des Trägheitsradius: quer behält der Knochen den Anteil (1 − share), längs alles
            float taken = _mass * share * reach * reach;
            _boneTensor = new Vector3(Mathf.Max(0.02f * _tensor.x, _tensor.x - taken), _tensor.y, Mathf.Max(0.02f * _tensor.z, _tensor.z - taken));
            _local[0] = rb.centerOfMass + reach * dir; _local[1] = rb.centerOfMass - reach * dir;
        }

        public void Begin(bool crash) { if (crash) { PeakTravel_m = 0; PeakForce_N = 0; } else SetFree(false); }

        void SetFree(bool free)
        {
            if (_free == free) return;
            _free = free;
            if (free)
            {
                for (int i = 0; i < 2; i++) { _p[i] = _rb.transform.TransformPoint(_local[i]); _v[i] = _rb.GetPointVelocity(_p[i]); }
                _rb.mass = _mass - 2 * _point; _rb.inertiaTensor = _boneTensor;
                return;
            }
            Vector3 com = _rb.worldCenterOfMass, v = CrashPhysics.Velocity(_rb), push = Vector3.zero, spin = Vector3.zero;
            for (int i = 0; i < 2; i++)
            {
                Vector3 a = _rb.transform.TransformPoint(_local[i]), dp = _point * (_v[i] - _rb.GetPointVelocity(a));
                push += dp; spin += Vector3.Cross(a - com, dp);
            }
            _rb.mass = _mass; _rb.inertiaTensor = _tensor;
            if (_rb.isKinematic) return;
            CrashPhysics.SetVelocity(_rb, v + push / _mass);
            var q = _rb.rotation * _rb.inertiaTensorRotation;
            Vector3 l = Quaternion.Inverse(q) * spin;
            _rb.angularVelocity += q * new Vector3(l.x / _tensor.x, l.y / _tensor.y, l.z / _tensor.z);
        }

        /// <summary>Vor jedem Rechenschritt: Kraft zwischen Weichteilen und Knochen, Weichteile einen Schritt weiter.</summary>
        public void Step(float dt)
        {
            SetFree(dt <= BoneColumn.FineStep_s && !_rb.isKinematic);
            if (!_free) return;
            float force = 0;
            for (int i = 0; i < 2; i++)
            {
                Vector3 a = _rb.transform.TransformPoint(_local[i]), u = _p[i] - a;
                float r = u.magnitude;
                Vector3 f = _damping * (_v[i] - _rb.GetPointVelocity(a));
                if (r > 1e-6f) f += (float)_spec.Spring_N(r, _point) / r * u;
                _rb.AddForceAtPosition(f, a);
                _v[i] += dt * (Physics.gravity - f / _point);
                _p[i] += dt * _v[i];
                force += f.magnitude; PeakTravel_m = Mathf.Max(PeakTravel_m, r);
            }
            PeakForce_N = Mathf.Max(PeakForce_N, force);
        }
    }

    /// <summary>Kontakte des distalen Teils eines Knochens an den Messaufnehmer des Segments weitergeben.</summary>
    public class SensorRelay : MonoBehaviour
    {
        public CrashSensor Target;
        void OnCollisionEnter(Collision c) { if (Target != null) Target.Relay(c, transform); }
        void OnCollisionStay(Collision c) { if (Target != null) Target.Relay(c, transform); }
    }
}
