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
            public double AbdEdge, AddEdge;   // Grenzen des symmetrischen Unity-Anschlags (anatomisch, Grad)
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
                    CheckAbd = e.abd < abdEdge - 0.5, CheckAdd = -e.add > addEdge + 0.5, AbdEdge = abdEdge, AddEdge = addEdge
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
                if (j.Joint.xMotion == ConfigurableJointMotion.Limited) ShoulderStop(j);
                var r = j.Rest;
                double mFlex = _moments[i].Flex - _restMoments[i].Flex, mAbd = _moments[i].Abd - _restMoments[i].Abd, mRot = _moments[i].Rot - _restMoments[i].Rot;
                var tr = j.Child.transform;
                Vector3 aW = tr.TransformDirection(j.A), bW = tr.TransformDirection(j.B), cW = tr.TransformDirection(j.C);
                int side = JointRange.AbdSign(r.Range, r.Side);
                int sense = JointRange.Sense(r.Range, r.Invert);
                var st = r.Stops;
                Vector3 wRel = j.Child.angularVelocity - j.Parent.angularVelocity;
                if (j.CheckAbd || j.CheckAdd || st.Measured)
                {
                    // Seitwärtsanschlag ab der anatomischen Grenze mit der Steifigkeit der Seite (gemessen oder Standard), abzüglich
                    // dessen, was der symmetrische Anschlag in Unity ab seiner Grenze schon gibt
                    double abd = _angles[i].Abd;
                    double rate = side * Vector3.Dot(wRel, bW);   // rad/s, positiv = abduzierend
                    double overA = abd > r.Range.abd ? abd - r.Range.abd : abd < -r.Range.add ? abd + r.Range.add : 0;
                    double overU = abd > j.AbdEdge ? abd - j.AbdEdge : abd < j.AddEdge ? abd - j.AddEdge : 0;
                    // Axialer Druck im Gelenk macht das Sprunggelenk steifer (Funk 2002: Inversion 21 Nm ohne, 77 Nm mit 2 kN Vorlast).
                    // currentForce wirkt auf das Kind (Fuß): Der Unterschenkel drückt ihn nach unten, also gegen die Achse
                    double axial = st.LoadedAxial_N > 0 ? Mathf.Max(0, -Vector3.Dot(j.Joint.currentForce, j.Parent.transform.up)) : 0;
                    double kSide = overA > 0 ? st.KAbdAt(axial) : st.KAddAt(axial);
                    if (overA != 0 || overU != 0)
                        mAbd -= JointRange.ExtraStopMoment(kSide, st.KUnityYZ, st.C(kSide), st.C(st.KUnityYZ), overA, overU, rate);
                }
                if (st.KRot > 0)
                {
                    // Drehung um die Längsachse: gemessene Steifigkeit statt der gemeinsamen Seitwärts-/Drehfeder in Unity
                    // (Knie: Seitwärts 1283 Nm/rad, Drehung viel weicher) — Unity-Anteil ab seiner Grenze abgezogen
                    double rot = _angles[i].Rot, lim = r.Range.rot, zHi = r.RestAngles.Rot + r.UnityZ, zLo = r.RestAngles.Rot - r.UnityZ;
                    double overA = rot > lim ? rot - lim : rot < -lim ? rot + lim : 0;
                    double overU = rot > zHi ? rot - zHi : rot < zLo ? rot - zLo : 0;
                    if (overA != 0 || overU != 0)
                    {
                        double rate = Vector3.Dot(wRel, cW);   // rad/s, positiv = Drehung nach +Rot
                        mRot -= JointRange.ExtraStopMoment(st.KRot, st.KUnityYZ, st.CRot(st.KRot), st.CRot(st.KUnityYZ), overA, overU, rate);
                    }
                }
                if (st.Measured && st.KFlex != st.KExt)
                {
                    // Beugeachse: Unity hat die weichere Seite, hier der Rest der steiferen (Grenzen in Unity = anatomische Grenzen)
                    double flex = _angles[i].Flex, fMax = JointRange.Flex(r.Range, r.Male), eMax = JointRange.Ext(r.Range, r.Male);
                    double over = flex > fMax ? flex - fMax : flex < -eMax ? flex + eMax : 0;
                    if (over != 0)
                    {
                        double kSide = over > 0 ? st.KFlex : st.KExt;
                        double rate = sense * Vector3.Dot(wRel, aW);   // rad/s, positiv = beugend
                        mFlex -= JointRange.ExtraStopMoment(kSide, st.KUnityX, st.C(kSide), st.C(st.KUnityX), over, over, rate);
                    }
                }
                Vector3 t = (float)(sense * mFlex) * aW + (float)(side * mAbd) * bW + (float)mRot * cW;
                r.PassiveMoment = t;
                if (t.sqrMagnitude < 1e-12f) continue;
                if (!j.Child.isKinematic) j.Child.AddTorque(t);
                if (!j.Parent.isKinematic) j.Parent.AddTorque(-t);
            }
        }

        /// <summary>Schulter: jenseits des freien Wegs des Schultergürtels liegt der Oberarm am Brustkorb an (steile Feder, nur Druck auf dem Weg
        /// zurück). Die weiche Feder davor rechnet Unity (RagdollBuilder.SoftShoulder).</summary>
        static void ShoulderStop(J j)
        {
            Vector3 a = j.Child.transform.TransformPoint(j.Joint.anchor), b = j.Parent.transform.TransformPoint(j.Joint.connectedAnchor), d = a - b;
            float len = d.magnitude, over = len - RagdollBuilder.ShoulderTravel_m;
            if (over <= 0) return;
            Vector3 f = -RagdollBuilder.ShoulderStop_N_m * over / len * d;
            if (!j.Child.isKinematic) j.Child.AddForceAtPosition(f, a);
            if (!j.Parent.isKinematic) j.Parent.AddForceAtPosition(-f, a);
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
