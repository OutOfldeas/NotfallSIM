using UnityEngine;

namespace NotfallSIM.Crash
{
    /// <summary>Relative Lage Kind zu Eltern beim Anlegen des Gelenks — darauf beziehen sich die Gelenkgrenzen (CrashGauges).</summary>
    public class JointRest : MonoBehaviour
    {
        public Quaternion Rest;
        /// <summary>Beugung beim Anlegen (Grad, 0 = gestreckt) und Richtung der Streckung (−1/+1 bezogen auf die Beugeachse).</summary>
        public float FlexAtRest_deg;
        public int ExtensionSign = -1;

        // ---- Bewegungsumfang (joint_ranges.json), null ohne Datei
        public JointRangeEntry Range;
        public bool Male, Invert;
        public string Segment;
        public int Side = 1;
        /// <summary>Anatomische Stellung beim Anlegen (Neutral-0, Grad).</summary>
        [System.NonSerialized] public JointAngles RestAngles;
        /// <summary>Symmetrische Seitwärtsgrenze in Unity (Grad) und Steifigkeit/Dämpfung des weichen Anschlags.</summary>
        public float UnityY, UnityZ, StopK, StopC;
        /// <summary>Anschlagsteifigkeit je Seite (gemessen oder Standard) und die Werte in Unity.</summary>
        [System.NonSerialized] public JointStopSet Stops;

        /// <summary>Passives Moment (PassiveJointDriver) auf das Kindsegment im letzten Schritt (Nm, Welt) — für die Halsmessdose.</summary>
        [System.NonSerialized] public Vector3 PassiveMoment;

        double _twist;
        /// <summary>Durchgehenden Beugewinkel neu beginnen (Körper neu hingelegt oder neu gestartet).</summary>
        public void ResetTwist() { _twist = 0; }

        /// <summary>
        /// Winkel gegenüber der Bezugslage im Gelenkrahmen (Grad; Achsen im Kindkörper): Kugelgelenke (Schulter, Hüfte) zerlegt wie der Anschlag
        /// in PhysX, die übrigen über den Drehvektor. Die Beugung der Kugelgelenke läuft über ±180° durch: Die Schulter hat ihren Anschlag bei
        /// 169°, ein hochgerissener Arm kommt darüber hinaus.
        /// </summary>
        public void Decompose(Quaternion parent, Quaternion child, Vector3 axis, Vector3 secondary, out double twist, out double swingY, out double swingZ)
        {
            var q = Quaternion.Inverse(Rest) * Quaternion.Inverse(parent) * child;
            double[] a = { axis.x, axis.y, axis.z }, b = { secondary.x, secondary.y, secondary.z };
            if (Range != null && Range.kind == "kugel")
            {
                JointStops.SwingTwist(q.x, q.y, q.z, q.w, a, b, out twist, out swingY, out swingZ);
                twist = _twist = JointStops.Unwrap(twist, _twist);
                return;
            }
            JointStops.RotationVector(q.x, q.y, q.z, q.w, out double rx, out double ry, out double rz);
            JointStops.Components(rx, ry, rz, a, b, out twist, out swingY, out swingZ);
        }

        /// <summary>Anatomische Stellung aus den Winkeln gegenüber der Bezugslage (<see cref="Decompose"/>).</summary>
        public JointAngles Anatomical(double twist, double swingY, double swingZ) =>
            JointRange.Anatomical(Range, RestAngles, twist, swingY, swingZ, JointRange.AbdSign(Range, Side), Invert);
    }
}
