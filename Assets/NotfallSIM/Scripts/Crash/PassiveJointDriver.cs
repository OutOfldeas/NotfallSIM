using System.Collections.Generic;
using UnityEngine;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Passive Gelenkmomente im Ragdoll (joint_ranges.json): vor jedem Physikschritt aus der anatomischen Stellung der Gelenke
    /// gerechnet und als Drehmomentpaar auf Kind- und Elternsegment gegeben.
    /// - Gemessene Kurven (Hüfte/Knie: Silder 2007, LWS: McGill 1994), gegenüber der Ausgangshaltung — die hält der Tonusantrieb.
    /// - Seitwärtsanschlag auf der engeren Seite (Unity kennt nur symmetrische Grenzen; z. B. Schulter Abduktion 166°,
    ///   Adduktion 53°), gleiche Steifigkeit wie der weiche Anschlag in Unity.
    /// Gerechnet wird explizit (Moment aus dem Zustand vor dem Schritt). Stabil, solange Eigenfrequenz × Schritt klein bleibt:
    /// Anschlag 100 rad/s × 1 ms (Vorlauf) = 0,1.
    /// </summary>
    public class PassiveJointDriver
    {
        class J
        {
            public ConfigurableJoint Joint;
            public Rigidbody Child, Parent;
            public JointRest Rest;
            public Vector3 A, B, C;   // Gelenkachsen im Kindrahmen: Beugung, seitwärts, Drehung (wie JointStops.Components)
            public bool CheckAbd, CheckAdd;
        }

        readonly List<J> _joints = new List<J>();
        readonly PassiveJointModel _model;
        readonly JointAngles[] _angles, _moments, _restMoments;

        /// <summary>Treiber für alle Gelenke mit Bewegungsumfang; null ohne Datei oder Gelenke.</summary>
        public static PassiveJointDriver Create(Ragdoll rd, JointRangeFile f)
        {
            if (f == null || rd == null) return null;
            var d = new PassiveJointDriver(rd, f);
            return d._joints.Count > 0 ? d : null;
        }

        PassiveJointDriver(Ragdoll rd, JointRangeFile f)
        {
            var names = new List<string>();
            foreach (var kv in rd.Segments)
            {
                var j = kv.Value.GetComponent<ConfigurableJoint>();
                var r = kv.Value.GetComponent<JointRest>();
                if (j == null || j.connectedBody == null || r == null || r.Range == null) continue;
                Vector3 a = j.axis.normalized;
                Vector3 b = (j.secondaryAxis - Vector3.Dot(j.secondaryAxis, a) * a).normalized;
                var e = r.Range;
                // Anatomische Grenze innerhalb der Unity-Grenze → hier bremsen (0,5° Spielraum gegen Doppelanschlag)
                double abdEdge = r.RestAngles.Abd + r.UnityY, addEdge = r.RestAngles.Abd - r.UnityY;
                _joints.Add(new J
                {
                    Joint = j, Child = kv.Value, Parent = j.connectedBody, Rest = r, A = a, B = b, C = Vector3.Cross(a, b),
                    CheckAbd = e.abd < abdEdge - 0.5, CheckAdd = -e.add > addEdge + 0.5
                });
                names.Add(kv.Key);
            }
            _model = new PassiveJointModel(f, names);
            _angles = new JointAngles[names.Count];
            _moments = new JointAngles[names.Count];
            _restMoments = new JointAngles[names.Count];
            for (int i = 0; i < _joints.Count; i++) _angles[i] = _joints[i].Rest.RestAngles;
            _model.Evaluate(_angles, _restMoments);
            var sb = new System.Text.StringBuilder("[Ragdoll] Gelenke ab Neutral-0 (Stellung beim Anlegen → Unity-Grenzen −X/+X/Y/Z):");
            for (int i = 0; i < _joints.Count; i++)
            {
                var j = _joints[i]; var ra = j.Rest.RestAngles;
                sb.Append($" {names[i]} B{ra.Flex:0}/A{ra.Abd:0} → {j.Joint.lowAngularXLimit.limit:0}/{j.Joint.highAngularXLimit.limit:0}/{j.Joint.angularYLimit.limit:0}/{j.Joint.angularZLimit.limit:0};");
            }
            Debug.Log(sb.Append($" {_model.Terms} passive Terme").ToString());
        }

        /// <summary>Momente für den nächsten Physikschritt setzen (vor jedem Physics.Simulate).</summary>
        public void Apply()
        {
            for (int i = 0; i < _joints.Count; i++) _angles[i] = Angles(_joints[i]);
            _model.Evaluate(_angles, _moments);
            for (int i = 0; i < _joints.Count; i++)
            {
                var j = _joints[i];
                if (j.Child.isKinematic && j.Parent.isKinematic) continue;
                var r = j.Rest;
                double mFlex = _moments[i].Flex - _restMoments[i].Flex, mAbd = _moments[i].Abd - _restMoments[i].Abd, mRot = _moments[i].Rot - _restMoments[i].Rot;
                var tr = j.Child.transform;
                Vector3 aW = tr.TransformDirection(j.A), bW = tr.TransformDirection(j.B), cW = tr.TransformDirection(j.C);
                int side = r.Range.kind == "wirbelsaeule" ? 1 : r.Side;
                if (j.CheckAbd || j.CheckAdd)
                {
                    // Seitwärtsanschlag: Feder + Dämpfer wie der weiche Anschlag in Unity (Annahme, RagdollBuilder.StopFrequency_rad_s)
                    double abd = _angles[i].Abd;
                    double rate = side * Vector3.Dot(j.Child.angularVelocity - j.Parent.angularVelocity, bW);   // rad/s, positiv = abduzierend
                    double over = j.CheckAbd && abd > r.Range.abd ? abd - r.Range.abd : j.CheckAdd && abd < -r.Range.add ? abd + r.Range.add : 0;
                    if (over != 0) mAbd -= r.StopK * over * Mathf.Deg2Rad + r.StopC * rate;
                }
                int sense = JointRange.Sense(r.Range, r.Invert);
                Vector3 t = (float)(sense * mFlex) * aW + (float)(side * mAbd) * bW + (float)mRot * cW;
                if (t.sqrMagnitude < 1e-12f) continue;
                if (!j.Child.isKinematic) j.Child.AddTorque(t);
                if (!j.Parent.isKinematic) j.Parent.AddTorque(-t);
            }
        }

        /// <summary>Anatomische Stellung des Gelenks jetzt (Grad).</summary>
        static JointAngles Angles(J j)
        {
            var q = Quaternion.Inverse(j.Parent.rotation) * j.Child.rotation;
            var dq = Quaternion.Inverse(j.Rest.Rest) * q;
            JointStops.RotationVector(dq.x, dq.y, dq.z, dq.w, out double rx, out double ry, out double rz);
            JointStops.Components(rx, ry, rz, new double[] { j.A.x, j.A.y, j.A.z }, new double[] { j.B.x, j.B.y, j.B.z },
                                  out double tw, out double sy, out double sz);
            return j.Rest.Anatomical(tw, sy, sz);
        }

        /// <summary>Anatomische Stellung eines Gelenks (für Diagnose und Verletzungsauswertung), false ohne Bewegungsumfang.</summary>
        public static bool AnatomicalAngles(ConfigurableJoint joint, out JointAngles a)
        {
            a = default(JointAngles);
            if (joint == null || joint.connectedBody == null) return false;
            var r = joint.GetComponent<JointRest>();
            if (r == null || r.Range == null) return false;
            var q = Quaternion.Inverse(joint.connectedBody.rotation) * joint.transform.rotation;
            var dq = Quaternion.Inverse(r.Rest) * q;
            JointStops.RotationVector(dq.x, dq.y, dq.z, dq.w, out double rx, out double ry, out double rz);
            JointStops.Components(rx, ry, rz, new double[] { joint.axis.x, joint.axis.y, joint.axis.z },
                                  new double[] { joint.secondaryAxis.x, joint.secondaryAxis.y, joint.secondaryAxis.z }, out double tw, out double sy, out double sz);
            a = r.Anatomical(tw, sy, sz);
            return true;
        }
    }
}
