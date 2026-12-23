using System.Collections.Generic;
using UnityEngine;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Airbag: bis zur Zündung zusammengefaltet in Lenkrad oder Armaturenbrett (kein Kollider, nicht zu sehen), entfaltet sich in 25 ms
    /// kinematisch Richtung Insasse und ist dann ein leichtes Polster vor dem Gas (<see cref="AirbagGas"/>): Drückt der Insasse es zurück,
    /// steigt der Druck, das Gas strömt durch die Öffnungen ab. Fangbänder halten es an der vollen Entfaltung. Der leere Sack sinkt ab
    /// 0,1 s nach der Zündung zusammen (Darstellung).
    ///
    /// Früher stand der Luftsack von Anfang an voll aufgeblasen vor dem Insassen, die Hände steckten darin. In Unity gesehen (23.12.2026).
    /// Hände und Unterarme stoßen nicht an ihn: Er entfaltet sich zwischen den Armen (Annahme).
    /// </summary>
    public class AirbagUnit
    {
        public const float DeployTime_s = 0.025f, EmptyFrom_s = 0.10f, EmptyTime_s = 0.20f;
        /// <summary>Quer zur Entfaltung und als Halt des leeren Sacks (N/m, Ns/m) sowie Fangbänder (Annahmen).</summary>
        const float Side_N_per_m = 10000f, SideDamper_Ns_per_m = 200f, Hold_N_per_m = 1000f, HoldDamper_Ns_per_m = 60f, Tether_N_per_m = 30000f, Fabric_Ns_per_m = 100f;

        /// <summary>Polster (Kollider); sichtbar ist der Sack zwischen Einbauort und Polster (<see cref="Show"/>).</summary>
        public readonly GameObject Go;
        readonly Rigidbody _rb, _car;
        readonly Collider _col;
        readonly Transform _mount;                       // Lenkrad bzw. Armaturenbrett: dort kommt der Sack heraus
        readonly Vector3 _local, _mountPoint;            // Einbauort im Fahrzeug bzw. im Rahmen von _mount
        readonly float _travel, _width;
        readonly System.Func<float> _clock;              // Zeit in der Aufzeichnung
        readonly List<Collider> _ignored = new List<Collider>();
        readonly GameObject _look; readonly Renderer _renderer;
        ConfigurableJoint _joint;
        int _stage = -1;
        float _last = float.NaN;
        /// <summary>Gas im Sack (Überdruck, Spitzenwert).</summary>
        public readonly AirbagGas Gas;

        /// <summary>Zündung in der Aufzeichnung (s); unendlich = nicht ausgelöst.</summary>
        public float FiredAt { get; private set; } = float.PositiveInfinity;
        public bool Fired => !float.IsPositiveInfinity(FiredAt);

        /// <param name="local">Einbauort im Fahrzeug (Mitte Lenkrad bzw. Klappe im Armaturenbrett)</param>
        /// <param name="size">Größe des Polsters (m), <paramref name="travel"/>: Weg bis zur vollen Entfaltung (−z des Fahrzeugs)</param>
        /// <param name="clock">Zeit in der Aufzeichnung (s), für die Wiedergabe</param>
        public AirbagUnit(Rigidbody car, Transform mount, Vector3 local, Vector3 size, float travel, System.Func<float> clock, List<GameObject> spawned, AirbagGas gas)
        {
            Gas = gas;
            _car = car; _mount = mount; _local = local; _travel = travel; _clock = clock; _width = size.x * 1.2f;
            var t = car.transform;
            _mountPoint = mount.InverseTransformPoint(t.TransformPoint(local));
            Go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Go.name = "Airbag";
            Go.transform.SetPositionAndRotation(t.TransformPoint(local), t.rotation);
            Go.transform.localScale = size;
            Go.GetComponent<Renderer>().enabled = false;
            Go.AddComponent<CrashSurface>().kind = "airbag";
            _rb = Go.AddComponent<Rigidbody>();
            _rb.mass = 0.5f;
            _rb.isKinematic = true;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            _col = Go.GetComponent<Collider>();
            _col.enabled = false;
            spawned.Add(Go);

            _look = new GameObject("Luftsack");
            var sz = new Vector3(_width, _width, travel + size.z / 2);
            _look.AddComponent<MeshFilter>();
            _renderer = _look.AddComponent<MeshRenderer>();
            _renderer.material = CrashPhysics.Mat(new Color(0.92f, 0.92f, 0.88f));
            _renderer.enabled = false;
            InteriorLook.Apply(_look, "Airbag", sz);
            spawned.Add(_look);
        }

        /// <summary>Kollider, an die der Sack nicht stößt (eigenes Fahrzeug, Hände und Unterarme, Sternumkörper). Unity vergisst das beim
        /// Einschalten des Kolliders, deshalb gemerkt und dann noch einmal gesetzt.</summary>
        public void Ignore(IEnumerable<Collider> cols)
        {
            foreach (var c in cols) { if (c == null) continue; _ignored.Add(c); Physics.IgnoreCollision(_col, c); }
        }

        /// <summary>Vor jedem Physikschritt; <paramref name="time"/> und <paramref name="deployAt"/> auf derselben Uhr.</summary>
        public void Step(float time, float deployAt)
        {
            Vector3 pos = _car.position; Quaternion rot = _car.rotation;
            float since = time - deployAt, dt = float.IsNaN(_last) ? 0 : Mathf.Clamp(time - _last, 0, 0.002f);
            _last = time;
            if (since < 0 || float.IsPositiveInfinity(deployAt)) { _rb.MovePosition(pos + rot * _local); _rb.MoveRotation(rot); return; }
            if (!Fired)
            {
                FiredAt = _clock();
                _col.enabled = true;
                foreach (var c in _ignored) if (c != null) Physics.IgnoreCollision(_col, c);
            }
            if (_joint == null)
            {
                float u = Mathf.Clamp01(since / DeployTime_s);
                _rb.MovePosition(pos + rot * (_local + new Vector3(0, 0, -_travel * u)));
                _rb.MoveRotation(rot);
                Gas.Step(dt, 0);
                if (u < 1) return;
                _rb.isKinematic = false;
                _joint = Go.AddComponent<ConfigurableJoint>();
                _joint.connectedBody = _car;
                _joint.autoConfigureConnectedAnchor = true;
                _joint.xMotion = _joint.yMotion = _joint.zMotion = ConfigurableJointMotion.Free;
                _joint.angularXMotion = _joint.angularYMotion = _joint.angularZMotion = ConfigurableJointMotion.Locked;
            }
            else
            {
                // Eindrückung gegenüber der vollen Entfaltung (+z = zum Lenkrad); Kraft des Gases drückt zum Insassen, Rückwirkung am Fahrzeug
                float x = _travel + (Quaternion.Inverse(rot) * (_rb.position - pos) - _local).z, rate = (Quaternion.Inverse(rot) * (_rb.linearVelocity - _car.GetPointVelocity(_rb.position))).z;
                float f = (float)Gas.Step(dt, x);
                if (x < 0) f += Tether_N_per_m * x;
                if (Gas.Overpressure_Pa > 0) f += Fabric_Ns_per_m * rate;
                Vector3 push = rot * new Vector3(0, 0, -f);
                _rb.AddForce(push);
                if (!_car.isKinematic) _car.AddForceAtPosition(-push, pos + rot * _local);
            }
            // Leerer Sack: in 20 Stufen weicher und zurück zum Einbauort (jeden Schritt neu zu setzen wäre teuer)
            int stage = Mathf.RoundToInt(20 * Mathf.Clamp01((since - EmptyFrom_s) / EmptyTime_s));
            if (stage == _stage) return;
            _stage = stage;
            float left = 1 - stage / 20f;
            _joint.xDrive = _joint.yDrive = new JointDrive { positionSpring = Side_N_per_m * Mathf.Lerp(0.05f, 1, left), positionDamper = SideDamper_Ns_per_m * Mathf.Lerp(0.2f, 1, left), maximumForce = float.MaxValue };
            _joint.zDrive = new JointDrive { positionSpring = Hold_N_per_m, positionDamper = HoldDamper_Ns_per_m, maximumForce = float.MaxValue };
            // Ziel gegenüber der Lage beim Anlegen, in den Achsen des Sacks; Unity rechnet das Ziel mit umgekehrtem Vorzeichen
            _joint.targetPosition = new Vector3(0, 0, -(1 - left) * (_travel - 0.03f));
        }

        /// <summary>Sichtbarer Sack zur Zeit t der Aufzeichnung: vom Einbauort bis zur Vorderfläche des Polsters.</summary>
        public void Show(float t)
        {
            if (_renderer == null || Go == null || _mount == null) return;
            float u = Mathf.Clamp01((t - FiredAt) / DeployTime_s);
            bool on = Fired && u > 0;
            if (_renderer.enabled != on) _renderer.enabled = on;
            if (!on) return;
            Vector3 back = _mount.TransformPoint(_mountPoint), front = Go.transform.TransformPoint(new Vector3(0, 0, -0.5f));
            Vector3 axis = back - front; float len = Mathf.Max(0.05f, axis.magnitude);
            float grow = Mathf.Lerp(0.3f, 1, Mathf.Sqrt(u)), empty = Mathf.Clamp01((t - FiredAt - EmptyFrom_s) / EmptyTime_s);
            var tr = _look.transform;
            tr.SetPositionAndRotation(0.5f * (back + front) - Go.transform.up * (0.05f * empty), axis.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(axis, Go.transform.up) : Go.transform.rotation);
            tr.localScale = new Vector3(_width * grow, _width * grow * Mathf.Lerp(1, 0.86f, empty), len);
        }
    }
}
