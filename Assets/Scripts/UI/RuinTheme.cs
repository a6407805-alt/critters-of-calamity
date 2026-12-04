using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CrittersOfCalamity.UI
{
    /// <summary>
    /// The look of the interface (see Docs/OVERGROWN_RELIC_UI_PROMPT.md): chunky carved sandstone-and-bronze frames with a
    /// dark outline around flat, almost-black olive panels, cream text, moss on the top corners of the big windows, moss
    /// green for "you can do this now" and ember red for endings and warnings. No texture ever sits behind text.
    /// </summary>
    public static class RuinTheme
    {
        // The overgrown relic palette
        public static readonly Color Outline = Hex("#1A140C");
        public static readonly Color SandShadow = Hex("#7A5A32");
        public static readonly Color Sandstone = Hex("#B08A52");
        public static readonly Color Panel = Hex("#1E2418");
        public static readonly Color PanelRaised = Hex("#2A3222");
        public static readonly Color Cream = Hex("#F2E8CF");
        public static readonly Color Muted = Hex("#B9AE92");
        public static readonly Color Leaf = Hex("#3E6B2A");
        public static readonly Color SkyTeal = Hex("#6FA9A0");
        public static readonly Color Plate = Hex("#EDE4CC");   // the one light reading plate (rules text, dark ink on it)

        // Older names, kept so every screen picks up the new palette
        public static readonly Color Walnut = Panel;
        public static readonly Color Bark = PanelRaised;
        public static readonly Color Stone = PanelRaised;
        public static readonly Color Bronze = Hex("#E2C27E");
        public static readonly Color Parchment = Cream;
        public static readonly Color ParchmentShade = Muted;
        public static readonly Color Ink = Hex("#1A140C");
        public static readonly Color Moss = Hex("#6FA33A");
        public static readonly Color DeepForest = Leaf;
        public static readonly Color Ember = Hex("#B4432A");
        public static readonly Color EmberText = Hex("#F08C72");

        static Font _body, _bold, _heading;
        static Sprite _panel, _button, _frame, _moss, _slot;

        public static Font Body => _body != null ? _body : (_body = LoadFont("Fonts/AlegreyaSans-Medium"));
        public static Font Bold => _bold != null ? _bold : (_bold = LoadFont("Fonts/AlegreyaSans-Bold"));
        public static Font Heading => _heading != null ? _heading : (_heading = LoadFont("Fonts/Cinzel-Bold"));

        /// <summary>Flat white: every panel and button interior is one flat color, tinted.</summary>
        public static Sprite PanelSprite => _panel != null ? _panel : (_panel = LoadSprite("ui_panel", 0f));
        public static Sprite StoneSprite => PanelSprite;
        public static Sprite ParchmentSprite => PanelSprite;
        /// <summary>The thin carved frame drawn over buttons.</summary>
        public static Sprite ButtonSprite => _button != null ? _button : (_button = LoadSprite("ui_button", 10f));
        /// <summary>The thick carved block frame of the big windows (its edges tile, so the blocks never stretch).</summary>
        public static Sprite FrameSprite => _frame != null ? _frame : (_frame = LoadSprite("ui_frame", 20f));
        public static Sprite SlotSprite => _slot != null ? _slot : (_slot = LoadSprite("ui_slot", 10f));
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
            tex.filterMode = FilterMode.Point;   // pixel-art frames and moss stay crisp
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
            bool brown = c.r > c.b && max - min < 0.40f && l < 0.5f;   // the old walnut and bark panels
            if (!grey && !slate && !brown) return c;
            // greys, slates and browns become the dark olive of the panels, keeping their order (lighter stays lighter)
            float t = 0.10f + Mathf.Clamp01(l) * 0.24f;
            return new Color(Mathf.Clamp01(t * 0.92f), Mathf.Clamp01(t * 1.10f), Mathf.Clamp01(t * 0.73f), c.a);
        }

        /// <summary>A full-screen dimming layer (pure black, see-through): no texture.</summary>
        public static bool IsShade(Color c) => Mathf.Max(c.r, Mathf.Max(c.g, c.b)) < 0.03f && c.a < 0.95f;

        /// <summary>Light, warm colors are paper: they get the parchment texture.</summary>
        public static bool IsPaper(Color c) => Lum(c) > 0.68f && c.r >= c.b && c.a > 0.5f;

        /// <summary>Dresses a plain panel Image as carved stone, parchment or (for shades) leaves it flat.</summary>
        public static void StylePanel(Image img, Color requested)
        {
            if (IsShade(requested) || requested.a < 0.05f) { img.color = requested; return; }
            img.sprite = PanelSprite;
            img.type = Image.Type.Simple;
            if (IsPaper(requested)) { img.color = new Color(Plate.r, Plate.g, Plate.b, requested.a); return; }   // flat reading plate, no texture
            img.color = Warm(requested);
        }

        public static void StyleButton(Button btn, Image img, Color requested)
        {
            var w = Warm(requested);
            img.sprite = PanelSprite;
            img.type = Image.Type.Simple;
            img.color = Darkest(w, 0.30f);   // cream labels need a dark enough fill behind them
            // the carved frame sits over the flat fill, under the label, and isn't tinted by hover or press
            if (img.transform.Find("BtnFrame") == null && ButtonSprite != null)
            {
                var f = new GameObject("BtnFrame", typeof(RectTransform), typeof(Image));
                f.transform.SetParent(img.transform, false);
                var frt = f.GetComponent<RectTransform>();
                frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
                var fi = f.GetComponent<Image>();
                fi.sprite = ButtonSprite; fi.type = Image.Type.Sliced; fi.raycastTarget = false;
                fi.pixelsPerUnitMultiplier = 0.75f;   // drawn a little larger, so the carved band reads at button size
                f.transform.SetAsFirstSibling();
            }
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
            fimg.sprite = FrameSprite; fimg.type = Image.Type.Tiled; fimg.raycastTarget = false; fimg.fillCenter = false;
            frame.transform.SetAsFirstSibling();

            if (moss && MossSprite != null)
            {
                // a clump of moss with hanging vines over each top corner (mirrored on the right)
                for (int side = 0; side < 2; side++)
                {
                    var m = new GameObject(side == 0 ? "RuinMoss" : "RuinMossRight", typeof(RectTransform), typeof(Image), typeof(KeepOnTop));
                    m.transform.SetParent(win, false);
                    var mrt = m.GetComponent<RectTransform>();
                    mrt.anchorMin = mrt.anchorMax = new Vector2(side, 1f);
                    mrt.pivot = new Vector2(0f, 1f);
                    mrt.sizeDelta = new Vector2(96f, 96f);
                    mrt.anchoredPosition = side == 0 ? new Vector2(-12f, 10f) : new Vector2(12f, 10f);
                    if (side == 1) mrt.localScale = new Vector3(-1f, 1f, 1f);
                    var mimg = m.GetComponent<Image>();
                    mimg.sprite = MossSprite; mimg.raycastTarget = false;
                }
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
