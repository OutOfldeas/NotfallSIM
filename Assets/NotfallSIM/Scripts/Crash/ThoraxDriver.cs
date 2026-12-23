using UnityEngine;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Ergänzt den Brustkorb-Federantrieb in Unity (erste Feder) vor jedem Physikschritt zum Brustkorbmodell
    /// (<see cref="ThoraxModel"/>): Dämpfung je nach Tempo und Richtung (über den Antrieb, also implizit und stabil auch bei 1 ms),
    /// zweite Feder und Maxwell-Glied als Kraft zwischen Brustbein und Thorax.
    /// </summary>
    public class ThoraxDriver
    {
        readonly ConfigurableJoint _joint;
        readonly Rigidbody _sternum, _thorax;
        readonly float _restOffset;
        double _maxwell_N;
        float _damper = -1;

        /// <summary>Aktuelle Eindrückung (m) und Kraft der Zusatzanteile (N) — für Protokoll und Tests in Unity.</summary>
        public double Deflection_m { get; private set; }
        public double ExtraForce_N { get; private set; }

        ThoraxDriver(ConfigurableJoint j, Rigidbody sternum, Rigidbody thorax)
        {
            _joint = j; _sternum = sternum; _thorax = thorax;
            _restOffset = Vector3.Dot(sternum.position - thorax.position, sternum.transform.forward);
        }

        public static ThoraxDriver Create(Ragdoll rd)
        {
            if (rd?.Sternum == null || rd.Thorax == null) return null;
            var j = rd.Sternum.GetComponent<ConfigurableJoint>();
            return j == null ? null : new ThoraxDriver(j, rd.Sternum, rd.Thorax);
        }

        public void Apply(float dt)
        {
            if (_sternum.isKinematic && _thorax.isKinematic) return;
            Vector3 fwd = _sternum.transform.forward;
            double d = _restOffset - Vector3.Dot(_sternum.position - _thorax.position, fwd);
            Vector3 vThoraxAtSternum = CrashPhysics.Velocity(_thorax) + Vector3.Cross(_thorax.angularVelocity, _sternum.position - _thorax.worldCenterOfMass);
            double v = -Vector3.Dot(CrashPhysics.Velocity(_sternum) - vThoraxAtSternum, fwd);   // positiv = eindrückend
            Deflection_m = d;

            // Dämpfung über den Antrieb (Unity rechnet sie implizit); neu setzen, wenn sie sich merklich ändert
            float c = (float)ThoraxModel.Damping(v);
            if (Mathf.Abs(c - _damper) > 0.02f * _damper + 1f)
            {
                var drive = _joint.zDrive;
                drive.positionDamper = c;
                _joint.zDrive = drive;
                _damper = c;
            }

            _maxwell_N = ThoraxModel.MaxwellStep(_maxwell_N, v, dt);
            double f = ThoraxModel.Secondary(d) + _maxwell_N;
            if (d <= 0 && f < 0) f = 0;   // Brustbein zieht die Wirbelsäule nicht nach vorn
            ExtraForce_N = f;
            if (f == 0) return;
            Vector3 force = (float)f * fwd;   // drückt das Brustbein nach vorn, den Thorax nach hinten
            if (!_sternum.isKinematic) _sternum.AddForce(force);
            if (!_thorax.isKinematic) _thorax.AddForceAtPosition(-force, _sternum.position);
        }
    }
}
