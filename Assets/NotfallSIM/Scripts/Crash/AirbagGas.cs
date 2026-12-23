using System;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Gassack des Airbags (ohne Unity, getestet): überall gleicher Druck, ideales Gas, Energiebilanz ohne Wärmeverlust. Der Gasgenerator
    /// liefert, das Gas entweicht durch zwei Öffnungen, der Insasse verdrängt Volumen, sobald er den Sack eindrückt. Kraft auf den
    /// Insassen = Überdruck × Auflagefläche.
    ///
    /// Fahrerairbag nach einem Mittelklassewagen (Bag B im Vergleich der NHTSA, Injury Biomechanics Workshop 2005, Beitrag 33-9): Stoff
    /// flach 660 mm Durchmesser, zwei Öffnungen mit 38 mm, 152 kPa im geschlossenen Prüfbehälter. Aufgeblasen nimmt der Stoffkreis die
    /// Form eines Folienballons an: Durchmesser 50 cm, Dicke 30 cm, 44 Liter.
    /// Annahmen: Prüfbehälter 60 Liter, ausströmendes Gas 500 K, Durchflusszahl 0,7, Gasgenerator liefert gleichmäßig bis 40 ms, Brust und
    /// Kopf liegen auf höchstens 0,13 m² an. Beifahrerairbag: 110 Liter, 400 kPa, Öffnungen 60 mm (Annahme, Größenordnung).
    /// </summary>
    public sealed class AirbagGas
    {
        public const double Ambient_Pa = 101325, FillTime_s = 0.025, MaxContact_m2 = 0.13;
        const double Gamma = 1.4, RT = 290 * 500, Discharge = 0.7;

        readonly double _v0, _radius, _half, _vent, _supply, _supplyTime;
        double _e, _v, _t;     // Druck × Volumen (J), Volumen (m³), Zeit seit der Zündung (s)

        public double Overpressure_Pa { get; private set; }
        public double PeakOverpressure_Pa { get; private set; }

        public AirbagGas(double volume_m3, double radius_m, double halfDepth_m, double vent_m2, double supply_J, double supplyTime_s)
        {
            _v0 = volume_m3; _radius = radius_m; _half = halfDepth_m; _vent = vent_m2; _supply = supply_J; _supplyTime = supplyTime_s;
            _v = 0.02 * _v0; _e = Ambient_Pa * _v;
        }

        public static AirbagGas Driver() => new AirbagGas(0.0438, 0.2517, 0.151, 2 * Math.PI * 0.019 * 0.019, 152e3 * 0.06, 0.040);
        public static AirbagGas Passenger() => new AirbagGas(0.110, 0.33, 0.21, 2 * Math.PI * 0.030 * 0.030, 400e3 * 0.06, 0.050);

        /// <summary>Auflagefläche (m²) bei der Eindrückung x (m): Querschnitt des Ellipsoids, höchstens die Fläche von Brust und Kopf.</summary>
        public double Contact_m2(double x)
        {
            if (x <= 0) return 0;
            double u = 1 - Math.Min(1, x / _half);
            return Math.Min(MaxContact_m2, Math.PI * _radius * _radius * (1 - u * u));
        }

        /// <summary>Verdrängtes Volumen (m³) bei der Eindrückung x: Fläche über den Weg summiert.</summary>
        public double Displaced_m3(double x)
        {
            if (x <= 0) return 0;
            double full = Math.PI * _radius * _radius, r = MaxContact_m2 / full;
            double xs = r < 1 ? _half * (1 - Math.Sqrt(1 - r)) : _half, y = Math.Min(x, xs);
            return full * (y * y / _half - y * y * y / (3 * _half * _half)) + Math.Max(0, x - xs) * MaxContact_m2;
        }

        /// <summary>Ein Zeitschritt; gibt die Kraft (N) zurück, mit der der Sack den Insassen zurückdrückt.</summary>
        public double Step(double dt, double compression_m)
        {
            if (dt <= 0) return Overpressure_Pa * Contact_m2(compression_m);
            _t += dt;
            double v = Math.Max(0.1 * _v0, _v0 * Math.Min(1, Math.Max(0.02, _t / FillTime_s)) - Displaced_m3(compression_m));
            _e -= (Gamma - 1) * (_e / _v) * (v - _v); _v = v;                       // Arbeit des Gases
            if (_t < _supplyTime) _e += _supply * dt / _supplyTime;                 // Zufluss: im geschlossenen Behälter ergäbe er Δp·V
            double p = _e / _v, over = Math.Max(0, p - Ambient_Pa);
            if (over > 0) _e -= Math.Min(over * _v, Gamma * Discharge * _vent * Math.Sqrt(2 * p * Math.Min(over, 0.9 * Ambient_Pa) * RT) * dt);
            Overpressure_Pa = over; PeakOverpressure_Pa = Math.Max(PeakOverpressure_Pa, over);
            return over * Contact_m2(compression_m);
        }
    }
}
