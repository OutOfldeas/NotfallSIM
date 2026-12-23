using System;

namespace NotfallSIM.Crash
{
    // Schwerpunkt und Trägheit der Ragdoll-Segmente nach de Leva (1996) aus segment_inertia.json (erzeugt von
    // tools/anatomy/segment_inertia.py). Ohne Unity-Abhängigkeit (wird außerhalb getestet); angewendet in RagdollBuilder.

    [Serializable]
    public class SegmentInertiaSex
    {
        public float[] com;                                                  // Modellkoordinaten (Meter, Ruhelage)
        public float radiusTransverse, radiusLongitudinal, radiusSagittal;   // Modellmeter
    }

    [Serializable]
    public class SegmentInertiaEntry
    {
        public string segment, deLeva, endpoints;
        public SegmentInertiaSex male, female;
        public float[] axisLongitudinal, axisTransverse;                    // Modellkoordinaten, Einheitsvektoren
    }

    [Serializable]
    public class SegmentInertiaSource { public string id, citation, url, note; }

    [Serializable]
    public class SegmentInertiaFile
    {
        public string version, note;
        public float modelHeight;
        public SegmentInertiaSource source;
        public SegmentInertiaEntry[] segments;

        public SegmentInertiaEntry Get(string segment)
        {
            if (segments == null) return null;
            foreach (var e in segments) if (e.segment == segment) return e;
            return null;
        }
    }

    public static class SegmentInertia
    {
        /// <summary>Hauptträgheitsmomente (kg·m²) um transversale, longitudinale und sagittale Achse durch den Schwerpunkt:
        /// I = m·(r·Skala)², Skala = Körpergröße/Modellhöhe.</summary>
        public static double[] Principal(SegmentInertiaEntry e, bool male, double mass_kg, double scale)
        {
            var s = male ? e.male : e.female;
            Func<double, double> I = r => mass_kg * (r * scale) * (r * scale);
            return new[] { I(s.radiusTransverse), I(s.radiusLongitudinal), I(s.radiusSagittal) };
        }

        /// <summary>Sagittale Achse = transversal × longitudinal (rechtshändig; bei senkrechter Längsachse „vorn“).</summary>
        public static double[] SagittalAxis(SegmentInertiaEntry e)
        {
            var t = e.axisTransverse; var l = e.axisLongitudinal;
            return new double[] { t[1] * l[2] - t[2] * l[1], t[2] * l[0] - t[0] * l[2], t[0] * l[1] - t[1] * l[0] };
        }

        /// <summary>Trägheitsmoment um eine beliebige Achse durch den Schwerpunkt (Einheitsvektor in Modellkoordinaten).</summary>
        public static double AboutAxis(SegmentInertiaEntry e, bool male, double mass_kg, double scale, double[] axis)
        {
            var p = Principal(e, male, mass_kg, scale);
            var s = SagittalAxis(e);
            double ct = Dot(axis, e.axisTransverse), cl = Dot(axis, e.axisLongitudinal), cs = Dot(axis, s);
            return p[0] * ct * ct + p[1] * cl * cl + p[2] * cs * cs;
        }

        static double Dot(double[] a, float[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
    }
}
