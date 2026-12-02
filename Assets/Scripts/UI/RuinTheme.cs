using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CrittersOfCalamity.UI
{
    /// <summary>
    /// The look of the interface, taken from the relic cards (see Docs/RUINS_STYLE_PROMPT.md): carved stone and walnut
    /// slabs, a bronze inlay, parchment for reading, moss on the biggest windows, ember red for endings and warnings.
    /// </summary>
    public static class RuinTheme
    {
        public static readonly Color Walnut = Hex("#3B2A1A");
        public static readonly Color Bark = Hex("#6B4A2B");
        public static readonly Color Stone = Hex("#5C5448");
        public static readonly Color Bronze = Hex("#C9A85C");
        public static readonly Color Parchment = Hex("#E3D4B6");
        public static readonly Color ParchmentShade = Hex("#D6C4A0");
        public static readonly Color Ink = Hex("#2B1D12");
        public static readonly Color Moss = Hex("#6F9A3A");
        public static readonly Color DeepForest = Hex("#3A5B36");
        public static readonly Color Ember = Hex("#9A3522");
        public static readonly Color EmberText = Hex("#E0806A");

        static Font _body, _bold, _heading;
        static Sprite _stone, _button, _frame, _parchment, _moss;

        public static Font Body => _body != null ? _body : (_body = LoadFont("Fonts/LibreBaskerville-Regular"));
        public static Font Bold => _bold != null ? _bold : (_bold = LoadFont("Fonts/LibreBaskerville-Bold"));
        public static Font Heading => _heading != null ? _heading : (_heading = LoadFont("Fonts/Cinzel-Bold"));

        public static Sprite StoneSprite => _stone != null ? _stone : (_stone = LoadSprite("ui_stone", 12f));
        public static Sprite ButtonSprite => _button != null ? _button : (_button = LoadSprite("ui_button", 10f));
        public static Sprite FrameSprite => _frame != null ? _frame : (_frame = LoadSprite("ui_frame", 12f));
        public static Sprite ParchmentSprite => _parchment != null ? _parchment : (_parchment = LoadSprite("ui_parchment", 14f));
        public static Sprite MossSprite => _moss != null ? _moss : (_moss = LoadSprite("ui_moss", 0f));

        static Font LoadFont(string path)
        {
            var f = Resources.Load<Font>(path);
            return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        static Sprite LoadSprite(string name, float border)
        {
            var tex = Resources.Load<Texture2D>("UI/" + name);
            if (tex == null) return null;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        static float Lum(Color c) => 0.3f * c.r + 0.59f * c.g + 0.11f * c.b;

        /// <summary>
        /// Panel and button colors are pulled into the ruin palette: greys and cool slate blues become warm stone and walnut
        /// of the same brightness. Saturated colors (faction colors, moss, ember) are left alone.
        /// </summary>
        public static Color Warm(Color c)
        {
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            float l = Lum(c);
            bool grey = max - min < 0.14f;
            bool slate = c.b >= c.r - 0.01f && max - min < 0.36f && l < 0.6f;
            if (!grey && !slate) return c;
            return new Color(Mathf.Clamp01(l * 1.22f), Mathf.Clamp01(l * 0.98f), Mathf.Clamp01(l * 0.70f), c.a);
        }

        /// <summary>A full-screen dimming layer (pure black, see-through): no texture.</summary>
        public static bool IsShade(Color c) => Mathf.Max(c.r, Mathf.Max(c.g, c.b)) < 0.03f && c.a < 0.95f;

        /// <summary>Light, warm colors are paper: they get the parchment texture.</summary>
        public static bool IsPaper(Color c) => Lum(c) > 0.68f && c.r >= c.b && c.a > 0.5f;

        /// <summary>Dresses a plain panel Image as carved stone, parchment or (for shades) leaves it flat.</summary>
        public static void StylePanel(Image img, Color requested)
        {
            if (IsShade(requested) || requested.a < 0.05f) { img.color = requested; return; }
            if (IsPaper(requested))
            {
                img.sprite = ParchmentSprite;
                img.type = Image.Type.Sliced;
                img.color = new Color(1f, 1f, 1f, requested.a);
                return;
            }
            var w = Warm(requested);
            img.sprite = StoneSprite;
            img.type = Image.Type.Sliced;
            // the stone texture is about 80% bright, so lift the tint to land on the requested color
            img.color = new Color(Mathf.Clamp01(w.r * 1.22f), Mathf.Clamp01(w.g * 1.22f), Mathf.Clamp01(w.b * 1.22f), w.a);
        }

        public static void StyleButton(Button btn, Image img, Color requested)
        {
            var w = Warm(requested);
            img.sprite = ButtonSprite;
            img.type = Image.Type.Sliced;
            img.color = Darkest(w, 0.40f);   // parchment labels need a dark enough tablet behind them
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.25f, 1.2f, 1.1f, 1f);
            cb.selectedColor = Color.white;
            cb.pressedColor = new Color(0.78f, 0.75f, 0.70f, 1f);
            cb.disabledColor = new Color(0.55f, 0.53f, 0.50f, 0.75f);
            cb.colorMultiplier = 1f;
            btn.colors = cb;
        }

        /// <summary>
        /// Turns a panel into a ruin window: bronze inlay frame, moss over the top edge (big windows only), and dragging by
        /// any empty part of it.
        /// </summary>
        public static void MakeWindow(RectTransform win, bool moss, bool draggable)
        {
            if (win == null || win.Find("RuinFrame") != null) return;
            var frame = new GameObject("RuinFrame", typeof(RectTransform), typeof(Image));
            frame.transform.SetParent(win, false);
            var frt = frame.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
            var fimg = frame.GetComponent<Image>();
            fimg.sprite = FrameSprite; fimg.type = Image.Type.Sliced; fimg.raycastTarget = false;
            frame.transform.SetAsFirstSibling();

            if (moss && MossSprite != null)
            {
                var m = new GameObject("RuinMoss", typeof(RectTransform), typeof(Image), typeof(KeepOnTop));
                m.transform.SetParent(win, false);
                var mrt = m.GetComponent<RectTransform>();
                mrt.anchorMin = new Vector2(0f, 1f); mrt.anchorMax = new Vector2(1f, 1f); mrt.pivot = new Vector2(0.5f, 1f);
                mrt.offsetMin = new Vector2(-10f, -44f); mrt.offsetMax = new Vector2(10f, 8f);
                var mimg = m.GetComponent<Image>();
                mimg.sprite = MossSprite; mimg.raycastTarget = false;
            }
            if (draggable && win.GetComponent<DragWindow>() == null) win.gameObject.AddComponent<DragWindow>();
        }

        /// <summary>Scales a color down so its brightness is at most maxLum (hue kept).</summary>
        public static Color Darkest(Color c, float maxLum)
        {
            float l = Lum(c);
            if (l <= maxLum || l <= 0f) return c;
            float k = maxLum / l;
            return new Color(c.r * k, c.g * k, c.b * k, c.a);
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
    }

    /// <summary>Keeps a decoration (the moss) drawn over everything else in its window.</summary>
    public class KeepOnTop : MonoBehaviour
    {
        void OnEnable() => transform.SetAsLastSibling();
        void Start() => transform.SetAsLastSibling();
    }

    /// <summary>Lets the player drag a window around by any part that isn't a button or a scrolling list.</summary>
    public class DragWindow : MonoBehaviour, IBeginDragHandler, IDragHandler
    {
        RectTransform _rt;
        Canvas _canvas;

        public void OnBeginDrag(PointerEventData e)
        {
            _rt = (RectTransform)transform;
            _canvas = GetComponentInParent<Canvas>();
            if (_canvas != null) _canvas = _canvas.rootCanvas;
            transform.SetAsLastSibling();
        }

        public void OnDrag(PointerEventData e)
        {
            if (_rt == null) return;
            float scale = _canvas != null ? _canvas.scaleFactor : 1f;
            _rt.anchoredPosition += e.delta / Mathf.Max(0.01f, scale);
            // keep at least a corner on screen so it can always be dragged back
            var corners = new Vector3[4];
            _rt.GetWorldCorners(corners);
            Vector2 shift = Vector2.zero;
            if (corners[2].x < 60f) shift.x = 60f - corners[2].x;
            if (corners[0].x > Screen.width - 60f) shift.x = Screen.width - 60f - corners[0].x;
            if (corners[2].y < 40f) shift.y = 40f - corners[2].y;
            if (corners[2].y > Screen.height) shift.y = Screen.height - corners[2].y;
            if (shift != Vector2.zero) _rt.anchoredPosition += shift / Mathf.Max(0.01f, scale);
        }
    }
}
