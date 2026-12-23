using System;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Gelenkwinkel des Ragdolls gegenüber der Ruhelage und Überschreiten der weichen Anschläge (ohne Unity, getestet).
    /// Die Anschläge bremsen nur (<see cref="RagdollBuilder"/>); wie weit sie überschritten werden, wertet
    /// <c>injury_risk.json</c> als Bandverletzung bzw. Luxation aus (Knie: Biegung, Überstreckung; Schulter: Überdehnung).
    /// Gelenkrahmen wie beim ConfigurableJoint: X = Beugeachse (axis), Y = zweite Achse (secondaryAxis), Z = X × Y.
    /// </summary>
    public static class JointStops
    {
        /// <summary>Drehvektor (Grad) einer Einheitsquaternion: Achse × Winkel, Winkel in (−180°, 180°].</summary>
        public static void RotationVector(double qx, double qy, double qz, double qw, out double rx, out double ry, out double rz)
        {
            if (qw < 0) { qx = -qx; qy = -qy; qz = -qz; qw = -qw; }   // kürzerer Weg
            double s = Math.Sqrt(qx * qx + qy * qy + qz * qz);
            if (s < 1e-9) { rx = ry = rz = 0; return; }
            double angle = 2 * Math.Atan2(s, qw) * 180 / Math.PI;
            rx = qx / s * angle; ry = qy / s * angle; rz = qz / s * angle;
        }

        /// <summary>Drehvektor zerlegt in Beugung (um axis), Drehung um secondaryAxis und um die dritte Achse (Grad).</summary>
        public static void Components(double rx, double ry, double rz, double[] axis, double[] secondary,
                                      out double twist, out double swingY, out double swingZ)
        {
            double[] a, b, c; Frame(axis, secondary, out a, out b, out c);
            // Vorzeichen wie die Grenzen des ConfigurableJoint: Unity misst die Beugung entgegen dem Drehvektor (in Unity gesehen:
            // sitzender Fahrer −108° nach dieser Rechnung, innerhalb der Grenze +140°; stehendes Knie −5…+3°)
            twist = -(rx * a[0] + ry * a[1] + rz * a[2]);
            swingY = rx * b[0] + ry * b[1] + rz * b[2];
            swingZ = rx * c[0] + ry * c[1] + rz * c[2];
        }

        /// <summary>Winkel (Grad) um ganze Umdrehungen versetzt, sodass er dem letzten am nächsten liegt.</summary>
        public static double Unwrap(double angle, double last) => angle + 360 * Math.Round((last - angle) / 360);

        /// <summary>Gelenkrahmen: axis, dazu senkrecht secondaryAxis (wie Unity), dann die dritte Achse.</summary>
        static void Frame(double[] axis, double[] secondary, out double[] a, out double[] b, out double[] c)
        {
            a = Unit(axis);
            double d = secondary[0] * a[0] + secondary[1] * a[1] + secondary[2] * a[2];
            b = Unit(new[] { secondary[0] - d * a[0], secondary[1] - d * a[1], secondary[2] - d * a[2] });
            c = new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
        }

        /// <summary>
        /// Zerlegung wie der Anschlag in PhysX (D6-Gelenk, Unity legt das Kind als ersten Körper an): Drehung um axis (Beugung) und Kippen der
        /// Achse um die beiden anderen, Vorzeichen wie <see cref="Components"/>. Für Kugelgelenke: Der Drehvektor springt auf die andere Seite,
        /// sobald Beugung und Drehung zusammen 180° überschreiten. Ein gehobener Arm galt dadurch als 90° überdehnt, und der einseitige
        /// Anschlag schlug mit falschem Moment zu.
        /// </summary>
        public static void SwingTwist(double qx, double qy, double qz, double qw, double[] axis, double[] secondary,
                                      out double twist, out double swingY, out double swingZ)
        {
            double[] a, b, c; Frame(axis, secondary, out a, out b, out c);
            if (qw < 0) { qx = -qx; qy = -qy; qz = -qz; qw = -qw; }
            double x = qx * a[0] + qy * a[1] + qz * a[2], y = qx * b[0] + qy * b[1] + qz * b[2], z = qx * c[0] + qy * c[1] + qz * c[2];
            double n = Math.Sqrt(x * x + qw * qw);
            const double deg = 180 / Math.PI;
            if (n < 1e-9) { twist = 0; swingY = 4 * Math.Atan2(y, 1) * deg; swingZ = 4 * Math.Atan2(z, 1) * deg; return; }   // um 180° gekippt
            twist = -2 * Math.Atan2(x, qw) * deg;
            swingY = 4 * Math.Atan2((y * qw + z * x) / n, 1 + n) * deg;
            swingZ = 4 * Math.Atan2((z * qw - x * y) / n, 1 + n) * deg;
        }

        /// <summary>Größte Überschreitung eines Anschlags (Grad, ≥ 0). low/high: Beugung nach −/+ (Beträge).</summary>
        public static double Exceedance(double twist, double swingY, double swingZ, double low, double high, double limY, double limZ) =>
            Math.Max(0, Math.Max(Math.Max(twist - high, -low - twist), Math.Max(Math.Abs(swingY) - limY, Math.Abs(swingZ) - limZ)));

        /// <summary>Überstreckung über die gestreckte Stellung hinaus (Grad, ≥ 0). twist: Beugung seit dem Anlegen des Gelenks,
        /// extensionSign: Richtung der Streckung (−1/+1), flexAtRest: Beugung beim Anlegen (sitzend ≈ 90°, stehend 0).</summary>
        public static double Hyperextension(double twist, int extensionSign, double flexAtRest) =>
            Math.Max(0, extensionSign * twist - flexAtRest);

        static double[] Unit(double[] v)
        {
            double n = Math.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]);
            return n < 1e-12 ? new double[] { 1, 0, 0 } : new[] { v[0] / n, v[1] / n, v[2] / n };
        }
    }
}
