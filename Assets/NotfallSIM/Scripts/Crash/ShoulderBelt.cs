using UnityEngine;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Schultergurt als ein Band über Brustbein und Schulter/Rippen: eine Bandkraft F, davon <see cref="ThoraxModel.BeltSternumShare"/>
    /// am Brustbein, der Rest am Thorax — unabhängig davon, wie weit das Brustbein nachgibt. (Zwei getrennte Gurtfedern teilen nur die
    /// Steifigkeit: Weil das Brustbein ausweicht, kamen dort bei „50 %“ statisch nur 21–27 % der Gurtkraft an.)
    /// Bandweg = mit denselben Anteilen gewichteter Weg beider Punkte im Fahrzeugrahmen, damit stimmt die Arbeit überein.
    /// Hält nach vorn und oben, nicht zur Seite (Schultergurt rutscht ab). Vor jedem Physikschritt Apply(dt).
    /// </summary>
    public class ShoulderBelt
    {
        /// <summary>Gurtband ≈ 140 kN/m (Dehnung ~7 % bei 10 kN auf 1 m), Dämpfung, Gurtlose — didaktische Größenordnung.</summary>
        public const float Stiffness_N_per_m = 140000f, Damping_Ns_per_m = 3000f, Slack_m = 0.06f;

        readonly Rigidbody _sternum, _thorax, _car;
        readonly Vector3 _sternum0, _thorax0, _side;   // im Fahrzeugrahmen
        float _lastStretch;

        /// <summary>Aktuelle Bandkraft (N), Summe aus Brustbein und Thorax.</summary>
        public float Force_N { get; private set; }

        ShoulderBelt(Rigidbody sternum, Rigidbody thorax, Rigidbody car)
        {
            _sternum = sternum; _thorax = thorax; _car = car;
            _sternum0 = Local(sternum.position); _thorax0 = Local(thorax.position);
            _side = Quaternion.Inverse(car.rotation) * thorax.transform.right;
            _lastStretch = -Slack_m;
        }

        public static ShoulderBelt Create(Ragdoll rd, Rigidbody car) =>
            rd?.Sternum == null || rd.Thorax == null || car == null ? null : new ShoulderBelt(rd.Sternum, rd.Thorax, car);

        // ohne transform.lossyScale: Punkt im Rahmen des Fahrzeugkörpers
        Vector3 Local(Vector3 world) => Quaternion.Inverse(_car.rotation) * (world - _car.position);

        public void Apply(float dt)
        {
            float w = (float)ThoraxModel.BeltSternumShare;
            Vector3 e = w * (Local(_sternum.position) - _sternum0) + (1 - w) * (Local(_thorax.position) - _thorax0);
            e -= Vector3.Dot(e, _side) * _side;
            float way = e.magnitude, stretch = way - Slack_m;
            float rate = dt > 0 ? (stretch - _lastStretch) / dt : 0;
            _lastStretch = stretch;
            Force_N = stretch > 0 ? Mathf.Max(0, Stiffness_N_per_m * stretch + Damping_Ns_per_m * rate) : 0;   // Band zieht nur
            if (Force_N <= 0) return;
            Vector3 force = _car.rotation * (e / way) * -Force_N;
            if (!_sternum.isKinematic) _sternum.AddForce(w * force);
            if (!_thorax.isKinematic) _thorax.AddForceAtPosition((1 - w) * force, _thorax.position);
            if (!_car.isKinematic) _car.AddForceAtPosition(-force, w * _sternum.position + (1 - w) * _thorax.position);
        }
    }
}
