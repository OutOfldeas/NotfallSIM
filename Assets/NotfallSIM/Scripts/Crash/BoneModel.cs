using System;
using System.Linq;

namespace NotfallSIM.Crash
{
    // ---------- bone_model.json ----------
    /// <summary>Schaft eines Röhrenknochens: bricht am Ort <see cref="fraction"/> (Anteil vom proximalen Gelenk), wenn das Biegemoment die Toleranz erreicht.</summary>
    [Serializable]
    public class ShaftSpec
    {
        public string segment;                 // Anfang des Segmentnamens ("Oberschenkel")
        public double fraction, moment_Nm, cv, refHeight_m;
        public double breakAngle_deg, damping_Nms_rad;         // Knick beim Bruch (Biegung des ganzen Schafts, in einem Gelenk zusammengefasst)
        public double residual_Nm_rad, residualDamping_Nms_rad, freeAngle_deg, stop_Nm_rad;   // Weichteile nach dem Bruch
        public string sourceId, note;
        /// <summary>Toleranz (Nm) bei der Körpergröße: Widerstandsmoment ∝ Länge³.</summary>
        public double Tolerance_Nm(double height_m) => refHeight_m > 0 ? moment_Nm * Math.Pow(height_m / refHeight_m, 3) : moment_Nm;
        /// <summary>Biegesteifigkeit des Ersatzgelenks (Nm/rad): Toleranz ÷ Knick beim Bruch. EI/L wächst wie die Toleranz mit Länge³.</summary>
        public double Stiffness_Nm_rad(double height_m) => Tolerance_Nm(height_m) / (breakAngle_deg * Math.PI / 180);
    }

    /// <summary>Knochen, der längs gestaucht wird und bricht (Wirbel, Rückfuß), siehe <see cref="AxialColumn"/>.</summary>
    [Serializable]
    public class ColumnSpec
    {
        public string segment, label, metric;  // Kindsegment des Gelenks
        public int up;                         // +1: das Kind liegt über dem Gelenk (Wirbelsäule), −1 darunter (Fuß)
        public double stiffness_N_m, damping_Ns_m, strength_N, residual, softening_m, crush_m, after_N_m;
        public int levels;                     // so viele Knochen können nacheinander brechen (Wirbel)
        public string sourceId, note;
    }

    /// <summary>
    /// Muskeln, Fett und Haut als eigene Masse, die gedämpft federnd am Knochen hängt. Bei einem schnellen Stoß wird zuerst nur der Knochen
    /// gebremst, die Weichteile folgen verzögert.
    /// </summary>
    [Serializable]
    public class FleshSpec
    {
        public string segment;
        public double share, frequency_Hz, damping, limit_m;   // Anteil an der Segmentmasse, Eigenfrequenz am Knochen, Dämpfungsgrad, größter Weg
        public string sourceId, note;
        const double Edge = 0.95;    // ab hier linear weiter (Rechenschritt bleibt stabil)

        public double Stiffness_N_m(double mass_kg) => mass_kg * 4 * Math.PI * Math.PI * frequency_Hz * frequency_Hz;
        public double Damping_Ns_m(double mass_kg) => 2 * damping * mass_kg * 2 * Math.PI * frequency_Hz;

        /// <summary>Federkraft (N) beim Weg r (m): anfangs linear, zum größten Weg hin immer steifer (die Weichteile sind dann zusammengedrückt).</summary>
        public double Spring_N(double r_m, double mass_kg)
        {
            double k = Stiffness_N_m(mass_kg), s = Math.Abs(r_m) / limit_m;
            if (s <= Edge) return k * r_m / (1 - s * s);
            double q = 1 - Edge * Edge, tangent = k * (1 + Edge * Edge) / (q * q);
            return Math.Sign(r_m) * (k * Edge * limit_m / q + tangent * (s - Edge) * limit_m);
        }
    }

    [Serializable] public class BoneSource { public string id, citation, url; }

    [Serializable]
    public class BoneModelFile
    {
        public string version, note;
        public ShaftSpec[] shafts;
        public ColumnSpec[] columns;
        [System.Runtime.Serialization.OptionalField] public FleshSpec[] flesh;
        public BoneSource[] sources;
        public ShaftSpec Shaft(string segment) => shafts?.FirstOrDefault(s => segment != null && segment.StartsWith(s.segment + " "));
        public FleshSpec Flesh(string segment) => flesh?.FirstOrDefault(s => segment != null && segment.StartsWith(s.segment + " "));
        public ColumnSpec Column(string segment) => columns?.FirstOrDefault(s => segment == s.segment || segment != null && segment.StartsWith(s.segment + " "));
    }

    /// <summary>
    /// Kraft eines längs belasteten Knochens (Druck positiv): elastisch bis zur Bruchkraft, dann bleibende Stauchung. Die übertragbare Kraft
    /// fällt über <see cref="ColumnSpec.softening_m"/> auf den Rest und steigt erst wieder, wenn der Knochen zusammengedrückt ist; in der
    /// Wirbelsäule bricht dann der nächste Wirbel. Beim
    /// Entlasten kommt nur der elastische Weg zurück. Zug trägt wie Druck elastisch (Bänder), ohne Bruch.
    /// </summary>
    public sealed class AxialColumn
    {
        readonly ColumnSpec _s;
        readonly double _strength;
        double _offset;     // bleibende Stauchung seit <see cref="Rearm"/> (m)

        public AxialColumn(ColumnSpec s, double scale = 1) { _s = s; _strength = s.strength_N * scale; }

        /// <summary>Bleibende Stauchung über alle Einwirkungen (m) und größte Kraft (N).</summary>
        public double Crush_m { get; private set; }
        public double Peak_N { get; private set; }
        public double Force_N { get; private set; }
        /// <summary>Gebrochen: mehr als 0,5 mm bleibend gestaucht.</summary>
        public bool Broken => Crush_m > 0.0005;

        /// <summary>Kraft, die der Knochen nach der bleibenden Stauchung s noch trägt.</summary>
        public double Limit_N(double crush_m)
        {
            double rest = _strength * _s.residual;
            if (crush_m <= 0) return _strength;
            // Ist ein Wirbel zusammengedrückt, steigt die Kraft wieder bis zur Bruchkraft des nächsten
            double per = _s.crush_m + (_strength - rest) / _s.after_N_m, end = Math.Max(1, _s.levels) * per;
            if (crush_m >= end) return _strength + _s.after_N_m * (crush_m - end);
            double s = crush_m % per;
            if (s < _s.softening_m) return _strength + (rest - _strength) * s / _s.softening_m;
            return rest + _s.after_N_m * Math.Max(0, s - _s.crush_m);
        }

        /// <summary>Neue Einwirkung: Das Gelenk steht wieder in seiner Bezugslage, der Knochen bleibt gebrochen.</summary>
        public void Rearm() { Rest(); Peak_N = 0; }
        /// <summary>Ende der Einwirkung: keine Kraft mehr, die Spitze bleibt ablesbar.</summary>
        public void Rest() { _offset = 0; Force_N = 0; }

        /// <summary>Kraft (N, Druck positiv) bei der Stauchung x (m) und der Geschwindigkeit v (m/s, stauchend positiv).</summary>
        public double Step(double x, double v)
        {
            double f = _s.stiffness_N_m * (x - _offset) + _s.damping_Ns_m * v, limit = Limit_N(Crush_m);
            if (f > limit)
            {
                // Fließen: so weit bleibend stauchen, dass die Feder gerade noch die Grenze trägt
                double flow = x - _offset - limit / _s.stiffness_N_m;
                if (flow > 0) { _offset += flow; Crush_m += flow; }
                f = limit;
            }
            Force_N = f; Peak_N = Math.Max(Peak_N, f);
            return f;
        }
    }

    /// <summary>Biegemoment eines Schafts gegen seine Toleranz.</summary>
    public sealed class ShaftLoad
    {
        public readonly double Tolerance_Nm;
        public double Moment_Nm { get; private set; }
        public double Peak_Nm { get; private set; }
        public bool Broken { get; private set; }

        public ShaftLoad(double tolerance_Nm) { Tolerance_Nm = tolerance_Nm; }

        /// <summary>true in dem Schritt, in dem der Knochen bricht.</summary>
        public bool Step(double moment_Nm)
        {
            if (Broken) return false;
            Moment_Nm = moment_Nm;
            Peak_Nm = Math.Max(Peak_Nm, Moment_Nm);
            return Broken = Moment_Nm >= Tolerance_Nm;
        }

        /// <summary>Neue Einwirkung: ein heiler Knochen beginnt unbelastet.</summary>
        public void Rearm() { if (!Broken) { Moment_Nm = 0; Peak_Nm = 0; } }

        /// <summary>Anteil der Knochen, die bei der Spitze brechen: 1 nach dem Bruch, sonst normalverteilt um die Toleranz.</summary>
        public double Probability(double cv) => Broken ? 1 : Peak_Nm <= 0 ? 0 : Biomechanics.NormalCdf((Peak_Nm / Tolerance_Nm - 1) / cv);
    }

    /// <summary>
    /// Teilt ein Segment (Masse, Schwerpunkt und Trägheit nach de Leva) an der Bruchstelle in zwei Teile, die zusammen dieselbe Masse,
    /// denselben Schwerpunkt und dieselbe Trägheit haben.
    /// </summary>
    public struct ShaftSplit
    {
        public double Mass1, Mass2, At1, At2;             // Massen und Schwerpunkte (m ab dem proximalen Gelenk)
        public double Across1, Across2, Along1, Along2;   // Trägheit quer und längs (kg·m²) um den eigenen Schwerpunkt

        public static ShaftSplit Of(double mass, double length_m, double com_m, double across, double along, double fraction)
        {
            var r = new ShaftSplit { At1 = fraction * length_m / 2, At2 = (1 + fraction) * length_m / 2 };
            double share = Math.Max(0.15, Math.Min(0.7, (com_m - r.At1) / (r.At2 - r.At1)));
            r.Mass2 = mass * share; r.Mass1 = mass - r.Mass2;
            // Schwerpunkt genau halten: beide Teile gemeinsam verschieben (nur nötig, wenn der Anteil begrenzt wurde)
            double shift = com_m - (r.Mass1 * r.At1 + r.Mass2 * r.At2) / mass;
            r.At1 += shift; r.At2 += shift;
            double own = across - r.Mass1 * (r.At1 - com_m) * (r.At1 - com_m) - r.Mass2 * (r.At2 - com_m) * (r.At2 - com_m);
            own = Math.Max(own, 0.02 * across);
            // Rest nach Masse × Länge² verteilen (Stäbe verschiedener Länge)
            double l1 = fraction * length_m, l2 = (1 - fraction) * length_m, w1 = r.Mass1 * l1 * l1, w2 = r.Mass2 * l2 * l2;
            r.Across1 = own * w1 / (w1 + w2); r.Across2 = own - r.Across1;
            r.Along1 = along * r.Mass1 / mass; r.Along2 = along - r.Along1;
            return r;
        }
    }
}
