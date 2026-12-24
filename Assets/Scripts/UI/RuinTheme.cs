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

        // same faces as the UI Toolkit screens: Bricolage Grotesque body, Fraunces headings
        public static Font Body => _body != null ? _body : (_body = LoadFont("UIToolkit/Fonts/BricolageGrotesque-Regular"));
        public static Font Bold => _bold != null ? _bold : (_bold = LoadFont("UIToolkit/Fonts/BricolageGrotesque-ExtraBold"));
        public static Font Heading => _heading != null ? _heading : (_heading = LoadFont("UIToolkit/Fonts/Fraunces-SoftBlack"));
        static Font _display;
        /// <summary>The big light display face of the lobby title (Fraunces, soft and light).</summary>
        public static Font Display => _display != null ? _display : (_display = LoadFont("UIToolkit/Fonts/Fraunces-SoftLight"));

        /// <summary>Flat white: every panel and button interior is one flat color, tinted.</summary>
        public static Sprite PanelSprite => _panel != null ? _panel : (_panel = LoadSprite("ui_panel", 0f));
        public static Sprite StoneSprite => PanelSprite;
        public static Sprite ParchmentSprite => PanelSprite;
        /// <summary>The thin carved frame drawn over buttons.</summary>
        public static Sprite ButtonSprite => _button != null ? _button : (_button = LoadToolkitSprite("btn_stone", 14f));
        static Sprite _btnMoss, _btnEmber;
        static Sprite _btnGoldU, _btnBlue;
        public static Sprite ButtonGoldSprite => _btnGoldU != null ? _btnGoldU : (_btnGoldU = LoadToolkitSprite("btn_gold", 14f));
        public static Sprite ButtonBlueSprite => _btnBlue != null ? _btnBlue : (_btnBlue = LoadToolkitSprite("btn_blue", 14f));
        /// <summary>Gives a uGUI button a gold or blue face (StyleButton only picks stone, moss or ember).</summary>
        public static void SetButtonFace(Button btn, Sprite face)
        {
            if (btn == null || face == null) return;
            var img = btn.GetComponent<Image>();
            if (img == null) return;
            img.sprite = face; img.type = Image.Type.Sliced; img.color = Color.white;
        }
        /// <summary>A light grey carved face, tinted to any color (faction ability buttons).</summary>
        public static Sprite ButtonTintSprite => _btnTint != null ? _btnTint : (_btnTint = LoadToolkitSprite("btn_tint", 14f));
        static Sprite _btnTint;
        /// <summary>Gives a uGUI button the carved face in the given color (the stone, moss and ember faces only fit a few hues).</summary>
        public static void SetTintedFace(Button btn, Color color)
        {
            if (btn == null) return;
            var img = btn.GetComponent<Image>();
            var face = ButtonTintSprite;
            if (img == null || face == null) return;
            color.a = 1f;
            img.sprite = face; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1f; img.color = color;
        }
        public static Sprite ButtonMossSprite => _btnMoss != null ? _btnMoss : (_btnMoss = LoadToolkitSprite("btn_moss", 14f));
        public static Sprite ButtonEmberSprite => _btnEmber != null ? _btnEmber : (_btnEmber = LoadToolkitSprite("btn_ember", 14f));
        /// <summary>The thick carved block frame of the big windows (its edges tile, so the blocks never stretch).</summary>
        // the carved sandstone frame of the relic and faction board windows (9-sliced, never tiled)
        public static Sprite FrameSprite => _frame != null ? _frame : (_frame = LoadToolkitSprite("stone_panel", 40f));
        public static Sprite SlotSprite => _slot != null ? _slot : (_slot = LoadSprite("ui_slot", 10f));
        public static Sprite MossSprite => _moss != null ? _moss : (_moss = LoadToolkitSprite("moss_corner", 0f));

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

        /// <summary>A texture shared with the UI Toolkit theme (smooth filtering, left as imported).</summary>
        static Sprite LoadToolkitSprite(string name, float border)
        {
            var tex = Resources.Load<Texture2D>("UIToolkit/Textures/" + name);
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
            if (IsPaper(requested))
            {
                // a parchment reading plate with a bronze edge (dark ink on it)
                var plate = KitSprite("kit_plate", 26f);
                if (plate != null) { img.sprite = plate; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1.6f; img.color = new Color(1f, 1f, 1f, requested.a); return; }
                img.sprite = PanelSprite; img.type = Image.Type.Simple; img.color = new Color(Plate.r, Plate.g, Plate.b, requested.a); return;
            }
            // solid panels are recessed stone slabs with a sandstone edge; see-through ones stay flat
            var slab = requested.a > 0.9f ? KitSprite("kit_slab", 28f) : null;
            if (slab != null)
            {
                img.sprite = slab; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1.6f;
                // lighter requests (raised rows, highlights) keep a lift over the dark stone
                var w = Warm(requested);
                float lift = Mathf.Clamp01((Lum(w) - 0.12f) * 2.2f);
                img.color = Color.Lerp(Color.white, new Color(1.0f, 1.0f, 0.92f, 1f), lift);
                if (Lum(w) > 0.2f && !(Mathf.Abs(w.r - w.g) < 0.08f && Mathf.Abs(w.g - w.b) < 0.08f)) img.color = Color.Lerp(Color.white, w * 2.2f, 0.35f);
                img.color = new Color(img.color.r, img.color.g, img.color.b, requested.a);
                return;
            }
            img.sprite = PanelSprite;
            img.type = Image.Type.Simple;
            img.color = Warm(requested);
        }

        static readonly System.Collections.Generic.Dictionary<string, Sprite> _kitSprites = new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>A texture of the ruin UI kit (Tools/UiKit) as a 9-sliced sprite.</summary>
        public static Sprite KitSprite(string name, float border)
        {
            string key = name + "|" + border;
            if (_kitSprites.TryGetValue(key, out var s) && s != null) return s;
            var tex = Resources.Load<Texture2D>("UIToolkit/Textures/" + name);
            if (tex == null) return null;
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            _kitSprites[key] = s;
            return s;
        }

        public static void StyleButton(Button btn, Image img, Color requested)
        {
            // the relic-page buttons: a carved stone, moss or ember face (no separate frame on top)
            var old = img.transform.Find("BtnFrame");
            if (old != null) Object.Destroy(old.gameObject);
            var w = Warm(requested);
            // the face follows the color the caller asked for (before the palette shift): reds are ember, greens moss
            var q = requested;
            float max = Mathf.Max(q.r, Mathf.Max(q.g, q.b)), min = Mathf.Min(q.r, Mathf.Min(q.g, q.b));
            bool ember = q.r > q.g * 1.5f && q.r > q.b * 1.5f && max - min > 0.12f;
            bool moss = q.g > q.r * 1.15f && q.g > q.b * 1.15f && max - min > 0.12f;
            var face = ember ? ButtonEmberSprite : moss ? ButtonMossSprite : ButtonSprite;
            if (face != null)
            {
                img.sprite = face;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
                img.color = Color.white;
            }
            else
            {
                img.sprite = PanelSprite; img.type = Image.Type.Simple; img.color = Darkest(w, 0.30f);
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
            fimg.sprite = FrameSprite; fimg.type = Image.Type.Sliced; fimg.raycastTarget = false; fimg.fillCenter = false;
            fimg.pixelsPerUnitMultiplier = 2f;   // a 20px carved band at the 1080p reference, the old frame's footprint
            frame.transform.SetAsFirstSibling();
            // under the frame and the contents: dark ruin stone with faint masonry and moss, darker at the edges
            var bgTex = Resources.Load<Texture2D>("UIToolkit/Textures/kit_window_bg");
            if (bgTex != null && win.Find("RuinBackdrop") == null)
            {
                var bg = new GameObject("RuinBackdrop", typeof(RectTransform), typeof(RawImage));
                bg.transform.SetParent(win, false);
                var brt = bg.GetComponent<RectTransform>(); brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = new Vector2(8f, 8f); brt.offsetMax = new Vector2(-8f, -8f);
                var raw = bg.GetComponent<RawImage>(); raw.texture = bgTex; raw.raycastTarget = false;
                var wimg = win.GetComponent<Image>();
                if (wimg != null && wimg.color.a > 0.9f) raw.color = Color.white; else raw.color = new Color(1f, 1f, 1f, wimg != null ? wimg.color.a : 0.9f);
                bg.transform.SetAsFirstSibling();
            }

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
                    mrt.sizeDelta = new Vector2(132f, 132f);
                    mrt.anchoredPosition = side == 0 ? new Vector2(-18f, 18f) : new Vector2(18f, 18f);
                    if (side == 1) mrt.localScale = new Vector3(-1f, 1f, 1f);
                    var mimg = m.GetComponent<Image>();
                    mimg.sprite = MossSprite; mimg.raycastTarget = false; mimg.preserveAspect = true;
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
