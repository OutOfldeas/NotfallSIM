using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Nachgiebiger Kontakt zwischen Körper und Umgebung über die Kontaktmodifikation von PhysX
    /// (<see cref="Physics.ContactModifyEvent"/>): Der Löser darf pro Schritt höchstens den Impuls F·dt aufbringen,
    /// F = k(δ)·δ + c·δ̇ aus <see cref="ImpactModel.Force"/> (Region, Eindrücktiefe δ, Schließgeschwindigkeit, Kontaktfläche,
    /// Steifigkeit und Masse des Gegenstands). So dringen Gegenstand und Körper so weit ineinander ein, wie es das
    /// Gewebe tut, und die Kraft hängt vom Gewebe ab statt von der Schrittweite des Lösers.
    ///
    /// Jedes Paar bekommt genau einen Kontaktpunkt: die Resultierende aller Punkte (Angriffspunkt, Richtung, Betrag). Grund: PhysX löst je
    /// vier Paare gemeinsam und füllt Paare mit weniger Punkten durch Wiederholen auf. Bei starren Kontakten ist das egal, mit Impulsgrenze
    /// wirkte die Kraft dadurch bis zu viermal (in Unity gemessen, 23.12.2026: Tür auf Oberschenkel 14,3 statt 3,6 kN; der Sensor zeigte 3,6).
    /// Damit die Regel für alle gilt, sind im Unfall alle Kollider angemeldet (<see cref="WatchAll"/>); fremde Paare behalten den tiefsten Punkt.
    ///
    /// Spitze Gegenstände: Trifft die Spitze (Kontaktnormale längs der Klinge) mit mehr als der Durchstichkraft der Haut,
    /// wird ein Durchstich gemeldet (<see cref="PenetrationRequests"/>); <see cref="PenetrationSystem"/> übernimmt.
    ///
    /// Die Ereignisse laufen auf Arbeitsthreads: Registrierung nur auf dem Hauptthread zwischen Physikschritten,
    /// im Ereignis wird nur gelesen; Messwerte über threadsichere Sammlungen.
    /// </summary>
    public static class SoftContact
    {
        public class BodyInfo
        {
            public RegionContact Region;
            public Collider Collider;
            public CrashSensor Sensor;
            public double Fat_m, FatExtra_m;   // Unterhautfett (Dicke; Mehr gegenüber dem Bezugs-BMI)
        }

        public class ObjectInfo
        {
            public SandboxObject Def;
            public Collider Collider;
            public Rigidbody Body;          // null bei statischen Gegenständen
            public double SkinForce_N;      // Durchstichkraft (nur spitz)
            public double Area_cm2, Stiffness_N_m, Mass_kg;
            public string Shape;            // "sphere" | "box" | "capsule" — Kontaktfläche aus der Geometrie
            public Vector3 Size;            // Maße mit Längsachse z (m)
            public double CutLoad_N;        // Andruck, ab dem die Schneide beim Ziehen schneidet (0 = keine Schneide)
            public CrushCurve Crush;        // verbeulendes Fahrzeugteil (statt Steifigkeit und Federweg)
            public double Clearance_m;      // Federweg bis zum starren Anschlag (Motorhaube → Motorblock), 0 = keiner
        }

        /// <summary>Gleitweg einer Schneide über ein Segment unter Andruck (für Schnittwunden).</summary>
        public class CutTrack
        {
            public EntityId BodyCollider, ObjectCollider;
            public double Length_m, PeakLoad_N;
            public Vector3 Start, End;   // relativ zum Körpersegment (Lage des Rigidbody im Moment des Kontakts)
        }

        /// <summary>
        /// Lage der Körper vor dem Rechenschritt, vom Hauptthread gemerkt (<see cref="BeforeStep"/>). Im Kontaktpaar steht die Lage der Form
        /// (Kapselmitte, Längsachse nach x gedreht), die Geschwindigkeit aber gilt am Schwerpunkt des Körpers — in Unity gemessen (Testlauf
        /// „lageprobe“, 23.12.2026). Vorher galt die Form als Bezug: Schließgeschwindigkeiten drehender Körper waren falsch (Motorradtank
        /// 0,5 m vom Schwerpunkt), quer liegende Schläger zählten als Stoß mit dem Ende, Schnitte an Armen und Beinen saßen verdreht.
        /// </summary>
        class BodyFrame { public Rigidbody Body; public Vector3 Com, Pos; public Quaternion Rot; }
        class Frame { public BodyFrame Of; public Quaternion Local; }
        static readonly List<BodyFrame> BodyFrames = new List<BodyFrame>();
        static readonly Dictionary<EntityId, Frame> Frames = new Dictionary<EntityId, Frame>();

        static void AddFrame(Collider c)
        {
            var id = c.GetEntityId();
            if (Frames.ContainsKey(id)) return;
            var rb = c.attachedRigidbody; BodyFrame of = null;
            if (rb != null) foreach (var b in BodyFrames) if (ReferenceEquals(b.Body, rb)) of = b;
            if (of == null)
            {
                of = new BodyFrame { Body = rb, Pos = c.transform.position, Rot = c.transform.rotation, Com = c.transform.position };
                if (rb != null) { of.Com = rb.worldCenterOfMass; of.Pos = rb.position; of.Rot = rb.rotation; BodyFrames.Add(of); }
            }
            Frames[id] = new Frame { Of = of, Local = Quaternion.Inverse(of.Rot) * c.transform.rotation };
        }

        /// <summary>Vor jedem Physics.Simulate: Schrittweite und Lage aller beteiligten Körper merken (Hauptthread).</summary>
        public static void BeforeStep(float dt)
        {
            StepDt = dt; _step++; Stepping?.Invoke(dt);
            foreach (var b in BodyFrames)
                if (b.Body != null) { b.Com = b.Body.worldCenterOfMass; b.Pos = b.Body.position; b.Rot = b.Body.rotation; }
        }

        /// <summary>
        /// Gelenknachbarn, die aneinander anliegen (Oberarm am Brustkorb): Im Umkreis des Gelenks trägt das Gelenk, weiter weg der Kontakt.
        /// Ohne diesen Kontakt schob die Tür den Arm widerstandslos in den Brustkorb, bis der Gelenkanschlag 31 kN auf einmal übertrug
        /// (Seitenaufprall, 23.12.2026). Was sich in der Ausgangshaltung schon überlappt (die Kollider sind grob), zählt nicht als
        /// Eindrückung; der Abzug schrumpft, sobald sich der Arm löst.
        /// </summary>
        class Neighbour
        {
            public Collider Arm, Trunk;
            public EntityId ArmId;
            public Vector3 Joint;        // Gelenkpunkt im Oberarm (Lage des Rigidbody)
            public float Radius_m, Rest_m = -1;

            /// <summary>Abstand des Punkts i ohne die Anfangsüberlappung; im Umkreis des Gelenks „weit weg“.</summary>
            public float Separation(ModifiableContactPair pair, int i, Vector3 joint) =>
                (pair.GetPoint(i) - joint).sqrMagnitude < Radius_m * Radius_m ? 1 : pair.GetSeparation(i) + Rest_m;

            public void Relax(ModifiableContactPair pair, Vector3 joint)
            {
                float deepest = 0;
                for (int i = 0; i < pair.contactCount; i++)
                    if ((pair.GetPoint(i) - joint).sqrMagnitude >= Radius_m * Radius_m) deepest = Mathf.Max(deepest, -pair.GetSeparation(i));
                Rest_m = Rest_m < 0 ? deepest : Mathf.Min(Rest_m, deepest);
            }
        }

        /// <summary>Größte Kontaktkraft je Paar (Körperkollider, Gegenstand) und die Fläche in diesem Moment.</summary>
        public struct PeakContact { public float Force_N, Area_cm2; }

        public struct PenetrationRequest
        {
            public EntityId BodyCollider, ObjectCollider;
            public Vector3 Point, Normal;
            public float Force_N;
        }

        static readonly Dictionary<EntityId, BodyInfo> Bodies = new Dictionary<EntityId, BodyInfo>();
        static readonly Dictionary<EntityId, ObjectInfo> Objects = new Dictionary<EntityId, ObjectInfo>();
        static readonly HashSet<PairId> Ignored = new HashSet<PairId>();     // laufende Durchstiche (Klinge ↔ Segment)
        static readonly Dictionary<PairId, Neighbour> Neighbours = new Dictionary<PairId, Neighbour>();   // Oberarm ↔ Brustkorb, in beiden Reihenfolgen
        static readonly ConcurrentDictionary<EntityId, float> MaxIndent = new ConcurrentDictionary<EntityId, float>();
        static readonly ConcurrentDictionary<PairId, PeakContact> Peaks = new ConcurrentDictionary<PairId, PeakContact>();
        static readonly Dictionary<PairId, CutTrack> Cuts = new Dictionary<PairId, CutTrack>();   // Zugriff nur unter lock(Cuts)
        public static readonly ConcurrentQueue<PenetrationRequest> PenetrationRequests = new ConcurrentQueue<PenetrationRequest>();

        /// <summary>Vor jedem Rechenschritt, mit seiner Länge (für Messungen im Testlauf).</summary>
        public static event Action<float> Stepping;

        /// <summary>Physikschritt (s), siehe <see cref="BeforeStep"/>.</summary>
        public static volatile float StepDt = 0.02f;
        public static bool Enabled = true;
        /// <summary>Angestrebte Trenngeschwindigkeit im Kontakt (m/s): nur so groß, dass die Kraftgrenze immer erreicht wird.</summary>
        const float PushApart_m_s = 50f;
        /// <summary>
        /// Schersteifigkeit der Weichteile im Kontakt (N/m): Haut, Fett und Muskel verschieben sich quer, bevor es gleitet. G ≈ 50–100 kPa,
        /// 100 cm² Fläche, 3 cm Dicke ergeben etwa 30 kN/m (Annahme). PhysX haftet dagegen starr: Tür und Beine übertrugen so in
        /// Millisekunden volle Haftreibung längs, das Kreuzband riss beim reinen Seitenaufprall. Reibung wächst jetzt mit dem Querweg bis µ·N.
        /// </summary>
        const float ShearStiffness_N_m = 30000f;
        /// <summary>Zwei Kollider eines Segments (Schaft diesseits und jenseits der Bruchstelle): Liegen beide am selben Gegenstand an, teilen sie
        /// sich die Kraft, sonst wäre das Bein dort doppelt so steif. Ihre Biegung rechnet das Skelett (<see cref="BoneShaft"/>), nicht der Kontakt.</summary>
        static readonly Dictionary<EntityId, EntityId> Twins = new Dictionary<EntityId, EntityId>();
        static readonly ConcurrentDictionary<PairId, int> Touched = new ConcurrentDictionary<PairId, int>();
        static volatile int _step;
        public static void RegisterTwins(Collider a, Collider b) { Twins[a.GetEntityId()] = b.GetEntityId(); Twins[b.GetEntityId()] = a.GetEntityId(); }

        static bool Touches(EntityId a, EntityId b) =>
            Touched.TryGetValue(PairKey(a, b), out int s) && s >= _step - 1 || Touched.TryGetValue(PairKey(b, a), out s) && s >= _step - 1;

        /// <summary>Zahl der Paare, die denselben Kontakt tragen (1 ohne geteilte Knochen).</summary>
        static int Sharers(EntityId body, EntityId other)
        {
            bool tb = Twins.TryGetValue(body, out var body2), to = Twins.TryGetValue(other, out var other2);
            int n = 1;
            if (tb && Touches(body2, other)) n++;
            if (to && Touches(body, other2)) n++;
            if (tb && to && Touches(body2, other2)) n++;
            return n;
        }

        static readonly ConcurrentDictionary<PairId, Vector3> Slip = new ConcurrentDictionary<PairId, Vector3>();
        /// <summary>Größte Schließgeschwindigkeit seit dem Beginn eines Kontakts (m/s): bestimmt die Dehnrate des Fetts.</summary>
        static readonly ConcurrentDictionary<PairId, float> Impact = new ConcurrentDictionary<PairId, float>();
        static bool _hooked;
        static int _activity;

        /// <summary>Gab es seit dem letzten Aufruf einen Körperkontakt, der sich mit mehr als 0,5 m/s schließt (oder bald schließt)?
        /// Dann rechnet der Aufprall mit dem feinen Schritt (<see cref="CrashRig.RunImpact"/>).</summary>
        public static bool TakeActivity() => System.Threading.Interlocked.Exchange(ref _activity, 0) != 0;

        static void Hook()
        {
            if (_hooked) return;
            Physics.ContactModifyEvent += Modify;
            Physics.ContactModifyEventCCD += Modify;
            _hooked = true;
        }

        public static void Clear()
        {
            foreach (var n in Neighbours.Values) if (n.Arm != null && n.Trunk != null) Physics.IgnoreCollision(n.Arm, n.Trunk, true);   // starr sprengte es die Schulter
            Bodies.Clear(); Objects.Clear(); Ignored.Clear(); MaxIndent.Clear(); Peaks.Clear(); Slip.Clear(); Impact.Clear(); Neighbours.Clear(); Frames.Clear(); BodyFrames.Clear(); Twins.Clear(); Touched.Clear(); Dents.Clear();
            lock (Cuts) Cuts.Clear();
            while (PenetrationRequests.TryDequeue(out _)) { }
        }

        public static void RegisterBody(Collider c, RegionContact region, CrashSensor sensor, double fat_m = 0, double fatExtra_m = 0)
        {
            if (c == null || region == null) return;
            Hook();
            c.hasModifiableContacts = true;
            AddFrame(c);
            Bodies[c.GetEntityId()] = new BodyInfo { Region = region, Collider = c, Sensor = sensor, Fat_m = fat_m, FatExtra_m = fatExtra_m };
        }

        /// <summary>Oberarm und Brustkorb (beide schon angemeldet) nachgiebig aneinander anliegen lassen, außer im Umkreis des Gelenks.</summary>
        public static void RegisterNeighbour(Collider arm, Collider trunk, Vector3 joint, float radius_m)
        {
            if (arm == null || trunk == null || arm.attachedRigidbody == null) return;
            EntityId a = arm.GetEntityId(), t = trunk.GetEntityId();
            if (!Bodies.ContainsKey(a) || !Bodies.ContainsKey(t)) return;
            var of = Frames[a].Of;
            var n = new Neighbour { Arm = arm, Trunk = trunk, ArmId = a, Joint = Quaternion.Inverse(of.Rot) * (joint - of.Pos), Radius_m = radius_m };
            Neighbours[PairKey(a, t)] = n; Neighbours[PairKey(t, a)] = n;
            Physics.IgnoreCollision(arm, trunk, false);
        }

        /// <summary>Aufprallmodell für die Fettschicht (Elastizitätsmodul); ohne Modell kein Fett im Kontakt.</summary>
        public static ImpactModelFile Model;

        public static void RegisterObject(Collider c, SandboxObject def, Rigidbody body, double skinForce_N, Vector3 size, double cutLoad_N)
        {
            if (c == null || def == null) return;
            Hook();
            c.hasModifiableContacts = true;
            AddFrame(c);
            Objects[c.GetEntityId()] = new ObjectInfo
            {
                Def = def, Collider = c, Body = body, SkinForce_N = skinForce_N,
                Area_cm2 = def.contactArea_cm2, Stiffness_N_m = def.stiffness_N_m, Mass_kg = body != null ? body.mass : 0,
                Shape = def.shape, Size = size, CutLoad_N = cutLoad_N, Clearance_m = def.clearance_m, Crush = def.crush
            };
        }

        /// <summary>Definition eines registrierten Gegenstands nach Id (für Kontaktfläche in der Auswertung).</summary>
        public static SandboxObject ObjectDef(string id)
        {
            foreach (var o in Objects.Values) if (o.Def != null && o.Def.id == id) return o.Def;
            return null;
        }

        /// <summary>Kollider ohne eigenes Kontaktgesetz nur beobachten: Ihre Kontakte gehen durch <see cref="Modify"/> und behalten einen Punkt.</summary>
        public static void WatchAll(IEnumerable<Collider> cols)
        {
            Hook();
            foreach (var c in cols) if (c != null && !c.isTrigger) { c.hasModifiableContacts = true; AddFrame(c); }
        }

        /// <summary>Nur den tiefsten Punkt behalten (Paare ohne Körperteil, z. B. Motorrad auf der Fahrbahn): starr, ohne Grenze.</summary>
        static void KeepDeepest(ModifiableContactPair pair)
        {
            int n = pair.contactCount, best = 0;
            for (int i = 1; i < n; i++) if (pair.GetSeparation(i) < pair.GetSeparation(best)) best = i;
            for (int i = 0; i < n; i++) if (i != best) pair.IgnoreContact(i);
        }

        public static BodyInfo Body(EntityId colliderId) => Bodies.TryGetValue(colliderId, out var b) ? b : null;
        public static ObjectInfo Object(EntityId colliderId) => Objects.TryGetValue(colliderId, out var o) ? o : null;

        /// <summary>Schlüssel eines Paares Körper ↔ Gegenstand (immer Körper zuerst).</summary>
        public struct PairId : IEquatable<PairId>
        {
            public readonly EntityId Body, Other;
            public PairId(EntityId body, EntityId other) { Body = body; Other = other; }
            public bool Equals(PairId o) => Body.Equals(o.Body) && Other.Equals(o.Other);
            public override bool Equals(object o) => o is PairId p && Equals(p);
            public override int GetHashCode() => Body.GetHashCode() * 486187739 ^ Other.GetHashCode();
        }
        static PairId PairKey(EntityId body, EntityId other) => new PairId(body, other);

        /// <summary>Kontakt zwischen Klinge und Segment abschalten bzw. wieder zulassen (Hauptthread).</summary>
        public static void SetIgnored(EntityId bodyCollider, EntityId objectCollider, bool ignored)
        {
            var k = PairKey(bodyCollider, objectCollider);
            if (ignored) Ignored.Add(k); else Ignored.Remove(k);
        }

        /// <summary>Größte Eindrücktiefe an einem Kollider seit dem letzten <see cref="ResetIndentation"/>.</summary>
        public static float MaxIndentation(Collider c) => c != null && MaxIndent.TryGetValue(c.GetEntityId(), out float d) ? d : 0;
        public static void ResetIndentation() { MaxIndent.Clear(); Peaks.Clear(); SkullFractures.Clear(); Dents.Clear(); lock (Cuts) Cuts.Clear(); }

        /// <summary>Paare, bei denen der Schädel die Bruchkraft erreicht hat (Kraftplateau aktiv).</summary>
        /// <summary>Bleibende Beule im Fahrzeugteil je Kontaktpaar (m).</summary>
        static readonly ConcurrentDictionary<PairId, double> Dents = new ConcurrentDictionary<PairId, double>();
        static readonly System.Collections.Concurrent.ConcurrentDictionary<PairId, bool> SkullFractures = new System.Collections.Concurrent.ConcurrentDictionary<PairId, bool>();
        public static bool SkullFractured(Collider body) { if (body == null) return false; var id = body.GetEntityId(); foreach (var k in SkullFractures.Keys) if (k.Body.Equals(id)) return true; return false; }

        /// <summary>Fläche im Moment der größten Kraft zwischen einem Körperkollider und Gegenständen mit dieser Id (cm²; 0 = kein Kontakt).</summary>
        public static PeakContact PeakWith(Collider body, string objectDefId)
        {
            var best = new PeakContact();
            if (body == null) return best;
            var bid = body.GetEntityId();
            foreach (var o in Objects)
            {
                if (o.Value.Def == null || o.Value.Def.id != objectDefId) continue;
                if (Peaks.TryGetValue(PairKey(bid, o.Key), out var pc) && pc.Force_N > best.Force_N) best = pc;
            }
            return best;
        }

        /// <summary>Alle Schnitte seit dem letzten <see cref="ResetIndentation"/> (Kopie).</summary>
        public static List<CutTrack> TakeCuts()
        {
            lock (Cuts) { var l = new List<CutTrack>(Cuts.Values); Cuts.Clear(); return l; }
        }

        /// <summary>Gibt der Knochen nach? Arm und Bein, wenn der Gegenstand schmal ist oder nur einen Teil trifft; das Becken quer zur Längsachse.</summary>
        static bool Bends(RegionContact r, ObjectInfo obj, Vector3 normal, Vector3 objNormal, Frame body)
        {
            if (r.bend_N_m <= 0) return false;
            if (r.region == "Becken") return body != null && Mathf.Abs(Vector3.Dot(normal, body.Of.Rot * Vector3.up)) < 0.7f;
            if (obj == null) return false;
            return obj.Def != null && obj.Def.narrow || obj.Size.sqrMagnitude > 0 && ImpactModel.Narrow(obj.Shape, obj.Size.x, obj.Size.y, obj.Size.z, objNormal.x, objNormal.y, objNormal.z);
        }

        static void Modify(PhysicsScene scene, NativeArray<ModifiableContactPair> pairs)
        {
            if (!Enabled)
            {
                // Zwischen den Würfen gelten starre Kontakte — für anliegende Gelenknachbarn gar keine
                if (Neighbours.Count > 0)
                    for (int p = 0; p < pairs.Length; p++)
                        if (Neighbours.ContainsKey(PairKey(pairs[p].colliderEntityId, pairs[p].otherColliderEntityId)))
                            for (int i = 0; i < pairs[p].contactCount; i++) pairs[p].IgnoreContact(i);
                return;
            }
            float dt = StepDt;
            for (int p = 0; p < pairs.Length; p++)
            {
                var pair = pairs[p];
                BodyInfo body; bool bodyFirst;
                if (Bodies.TryGetValue(pair.colliderEntityId, out body)) bodyFirst = true;
                else if (Bodies.TryGetValue(pair.otherColliderEntityId, out body)) bodyFirst = false;
                else { KeepDeepest(pair); continue; }
                var otherId = bodyFirst ? pair.otherColliderEntityId : pair.colliderEntityId;
                // Körperteil auf Körperteil (Arm zwischen Tür und Brustkorb, Bein an Bein, Kopf auf Schulter): beide Gewebe geben
                // nach, das weichere mehr (ImpactModel.ForcePair). Starr gerechnet entstanden hier 70–240 kN.
                BodyInfo mate; bool tissuePair = Bodies.TryGetValue(otherId, out mate);
                var bodyId = bodyFirst ? pair.colliderEntityId : pair.otherColliderEntityId;
                if (Ignored.Contains(PairKey(bodyId, otherId)))
                {
                    for (int i = 0; i < pair.contactCount; i++) pair.IgnoreContact(i);
                    continue;
                }
                Objects.TryGetValue(otherId, out var obj);

                Vector3 vB = bodyFirst ? pair.bodyVelocity : pair.otherBodyVelocity, wB = bodyFirst ? pair.bodyAngularVelocity : pair.otherBodyAngularVelocity;
                Vector3 vO = bodyFirst ? pair.otherBodyVelocity : pair.bodyVelocity, wO = bodyFirst ? pair.otherBodyAngularVelocity : pair.bodyAngularVelocity;
                Frames.TryGetValue(bodyId, out var fB); Frames.TryGetValue(otherId, out var fO);
                // Bezugspunkte der Geschwindigkeiten: Schwerpunkte (feste Kollider ruhen, da ist der Punkt egal)
                Vector3 pB = fB != null ? fB.Of.Com : bodyFirst ? pair.position : pair.otherPosition, pO = fO != null ? fO.Of.Com : bodyFirst ? pair.otherPosition : pair.position;

                var region = body.Region;
                Quaternion rotObj = fO != null ? fO.Of.Rot * fO.Local : bodyFirst ? pair.otherRotation : pair.rotation;
                Quaternion invObj = Quaternion.Inverse(rotObj);
                var key = PairKey(bodyId, otherId);
                double kObj = obj != null ? obj.Stiffness_N_m : 0, mObj = obj != null ? obj.Mass_kg : 0;
                int n = pair.contactCount;
                Neighbour near = null; Vector3 joint = Vector3.zero;
                if (tissuePair && Neighbours.TryGetValue(key, out near))
                {
                    var arm = (bodyId.Equals(near.ArmId) ? fB : fO).Of;
                    joint = arm.Pos + arm.Rot * near.Joint;
                    near.Relax(pair, joint);
                }
                float maxDelta = 0, mateDelta = 0;
                // Punkte mit Eindrückung tragen die Kraft; Punkte in der Nähe, die noch nicht berühren, tragen nichts (sonst fiel ihr Anteil
                // weg: ein Quader auf der Kante bekam nur die halbe Kraft). Berührt noch keiner, tragen alle.
                int touching = 0;
                for (int i = 0; i < n; i++) if ((near != null ? near.Separation(pair, i, joint) : pair.GetSeparation(i)) < 0) touching++;
                if (near != null && touching == 0) { for (int i = 0; i < n; i++) pair.IgnoreContact(i); continue; }
                int carriers = touching > 0 ? touching : n, keep = -1;
                double shared = 1;
                if (Twins.Count > 0) { if (touching > 0) Touched[key] = _step; shared = Sharers(bodyId, otherId); }
                float impact = 0;
                for (int i = 0; i < n; i++)
                {
                    if (touching > 0 && (near != null ? near.Separation(pair, i, joint) : pair.GetSeparation(i)) >= 0) continue;
                    Vector3 at = pair.GetPoint(i);
                    float c = Vector3.Dot(vO + Vector3.Cross(wO, at - pO) - vB - Vector3.Cross(wB, at - pB), pair.GetNormal(i));
                    impact = Mathf.Max(impact, bodyFirst ? c : -c);
                }
                if (touching > 0 && Impact.TryGetValue(key, out float before)) impact = Mathf.Max(impact, before);
                Impact[key] = impact;
                Vector3 sumPoint = Vector3.zero, sumForce = Vector3.zero; float sumF = 0;   // Resultierende aller tragenden Punkte
                for (int i = 0; i < n; i++)
                {
                    float sep = near != null ? near.Separation(pair, i, joint) : pair.GetSeparation(i);
                    if (touching > 0 && sep >= 0) continue;
                    float delta = Mathf.Max(0, -sep);
                    Vector3 point = pair.GetPoint(i), normal = pair.GetNormal(i);
                    // VERIFY in Unity: Normale zeigt vom zweiten zum ersten Kollider; Schließgeschwindigkeit positiv, wenn sie sich nähern
                    Vector3 velB = vB + Vector3.Cross(wB, point - pB), velO = vO + Vector3.Cross(wO, point - pO);
                    float closing = bodyFirst ? Vector3.Dot(velO - velB, normal) : Vector3.Dot(velB - velO, normal);
                    if (closing > 0.5f && sep < 0.02f) _activity = 1;
                    // Kontaktfläche: aus der Geometrie des Gegenstands (Lage zur Normale, Eindrücktiefe), sonst flach (Boden, Wand)
                    double area = region.maxArea_cm2;
                    if (obj != null && !string.IsNullOrEmpty(obj.Shape) && obj.Size.sqrMagnitude > 0)
                    {
                        Vector3 ln = invObj * normal;
                        area = ImpactModel.GeometricArea(obj.Shape, obj.Size.x, obj.Size.y, obj.Size.z, ln.x, ln.y, ln.z, delta);
                    }
                    else if (obj != null && obj.Area_cm2 > 0) area = obj.Area_cm2;
                    area = System.Math.Min(area, region.maxArea_cm2);
                    double f, tissueDelta, mateTissue = 0;
                    if (tissuePair)
                        f = ImpactModel.ForcePair(Model, region, body.Fat_m, mate.Region, mate.Fat_m, delta, closing, System.Math.Min(area, mate.Region.maxArea_cm2), out tissueDelta, out mateTissue, impact);
                    else if (obj != null && obj.Crush != null)
                    {
                        Dents.TryGetValue(key, out double dent);
                        f = ImpactModel.ForceCrush(Model, region, delta, closing, area, obj.Crush, body.Fat_m, ref dent, out tissueDelta, impact);
                        Dents[key] = dent;
                    }
                    else
                        f = ImpactModel.Force(Model, region, delta, closing, area, kObj, mObj, body.Fat_m, obj != null ? obj.Clearance_m : 0, out tissueDelta, impact, !Twins.ContainsKey(bodyId) && Bends(region, obj, normal, invObj * normal, fB));
                    f /= shared;
                    // Schädel bricht: Kraft bleibt auf der Bruchkraft. Für die Auswertung zählt die geforderte Kraft (Peaks, unten)
                    double fAct = ImpactModel.SkullPlateau(Model, region.region, f, area, out bool skullBroken);
                    if (skullBroken) SkullFractures.TryAdd(key, true);
                    float share = (float)(fAct / carriers);
                    if (share > 0)
                    {
                        sumPoint += share * point; sumForce += share * normal; sumF += share;
                        if (keep < 0 || sep < pair.GetSeparation(keep)) keep = i;
                    }
                    maxDelta = Mathf.Max(maxDelta, (float)tissueDelta);   // Gewebe unter dem Fett (Thoraxkompression)
                    mateDelta = Mathf.Max(mateDelta, (float)mateTissue);
                    if (obj != null)
                    {
                        float ff = (float)f, aa = (float)area;
                        Peaks.AddOrUpdate(key, new PeakContact { Force_N = ff, Area_cm2 = aa }, (_, old) => ff > old.Force_N ? new PeakContact { Force_N = ff, Area_cm2 = aa } : old);
                    }

                    // Schneide gleitet unter Andruck über die Haut: Schnittweg sammeln
                    if (obj != null && obj.CutLoad_N > 0 && f >= obj.CutLoad_N)
                    {
                        Vector3 rel = bodyFirst ? velO - velB : velB - velO;
                        float slide = (rel - Vector3.Dot(rel, normal) * normal).magnitude;
                        // Schnitt nur, wenn die Klinge überwiegend entlang der Haut gezogen wird — ein Stich (Bewegung längs der
                        // Normalen) mit etwas Querbewegung ist kein zusätzlicher Schnitt
                        if (slide >= 0.2f && slide > Mathf.Abs(Vector3.Dot(rel, normal)))
                        {
                            lock (Cuts)
                            {
                                Vector3 local = Quaternion.Inverse(fB.Of.Rot) * (point - fB.Of.Pos);   // Körper bewegt sich weiter: im Segment merken
                                if (!Cuts.TryGetValue(key, out var ct)) Cuts[key] = ct = new CutTrack { BodyCollider = bodyId, ObjectCollider = otherId, Start = local };
                                ct.Length_m += slide * dt / carriers;
                                ct.PeakLoad_N = System.Math.Max(ct.PeakLoad_N, f);
                                ct.End = local;
                            }
                        }
                    }

                    // Spitze trifft auf: Normale längs der Klinge (lokale z-Achse des Gegenstands) und Kraft über der Durchstichkraft
                    if (obj != null && obj.Def.Sharp && f >= obj.SkinForce_N && closing > 0.3f)
                    {
                        Vector3 axis = rotObj * Vector3.forward;
                        if (Mathf.Abs(Vector3.Dot(axis, normal)) > 0.7f)   // Spitze voran (bis ca. 45° schräg)
                            PenetrationRequests.Enqueue(new PenetrationRequest { BodyCollider = bodyId, ObjectCollider = otherId, Point = point, Normal = normal, Force_N = (float)f });
                    }
                }
                for (int i = 0; i < n; i++) if (i != keep) pair.IgnoreContact(i);
                float total = sumForce.magnitude;
                if (keep >= 0 && total > 0)
                {
                    Vector3 dir = sumForce / total;
                    pair.SetPoint(keep, sumPoint / sumF); pair.SetNormal(keep, dir);
                    pair.SetMaxImpulse(keep, total * dt);
                    // Der Löser hält sonst nur an (kein Rückprall): Er soll die Körper trennen und stößt dabei an die Grenze — so wirkt in
                    // Belastung wie Entlastung genau die gerechnete Kraft
                    if (touching > 0) pair.SetTargetVelocity(keep, dir * PushApart_m_s);
                    // Reibung über die Scherung der Weichteile
                    Vector3 at = sumPoint / sumF, rel = vB + Vector3.Cross(wB, at - pB) - vO - Vector3.Cross(wO, at - pO), slip = Vector3.zero;
                    float mu = pair.GetDynamicFriction(keep);
                    if (touching > 0)
                    {
                        Slip.TryGetValue(key, out slip);
                        slip += (rel - Vector3.Dot(rel, dir) * dir) * dt; slip -= Vector3.Dot(slip, dir) * dir;
                        slip = Vector3.ClampMagnitude(slip, mu * total / ShearStiffness_N_m);
                        mu = Mathf.Min(mu, ShearStiffness_N_m * slip.magnitude / total);
                    }
                    Slip[key] = slip;
                    pair.SetDynamicFriction(keep, mu); pair.SetStaticFriction(keep, mu);
                }
                if (maxDelta > 0) MaxIndent.AddOrUpdate(bodyId, maxDelta, (_, old) => Mathf.Max(old, maxDelta));
                if (mateDelta > 0) MaxIndent.AddOrUpdate(otherId, mateDelta, (_, old) => Mathf.Max(old, mateDelta));
            }
        }
    }
}
