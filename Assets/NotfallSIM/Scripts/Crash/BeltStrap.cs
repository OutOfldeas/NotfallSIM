using UnityEngine;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Ein Gurtband am Fahrzeug, das einen oder zwei Punkte des Körpers hält. Schultergurt: über Brustbein und Schulter/Rippen, eine
    /// Bandkraft F, davon <see cref="ThoraxModel.BeltSternumShare"/> am Brustbein, der Rest am Thorax — unabhängig davon, wie weit das
    /// Brustbein nachgibt. (Zwei getrennte Gurtfedern teilen nur die Steifigkeit: Weil das Brustbein ausweicht, kamen dort bei „50 %“
    /// statisch nur 21–27 % der Gurtkraft an.) Beckengurt: am Becken.
    /// Bandweg = mit denselben Anteilen gewichteter Weg der Punkte im Fahrzeugrahmen, damit stimmt die Arbeit überein.
    /// Hält nach vorn und oben, nicht zur Seite (Gurt rutscht ab). Vor jedem Physikschritt Apply(dt).
    /// </summary>
    public class BeltStrap
    {
        /// <summary>Gurtband ≈ 140 kN/m (Dehnung ~7 % bei 10 kN auf 1 m) und Gurtlose — didaktische Größenordnung.</summary>
        public const float Stiffness_N_per_m = 140000f, ShoulderSlack_m = 0.06f, LapSlack_m = 0.04f;
        /// <summary>Verlust im Band (s/m): F = k·s·(1 + λ·ṡ) nach Hunt und Crossley 1975, bei 5 m/s geht gut die Hälfte der Energie verloren
        /// (Annahme). Die Dämpfung wächst mit der Dehnung. Vorher c·ṡ ab dem ersten Straffen: 20 kN schlagartig, 1 500 g am Brustbein.</summary>
        public const float Loss_s_per_m = 0.08f;

        readonly Rigidbody _a, _b, _car;
        readonly float _share, _slack;                 // Anteil der Bandkraft an _a (der Rest an _b), Gurtlose
        readonly Vector3 _a0, _b0, _side;              // im Fahrzeugrahmen
        float _lastStretch;

        /// <summary>Aktuelle Bandkraft (N), Summe aller Punkte.</summary>
        public float Force_N { get; private set; }

        BeltStrap(Rigidbody a, Rigidbody b, float share, float slack, Transform body, Rigidbody car)
        {
            _a = a; _b = b; _share = share; _slack = slack; _car = car;
            // Aus den Transforms, nicht aus den Rigidbodies: Beim Aufbau hat das Fahrzeug seine Drehung gerade erst bekommen, die Physik
            // kennt sie noch nicht. Mit Rigidbody.rotation riss der Gurt den Fahrer jedes quer stehenden Fahrzeugs zur Seite aus dem Sitz
            // (Szenario Kreuzung, in Unity gesehen: 30 cm in 10 ms, noch vor dem Anprall).
            var inv = Quaternion.Inverse(car.transform.rotation);
            _a0 = inv * (a.transform.position - car.transform.position);
            _b0 = b != null ? inv * (b.transform.position - car.transform.position) : Vector3.zero;
            _side = inv * body.right;
            _lastStretch = -slack;
        }

        public static BeltStrap Shoulder(Ragdoll rd, Rigidbody car) =>
            rd?.Sternum == null || rd.Thorax == null || car == null ? null
            : new BeltStrap(rd.Sternum, rd.Thorax, (float)ThoraxModel.BeltSternumShare, ShoulderSlack_m, rd.Thorax.transform, car);

        public static BeltStrap Lap(Ragdoll rd, Rigidbody car)
        {
            Rigidbody pelvis = null;
            if (rd == null || car == null || !rd.Segments.TryGetValue("Becken", out pelvis) || pelvis == null) return null;
            return new BeltStrap(pelvis, null, 1, LapSlack_m, pelvis.transform, car);
        }

        // ohne transform.lossyScale: Punkt im Rahmen des Fahrzeugkörpers
        Vector3 Local(Vector3 world) => Quaternion.Inverse(_car.rotation) * (world - _car.position);

        public void Apply(float dt)
        {
            Vector3 e = _share * (Local(_a.position) - _a0);
            if (_b != null) e += (1 - _share) * (Local(_b.position) - _b0);
            e -= Vector3.Dot(e, _side) * _side;
            float way = e.magnitude, stretch = way - _slack;
            float rate = dt > 0 ? (stretch - _lastStretch) / dt : 0;
            _lastStretch = stretch;
            Force_N = stretch > 0 ? Mathf.Max(0, Stiffness_N_per_m * stretch * (1 + Loss_s_per_m * rate)) : 0;   // Band zieht nur
            if (Force_N <= 0) return;
            Vector3 force = _car.rotation * (e / way) * -Force_N;
            if (!_a.isKinematic) _a.AddForceAtPosition(_share * force, _a.position);
            if (_b != null && !_b.isKinematic) _b.AddForceAtPosition((1 - _share) * force, _b.position);
            if (!_car.isKinematic) _car.AddForceAtPosition(-force, _b != null ? _share * _a.position + (1 - _share) * _b.position : _a.position);
        }
    }
}
