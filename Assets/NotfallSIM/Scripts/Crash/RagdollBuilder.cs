using System.Collections.Generic;
using System.Linq;
using NotfallSIM.Anatomy;
using UnityEngine;

namespace NotfallSIM.Crash
{
    /// <summary>Haltung beim Anlegen. <see cref="Landing"/>: Sturz mit den Füßen voran, Knie und Hüfte leicht gebeugt (wie man
    /// sich auf eine Landung vorbereitet) — gestreckt laufen die Kräfte nur längs durch das Bein, es kann nicht nachgeben.
    /// <see cref="FallSitting"/>: Sturz aufs Gesäß, Beine fast gestreckt nach vorn.</summary>
    public enum RagdollPose { Standing, Seated, Straddling, Landing, FallSitting }

    /// <summary>Ein fertiges Ragdoll: Segmente nach Namen, jedes mit Rigidbody und CrashSensor.</summary>
    /// <summary>Ein Band im Ragdoll: Ansatzpunkte im Rahmen der beiden Segmente, Bezugslänge in Metern (Körpergröße).</summary>
    public class RagdollLigament
    {
        public LigamentSpec Spec;
        public Rigidbody Parent, Child;
        public Vector3 ParentLocal, ChildLocal;
        public float ReferenceLength_m;
        /// <summary>Gelenk des Kindsegments (für die Scherkraft der Kreuzbänder).</summary>
        public ConfigurableJoint Joint;
        public float Length => Vector3.Distance(Parent.transform.TransformPoint(ParentLocal), Child.transform.TransformPoint(ChildLocal));
    }

    public class Ragdoll
    {
        public GameObject Root;
        public float Height_m = 1.75f;
        public readonly Dictionary<string, Rigidbody> Segments = new Dictionary<string, Rigidbody>();
        public readonly List<CrashSensor> Sensors = new List<CrashSensor>();
        /// <summary>Röhrenknochen, die brechen können (bone_model.json), und längs nachgebende Gelenke.</summary>
        public readonly List<BoneShaft> Shafts = new List<BoneShaft>();
        public readonly List<BoneColumn> Columns = new List<BoneColumn>();
        /// <summary>Weichteile der Beine als eigene Massen.</summary>
        public readonly List<FleshMass> Flesh = new List<FleshMass>();
        public BoneShaft Shaft(string segment) => Shafts.Find(s => s.Segment == segment);
        public BoneColumn Column(ConfigurableJoint j) => j == null ? null : Columns.Find(c => c.Joint == j);
        /// <summary>Alle Körper: Segmente und die distalen Teile der Röhrenknochen.</summary>
        public IEnumerable<Rigidbody> Bodies
        {
            get { foreach (var rb in Segments.Values) yield return rb; foreach (var s in Shafts) if (s.Far != null) yield return s.Far; }
        }
        /// <summary>Kollider eines Segments, auch die des distalen Teils.</summary>
        public IEnumerable<Collider> CollidersOf(string segment)
        {
            if (Segments.TryGetValue(segment, out var rb) && rb != null) foreach (var c in rb.GetComponentsInChildren<Collider>()) yield return c;
            var s = Shaft(segment);
            if (s != null && s.Far != null) foreach (var c in s.Far.GetComponentsInChildren<Collider>()) yield return c;
        }
        /// <summary>Segment zu einem Körper (distaler Teil → sein Segment), null, wenn er nicht dazugehört.</summary>
        public Rigidbody Owner(Rigidbody rb)
        {
            if (rb == null) return null;
            if (Segments.ContainsValue(rb)) return rb;
            var s = Shafts.Find(x => x.Far == rb);
            return s?.Near;
        }
        public Rigidbody Pelvis => Segments["Becken"];
        public Rigidbody Thorax => Segments["Thorax"];
        public Rigidbody Head => Segments["Kopf"];
        /// <summary>Brustbein-Platte vor dem Thorax, federnd gelagert (Brustkorbdeflexion).</summary>
        public Rigidbody Sternum;
        public float SternumRestOffset; // Abstand Sternum–Thorax entlang „vorn“ in Ruhe
        /// <summary>Oberes Halsgelenk (Kopf auf Hals, C0/C1; ohne Halssegment Kopf auf Thorax) — Nij; unteres C7/T1.</summary>
        public ConfigurableJoint NeckJoint, LowerNeckJoint, HipJointRight, HipJointLeft;
        /// <summary>Sprunggelenke (Fuß am Unterschenkel), null ohne Fußsegment.</summary>
        public ConfigurableJoint AnkleJointRight, AnkleJointLeft;
        /// <summary>Knie (Unterschenkel am Oberschenkel) und Lendenwirbelsäule (Abdomen am Becken): axiale Kräfte für
        /// Kalkaneus/Pilon- und Wirbelkörperbrüche.</summary>
        public ConfigurableJoint KneeJointRight, KneeJointLeft, LumbarJoint;
        public ConfigurableJoint ShoulderJointRight, ShoulderJointLeft;   // Überdehnung → Luxation (JointStops)
        /// <summary>Passive Gelenkmomente und engere Seitwärtsanschläge (joint_ranges.json); vor jedem Physikschritt Apply().</summary>
        public PassiveJointDriver Passive;
        /// <summary>Brustkorb (ThoraxModel: zweite Feder, Dämpfung je Tempo, Maxwell-Glied); vor jedem Schritt Apply(dt).</summary>
        public ThoraxDriver Chest;
        public Transform Body => Root.transform;
        /// <summary>Für die Risiko-Heatmap: je Segment ein einfärbbarer Körper (beim anatomischen Ragdoll anfangs unsichtbar).</summary>
        public readonly Dictionary<string, Renderer> Heat = new Dictionary<string, Renderer>();
        public SkinnedMeshRenderer Skin;
        /// <summary>Schematische Bänder mit Kraftkriterium (nur anatomisches Ragdoll mit ligaments.json und tissues.json).</summary>
        public readonly List<RagdollLigament> Ligaments = new List<RagdollLigament>();
        /// <summary>Fingerspitzen in der Ausgangshaltung (Welt) — daran werden Lenkrad und Lenker ausgerichtet.</summary>
        public Vector3 HandTipRight, HandTipLeft;

        public void ShowHeat(string segment, Color c)
        {
            if (!Heat.TryGetValue(segment, out var r) || r == null) return;
            r.enabled = true;
            r.material.color = c;
        }

        public void SetVelocity(Vector3 v)
        {
            foreach (var rb in Bodies) CrashPhysics.SetVelocity(rb, v);
        }

        /// <summary>Obergrenze der Drehgeschwindigkeit: nur gegen Rechenfehler. Ein Unterschenkel dreht beim Fußgängeranprall und eine
        /// Hand beim Schleudern über 60 rad/s — die frühere Grenze hätte dort Drehimpuls verschluckt.</summary>
        public const float MaxSpin_rad_s = 300, MaxSpinLive_rad_s = 60;
        /// <summary>Beim Ziehen und Halten in der Gewalt-Sandbox (Schritt 10 ms) enger, sonst springen die Gelenke.</summary>
        public void LimitSpin(float max_rad_s) { foreach (var rb in Bodies) if (rb != null) rb.maxAngularVelocity = max_rad_s; }
    }

    /// <summary>
    /// Baut ein Ragdoll aus Grundkörpern zur Laufzeit — ohne Modell-Import, damit die Sandbox sofort läuft.
    /// Segmentmassen nach de Leva (1996), Segmentlängen als Anteil der Körpergröße (Drillis/Contini, gerundet).
    /// Später kann ein echtes Modell mit Skelett dieselben Segmentnamen bekommen.
    ///
    /// Koordinaten: Blick in +z, rechts = +x (aus Sicht des Patienten), oben = +y. Ursprung: Mitte zwischen den Hüftgelenken.
    /// </summary>
    /// <summary>Körpermaße für den Aufbau der Unfallszenen (Sitzhöhe, Armaturenbrett, Lenkrad …).</summary>
    public struct RagdollDims
    {
        public float HipToKnee, KneeToSole, ThighRadius, ShoulderAboveHip, HeadTopAboveHip;
    }

    public static class RagdollBuilder
    {
        public static RagdollDims Dims(float H)
        {
            if (!AnatomyBuilder.Available)
                return new RagdollDims { HipToKnee = 0.245f * H, KneeToSole = 0.30f * H, ThighRadius = 0.042f * H, ShoulderAboveHip = 0.27f * H, HeadTopAboveHip = 0.42f * H };
            var h = AnatomyBuilder.Load().Header;
            float k = H / h.modelHeight;
            System.Func<string, Vector3> J = n => AnatomyBuilder.V(h.joints.First(j => j.name == n).pos) * k;
            var thigh = h.segments.First(x => x.name == "Oberschenkel rechts");
            return new RagdollDims
            {
                HipToKnee = (J("Knie rechts") - J("Hüfte rechts")).magnitude,
                KneeToSole = J("Knie rechts").y - h.floorY * k,
                ThighRadius = thigh.radius * k,
                ShoulderAboveHip = J("Schulter rechts").y,
                HeadTopAboveHip = J("Scheitel").y,
            };
        }

        /// <summary>
        /// Ragdoll mit anatomischem Skelett und Haut (aus anatomy/body.bin), sonst aus Grundkörpern.
        /// <paramref name="hipCenter"/> = Mitte zwischen den Hüftgelenken.
        /// </summary>
        public static Ragdoll Build(Vector3 hipCenter, Quaternion facing, RagdollPose pose, float height_m, float mass_kg, bool male,
                                    bool invertKneeFlexion = false, float headScale = 1f)
        {
            if (AnatomyBuilder.Available)
            {
                try { return BuildAnatomical(hipCenter, facing, pose, height_m, mass_kg, male, invertKneeFlexion, headScale); }
                catch (System.Exception e) { Debug.LogWarning("[Ragdoll] Anatomisches Modell fehlgeschlagen, nutze Grundkörper: " + e.Message); }
            }
            return BuildPrimitive(hipCenter, facing, pose, height_m, mass_kg, male, invertKneeFlexion, headScale);
        }

        /// <summary>Gelenkstellungen je Haltung relativ zur Ruhelage (aufrecht, Arme hängend). Positiver x-Winkel = Vorderseite nach unten.
        /// <paramref name="upAxis"/>: Segmentachse in Ruhelage, vom distalen zum proximalen Ende (für Drehungen um die eigene Achse).</summary>
        public const float LandingHipFlex_deg = 20, LandingKneeFlex_deg = 35, FallSitHipFlex_deg = 80, FallSitKneeFlex_deg = 15;

        static Quaternion PoseRotation(RagdollPose pose, string seg, Vector3 upAxis)
        {
            bool right = seg.EndsWith("rechts");
            float side = right ? 1 : -1;
            switch (pose)
            {
                case RagdollPose.Seated:
                    if (seg.StartsWith("Oberschenkel")) return Quaternion.Euler(-90, 0, 0);
                    if (seg.StartsWith("Unterschenkel")) return Quaternion.Euler(90, 0, 0);
                    // Schulter: 40° Anteversion, leicht abduziert, 22° Innenrotation → Hände etwa 19 cm seitlich (Lenkradkranz)
                    if (seg.StartsWith("Oberarm")) return Quaternion.Euler(-40, 0, side * 6) * Quaternion.AngleAxis(-side * 22, upAxis);
                    // Hände am Lenkrad: Ellbogen gebeugt, Unterarm um die eigene Achse halb proniert (Handflächen zueinander).
                    // Nur 50°: Die Hand ist Teil des Unterarmsegments, stärkere Drehung verdrillt die Haut am Ellbogen.
                    if (seg.StartsWith("Unterarm")) return Quaternion.Euler(-55, 0, 0) * Quaternion.AngleAxis(-side * 50, upAxis);
                    return Quaternion.identity;
                case RagdollPose.Straddling:
                    if (seg.StartsWith("Oberschenkel")) return Quaternion.Euler(-75, 0, side * 14);
                    if (seg.StartsWith("Unterschenkel")) return Quaternion.Euler(70, 0, -side * 6);
                    if (seg.StartsWith("Oberarm")) return Quaternion.Euler(-62, 0, side * 7);
                    if (seg.StartsWith("Unterarm")) return Quaternion.Euler(-18, 0, 0) * Quaternion.AngleAxis(-side * 30, upAxis);
                    if (seg == "Abdomen") return Quaternion.Euler(14, 0, 0);
                    if (seg == "Thorax") return Quaternion.Euler(10, 0, 0);
                    return Quaternion.identity;
                case RagdollPose.Landing:
                    // Hüfte 20° gebeugt, Knie 35° gebeugt (Unterschenkel 15° nach hinten geneigt), Oberkörper leicht vor, Arme seitlich vorn
                    if (seg.StartsWith("Oberschenkel")) return Quaternion.Euler(-LandingHipFlex_deg, 0, 0);
                    if (seg.StartsWith("Unterschenkel")) return Quaternion.Euler(LandingKneeFlex_deg, 0, 0);
                    if (seg == "Abdomen") return Quaternion.Euler(8, 0, 0);
                    if (seg.StartsWith("Oberarm")) return Quaternion.Euler(-30, 0, side * 25);
                    if (seg.StartsWith("Unterarm")) return Quaternion.Euler(-30, 0, 0);
                    return Quaternion.identity;
                case RagdollPose.FallSitting:
                    // Hüfte 80° gebeugt, Knie 15° gebeugt — Beine nach vorn, das Gesäß ist der tiefste Punkt
                    if (seg.StartsWith("Oberschenkel")) return Quaternion.Euler(-FallSitHipFlex_deg, 0, 0);
                    if (seg.StartsWith("Unterschenkel")) return Quaternion.Euler(FallSitKneeFlex_deg, 0, 0);
                    if (seg.StartsWith("Oberarm")) return Quaternion.Euler(-25, 0, side * 30);
                    if (seg.StartsWith("Unterarm")) return Quaternion.Euler(-30, 0, 0);
                    return Quaternion.identity;
                default:
                    if (seg.StartsWith("Oberarm")) return Quaternion.Euler(0, 0, side * 4);
                    return Quaternion.identity;
            }
        }

        static Ragdoll BuildAnatomical(Vector3 hipCenter, Quaternion facing, RagdollPose pose, float H, float mass_kg, bool male,
                                       bool invertKneeFlexion, float headScale)
        {
            var data = AnatomyBuilder.Load();
            var h = data.Header;
            float k = H / h.modelHeight;
            var rd = new Ragdoll { Root = new GameObject("Ragdoll"), Height_m = H };
            rd.Root.transform.SetPositionAndRotation(hipCenter, facing);
            var T = rd.Root.transform;
            var heatMat = CrashPhysics.Mat(new Color(0.62f, 0.69f, 0.78f));

            int n = h.segments.Length;
            var rbs = new Rigidbody[n];
            var worldRot = new Quaternion[n];
            var anchorW = new Vector3[n];   // Gelenkanker (Welt): Drehpunkt des Gelenks zum Elternsegment
            var bones = new Transform[n];
            for (int i = 0; i < n; i++)
            {
                var s = h.segments[i];
                int p = string.IsNullOrEmpty(s.parent) ? -1 : data.SegmentIndex(s.parent);
                Vector3 joint = AnatomyBuilder.V(s.joint) * k, end = AnatomyBuilder.V(s.end) * k;
                Vector3 pos; Quaternion rot;
                Vector3 upAxis = (joint - end).normalized;
                // Drehpunkt des Gelenks: Knie auf der Epikondylenachse (body.bin „pivot“), sonst das Gelenk selbst
                Vector3 piv = s.pivot != null && s.pivot.Length == 3 ? AnatomyBuilder.V(s.pivot) * k : joint;
                if (p < 0) { pos = hipCenter; rot = facing * PoseRotation(pose, s.name, upAxis); }
                else
                {
                    Vector3 parentJoint = AnatomyBuilder.V(h.segments[p].joint) * k;
                    rot = worldRot[p] * PoseRotation(pose, s.name, upAxis);
                    pos = rbs[p].position + worldRot[p] * (piv - parentJoint) + rot * (joint - piv);   // Haltung um den Drehpunkt
                }
                worldRot[i] = rot;
                anchorW[i] = pos + rot * (piv - joint);
                var go = new GameObject(s.name);
                go.transform.SetParent(T, true);
                go.transform.SetPositionAndRotation(pos, rot);
                bones[i] = go.transform;

                // Kollisionsform in Ruhelage-Achsen (Segmentursprung = proximales Gelenk)
                Vector3 axis = end - joint;
                GameObject vis;
                // Unterhautfett über dem Bezugs-BMI macht die Segmente dicker (Kollider wie Haut, siehe BodyFatShape)
                float fat = (float)Anatomy.BodyFatShape.Extra_m(s.region ?? s.name, Core.BodyComposition.Bmi(mass_kg, H * 100), male);
                if (s.name.StartsWith("Hand") || s.name.StartsWith("Fuß")) fat *= 0.3f;
                if (s.capsule)
                {
                    float r = Mathf.Max(s.radius * k * 0.6f, s.radius * k + fat);
                    float len = axis.magnitude;
                    if (s.name.StartsWith("Unterschenkel") && data.SegmentIndex(s.name.Replace("Unterschenkel", "Fuß")) < 0) { axis += new Vector3(0, -(AnatomyBuilder.V(s.end).y - h.floorY) * k * 0.8f, 0); len = axis.magnitude; }
                    // Kapsel entlang der Segmentachse (Unterarm ist ~20° gegen die Senkrechte geneigt) — als Kind-Kollider,
                    // gehört weiter zum Rigidbody des Segments (Verbundkollider)
                    var cgo = new GameObject("Kollider");
                    cgo.transform.SetParent(go.transform, false);
                    cgo.transform.localPosition = axis / 2;
                    cgo.transform.localRotation = Quaternion.FromToRotation(Vector3.up, axis / len);
                    var c = cgo.AddComponent<CapsuleCollider>();
                    c.direction = 1;
                    c.radius = r;
                    c.height = len + r;
                    vis = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    vis.transform.SetParent(go.transform, false);
                    vis.transform.localPosition = axis / 2;
                    vis.transform.localRotation = Quaternion.FromToRotation(Vector3.up, axis.normalized);
                    vis.transform.localScale = new Vector3(2 * r, len / 2 + r * 0.5f, 2 * r);
                }
                else if (s.name == "Kopf")
                {
                    var c = go.AddComponent<SphereCollider>();
                    c.center = AnatomyBuilder.V(s.boxCenter) * k;
                    c.radius = Mathf.Max(s.boxSize[0], s.boxSize[2]) * 0.5f * k * 0.9f * headScale;
                    vis = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    vis.transform.SetParent(go.transform, false);
                    vis.transform.localPosition = c.center;
                    vis.transform.localScale = Vector3.one * c.radius * 2;
                }
                else
                {
                    var c = go.AddComponent<BoxCollider>();
                    c.center = AnatomyBuilder.V(s.boxCenter) * k;
                    c.size = AnatomyBuilder.V(s.boxSize) * k * 0.9f + new Vector3(2 * fat, 0, 2 * fat * (s.region == "Abdomen" ? 1.8f : 1f));
                    vis = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    vis.transform.SetParent(go.transform, false);
                    vis.transform.localPosition = c.center;
                    vis.transform.localScale = c.size;
                }
                Object.Destroy(vis.GetComponent<Collider>());
                var vr = vis.GetComponent<Renderer>();
                vr.sharedMaterial = heatMat;
                vr.enabled = false;
                rd.Heat[s.name] = vr;

                float frac = male ? s.massMale : s.massFemale;
                rbs[i] = Finish(rd, go, s.name, s.region, frac * mass_kg, keepRenderer: true);
                var sensor = rbs[i].GetComponent<CrashSensor>();
                sensor.SetModelFrame(go.transform, AnatomyBuilder.V(s.joint), AnatomyBuilder.V(s.end), k);
                sensor.ModelSegment = s.name;
            }

            // Fingerspitzen: Ende der Hand bzw. (ohne Handsegment) des Unterarms
            int fr = data.SegmentIndex("Hand rechts"), fl = data.SegmentIndex("Hand links");
            if (fr < 0) fr = data.SegmentIndex("Unterarm rechts");
            if (fl < 0) fl = data.SegmentIndex("Unterarm links");
            rd.HandTipRight = bones[fr].TransformPoint((AnatomyBuilder.V(h.segments[fr].end) - AnatomyBuilder.V(h.segments[fr].joint)) * k);
            rd.HandTipLeft = bones[fl].TransformPoint((AnatomyBuilder.V(h.segments[fl].end) - AnatomyBuilder.V(h.segments[fl].joint)) * k);

            // Schwerpunkt und Trägheit nach de Leva 1996 (vor den Gelenken: die Steifigkeit der Anschläge hängt davon ab)
            ApplyInertia(data, rbs, k, male);

            // Ober- und Unterschenkel teilen: Knie und Sprunggelenk hängen am distalen Teil (fertig in FinishShafts, die Steifigkeit der
            // Gelenkanschläge richtet sich nach der Trägheit des ganzen Segments)
            var boneModel = LoadBoneModel();
            var far = new Rigidbody[n];
            if (boneModel != null)
                for (int i = 0; i < n; i++)
                {
                    var sh = boneModel.Shaft(h.segments[i].name);
                    if (sh != null && h.segments[i].capsule) far[i] = SplitShaft(rd, rbs[i], sh, (AnatomyBuilder.V(h.segments[i].end) - AnatomyBuilder.V(h.segments[i].joint)) * k, H);
                }

            // Gelenke: Anker am Segmentursprung, Beugeachse = Querachse des Körpers. Grenzen aus dem Bewegungsumfang
            // (joint_ranges.json) ab der anatomischen Stellung beim Anlegen; ohne Datei die festen Werte unten
            var ranges = LoadJointRanges();
            for (int i = 0; i < n; i++)
            {
                var s = h.segments[i];
                if (string.IsNullOrEmpty(s.parent)) continue;
                int pi = data.SegmentIndex(s.parent);
                var parent = far[pi] != null ? far[pi] : rbs[pi];
                ConfigurableJoint j;
                // Halswirbelsäule in zwei Gelenken: oberes Gelenk C0/C1 = Kopfgelenke C0–C2, unteres C7/T1 = C2–T1
                // (Bewegungsumfang in joint_ranges.json, die Zahlen hier gelten nur ohne Datei). Kräfte am oberen Gelenk =
                // Hinterhauptskondylen wie die obere Halsmessdose des Hybrid III (Nij).
                if (s.name == "Kopf" && h.segments[data.SegmentIndex(s.parent)].name == "Hals")
                    j = rd.NeckJoint = Joint(rbs[i], parent, anchorW[i], T, 10f, 10f, 4.75f, 38.3f, 15, range: JointRange.Entry(ranges, s.name), male: male, invert: invertKneeFlexion, segment: s.name);
                else if (s.name == "Hals") j = rd.LowerNeckJoint = Joint(rbs[i], parent, anchorW[i], T, 38.65f, 38.65f, 29.55f, 11.6f, 15, range: JointRange.Entry(ranges, s.name), male: male, invert: invertKneeFlexion, segment: s.name);
                else if (s.name == "Kopf") j = rd.NeckJoint = Joint(rbs[i], parent, anchorW[i], T, 45, 45, 40, 30, 15, range: JointRange.Entry(ranges, s.name), male: male, invert: invertKneeFlexion, segment: s.name);
                else if (s.name == "Abdomen" || s.name == "Thorax") j = Joint(rbs[i], parent, anchorW[i], T, 25, 25, 20, 20, 75, range: JointRange.Entry(ranges, s.name), male: male, invert: invertKneeFlexion, segment: s.name);
                else if (s.name.StartsWith("Oberarm")) j = Joint(rbs[i], parent, anchorW[i], T, 100, 100, 80, 80, 5, range: JointRange.Entry(ranges, s.name), male: male, invert: invertKneeFlexion, segment: s.name);
                else if (s.name.StartsWith("Unterarm")) j = Joint(rbs[i], parent, anchorW[i], T, 130, 130, 10, 10, 2.5f, range: JointRange.Entry(ranges, s.name), male: male, invert: invertKneeFlexion, segment: s.name);
                else if (s.name.StartsWith("Oberschenkel")) j = Joint(rbs[i], parent, anchorW[i], T, 100, 100, 30, 40, 10, range: JointRange.Entry(ranges, s.name), male: male, invert: invertKneeFlexion, segment: s.name);
                else if (s.name.StartsWith("Hand"))
                {
                    // Handgelenk mit eigenen Achsen (Beugung zur Handfläche, Seitwärts = Radial-/Ulnarabduktion), aus body.bin
                    Vector3? fa = null, sa = null; int abd = 0;
                    if (s.flexAxis != null && s.flexAxis.Length == 3 && s.secondAxis != null && s.secondAxis.Length == 3)
                    {
                        fa = rbs[i].rotation * AnatomyBuilder.V(s.flexAxis); sa = rbs[i].rotation * AnatomyBuilder.V(s.secondAxis);
                        if (s.radialAxis != null && s.radialAxis.Length == 3)
                        {
                            // positive Seitwärtsdrehung (rechte Hand um die Handflächennormale) zur Speiche hin = Radialabduktion
                            Vector3 d = (AnatomyBuilder.V(s.end) - AnatomyBuilder.V(s.joint)).normalized;
                            abd = Vector3.Dot(Vector3.Cross(AnatomyBuilder.V(s.secondAxis), d), AnatomyBuilder.V(s.radialAxis)) >= 0 ? 1 : -1;
                        }
                    }
                    j = Joint(rbs[i], parent, anchorW[i], T, 70, 70, 30, 5, 1.25f, range: JointRange.Entry(ranges, s.name), male: male, segment: s.name,
                              flexAxis: fa, sideAxis: sa, abdSign: abd);
                }
                else if (s.name.StartsWith("Fuß")) j = Joint(rbs[i], parent, anchorW[i], T, 50, 15, 20, 10, 7.5f, range: JointRange.Entry(ranges, s.name), male: male, segment: s.name);
                else j = Joint(rbs[i], parent, anchorW[i], T, invertKneeFlexion ? 140 : 5, invertKneeFlexion ? 5 : 140, 5, 5, 7.5f, hingeFromStraight: true, range: JointRange.Entry(ranges, s.name), male: male, invert: invertKneeFlexion, segment: s.name);
                if (s.name == "Oberschenkel rechts") rd.HipJointRight = j;
                if (s.name == "Oberschenkel links") rd.HipJointLeft = j;
                if (s.name == "Fuß rechts") rd.AnkleJointRight = j;
                if (s.name == "Fuß links") rd.AnkleJointLeft = j;
                if (s.name == "Unterschenkel rechts") rd.KneeJointRight = j;
                if (s.name == "Unterschenkel links") rd.KneeJointLeft = j;
                if (s.name == "Abdomen") rd.LumbarJoint = j;
                if (s.name == "Oberarm rechts") rd.ShoulderJointRight = j;
                if (s.name == "Oberarm links") rd.ShoulderJointLeft = j;
            }

            FinishShafts(rd, boneModel);
            if (boneModel != null)
                for (int i = 0; i < n; i++)
                {
                    var cs = boneModel.Column(h.segments[i].name);
                    var cj = cs != null ? rbs[i].GetComponent<ConfigurableJoint>() : null;
                    if (cj == null) continue;
                    var column = new BoneColumn { Spec = cs, Segment = h.segments[i].name, Joint = cj, Child = rbs[i], Parent = cj.connectedBody, Law = new AxialColumn(cs) };
                    column.Init(); rd.Columns.Add(column);
                }

            // Brustbein vor dem Thorax (Brustkorbdeflexion)
            var thoraxSeg = h.segments[data.SegmentIndex("Thorax")];
            var thorax = rbs[data.SegmentIndex("Thorax")];
            Vector3 bc = AnatomyBuilder.V(thoraxSeg.boxCenter) * k, bs = AnatomyBuilder.V(thoraxSeg.boxSize) * k * 0.9f;
            AddSternumAt(rd, thorax, thorax.transform.TransformPoint(bc + new Vector3(0, 0.05f * bs.y, bs.z / 2 + 0.012f)), T, 0.32f * bs.x, 0.6f * bs.y);
            var sternumSensor = rd.Sternum.GetComponent<CrashSensor>();   // Kontakte am Brustbein zählen für den Thorax
            sternumSensor.SetModelFrame(thorax.transform, AnatomyBuilder.V(thoraxSeg.joint), AnatomyBuilder.V(thoraxSeg.end), k);
            sternumSensor.ModelSegment = "Thorax";

            // Selbstkollisionen: Nachbarsegmente (durch ein Gelenk verbunden) und Teile, die sich schon in der Ausgangshaltung
            // überlappen, ignorieren — sonst sprengt es das Ragdoll. Alle anderen Paare stoßen sich ab, damit z. B. Arme nicht
            // durch den Rumpf und Beine nicht durcheinander gleiten.
            var cols = rd.Root.GetComponentsInChildren<Collider>();
            var linked = new HashSet<(Rigidbody, Rigidbody)>();
            foreach (var cj in rd.Root.GetComponentsInChildren<ConfigurableJoint>())
            {
                Rigidbody self = Whole(rd, cj.GetComponent<Rigidbody>()), other = Whole(rd, cj.connectedBody);
                linked.Add((self, other)); linked.Add((other, self));
            }
            int ignored = 0;
            for (int a = 0; a < cols.Length; a++)
                for (int b = a + 1; b < cols.Length; b++)
                {
                    Rigidbody ra = cols[a].attachedRigidbody, rb = cols[b].attachedRigidbody;
                    if (ra == rb) continue;
                    bool overlap = Physics.ComputePenetration(cols[a], cols[a].transform.position, cols[a].transform.rotation,
                                                              cols[b], cols[b].transform.position, cols[b].transform.rotation, out _, out _);
                    ra = Whole(rd, ra); rb = Whole(rd, rb);
                    if (ra == rb || linked.Contains((ra, rb)) || overlap) { Physics.IgnoreCollision(cols[a], cols[b]); ignored++; }
                }
            Debug.Log($"[Ragdoll] {cols.Length} Kollider, {ignored} Paare ignoriert (Gelenknachbarn oder Startüberlappung)");

            // Haut an die Segmente binden
            // Haut-Shader (Streuung, Poren) auch am Ragdoll — er zeigt die Hautschäden (SkinDamage) schon während der Wiedergabe
            rd.Skin = AnatomyBuilder.BuildSkinForBones(T, bones, k, AnatomyBuilder.SkinMaterial(new Color(0.86f, 0.67f, 0.55f)), CrashPhysics.Mat(new Color(0.12f, 0.15f, 0.22f)),
                                                       Core.BodyComposition.Bmi(mass_kg, H * 100), male);
            // Augen, Haar und Unterhose wie im Schockraum (Haar mit weniger Schalen: hier zählt die Bildrate)
            PatientDress.Add(rd.Skin, data, data.Meshes.Find(m => m.Info.layer == "skin"), k, 9);
            SoftShoulder(rd.ShoulderJointRight); SoftShoulder(rd.ShoulderJointLeft);
            rd.Passive = PassiveJointDriver.Create(rd, ranges);
            rd.Chest = ThoraxDriver.Create(rd);
            AddLigaments(rd, data, rbs, far, k);
            return rd;
        }

        static SegmentInertiaFile _inertia; static bool _inertiaTried;

        /// <summary>
        /// Schwerpunkt und Hauptträgheitsmomente je Segment aus segment_inertia.json (de Leva 1996, Tabelle 4) statt aus den
        /// Kollidern (gleichmäßige Dichte). Segmente ohne Eintrag (Hals) behalten die Werte aus dem Kollider.
        /// Segmentrahmen = Modellachsen in Ruhelage, Ursprung am Gelenk.
        /// </summary>
        static void ApplyInertia(AnatomyData data, Rigidbody[] rbs, float k, bool male)
        {
            if (!_inertiaTried)
            {
                _inertiaTried = true;
                string path = System.IO.Path.Combine(Data.InjuryDatabase.Root, "segment_inertia.json");
                try { if (System.IO.File.Exists(path)) _inertia = JsonUtility.FromJson<SegmentInertiaFile>(System.IO.File.ReadAllText(path)); }
                catch (System.Exception e) { Debug.LogWarning("[Ragdoll] segment_inertia.json nicht lesbar: " + e.Message); }
            }
            if (_inertia == null) { Debug.Log("[Ragdoll] keine segment_inertia.json — Trägheit aus den Kollidern"); return; }
            var h = data.Header;
            var log = new System.Text.StringBuilder("[Ragdoll] Trägheit nach de Leva (kg·m², quer/längs/sagittal): ");
            for (int i = 0; i < rbs.Length; i++)
            {
                var e = _inertia.Get(h.segments[i].name);
                if (e == null || rbs[i] == null) continue;
                var rb = rbs[i];
                var sx = male ? e.male : e.female;
                var p = SegmentInertia.Principal(e, male, rb.mass, k);
                Vector3 trv = AnatomyBuilder.V(e.axisTransverse), lon = AnatomyBuilder.V(e.axisLongitudinal);
                Vector3 sag = Vector3.Cross(trv, lon);
                rb.centerOfMass = (AnatomyBuilder.V(sx.com) - AnatomyBuilder.V(h.segments[i].joint)) * k;
                rb.inertiaTensorRotation = Quaternion.LookRotation(sag, lon);   // lokal x = quer, y = längs, z = sagittal
                rb.inertiaTensor = new Vector3((float)p[0], (float)p[1], (float)p[2]);
                log.Append($"{h.segments[i].name} {p[0]:0.0000}/{p[1]:0.0000}/{p[2]:0.0000}; ");
            }
            Debug.Log(log.ToString());
        }

        /// <summary>Trägheitsmoment des Körpers um eine Achse (Welt) durch einen Punkt (Welt): Schwerpunktsanteil + Steiner.</summary>
        static float InertiaAbout(Rigidbody rb, Vector3 axisW, Vector3 pointW)
        {
            Vector3 a = axisW.normalized;
            Vector3 v = Quaternion.Inverse(rb.rotation * rb.inertiaTensorRotation) * a;
            Vector3 I = rb.inertiaTensor;
            float own = I.x * v.x * v.x + I.y * v.y * v.y + I.z * v.z * v.z;
            Vector3 r = rb.worldCenterOfMass - pointW;
            float dPerp2 = (r - Vector3.Dot(r, a) * a).sqrMagnitude;
            return own + rb.mass * dPerp2;
        }

        static BoneModelFile _bones; static bool _bonesTried;

        /// <summary>Bruchverhalten der Knochen (bone_model.json); null ohne Datei — dann bleiben alle Segmente ganz und starr.</summary>
        public static BoneModelFile LoadBoneModel()
        {
            if (_bonesTried) return _bones;
            _bonesTried = true;
            string path = System.IO.Path.Combine(Data.InjuryDatabase.Root, "bone_model.json");
            try { if (System.IO.File.Exists(path)) _bones = JsonUtility.FromJson<BoneModelFile>(System.IO.File.ReadAllText(path)); }
            catch (System.Exception e) { Debug.LogWarning("[Ragdoll] bone_model.json nicht lesbar: " + e.Message); }
            return _bones;
        }

        static Rigidbody Whole(Ragdoll rd, Rigidbody rb) { var o = rd.Owner(rb); return o != null ? o : rb; }

        /// <summary>Distalen Teil eines Röhrenknochens anlegen: gleiche Lage wie das Segment, Kapsel an der Bruchstelle geteilt.</summary>
        static Rigidbody SplitShaft(Ragdoll rd, Rigidbody near, ShaftSpec spec, Vector3 axis, float height_m)
        {
            var col = near.GetComponentInChildren<CapsuleCollider>();
            if (col == null || col.transform == near.transform) return null;
            float len = axis.magnitude, r = col.radius, at = (float)spec.fraction * len;
            var go = new GameObject(near.name + " (distal)");
            go.transform.SetParent(rd.Root.transform, true);
            go.transform.SetPositionAndRotation(near.transform.position, near.transform.rotation);
            // Enden der ganzen Kapsel: r/2 über die Gelenke hinaus; die Halbkugeln an der Bruchstelle überlappen
            var cg = Object.Instantiate(col.gameObject, go.transform, false);
            cg.name = col.gameObject.name;
            Place(col, axis / len, -r / 2, at + r); Place(cg.GetComponent<CapsuleCollider>(), axis / len, at - r, len + r / 2);
            var rb = go.AddComponent<Rigidbody>();
            rb.interpolation = near.interpolation; rb.collisionDetectionMode = near.collisionDetectionMode;
            rb.solverIterations = near.solverIterations; rb.solverVelocityIterations = near.solverVelocityIterations; rb.maxAngularVelocity = near.maxAngularVelocity;
            rb.centerOfMass = axis * (float)(1 + spec.fraction) / 2;
            var sensor = near.GetComponent<CrashSensor>();
            go.AddComponent<SensorRelay>().Target = sensor;
            sensor.Far = rb; sensor.Length_m = len + r;
            rd.Shafts.Add(new BoneShaft { Segment = near.name, Spec = spec, Near = near, Far = rb, Dir = axis / len, Length_m = len, Pivot_m = at });
            return rb;
        }

        static void Place(CapsuleCollider c, Vector3 dir, float from, float to)
        {
            c.transform.localPosition = dir * ((from + to) / 2);
            c.height = Mathf.Max(to - from, 2 * c.radius);
        }

        /// <summary>Masse, Schwerpunkt und Trägheit auf beide Teile verteilen und sie starr verbinden.</summary>
        static void FinishShafts(Ragdoll rd, BoneModelFile model)
        {
            foreach (var s in rd.Shafts)
            {
                Vector3 com = s.Near.centerOfMass, t = s.Near.inertiaTensor; var q = s.Near.inertiaTensorRotation;
                float along = Vector3.Dot(com, s.Dir); Vector3 off = com - along * s.Dir;
                // Hauptachse längs des Knochens ist lokal y (ApplyInertia)
                var p = ShaftSplit.Of(s.Near.mass, s.Length_m, along, (t.x + t.z) / 2, t.y, s.Spec.fraction);
                float kx = 2 * t.x / (t.x + t.z), kz = 2 * t.z / (t.x + t.z);
                Set(s.Near, p.Mass1, off + (float)p.At1 * s.Dir, q, p.Across1, p.Along1, kx, kz);
                Set(s.Far, p.Mass2, off + (float)p.At2 * s.Dir, q, p.Across2, p.Along2, kx, kz);
                s.Load = new ShaftLoad(s.Spec.Tolerance_Nm(rd.Height_m)); s.Stiffness_Nm_rad = (float)s.Spec.Stiffness_Nm_rad(rd.Height_m);
                var j = s.Far.gameObject.AddComponent<ConfigurableJoint>();
                j.connectedBody = s.Near;
                j.anchor = s.PivotLocal;
                j.axis = Vector3.right; j.secondaryAxis = Vector3.forward;
                j.xMotion = j.yMotion = j.zMotion = j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Locked;
                j.projectionMode = JointProjectionMode.PositionAndRotation; j.projectionDistance = 0.02f; j.projectionAngle = 5;
                j.enablePreprocessing = false;
                s.Joint = j;
                var flesh = model.Flesh(s.Segment);
                if (flesh != null) { rd.Flesh.Add(new FleshMass(s.Near, flesh, s.Dir)); rd.Flesh.Add(new FleshMass(s.Far, flesh, s.Dir)); }
            }
        }

        static void Set(Rigidbody rb, double mass, Vector3 com, Quaternion axes, double across, double along, float kx, float kz)
        {
            rb.mass = (float)mass; rb.centerOfMass = com; rb.inertiaTensorRotation = axes;
            rb.inertiaTensor = new Vector3((float)across * kx, (float)along, (float)across * kz);
        }

        static LigamentGeometryFile _ligGeo; static bool _ligTried;

        /// <summary>Bänder mit Kraftkriterium anlegen (ligaments.json + tissues.json); fehlt eine Datei, bleibt die Liste leer und
        /// die Kniewinkel bzw. die Inversion sind das Kriterium (unlessMetric in injury_risk.json).</summary>
        static void AddLigaments(Ragdoll rd, AnatomyData data, Rigidbody[] rbs, Rigidbody[] far, float k)
        {
            if (!_ligTried)
            {
                _ligTried = true;
                string path = System.IO.Path.Combine(Data.InjuryDatabase.Root, "ligaments.json");
                try { if (System.IO.File.Exists(path)) _ligGeo = JsonUtility.FromJson<LigamentGeometryFile>(System.IO.File.ReadAllText(path)); }
                catch (System.Exception e) { Debug.LogWarning("[Ragdoll] ligaments.json nicht lesbar: " + e.Message); }
            }
            var specs = LigamentMechanics.Specs(_ligGeo, Anatomy.AnatomyPatient.Tissues);
            var h = data.Header;
            foreach (var sp in specs)
            {
                int pi = data.SegmentIndex(sp.Geometry.parentSegment), ci = data.SegmentIndex(sp.Geometry.childSegment);
                if (pi < 0 || ci < 0) continue;
                Vector3 pj = AnatomyBuilder.V(h.segments[pi].joint), cj = AnatomyBuilder.V(h.segments[ci].joint);
                rd.Ligaments.Add(new RagdollLigament
                {
                    Spec = sp, Parent = far[pi] != null ? far[pi] : rbs[pi], Child = rbs[ci],   // Bänder setzen gelenknah an
                    // Segmentrahmen = Modellachsen in Ruhelage, Ursprung am Gelenk (wie die Fingerspitzen oben)
                    ParentLocal = (AnatomyBuilder.V(sp.Geometry.parentPoint) - pj) * k,
                    ChildLocal = (AnatomyBuilder.V(sp.Geometry.childPoint) - cj) * k,
                    ReferenceLength_m = sp.Geometry.referenceLength * k,
                    Joint = rbs[ci].GetComponent<ConfigurableJoint>()
                });
            }
            if (specs.Count == 0) Debug.Log("[Ragdoll] keine Bänder mit Kraftkriterium (ligaments.json oder tissues.json fehlt)");
        }

        /// <summary>Ragdoll aus Grundkörpern (ohne anatomy/body.bin).</summary>
        public static Ragdoll BuildPrimitive(Vector3 hipCenter, Quaternion facing, RagdollPose pose, float height_m, float mass_kg, bool male,
                                             bool invertKneeFlexion = false, float headScale = 1f)
        {
            var rdp = BuildPrimitiveCore(hipCenter, facing, pose, height_m, mass_kg, male, invertKneeFlexion, headScale);
            foreach (var kv in rdp.Segments) rdp.Heat[kv.Key] = kv.Value.GetComponent<Renderer>();
            return rdp;
        }

        // Massenanteile am Körpergewicht (de Leva 1996): Kopf, Rumpf oben/mitte/unten, Oberarm, Unterarm+Hand, Oberschenkel, Unterschenkel+Fuß
        static readonly float[] MaleMass   = { 0.0694f, 0.1596f, 0.1633f, 0.1117f, 0.0271f, 0.0162f + 0.0061f, 0.1416f, 0.0433f + 0.0137f };
        static readonly float[] FemaleMass = { 0.0668f, 0.1545f, 0.1465f, 0.1247f, 0.0255f, 0.0138f + 0.0056f, 0.1478f, 0.0481f + 0.0129f };

        /// <summary>
        /// VERIFY in Unity: Vorzeichen der Kniebeugung im ConfigurableJoint. Wenn die Knie nach hinten durchknicken,
        /// im CrashRig „Invert Knee Flexion“ umschalten.
        /// </summary>
        static Ragdoll BuildPrimitiveCore(Vector3 hipCenter, Quaternion facing, RagdollPose pose, float height_m, float mass_kg, bool male,
                                          bool invertKneeFlexion, float headScale)
        {
            float H = height_m;
            var m = male ? MaleMass : FemaleMass;
            var rd = new Ragdoll { Root = new GameObject("Ragdoll") };
            rd.Root.transform.SetPositionAndRotation(hipCenter, facing);
            var T = rd.Root.transform;
            System.Func<Vector3, Vector3> P = local => T.TransformPoint(local);

            // ---- Schlüsselpunkte (lokal, relativ zur Hüftmitte)
            float hipX = 0.055f * H;
            float shoulderY = 0.27f * H, shoulderX = 0.13f * H;
            float thigh = 0.245f * H, shank = 0.27f * H;
            Vector3 hipR = new Vector3(hipX, 0, 0), hipL = new Vector3(-hipX, 0, 0);
            Vector3 kneeR, kneeL, footR, footL, elbowR, elbowL, handR, handL;
            Vector3 shR = new Vector3(shoulderX, shoulderY, 0), shL = new Vector3(-shoulderX, shoulderY, 0);
            switch (pose)
            {
                case RagdollPose.Standing:
                    kneeR = new Vector3(hipX, -thigh, 0); footR = new Vector3(hipX, -thigh - shank, 0);
                    elbowR = new Vector3(shoulderX + 0.01f * H, shoulderY - 0.186f * H, 0); handR = new Vector3(shoulderX + 0.015f * H, shoulderY - 0.42f * H, 0);
                    break;
                case RagdollPose.Straddling: // Motorrad: Knie nach außen, Hände am Lenker
                    kneeR = new Vector3(hipX + 0.06f * H, -0.03f * H, thigh * 0.95f); footR = new Vector3(hipX + 0.07f * H, -0.03f * H - shank * 0.9f, thigh * 0.95f - 0.05f * H);
                    elbowR = new Vector3(shoulderX + 0.02f * H, shoulderY - 0.12f * H, 0.12f * H); handR = new Vector3(shoulderX + 0.06f * H, shoulderY - 0.13f * H, 0.33f * H);
                    break;
                case RagdollPose.Landing:
                case RagdollPose.FallSitting:
                {
                    bool land = pose == RagdollPose.Landing;
                    float hip = (land ? LandingHipFlex_deg : FallSitHipFlex_deg) * Mathf.Deg2Rad;
                    float shankTilt = (land ? LandingKneeFlex_deg - LandingHipFlex_deg : FallSitKneeFlex_deg - FallSitHipFlex_deg) * Mathf.Deg2Rad; // > 0: nach hinten
                    kneeR = new Vector3(hipX, -thigh * Mathf.Cos(hip), thigh * Mathf.Sin(hip));
                    footR = kneeR + new Vector3(0, -shank * Mathf.Cos(shankTilt), -shank * Mathf.Sin(shankTilt));
                    elbowR = new Vector3(shoulderX + 0.05f * H, shoulderY - 0.15f * H, 0.08f * H); handR = new Vector3(shoulderX + 0.08f * H, shoulderY - 0.30f * H, 0.20f * H);
                    break;
                }
                default: // Sitzend: Oberschenkel waagerecht, Unterschenkel senkrecht, Hände Richtung Lenkrad
                    kneeR = new Vector3(hipX, 0, thigh); footR = new Vector3(hipX, -shank, thigh + 0.02f * H);
                    elbowR = new Vector3(shoulderX + 0.01f * H, shoulderY - 0.15f * H, 0.07f * H); handR = new Vector3(shoulderX - 0.01f * H, shoulderY - 0.17f * H, 0.22f * H);
                    break;
            }
            kneeL = Mirror(kneeR); footL = Mirror(footR); elbowL = Mirror(elbowR); handL = Mirror(handR);
            rd.HandTipRight = P(handR); rd.HandTipLeft = P(handL);

            // ---- Rumpf (aufrecht, Boxen) und Kopf
            float pelvisTop = 0.07f * H, abdomenTop = 0.17f * H;
            var becken  = Box(rd, "Becken", "Becken", P(new Vector3(0, (pelvisTop - 0.02f * H) / 2, 0)), T.rotation, new Vector3(0.19f * H, pelvisTop + 0.02f * H, 0.11f * H), m[3] * mass_kg);
            var abdomen = Box(rd, "Abdomen", "Abdomen", P(new Vector3(0, (pelvisTop + abdomenTop) / 2, 0)), T.rotation, new Vector3(0.16f * H, abdomenTop - pelvisTop, 0.10f * H), m[2] * mass_kg);
            var thorax  = Box(rd, "Thorax", "Thorax", P(new Vector3(0, (abdomenTop + shoulderY + 0.015f * H) / 2, 0)), T.rotation, new Vector3(0.18f * H, shoulderY + 0.015f * H - abdomenTop, 0.11f * H), m[1] * mass_kg);
            var kopf    = Sphere(rd, "Kopf", "Kopf", P(new Vector3(0, shoulderY + 0.09f * H, 0)), 0.062f * H * headScale, m[0] * mass_kg);

            // ---- Gliedmaßen (Kapseln)
            var oaR = Capsule(rd, "Oberarm rechts", "Arm rechts", P(shR), P(elbowR), 0.026f * H, m[4] * mass_kg);
            var oaL = Capsule(rd, "Oberarm links", "Arm links", P(shL), P(elbowL), 0.026f * H, m[4] * mass_kg);
            var uaR = Capsule(rd, "Unterarm rechts", "Arm rechts", P(elbowR), P(handR), 0.021f * H, m[5] * mass_kg);
            var uaL = Capsule(rd, "Unterarm links", "Arm links", P(elbowL), P(handL), 0.021f * H, m[5] * mass_kg);
            var osR = Capsule(rd, "Oberschenkel rechts", "Oberschenkel rechts", P(hipR), P(kneeR), 0.042f * H, m[6] * mass_kg);
            var osL = Capsule(rd, "Oberschenkel links", "Oberschenkel links", P(hipL), P(kneeL), 0.042f * H, m[6] * mass_kg);
            var usR = Capsule(rd, "Unterschenkel rechts", "Unterschenkel rechts", P(kneeR), P(footR), 0.03f * H, m[7] * mass_kg);
            var usL = Capsule(rd, "Unterschenkel links", "Unterschenkel links", P(kneeL), P(footL), 0.03f * H, m[7] * mass_kg);

            // ---- Gelenke (Winkel in Grad; X = Beugung um die Querachse des Körpers; Bewegungsumfang aus joint_ranges.json)
            var ranges = LoadJointRanges();
            rd.LumbarJoint = Joint(abdomen, becken, P(new Vector3(0, pelvisTop, 0)), T, 25, 25, 20, 20, 75, range: JointRange.Entry(ranges, "Abdomen"), male: male, invert: invertKneeFlexion, segment: "Abdomen");
            Joint(thorax, abdomen, P(new Vector3(0, abdomenTop, 0)), T, 25, 25, 20, 20, 75, range: JointRange.Entry(ranges, "Thorax"), male: male, invert: invertKneeFlexion, segment: "Thorax");
            rd.NeckJoint = Joint(kopf, thorax, P(new Vector3(0, shoulderY + 0.02f * H, 0)), T, 45, 45, 40, 30, 15, range: JointRange.Entry(ranges, "Kopf"), male: male, invert: invertKneeFlexion, segment: "Kopf");
            rd.ShoulderJointRight = Joint(oaR, thorax, P(shR), T, 100, 100, 80, 80, 5, range: JointRange.Entry(ranges, "Oberarm rechts"), male: male, invert: invertKneeFlexion, segment: "Oberarm rechts");
            rd.ShoulderJointLeft = Joint(oaL, thorax, P(shL), T, 100, 100, 80, 80, 5, range: JointRange.Entry(ranges, "Oberarm links"), male: male, invert: invertKneeFlexion, segment: "Oberarm links");
            Joint(uaR, oaR, P(elbowR), T, 130, 130, 10, 10, 2.5f, range: JointRange.Entry(ranges, "Unterarm rechts"), male: male, invert: invertKneeFlexion, segment: "Unterarm rechts");
            Joint(uaL, oaL, P(elbowL), T, 130, 130, 10, 10, 2.5f, range: JointRange.Entry(ranges, "Unterarm links"), male: male, invert: invertKneeFlexion, segment: "Unterarm links");
            rd.HipJointRight = Joint(osR, becken, P(hipR), T, 100, 100, 30, 40, 10, range: JointRange.Entry(ranges, "Oberschenkel rechts"), male: male, invert: invertKneeFlexion, segment: "Oberschenkel rechts");
            rd.HipJointLeft = Joint(osL, becken, P(hipL), T, 100, 100, 30, 40, 10, range: JointRange.Entry(ranges, "Oberschenkel links"), male: male, invert: invertKneeFlexion, segment: "Oberschenkel links");
            float kneeLow = invertKneeFlexion ? 140 : 5, kneeHigh = invertKneeFlexion ? 5 : 140;
            rd.KneeJointRight = Joint(usR, osR, P(kneeR), T, kneeLow, kneeHigh, 5, 5, 7.5f, hingeFromStraight: true, range: JointRange.Entry(ranges, "Unterschenkel rechts"), male: male, invert: invertKneeFlexion, segment: "Unterschenkel rechts");
            rd.KneeJointLeft = Joint(usL, osL, P(kneeL), T, kneeLow, kneeHigh, 5, 5, 7.5f, hingeFromStraight: true, range: JointRange.Entry(ranges, "Unterschenkel links"), male: male, invert: invertKneeFlexion, segment: "Unterschenkel links");
            AddSternum(rd, thorax, T, H, (shoulderY + 0.015f * H - abdomenTop));
            SoftShoulder(rd.ShoulderJointRight); SoftShoulder(rd.ShoulderJointLeft);
            rd.Passive = PassiveJointDriver.Create(rd, ranges);
            rd.Chest = ThoraxDriver.Create(rd);
            return rd;
        }

        // Brustkorb als Feder-Dämpfer zwischen Sternum und Wirbelsäule (ThoraxModel: Lobdell 1973, an Kent 2004 angepasst): Unity hält die
        // erste Feder und die Dämpfung (Wert setzt ThoraxDriver je Tempo), zweite Feder und Maxwell-Glied gibt
        // ThoraxDriver. Harter Anschlag 12 cm (52 % der Brusttiefe) bleibt Annahme;
        // 9 cm lagen unter der 50-%-Schwelle schwerer Verletzungen (Kent & Patrie: 41,7 % = 95 mm mit 35 J.).
        public const float ChestStiffness_N_per_m = (float)ThoraxModel.PrimaryStiffness_N_per_m,
                           ChestDamping_Ns_per_m = (float)ThoraxModel.DampingCoefficient,
                           SternumMass_kg = (float)ThoraxModel.SternumMass_kg;
        public const float MaxChestDeflection_m = 0.12f;

        static void AddSternum(Ragdoll rd, Rigidbody thorax, Transform body, float H, float thoraxHeight)
        {
            float depth = 0.11f * H;
            Vector3 pos = thorax.position + body.forward * (depth / 2 + 0.012f) + body.up * 0.05f * thoraxHeight;
            AddSternumAt(rd, thorax, pos, body, 0.12f * H, 0.7f * thoraxHeight);
        }

        static void AddSternumAt(Ragdoll rd, Rigidbody thorax, Vector3 pos, Transform body, float width, float height)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Sternum";
            go.transform.SetPositionAndRotation(pos, body.rotation);
            go.transform.localScale = new Vector3(width, height, 0.02f);
            var rb = Finish(rd, go, "Sternum", "Thorax", SternumMass_kg);
            if (AnatomyBuilder.Available) go.GetComponent<Renderer>().enabled = false; // unter der Haut
            rd.Sternum = rb;
            rd.SternumRestOffset = Vector3.Dot(pos - thorax.position, body.forward);

            var j = go.AddComponent<ConfigurableJoint>();
            j.connectedBody = thorax;
            j.autoConfigureConnectedAnchor = true;
            j.anchor = Vector3.zero;
            j.axis = go.transform.InverseTransformDirection(body.right);
            j.secondaryAxis = go.transform.InverseTransformDirection(body.up); // Gelenk-z = vorn/hinten
            j.xMotion = j.yMotion = ConfigurableJointMotion.Locked;
            j.zMotion = ConfigurableJointMotion.Limited;
            j.linearLimit = new SoftJointLimit { limit = MaxChestDeflection_m }; // harter Anschlag: Rippen bis zur Wirbelsäule
            j.zDrive = new JointDrive { positionSpring = ChestStiffness_N_per_m, positionDamper = ChestDamping_Ns_per_m, maximumForce = float.MaxValue };
            j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Locked;
            j.enablePreprocessing = false;
        }

        static Vector3 Mirror(Vector3 v) => new Vector3(-v.x, v.y, v.z);

        static Rigidbody Box(Ragdoll rd, string name, string region, Vector3 center, Quaternion rot, Vector3 size, float mass)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetPositionAndRotation(center, rot);
            go.transform.localScale = size;
            return Finish(rd, go, name, region, mass);
        }

        static Rigidbody Sphere(Ragdoll rd, string name, string region, Vector3 center, float radius, float mass)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.transform.position = center;
            go.transform.localScale = Vector3.one * radius * 2;
            return Finish(rd, go, name, region, mass);
        }

        static Rigidbody Capsule(Ragdoll rd, string name, string region, Vector3 a, Vector3 b, float radius, float mass)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Vector3 dir = b - a;
            go.transform.SetPositionAndRotation((a + b) / 2, Quaternion.FromToRotation(Vector3.up, dir.normalized));
            go.transform.localScale = new Vector3(radius * 2, dir.magnitude / 2, radius * 2);
            return Finish(rd, go, name, region, mass);
        }

        static Rigidbody Finish(Ragdoll rd, GameObject go, string name, string region, float mass, bool keepRenderer = false)
        {
            go.name = name;
            go.transform.SetParent(rd.Root.transform, true);
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.solverIterations = 30;
            rb.solverVelocityIterations = 15;
            rb.maxAngularVelocity = Ragdoll.MaxSpin_rad_s;
            var sensor = go.AddComponent<CrashSensor>();
            sensor.Configure(region, rd.Root.transform);
            rd.Segments[name] = rb;
            rd.Sensors.Add(sensor);
            var r = keepRenderer ? null : go.GetComponent<Renderer>();
            if (r) r.material = CrashPhysics.Mat(new Color(0.62f, 0.69f, 0.78f));
            return rb;
        }

        /// <summary>
        /// Schultergürtel gibt nach: Schlüsselbein und Schulterblatt weichen aus, das Kugelgelenk hängt nicht starr am Brustkorb. Leichen
        /// seitlich gegen eine ungepolsterte Wand (Koh, Cavanaugh, Zhu 2001): 3,3 kN bei 6,7 m/s und 5,5 kN bei 9 m/s an der Schulter, der
        /// Abstand von BWK 1 zur Wand nahm 88–154 mm ab — nach Abzug der Weichteile rund 60 kN/m. Dämpfung 300 Ns/m und Anschlag bei 12 cm
        /// (<see cref="PassiveJointDriver"/>) sind Annahmen. Weiter unten liegt der Oberarm an den Rippen an
        /// (<see cref="SoftContact.RegisterNeighbour"/>, im Umkreis <see cref="ShoulderZone_m"/> trägt das Gelenk). Starr übertrug das Gelenk
        /// beim Seitenaufprall 19 kN von der Tür auf den Rumpf, und der Kopf schlug auf einen unnachgiebigen Arm (HIC 1550).
        /// </summary>
        public const float ShoulderStiffness_N_m = 60000, ShoulderDamping_Ns_m = 300, ShoulderTravel_m = 0.12f, ShoulderStop_N_m = 400000, ShoulderZone_m = 0.12f;

        /// <summary>Alle Kollider des Kindes mit allen des Elternteils (sie hängen teils als Kindobjekte am Segment).</summary>
        public static IEnumerable<(Collider Child, Collider Parent)> ColliderPairs(ConfigurableJoint j)
        {
            var own = j.GetComponent<Rigidbody>();
            foreach (var a in j.GetComponentsInChildren<Collider>())
                if (a.attachedRigidbody == own && !a.isTrigger)
                    foreach (var b in j.connectedBody.GetComponentsInChildren<Collider>())
                        if (b.attachedRigidbody == j.connectedBody && !b.isTrigger) yield return (a, b);
        }

        static void SoftShoulder(ConfigurableJoint j)
        {
            if (j == null) return;
            // Kontakt zwischen Oberarm und Brustkorb erst mit SoftContact, bis dahin abgeschaltet
            foreach (var p in ColliderPairs(j)) Physics.IgnoreCollision(p.Child, p.Parent);
            j.enableCollision = true;
            // Antrieb statt weicher Grenze: Eine Grenze von 0 behandelt Unity als gesperrt, die Schulter gab nicht nach (gemessen)
            j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Free;
            j.xDrive = j.yDrive = j.zDrive = new JointDrive { positionSpring = ShoulderStiffness_N_m, positionDamper = ShoulderDamping_Ns_m, maximumForce = float.MaxValue };
        }

        static JointRangeFile _ranges;
        static bool _rangesTried;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRanges() { _ranges = null; _rangesTried = false; }

        /// <summary>Bewegungsumfang und passive Momente (joint_ranges.json); null ohne Datei — dann die festen Grenzen.</summary>
        public static JointRangeFile LoadJointRanges()
        {
            if (_ranges != null || _rangesTried) return _ranges;
            _rangesTried = true;
            string path = System.IO.Path.Combine(Data.InjuryDatabase.Root, "joint_ranges.json");
            if (!System.IO.File.Exists(path)) { Debug.LogWarning("[Ragdoll] joint_ranges.json fehlt — feste Gelenkgrenzen, keine passiven Momente."); return null; }
            return _ranges = JsonUtility.FromJson<JointRangeFile>(System.IO.File.ReadAllText(path));
        }

        /// <summary>ConfigurableJoint mit Grenzen in Grad und leichtem „Muskeltonus“ (hält die Ausgangshaltung).</summary>
        /// <summary>Eigenfrequenz des weichen Gelenkanschlags (rad/s), siehe <see cref="Joint"/>.</summary>
        public const float StopFrequency_rad_s = 100f;

        /// <param name="hingeFromStraight">Knie: Grenzen gelten ab gestrecktem Bein, nicht ab der Haltung beim Anlegen. Sitzende
        /// werden gebeugt angelegt (≈ 86°); vorher lag dort die große Grenze (140°) auf der Streckseite, das Knie konnte also
        /// über 50° überstrecken.</param>
        /// <param name="range">Bewegungsumfang (joint_ranges.json): Grenzen ab der anatomischen Stellung beim Anlegen statt der
        /// festen Werte; <paramref name="invert"/> („Knie umkehren“) gilt nur für das Knie.</param>
        static ConfigurableJoint Joint(Rigidbody child, Rigidbody parent, Vector3 worldAnchor, Transform body,
                          float lowX, float highX, float swingY, float swingZ, float tone, bool hingeFromStraight = false,
                          JointRangeEntry range = null, bool male = true, bool invert = false, string segment = null,
                          Vector3? flexAxis = null, Vector3? sideAxis = null, int abdSign = 0)
        {
            // Beugeachse und Seitwärtsachse (Welt): sonst Querachse und vorn des Körpers; Handgelenk eigene Achsen (body.bin)
            Vector3 axisW = flexAxis ?? body.right, secW = sideAxis ?? body.forward;
            // Beugung beim Anlegen: Winkel zwischen Eltern- und Kindachse (0 = gestreckt), Vorzeichen um die Beugeachse
            float flexAtRest = 0; int extensionSign = lowX < highX ? -1 : 1;
            JointAngles rest = default(JointAngles);
            bool kneeInvert = invert && segment != null && segment.StartsWith("Unterschenkel");
            if (range != null)
            {
                // Anatomische Stellung beim Anlegen (Neutral-0): Scharnier aus dem Winkel der Segmentachsen, Kugelgelenk aus der
                // Kindachse gegenüber der Längsachse des Elternsegments, Wirbelsäule aus der Drehung gegenüber der aufrechten
                // Ruhelage des Modells (dort sind alle Segmentrahmen gleich ausgerichtet)
                int sense = JointRange.Sense(range, kneeInvert), side = abdSign != 0 ? abdSign : JointRange.Side(segment);
                System.Func<Vector3, double[]> D = v => new double[] { v.x, v.y, v.z };
                Vector3 pa = worldAnchor - parent.worldCenterOfMass, ca = child.worldCenterOfMass - worldAnchor;
                if (range.kind == "scharnier") rest = JointRange.RestHinge(D(pa), D(ca), D(body.right), sense);
                else if (range.kind == "kugel") rest = JointRange.RestBall(D(ca), D(parent.transform.up), D(parent.transform.forward), D(parent.transform.right), side, sense);
                else
                {
                    var q = Quaternion.Inverse(parent.rotation) * child.rotation;
                    Vector3 ax = child.transform.InverseTransformDirection(axisW), sec = child.transform.InverseTransformDirection(secW);
                    JointStops.RotationVector(q.x, q.y, q.z, q.w, out double rx, out double ry, out double rz);
                    JointStops.Components(rx, ry, rz, D(ax), D(sec), out double tw, out double sy, out double sz);
                    rest = JointRange.RestSpine(tw, sy, sz, sense, JointRange.AbdSign(range, side));
                }
                var lim = JointRange.UnityLimits(range, male, rest, kneeInvert);
                lowX = (float)lim.LowX; highX = (float)lim.HighX; swingY = (float)lim.Y; swingZ = (float)lim.Z;
                flexAtRest = (float)rest.Flex; extensionSign = sense;
                hingeFromStraight = false;
            }
            if (hingeFromStraight)
            {
                Vector3 pa = worldAnchor - parent.worldCenterOfMass, ca = child.worldCenterOfMass - worldAnchor;
                float f = Vector3.Angle(pa, ca);
                if (f > 10f)
                {
                    // Richtung aus der Geometrie: Drehsinn Oberschenkel → Unterschenkel um die Querachse. Unity zählt die Beugung
                    // des ConfigurableJoint entgegengesetzt (in Unity gesehen: sitzend streckte das Knie auf der Seite der
                    // großen Grenze — 108° aus der Sitzhaltung, also 22° über gestreckt)
                    int unityFlex = Vector3.Dot(Vector3.Cross(pa, ca), body.right) >= 0 ? -1 : 1;
                    float ext = Mathf.Min(lowX, highX), flex = Mathf.Max(lowX, highX);
                    float extLim = ext + f, flexLim = Mathf.Max(5f, flex - f);
                    if (unityFlex > 0) { highX = flexLim; lowX = extLim; } else { lowX = flexLim; highX = extLim; }
                    flexAtRest = f; extensionSign = -unityFlex;
                }
            }
            var j = child.gameObject.AddComponent<ConfigurableJoint>();
            j.connectedBody = parent;
            j.autoConfigureConnectedAnchor = true;
            j.anchor = child.transform.InverseTransformPoint(worldAnchor);
            j.axis = child.transform.InverseTransformDirection(axisW);
            j.secondaryAxis = child.transform.InverseTransformDirection(secW);
            j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked;
            j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Limited;
            j.lowAngularXLimit = new SoftJointLimit { limit = -lowX };
            j.highAngularXLimit = new SoftJointLimit { limit = highX };
            j.angularYLimit = new SoftJointLimit { limit = swingY };
            j.angularZLimit = new SoftJointLimit { limit = swingZ };
            // Weicher Anschlag: Bänder und Kapsel bremsen am Ende des Bewegungsumfangs, sie halten nicht starr. Der starre
            // Anschlag stoppte z. B. den Kopf beim Seitenaufprall in einem Rechenschritt (Halskraft 147 kN, 2 700 g, HIC
            // 11 500 ohne jeden Kopfkontakt). Steifigkeit aus der Trägheit des Segments um die Beugeachse durch das Gelenk
            // (de Leva + Steiner; vorher Näherung m·(d² + 0,01 m²)): Eigenfrequenz des Anschlags 100 rad/s (16 Hz),
            // Dämpfungsgrad 0,5 — Annahme, nicht gemessen.
            // Wo Messungen vorliegen (joint_ranges.json › stops: Knie seitlich, Sprunggelenk), gilt die gemessene Steifigkeit; Unity
            // bekommt je Achse die weichere Seite, die steifere ergänzt der PassiveJointDriver.
            float inertia = InertiaAbout(child, axisW, worldAnchor);
            float kStop = Mathf.Max(30f, inertia * StopFrequency_rad_s * StopFrequency_rad_s), cStop = inertia * StopFrequency_rad_s;
            float inertiaRot = InertiaAbout(child, Vector3.Cross(axisW, secW), worldAnchor);
            var stops = JointRange.StopSet(range, kStop, inertia, inertiaRot);
            float kX = (float)stops.KUnityX, kYZ = (float)stops.KUnityYZ;
            float cX = stops.Measured ? (float)stops.C(kX) : cStop, cYZ = stops.Measured ? (float)stops.C(kYZ) : cStop;
            j.angularXLimitSpring = new SoftJointLimitSpring { spring = kX, damper = cX };
            j.angularYZLimitSpring = new SoftJointLimitSpring { spring = kYZ, damper = cYZ };
            j.rotationDriveMode = RotationDriveMode.Slerp;
            // Haltetonus: Vorgabe je Gelenk in Nm/rad (Annahme, Dämpfung 0,1 s × Steifigkeit); am Hals aus der Halsprüfung des Hybrid III
            if (range != null && range.tone > 0) tone = (float)range.tone;
            float toneC = range != null && range.toneDamping > 0 ? (float)range.toneDamping : tone * 0.1f;
            j.slerpDrive = SlerpTone.Drive(tone, toneC);
            j.projectionMode = JointProjectionMode.PositionAndRotation;
            j.projectionDistance = 0.02f;
            j.projectionAngle = 180;   // Winkel nicht zurücksetzen: der weiche Anschlag darf überschritten werden
            j.enablePreprocessing = false;
            // Bezugslage der Grenzen (wie Unity: Lage beim Anlegen des Gelenks) für die Winkelmessung (CrashGauges)
            var jr = child.gameObject.AddComponent<JointRest>();
            jr.Rest = Quaternion.Inverse(parent.rotation) * child.rotation;
            jr.FlexAtRest_deg = flexAtRest; jr.ExtensionSign = extensionSign;
            if (range != null)
            {
                jr.Range = range; jr.Male = male; jr.Segment = segment; jr.Side = abdSign != 0 ? abdSign : JointRange.Side(segment); jr.Invert = kneeInvert;
                jr.RestAngles = rest; jr.UnityY = swingY; jr.UnityZ = swingZ; jr.StopK = kYZ; jr.StopC = cYZ; jr.Stops = stops;
            }
            return j;
        }
    }
}
