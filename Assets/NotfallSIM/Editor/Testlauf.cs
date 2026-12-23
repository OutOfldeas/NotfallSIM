using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NotfallSIM.EditorTools
{
    /// <summary>
    /// Testlauf im Play-Modus ohne Maus: arbeitet eine Textdatei mit Befehlen ab (Logs/Testlauf/auftrag.txt), macht Bilder und
    /// schreibt ein Protokoll nach Logs/Testlauf. Nur im Editor, nie im fertigen Spiel. Läuft auch, wenn Unity im Hintergrund ist.
    /// Menü: NotfallSIM › Testlauf › Auftrag ausführen. Solange der Play-Modus läuft, wird auf neue Aufträge gewartet.
    /// Befehle (je Zeile einer, # = Kommentar): siehe <see cref="Exec"/>. Ausdrücke: siehe <see cref="Eval"/>.
    /// </summary>
    [InitializeOnLoad]
    public static class Testlauf
    {
        const string BgKey = "NotfallSIM.Testlauf";
        static readonly string Dir = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Logs", "Testlauf");
        static string Order => Path.Combine(Dir, "auftrag.txt");
        static double _next;
        static bool _busy;
        static StreamWriter _log;

        static Testlauf()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(BgKey, false)) Application.runInBackground = true;
                if (s == PlayModeStateChange.EnteredEditMode) { SessionState.SetBool(BgKey, false); _busy = false; }
            };
        }

        [MenuItem("NotfallSIM/Testlauf/Auftrag ausführen")]
        static void StartMenu()
        {
            if (!File.Exists(Order)) { Debug.LogWarning("[Testlauf] Kein Auftrag: " + Order); return; }
            SessionState.SetBool(BgKey, true);
            if (EditorApplication.isPlaying) { Application.runInBackground = true; _next = 0; Tick(); }
            else EditorApplication.isPlaying = true;
        }

        [MenuItem("NotfallSIM/Testlauf/Ergebnisse öffnen")]
        static void OpenFolder() { Directory.CreateDirectory(Dir); EditorUtility.RevealInFinder(Dir); }

        static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isPaused || _busy || EditorApplication.timeSinceStartup < _next) return;
            _next = EditorApplication.timeSinceStartup + 0.5;
            if (!File.Exists(Order)) return;
            string[] lines;
            try { lines = File.ReadAllLines(Order); File.Delete(Order); } catch (IOException) { return; }   // wird noch geschrieben
            Run(lines);
        }

        static void Run(string[] lines)
        {
            _busy = true;
            SessionState.SetBool(BgKey, true);
            Application.runInBackground = true;
            var go = new GameObject("Testlauf") { hideFlags = HideFlags.DontSave };
            Object.DontDestroyOnLoad(go);
            var host = go.AddComponent<UnityEngine.UI.LayoutElement>();   // beliebige Komponente, die Coroutinen trägt
            host.StartCoroutine(Main(lines, go));
        }

        static void Say(string s)
        {
            if (_log == null) return;
            _log.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {s}"); _log.Flush();
        }

        static void OnLog(string msg, string stack, LogType type)
        {
            string first = type == LogType.Log ? "" : " | " + string.Join(" < ", (stack ?? "").Split('\n').Where(l => l.Contains("NotfallSIM")).Take(4).Select(l => l.Trim()));
            Say($"[{type}] {msg}{first}");
        }

        static IEnumerator Main(string[] lines, GameObject go)
        {
            Directory.CreateDirectory(Dir);
            string name = lines.FirstOrDefault(l => l.StartsWith("# name "))?.Substring(7).Trim() ?? "lauf";
            _log = new StreamWriter(Path.Combine(Dir, name + ".txt"), false, new UTF8Encoding(false));
            Application.logMessageReceived += OnLog;
            Say("Stand " + UI.BuildInfo.Commit + ", Unity " + Application.unityVersion + ", " + SystemInfo.graphicsDeviceName);
            foreach (var raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                if (line == "stop") break;
                IEnumerator step = null;
                try { step = Exec(line); } catch (Exception e) { Say("FEHLER " + line + " → " + Root(e)); }
                while (step != null)
                {
                    object cur;
                    try { if (!step.MoveNext()) break; cur = step.Current; }
                    catch (Exception e) { Say("FEHLER " + line + " → " + Root(e)); break; }
                    yield return cur;
                }
            }
            Say("ENDE");
            Application.logMessageReceived -= OnLog;
            _log.Dispose(); _log = null;
            Object.Destroy(go);
            _busy = false;
            if (lines.Any(l => l.Trim() == "stop")) EditorApplication.isPlaying = false;
        }

        static string Root(Exception e) { while (e.InnerException != null) e = e.InnerException; return e.GetType().Name + ": " + e.Message; }

        // ---------------------------------------------------------------- Befehle

        /// <summary>
        /// szene NAME · warte SEK · frames N · bild NAME · kamera POS ZIEL FOV · kamera frei · ui an|aus · fps SEK
        /// lies AUSDRUCK · ruf AUSDRUCK · dump AUSDRUCK · setze PFAD = AUSDRUCK · var NAME = AUSDRUCK
        /// bis AUSDRUCK (==|!=|&gt;|&lt;) AUSDRUCK SEK · knopf TEXT · texte · objekte [FILTER] · melde TEXT
        /// csv NAME AUSDRUCK; AUSDRUCK; … (Listen als Spalten) · mess NAME AUSDRUCK; … und messende (je Rechenschritt) · halsprobe · gelenkprobe (Vorzeichen von Joint.currentForce/currentTorque)
        /// </summary>
        static IEnumerator Exec(string line)
        {
            int sp = line.IndexOf(' ');
            string cmd = sp < 0 ? line : line.Substring(0, sp), arg = sp < 0 ? "" : line.Substring(sp + 1).Trim();
            switch (cmd)
            {
                case "szene":
                    Say("Szene " + arg);
                    SceneManager.LoadScene(arg);
                    yield return null; yield return null; yield return null;
                    break;
                case "warte": yield return new WaitForSecondsRealtime(float.Parse(arg, CultureInfo.InvariantCulture)); break;
                case "frames": for (int n = int.Parse(arg); n > 0; n--) yield return null; break;
                case "melde": Say(arg); break;
                case "bild":
                {
                    yield return new WaitForEndOfFrame();
                    var tex = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(Dir, arg + ".jpg"), tex.EncodeToJPG(90));
                    Say($"Bild {arg}.jpg {tex.width}x{tex.height}");
                    Object.Destroy(tex);
                    break;
                }
                case "kamera":
                {
                    var cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
                    var orbit = cam.GetComponent<UI.OrbitCamera>();
                    if (arg == "frei") { if (orbit) orbit.enabled = true; break; }
                    if (orbit) orbit.enabled = false;
                    var p = new Parser(arg);
                    var pos = (Vector3)p.Expr(); var look = (Vector3)p.Expr();
                    float fov = p.End ? cam.fieldOfView : Convert.ToSingle(p.Expr(), CultureInfo.InvariantCulture);
                    cam.transform.position = pos;
                    var d = look - pos;
                    cam.transform.rotation = Quaternion.LookRotation(d, Mathf.Abs(d.normalized.y) > 0.98f ? Vector3.forward : Vector3.up);
                    cam.fieldOfView = fov;
                    cam.nearClipPlane = 0.01f;
                    for (int n = 0; n < 12; n++) yield return null;   // zeitliche Kantenglättung einschwingen lassen
                    break;
                }
                case "ui":
                    foreach (var c in Object.FindObjectsByType<Canvas>()) if (c.isRootCanvas) c.enabled = arg == "an";
                    foreach (var d in Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>())
                        if (d.rootVisualElement != null) d.rootVisualElement.visible = arg == "an";
                    break;
                case "fps":
                {
                    float dur = float.Parse(arg, CultureInfo.InvariantCulture); var ts = new List<float>();
                    yield return null;
                    for (float t = 0; t < dur; t += Time.unscaledDeltaTime) { yield return null; ts.Add(Time.unscaledDeltaTime); }
                    ts.Sort();
                    Say($"Bildrate: {ts.Count / ts.Sum():0} im Mittel, Bildzeit Median {ts[ts.Count / 2] * 1000:0.0} ms, 99 % {ts[(int)(ts.Count * 0.99f)] * 1000:0.0} ms, längste {ts[ts.Count - 1] * 1000:0} ms");
                    break;
                }
                case "lies": case "ruf": Say(arg + " = " + Show(new Parser(arg).Expr())); break;
                case "dump": Say(arg + ":" + Dump(new Parser(arg).Expr())); break;
                case "var": { int eq = arg.IndexOf('='); var v = new Parser(arg.Substring(eq + 1)).Expr(); Vars[arg.Substring(0, eq).Trim()] = v; Say(arg + " → " + Show(v)); break; }
                case "setze":
                {
                    int eq = arg.IndexOf('='); var v = new Parser(arg.Substring(eq + 1)).Expr();
                    string path = arg.Substring(0, eq).Trim(); int dot = path.LastIndexOf('.');
                    var owner = new Parser(path.Substring(0, dot)).Expr();
                    SetMember(owner, path.Substring(dot + 1), v);
                    Say(path + " := " + Show(v));
                    break;
                }
                case "bis":
                {
                    int cut = arg.LastIndexOf(' '); float max = float.Parse(arg.Substring(cut + 1), CultureInfo.InvariantCulture); string cond = arg.Substring(0, cut);
                    double t0 = EditorApplication.timeSinceStartup; bool ok;
                    while (!(ok = Test(cond)) && EditorApplication.timeSinceStartup - t0 < max) yield return null;
                    Say($"{(ok ? "erreicht" : "NICHT erreicht")}: {cond} nach {EditorApplication.timeSinceStartup - t0:0.0} s");
                    break;
                }
                case "knopf": Say("Knopf „" + arg + "“: " + (Press(arg) ? "gedrückt" : "NICHT gefunden")); yield return null; break;
                case "texte": Say("Texte:\n" + Texts()); break;
                case "gelenkprobe": Say(JointProbe()); break;
                case "lageprobe": Say(PoseProbe()); break;
                case "kontaktprobe": Say(LimitProbe()); Say(ContactProbe(false)); Say(ContactProbe(true)); break;
                case "halsprobe": Say(NeckProbe(false)); Say(NeckProbe(true)); break;
                case "csv":
                {
                    int cut = arg.IndexOf(' '); var names = arg.Substring(cut + 1).Split(';').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
                    var cols = names.Select(n => ((IEnumerable)new Parser(n).Expr()).Cast<object>().Select(x => x == null ? "" : x is IConvertible && !(x is string) ? Num(x).ToString("G7", CultureInfo.InvariantCulture) : Show(x)).ToArray()).ToArray();
                    var sb = new StringBuilder(string.Join(";", names.Select(n => n.Replace(';', ',')))).Append('\n');
                    for (int r = 0; r < cols.Max(c => c.Length); r++) sb.Append(string.Join(";", cols.Select(c => r < c.Length ? c[r] : ""))).Append('\n');
                    File.WriteAllText(Path.Combine(Dir, arg.Substring(0, cut) + ".csv"), sb.ToString());
                    Say($"Tabelle {arg.Substring(0, cut)}.csv: {cols.Length} Spalten, {cols.Max(c => c.Length)} Zeilen");
                    break;
                }
                case "mess":      // mess NAME[@von-bis] AUSDRUCK; … — wertet die Ausdrücke in jedem Rechenschritt des nächsten Unfalls aus (bzw. von … bis)
                {
                    int cut = arg.IndexOf(' '), win = arg.IndexOf('@');
                    var w = win > 0 && win < cut ? arg.Substring(win + 1, cut - win - 1).Split('-').Select(int.Parse).ToArray() : new[] { 0, int.MaxValue };
                    _probe = new Probe { Name = arg.Substring(0, win > 0 && win < cut ? win : cut), From = w[0], To = w[1], Expr = arg.Substring(cut + 1).Split(';').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray() };
                    Crash.CrashGauges.Sampled -= Sample; Crash.CrashGauges.Sampled += Sample;
                    break;
                }
                case "paare": _pairOf = arg; _pairStep = 0; _pairTime = 0; _pairLog.Clear(); _pairIds.Clear();       // paare SEGMENT — alle Kontaktpaare dieses Segments im nächsten Unfall bzw. Schlag
                {
                    Crash.CrashGauges.Sampled -= PairStep; Crash.SoftContact.Stepping -= PairStep;
                    var blows = Object.FindAnyObjectByType<Crash.ImpactSandbox>();
                    if (blows != null && blows.Active) Crash.SoftContact.Stepping += PairStep; else Crash.CrashGauges.Sampled += PairStep;
                    break;
                }
                case "paarende":
                {
                    Crash.CrashGauges.Sampled -= PairStep; Crash.SoftContact.Stepping -= PairStep; Physics.ContactModifyEvent -= PairSee; Physics.ContactModifyEventCCD -= PairSeeCcd;
                    var names = new Dictionary<EntityId, string>(); foreach (var c in Resources.FindObjectsOfTypeAll<Collider>()) names[c.GetEntityId()] = c.name + "/" + (c.attachedRigidbody ? c.attachedRigidbody.name : "fest");
                    var sb = new StringBuilder("Schritt;CCD;Partner;Punkte;Grenze_N;nx;ny;nz;Tiefe_mm;Zeit_ms\n");
                    foreach (var l in _pairLog.OrderBy(x => x.step)) sb.Append(FormattableString.Invariant($"{l.step};{(l.ccd ? 1 : 0)};{(names.TryGetValue(l.other, out var nm) ? nm : "?")};{l.n};{l.limit / l.dt:0};{l.normal.x:0.00};{l.normal.y:0.00};{l.normal.z:0.00};{-l.sep * 1000:0.0};{l.t * 1000:0.00}\n"));
                    File.WriteAllText(Path.Combine(Dir, arg + ".csv"), sb.ToString()); Say($"Kontaktpaare {arg}.csv: {_pairLog.Count}");
                    break;
                }
                case "messende":
                {
                    Crash.CrashGauges.Sampled -= Sample;
                    if (_probe == null) break;
                    File.WriteAllText(Path.Combine(Dir, _probe.Name + ".csv"), string.Join(";", _probe.Expr.SelectMany((e, i) => _probe.Vec[i] ? new[] { e + ".x", e + ".y", e + ".z" } : new[] { e })) + "\n" + _probe.Rows);
                    Say($"Messung {_probe.Name}.csv: {_probe.Count} Schritte"); _probe = null;
                    break;
                }
                case "objekte":
                    foreach (var r in Object.FindObjectsByType<Renderer>().Where(r => arg.Length == 0 || PathOf(r.transform).IndexOf(arg, StringComparison.OrdinalIgnoreCase) >= 0).OrderBy(r => PathOf(r.transform)).Take(200))
                        Say($"  {PathOf(r.transform)} | {(r.enabled ? "an" : "aus")} | {r.bounds.center} ± {r.bounds.extents} | {string.Join(", ", r.sharedMaterials.Select(m => m == null ? "—" : m.shader.name))}");
                    break;
                default: Say("Unbekannter Befehl: " + line); break;
            }
        }

        /// <summary>
        /// Auf welchen Körper beziehen sich Joint.currentForce und currentTorque, und was ist darin enthalten? Ein 2-kg-Körper hängt an
        /// einem festen, sein Schwerpunkt 0,1 m seitlich: Das Gelenk muss ihn mit +19,62 N nach oben und +1,96 Nm um z halten (nachgiebig
        /// 1,87 Nm, weil er etwas pendelt). Ergebnis 23.12.2026: Kraft und Moment auf das Kind (den Körper mit dem Gelenk).
        /// </summary>
        static string JointProbe()
        {
            var scene = SceneManager.CreateScene("Gelenkprobe " + Time.frameCount, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var sb = new StringBuilder("Gelenkprobe (auf das Kind nötig: Kraft (0, 19.62, 0) N, Moment (0, 0, 1.96) Nm, nachgiebig 1.87 Nm):");
            var js = new List<ConfigurableJoint>(); var names = new[] { "gesperrt", "Antrieb 200 Nm/rad (Soll −0,54°)", "weicher Anschlag", "Antrieb höchstens 1 Nm (Soll −5,6°)" };
            for (int k = 0; k < names.Length; k++)
            {
                GameObject a = new GameObject("fest"), b = new GameObject("hängt");
                SceneManager.MoveGameObjectToScene(a, scene); SceneManager.MoveGameObjectToScene(b, scene);
                a.transform.position = new Vector3(3 * k, 0, 0); b.transform.position = new Vector3(3 * k, -0.5f, 0);
                var ra = a.AddComponent<Rigidbody>(); ra.isKinematic = true;
                var rb = b.AddComponent<Rigidbody>(); rb.mass = 2; rb.automaticCenterOfMass = false; rb.centerOfMass = new Vector3(0.1f, 0, 0); rb.automaticInertiaTensor = false; rb.inertiaTensor = Vector3.one * 0.05f;
                var j = b.AddComponent<ConfigurableJoint>(); j.connectedBody = ra; j.anchor = new Vector3(0, 0.5f, 0);
                j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked;
                j.angularXMotion = j.angularYMotion = j.angularZMotion = k == 0 ? ConfigurableJointMotion.Locked : k % 2 == 1 ? ConfigurableJointMotion.Free : ConfigurableJointMotion.Limited;
                if (k % 2 == 1) { j.rotationDriveMode = RotationDriveMode.Slerp; j.slerpDrive = Crash.SlerpTone.Drive(200, 20, k == 1 ? float.MaxValue : 1); }
                if (k == 2)
                {
                    j.angularXLimitSpring = j.angularYZLimitSpring = new SoftJointLimitSpring { spring = 200, damper = 20 };
                    j.lowAngularXLimit = j.highAngularXLimit = j.angularYLimit = j.angularZLimit = new SoftJointLimit { limit = 0 };
                }
                js.Add(j);
            }
            var ps = scene.GetPhysicsScene();
            for (int i = 0; i < 3000; i++) ps.Simulate(0.001f);
            // Der begrenzte Antrieb dämpft nicht: der Körper pendelt um seine Gleichgewichtslage (Periode 1,5 s) — Mittel über 8 Perioden
            var mean = new float[js.Count]; const int N = 12120;
            for (int i = 0; i < N; i++) { ps.Simulate(0.001f); for (int k = 0; k < js.Count; k++) mean[k] += Mathf.DeltaAngle(0, js[k].transform.eulerAngles.z) / N; }
            for (int k = 0; k < js.Count; k++) sb.Append($"\n  {names[k]}: currentForce {Show(js[k].currentForce)} N, currentTorque {Show(js[k].currentTorque)} Nm, Drehung im Mittel {mean[k]:0.00}°");
            SceneManager.UnloadSceneAsync(scene);
            return sb.ToString();
        }

        /// <summary>
        /// Halsprüfung nach 49 CFR 572.33 mit dem Hals des Ragdolls: Der Thorax ist das Ende eines Pendels (1,79 m), Hals und Kopf hängen
        /// kopfüber daran. Aufprall mit 7,01 m/s (Beugung) bzw. 6,07 m/s (Streckung), Verzögerung in der Mitte der Vorgabe. Gleiche
        /// Rechnung ohne Unity: Tests/NotfallSimTests.cs, NeckPendulumChecks.
        /// </summary>
        static string NeckProbe(bool extension)
        {
            const float R = 1.79f, dt = 0.0001f; float s = extension ? -1 : 1, v = extension ? 6.07f : 7.01f;
            float[] tp = extension ? new[] { 0f, 3, 10, 20, 30, 42, 46, 999 } : new[] { 0f, 3, 10, 20, 30, 38, 42, 999 }, gp = extension ? new[] { 0f, 18.5f, 19.2f, 16.5f, 13.5f, 5, 0, 0 } : new[] { 0f, 24, 25, 20, 15.5f, 5, 0, 0 };
            var scene = SceneManager.CreateScene("Halsprobe " + Time.frameCount + extension, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var rd = Crash.RagdollBuilder.Build(new Vector3(0, 1, 0), Quaternion.identity, Crash.RagdollPose.Standing, 1.80f, 78f, true);
            SceneManager.MoveGameObjectToScene(rd.Root, scene);
            Rigidbody th = rd.Thorax, neck = rd.Segments["Hals"], head = rd.Head;
            foreach (var rb in rd.Segments.Values) { rb.detectCollisions = false; if (rb != neck && rb != head) rb.isKinematic = true; if (rb != neck && rb != head && rb != th) rb.gameObject.SetActive(false); }
            // Pendel in Richtung der Halsachse (C7/T1 → Kondylen), wie der Prüfhals eingespannt ist
            var c7 = rd.LowerNeckJoint.transform.TransformPoint(rd.LowerNeckJoint.anchor); var up = (rd.NeckJoint.transform.TransformPoint(rd.NeckJoint.anchor) - c7).normalized;
            var pivot = c7 - up * R;
            Vector3 p0 = th.position; var q0 = th.rotation; var rel0 = Quaternion.Inverse(th.rotation) * head.rotation;
            foreach (var rb in new[] { neck, head }) { rb.angularVelocity = new Vector3(s * v / R, 0, 0); rb.linearVelocity = Vector3.Cross(rb.angularVelocity, rb.worldCenterOfMass - pivot); }
            var rest = rd.NeckJoint.GetComponent<Crash.JointRest>(); var ps = scene.GetPhysicsScene(); var g = Physics.gravity; Physics.gravity = up * g.magnitude;
            float w = s * v / R, a = 0, am = 0, at = 0, mm = 0, mt = 0, m0 = 0, a0 = 0, fz = 0; bool md = false, ad = false;
            for (int i = 0; i < 2300; i++)
            {
                float ms = i * dt * 1000; int k = 0; while (tp[k + 1] < ms) k++;
                float dec = Mathf.Lerp(gp[k], gp[k + 1], (ms - tp[k]) / (tp[k + 1] - tp[k])) * 9.81f; w = s * Mathf.Max(0, s * w - dec / R * dt); a += w * dt;
                var q = Quaternion.AngleAxis(a * Mathf.Rad2Deg, Vector3.right); th.MovePosition(pivot + q * (p0 - pivot)); th.MoveRotation(q * q0);
                rd.Passive?.Apply(); ps.Simulate(dt);
                var f = Quaternion.Inverse(th.rotation) * head.rotation * Quaternion.Inverse(rel0) * Vector3.forward;
                float ang = s * Mathf.Atan2(-f.y, f.z) * Mathf.Rad2Deg, m = -s * Vector3.Dot(Crash.CrashGauges.MomentOnChild(rd.NeckJoint, rest), head.transform.right);
                fz = Mathf.Max(fz, -Vector3.Dot(rd.NeckJoint.currentForce, head.transform.up));
                if (ang > am) { am = ang; at = ms; ad = false; } else if (!ad && ang <= 0) { ad = true; a0 = ms; }
                if (m > mm) { mm = m; mt = ms; md = false; } else if (!md && m <= 0) { md = true; m0 = ms; }
            }
            Physics.gravity = g; var I = neck.inertiaTensor;
            float ih = Inertia(head, rd.NeckJoint), inn = Inertia(neck, rd.LowerNeckJoint);
            Object.Destroy(rd.Root); SceneManager.UnloadSceneAsync(scene);
            var lo = extension ? new[] { 81f, 72, 52.9f, 65, 120, 147 } : new[] { 64f, 57, 88.1f, 47, 97, 113 }; var hi = extension ? new[] { 106f, 82, 80, 79, 148, 174 } : new[] { 78f, 64, 108.5f, 58, 107, 128 };
            var val = new[] { am, at, mm, mt, m0, a0 }; var n = new[] { "Winkel °", "bei ms", "Moment Nm", "bei ms", "Moment 0 bei ms", "Winkel 0 bei ms" };
            return $"Halsprüfung {(extension ? "Streckung" : "Beugung")}: " + string.Join(" | ", n.Select((x, i) => $"{x} {val[i]:0.0} [{lo[i]:0.#}–{hi[i]:0.#}]{(val[i] >= lo[i] && val[i] <= hi[i] ? "" : " !")}"))
                 + $" | Zug {fz:0} N | Hals {neck.mass:0.00} kg {inn:0.0000}, Kopf {head.mass:0.00} kg {ih:0.0000} kg·m² um das Gelenk, Schwerpunkt Kopf {Show(head.transform.InverseTransformPoint(head.worldCenterOfMass) - rd.NeckJoint.anchor)}, Halsachse {Mathf.Asin(up.z) * Mathf.Rad2Deg:0.0}° nach vorn";
        }

        /// <summary>
        /// Worauf beziehen sich Lage, Drehung und Geschwindigkeit eines <see cref="ModifiableContactPair"/>: Rigidbody, Kollider oder
        /// Schwerpunkt? Eine Kapsel (Längsachse z) hängt als Kind versetzt und gedreht an einem Körper mit verschobenem Schwerpunkt, der sich dreht.
        /// </summary>
        static string PoseProbe()
        {
            const float dt = 0.0001f; bool on = Crash.SoftContact.Enabled; Crash.SoftContact.Enabled = false;
            var scene = SceneManager.CreateScene("Lageprobe " + Time.frameCount, new CreateSceneParameters(LocalPhysicsMode.Physics3D)); var ps = scene.GetPhysicsScene();
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.position = new Vector3(0, -0.1f, 0); floor.transform.localScale = new Vector3(4, 0.2f, 4); floor.GetComponent<Collider>().hasModifiableContacts = true;
            var root = new GameObject("Körper"); root.transform.SetPositionAndRotation(new Vector3(0.3f, 0.25f, 0.1f), Quaternion.Euler(0, 30, 0));
            var child = new GameObject("Kollider"); child.transform.SetParent(root.transform, false); child.transform.localPosition = new Vector3(0.05f, -0.2f, 0.02f); child.transform.localRotation = Quaternion.Euler(0, 40, 0);
            var cap = child.AddComponent<CapsuleCollider>(); cap.direction = 2; cap.radius = 0.05f; cap.height = 0.4f; cap.center = new Vector3(0, 0, 0.03f); cap.hasModifiableContacts = true;
            foreach (var o in new[] { floor, root }) SceneManager.MoveGameObjectToScene(o, scene);
            var rb = root.AddComponent<Rigidbody>(); rb.useGravity = false; rb.mass = 5; rb.centerOfMass = new Vector3(0, 0.1f, -0.08f); rb.linearVelocity = new Vector3(0, -1, 0); rb.angularVelocity = new Vector3(0, 5, 0);
            string seen = "kein Kontakt"; var id = cap.GetEntityId(); Vector3 pos = root.transform.position, com = rb.worldCenterOfMass; Vector3 c = cap.transform.TransformPoint(cap.center); var qc = child.transform.rotation; var vO = rb.GetPointVelocity(pos); var vC = rb.linearVelocity;
            Vector3 gp = Vector3.zero, gv = Vector3.zero; Quaternion gq = Quaternion.identity; bool got = false;
            Action<PhysicsScene, Unity.Collections.NativeArray<ModifiableContactPair>> look = (s, pairs) => { foreach (var p in pairs) { bool a = p.colliderEntityId.Equals(id); if (!a && !p.otherColliderEntityId.Equals(id)) continue; gp = a ? p.position : p.otherPosition; gq = a ? p.rotation : p.otherRotation; gv = a ? p.bodyVelocity : p.otherBodyVelocity; got = true; } };
            Physics.ContactModifyEvent += look; ps.Simulate(dt); Physics.ContactModifyEvent -= look; Crash.SoftContact.Enabled = on;
            if (got) seen = $"Lage {Show(gp)} (Körper {Show(pos)}, Kollider {Show(child.transform.position)}, Kapselmitte {Show(c)}, Schwerpunkt {Show(com)}); Längsachse der Kapsel in Kontaktachsen {Show(Quaternion.Inverse(gq) * (qc * Vector3.forward))}, "
                          + $"Drehung gegenüber dem Kollider {Quaternion.Angle(gq, qc):0.0}°, gegenüber dem Körper {Quaternion.Angle(gq, root.transform.rotation):0.0}°; Geschwindigkeit {Show(gv)} (Schwerpunkt {Show(vC)}, Ursprung {Show(vO)})";
            SceneManager.UnloadSceneAsync(scene);
            return "Lageprobe: " + seen;
        }

        /// <summary>
        /// Hält PhysX die Impulsgrenze eines Kontakts ein (ohne SoftContact)? Kugel, Kapsel, Quader flach und auf der Kante treffen auf je eine
        /// Platte, Grenze 2000 N je Paar, gleichmäßig auf die Punkte verteilt. Einzeln und alle zugleich.
        /// </summary>
        static string LimitProbe()
        {
            const float dt = 0.0001f, limit = 2000; bool on = Crash.SoftContact.Enabled; Crash.SoftContact.Enabled = false; var g = Physics.gravity; Physics.gravity = Vector3.zero;
            Action<PhysicsScene, Unity.Collections.NativeArray<ModifiableContactPair>> cap = (s, pairs) => { foreach (var p in pairs) for (int i = 0; i < p.contactCount; i++) p.SetMaxImpulse(i, limit * dt / p.contactCount); };
            Physics.ContactModifyEvent += cap;
            var names = new[] { "Kugel (1 Punkt)", "Kapsel (2)", "Quader flach (4)", "Quader Kante (2 berühren)" }; var res = new string[2];
            for (int mode = 0; mode < 2; mode++)
            {
                var scene = SceneManager.CreateScene("Grenzprobe " + Time.frameCount + mode, new CreateSceneParameters(LocalPhysicsMode.Physics3D)); var ps = scene.GetPhysicsScene(); var f = new float[4];
                for (int run = 0; run < (mode == 0 ? 4 : 1); run++)
                {
                    var all = new List<Rigidbody>(); var made = new List<GameObject>();
                    for (int k = 0; k < 4; k++)
                    {
                        if (mode == 0 && k != run) { all.Add(null); continue; }
                        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.position = new Vector3(5 * k, -0.1f, 0); floor.transform.localScale = new Vector3(2, 0.2f, 2); floor.GetComponent<Collider>().hasModifiableContacts = true;
                        var b = GameObject.CreatePrimitive(k == 0 ? PrimitiveType.Sphere : k == 1 ? PrimitiveType.Capsule : PrimitiveType.Cube); b.transform.localScale = Vector3.one * (k == 1 ? 0.15f : 0.2f);
                        b.transform.rotation = k == 1 ? Quaternion.Euler(0, 0, 90) : k == 3 ? Quaternion.Euler(0, 0, 45) : Quaternion.identity; b.transform.position = new Vector3(5 * k, (k == 1 ? 0.075f : k == 3 ? 0.141421f : 0.1f) - 0.001f, 0);
                        foreach (var o in new[] { floor, b }) { SceneManager.MoveGameObjectToScene(o, scene); made.Add(o); }
                        var rb = b.AddComponent<Rigidbody>(); rb.mass = 10; rb.useGravity = false; rb.solverIterations = 30; rb.solverVelocityIterations = 15; rb.freezeRotation = true; rb.linearVelocity = new Vector3(0, -5, 0); b.GetComponent<Collider>().hasModifiableContacts = true; all.Add(rb);
                    }
                    for (int i = 0; i < 5; i++) ps.Simulate(dt);
                    var v = all.Select(x => x == null ? 0 : x.linearVelocity.y).ToArray(); for (int i = 0; i < 10; i++) ps.Simulate(dt);
                    for (int k = 0; k < 4; k++) if (all[k] != null) f[k] = (all[k].linearVelocity.y - v[k]) / (10 * dt) * 10;
                    foreach (var o in made) Object.DestroyImmediate(o);
                }
                res[mode] = string.Join(", ", names.Select((n, k) => $"{n} {f[k]:0} N"));
                SceneManager.UnloadSceneAsync(scene);
            }
            Physics.ContactModifyEvent -= cap; Physics.gravity = g; Crash.SoftContact.Enabled = on;
            return $"Grenzprobe (PhysX allein, Grenze {limit:0} N je Paar):\n  einzeln: {res[0]}\n  zugleich: {res[1]}";
        }

        /// <summary>
        /// Wirkt im nachgiebigen Kontakt die gerechnete Kraft, und misst der Sensor dasselbe? Ein 10-kg-Körper trifft mit 5 m/s auf eine
        /// gepolsterte Platte (150 kN/m), als Kugel, liegende Kapsel, Quader auf der Fläche und auf der Kante — verschieden viele
        /// Kontaktpunkte, gleiche Kraft erwartet, einzeln wie zugleich (siehe <see cref="LimitProbe"/>). „wirkt“ = Masse × Verzögerung.
        /// </summary>
        static string ContactProbe(bool together)
        {
            const float dt = 0.0001f; var model = Crash.SoftContact.Model ?? JsonUtility.FromJson<Crash.ImpactModelFile>(File.ReadAllText(Path.Combine(Data.InjuryDatabase.Root, "impact_model.json")));
            var region = model.regions.First(r => r.region == "Oberschenkel");
            var scene = SceneManager.CreateScene("Kontaktprobe " + Time.frameCount + together, new CreateSceneParameters(LocalPhysicsMode.Physics3D)); var ps = scene.GetPhysicsScene();
            var names = new[] { "Kugel", "Kapsel liegend", "Quader Fläche", "Quader Kante" }; int[] show = { 6, 20, 50, 100, 150, 200, 260 };
            var sb = new StringBuilder($"Kontaktprobe {(together ? "alle zugleich" : "einzeln")} (Oberschenkel, 10 kg, 5 m/s; Kraft wirkt/Sensor in N, v in m/s):");
            float oldDt = Crash.SoftContact.StepDt; bool oldOn = Crash.SoftContact.Enabled; var oldG = Physics.gravity; Physics.gravity = Vector3.zero; Crash.SoftContact.StepDt = dt; Crash.SoftContact.Enabled = true;
            var bodies = new List<Rigidbody>(); var sensors = new List<Crash.CrashSensor>(); var floors = new List<GameObject>();
            for (int k = 0; k < names.Length; k++)
            {
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); SceneManager.MoveGameObjectToScene(floor, scene); floor.transform.position = new Vector3(5 * k, -0.1f, 0); floor.transform.localScale = new Vector3(2, 0.2f, 2);
                floor.AddComponent<Crash.CrashSurface>().kind = "vehicle"; floors.Add(floor);
                Crash.SoftContact.RegisterObject(floor.GetComponent<Collider>(), new Crash.SandboxObject { id = "probe", stiffness_N_m = 150000, clearance_m = 0.05 }, null, 0, Vector3.zero, 0);
                var root = new GameObject("Rahmen"); SceneManager.MoveGameObjectToScene(root, scene);
                var b = GameObject.CreatePrimitive(k == 0 ? PrimitiveType.Sphere : k == 1 ? PrimitiveType.Capsule : PrimitiveType.Cube); SceneManager.MoveGameObjectToScene(b, scene);
                b.transform.localScale = Vector3.one * (k == 1 ? 0.15f : 0.2f); b.transform.rotation = k == 1 ? Quaternion.Euler(0, 0, 90) : k == 3 ? Quaternion.Euler(0, 0, 45) : Quaternion.identity;
                float half = k == 0 ? 0.1f : k == 1 ? 0.075f : k == 2 ? 0.1f : 0.1f * 1.41421f; b.transform.position = new Vector3(5 * k, half + 0.0004f, 0);
                var rb = b.AddComponent<Rigidbody>(); rb.mass = 10; rb.useGravity = false; rb.solverIterations = 30; rb.solverVelocityIterations = 15; rb.linearVelocity = new Vector3(0, -5, 0); rb.freezeRotation = true;
                var se = b.AddComponent<Crash.CrashSensor>(); se.Configure("Oberschenkel", root.transform); se.StartRecording(dt);
                Crash.SoftContact.RegisterBody(b.GetComponent<Collider>(), region, se);
                bodies.Add(rb); sensors.Add(se); b.SetActive(together); floor.SetActive(together); if (together) rb.linearVelocity = new Vector3(0, -5, 0);
            }
            var lines = names.Select(n => new StringBuilder("\n  " + n + ":")).ToArray();
            foreach (var group in together ? new[] { new[] { 0, 1, 2, 3 } } : new[] { new[] { 0 }, new[] { 1 }, new[] { 2 }, new[] { 3 } })
            {
                if (!together) foreach (int k in group) { bodies[k].gameObject.SetActive(true); floors[k].SetActive(true); bodies[k].linearVelocity = new Vector3(0, -5, 0); sensors[k].StartRecording(dt); }
                var v = bodies.Select(b => b.linearVelocity.y).ToArray();
                for (int i = 1; i <= show[show.Length - 1]; i++)
                {
                    Crash.SoftContact.BeforeStep(dt); ps.Simulate(dt);
                    foreach (int k in group)
                    {
                        float f = (bodies[k].linearVelocity.y - v[k]) / dt * bodies[k].mass; v[k] = bodies[k].linearVelocity.y; sensors[k].Step(dt);
                        if (Array.IndexOf(show, i) >= 0) lines[k].Append($" | {i * dt * 1000:0.#} ms {f:0}/{sensors[k].Force_kN[sensors[k].Force_kN.Count - 1] * 1000:0} v {v[k]:0.00}");
                    }
                }
                if (!together) foreach (int k in group) { bodies[k].gameObject.SetActive(false); floors[k].SetActive(false); }
            }
            foreach (var l in lines) sb.Append(l);
            Physics.gravity = oldG; Crash.SoftContact.StepDt = oldDt; Crash.SoftContact.Enabled = oldOn;
            SceneManager.UnloadSceneAsync(scene);
            return sb.ToString();
        }

        static float Inertia(Rigidbody rb, ConfigurableJoint j)
        {
            var ax = Quaternion.Inverse(rb.rotation * rb.inertiaTensorRotation) * rb.transform.right; var t = rb.inertiaTensor;
            var r = rb.worldCenterOfMass - j.transform.TransformPoint(j.anchor); r -= Vector3.Dot(r, rb.transform.right) * rb.transform.right;
            return t.x * ax.x * ax.x + t.y * ax.y * ax.y + t.z * ax.z * ax.z + rb.mass * r.sqrMagnitude;
        }

        struct PairInfo { public int step, n; public bool ccd; public EntityId other; public float limit, sep, dt, t; public Vector3 normal; }
        static string _pairOf; static int _pairStep; static float _pairTime; static readonly System.Collections.Concurrent.ConcurrentBag<PairInfo> _pairLog = new System.Collections.Concurrent.ConcurrentBag<PairInfo>();
        static readonly HashSet<EntityId> _pairIds = new HashSet<EntityId>();

        static void PairStep(Crash.CrashGauges g) => PairStep(0f);
        static void PairStep(float dt)
        {
            _pairTime += dt;   // nur in der Gewalt-Sandbox: Ende dieses Schritts
            if (_pairStep++ == 0)
            {
                var rig = Object.FindAnyObjectByType<Crash.CrashRig>(); var rd = rig.Humans.Count > 0 ? rig.Humans[0].Rd : rig.Ragdoll;
                foreach (var c in rd.Segments[_pairOf].GetComponentsInChildren<Collider>()) { _pairIds.Add(c.GetEntityId()); Say($"  Kollider {c.GetType().Name} {c.name} an {_pairOf}: {c.bounds.size}"); }
                Physics.ContactModifyEvent -= PairSee; Physics.ContactModifyEvent += PairSee; Physics.ContactModifyEventCCD -= PairSeeCcd; Physics.ContactModifyEventCCD += PairSeeCcd;
            }
        }

        static void PairSee(PhysicsScene s, Unity.Collections.NativeArray<ModifiableContactPair> pairs) => PairLog(pairs, false);
        static void PairSeeCcd(PhysicsScene s, Unity.Collections.NativeArray<ModifiableContactPair> pairs) => PairLog(pairs, true);
        static void PairLog(Unity.Collections.NativeArray<ModifiableContactPair> pairs, bool ccd)
        {
            foreach (var p in pairs)
            {
                bool a = _pairIds.Contains(p.colliderEntityId); if (!a && !_pairIds.Contains(p.otherColliderEntityId)) continue;
                var i = new PairInfo { step = _pairStep, dt = Crash.SoftContact.StepDt, t = _pairTime, n = p.contactCount, ccd = ccd, other = a ? p.otherColliderEntityId : p.colliderEntityId };
                for (int k = 0; k < p.contactCount; k++) { i.limit += p.GetMaxImpulse(k); i.sep = Mathf.Min(i.sep, p.GetSeparation(k)); i.normal = p.GetNormal(k); }
                _pairLog.Add(i);
            }
        }

        class Probe { public int From, To, Step; public string Name; public string[] Expr; public bool[] Vec; public int Count; public Crash.CrashGauges Of; public readonly StringBuilder Rows = new StringBuilder(); }
        static Probe _probe;

        static void Sample(Crash.CrashGauges g)
        {
            var p = _probe; if (p == null) return;
            if (p.Of == null) p.Of = g; if (p.Of != g) return;      // Szenario: nur die erste Person
            int step = p.Step++; if (step < p.From || step > p.To) return;
            var vals = p.Expr.Select(e => new Parser(e).Expr()).ToArray();
            if (p.Vec == null) p.Vec = vals.Select(v => v is Vector3).ToArray();
            p.Rows.Append(string.Join(";", vals.SelectMany(v => v is Vector3 ? new[] { ((Vector3)v).x, ((Vector3)v).y, ((Vector3)v).z }.Select(f => (object)f) : new[] { v })
                                               .Select(v => v is IConvertible && !(v is string) ? Num(v).ToString("G6", CultureInfo.InvariantCulture) : v?.ToString()))).Append('\n');
            p.Count++;
        }

        static bool Test(string cond)
        {
            var p = new Parser(cond); var a = p.Expr(); string op = p.Operator(); var b = p.Expr();
            if (op == "==" || op == "!=")
            {
                bool eq = a == null || a is Object o && o == null ? b == null : b != null && (a is IConvertible && b is IConvertible && !(a is string) && !(a is bool) && !(a is Enum)
                          ? Math.Abs(Num(a) - Num(b)) < 1e-9 : a.ToString() == b.ToString());
                return eq == (op == "==");
            }
            return op == ">" ? Num(a) > Num(b) : Num(a) < Num(b);
        }

        static double Num(object o) => Convert.ToDouble(o, CultureInfo.InvariantCulture);

        // ---------------------------------------------------------------- Oberfläche

        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        static bool Press(string text)
        {
            foreach (var b in Object.FindObjectsByType<UnityEngine.UI.Button>())
            {
                if (!b.isActiveAndEnabled || !b.interactable) continue;
                var l = b.GetComponentsInChildren<TMPro.TMP_Text>().Select(x => x.text).Append(b.name);
                if (l.Any(x => x != null && Plain(x).IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0)) { b.onClick.Invoke(); return true; }
            }
            foreach (var d in Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>())
            {
                if (d.rootVisualElement == null) continue;
                foreach (var b in UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Button>(d.rootVisualElement).ToList())
                {
                    var l = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.TextElement>(b).ToList().Select(x => x.text).Append(b.text);
                    if (!l.Any(x => x != null && Plain(x).IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                    using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
                    return true;
                }
            }
            return false;
        }

        static string Plain(string s) => System.Text.RegularExpressions.Regex.Replace(s ?? "", "<[^>]+>", "");

        static string Texts()
        {
            var sb = new StringBuilder();
            foreach (var t in Object.FindObjectsByType<TMPro.TMP_Text>().Where(t => t.isActiveAndEnabled && !string.IsNullOrWhiteSpace(t.text)).OrderBy(t => PathOf(t.transform)))
                sb.AppendLine($"  [{PathOf(t.transform)}] {Plain(t.text).Replace("\n", " ⏎ ")}");
            foreach (var d in Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>())
                if (d.rootVisualElement != null)
                    foreach (var t in UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.TextElement>(d.rootVisualElement).ToList().Where(t => !string.IsNullOrWhiteSpace(t.text)))
                        sb.AppendLine($"  (UITK {t.worldBound.x:0},{t.worldBound.y:0} {t.worldBound.width:0}x{t.worldBound.height:0}) {Plain(t.text)}");
            return sb.ToString();
        }

        // ---------------------------------------------------------------- Ausdrücke

        static readonly Dictionary<string, object> Vars = new Dictionary<string, object>();
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;

        static string Show(object o)
        {
            if (o == null || o is Object u && u == null) return "null";
            if (o is string s) return s;
            if (o is Vector3 v) return $"({v.x:0.####}, {v.y:0.####}, {v.z:0.####})";
            if (o is float || o is double) return Num(o).ToString("0.#####", CultureInfo.InvariantCulture);
            if (o is IDictionary d) return $"{d.Count} Einträge: " + string.Join("; ", d.Keys.Cast<object>().Take(60).Select(k => Show(k) + "=" + Show(d[k])));
            if (o is IEnumerable e && !(o is Transform)) { var l = e.Cast<object>().ToList(); return $"{l.Count} Einträge: " + string.Join("; ", l.Take(60).Select(Show)); }
            return o.ToString();
        }

        static string Dump(object o)
        {
            if (o == null) return " null";
            if (o is IEnumerable e && !(o is string) && !(o is Transform)) return string.Concat(e.Cast<object>().Take(40).Select((x, i) => $"\n  [{i}]" + (x == null || x is string || x.GetType().IsPrimitive ? " " + Show(x) : Dump(x))));
            var sb = new StringBuilder();
            foreach (var f in o.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance)) sb.Append($"\n    {f.Name} = {Cut(Show(f.GetValue(o)))}");
            return sb.Length > 0 ? sb.ToString() : " " + Show(o);
        }

        static string Cut(string s) => s.Length > 400 ? s.Substring(0, 400) + "…" : s;

        static Type FindType(string name)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies().OrderBy(a => a.GetName().Name == "Assembly-CSharp" ? 0 : a.GetName().Name.StartsWith("UnityEngine") ? 1 : 2))
            {
                Type[] ts; try { ts = asm.GetTypes(); } catch (ReflectionTypeLoadException ex) { ts = ex.Types.Where(t => t != null).ToArray(); }
                var hit = ts.FirstOrDefault(t => t.Name == name && !t.IsNested) ?? ts.FirstOrDefault(t => t.Name == name);
                if (hit != null) return hit;
            }
            return null;
        }

        static object Instance(Type t) =>
            typeof(Object).IsAssignableFrom(t) ? (object)Object.FindObjectsByType(t, FindObjectsInactive.Include).FirstOrDefault() : null;

        static MemberInfo Member(Type t, string name)
        {
            for (; t != null; t = t.BaseType)
            {
                var m = t.GetMember(name, MemberTypes.Field | MemberTypes.Property, Any | BindingFlags.DeclaredOnly).FirstOrDefault();
                if (m != null) return m;
            }
            return null;
        }

        static object GetMember(object owner, string name)
        {
            var type = owner as Type ?? owner?.GetType() ?? throw new Exception("null hat kein Feld „" + name + "“");
            var m = Member(type, name) ?? throw new Exception(type.Name + " hat kein Feld „" + name + "“");
            bool isStatic = m is FieldInfo f0 ? f0.IsStatic : ((PropertyInfo)m).GetGetMethod(true).IsStatic;
            var inst = isStatic ? null : owner is Type ty ? Instance(ty) ?? throw new Exception("keine Instanz von " + ty.Name) : owner;
            return m is FieldInfo f ? f.GetValue(inst) : ((PropertyInfo)m).GetValue(inst);
        }

        static void SetMember(object owner, string name, object v)
        {
            var type = owner as Type ?? owner.GetType(); var m = Member(type, name) ?? throw new Exception(type.Name + " hat kein Feld „" + name + "“");
            bool isStatic = m is FieldInfo f0 ? f0.IsStatic : ((PropertyInfo)m).GetSetMethod(true).IsStatic;
            var inst = isStatic ? null : owner is Type ty ? Instance(ty) : owner;
            if (m is FieldInfo f) f.SetValue(inst, Convert_(v, f.FieldType)); else { var p = (PropertyInfo)m; p.SetValue(inst, Convert_(v, p.PropertyType)); }
        }

        static object Convert_(object v, Type t)
        {
            if (v == null || t.IsInstanceOfType(v)) return v;
            t = Nullable.GetUnderlyingType(t) ?? t;
            if (t.IsEnum) return v is string s ? Enum.Parse(t, s, true) : Enum.ToObject(t, System.Convert.ToInt32(v));
            if (v is Vector3 w && t == typeof(Vector2)) return new Vector2(w.x, w.y);
            return System.Convert.ChangeType(v, t, CultureInfo.InvariantCulture);
        }

        static object Call(object owner, string name, object[] args)
        {
            var type = owner as Type ?? owner?.GetType() ?? throw new Exception("null hat keine Methode „" + name + "“");
            Exception last = null;
            for (var t = type; t != null; t = t.BaseType)
                foreach (var m in t.GetMethods(Any | BindingFlags.DeclaredOnly).Where(m => m.Name == name && !m.IsGenericMethodDefinition))
                {
                    var ps = m.GetParameters();
                    if (ps.Length < args.Length || ps.Skip(args.Length).Any(p => !p.IsOptional)) continue;
                    var conv = new object[ps.Length];
                    try { for (int i = 0; i < ps.Length; i++) conv[i] = i < args.Length ? Convert_(args[i], ps[i].ParameterType) : ps[i].DefaultValue; }
                    catch (Exception e) { last = e; continue; }
                    var inst = m.IsStatic ? null : owner is Type ty ? Instance(ty) ?? throw new Exception("keine Instanz von " + ty.Name) : owner;
                    var r = m.Invoke(inst, conv);
                    if (r is IEnumerator co && inst is MonoBehaviour mb && m.ReturnType == typeof(IEnumerator)) { mb.StartCoroutine(co); return "Coroutine gestartet"; }
                    return r;
                }
            throw new Exception($"{type.Name}.{name} mit {args.Length} Argumenten nicht gefunden" + (last != null ? " (" + last.Message + ")" : ""));
        }

        /// <summary>
        /// Ausdrücke: Zahlen, "Text", true/false/null, v(x, y, z), ray(Ursprung, Richtung), Variablen, Typname (statisch oder erste
        /// Instanz in der Szene), .Feld, .Methode(…), [Index oder "Schlüssel"], + und - für Zahlen und Vektoren.
        /// </summary>
        class Parser
        {
            readonly string _s; int _i;
            public Parser(string s) { _s = s; }
            void Ws() { while (_i < _s.Length && char.IsWhiteSpace(_s[_i])) _i++; }
            public bool End { get { Ws(); return _i >= _s.Length; } }
            char Peek { get { Ws(); return _i < _s.Length ? _s[_i] : '\0'; } }
            void Need(char c) { if (Peek != c) throw new Exception($"„{c}“ erwartet an Stelle {_i}: {_s}"); _i++; }

            public string Operator()
            {
                Ws();
                string op = _i + 1 < _s.Length && _s[_i + 1] == '=' ? _s.Substring(_i, 2) : _s.Substring(_i, 1);
                _i += op.Length; return op;
            }

            public object Expr()
            {
                var a = Term();
                while (true)
                {
                    // Vorzeichen nur als Rechenzeichen, wenn danach ein Leerzeichen steht („v(..) -1“ bleiben zwei Werte)
                    Ws();
                    if (_i + 1 >= _s.Length || (_s[_i] != '+' && _s[_i] != '-' && _s[_i] != '*') || _s[_i + 1] != ' ') return a;
                    char op = _s[_i++]; var b = Term();
                    if (op == '*') a = a is Vector3 va ? (object)(va * (float)Num(b)) : b is Vector3 vb ? vb * (float)Num(a) : (object)(Num(a) * Num(b));
                    else if (a is Vector3 x) a = op == '+' ? x + (Vector3)b : x - (Vector3)b;
                    else a = op == '+' ? Num(a) + Num(b) : Num(a) - Num(b);
                }
            }

            object[] Args(char close)
            {
                var l = new List<object>();
                if (Peek == close) { _i++; return l.ToArray(); }
                while (true) { l.Add(Expr()); if (Peek == ',') { _i++; continue; } Need(close); return l.ToArray(); }
            }

            string Ident() { Ws(); int s = _i; while (_i < _s.Length && (char.IsLetterOrDigit(_s[_i]) || _s[_i] == '_')) _i++; return _s.Substring(s, _i - s); }

            object Term()
            {
                char c = Peek; object cur;
                if (c == '"') { int e = _s.IndexOf('"', _i + 1); cur = _s.Substring(_i + 1, e - _i - 1); _i = e + 1; }
                else if (c == '(') { _i++; cur = Expr(); Need(')'); }
                else if (char.IsDigit(c) || c == '-' || c == '.')
                {
                    int s = _i; _i++;
                    while (_i < _s.Length && (char.IsDigit(_s[_i]) || _s[_i] == '.' || _s[_i] == 'e' || (_s[_i] == '-' && _s[_i - 1] == 'e'))) _i++;
                    string num = _s.Substring(s, _i - s);
                    return num.Contains('.') || num.Contains('e') ? double.Parse(num, CultureInfo.InvariantCulture) : (object)int.Parse(num, CultureInfo.InvariantCulture);
                }
                else
                {
                    string id = Ident();
                    if (id.Length == 0) throw new Exception($"Ausdruck erwartet an Stelle {_i}: {_s}");
                    if (id == "true") return true; if (id == "false") return false; if (id == "null") return null;
                    if (id == "v" && Peek == '(') { _i++; var a = Args(')'); cur = new Vector3((float)Num(a[0]), (float)Num(a[1]), (float)Num(a[2])); }
                    else if (id == "ray" && Peek == '(') { _i++; var a = Args(')'); cur = new Ray((Vector3)a[0], (Vector3)a[1]); }
                    else if ((id == "max" || id == "min" || id == "argmax" || id == "argmin") && Peek == '(')
                    {
                        _i++; var l = ((IEnumerable)Args(')')[0]).Cast<object>().Select(Num).ToList(); int k = 0;
                        for (int n = 1; n < l.Count; n++) if (id.EndsWith("max") ? l[n] > l[k] : l[n] < l[k]) k = n;
                        cur = l.Count == 0 ? null : id.StartsWith("arg") ? (object)k : l[k];
                    }
                    else if (id == "instanz" && Peek == '(') { _i++; var a = Args(')'); cur = Instance(FindType((string)a[0])); }
                    else if (id == "objekt" && Peek == '(') { _i++; var a = Args(')'); cur = GameObject.Find((string)a[0]) ?? (object)Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).FirstOrDefault(t => t.name == (string)a[0])?.gameObject; }
                    else if (!Vars.TryGetValue(id, out cur)) cur = FindType(id) ?? throw new Exception("unbekannt: " + id);
                }
                while (_i < _s.Length)
                {
                    if (_s[_i] == '.')
                    {
                        _i++; string id = Ident();
                        if (_i < _s.Length && _s[_i] == '(') { _i++; cur = Call(cur, id, Args(')')); } else cur = GetMember(cur, id);
                    }
                    else if (_s[_i] == '[')
                    {
                        _i++; var k = Args(']')[0];
                        if (cur is IDictionary d) cur = d[Convert_(k, cur.GetType().GetGenericArguments()[0])];
                        else if (cur is IList l) cur = l[System.Convert.ToInt32(k)];
                        else cur = ((IEnumerable)cur).Cast<object>().ElementAt(System.Convert.ToInt32(k));
                    }
                    else break;
                }
                return cur is Type tt && typeof(Object).IsAssignableFrom(tt) && (_i >= _s.Length || _s[_i] == ' ' || _s[_i] == ')' || _s[_i] == ',') ? Instance(tt) : cur;
            }
        }
    }
}
