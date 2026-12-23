using System;
using System.Collections.Generic;
using System.Linq;

namespace NotfallSIM.Anatomy
{
    /// <summary>Ein Schnitt durch die Haut (Modellkoordinaten der Ruhelage).</summary>
    public class SkinCutSpec
    {
        public float[] Start, End;        // Schnittlinie auf der Haut
        public float[] Inside;           // Punkt unter der Haut (gibt die Richtung nach innen), darf null sein
        public double Depth_m;           // Schnitttiefe unter der Hautoberfläche (Mitte der Wunde)
        /// <summary>Halbe Öffnung der Wunde in der Mitte (m). Negativ = aus der Länge (<see cref="SkinCut.DefaultGape"/>).</summary>
        public double HalfGape_m = -1;
        /// <summary>Knochen wird mit durchtrennt (z. B. Sternum bei der Clamshell-Thorakotomie); sonst hält die Klinge am Knochen.</summary>
        public bool ThroughBone;
        /// <summary>Schnitt endet an der ersten Organstruktur (Bauch-/Brusthöhle eröffnet, Organe nicht verletzt), z. B. OP-Zugang.</summary>
        public bool StopAtOrgan;
        /// <summary>Eröffnete Körperhöhle: Die Wundwände bleiben auseinander, dahinter liegt eine Mulde dieser Tiefe (Bauch-/Brustfell), in der die Organe
        /// des Modells sichtbar werden. 0 = Wundgrund geschlossen.</summary>
        public double Cavity_m;
        /// <summary>Nur Haut dieser Segmente (Index wie Header.segments, nach dem stärkeren Gewicht) wird geschnitten; null = alle.</summary>
        public int[] Segments;
        /// <summary>Gezackter Rand (m): größte Abweichung von der Geraden. 0 = glatter Schnitt, stumpfe Gewalt ≈ 2 mm (Darstellung).</summary>
        public double Ragged_m;
        /// <summary>Gewebebrücken quer durch den Wundspalt (Nerven, Gefäße, Bindegewebe bleiben bei stumpfer Gewalt stehen).</summary>
        public int Bridges;
        /// <summary>Haut vorher feiner vernetzen (Kantenlänge am Rand in Modelleinheiten), 0 = nicht (<see cref="SkinRefine"/>).</summary>
        public double Refine_m;
        public int Seed;

        public SkinCutSpec Copy() => (SkinCutSpec)MemberwiseClone();
    }

    /// <summary>Lage eines ausgeführten Schnitts (Modellkoordinaten): Linie A→B, Normale der Schnittebene M, Hautnormale N, Klingenrichtung.</summary>
    public class CutGeometry
    {
        public double[] A, B, U, M, N, Blade;
        public double Length, Depth;
        /// <summary>Tiefe des Wundgrunds entlang der Linie: Stützstellen t (0..1) und Tiefe.</summary>
        public double[] ProfileT, ProfileDepth;

        public double DepthAt(double t)
        {
            if (ProfileT == null || ProfileT.Length == 0) return Depth * Math.Sqrt(Math.Max(0, 1 - (2 * t - 1) * (2 * t - 1)));
            if (t <= ProfileT[0]) return ProfileDepth[0];
            for (int i = 1; i < ProfileT.Length; i++)
                if (t <= ProfileT[i])
                {
                    double w = (t - ProfileT[i - 1]) / Math.Max(1e-9, ProfileT[i] - ProfileT[i - 1]);
                    return ProfileDepth[i - 1] * (1 - w) + ProfileDepth[i] * w;
                }
            return ProfileDepth[ProfileDepth.Length - 1];
        }
    }

    /// <summary>Ergebnis: neues Hautnetz (Submesh 0 Haut, 1 Unterhose, 2 Wundwände) und Werte je Ecke für den Wundwand-Shader.</summary>
    public class SkinCutResult
    {
        public AnatomyMeshData Mesh;
        /// <summary>Je Ecke: Tiefe unter der Haut (m) für Wundwände, −1 für Haut.</summary>
        public float[] WallDepth;
        /// <summary>Je Ecke: Dicke von Haut und Unterhautfett an dieser Stelle (m), 0 für Haut.</summary>
        public float[] Subcutis;
        /// <summary>Je Ecke: Gewebeart (<see cref="TissueKind"/>) der Wundwand, −1 für Haut.</summary>
        public float[] Tissue;
        /// <summary>Je Ecke RGBA: Farbe der Struktur aus dem Anatomiemodell (für Organe), sonst 0.</summary>
        public float[] TissueColor;
        /// <summary>Größte Retraktion durchtrennter Muskulatur (m, je Seite).</summary>
        public double MaxRetraction_m;
        /// <summary>Je Ecke: Ecke des Eingangsnetzes, von der sie stammt (für weitere Werte je Ecke, z. B. Blendshapes).</summary>
        public int[] Source;
        public CutGeometry Geometry;
        /// <summary>
        /// Je Ecke (xyz): Verschiebung, die die Wunde schließt — Ränder zurück in die Ruhelage, Wundwände auf den Rand (für den
        /// Blendshape „Wundverschluss“: Kompression, Naht). Frühere Schnitte sind enthalten.
        /// </summary>
        public float[] Closed;
        public int CutVertices, WallTriangles;
        public double Length_m;
        /// <summary>Wundwände im neuen Netz: erste Ecke, Spalten je Seite, Zeilen je Spalte; Seite + zuerst, dann Seite −.
        /// Anteil der Tiefe je Zeile in <see cref="WallRow"/>.</summary>
        public int WallStart, WallColumns, WallRowCount;
        public double[] WallRow;
    }

    /// <summary>
    /// Öffnet das Hautnetz entlang eines Schnitts: Dreiecke werden an der Schnittebene (durch die Schnittlinie und die
    /// Hautnormale) geteilt, die Ecken auf der Linie verdoppelt (außer an den Wundwinkeln), die Ränder klaffen mit elliptischem
    /// Profil auseinander, und zwischen Rand und Wundgrund entstehen Wundwände (V-förmig, Grund auf der Schnittlinie in der
    /// Schnitttiefe). Je Ecke der Wundwand: Tiefe unter der Haut und örtliche Dicke von Haut und Fett (Abstand zum ersten
    /// Muskel/Knochen nach innen im Anatomiemodell), damit der Shader Lederhaut, Fett, Faszie und Muskel zeichnet.
    /// Gewichte und Blendshapes der neuen Ecken werden übernommen bzw. interpoliert. Ohne Unity, getestet.
    /// Annahme: Öffnung in der Mitte 15 % der Länge, höchstens 1,2 cm je Seite (ohne Richtung der Langer-Linien).
    /// </summary>
    public static class SkinCut
    {
        public const int WallRows = 5;
        /// <summary>Zeilen der Wundwand höchstens (je ~3 mm Tiefe eine Zeile, damit Schichtgrenzen sichtbar bleiben).</summary>
        public const int MaxWallRows = 30;
        /// <summary>
        /// Retraktion durchtrennter Muskelfasern: Anteil der Faszikellänge, um den sich jeder Stumpf zurückzieht.
        /// Annahme (5 %): entspannte Muskeln liegen in Neutralstellung nahe ihrer Ruhelänge, teils sogar schlaff
        /// (herbert2011), daher nur wenige Prozent; Muskeltonus und Gelenkstellung sind nicht berücksichtigt.
        /// </summary>
        public const double MuscleRetractStrain = 0.05;
        public const double MaxRetract_m = 0.015;
        const double Reach_m = 0.04;      // nur Haut so nah an der Schnittlinie wird geschnitten bzw. verschoben

        public static double DefaultGape(double length_m) => Math.Min(0.012, 0.15 * length_m);

        struct V3
        {
            public double X, Y, Z;
            public V3(double x, double y, double z) { X = x; Y = y; Z = z; }
            public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
            public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
            public static V3 operator *(V3 a, double s) => new V3(a.X * s, a.Y * s, a.Z * s);
            public double Dot(V3 b) => X * b.X + Y * b.Y + Z * b.Z;
            public V3 Cross(V3 b) => new V3(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X);
            public double Len => Math.Sqrt(Dot(this));
            public V3 Norm { get { double l = Len; return l > 1e-12 ? this * (1 / l) : new V3(0, 0, 0); } }
        }

        static V3 P(float[] a, int i) => new V3(a[3 * i], a[3 * i + 1], a[3 * i + 2]);
        static V3 P(float[] a) => new V3(a[0], a[1], a[2]);

        static double Smooth(double e0, double e1, double x) { double t = Math.Max(0, Math.Min(1, (x - e0) / (e1 - e0))); return t * t * (3 - 2 * t); }
        static double Profile(double t) => t <= 0 || t >= 1 ? 0 : Math.Sqrt(1 - (2 * t - 1) * (2 * t - 1));

        /// <summary>Stetige Zufallsfolge −1..1 (für gezackte Ränder), Stützstellen bei ganzen Zahlen.</summary>
        static double Wob(double x, int seed)
        {
            int i = (int)Math.Floor(x); double f = x - i; f = f * f * (3 - 2 * f);
            Func<int, double> h = k => { uint v = (uint)(k * 374761393 + seed * 668265263); v = (v ^ (v >> 13)) * 1274126177u; return ((v ^ (v >> 16)) & 0xffffff) / 8388607.5 - 1; };
            return h(i) * (1 - f) + h(i + 1) * f;
        }

        static V3[] VertexNormals(float[] pos, int[] idx, int n)
        {
            var nn = new V3[n];
            for (int k = 0; k + 2 < idx.Length; k += 3)
            {
                int a = idx[k], b = idx[k + 1], c = idx[k + 2];
                var f = (P(pos, b) - P(pos, a)).Cross(P(pos, c) - P(pos, a));
                nn[a] += f; nn[b] += f; nn[c] += f;
            }
            for (int i = 0; i < n; i++) nn[i] = nn[i].Norm;
            return nn;
        }

        /// <param name="subcutis">Dicke von Haut und Fett an einem Hautpunkt (Punkt, Richtung nach innen) in m; null = 1 cm</param>
        /// <param name="prevDepth">Tiefenwerte des Eingangsnetzes (Wände früherer Schnitte), null = nur Haut</param>
        public static SkinCutResult Apply(AnatomyMeshData md, SkinCutSpec spec, Func<float[], float[], double> subcutis = null,
                                          float[] prevDepth = null, float[] prevSub = null,
                                          Func<float[], float[], TissueColumn> tissue = null, float[] prevKind = null, float[] prevColor = null,
                                          float[] prevClosed = null)
        {
            if (md == null || spec?.Start == null || spec.End == null) return null;
            int n0 = md.Positions.Length / 3;
            var pos = md.Positions;
            var idx = md.Indices;
            var normals = VertexNormals(pos, idx, n0);
            V3 A = P(spec.Start), B = P(spec.End);
            V3 d = B - A; double L = d.Len;
            if (L < 0.005) return null;
            V3 u = d * (1 / L);
            // Hautnormale an der Schnittlinie: Mittel der Eckennormalen nahe der Linie (bzw. Richtung zum Punkt innen)
            V3 nAvg = new V3(0, 0, 0);
            for (int i = 0; i < n0; i++)
            {
                var p = P(pos, i); double t = (p - A).Dot(u) / L;
                if (t < 0 || t > 1) continue;
                var q = A + u * (t * L);
                if ((p - q).Len < 0.01) nAvg += normals[i];
            }
            V3 n = nAvg.Len > 1e-9 ? nAvg.Norm : spec.Inside != null ? (A - P(spec.Inside)).Norm : new V3(0, 0, 1);
            n = (n - u * n.Dot(u)).Norm;                       // senkrecht zur Schnittlinie
            V3 m = u.Cross(n).Norm;                             // Normale der Schnittebene
            double halfGape = spec.HalfGape_m >= 0 ? spec.HalfGape_m : DefaultGape(L);
            // Lange Schnitte über gewölbte Haut (Thorax, Bauch): die Haut weicht weiter von der Geraden ab (Pfeilhöhe ≈ L²/8R)
            double sag = Math.Max(0.025, 0.3 * L), reach = Math.Max(Reach_m, 3.5 * halfGape);

            // Ecken im Einflussbereich: nah an der Linie, auf derselben Hautseite (nicht der gegenüberliegende Arm/Rücken)
            var f = new double[n0]; var tt = new double[n0]; var inZone = new bool[n0];
            for (int i = 0; i < n0; i++)
            {
                var p = P(pos, i) - A;
                f[i] = p.Dot(m); tt[i] = p.Dot(u) / L;
                // stumpfe Gewalt: die Haut reißt gezackt; an den Wundwinkeln läuft der Riss auf die Linie zu
                if (spec.Ragged_m > 0 && tt[i] > 0 && tt[i] < 1) f[i] -= spec.Ragged_m * Math.Sqrt(Math.Sin(Math.PI * tt[i])) * (0.62 * Wob(tt[i] * L / 0.0062, spec.Seed + 1) + 0.38 * Wob(tt[i] * L / 0.0021, spec.Seed + 2));
                if (Math.Abs(f[i]) < 1e-7) f[i] = 1e-7;
                double along = Math.Max(0, Math.Max(-tt[i] * L, (tt[i] - 1) * L));
                bool oldWall = prevDepth != null && i < prevDepth.Length && prevDepth[i] >= 0;
                bool segOk = spec.Segments == null || Array.IndexOf(spec.Segments, (int)(md.Weight0[i] >= 128 ? md.Bones[2 * i] : md.Bones[2 * i + 1])) >= 0;
                inZone[i] = !oldWall && segOk && Math.Abs(p.Dot(n)) < sag && Math.Abs(f[i]) < reach && along < reach && normals[i].Dot(n) > 0.2;
            }

            var newPos = new List<V3>(); var newB = new List<byte>(); var newW = new List<byte>();
            var shapes = md.BlendShapes.Select(s => new List<V3>()).ToList();
            var newT = new List<double>(); var newNorm = new List<V3>();
            var edgeVert = new Dictionary<long, int>();
            var crossSrc = new List<int>();
            Func<int, int, int> Crossing = (a, b) =>
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (edgeVert.TryGetValue(key, out int id)) return id;
                double sf = f[a] / (f[a] - f[b]);
                newPos.Add(P(pos, a) + (P(pos, b) - P(pos, a)) * sf);
                int near = sf < 0.5 ? a : b;
                crossSrc.Add(near);
                newB.Add(md.Bones[2 * near]); newB.Add(md.Bones[2 * near + 1]); newW.Add(md.Weight0[near]);
                for (int k = 0; k < shapes.Count; k++) shapes[k].Add(P(md.BlendShapes[k], a) + (P(md.BlendShapes[k], b) - P(md.BlendShapes[k], a)) * sf);
                newT.Add(tt[a] + (tt[b] - tt[a]) * sf);
                newNorm.Add((normals[a] * (1 - sf) + normals[b] * sf).Norm);
                int nid = n0 + newPos.Count - 1;
                edgeVert[key] = nid;
                return nid;
            };

            // Submesh-Grenzen: Haut | Unterhose
            var sub = md.Info.submeshes != null && md.Info.submeshes.Length > 0 ? md.Info.submeshes : new[] { idx.Length };

            // Vorlauf: welche Dreiecke die Schnittebene innerhalb des Schnitts kreuzen; nur die zusammenhängende Kette, die der
            // Mitte des Schnitts am nächsten liegt, wird geteilt (sonst schneidet die Ebene auch eine zweite Hautfalte, z. B. Braue/Lid)
            var keepSplit = new HashSet<int>();
            {
                var cand = new List<int>();
                int skinTris = 0; for (int q = 0; q < sub.Length && q < 2; q++) skinTris += sub[q];
                for (int k = 0; k + 2 < skinTris; k += 3)
                {
                    int a = idx[k], b = idx[k + 1], c = idx[k + 2];
                    if (!(inZone[a] && inZone[b] && inZone[c])) continue;
                    bool sa = f[a] > 0, sb = f[b] > 0, sc = f[c] > 0;
                    if (sa == sb && sb == sc) continue;
                    var tri = new[] { a, b, c }; var sg = new[] { sa, sb, sc };
                    int lone = sg[0] == sg[1] ? 2 : sg[0] == sg[2] ? 1 : 0;
                    int x = tri[lone], y = tri[(lone + 1) % 3], z = tri[(lone + 2) % 3];
                    double t1 = tt[x] + (tt[y] - tt[x]) * (f[x] / (f[x] - f[y]));
                    double t2 = tt[x] + (tt[z] - tt[x]) * (f[x] / (f[x] - f[z]));
                    if (Math.Max(t1, t2) < -0.02 || Math.Min(t1, t2) > 1.02) continue;
                    cand.Add(k);
                }
                // Nachbarschaft über gemeinsame gekreuzte Kanten
                var byEdge = new Dictionary<long, List<int>>();
                Func<int, int, long> Key = (p0, p1) => p0 < p1 ? ((long)p0 << 32) | (uint)p1 : ((long)p1 << 32) | (uint)p0;
                foreach (int k in cand)
                    for (int j = 0; j < 3; j++)
                    {
                        int p0 = idx[k + j], p1 = idx[k + (j + 1) % 3];
                        if ((f[p0] > 0) == (f[p1] > 0)) continue;
                        long key = Key(p0, p1);
                        if (!byEdge.TryGetValue(key, out var l)) byEdge[key] = l = new List<int>();
                        l.Add(k);
                    }
                var mid = (A + B) * 0.5;
                int seed = -1; double best = double.MaxValue;
                foreach (int k in cand)
                {
                    var cen = (P(pos, idx[k]) + P(pos, idx[k + 1]) + P(pos, idx[k + 2])) * (1.0 / 3);
                    double dd = (cen - mid).Len;
                    if (dd < best) { best = dd; seed = k; }
                }
                if (seed >= 0)
                {
                    var stack = new Stack<int>(); stack.Push(seed); keepSplit.Add(seed);
                    while (stack.Count > 0)
                    {
                        int k = stack.Pop();
                        for (int j = 0; j < 3; j++)
                        {
                            int p0 = idx[k + j], p1 = idx[k + (j + 1) % 3];
                            if ((f[p0] > 0) == (f[p1] > 0)) continue;
                            foreach (int nb in byEdge[Key(p0, p1)]) if (keepSplit.Add(nb)) stack.Push(nb);
                        }
                    }
                }
            }
            var outTris = new List<int>[] { new List<int>(), new List<int>() };
            var triSide = new List<int>[] { new List<int>(), new List<int>() };   // Seite je Teildreieck (+1/−1/0 unberührt)
            int off = 0;
            for (int s = 0; s < sub.Length && s < 2; s++)
            {
                for (int k = off; k + 2 < off + sub[s]; k += 3)
                {
                    int a = idx[k], b = idx[k + 1], c = idx[k + 2];
                    bool sa = f[a] > 0, sb = f[b] > 0, sc = f[c] > 0;
                    bool split = keepSplit.Contains(k) && inZone[a] && inZone[b] && inZone[c] && !(sa == sb && sb == sc);
                    if (split)
                    {
                        // Schnittpunkte auf den gekreuzten Kanten; geteilt wird nur, wenn ein Schnittpunkt im Schnitt liegt
                        var tri = new[] { a, b, c };
                        var sg = new[] { sa, sb, sc };
                        int lone = sg[0] == sg[1] ? 2 : sg[0] == sg[2] ? 1 : 0;
                        int x = tri[lone], y = tri[(lone + 1) % 3], z = tri[(lone + 2) % 3];
                        double t1 = tt[x] + (tt[y] - tt[x]) * (f[x] / (f[x] - f[y]));
                        double t2 = tt[x] + (tt[z] - tt[x]) * (f[x] / (f[x] - f[z]));
                        if (Math.Max(t1, t2) < -0.02 || Math.Min(t1, t2) > 1.02) split = false;
                        else
                        {
                            int xy = Crossing(x, y), xz = Crossing(x, z);
                            int sx = f[x] > 0 ? 1 : -1;
                            outTris[s].AddRange(new[] { x, xy, xz }); triSide[s].Add(sx);
                            outTris[s].AddRange(new[] { xy, y, z }); triSide[s].Add(-sx);
                            outTris[s].AddRange(new[] { xy, z, xz }); triSide[s].Add(-sx);
                            continue;
                        }
                    }
                    outTris[s].AddRange(new[] { a, b, c }); triSide[s].Add(0);
                }
                off += sub[s];
            }
            if (newPos.Count == 0) return null;
            // T-Stellen an den Wundwinkeln: ungeteilte Nachbarn, deren Kante einen (nicht verdoppelten) Schnittpunkt trägt, an ihm
            // teilen — sonst bleibt ein Loch zwischen Nachbar und geteilten Dreiecken, sobald die Ränder klaffen
            for (int s = 0; s < 2; s++)
            {
                var tris = outTris[s]; var sides = triSide[s];
                int count = sides.Count;
                for (int k = 0; k < count; k++)
                {
                    if (sides[k] != 0) continue;
                    for (int j = 0; j < 3; j++)
                    {
                        int p0 = tris[3 * k + j], p1 = tris[3 * k + (j + 1) % 3], p2 = tris[3 * k + (j + 2) % 3];
                        long key = p0 < p1 ? ((long)p0 << 32) | (uint)p1 : ((long)p1 << 32) | (uint)p0;
                        if (!edgeVert.TryGetValue(key, out int mv)) continue;
                        double tm = newT[mv - n0];
                        if (tm > 0.02 && tm < 0.98) continue;   // nur Wundwinkel (dort wird nicht verdoppelt)
                        tris[3 * k] = p0; tris[3 * k + 1] = mv; tris[3 * k + 2] = p2;
                        tris.AddRange(new[] { mv, p1, p2 }); sides.Add(0);
                        break;
                    }
                }
            }
            var oldWallTris = new List<int>();
            if (sub.Length > 2) for (int k = sub[0] + sub[1]; k < sub[0] + sub[1] + sub[2]; k++) oldWallTris.Add(idx[k]);

            // Ecken auf der Schnittlinie verdoppeln (nicht an den Wundwinkeln): Seite +1 behält das Original, −1 bekommt die Kopie
            const double tipMargin = 0.02;
            int nCross = newPos.Count;
            var copyOf = new Dictionary<int, int>();
            for (int i = 0; i < nCross; i++)
            {
                if (newT[i] <= tipMargin || newT[i] >= 1 - tipMargin) continue;
                newPos.Add(newPos[i]); newB.Add(newB[2 * i]); newB.Add(newB[2 * i + 1]); newW.Add(newW[i]);
                for (int k = 0; k < shapes.Count; k++) shapes[k].Add(shapes[k][i]);
                newT.Add(newT[i]); newNorm.Add(newNorm[i]);
                copyOf[n0 + i] = n0 + newPos.Count - 1;
            }
            for (int s = 0; s < 2; s++)
                for (int k = 0; k < triSide[s].Count; k++)
                {
                    if (triSide[s][k] >= 0) continue;
                    for (int j = 0; j < 3; j++)
                        if (copyOf.TryGetValue(outTris[s][3 * k + j], out int cp)) outTris[s][3 * k + j] = cp;
                }

            // Alle Ecken zusammen; Ränder klaffen lassen
            int nAll = n0 + newPos.Count;
            var all = new V3[nAll]; var side = new int[nAll]; var tAll = new double[nAll]; var fAll = new double[nAll]; var nrm = new V3[nAll];
            for (int i = 0; i < n0; i++) { all[i] = P(pos, i); side[i] = f[i] > 0 ? 1 : -1; tAll[i] = tt[i]; fAll[i] = f[i]; nrm[i] = normals[i]; }
            for (int i = 0; i < newPos.Count; i++) { all[n0 + i] = newPos[i]; side[n0 + i] = 1; tAll[n0 + i] = newT[i]; fAll[n0 + i] = 0; nrm[n0 + i] = newNorm[i]; }
            foreach (var kv in copyOf) side[kv.Value] = -1;
            var rest = (V3[])all.Clone();
            double R = Math.Max(0.015, 3 * halfGape);
            for (int i = 0; i < nAll; i++)
            {
                bool zone = i < n0 ? inZone[i] : true;
                if (!zone) continue;
                // Wundwinkel (nicht verdoppelte Schnittpunkte) bleiben liegen: sonst klafft am Nachbardreieck ohne Teilung ein Spalt
                if (i >= n0 && i < n0 + nCross && !copyOf.ContainsKey(i)) continue;
                double pr = Profile(tAll[i]);
                if (pr <= 0) continue;
                double fall = 1 - Smooth(0, R, Math.Abs(fAll[i]));
                if (fall <= 0) continue;
                var mt = (m - nrm[i] * m.Dot(nrm[i])).Norm;       // in der Hautebene
                double hg = halfGape * (spec.Ragged_m > 0 ? 1 + 0.35 * Wob(tAll[i] * L / 0.009, spec.Seed + 5 + side[i]) : 1);
                all[i] = all[i] + mt * (side[i] * hg * pr * fall);
                // Rand sinkt leicht ein (Haut rollt nach innen), dadurch keine scharfe Kante
                all[i] = all[i] - nrm[i] * (0.15 * hg * pr * fall * fall);
            }

            // Wundwände: Ränder je Seite nach t sortiert, Wundwinkel (unverdoppelte Schnittpunkte) an beiden Enden
            var edgePlus = Enumerable.Range(0, nCross).Select(i => n0 + i).Where(v => copyOf.ContainsKey(v)).OrderBy(v => tAll[v]).ToList();
            var tips = Enumerable.Range(0, nCross).Select(i => n0 + i).Where(v => !copyOf.ContainsKey(v)).ToList();
            int tip0 = tips.Count > 0 ? tips.OrderBy(v => tAll[v]).First() : -1;
            int tip1 = tips.Count > 0 ? tips.OrderBy(v => tAll[v]).Last() : -1;
            var wallPos = new List<V3>(); var wallB = new List<byte>(); var wallW = new List<byte>();
            var wallShapes = shapes.Select(_ => new List<V3>()).ToList();
            var wallDepth = new List<float>(); var wallSub = new List<float>();
            var wallTris = new List<int>();
            var chainPlus = new List<int>(); var chainMinus = new List<int>();
            if (tip0 >= 0) { chainPlus.Add(tip0); chainMinus.Add(tip0); }
            foreach (var v in edgePlus) { chainPlus.Add(v); chainMinus.Add(copyOf[v]); }
            if (tip1 >= 0 && tip1 != tip0) { chainPlus.Add(tip1); chainMinus.Add(tip1); }
            var floorRest = new V3[chainPlus.Count]; var depthAt = new double[chainPlus.Count]; var subAt = new double[chainPlus.Count];
            var cols = new TissueColumn[chainPlus.Count];
            // Richtung der Klinge: zum Punkt innen (Stichkanal), sonst entgegen der Hautnormale; nie flacher als 45° zur Haut
            V3 blade = n * -1;
            if (spec.Inside != null)
            {
                var bi = (P(spec.Inside) - (A + B) * 0.5).Norm;
                if (bi.Dot(n) < -0.7) blade = bi;
            }
            double maxDepth = 0;
            // Gewebesäulen alle 3,5 mm entlang des Schnitts (je Säule Strahlen durch das ganze Modell), dazwischen die nächste mit gemittelter Fettdicke
            var probe = new List<int>();
            if (tissue != null)
            {
                for (int c = 0; c < chainPlus.Count; c++) if (c == 0 || c == chainPlus.Count - 1 || (tAll[chainPlus[c]] - tAll[chainPlus[probe[probe.Count - 1]]]) * L >= 0.0035) { probe.Add(c); cols[c] = tissue(ToF(rest[chainPlus[c]]), ToF(blade)); }
                for (int c = 0, k = 0; c < chainPlus.Count; c++)
                {
                    while (k + 1 < probe.Count && probe[k + 1] <= c) k++; int a = probe[k], b = k + 1 < probe.Count ? probe[k + 1] : a;
                    double ta = tAll[chainPlus[a]], tb = tAll[chainPlus[b]], w = tb > ta ? (tAll[chainPlus[c]] - ta) / (tb - ta) : 0;
                    if (cols[c] == null) cols[c] = TissueColumn.Between(cols[a], cols[b], w);
                }
            }
            for (int c = 0; c < chainPlus.Count; c++)
            {
                int v = chainPlus[c];
                double pr = Profile(tAll[v]);
                depthAt[c] = spec.Depth_m * Math.Sqrt(pr);
                if (tissue != null)
                {
                    subAt[c] = cols[c].Subcutis_m;
                    if (!spec.ThroughBone) depthAt[c] = Math.Min(depthAt[c], cols[c].BoneAt_m);     // Klinge hält am Knochen
                    if (spec.StopAtOrgan)
                    {
                        var org = cols[c].Intervals.FirstOrDefault(iv => iv.Kind == TissueKind.Organ);
                        if (org != null) depthAt[c] = Math.Min(depthAt[c], Math.Max(cols[c].Subcutis_m, org.From_m - 0.001));
                    }
                }
                else subAt[c] = subcutis != null ? subcutis(ToF(rest[v]), ToF(nrm[v] * -1)) : 0.01;
                floorRest[c] = tissue != null ? rest[v] + blade * depthAt[c] : rest[v] - nrm[v] * depthAt[c];
                maxDepth = Math.Max(maxDepth, depthAt[c]);
            }
            int nRows = tissue != null ? Math.Max(WallRows + 3, Math.Min(MaxWallRows, 6 + (int)Math.Ceiling(maxDepth / 0.0016))) : WallRows;
            // Zeilen oben dichter (Lederhaut 2 mm, Fettgrenze), unten weiter
            var rowA = new double[nRows + 1]; for (int r = 0; r <= nRows; r++) rowA[r] = tissue != null ? Math.Pow((double)r / nRows, 1.5) : (double)r / nRows;
            var wallKind = new List<float>(); var wallCol = new List<float>(); var wallSrc = new List<int>();
            double maxRetract = 0;
            V3 bladeG = blade;
            int baseIndex = nAll;
            foreach (var chain in new[] { chainPlus, chainMinus })
            {
                int sideSign = chain == chainPlus ? 1 : -1;
                int start = wallPos.Count;
                for (int c = 0; c < chain.Count; c++)
                {
                    int v = chain[c];
                    for (int r = 0; r <= nRows; r++)
                    {
                        double a = rowA[r];
                        // vom (klaffenden) Hautrand zum Grund auf der Schnittlinie: mit Gewebe aus dem Modell gerundet (Wunde klafft
                        // auch in der Tiefe, Fett quillt vor), sonst V-förmig und leicht gewölbt
                        var p = tissue != null ? rest[v] + (floorRest[c] - rest[v]) * a + (all[v] - rest[v]) * (spec.Cavity_m > 0 ? 1 - 0.10 * a : Math.Sqrt(Math.Max(0, 1 - Math.Pow(a, 2.4))) * (1 + 0.10 * Math.Sin(Math.PI * a)))
                                               : all[v] * (1 - a) + floorRest[c] * a + m * (sideSign * 0.25 * halfGape * Profile(tAll[v]) * Math.Sin(Math.PI * a));
                        double dd = depthAt[c] * a;
                        float kind = (float)TissueKind.Fat; float[] col = null;
                        if (cols[c] != null)
                        {
                            var iv = cols[c].At(dd);
                            kind = (float)cols[c].KindAt(dd);
                            if (r == nRows && dd >= cols[c].BoneAt_m - 1e-4 && !spec.ThroughBone) kind = (float)TissueKind.Bone;
                            // Organ: Farbe aus dem Modell; sonst Faserrichtung des nächstliegenden Muskels (0,5 + 0,5·f) für den Shader
                            if (iv != null && iv.Kind == TissueKind.Organ) col = iv.Color;
                            else
                            {
                                TissueInterval mu = null; double bestD = double.MaxValue;
                                foreach (var q in cols[c].Intervals)
                                {
                                    if (q.Kind != TissueKind.Muscle || q.Fiber == null) continue;
                                    double dq = Math.Max(0, Math.Max(q.From_m - dd, dd - q.To_m)); if (dq < bestD) { bestD = dq; mu = q; }
                                }
                                if (mu != null) { var fb = new V3(mu.Fiber[0], mu.Fiber[1], mu.Fiber[2]).Norm; col = new[] { (float)(0.5 + 0.5 * fb.X), (float)(0.5 + 0.5 * fb.Y), (float)(0.5 + 0.5 * fb.Z) }; }
                            }
                            if (iv != null && iv.Kind == TissueKind.Muscle && r < nRows)
                            {
                                // Durchtrennte Fasern ziehen sich zurück: am stärksten quer zur Faser, 0 bei Schnitt entlang der Faser
                                var fib = new V3(iv.Fiber[0], iv.Fiber[1], iv.Fiber[2]).Norm;
                                double cu = u.Dot(fib), sinT = Math.Sqrt(Math.Max(0, 1 - cu * cu));
                                double ret = Math.Min(MaxRetract_m, MuscleRetractStrain * 0.5 * iv.FiberLength_m) * sinT;
                                ret *= Smooth(0, 0.002, dd - iv.From_m) * Math.Sqrt(Profile(tAll[v]));
                                maxRetract = Math.Max(maxRetract, ret);
                                p = p + m * (sideSign * ret);
                            }
                        }
                        wallSrc.Add(v);
                        wallKind.Add(kind);
                        if (col != null && col.Length >= 3) { wallCol.Add(col[0]); wallCol.Add(col[1]); wallCol.Add(col[2]); }
                        else { wallCol.Add(0.5f); wallCol.Add(0.5f); wallCol.Add(0.5f); }
                        wallCol.Add((float)depthAt[c]);                       // 4. Wert: Tiefe des Wundgrunds in dieser Spalte
                        wallPos.Add(p);
                        int srcV = v;
                        wallB.Add(B2(md, newB, n0, srcV, 0)); wallB.Add(B2(md, newB, n0, srcV, 1)); wallW.Add(W1(md, newW, n0, srcV));
                        for (int k = 0; k < shapes.Count; k++) wallShapes[k].Add(ShapeAt(md, shapes, n0, srcV, k));
                        wallDepth.Add((float)(depthAt[c] * a));
                        wallSub.Add((float)subAt[c]);
                    }
                }
                int rows = nRows + 1;
                for (int c = 0; c + 1 < chain.Count; c++)
                    for (int r = 0; r < nRows; r++)
                    {
                        int i00 = baseIndex + start + c * rows + r, i01 = i00 + 1, i10 = i00 + rows, i11 = i10 + 1;
                        // Wand zeigt in die Wunde (zur Schnittebene hin bzw. nach außen)
                        var nrmTri = (wallPos[i10 - baseIndex] - wallPos[i00 - baseIndex]).Cross(wallPos[i01 - baseIndex] - wallPos[i00 - baseIndex]);
                        var want = m * (-sideSign) + n * 0.3;
                        if (nrmTri.Dot(want) >= 0) { wallTris.AddRange(new[] { i00, i10, i01 }); wallTris.AddRange(new[] { i01, i10, i11 }); }
                        else { wallTris.AddRange(new[] { i00, i01, i10 }); wallTris.AddRange(new[] { i01, i11, i10 }); }
                    }
            }
            // Richtung prüfen: oben gewählte Reihenfolge so, dass die Normale in die Wunde zeigt
            for (int k = 0; k + 2 < wallTris.Count; k += 3)
            {
                var a = wallPos[wallTris[k] - baseIndex]; var b = wallPos[wallTris[k + 1] - baseIndex]; var c = wallPos[wallTris[k + 2] - baseIndex];
                var nt = (b - a).Cross(c - a);
                var centre = (a + b + c) * (1.0 / 3);
                double sgn = (centre - A).Dot(m);                      // Seite der Wand
                var want = m * (sgn > 0 ? -1 : 1) + n * 0.3;
                if (nt.Dot(want) < 0) { int tmp = wallTris[k + 1]; wallTris[k + 1] = wallTris[k + 2]; wallTris[k + 2] = tmp; }
            }

            // Körperhöhle: Mulde zwischen den Unterkanten der Wände, hinter den Organen (Bauch-/Brustfell, blutig)
            int rowsC = nRows + 1, colsC = chainPlus.Count;
            if (spec.Cavity_m > 0 && tissue != null)
            {
                const int K = 10; int bs = wallPos.Count;
                for (int c = 0; c < colsC; c++)
                {
                    int i0 = c * rowsC + nRows, i1 = (colsC + c) * rowsC + nRows; double pr = Math.Sqrt(Profile(tAll[chainPlus[c]]));
                    for (int k = 0; k <= K; k++)
                    {
                        double q = (double)k / K, w = Math.Sin(Math.PI * q); int near = q < 0.5 ? i0 : i1;
                        wallPos.Add(wallPos[i0] * (1 - q) + wallPos[i1] * q + bladeG * (spec.Cavity_m * pr * Math.Pow(w, 0.55)));
                        wallSrc.Add(wallSrc[near]); wallKind.Add((float)TissueKind.Septum); wallCol.Add((float)(0.5 + 0.5 * u.X)); wallCol.Add((float)(0.5 + 0.5 * u.Y)); wallCol.Add((float)(0.5 + 0.5 * u.Z)); wallCol.Add((float)(depthAt[c] + spec.Cavity_m));
                        wallB.Add(wallB[2 * near]); wallB.Add(wallB[2 * near + 1]); wallW.Add(wallW[near]);
                        for (int h = 0; h < shapes.Count; h++) wallShapes[h].Add(wallShapes[h][near]);
                        wallDepth.Add((float)(depthAt[c] + spec.Cavity_m * w)); wallSub.Add(Math.Max(0, Math.Min(wallSub[near], (float)depthAt[c] - 0.003f)));
                    }
                }
                for (int c = 0; c + 1 < colsC; c++)
                    for (int k = 0; k < K; k++)
                    {
                        int a00 = bs + c * (K + 1) + k, a01 = a00 + 1, a10 = a00 + K + 1, a11 = a10 + 1; bool up = (wallPos[a10] - wallPos[a00]).Cross(wallPos[a01] - wallPos[a00]).Dot(n) >= 0;
                        if (up) wallTris.AddRange(new[] { baseIndex + a00, baseIndex + a10, baseIndex + a01, baseIndex + a01, baseIndex + a10, baseIndex + a11 });
                        else wallTris.AddRange(new[] { baseIndex + a00, baseIndex + a01, baseIndex + a10, baseIndex + a01, baseIndex + a11, baseIndex + a10 });
                    }
            }

            // Gewebebrücken: dünne Stränge von Wand zu Wand in der oberen Hälfte des Spalts, an den Ansätzen breiter, leicht durchhängend
            int rowsN = nRows + 1, columns = chainPlus.Count;
            if (spec.Bridges > 0 && columns > 6 && tissue != null)
            {
                var rnd = new System.Random(spec.Seed * 31 + 17);
                for (int b = 0; b < spec.Bridges; b++)
                {
                    int c0 = (int)(columns * (0.18 + 0.64 * (b + rnd.NextDouble()) / spec.Bridges)), c1 = Math.Max(1, Math.Min(columns - 2, c0 + rnd.Next(-3, 4)));
                    c0 = Math.Max(1, Math.Min(columns - 2, c0));
                    double aB = 0.16 + 0.50 * rnd.NextDouble(); int r0 = 0; while (r0 < nRows && rowA[r0] < aB) r0++;
                    int i0 = c0 * rowsN + r0, i1 = (columns + c1) * rowsN + Math.Min(nRows - 1, r0 + rnd.Next(0, 3));
                    V3 p0 = wallPos[i0], p1 = wallPos[i1], ax = p1 - p0; double len = ax.Len; if (len < 0.0015) continue;
                    ax = ax * (1 / len); V3 s1 = bladeG.Cross(ax).Norm, s2 = ax.Cross(s1).Norm; double rad = 0.00035 + 0.00055 * rnd.NextDouble(); int K = 8, S = 6, bs = wallPos.Count;
                    for (int k = 0; k <= K; k++)
                    {
                        double q = (double)k / K, w = 2 * q - 1, rr = rad * (0.55 + 1.5 * Math.Pow(Math.Abs(w), 3)); V3 ctr = p0 + (p1 - p0) * q + bladeG * (0.10 * len * (1 - w * w)) - ax * (0.0004 * (k == 0 ? 1 : k == K ? -1 : 0));
                        int near = q < 0.5 ? i0 : i1;
                        for (int j = 0; j < S; j++)
                        {
                            double an = 2 * Math.PI * j / S; wallPos.Add(ctr + s1 * (Math.Cos(an) * rr) + s2 * (Math.Sin(an) * rr * 0.7));
                            wallSrc.Add(wallSrc[near]); wallKind.Add((float)TissueKind.Septum); wallCol.Add((float)(0.5 + 0.5 * ax.X)); wallCol.Add((float)(0.5 + 0.5 * ax.Y)); wallCol.Add((float)(0.5 + 0.5 * ax.Z)); wallCol.Add(wallCol[4 * near + 3]);
                            wallB.Add(wallB[2 * near]); wallB.Add(wallB[2 * near + 1]); wallW.Add(wallW[near]);
                            for (int h = 0; h < shapes.Count; h++) wallShapes[h].Add(wallShapes[h][near]);
                            wallDepth.Add(wallDepth[near]); wallSub.Add(Math.Max(0, Math.Min(wallSub[near], wallDepth[near] - 0.003f)));
                        }
                    }
                    for (int k = 0; k < K; k++)
                        for (int j = 0; j < S; j++)
                        {
                            int a00 = baseIndex + bs + k * S + j, a01 = baseIndex + bs + k * S + (j + 1) % S, a10 = a00 + S, a11 = a01 + S;
                            wallTris.AddRange(new[] { a00, a01, a10, a10, a01, a11 });
                        }
                }
            }

            // zusammensetzen
            int total = nAll + wallPos.Count;
            var outPos = new float[3 * total];
            for (int i = 0; i < nAll; i++) { outPos[3 * i] = (float)all[i].X; outPos[3 * i + 1] = (float)all[i].Y; outPos[3 * i + 2] = (float)all[i].Z; }
            for (int i = 0; i < wallPos.Count; i++) { int j = nAll + i; outPos[3 * j] = (float)wallPos[i].X; outPos[3 * j + 1] = (float)wallPos[i].Y; outPos[3 * j + 2] = (float)wallPos[i].Z; }
            var bones = new byte[2 * total]; Array.Copy(md.Bones, bones, 2 * n0);
            for (int i = 0; i < newB.Count; i++) bones[2 * n0 + i] = newB[i];
            for (int i = 0; i < wallB.Count; i++) bones[2 * nAll + i] = wallB[i];
            var w0 = new byte[total]; Array.Copy(md.Weight0, w0, n0);
            for (int i = 0; i < newW.Count; i++) w0[n0 + i] = newW[i];
            for (int i = 0; i < wallW.Count; i++) w0[nAll + i] = wallW[i];
            var outShapes = new List<float[]>();
            for (int k = 0; k < md.BlendShapes.Count; k++)
            {
                var a = new float[3 * total]; Array.Copy(md.BlendShapes[k], a, 3 * n0);
                for (int i = 0; i < shapes[k].Count; i++) { int j = n0 + i; a[3 * j] = (float)shapes[k][i].X; a[3 * j + 1] = (float)shapes[k][i].Y; a[3 * j + 2] = (float)shapes[k][i].Z; }
                for (int i = 0; i < wallShapes[k].Count; i++) { int j = nAll + i; a[3 * j] = (float)wallShapes[k][i].X; a[3 * j + 1] = (float)wallShapes[k][i].Y; a[3 * j + 2] = (float)wallShapes[k][i].Z; }
                outShapes.Add(a);
            }
            var allWalls = oldWallTris.Concat(wallTris).ToList();
            var outIdx = outTris[0].Concat(outTris[1]).Concat(allWalls).ToArray();
            var info = Clone(md.Info);
            info.vertexCount = total;
            info.submeshes = new[] { outTris[0].Count, outTris[1].Count, allWalls.Count };
            info.indexCount = outIdx.Length;
            var closed = new float[3 * total];
            for (int i = 0; i < nAll; i++)
            {
                var dc = rest[i] - all[i];
                closed[3 * i] = (float)dc.X; closed[3 * i + 1] = (float)dc.Y; closed[3 * i + 2] = (float)dc.Z;
            }
            if (prevClosed != null)
                for (int i = 0; i < nAll; i++)
                {
                    int k = i < n0 ? i : (i < n0 + nCross ? crossSrc[i - n0] : -1);
                    if (k < 0) foreach (var kv in copyOf) if (kv.Value == i) { k = crossSrc[kv.Key - n0]; break; }
                    if (k >= 0 && 3 * k + 2 < prevClosed.Length)
                        for (int q = 0; q < 3; q++) closed[3 * i + q] += prevClosed[3 * k + q];
                }
            for (int i = 0; i < wallPos.Count; i++)
            {
                int v = wallSrc[i];
                var dw = rest[v] - wallPos[i];
                int j = nAll + i;
                // plus den Verschluss früherer Schnitte an der Randecke
                closed[3 * j] = (float)dw.X + closed[3 * v] - (float)(rest[v].X - all[v].X);
                closed[3 * j + 1] = (float)dw.Y + closed[3 * v + 1] - (float)(rest[v].Y - all[v].Y);
                closed[3 * j + 2] = (float)dw.Z + closed[3 * v + 2] - (float)(rest[v].Z - all[v].Z);
            }
            var depthArr = new float[total]; var subArr = new float[total]; var kindArr = new float[total]; var colArr = new float[4 * total];
            for (int i = 0; i < nAll; i++)
            {
                bool old = prevDepth != null && i < n0 && i < prevDepth.Length;
                depthArr[i] = old ? prevDepth[i] : -1;
                subArr[i] = old && prevSub != null && i < prevSub.Length ? prevSub[i] : 0;
                kindArr[i] = old && prevKind != null && i < prevKind.Length ? prevKind[i] : (old && prevDepth[i] >= 0 ? (float)TissueKind.Fat : -1);
                if (old && prevColor != null && 4 * i + 3 < prevColor.Length) Array.Copy(prevColor, 4 * i, colArr, 4 * i, 4);
            }
            for (int i = 0; i < wallPos.Count; i++)
            {
                int j = nAll + i;
                depthArr[j] = wallDepth[i]; subArr[j] = wallSub[i]; kindArr[j] = wallKind[i];
                for (int k = 0; k < 4; k++) colArr[4 * j + k] = wallCol[4 * i + k];
            }
            // Herkunft je Ecke: Schnittpunkte von der näheren Kantenecke, Kopien vom Original, Wand von ihrer Randecke
            var src = new int[total];
            for (int i = 0; i < n0; i++) src[i] = i;
            for (int i = 0; i < nCross; i++) src[n0 + i] = crossSrc[i];
            foreach (var kv in copyOf) src[kv.Value] = src[kv.Key];
            for (int i = 0; i < wallSrc.Count; i++) src[nAll + i] = src[wallSrc[i]];
            byte[] detail = null;
            if (md.Detail != null)
            {
                detail = new byte[8 * total];
                for (int i = 0; i < total; i++) Array.Copy(md.Detail, 8 * src[i], detail, 8 * i, 8);
            }
            var geo = new CutGeometry
            {
                A = new[] { A.X, A.Y, A.Z }, B = new[] { B.X, B.Y, B.Z }, U = new[] { u.X, u.Y, u.Z }, M = new[] { m.X, m.Y, m.Z }, N = new[] { n.X, n.Y, n.Z },
                Blade = tissue != null ? new[] { bladeG.X, bladeG.Y, bladeG.Z } : new[] { -n.X, -n.Y, -n.Z }, Length = L, Depth = maxDepth,
                ProfileT = chainPlus.Select(v => tAll[v]).ToArray(), ProfileDepth = depthAt.ToArray(),
            };
            return new SkinCutResult
            {
                Source = src, Geometry = geo, Closed = closed, WallStart = nAll, WallColumns = columns, WallRowCount = rowsN, WallRow = rowA,
                Mesh = new AnatomyMeshData { Info = info, Positions = outPos, Indices = outIdx, Bones = bones, Weight0 = w0, Detail = detail, BlendShapes = outShapes },
                WallDepth = depthArr, Subcutis = subArr, Tissue = kindArr, TissueColor = colArr, MaxRetraction_m = maxRetract, CutVertices = copyOf.Count, WallTriangles = wallTris.Count / 3, Length_m = L,
            };
        }

        static float[] ToF(V3 v) => new[] { (float)v.X, (float)v.Y, (float)v.Z };
        static byte B2(AnatomyMeshData md, List<byte> newB, int n0, int v, int k) => v < n0 ? md.Bones[2 * v + k] : newB[2 * (v - n0) + k];
        static byte W1(AnatomyMeshData md, List<byte> newW, int n0, int v) => v < n0 ? md.Weight0[v] : newW[v - n0];
        static V3 ShapeAt(AnatomyMeshData md, List<List<V3>> shapes, int n0, int v, int k) => v < n0 ? P(md.BlendShapes[k], v) : shapes[k][v - n0];

        internal static AnatomyMeshInfo Clone(AnatomyMeshInfo i)
        {
            var c = (AnatomyMeshInfo)Activator.CreateInstance(typeof(AnatomyMeshInfo));
            foreach (var fi in typeof(AnatomyMeshInfo).GetFields()) fi.SetValue(c, fi.GetValue(i));
            return c;
        }

        /// <summary>Dicke von Haut und Fett: Abstand bis zum ersten Muskel, Knochen oder Organ nach innen (Stichkanal-Strahl).</summary>
        /// <summary>
        /// Durchtrennte Gefäße und Nerven: Strukturen (Schichten artery, vein, nerve), deren Netz die Schnittfläche kreuzt — zwischen
        /// den Wundwinkeln und von der Haut bis zum Wundgrund (Tiefe mit dem elliptischen Profil wie die Wundwand). Bezeichnung, Schicht.
        /// </summary>
        public static List<(string Label, string Layer)> Severed(AnatomyData data, CutGeometry g, IEnumerable<string> layers = null)
        {
            var res = new List<(string, string)>();
            if (data == null || g == null) return res;
            var lay = new HashSet<string>(layers ?? new[] { "artery", "vein", "nerve" });
            var A = new V3(g.A[0], g.A[1], g.A[2]); var u = new V3(g.U[0], g.U[1], g.U[2]); var m = new V3(g.M[0], g.M[1], g.M[2]);
            var bl = new V3(g.Blade[0], g.Blade[1], g.Blade[2]).Norm;
            var lo = new[] { Math.Min(g.A[0], g.B[0]) - g.Depth - 0.01, Math.Min(g.A[1], g.B[1]) - g.Depth - 0.01, Math.Min(g.A[2], g.B[2]) - g.Depth - 0.01 };
            var hi = new[] { Math.Max(g.A[0], g.B[0]) + g.Depth + 0.01, Math.Max(g.A[1], g.B[1]) + g.Depth + 0.01, Math.Max(g.A[2], g.B[2]) + g.Depth + 0.01 };
            foreach (var md in data.Meshes)
            {
                if (md.Info == null || !lay.Contains(md.Info.layer) || md.Positions == null || md.Indices == null) continue;
                var pos = md.Positions; bool hit = false;
                Crash.MeshPick.Bounds(pos, out var mn, out var mx);
                if (mx[0] < lo[0] || mn[0] > hi[0] || mx[1] < lo[1] || mn[1] > hi[1] || mx[2] < lo[2] || mn[2] > hi[2]) continue;
                for (int k = 0; k + 2 < md.Indices.Length && !hit; k += 3)
                    for (int j = 0; j < 3 && !hit; j++)
                    {
                        var p = P(pos, md.Indices[k + j]); var q = P(pos, md.Indices[k + (j + 1) % 3]);
                        double fp = (p - A).Dot(m), fq = (q - A).Dot(m);
                        if ((fp > 0) == (fq > 0)) continue;
                        var x = p + (q - p) * (fp / (fp - fq));
                        double t = (x - A).Dot(u) / g.Length;
                        if (t <= 0 || t >= 1) continue;
                        var onLine = A + u * (t * g.Length);
                        double d = (x - onLine).Dot(bl);
                        if (d >= 0 && d <= g.DepthAt(t) && ((x - onLine) - bl * d).Len < 0.004 + 0.3 * d) hit = true;
                    }
                if (hit) res.Add((string.IsNullOrEmpty(md.Info.label) ? md.Info.name : md.Info.label, md.Info.layer));
            }
            return res;
        }

        /// <summary>Gewebesäule aus dem Anatomiemodell (Muskeln, Knochen, Organe bis 12 cm tief).</summary>
        public static Func<float[], float[], TissueColumn> TissueFromModel(AnatomyData data, double maxDepth = 0.12)
            => (p, dir) => TissueColumn.Sample(data, p, dir, maxDepth);

        public static Func<float[], float[], double> SubcutisFromModel(AnatomyData data, double fallback_m = 0.01)
        {
            return (p, dir) =>
            {
                var hits = StabChannel.Trace(data, p, dir, 0.08, new[] { "muscle", "bone", "organ" });
                var first = hits?.OrderBy(h => h.Depth_m).FirstOrDefault();
                return first != null ? Math.Max(0.003, first.Depth_m) : fallback_m;
            };
        }
    }
}
