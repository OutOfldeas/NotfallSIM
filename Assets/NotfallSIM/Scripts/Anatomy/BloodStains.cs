using System;
using System.Collections.Generic;

namespace NotfallSIM.Anatomy
{
    /// <summary>Tropfspur: Ort, Richtung und Größe eines Flecks.</summary>
    public struct BloodStain
    {
        public double X, Y, Z;          // Auftreffpunkt (m)
        public double DirX, DirZ;       // Flugrichtung waagrecht (Einheitsvektor)
        public double Width_m, Length_m, Thickness_mm, Speed_m_s, Angle_deg;
        public int Spines;              // Zacken am Rand
        public bool OnFloor;
    }

    /// <summary>
    /// Flugbahn und Fleckgröße von Bluttropfen (ohne Unity, getestet).
    /// Flug: Schwerkraft und Luftwiderstand einer Kugel (a = k·v², k aus injury_visuals.json, abhängig vom Radius).
    /// Fleck auf glatter, dichter Fläche: größter Durchmesser nach Laan et al. 2014 (Phys. Rev. Applied 2:044018), gemessen auch mit Blut:
    /// W/D₀ = Re^(1/5)·√P·sin α / (1,24 + √P·(sin α)^(4/5)), P = We·Re^(−2/5), η = 4,8 mPa·s bei hoher Scherrate; W/L = sin α (Balthazard 1939).
    /// Zacken: nehmen mit Geschwindigkeit und Tropfengröße zu (Hulse-Smith 2005); Vorfaktor ist Darstellung.
    /// </summary>
    public static class BloodStains
    {
        public const double HighShearViscosity_Pa_s = 0.0048, SpreadA = 1.24, Gravity = 9.81;

        /// <summary>Breite des Flecks (m) für Tropfendurchmesser, Geschwindigkeit und Auftreffwinkel gegen die Fläche (Bogenmaß).</summary>
        public static double Width(double d0_m, double v_m_s, double angle, double density, double surfaceTension)
        {
            if (d0_m <= 0 || v_m_s <= 0) return d0_m;
            double re = density * d0_m * v_m_s / HighShearViscosity_Pa_s, we = density * d0_m * v_m_s * v_m_s / surfaceTension, p = Math.Sqrt(we * Math.Pow(re, -0.4)), s = Math.Max(0.02, Math.Sin(angle));
            return d0_m * Math.Pow(re, 0.2) * p * s / (SpreadA + p * Math.Pow(s, 0.8));
        }

        /// <summary>Zahl der Zacken: 0 bei langsamen Tropfen, höchstens 26 (√We mit Vorfaktor 0,55, Darstellung).</summary>
        public static int Spines(double d0_m, double v_m_s, double density, double surfaceTension)
        {
            double we = density * d0_m * v_m_s * v_m_s / surfaceTension; return we < 120 ? 0 : (int)Math.Min(26, 0.55 * Math.Sqrt(we));
        }

        /// <summary>
        /// Tropfen fliegen lassen, bis er auf der Trage (Rechteck |x| ≤ hx, |z| ≤ hz in Höhe <paramref name="top"/>) oder auf dem Boden (y = 0)
        /// auftrifft. null, wenn er unter der Trage landet (vom Rahmen verdeckt) oder länger als 3 s fliegt.
        /// </summary>
        public static BloodStain? Fly(double[] from, double[] v0, double radius_m, SpurtParams sp, BloodPoolParams bp, double top, double hx, double hz)
        {
            double x = from[0], y = from[1], z = from[2], vx = v0[0], vy = v0[1], vz = v0[2]; const double dt = 0.002;
            double k = sp == null || radius_m <= 0 ? 0 : 3 * sp.airDensity_kg_m3 * sp.dragCoefficient / (8 * bp.density_kg_m3 * radius_m);
            for (int i = 0; i < 1500; i++)
            {
                double v = Math.Sqrt(vx * vx + vy * vy + vz * vz); double px = x, py = y, pz = z;
                vx -= k * v * vx * dt; vy -= (Gravity + k * v * vy) * dt; vz -= k * v * vz * dt; x += vx * dt; y += vy * dt; z += vz * dt;
                bool bed = py >= top && y < top && Math.Abs(x) <= hx && Math.Abs(z) <= hz, floor = y <= 0;
                if (!bed && !floor) continue;
                if (floor && Math.Abs(x) < hx && Math.Abs(z) < hz) return null;
                double plane = bed ? top : 0, w = py - y > 1e-9 ? (py - plane) / (py - y) : 1, sp0 = Math.Sqrt(vx * vx + vy * vy + vz * vz), hor = Math.Sqrt(vx * vx + vz * vz), ang = Math.Atan2(-vy, Math.Max(1e-9, hor));
                double W = Width(2 * radius_m, sp0, ang, bp.density_kg_m3, bp.surfaceTension_N_m), L = Math.Min(W * 5, W / Math.Max(0.02, Math.Sin(ang)));
                return new BloodStain
                {
                    X = px + (x - px) * w, Y = plane, Z = pz + (z - pz) * w, DirX = hor > 1e-9 ? vx / hor : 1, DirZ = hor > 1e-9 ? vz / hor : 0, Width_m = W, Length_m = L, Speed_m_s = sp0, Angle_deg = ang * 180 / Math.PI,
                    Thickness_mm = 4.0 / 3 * Math.PI * radius_m * radius_m * radius_m / (Math.PI / 4 * W * L) * 1000, Spines = Spines(2 * radius_m, sp0 * Math.Sin(ang), bp.density_kg_m3, bp.surfaceTension_N_m), OnFloor = floor
                };
            }
            return null;
        }
    }
}
