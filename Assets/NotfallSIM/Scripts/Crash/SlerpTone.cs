using System;
using UnityEngine;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Drehantrieb eines Gelenks (Haltetonus, Muskeln) mit physikalischen Werten. Im Slerp-Modus regelt PhysX nicht den Winkel, sondern
    /// den Imaginärteil der Lagedifferenz (sin θ/2): Aus der eingestellten Feder k wird das Moment k/4 · sin θ, aus der Dämpfung c wird
    /// c/4 · cos²(θ/2), aus der Höchstkraft F das Moment F/2. Gemessen mit der Gelenkprobe im Testlauf (23.12.2026: 200 eingestellt,
    /// 50 Nm/rad wirksam). Alle Antriebe laufen deshalb über diese Klasse; k in Nm/rad, c in Nms/rad, Moment in Nm.
    /// </summary>
    public static class SlerpTone
    {
        public static JointDrive Drive(float k, float c, float maxTorque_Nm = float.MaxValue) => new JointDrive
        {
            positionSpring = 4 * k, positionDamper = 4 * c,
            maximumForce = maxTorque_Nm > 1e30f ? float.MaxValue : 2 * maxTorque_Nm
        };

        public static float Stiffness(JointDrive d) => d.positionSpring / 4;
        public static float Damping(JointDrive d) => d.positionDamper / 4;

        /// <summary>Moment des Antriebs auf das Kindsegment (Nm, Welt). rotation = Drehvektor gegenüber der Ruhelage (rad), w = Drehgeschwindigkeit
        /// des Kindes gegenüber dem Elternsegment (rad/s), beide in Weltachsen.</summary>
        public static Vector3 Torque(JointDrive d, Vector3 rotation, Vector3 w)
        {
            float th = rotation.magnitude, half = Mathf.Cos(th / 2);
            var m = -Stiffness(d) * (th > 1e-5f ? Mathf.Sin(th) / th : 1) * rotation - Damping(d) * half * half * w;
            return d.maximumForce > 1e30f ? m : Vector3.ClampMagnitude(m, d.maximumForce / 2);
        }
    }
}
