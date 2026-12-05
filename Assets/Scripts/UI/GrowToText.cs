using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CrittersOfCalamity.UI
{
    /// <summary>
    /// Makes a laid-out button or label at least as tall as its text needs, so long descriptions wrap onto more lines
    /// instead of being cut off. It outranks a LayoutElement's fixed preferred height (which becomes the minimum).
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class GrowToText : UIBehaviour, ILayoutElement
    {
        public float MinHeight = 34f;
        public float Padding = 12f;
        Text _text;

        Text Label => _text != null ? _text : (_text = GetComponent<Text>() ?? GetComponentInChildren<Text>(true));

        public static GrowToText On(Component c, float minHeight, float padding = 12f)
        {
            var g = c.gameObject.GetComponent<GrowToText>() ?? c.gameObject.AddComponent<GrowToText>();
            g.MinHeight = minHeight;
            g.Padding = padding;
            var t = g.Label;
            if (t != null) { t.resizeTextForBestFit = false; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; }
            return g;
        }

        public float preferredHeight
        {
            get
            {
                var t = Label;
                if (t == null) return MinHeight;
                // the label's own height is the parent's height minus its insets
                var rt = (RectTransform)t.transform;
                float inset = rt == transform ? 0f : Mathf.Max(0f, -rt.sizeDelta.y);
                return Mathf.Max(MinHeight, t.preferredHeight + inset + Padding);
            }
        }

        public float minHeight => MinHeight;
        public float flexibleHeight => -1f;
        public float minWidth => -1f;
        public float preferredWidth => -1f;
        public float flexibleWidth => -1f;
        public float maxWidth => -1f;
        public float maxHeight => -1f;
        public int layoutPriority => 2;
        public void CalculateLayoutInputHorizontal() { }
        public void CalculateLayoutInputVertical() { }

        float _lastWidth = -1f;

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            // only a new width changes how the text wraps (height changes are our own doing)
            float w = ((RectTransform)transform).rect.width;
            if (!isActiveAndEnabled || Mathf.Approximately(w, _lastWidth)) return;
            _lastWidth = w;
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
        }
    }
}
