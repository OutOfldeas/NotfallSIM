using System;
using System.Collections.Generic;
using System.Linq;

namespace NotfallSIM.Crash
{
    // ---------- Datenmodell (joint_ranges.json) ----------

    [Serializable]
    public class JointRangeStiffness
    {
        public string label, kind, axis;      // axis: flex, abd, rot
        public int direction;                 // +1 nur Beugung/positiv, −1 nur Streckung/negativ, 0 beide Seiten gleich
        public double k1_Nm_deg, a1_deg, k2_Nm_deg, a2_deg;   // gemessene Steifigkeit an zwei Winkeln
        public string sourceId;
    }

    [Serializable]
    public class JointRangeEntry
    {
        public string name, kind;             // kind: kugel, scharnier, wirbelsaeule, ruhelage (wie Wirbelsäule, mit Seite)
        public string[] segments;
        public int flexionSense;              // Drehsinn der Beugung um die Querachse (rechte Hand), siehe joint_ranges.json
        public double flex_male, flex_female, ext_male, ext_female;
        public string flexSourceId, extSourceId;
        public double abd, add, rot;
        public string abdSourceId, rotSourceId, note;
        [System.Runtime.Serialization.OptionalField] public JointRangeStiffness[] passive;   // nur wo gemessen
        /// <summary>Gemessene Steifigkeit jenseits des Bewegungsumfangs je Richtung (Nm/rad), nur wo Daten vorliegen.</summary>
        [System.Runtime.Serialization.OptionalField] public JointRangeStops stops;
        /// <summary>Haltetonus des Gelenks innerhalb des Umfangs (Nm/rad) und seine Dämpfung (Nms/rad), nur wo abgestimmt (Hals:
        /// Prüfung des Hybrid III); 0 = Vorgabe im RagdollBuilder, Dämpfung 0,1 s × Steifigkeit.</summary>
        [System.Runtime.Serialization.OptionalField] public double tone, toneDamping;
    }

    /// <summary>Steifigkeit des Anschlags jenseits des Bewegungsumfangs (Nm/rad) je Richtung; 0 = Standard (Eigenfrequenz).</summary>
    [Serializable]
    public class JointRangeStops
    {
        public double flex, ext, abd, add;
        /// <summary>Drehung um die Längsachse (Nm/rad); 0 = folgt in Unity der Seitwärtsfeder.</summary>
        [System.Runtime.Serialization.OptionalField] public double rot;
        /// <summary>Seitwärts unter Axiallast (Nm/rad) bei loadedAxial_N; dazwischen linear, darüber gleich (0 = ohne Lastabhängigkeit).</summary>
        [System.Runtime.Serialization.OptionalField] public double abdLoaded;
        [System.Runtime.Serialization.OptionalField] public double addLoaded;
        [System.Runtime.Serialization.OptionalField] public double loadedAxial_N;
        /// <summary>Dämpfungsgrad des Anschlags; 0 = 0,5.</summary>
        [System.Runtime.Serialization.OptionalField] public double damping;
        public string sourceId, note;
    }

    /// <summary>Anschlagsteifigkeit je Seite und die beiden Werte, die Unity selbst bekommt (Beugeachse, seitwärts/Drehung).</summary>
    public struct JointStopSet
    {
        public double KFlex, KExt, KAbd, KAdd, KRot, KUnityX, KUnityYZ, Inertia, InertiaRot;
        public double KAbdLoaded, KAddLoaded, LoadedAxial_N;
        public bool Measured;
        /// <summary>Dämpfungsgrad D (0 = Vorgabe 0,5).</summary>
        public double Damping;
        double TwoD => 2 * (Damping > 0 ? Damping : 0.5);
        /// <summary>Dämpfung zur Steifigkeit k: c = 2·D·√(k·I).</summary>
        public double C(double k) => TwoD * Math.Sqrt(Math.Max(0, k * Inertia));
        /// <summary>Dämpfung um die Längsachse (eigenes Trägheitsmoment).</summary>
        public double CRot(double k) => TwoD * Math.Sqrt(Math.Max(0, k * (InertiaRot > 0 ? InertiaRot : Inertia)));
        /// <summary>Seitwärtssteifigkeit unter Axiallast (N, Druck): linear zwischen ohne Last und LoadedAxial_N, darüber gleich.</summary>
        public double KAbdAt(double axial_N) => Loaded(KAbd, KAbdLoaded, axial_N);
        public double KAddAt(double axial_N) => Loaded(KAdd, KAddLoaded, axial_N);
        double Loaded(double k0, double kL, double f) =>
            kL > 0 && LoadedAxial_N > 0 ? k0 + (kL - k0) * Math.Max(0, Math.Min(1, f / LoadedAxial_N)) : k0;
    }

    [Serializable]
    public class JointRangeGain { public string segment; public double gain_per_rad; }

    [Serializable]
    public class JointRangeMoment { public string segment; public double factor; }

    /// <summary>Exponentialterm nach Silder et al. 2007, ggf. über zwei Gelenke.</summary>
    [Serializable]
    public class JointRangeCoupled
    {
        public string label;
        public JointRangeGain[] gains;
        public double offsetGain_per_rad, offset_deg;
        public JointRangeMoment[] moments;
        public string sourceId;
    }

    [Serializable]
    public class JointRangeSource { public string id, citation, url; }

    [Serializable]
    public class JointRangeFile
    {
        public string version, note, stopNote, passiveNote, coupledNote;
        public double maxTerm_Nm;
        public JointRangeEntry[] joints;
        public JointRangeCoupled[] coupled;
        public JointRangeSource[] sources;
    }

    /// <summary>Anatomische Gelenkwinkel (Grad, Neutral-0) bzw. Momente (Nm) je Achse: Beugung, Abduktion/Seitneigung, Drehung.</summary>
    public struct JointAngles
    {
        public double Flex, Abd, Rot;
        public JointAngles(double flex, double abd, double rot) { Flex = flex; Abd = abd; Rot = rot; }
    }

    /// <summary>Grenzen für den ConfigurableJoint (Beträge in Grad, wie RagdollBuilder.Joint: lowX nach −, highX nach +).</summary>
    public struct UnityJointLimits { public double LowX, HighX, Y, Z; }

    /// <summary>
    /// Bewegungsumfang und passive Gelenkmomente (ohne Unity, getestet). Winkel des Ragdolls sind auf die Ausgangshaltung
    /// bezogen (Unity), die Literatur auf die Neutral-0-Stellung: dazwischen vermittelt die anatomische Stellung beim Anlegen.
    /// Vorzeichen: Unity zählt die X-Drehung entgegen der rechten Hand (JointStops), twist = −Drehung um die Beugeachse.
    /// </summary>
    public static class JointRange
    {
        public static JointRangeEntry Entry(JointRangeFile f, string segment) =>
            f?.joints?.FirstOrDefault(j => j.segments != null && j.segments.Contains(segment));

        /// <summary>+1 rechts, −1 links, sonst +1 (Rumpf, Hals, Kopf).</summary>
        public static int Side(string segment) => segment != null && segment.EndsWith("links") ? -1 : 1;

        public static double Flex(JointRangeEntry e, bool male) => male ? e.flex_male : e.flex_female;
        public static double Ext(JointRangeEntry e, bool male) => male ? e.ext_male : e.ext_female;

        /// <summary>Drehsinn der Beugung (rechte Hand um die Querachse); invert: Schalter „Knie umkehren“ im CrashRig.</summary>
        public static int Sense(JointRangeEntry e, bool invert = false) => (e.flexionSense >= 0 ? 1 : -1) * (invert ? -1 : 1);

        /// <summary>
        /// Grenzen gegenüber der Ausgangshaltung: Beugung bis flex − Beugung beim Anlegen, Streckung bis ext + Beugung beim Anlegen.
        /// Unity +X = gegen die rechte Hand: bei Drehsinn −1 (Hüfte, Schulter, Ellbogen) liegt die Beugung auf +X (highX),
        /// bei +1 (Knie, Wirbelsäule) auf −X (lowX) — wie in Unity für das sitzende Knie beobachtet. Die Seitwärts- und die
        /// Drehgrenze sind in Unity symmetrisch: die weitere Seite, die engere übernimmt der PassiveJointDriver.
        /// </summary>
        public static UnityJointLimits UnityLimits(JointRangeEntry e, bool male, JointAngles rest, bool invert = false)
        {
            double flexRoom = Math.Max(1, Flex(e, male) - rest.Flex), extRoom = Math.Max(1, Ext(e, male) + rest.Flex);
            var l = new UnityJointLimits();
            if (Sense(e, invert) < 0) { l.HighX = flexRoom; l.LowX = extRoom; }
            else { l.LowX = flexRoom; l.HighX = extRoom; }
            l.Y = Clamp(Math.Max(e.abd - rest.Abd, e.add + rest.Abd), 1, 175);
            l.Z = Clamp(e.rot + Math.Abs(rest.Rot), 1, 175);
            return l;
        }

        /// <summary>
        /// Anschlagsteifigkeit je Seite: gemessen (stops) oder Standard kDefault (aus der Eigenfrequenz). Unity kennt nur eine
        /// Feder je Achse — es bekommt die kleinere Steifigkeit der beiden Seiten, die steifere Seite ergänzt der
        /// PassiveJointDriver (ExtraStopMoment). Seitwärts und Drehung teilen sich in Unity eine Feder: die Drehung folgt der
        /// Seitwärtsachse, wenn diese gemessen ist (Annahme, keine Daten zur Drehung).
        /// </summary>
        public static JointStopSet StopSet(JointRangeEntry e, double kDefault, double inertia, double inertiaRot = 0)
        {
            var s = e?.stops;
            Func<double, double> k = v => v > 0 ? v : kDefault;
            var r = new JointStopSet
            {
                KFlex = k(s?.flex ?? 0), KExt = k(s?.ext ?? 0), KAbd = k(s?.abd ?? 0), KAdd = k(s?.add ?? 0), KRot = s?.rot ?? 0,
                KAbdLoaded = s?.abdLoaded ?? 0, KAddLoaded = s?.addLoaded ?? 0, LoadedAxial_N = s?.loadedAxial_N ?? 0,
                Inertia = inertia, InertiaRot = inertiaRot, Damping = s?.damping ?? 0,
                Measured = s != null && (s.flex > 0 || s.ext > 0 || s.abd > 0 || s.add > 0 || s.rot > 0)
            };
            r.KUnityX = Math.Min(r.KFlex, r.KExt);
            r.KUnityYZ = s != null && (s.abd > 0 || s.add > 0) ? Math.Min(r.KAbd, r.KAdd) : kDefault;
            // Drehung teilt sich in Unity die Feder mit der Seitwärtsachse: die weichste Seite geht an Unity, den Rest gibt der Treiber
            if (r.KRot > 0) r.KUnityYZ = Math.Min(r.KUnityYZ, r.KRot);
            return r;
        }

        /// <summary>
        /// Moment (Nm, in Richtung des Winkels — vom Moment abzuziehen), das der Treiber zusätzlich zum weichen Anschlag in Unity
        /// gibt: Seite mit Steifigkeit kSide ab der anatomischen Grenze (overAnat, Grad, mit Vorzeichen), abzüglich dessen, was
        /// Unity ab seiner Grenze schon gibt (overUnity). rate = Winkelgeschwindigkeit in Richtung des Winkels (rad/s).
        /// </summary>
        public static double ExtraStopMoment(double kSide, double kUnity, double cSide, double cUnity, double overAnat_deg, double overUnity_deg, double rate)
        {
            double m = (kSide * overAnat_deg - kUnity * overUnity_deg) * Math.PI / 180;
            if (overAnat_deg != 0) m += cSide * rate;
            if (overUnity_deg != 0) m -= cUnity * rate;
            return m;
        }

        /// <summary>Anatomische Stellung aus den Winkeln gegenüber der Ausgangshaltung (JointStops.Components).</summary>
        public static JointAngles Anatomical(JointRangeEntry e, JointAngles rest, double twist, double swingY, double swingZ, int side, bool invert = false) =>
            new JointAngles(rest.Flex - Sense(e, invert) * twist, rest.Abd + side * swingY, rest.Rot + swingZ);

        /// <summary>Größte Überschreitung des anatomischen Bewegungsumfangs (Grad, ≥ 0).</summary>
        public static double Exceedance(JointRangeEntry e, bool male, JointAngles a) =>
            Math.Max(0, Math.Max(Math.Max(a.Flex - Flex(e, male), -Ext(e, male) - a.Flex),
                                 Math.Max(Math.Max(a.Abd - e.abd, -e.add - a.Abd), Math.Abs(a.Rot) - e.rot)));

        // ---------- Stellung beim Anlegen aus der Geometrie ----------

        /// <summary>Scharnier (Knie, Ellbogen): Winkel zwischen Elternachse pa (zum Gelenk hin) und Kindachse ca (vom Gelenk weg),
        /// Vorzeichen über den Drehsinn um die Querachse right; 0 = gestreckt, positiv = gebeugt.</summary>
        public static JointAngles RestHinge(double[] pa, double[] ca, double[] right, int sense)
        {
            double ang = Deg(Math.Acos(Clamp(Dot(Unit(pa), Unit(ca)), -1, 1)));
            double s = Math.Sign(Dot(Cross(pa, ca), right));
            return new JointAngles(s == 0 ? 0 : ang * s * sense, 0, 0);
        }

        /// <summary>Kugelgelenk (Hüfte, Schulter): Kindachse ca gegenüber der Längsachse des Elternsegments (up, nach oben),
        /// Beugung = Projektion in die Sagittalebene (nach vorn = Beugung bei Drehsinn −1), Abduktion = Austritt aus ihr.</summary>
        public static JointAngles RestBall(double[] ca, double[] up, double[] forward, double[] right, int side, int sense)
        {
            var c = Unit(ca);
            double flex = -sense * Deg(Math.Atan2(Dot(c, forward), -Dot(c, up)));
            double abd = side * Deg(Math.Asin(Clamp(Dot(c, right), -1, 1)));
            return new JointAngles(flex, abd, 0);
        }

        /// <summary>Wirbelsäule, Hand, Fuß: Drehung gegenüber der Ruhelage des Modells (Neutral-0: aufrecht, Arme hängend, Fuß
        /// rechtwinklig), zerlegt wie JointStops.Components; side: Vorzeichen der Seitwärtsachse (Wirbelsäule +1).</summary>
        public static JointAngles RestSpine(double twist, double swingY, double swingZ, int sense, int side = 1) =>
            new JointAngles(-sense * twist, side * swingY, swingZ);

        /// <summary>Vorzeichen der Seitwärtsachse: Wirbelsäule +1, sonst die Seite (bzw. beim Handgelenk die radiale Richtung).</summary>
        public static int AbdSign(JointRangeEntry e, int side) => e.kind == "wirbelsaeule" ? 1 : side;

        // ---------- Passive Momente ----------

        /// <summary>Exponentialterm, oberhalb von max linear fortgesetzt (stetig in Wert und Steigung).</summary>
        public static double CappedExp(double arg, double max)
        {
            if (max <= 0) return Math.Exp(arg);
            double lm = Math.Log(max);
            return arg <= lm ? Math.Exp(arg) : max * (1 + arg - lm);
        }

        /// <summary>Rückstellmoment (Nm) aus gemessener Steifigkeit k(θ) = k0·e^(bθ) (Nm/°), integriert ab 0; jenseits des
        /// zweiten Messwinkels linear mit der dort gemessenen Steifigkeit. Vorzeichen: gegen die Auslenkung.</summary>
        public static double StiffnessMoment(JointRangeStiffness s, double theta_deg)
        {
            if (s.direction != 0 && s.direction * theta_deg <= 0) return 0;
            double t = Math.Abs(theta_deg);
            double b = Math.Log(s.k2_Nm_deg / s.k1_Nm_deg) / (s.a2_deg - s.a1_deg);
            double k0 = s.k1_Nm_deg * Math.Exp(-b * s.a1_deg);
            Func<double, double> m = x => k0 / b * (Math.Exp(b * x) - 1);
            double mag = t <= s.a2_deg ? m(t) : m(s.a2_deg) + s.k2_Nm_deg * (t - s.a2_deg);
            return -Math.Sign(theta_deg) * mag;
        }

        static double Deg(double r) => r * 180 / Math.PI;
        static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;
        static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        static double[] Cross(double[] a, double[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
        static double[] Unit(double[] v)
        {
            double n = Math.Sqrt(Dot(v, v));
            return n < 1e-12 ? new double[] { 0, -1, 0 } : new[] { v[0] / n, v[1] / n, v[2] / n };
        }
    }

    /// <summary>
    /// Passive Gelenkmomente eines Ragdolls, einmal für eine feste Liste von Gelenken (Kindsegmenten) gebunden — die Auswertung
    /// in jedem Physikschritt legt nichts an. Beugemomente positiv = beugend, Seitwärts positiv = abduzierend (Wirbelsäule:
    /// in Richtung des Drehvektors), Drehung in Richtung des Drehvektors.
    /// </summary>
    public class PassiveJointModel
    {
        class Coupled { public int[] Joint; public double[] Gain; public double Offset; public int[] MomentJoint; public double[] Factor; }
        class Stiff { public int Joint; public int Axis; public JointRangeStiffness S; }
        readonly List<Coupled> _coupled = new List<Coupled>();
        readonly List<Stiff> _stiff = new List<Stiff>();
        readonly double _max;
        public readonly int Count;

        public PassiveJointModel(JointRangeFile f, IList<string> segments)
        {
            Count = segments.Count;
            _max = f.maxTerm_Nm;
            Func<string, int> idx = s => segments.IndexOf(s);
            if (f.coupled != null)
                foreach (var t in f.coupled)
                    foreach (var side in new[] { " rechts", " links" })
                    {
                        // Segmente ohne Seitenangabe gelten für die Seite des Gelenks
                        Func<string, int> find = s => idx(s.EndsWith("rechts") || s.EndsWith("links") ? s : s + side);
                        var c = new Coupled
                        {
                            Joint = t.gains.Select(g => find(g.segment)).ToArray(),
                            Gain = t.gains.Select(g => g.gain_per_rad).ToArray(),
                            Offset = t.offsetGain_per_rad * t.offset_deg * Math.PI / 180,
                            MomentJoint = t.moments.Select(m => find(m.segment)).ToArray(),
                            Factor = t.moments.Select(m => m.factor).ToArray()
                        };
                        if (c.Joint.Any(i => i < 0) || c.MomentJoint.Any(i => i < 0)) continue;
                        _coupled.Add(c);
                        // Seitenunabhängiger Term (alle Segmente mit Seite) nur einmal
                        if (t.gains.All(g => g.segment.EndsWith("rechts") || g.segment.EndsWith("links"))) break;
                    }
            for (int i = 0; i < segments.Count; i++)
            {
                var e = JointRange.Entry(f, segments[i]);
                if (e?.passive == null) continue;
                foreach (var s in e.passive)
                    _stiff.Add(new Stiff { Joint = i, Axis = s.axis == "abd" ? 1 : s.axis == "rot" ? 2 : 0, S = s });
            }
        }

        /// <summary>Anzahl der gebundenen Terme (Test).</summary>
        public int Terms => _coupled.Count + _stiff.Count;

        /// <summary>Momente (Nm) für die anatomischen Winkel (Grad); Ausgaben werden überschrieben.</summary>
        public void Evaluate(JointAngles[] angles, JointAngles[] moments)
        {
            for (int i = 0; i < Count; i++) moments[i] = new JointAngles();
            foreach (var c in _coupled)
            {
                double arg = c.Offset;
                for (int k = 0; k < c.Joint.Length; k++) arg += c.Gain[k] * angles[c.Joint[k]].Flex * Math.PI / 180;
                double e = JointRange.CappedExp(arg, _max);
                for (int k = 0; k < c.MomentJoint.Length; k++) moments[c.MomentJoint[k]].Flex += c.Factor[k] * e;
            }
            foreach (var s in _stiff)
            {
                var a = angles[s.Joint];
                double th = s.Axis == 0 ? a.Flex : s.Axis == 1 ? a.Abd : a.Rot;
                double m = JointRange.StiffnessMoment(s.S, th);
                if (s.Axis == 0) moments[s.Joint].Flex += m; else if (s.Axis == 1) moments[s.Joint].Abd += m; else moments[s.Joint].Rot += m;
            }
        }
    }
}
