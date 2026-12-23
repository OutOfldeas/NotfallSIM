using System;
using System.Collections.Generic;
using UnityEngine;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Röhrenknochen, der in der Physik brechen kann: Ober- und Unterschenkel bestehen aus zwei Körpern, die ein gesperrtes Gelenk an der
    /// Bruchstelle hält. Dessen Moment quer zur Knochenachse ist das Biegemoment. Erreicht es die Toleranz, halten nur noch Muskeln und Haut:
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

        /// <summary>Vor jedem Rechenschritt: Biegemoment des letzten Schritts prüfen.</summary>
        public void Step(float dt, float time)
        {
            if (Broken || Joint == null || Near.isKinematic && Far.isKinematic) return;
            Vector3 m = Joint.currentTorque, d = Far.transform.TransformDirection(Dir);
            if (Load.Step((m - Vector3.Dot(m, d) * d).magnitude, dt)) { BrokenAt_s = time; Release(); }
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
    /// Gelenk, das längs nachgibt (Wirbelsäule, Rückfuß): Feder mit begrenzter Kraft (<see cref="AxialColumn"/>). Nur im Unfall beweglich,
    /// sonst gesperrt (beim Ziehen in der Sandbox rechnet Unity mit großen Schritten).
    /// </summary>
    public class BoneColumn
    {
        public ColumnSpec Spec;
        public string Segment;
        public ConfigurableJoint Joint;
        public Rigidbody Child, Parent;
        public AxialColumn Law;
        public float BrokenAt_s = -1;
        bool _free;

        public void Begin(bool crash)
        {
            if (Joint == null || _free == crash) return;
            _free = crash;
            // Der gestauchte Knochen bleibt kürzer: Bezugslage nachführen, sonst reißt das Sperren die Teile wieder auseinander
            if (!crash && Law.Broken)
            {
                Vector3 b = Parent.transform.InverseTransformPoint(Child.transform.TransformPoint(Joint.anchor));
                Joint.autoConfigureConnectedAnchor = false; Joint.connectedAnchor = b;
            }
            Law.Rearm();
            Joint.zMotion = crash ? ConfigurableJointMotion.Free : ConfigurableJointMotion.Locked;   // z = Längsachse (Quer × vorn)
        }

        public void Apply(float time)
        {
            if (!_free || Joint == null || Child.isKinematic && Parent.isKinematic) return;
            Vector3 a = Child.transform.TransformPoint(Joint.anchor), b = Parent.transform.TransformPoint(Joint.connectedAnchor), u = a - b;
            // Richtung, in die das Kind beim Stauchen rückt; bei messbarem Weg aus dem Weg selbst (die übrigen Achsen sind gesperrt)
            Vector3 n = -Spec.up * Child.transform.TransformDirection(Vector3.Cross(Joint.axis, Joint.secondaryAxis).normalized);
            if (Vector3.Dot(n, Child.transform.up) * Spec.up > 0) n = -n;
            float x = Vector3.Dot(u, n), len = u.magnitude;
            if (len > 0.0005f && Mathf.Abs(x) > 0.5f * len) { n = u / (x > 0 ? len : -len); x = x > 0 ? len : -len; }
            float v = Vector3.Dot(Child.GetPointVelocity(a) - Parent.GetPointVelocity(a), n);
            bool before = Law.Broken;
            float f = (float)Law.Step(x, v);
            if (!before && Law.Broken) BrokenAt_s = time;
            if (!Child.isKinematic) Child.AddForceAtPosition(-f * n, a);
            if (!Parent.isKinematic) Parent.AddForceAtPosition(f * n, a);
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
