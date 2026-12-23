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

        /// <summary>Anatomische Stellung aus den Winkeln gegenüber der Bezugslage (JointStops.Components).</summary>
        public JointAngles Anatomical(double twist, double swingY, double swingZ) =>
            JointRange.Anatomical(Range, RestAngles, twist, swingY, swingZ, JointRange.AbdSign(Range, Side), Invert);
    }
}
