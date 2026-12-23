using UnityEngine;
using UnityEngine.UI;

namespace NotfallSIM.UI
{
    /// <summary>
    /// Macht einen langen Teil eines Panels (z. B. die Maßnahmenknöpfe) scrollbar, sobald das Panel nicht mehr zwischen die Knöpfe
    /// oben links und den unteren Rand passt. Die Höhe folgt der Fenstergröße und der eingestellten Panelgröße (Ansicht &amp; Ton).
    /// </summary>
    public class ScrollFit : MonoBehaviour
    {
        const float MinHeight = 120, BarWidth = 8;
        RectTransform _panel, _content, _bar;
        LayoutElement _size;
        ScrollRect _scroll;
        float _top, _bottom;

        /// <summary><paramref name="content"/> in einen scrollbaren Ausschnitt setzen; top/bottom = freier Rand des Panels zum Bildschirm.</summary>
        public static ScrollFit Wrap(RectTransform panel, RectTransform content, float top, float bottom)
        {
            var done = content.GetComponentInParent<ScrollFit>();
            if (done != null) return done;
            var view = new GameObject(content.name + "-Ausschnitt", typeof(RectTransform));
            view.transform.SetParent(panel, false);
            view.transform.SetSiblingIndex(content.GetSiblingIndex());
            view.AddComponent<Image>().color = new Color(0, 0, 0, 0);   // nimmt das Mausrad auch zwischen den Knöpfen an
            view.AddComponent<RectMask2D>();
            var f = view.AddComponent<ScrollFit>();
            f._panel = panel; f._content = content; f._top = top; f._bottom = bottom;
            f._size = view.AddComponent<LayoutElement>();
            f._size.preferredHeight = MinHeight; f._size.minHeight = MinHeight;
            content.SetParent(view.transform, false);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
            content.anchoredPosition = new Vector2(-BarWidth / 2, 0); content.sizeDelta = new Vector2(-BarWidth, 0);   // rechts Platz für den Balken
            var fit = content.GetComponent<ContentSizeFitter>();
            if (fit == null) fit = content.gameObject.AddComponent<ContentSizeFitter>();   // kein ??: Unity-„Fake-null“
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained; fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            f._scroll = view.AddComponent<ScrollRect>();
            f._scroll.viewport = (RectTransform)view.transform; f._scroll.content = content;
            f._scroll.horizontal = false; f._scroll.movementType = ScrollRect.MovementType.Clamped; f._scroll.scrollSensitivity = 30;
            // schmaler Balken rechts zeigt, dass es weitergeht
            f._bar = RuntimeUi.Panel(view.transform, "Balken", new Color(1, 1, 1, 0.35f));
            f._bar.GetComponent<Image>().raycastTarget = false;
            f._bar.anchorMin = f._bar.anchorMax = f._bar.pivot = new Vector2(1, 1);
            return f;
        }

        void LateUpdate()
        {
            if (_panel == null || _content == null) return;
            var canvas = _panel.GetComponentInParent<Canvas>();
            if (canvas == null) return;
            float full = LayoutUtility.GetPreferredHeight(_content);
            float room = (((RectTransform)canvas.rootCanvas.transform).rect.height - _top - _bottom) / Mathf.Max(0.1f, _panel.localScale.y);
            float others = LayoutUtility.GetPreferredHeight(_panel) - _size.preferredHeight;
            float h = Mathf.Round(Mathf.Clamp(room - others, MinHeight, Mathf.Max(MinHeight, full)));
            if (Mathf.Abs(h - _size.preferredHeight) > 0.5f) { _size.preferredHeight = h; _size.minHeight = h; }
            bool more = full > h + 1;
            _bar.gameObject.SetActive(more);
            if (!more) return;
            float len = Mathf.Max(24, h * h / full);
            _bar.sizeDelta = new Vector2(4, len);
            _bar.anchoredPosition = new Vector2(0, -(1 - _scroll.verticalNormalizedPosition) * (h - len));
        }
    }
}
