using System;
using System.Collections.Generic;
using System.Linq;

namespace NotfallSIM.Anatomy
{
    // ---------- Datenmodell (anatomy/body_shapes.json, erzeugt von tools/anatomy/body_shapes.py aus MakeHuman, CC0) ----------

    [Serializable]
    public class BodyShapeSegment
    {
        public string name;
        public float axial;        // Länge gegenüber dem jungen Mann (gleiche Körpergröße)
        public float[] profile;    // Radius-Verhältnis je Station × Sektor (stations · sectors)
    }

    [Serializable]
    public class BodyShapeVariant
    {
        public string id;
        public bool male;
        public int age;
        public float statureMakeHuman_m, hipWidth, shoulderWidth;
        public BodyShapeSegment[] segments;
    }

    [Serializable]
    public class BodyShapesFile
    {
        public string format, reference, source, note;
        public int version, stations, sectors;
        public BodyShapeVariant[] variants;
    }

    /// <summary>
    /// Körperform nach Geschlecht und Alter (ohne Unity, getestet): verformt das Anatomiemodell (BodyParts3D, ein
    /// erwachsener Mann) mit den Proportionen und Konturen aus MakeHuman. Je Segment wird die Länge skaliert und der
    /// Abstand von der Segmentachse je Station und Sektor angepasst. Der Gesamtumfang einer Station (Median der Sektoren)
    /// wirkt auf alles im Segment (Knochen, Organe wachsen mit), die Abweichung davon (Brust, Hüfte, Gesäß) nur auf die
    /// äußere Schicht nahe der Haut. Die Körpergröße bleibt Sache der Skalierung beim Aufbau.
    /// </summary>
    public static class BodyShape
    {
        /// <summary>Variante für Alter und Geschlecht: linear zwischen den MakeHuman-Altersstufen (1, 11, 25, 90 Jahre).</summary>
        public static BodyShapeVariant Blend(BodyShapesFile f, double age, bool male)
        {
            var vs = f.variants.Where(v => v.male == male).OrderBy(v => v.age).ToArray();
            if (vs.Length == 0) return null;
            if (age <= vs[0].age) return vs[0];
            if (age >= vs[vs.Length - 1].age) return vs[vs.Length - 1];
            int i = 1;
            while (vs[i].age < age) i++;
            var a = vs[i - 1]; var b = vs[i];
            float t = (float)((age - a.age) / (b.age - a.age));
            var r = new BodyShapeVariant
            {
                id = $"{(male ? "male" : "female")}-{age:0}", male = male, age = (int)Math.Round(age),
                hipWidth = Lerp(a.hipWidth, b.hipWidth, t), shoulderWidth = Lerp(a.shoulderWidth, b.shoulderWidth, t),
                segments = new BodyShapeSegment[a.segments.Length]
            };
            for (int s = 0; s < a.segments.Length; s++)
            {
                var sa = a.segments[s]; var sb = b.segments.First(x => x.name == sa.name);
                r.segments[s] = new BodyShapeSegment
                {
                    name = sa.name, axial = Lerp(sa.axial, sb.axial, t),
                    profile = sa.profile.Select((x, k) => Lerp(x, sb.profile[k], t)).ToArray()
                };
            }
            return r;
        }

        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        // ---------------------------------------------------------------- Verformung

        class Seg
        {
            public string Name;
            public double[] J, E, Ax, Fwd, Side, J2;
            public double[] C = { 0, 0, 0 };   // Querversatz der Querschnittsmitte gegenüber der Gelenkachse (Haut, Mittel)   // Gelenk, Ende, Achse, Bezugsrichtungen; J2 = Gelenk nach der Verformung
            public double L, Axial = 1;
            public double[] Profile;      // Verhältnis (stations · sectors)
            public double[] Core;         // Median je Station
            public double[] R0;           // Radius der Haut im Ausgangsmodell (stations · sectors)
            // Kette verbundener Segmente (Rumpf: Becken–Abdomen–Thorax–Kopf; Arm; Bein): Profile über die Grenzen hinweg stetig
            public int Index;             // Stelle in der Kette
            public double[] CP, CC, CR;   // Profil, Kernverhältnis, Hautradius der ganzen Kette (aneinandergehängt)
            public int CN;                // Segmente in der Kette
        }

        /// <summary>
        /// Verformte Kopie des Anatomiemodells (Netze, Gelenke, Segmente, Kollisionsformen, Modellhöhe).
        /// Segmente ohne Eintrag in der Variante bleiben unverändert.
        /// </summary>
        public static AnatomyData Apply(AnatomyData src, BodyShapesFile f, BodyShapeVariant v)
        {
            int S = f.stations, K = f.sectors;
            var h = src.Header;
            var segs = h.segments.Select(s => new Seg { Name = s.name, J = D(s.joint), E = D(s.end) }).ToArray();
            foreach (var g in segs)
            {
                Frame(g);
                var vs = v.segments.FirstOrDefault(x => x.name == g.Name);
                g.Profile = vs != null ? vs.profile.Select(x => (double)x).ToArray() : Enumerable.Repeat(1.0, S * K).ToArray();
                g.Axial = vs != null ? vs.axial : 1;
                g.Core = new double[S];
                for (int s = 0; s < S; s++)
                {
                    var row = new double[K];
                    Array.Copy(g.Profile, s * K, row, 0, K);
                    Array.Sort(row);
                    g.Core[s] = (row[K / 2 - 1] + row[K / 2]) / 2;
                }
            }
            SkinRadii(src, segs, S, K);
            BuildChains(h, segs, S, K);
            NewJoints(src, segs, v);

            var dst = new AnatomyData { Header = CloneHeader(h) };
            foreach (var m in src.Meshes)
            {
                var c = new AnatomyMeshData { Info = m.Info, Indices = m.Indices, Bones = m.Bones, Weight0 = m.Weight0, BlendShapes = m.BlendShapes,
                                              Positions = new float[m.Positions.Length] };
                int n = m.Positions.Length / 3;
                int fixedSeg = Math.Max(0, Math.Min(segs.Length - 1, m.Info.segment));
                for (int i = 0; i < n; i++)
                {
                    double[] p = { m.Positions[3 * i], m.Positions[3 * i + 1], m.Positions[3 * i + 2] }, q;
                    if (m.Bones != null && m.Weight0 != null)
                    {
                        int b0 = Math.Min(segs.Length - 1, m.Bones[2 * i]), b1 = Math.Min(segs.Length - 1, m.Bones[2 * i + 1]);
                        double w0 = m.Weight0[i] / 255.0;
                        var q0 = Morph(segs[b0], p, S, K);
                        q = w0 >= 0.999 || b0 == b1 ? q0 : Mix(q0, Morph(segs[b1], p, S, K), 1 - w0);
                    }
                    else q = Morph(segs[fixedSeg], p, S, K);
                    c.Positions[3 * i] = (float)q[0]; c.Positions[3 * i + 1] = (float)q[1]; c.Positions[3 * i + 2] = (float)q[2];
                }
                if (m.Info.layer == "skin") SmoothDisplacement(m.Positions, c.Positions, m.Indices, SkinSmoothIterations);
                dst.Meshes.Add(c);
            }

            // Kopf der Datei: Segmente, Kollisionsformen, benannte Gelenke, Höhe
            var hd = dst.Header;
            for (int i = 0; i < segs.Length; i++)
            {
                var g = segs[i]; var s = hd.segments[i];
                s.joint = F(g.J2);
                s.end = F(Add(g.J2, Mul(Sub(g.E, g.J), g.Axial)));
                double side = Mean(g, Math.PI / 2, Math.PI / 2), front = Mean(g, 0, Math.PI);
                if (s.boxCenter != null && s.boxCenter.Length == 3)
                {
                    var bc = Morph(g, Add(g.J, D(s.boxCenter)), S, K);
                    s.boxCenter = F(Sub(bc, g.J2));
                }
                if (s.boxSize != null && s.boxSize.Length == 3)
                    s.boxSize = new[] { (float)(s.boxSize[0] * side), (float)(s.boxSize[1] * g.Axial), (float)(s.boxSize[2] * front) };
                s.radius = (float)(s.radius * (side + front) / 2);
            }
            foreach (var j in hd.joints)
            {
                var seg = JointSegment(segs, j);
                if (seg != null) j.pos = F(Morph(seg, D(j.pos), S, K));
            }
            var skin = dst.Meshes.FirstOrDefault(x => x.Info.layer == "skin");
            if (skin != null)
            {
                float lo = float.MaxValue, hi = float.MinValue;
                for (int i = 1; i < skin.Positions.Length; i += 3) { lo = Math.Min(lo, skin.Positions[i]); hi = Math.Max(hi, skin.Positions[i]); }
                hd.floorY = lo; hd.modelHeight = hi - lo;
            }
            return dst;
        }

        /// <summary>Glättungsdurchgänge der Verschiebung auf der Haut (gegen Kanten an Schulter, Knie und Segmentgrenzen).</summary>
        public const int SkinSmoothIterations = 12;

        /// <summary>
        /// Verschiebung (neu − alt) über die Nachbarn im Netz glätten (je Durchgang halb eigener Wert, halb Mittel der Nachbarn).
        /// Die Haut ist je Ecke höchstens zwei Segmenten zugeordnet; wo die Gewichte hart wechseln, entstünden sonst Stufen.
        /// </summary>
        public static void SmoothDisplacement(float[] before, float[] after, int[] indices, int iterations)
        {
            int n = before.Length / 3;
            var deg = new int[n + 1];
            for (int t = 0; t < indices.Length; t += 3)
                for (int e = 0; e < 3; e++) { deg[indices[t + e]] += 2; }
            var start = new int[n + 1];
            for (int i = 0; i < n; i++) start[i + 1] = start[i] + deg[i];
            var fill = new int[n]; var nb = new int[start[n]];
            for (int t = 0; t < indices.Length; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = indices[t + e], b = indices[t + (e + 1) % 3], c = indices[t + (e + 2) % 3];
                    nb[start[a] + fill[a]++] = b; nb[start[a] + fill[a]++] = c;
                }
            var d = new double[n * 3]; var tmp = new double[n * 3];
            for (int i = 0; i < n * 3; i++) d[i] = after[i] - before[i];
            for (int it = 0; it < iterations; it++)
            {
                for (int i = 0; i < n; i++)
                {
                    int k0 = start[i], k1 = start[i + 1];
                    if (k1 == k0) { tmp[3 * i] = d[3 * i]; tmp[3 * i + 1] = d[3 * i + 1]; tmp[3 * i + 2] = d[3 * i + 2]; continue; }
                    double sx = 0, sy = 0, sz = 0;
                    for (int k = k0; k < k1; k++) { int j = nb[k]; sx += d[3 * j]; sy += d[3 * j + 1]; sz += d[3 * j + 2]; }
                    double inv = 1.0 / (k1 - k0);
                    tmp[3 * i] = 0.5 * d[3 * i] + 0.5 * sx * inv; tmp[3 * i + 1] = 0.5 * d[3 * i + 1] + 0.5 * sy * inv; tmp[3 * i + 2] = 0.5 * d[3 * i + 2] + 0.5 * sz * inv;
                }
                var sw = d; d = tmp; tmp = sw;
            }
            for (int i = 0; i < n * 3; i++) after[i] = (float)(before[i] + d[i]);
        }

        /// <summary>Punkt im Segment verformen (Gelenk verschoben, Länge skaliert, Abstand zur Achse nach Profil).</summary>
        static double[] Morph(Seg g, double[] p, int S, int K)
        {
            var d = Sub(p, g.J);
            double a = Dot(d, g.Ax);
            var r = Sub(Sub(d, Mul(g.Ax, a)), g.C);       // von der Mitte des Querschnitts aus
            double rr = Math.Sqrt(Dot(r, r));
            double t = a / g.L;
            double th = Math.Atan2(Dot(r, g.Side), Dot(r, g.Fwd));
            double u = Math.Max(0, Math.Min(g.CN, g.Index + t));   // Lage in der Kette (stetig an den Gelenken)
            int SC = S * g.CN;
            double rho = Sample(g.CP, u / g.CN, th, SC, K), core = SampleStation(g.CC, u / g.CN, SC);
            double r0 = Math.Max(1e-4, Sample(g.CR, u / g.CN, th, SC, K));
            double outer = Smooth(0.55, 0.95, rr / r0);
            double scale = core + (rho - core) * outer;
            return Add(Add(Add(g.J2, Mul(g.Ax, a * g.Axial)), Mul(g.C, core)), Mul(r, scale));
        }

        static double Smooth(double e0, double e1, double x) { double t = Math.Max(0, Math.Min(1, (x - e0) / (e1 - e0))); return t * t * (3 - 2 * t); }

        static double Sample(double[] grid, double t, double th, int S, int K)
        {
            double sf = Math.Max(0, Math.Min(S - 1, t * S - 0.5));
            int s0 = (int)Math.Floor(sf); int s1 = Math.Min(S - 1, s0 + 1); double ts = sf - s0;
            double kf = (th + Math.PI) / (2 * Math.PI) * K - 0.5;
            kf = ((kf % K) + K) % K;
            int k0 = (int)Math.Floor(kf) % K; int k1 = (k0 + 1) % K; double tk = kf - Math.Floor(kf);
            double a = grid[s0 * K + k0] * (1 - tk) + grid[s0 * K + k1] * tk;
            double b = grid[s1 * K + k0] * (1 - tk) + grid[s1 * K + k1] * tk;
            return a * (1 - ts) + b * ts;
        }

        static double SampleStation(double[] row, double t, int S)
        {
            double sf = Math.Max(0, Math.Min(S - 1, t * S - 0.5));
            int s0 = (int)Math.Floor(sf); int s1 = Math.Min(S - 1, s0 + 1); double ts = sf - s0;
            return row[s0] * (1 - ts) + row[s1] * ts;
        }

        /// <summary>Mittleres Verhältnis über die Stationen in zwei Richtungen (Winkel um die Achse, 0 = vorn).</summary>
        static double Mean(Seg g, double th1, double th2)
        {
            int S = g.Core.Length, K = g.Profile.Length / S;
            double sum = 0;
            for (int s = 0; s < S; s++)
            {
                double t = (s + 0.5) / S;
                sum += (Sample(g.Profile, t, th1, S, K) + Sample(g.Profile, t, th2 == th1 ? -th1 : th2, S, K)) / 2;
            }
            return sum / S;
        }

        static void Frame(Seg g)
        {
            var ax = Sub(g.E, g.J);
            g.L = Math.Max(1e-6, Math.Sqrt(Dot(ax, ax)));
            g.Ax = Mul(ax, 1 / g.L);
            var fwd = Sub(new[] { 0.0, 0.0, 1.0 }, Mul(g.Ax, g.Ax[2]));
            if (Dot(fwd, fwd) < 1e-12) fwd = Sub(new[] { 1.0, 0.0, 0.0 }, Mul(g.Ax, g.Ax[0]));
            g.Fwd = Mul(fwd, 1 / Math.Sqrt(Dot(fwd, fwd)));
            g.Side = Cross(g.Ax, g.Fwd);
        }

        /// <summary>Ketten bilden: ein Segment setzt die Kette seines Elternsegments fort, wenn es an dessen Ende sitzt.</summary>
        static void BuildChains(AnatomyHeader h, Seg[] segs, int S, int K)
        {
            var chainOf = new List<int>[segs.Length];
            for (int i = 0; i < segs.Length; i++)
            {
                int p = string.IsNullOrEmpty(h.segments[i].parent) ? -1 : Array.FindIndex(h.segments, x => x.name == h.segments[i].parent);
                if (p >= 0 && p < i && Dist(segs[i].J, segs[p].E) < 0.01) { chainOf[i] = chainOf[p]; chainOf[i].Add(i); }
                else chainOf[i] = new List<int> { i };
            }
            foreach (var chain in chainOf.Distinct())
            {
                int n = chain.Count;
                var cp = new double[n * S * K]; var cr = new double[n * S * K]; var cc = new double[n * S];
                for (int c = 0; c < n; c++)
                {
                    var g = segs[chain[c]];
                    Array.Copy(g.Profile, 0, cp, c * S * K, S * K);
                    Array.Copy(g.R0, 0, cr, c * S * K, S * K);
                    Array.Copy(g.Core, 0, cc, c * S, S);
                }
                cr = SmoothGrid(cr, n * S, K);
                for (int c = 0; c < n; c++) { var g = segs[chain[c]]; g.Index = c; g.CN = n; g.CP = cp; g.CR = cr; g.CC = cc; }
            }
        }

        /// <summary>3 × 3-Mittel (Stationen offen, Sektoren ringförmig) gegen Rauschen der Hautradien.</summary>
        static double[] SmoothGrid(double[] g, int rows, int K)
        {
            var o = new double[g.Length];
            for (int s = 0; s < rows; s++)
                for (int k = 0; k < K; k++)
                {
                    double sum = 0; int n = 0;
                    for (int ds = -1; ds <= 1; ds++)
                    {
                        int ss = s + ds; if (ss < 0 || ss >= rows) continue;
                        for (int dk = -1; dk <= 1; dk++) { sum += g[ss * K + ((k + dk) % K + K) % K]; n++; }
                    }
                    o[s * K + k] = sum / n;
                }
            return o;
        }

        /// <summary>Mittlerer Hautradius je Station × Sektor im Ausgangsmodell (Haut nach dem stärksten Segmentgewicht).</summary>
        static void SkinRadii(AnatomyData src, Seg[] segs, int S, int K)
        {
            var sum = segs.Select(_ => new double[S * K]).ToArray();
            var cnt = segs.Select(_ => new int[S * K]).ToArray();
            var skin = src.Meshes.FirstOrDefault(m => m.Info.layer == "skin");
            if (skin != null && skin.Bones != null)
            {
                int n = skin.Positions.Length / 3;
                // Querschnittsmitte je Segment (mittlerer Querversatz der Haut)
                var cs = segs.Select(_ => new double[3]).ToArray(); var cn = new int[segs.Length];
                for (int i = 0; i < n; i++)
                {
                    int b = skin.Weight0[i] >= 128 ? skin.Bones[2 * i] : skin.Bones[2 * i + 1];
                    if (b >= segs.Length) continue;
                    var g = segs[b];
                    var d = Sub(new double[] { skin.Positions[3 * i], skin.Positions[3 * i + 1], skin.Positions[3 * i + 2] }, g.J);
                    var r = Sub(d, Mul(g.Ax, Dot(d, g.Ax)));
                    cs[b] = Add(cs[b], r); cn[b]++;
                }
                for (int b = 0; b < segs.Length; b++) if (cn[b] > 0) segs[b].C = Mul(cs[b], 1.0 / cn[b]);
                for (int i = 0; i < n; i++)
                {
                    int b = skin.Weight0[i] >= 128 ? skin.Bones[2 * i] : skin.Bones[2 * i + 1];
                    if (b >= segs.Length) continue;
                    var g = segs[b];
                    var d = Sub(new double[] { skin.Positions[3 * i], skin.Positions[3 * i + 1], skin.Positions[3 * i + 2] }, g.J);
                    double a = Dot(d, g.Ax); var r = Sub(Sub(d, Mul(g.Ax, a)), g.C);
                    int si = Math.Max(0, Math.Min(S - 1, (int)Math.Floor(a / g.L * S)));
                    double th = Math.Atan2(Dot(r, g.Side), Dot(r, g.Fwd));
                    int ki = ((int)Math.Floor((th + Math.PI) / (2 * Math.PI) * K) % K + K) % K;
                    sum[b][si * K + ki] += Math.Sqrt(Dot(r, r)); cnt[b][si * K + ki]++;
                }
            }
            for (int b = 0; b < segs.Length; b++)
            {
                var r0 = new double[S * K];
                double all = 0; int allN = 0;
                for (int k = 0; k < S * K; k++) if (cnt[b][k] > 0) { all += sum[b][k]; allN += cnt[b][k]; }
                double fallback = allN > 0 ? all / allN : 0.1;
                for (int k = 0; k < S * K; k++) r0[k] = cnt[b][k] > 0 ? sum[b][k] / cnt[b][k] : fallback;
                segs[b].R0 = r0;
            }
        }

        /// <summary>Gelenke nach der Verformung: Rumpfkette von der Hüftmitte aus, Schultern und Hüften nach Breite, Gliedmaßen am Elternende.</summary>
        static void NewJoints(AnatomyData src, Seg[] segs, BodyShapeVariant v)
        {
            var byName = segs.ToDictionary(s => s.Name);
            var hdr = src.Header.segments;
            var done = new bool[segs.Length];
            for (int pass = 0; pass < segs.Length; pass++)
                for (int i = 0; i < segs.Length; i++)
                {
                    if (done[i]) continue;
                    var g = segs[i]; string parent = hdr[i].parent;
                    if (string.IsNullOrEmpty(parent)) { g.J2 = (double[])g.J.Clone(); done[i] = true; continue; }
                    int pi = Array.FindIndex(hdr, x => x.name == parent);
                    if (pi < 0 || !done[pi]) continue;
                    var pg = segs[pi];
                    var pEnd = pg.E; var pEnd2 = Add(pg.J2, Mul(Sub(pg.E, pg.J), pg.Axial));
                    if (Dist(g.J, pEnd) < 0.01) g.J2 = Add(pEnd2, Sub(g.J, pEnd));      // sitzt am Ende des Elternsegments
                    else
                    {
                        // seitlich am Rumpf: Schulter (am Thorax) bzw. Hüfte (am Becken), Breite nach Variante
                        bool shoulder = g.Name.StartsWith("Oberarm");
                        double w = shoulder ? v.shoulderWidth : v.hipWidth;
                        var basis = shoulder ? pEnd : pg.J; var basis2 = shoulder ? pEnd2 : pg.J2;
                        var rel = Sub(g.J, basis);
                        g.J2 = Add(basis2, new[] { rel[0] * w, rel[1] * (shoulder ? pg.Axial : 1), rel[2] });
                    }
                    done[i] = true;
                }
            foreach (var g in segs) if (g.J2 == null) g.J2 = (double[])g.J.Clone();
        }

        static Seg JointSegment(Seg[] segs, AnatomyJoint j)
        {
            string n = j.name;
            string side = n.EndsWith("rechts") ? "rechts" : n.EndsWith("links") ? "links" : null;
            string seg = null;
            if (side != null)
            {
                if (n.StartsWith("Hüfte")) seg = "Oberschenkel " + side;
                else if (n.StartsWith("Knie")) seg = "Unterschenkel " + side;
                else if (n.StartsWith("Sprunggelenk") || n.StartsWith("Ferse") || n.StartsWith("Zehe")) seg = "Unterschenkel " + side;
                else if (n.StartsWith("Schulter")) seg = "Oberarm " + side;
                else if (n.StartsWith("Ellbogen") || n.StartsWith("Handgelenk") || n.StartsWith("Fingerspitze")) seg = "Unterarm " + side;
            }
            else if (n == "Hüftmitte" || n == "L4/L5") seg = n == "Hüftmitte" ? "Becken" : "Abdomen";
            else if (n == "T12/L1") seg = "Thorax";
            else if (n == "C7/T1" || n == "Scheitel") seg = "Kopf";
            return seg == null ? null : segs.FirstOrDefault(s => s.Name == seg);
        }

        static AnatomyHeader CloneHeader(AnatomyHeader h) => new AnatomyHeader
        {
            format = h.format, version = h.version, modelHeight = h.modelHeight, floorY = h.floorY, attribution = h.attribution, meshes = h.meshes,
            joints = h.joints.Select(j => new AnatomyJoint { name = j.name, pos = (float[])j.pos.Clone() }).ToArray(),
            segments = h.segments.Select(s => new AnatomySegment
            {
                name = s.name, region = s.region, parent = s.parent, joint = (float[])s.joint.Clone(), end = (float[])s.end.Clone(),
                massMale = s.massMale, massFemale = s.massFemale, radius = s.radius, capsule = s.capsule,
                boxCenter = s.boxCenter != null ? (float[])s.boxCenter.Clone() : null, boxSize = s.boxSize != null ? (float[])s.boxSize.Clone() : null
            }).ToArray()
        };

        static double[] D(float[] a) => new double[] { a[0], a[1], a[2] };
        static float[] F(double[] a) => new[] { (float)a[0], (float)a[1], (float)a[2] };
        static double[] Add(double[] a, double[] b) => new[] { a[0] + b[0], a[1] + b[1], a[2] + b[2] };
        static double[] Sub(double[] a, double[] b) => new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };
        static double[] Mul(double[] a, double k) => new[] { a[0] * k, a[1] * k, a[2] * k };
        static double[] Mix(double[] a, double[] b, double t) => new[] { a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t };
        static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        static double Dist(double[] a, double[] b) { var d = Sub(a, b); return Math.Sqrt(Dot(d, d)); }
        static double[] Cross(double[] a, double[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
    }
}
