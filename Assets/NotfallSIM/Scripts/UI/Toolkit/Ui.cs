using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace NotfallSIM.UI.Toolkit
{
    /// <summary>
    /// Neue Oberfläche (UI Toolkit, Stil „klinisch-modern“): legt zur Laufzeit ein UIDocument mit Panel-Einstellungen,
    /// Laufzeit-Theme und der Stilvorlage Resources/UI/NotfallSIM.uss an. Bezugsgröße 1440 × 900 wie im Entwurf.
    /// </summary>
    public static class UiHost
    {
        public const string ThemePath = "UI/NotfallTheme", StylePath = "UI/NotfallSIM";

        /// <summary>Theme und Stilvorlage vorhanden (sonst bleibt die alte Oberfläche).</summary>
        public static bool Available => Resources.Load<ThemeStyleSheet>(ThemePath) != null && Resources.Load<StyleSheet>(StylePath) != null;

        /// <summary>UIDocument als Kind von <paramref name="owner"/>; gibt das Wurzelelement (Klasse ns-root) zurück.</summary>
        public static VisualElement Create(Transform owner, string name, int sortingOrder = 0)
        {
            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.name = name + " (Panel)";
            ps.themeStyleSheet = Resources.Load<ThemeStyleSheet>(ThemePath);
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1440, 900);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 0.5f;
            ps.sortingOrder = sortingOrder;
            var go = new GameObject(name);
            go.transform.SetParent(owner, false);
            var doc = go.AddComponent<UIDocument>();
            doc.panelSettings = ps;
            var root = doc.rootVisualElement;
            root.styleSheets.Add(Resources.Load<StyleSheet>(StylePath));
            var ns = new VisualElement { name = "ns-root" };
            ns.AddToClassList("ns-root");
            root.Add(ns);
            return ns;
        }
    }

    /// <summary>Bausteine für Ansichten im Stil des Entwurfs.</summary>
    public static class Ui
    {
        public static VisualElement Div(VisualElement parent, params string[] classes)
        {
            var e = new VisualElement();
            foreach (var c in classes) e.AddToClassList(c);
            parent?.Add(e);
            return e;
        }

        public static VisualElement Row(VisualElement parent, params string[] classes)
        {
            var e = Div(parent, classes);
            e.style.flexDirection = FlexDirection.Row;
            return e;
        }

        public static Label Text(VisualElement parent, string text, params string[] classes)
        {
            var l = new Label(text);
            foreach (var c in classes) l.AddToClassList(c);
            parent?.Add(l);
            return l;
        }

        /// <summary>Abschnittsüberschrift in Versalien (USS kennt kein text-transform).</summary>
        public static Label Section(VisualElement parent, string text) => Text(parent, text.ToUpperInvariant(), "ns-label");

        public static Button Button(VisualElement parent, string text, Action onClick, params string[] classes)
        {
            var b = new Button(onClick) { text = text };
            b.AddToClassList("ns-btn");
            foreach (var c in classes) b.AddToClassList(c);
            parent?.Add(b);
            return b;
        }

        public static void Gap(VisualElement parent, float px)
        {
            var g = new VisualElement();
            g.style.height = px; g.style.width = px; g.style.flexShrink = 0;
            parent.Add(g);
        }

        /// <summary>Aufzählungspunkt mit Akzentpunkt.</summary>
        public static void Bullet(VisualElement parent, string text)
        {
            var r = Row(parent, "ns-bullet-row");
            Div(r, "ns-bullet");
            Text(r, text, "ns-bullet-text");
        }

        /// <summary>
        /// Segmentschalter: alle Optionen sichtbar, die gewählte hervorgehoben. <paramref name="selected"/> liefert die aktuelle
        /// Auswahl (wird bei jedem Refresh gelesen), <paramref name="pick"/> setzt sie.
        /// </summary>
        public static Segmented Segmented(VisualElement parent, string label, string[] options, Func<int> selected, Action<int> pick)
        {
            var box = Div(parent);
            Text(box, label, "ns-small").style.marginBottom = 6;
            var seg = Row(box, "ns-seg");
            var s = new Segmented { Root = box, Selected = selected };
            for (int i = 0; i < options.Length; i++)
            {
                int k = i;
                var b = new Button(() => { pick(k); s.Refresh(); }) { text = options[i] };
                b.AddToClassList("ns-seg-item");
                seg.Add(b);
                s.Items.Add(b);
            }
            s.Refresh();
            return s;
        }

        /// <summary>Auswahl mit Pfeilen (für viele Optionen, z. B. Körperbau).</summary>
        public static Label Stepper(VisualElement parent, string label, Action prev, Action next)
        {
            var box = Div(parent);
            Text(box, label, "ns-small").style.marginBottom = 6;
            var r = Row(box, "ns-stepper");
            var p = new Button(prev) { text = "‹" }; p.AddToClassList("ns-stepper-btn"); r.Add(p);
            var v = Text(r, "", "ns-stepper-value");
            var n = new Button(next) { text = "›" }; n.AddToClassList("ns-stepper-btn"); r.Add(n);
            return v;
        }

        public static void SetSelected(VisualElement e, string cls, bool on)
        {
            if (on) e.AddToClassList(cls); else e.RemoveFromClassList(cls);
        }
    }

    public class Segmented
    {
        public VisualElement Root;
        public readonly List<Button> Items = new List<Button>();
        public Func<int> Selected;
        public void Refresh()
        {
            int sel = Selected();
            for (int i = 0; i < Items.Count; i++) Ui.SetSelected(Items[i], "ns-seg-item--on", i == sel);
        }
    }
}
