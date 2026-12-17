using System;
using System.Collections.Generic;
using System.Linq;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Welche gewürfelten Verletzungen als Fehlstellung sichtbar werden: Segment, Ort der Bruchstelle (Anteil vom proximalen
    /// Gelenk), größter Achsenknick und die Segmente distal davon. Winkel: **Annahmen** (Darstellung), typische sichtbare
    /// Fehlstellungen geschlossener Schaftfrakturen.
    /// </summary>
    public static class FractureSpecs
    {
        public class Spec
        {
            public string InjuryId, Segment, Label; public float Fraction, Angle_deg; public string[] Distal;
            // Fehlstellung im Schockraum (Dislokation nach den vier Richtungen): ad axim (Varus +), ad longitudinem cum
            // contractione (Verkürzung), ad latus (Versatz medial/dorsal), ad peripheriam (Außenrotation +). Annahmen nach
            // typischen Röntgenbildern; Muskelzug: Adduktoren → Varus, Quadrizeps/Ischiokrurale → Verkürzung.
            public float Varus_deg, Shortening_m, ShiftMedial_m, ShiftPosterior_m, ExtRotation_deg;
            public Anatomy.FracturePattern Pattern;
            public string[] Bones;      // Knochen des Segments, die brechen (FMA-Namen)
            public bool Open;           // proximales Fragment durchspießt die Haut
        }

        public static readonly Spec[] All =
        {
            new Spec { InjuryId = "femur_schaft_rechts", Segment = "Oberschenkel rechts", Label = "Femurschaft rechts", Fraction = 0.5f, Angle_deg = 18, Distal = new[] { "Unterschenkel rechts", "Fuß rechts" },
                       Varus_deg = 12, Shortening_m = 0.03f, ShiftMedial_m = 0.02f, ShiftPosterior_m = 0.012f, ExtRotation_deg = 25, Pattern = Anatomy.FracturePattern.Transverse, Bones = new[] { "right femur" } },
            new Spec { InjuryId = "femur_schaft_links", Segment = "Oberschenkel links", Label = "Femurschaft links", Fraction = 0.5f, Angle_deg = 18, Distal = new[] { "Unterschenkel links", "Fuß links" },
                       Varus_deg = 12, Shortening_m = 0.03f, ShiftMedial_m = 0.02f, ShiftPosterior_m = 0.012f, ExtRotation_deg = 25, Pattern = Anatomy.FracturePattern.Transverse, Bones = new[] { "left femur" } },
            new Spec { InjuryId = "unterschenkelfraktur_rechts", Segment = "Unterschenkel rechts", Label = "Unterschenkel rechts", Fraction = 0.55f, Angle_deg = 22, Distal = new[] { "Fuß rechts" },
                       Varus_deg = 8, Shortening_m = 0.012f, ShiftMedial_m = -0.008f, ShiftPosterior_m = 0.01f, ExtRotation_deg = 15, Pattern = Anatomy.FracturePattern.Spiral, Bones = new[] { "right tibia", "right fibula" } },
            new Spec { InjuryId = "unterschenkelfraktur_links", Segment = "Unterschenkel links", Label = "Unterschenkel links", Fraction = 0.55f, Angle_deg = 22, Distal = new[] { "Fuß links" },
                       Varus_deg = 8, Shortening_m = 0.012f, ShiftMedial_m = -0.008f, ShiftPosterior_m = 0.01f, ExtRotation_deg = 15, Pattern = Anatomy.FracturePattern.Spiral, Bones = new[] { "left tibia", "left fibula" } },
            // offen: distales Fragment nach dorsolateral, das proximale Tibiaende (Schienbeinkante liegt direkt unter der Haut) spießt vorn medial durch
            new Spec { InjuryId = "unterschenkel_offen_rechts", Segment = "Unterschenkel rechts", Label = "Unterschenkel rechts (offen)", Fraction = 0.55f, Angle_deg = 28, Distal = new[] { "Fuß rechts" },
                       Varus_deg = -10, Shortening_m = 0.025f, ShiftMedial_m = -0.025f, ShiftPosterior_m = 0.03f, ExtRotation_deg = 20, Pattern = Anatomy.FracturePattern.Oblique, Bones = new[] { "right tibia", "right fibula" }, Open = true },
        };

        /// <summary>Proximal zuerst (Oberschenkel vor Unterschenkel), damit sich Brüche am selben Bein addieren.</summary>
        public static List<Spec> For(IEnumerable<string> injuryIds)
        {
            var ids = new HashSet<string>(injuryIds ?? new string[0]);
            return All.Where(s => ids.Contains(s.InjuryId)).GroupBy(s => s.Segment).Select(g => g.OrderByDescending(s => s.Angle_deg).First())
                      .OrderBy(s => s.Segment.StartsWith("Oberschenkel") ? 0 : 1).ToList();
        }

        /// <summary>Anteil der Haut, die am distalen Fragment hängt: weicher Übergang ±3 cm um die Bruchstelle.</summary>
        public static float DistalShare(float alongFromBreak_m, float halfWidth_m = 0.03f)
        {
            float u = Math.Max(0, Math.Min(1, (alongFromBreak_m + halfWidth_m) / (2 * halfWidth_m)));
            return u * u * (3 - 2 * u);
        }

        /// <summary>Anteil von Verkürzung und Rotation: 0 beim Bruch, 1 nach 0,5 s (Muskelzug; Darstellungsannahme).</summary>
        public static float Displacement(float t, float breakTime)
        {
            float u = Math.Max(0, Math.Min(1, (t - breakTime) / 0.5f));
            return u * u * (3 - 2 * u);
        }

        /// <summary>Knick wächst in 15 ms auf den vollen Winkel (Bruch und Verschiebung der Fragmente).</summary>
        public static float AngleAt(float t, float breakTime, float angle_deg)
        {
            float u = Math.Max(0, Math.Min(1, (t - breakTime) / 0.015f));
            return angle_deg * u * u * (3 - 2 * u);
        }
    }
}
