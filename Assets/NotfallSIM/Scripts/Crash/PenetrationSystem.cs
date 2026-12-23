using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Spitze Gegenstände im Gewebe. Nach dem Hautdurchstich (<see cref="SoftContact"/>) gilt:
    /// - Klinge und Segment stoßen sich nicht mehr ab; ein Gelenk führt die Klinge im Stichkanal (nur längs der Klinge beweglich).
    /// - Gegen die Bewegung in die Tiefe wirkt der Gewebewiderstand der jeweiligen Schicht (<see cref="ImpactModel.ResistanceAt"/>):
    ///   Weichteil, ggf. Knochen (Rippe, Schädel — stoppt meist), dahinter Organ. Kommt die Klinge zur Ruhe, steckt sie (Gelenk fest).
    /// - Zieht sie sich zurück (Tiefe ≤ 0), wird der Kanal geschlossen und die Kollision wieder zugelassen.
    /// Ergebnis je Stich: <see cref="PenetrationResult"/> (Region, Seite, größte Tiefe, Knochen getroffen, steckt).
    /// Läuft auf dem Hauptthread vor jedem Physikschritt.
    /// </summary>
    public class PenetrationSystem
    {
        class Active
        {
            public SoftContact.ObjectInfo Obj;
            public SoftContact.BodyInfo Body;
            public Rigidbody BodyRb;
            public Vector3 EntryLocal;      // Einstichpunkt im Segment
            public Vector3 AxisLocal;       // Stichrichtung (in die Tiefe) im Segment
            public float BoneStart = -1;     // mit Anatomiemodell: Tiefe des Knochens (ab Modellhaut), sonst −1
            public float OrganStart = float.MaxValue;   // mit Anatomiemodell: Tiefe des ersten Organs/Gefäßes
            public ConfigurableJoint Joint;
            public float Depth, MaxDepth, Length;
            public bool BoneHit, Embedded;
            public PenetrationResult Result;
            public float ClosedAt;          // Zeitpunkt, an dem die Klinge herausgezogen wurde (Rückprall)
            public readonly List<SoftContact.BodyInfo> Also = new List<SoftContact.BodyInfo>();   // Nachbarsegmente, die dieselbe Klinge durchquert
        }

        readonly ImpactModelFile _model;
        readonly System.Random _rng;
        readonly List<Active> _active = new List<Active>();
        public readonly List<PenetrationResult> Results = new List<PenetrationResult>();
        public bool Clothed = true;

        public PenetrationSystem(ImpactModelFile model, int seed) { _model = model; _rng = new System.Random(seed); }

        /// <summary>Anatomiemodell (body.bin) für die Strukturen in der Bahn; null = Wanddicke und Wahrscheinlichkeit der Region.</summary>
        public global::NotfallSIM.Anatomy.AnatomyData Anatomy;

        public int ActiveCount => _active.Count;
        // Geschlossene Kanäle: prallt dieselbe Klinge zurück und dringt an derselben Stelle wieder ein, ist das derselbe
        // Stichkanal (in Unity gesehen: ein Stich ergab zwei Kanäle, 15 und 13 cm)
        readonly List<Active> _closed = new List<Active>();
        const float SameWound_m = 0.03f, SameWound_s = 0.3f;
        float _time;
        public bool IsActive(SoftContact.ObjectInfo o) => _active.Exists(a => a.Obj == o);

        /// <summary>Durchstichmeldungen der Physik übernehmen (nach jedem Physikschritt).</summary>
        public void ProcessRequests()
        {
            while (SoftContact.PenetrationRequests.TryDequeue(out var r))
            {
                var body = SoftContact.Body(r.BodyCollider);
                var obj = SoftContact.Object(r.ObjectCollider);
                if (body == null || obj == null || body.Collider == null || obj.Collider == null) continue;
                if (_active.Exists(a => a.Obj == obj && (a.Body == body || SameSegment(a.Body, body) && a.Body.Sensor != body.Sensor))) continue;
                // Klinge steckt schon im Nachbarsegment (Bauch neben Brustkorb): derselbe Stichkanal. Das Anatomiemodell verfolgt die Bahn
                // über die Segmentgrenze; als zweiter Kanal gezählt gab ein Bauchstich zusätzlich alle Thoraxverletzungen
                var through = _active.Find(a => a.Obj == obj && (a.Body.Sensor != null && a.Body.Sensor == body.Sensor || Jointed(a.Body, body)));   // auch der andere Teil desselben Knochens
                if (through != null)
                {
                    if (through.Also.Contains(body)) continue;
                    through.Also.Add(body); Passes(obj, body, true);
                    continue;
                }
                Begin(obj, body, r.Point);
            }
        }

        void Begin(SoftContact.ObjectInfo obj, SoftContact.BodyInfo body, Vector3 point)
        {
            var bodyRb = body.Collider.attachedRigidbody;
            if (bodyRb == null) return;
            // Stichrichtung: Klingenachse, so orientiert, dass sie in den Körper zeigt (vom Einstich zur Segmentmitte)
            Vector3 axis = obj.Collider.transform.forward;
            if (Vector3.Dot(axis, body.Collider.bounds.center - point) < 0) axis = -axis;
            var rule = ImpactModel.PenetrationRule(_model, body.Sensor != null ? body.Sensor.Region : "");
            // Einstich an der Spitze, nicht vor ihr: der gemeldete Kontaktpunkt kann vor der Spitze liegen (Seite der Klinge),
            // dann wäre die Tiefe gleich zu Beginn negativ und der Kanal würde sofort wieder geschlossen
            var ot0 = obj.Collider.transform;
            Vector3 tipDir0 = Vector3.Dot(ot0.forward, axis) >= 0 ? ot0.forward : -ot0.forward;
            Vector3 tip0 = obj.Collider.bounds.center + tipDir0 * HalfLength(obj.Collider);
            if (Vector3.Dot(tip0 - point, axis) < 0) point = tip0;
            _closed.RemoveAll(c => _time - c.ClosedAt > SameWound_s);
            var again = _closed.FirstOrDefault(c => c.Obj == obj && c.Body == body
                && (bodyRb.transform.TransformPoint(c.EntryLocal) - point).magnitude < SameWound_m);
            if (again != null)
            {
                _closed.Remove(again);
                point = bodyRb.transform.TransformPoint(again.EntryLocal);
                axis = bodyRb.transform.TransformDirection(again.AxisLocal);
            }
            var a = new Active
            {
                Obj = obj, Body = body, BodyRb = bodyRb,
                EntryLocal = bodyRb.transform.InverseTransformPoint(point),
                AxisLocal = bodyRb.transform.InverseTransformDirection(axis),
                Length = (float)obj.Def.bladeLength_m,
                BoneHit = rule != null && _rng.NextDouble() < rule.boneHitProbability,
            };
            Passes(obj, body, true);

            // Führung im Stichkanal: nur längs der Klinge beweglich, keine Drehung (Gelenk am Gegenstand bzw. am Körper, wenn er statisch ist)
            Rigidbody owner = obj.Body != null ? obj.Body : bodyRb;
            Rigidbody other = obj.Body != null ? bodyRb : null;
            var j = owner.gameObject.AddComponent<ConfigurableJoint>();
            j.connectedBody = other;
            j.anchor = owner.transform.InverseTransformPoint(point);
            j.autoConfigureConnectedAnchor = true;
            j.axis = owner.transform.InverseTransformDirection(axis);
            j.secondaryAxis = owner.transform.InverseTransformDirection(Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right));
            j.xMotion = ConfigurableJointMotion.Free;
            j.yMotion = j.zMotion = ConfigurableJointMotion.Locked;
            j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Locked;
            a.Joint = j;

            if (again != null)
            {
                // Wieder in denselben Kanal: Ergebnis, Schichten und erreichte Tiefe weiterführen
                a.Result = again.Result; a.MaxDepth = again.MaxDepth;
                a.BoneHit = again.BoneHit; a.BoneStart = again.BoneStart; a.OrganStart = again.OrganStart;
                a.Result.Embedded = false;
                _active.Add(a);
                return;
            }

            var sensor = body.Sensor;
            a.Result = new PenetrationResult
            {
                Region = sensor != null ? sensor.Region : "", Segment = sensor != null ? sensor.ModelSegment ?? sensor.name : "",
                Side = Side(sensor, point), ObjectId = obj.Def.id, HitBone = false, FatExtra_m = body.FatExtra_m
            };
            if (sensor != null && sensor.HasModelFrame && sensor.ToModel(point, out var mp, out var inside))
            {
                a.Result.ModelPoint = new[] { mp.x, mp.y, mp.z }; a.Result.ModelInside = new[] { inside.x, inside.y, inside.z };
                if (sensor.ToModelDirection(axis, out var md)) { a.Result.ModelDir = new[] { md.x, md.y, md.z }; a.Result.ModelScale = sensor.ModelScale; }
                // Anatomie in der Bahn: Rippe/Knochen und Organe dort, wo sie im Modell liegen (statt Wanddicke und Wahrscheinlichkeit)
                if (a.Result.ModelDir != null && Anatomy != null)
                {
                    float k = sensor.ModelScale;
                    var hits = global::NotfallSIM.Anatomy.StabChannel.TraceFromSkin(Anatomy, a.Result.ModelPoint, a.Result.ModelDir, (a.Length + 0.02) / k);
                    foreach (var h in hits) h.Depth_m *= k;   // auf Körpermaß
                    a.Result.Channel = hits;
                    var firstDeep = hits.FirstOrDefault(global::NotfallSIM.Anatomy.StabChannel.IsDeep);
                    var bone = hits.FirstOrDefault(h => h.Layer == "bone" && (firstDeep == null || h.Depth_m < firstDeep.Depth_m));
                    a.BoneHit = bone != null;
                    a.BoneStart = bone != null ? (float)bone.Depth_m : -1;
                    a.OrganStart = firstDeep != null ? (float)firstDeep.Depth_m : float.MaxValue;
                }
            }
            Results.Add(a.Result);
            _active.Add(a);
        }

        /// <summary>Gleiche Region: Thorax-Kapsel und Brustbeinplatte sind zwei Kollider, aber ein Stichkanal
        /// (in Unity gesehen: ein Stich ergab zwei Kanäle, 15 und 13,5 cm, mit denselben Organen).</summary>
        /// <summary>Kontakt zwischen Klinge und Segment abschalten (sie steckt darin) bzw. wieder zulassen.</summary>
        static void Passes(SoftContact.ObjectInfo obj, SoftContact.BodyInfo body, bool on)
        {
            if (obj.Collider == null || body.Collider == null) return;
            Physics.IgnoreCollision(obj.Collider, body.Collider, on);
            SoftContact.SetIgnored(body.Collider.GetEntityId(), obj.Collider.GetEntityId(), on);
        }

        /// <summary>Zwei Segmente sind durch ein Gelenk verbunden.</summary>
        static bool Jointed(SoftContact.BodyInfo x, SoftContact.BodyInfo y)
        {
            Rigidbody a = x?.Collider != null ? x.Collider.attachedRigidbody : null, b = y?.Collider != null ? y.Collider.attachedRigidbody : null;
            if (a == null || b == null) return false;
            foreach (var j in a.GetComponents<ConfigurableJoint>()) if (j.connectedBody == b) return true;
            foreach (var j in b.GetComponents<ConfigurableJoint>()) if (j.connectedBody == a) return true;
            return false;
        }

        static bool SameSegment(SoftContact.BodyInfo x, SoftContact.BodyInfo y) =>
            x?.Sensor != null && y?.Sensor != null && x.Sensor.Region == y.Sensor.Region;

        static int Side(CrashSensor s, Vector3 world)
        {
            string seg = s != null ? (s.ModelSegment ?? s.name) : "";
            if (seg.EndsWith("rechts")) return 1;
            if (seg.EndsWith("links")) return -1;
            if (s != null && s.HasModelFrame && s.ToModel(world, out var p, out _)) return p.x > 0.01f ? 1 : p.x < -0.01f ? -1 : 0;
            return 0;
        }

        /// <summary>Gewebewiderstand anwenden (vor jedem Physikschritt).</summary>
        public void Step(float dt)
        {
            _time += dt;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var a = _active[i];
                if (a.Obj.Collider == null || a.BodyRb == null) { _active.RemoveAt(i); continue; }
                var bt = a.BodyRb.transform;
                Vector3 entry = bt.TransformPoint(a.EntryLocal), axis = bt.TransformDirection(a.AxisLocal);
                // Spitze: vorderes Ende des Gegenstands in Stichrichtung (statischer Pfahl: Endpunkt in Richtung Körper)
                var ot = a.Obj.Collider.transform;
                Vector3 tipDir = Vector3.Dot(ot.forward, axis) >= 0 ? ot.forward : -ot.forward;
                Vector3 tip = a.Obj.Collider.bounds.center + tipDir * HalfLength(a.Obj.Collider);
                a.Depth = Vector3.Dot(tip - entry, axis);
                a.MaxDepth = Mathf.Max(a.MaxDepth, a.Depth);
                a.Result.Depth_m = a.MaxDepth;

                Vector3 vObj = a.Obj.Body != null ? CrashPhysics.Velocity(a.Obj.Body) : Vector3.zero;
                Vector3 vBody = a.BodyRb.GetPointVelocity(entry);
                float vRel = Vector3.Dot(vObj - vBody, axis);   // > 0: tiefer

                if (a.Depth <= -0.002f && vRel <= 0)
                {
                    // herausgezogen: Kanal schließen, Kollision wieder zulassen
                    End(a, embedded: false);
                    _active.RemoveAt(i);
                    a.ClosedAt = _time;
                    _closed.Add(a);
                    continue;
                }
                if (a.Embedded) continue;

                string region = a.Result.Region;
                var rule = ImpactModel.PenetrationRule(_model, region);
                float resistance;
                if (a.Depth >= a.Length) resistance = 20000f;   // Heft am Einstich: stoppt
                else if (a.Result.Channel != null)
                {
                    // Schichten aus dem Anatomiemodell: Fett über dem Modell, Weichteil, Knochen an seiner Stelle, dahinter Organ
                    float fat = (float)System.Math.Max(0, a.Result.FatExtra_m), d = a.Depth - fat;
                    float boneEnd = a.BoneStart + (float)ImpactModel.BoneThickness(rule);
                    string tissue = d < 0 ? "fett" : a.BoneStart >= 0 && d >= a.BoneStart && d < boneEnd ? ImpactModel.BoneTissue(rule)
                                  : d >= a.OrganStart ? "organ" : "weichteil";
                    resistance = (float)ImpactModel.TissueResistance(_model, tissue);
                    if (a.BoneStart >= 0 && d >= a.BoneStart) a.Result.HitBone = true;
                    if (a.BoneStart >= 0 && d >= boneEnd) a.Result.BonePierced = true;
                }
                else resistance = (float)ImpactModel.ResistanceAt(_model, region, a.Depth, a.BoneHit, a.Result.FatExtra_m);
                if (a.Result.Channel == null && a.BoneHit && rule != null)
                {
                    float fat = (float)System.Math.Max(0, a.Result.FatExtra_m);
                    float boneStart = (float)(rule.wall_m - ImpactModel.BoneThickness(rule)) + fat;
                    if (a.Depth >= boneStart) a.Result.HitBone = true;
                    if (a.Depth >= rule.wall_m + fat) a.Result.BonePierced = true;   // Knochen durchstoßen (Rippe: ab ca. 11 J, Bolliger 2016)
                }

                if (vRel > 0.02f)
                {
                    // Klinge wird gebremst, Körper in Gegenrichtung belastet (bei statischem Pfahl nur der Körper)
                    float f = resistance;
                    if (a.Obj.Body != null) a.Obj.Body.AddForce(-axis * f, ForceMode.Force);
                    a.BodyRb.AddForceAtPosition(axis * f, entry, ForceMode.Force);
                }
                else if (a.Depth > 0.005f && Mathf.Abs(vRel) < 0.05f)
                {
                    // zur Ruhe gekommen: steckt. Vorher den Gegenanker auf die jetzige Lage setzen — sonst zieht das gesperrte
                    // Gelenk die Klinge in einem Schritt auf den Einstichpunkt zurück (in Unity gesehen: HIC 4 000–6 000 beim
                    // steckenden Messer, Rumpf und Kopf ruckartig beschleunigt)
                    var jt = a.Joint.transform;
                    Vector3 anchorWorld = jt.TransformPoint(a.Joint.anchor);
                    a.Joint.autoConfigureConnectedAnchor = false;
                    a.Joint.connectedAnchor = a.Joint.connectedBody != null ? a.Joint.connectedBody.transform.InverseTransformPoint(anchorWorld) : anchorWorld;
                    a.Joint.xMotion = ConfigurableJointMotion.Locked;
                    a.Embedded = true;
                    a.Result.Embedded = true;
                }
            }
        }

        static float HalfLength(Collider c)
        {
            if (c is CapsuleCollider cap) return cap.height * 0.5f * c.transform.lossyScale.z;
            if (c is BoxCollider box) return box.size.z * 0.5f * c.transform.lossyScale.z;
            if (c is SphereCollider sph) return sph.radius * c.transform.lossyScale.z;
            return c.bounds.extents.z;
        }

        void End(Active a, bool embedded)
        {
            if (a.Joint != null)
            {
                a.Joint.xMotion = ConfigurableJointMotion.Free;   // sofort lösen, Destroy greift erst am Frame-Ende
                Object.Destroy(a.Joint);
            }
            Passes(a.Obj, a.Body, false);
            foreach (var b in a.Also) Passes(a.Obj, b, false);
            a.Also.Clear();
            a.Result.Embedded = embedded;
        }

        /// <summary>Alles zurücksetzen (neuer Körper).</summary>
        public void Clear()
        {
            foreach (var a in _active) if (a.Joint != null) Object.Destroy(a.Joint);
            _active.Clear();
            _closed.Clear();
            Results.Clear();
        }
    }
}
