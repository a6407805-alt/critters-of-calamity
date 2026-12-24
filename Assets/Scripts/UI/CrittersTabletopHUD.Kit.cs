using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Visuals;

namespace CrittersOfCalamity.UI
{
    /// <summary>
    /// The ruin UI kit for the uGUI windows: recessed stone slabs for sections, parchment plates for rules text, carved wood
    /// card frames for units, stat chips with icons, meters and gold dividers. The textures come from Tools/UiKit.
    /// </summary>
    public partial class CrittersTabletopHUD
    {
        /// <summary>A kit texture as a sprite (border in texture pixels, for 9-slicing).</summary>
        static Sprite Kit(string name, float border) => RuinTheme.KitSprite(name, border);

        public static readonly Color InkText = new Color(0.17f, 0.12f, 0.07f, 1f);
        public static readonly Color AttackRed = new Color(0.80f, 0.33f, 0.24f, 1f);
        public static readonly Color DefenseBlue = new Color(0.36f, 0.55f, 0.74f, 1f);
        public static readonly Color HpGreen = new Color(0.42f, 0.68f, 0.30f, 1f);

        static RectTransform KitRect(Transform parent, string name, Vector2 min, Vector2 max, Vector2 offMin = default, Vector2 offMax = default)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = offMin; rt.offsetMax = offMax;
            return rt;
        }

        static Image KitImage(Transform parent, string name, string sprite, float border, Vector2 min, Vector2 max, Color tint, float ppu = 1f)
        {
            var rt = KitRect(parent, name, min, max);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Kit(sprite, border);
            img.type = border > 0f ? Image.Type.Sliced : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = ppu;
            img.color = tint;
            img.raycastTarget = false;
            if (img.sprite == null) img.color = new Color(tint.r * 0.2f, tint.g * 0.2f, tint.b * 0.2f, 0.9f);
            return img;
        }

        /// <summary>A recessed stone slab with a carved title and a gold rule under it. Returns the content area under the title.</summary>
        RectTransform KitSection(Transform parent, string name, string title, Vector2 min, Vector2 max, string note = null)
        {
            var slab = KitImage(parent, name, "kit_slab", 28f, min, max, Color.white, 1.4f);
            var rt = slab.rectTransform;
            float head = string.IsNullOrEmpty(title) ? 8f : 40f;
            if (!string.IsNullOrEmpty(title))
            {
                var t = CreateText(rt, "Title", title, 19, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -38f), new Vector2(-16f, -6f), RuinTheme.Bronze);
                t.font = RuinTheme.Heading; t.raycastTarget = false; t.resizeTextMinSize = 12;
                if (!string.IsNullOrEmpty(note))
                {
                    var n = CreateText(rt, "Note", note, 12, TextAnchor.MiddleRight, new Vector2(0.35f, 1f), new Vector2(1f, 1f), new Vector2(0f, -38f), new Vector2(-16f, -6f), RuinTheme.Muted);
                    n.raycastTarget = false; n.resizeTextMinSize = 10;
                }
                var rule = KitImage(rt, "Rule", "kit_rule", 0f, new Vector2(0f, 1f), new Vector2(1f, 1f), new Color(1f, 1f, 1f, 0.8f));
                rule.rectTransform.offsetMin = new Vector2(12f, -44f); rule.rectTransform.offsetMax = new Vector2(-12f, -36f);
            }
            return KitRect(rt, "Content", Vector2.zero, Vector2.one, new Vector2(12f, 10f), new Vector2(-12f, -head - 6f));
        }

        /// <summary>A parchment reading plate with dark ink text (rules and effects).</summary>
        Text KitPlate(Transform parent, string name, string text, int size, Vector2 min, Vector2 max, TextAnchor align = TextAnchor.UpperLeft)
        {
            var img = KitImage(parent, name, "kit_plate", 26f, min, max, Color.white, 1.6f);
            var t = CreateText(img.rectTransform, "Text", text, size, align, Vector2.zero, Vector2.one, new Vector2(11f, 7f), new Vector2(-11f, -7f), InkText);
            t.font = RuinTheme.Body; t.raycastTarget = false; t.resizeTextMinSize = Mathf.Min(10, size); t.lineSpacing = 0.95f;
            return t;
        }

        /// <summary>A small pill with an icon and a number (Attack, Defense, HP, turns and so on).</summary>
        RectTransform KitChip(Transform parent, string icon, string value, Color tint, Vector2 min, Vector2 max, string tooltip = null)
        {
            var chip = KitImage(parent, "Chip_" + icon, "kit_chip", 14f, min, max, Color.Lerp(tint, Color.black, 0.15f), 1.3f);
            var ic = KitImage(chip.rectTransform, "Icon", "kit_icon_" + icon, 0f, new Vector2(0f, 0f), new Vector2(0f, 1f), Color.white);
            ic.preserveAspect = true;
            ic.rectTransform.offsetMin = new Vector2(4f, 3f); ic.rectTransform.offsetMax = new Vector2(26f, -3f);
            var t = CreateText(chip.rectTransform, "Value", value, 15, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(24f, 0f), new Vector2(-4f, 0f), new Color(0.10f, 0.07f, 0.04f, 1f));
            t.font = RuinTheme.Bold; t.raycastTarget = false; t.resizeTextMinSize = 9;
            if (!string.IsNullOrEmpty(tooltip)) { chip.raycastTarget = true; AttachTextHover(chip.gameObject, tooltip); }
            return chip.rectTransform;
        }

        /// <summary>A row of Attack / Defense / HP chips filling the given area.</summary>
        void KitStatRow(Transform parent, int atk, int def, int hp, Vector2 min, Vector2 max, string atkNote = null, string defNote = null)
        {
            var row = KitRect(parent, "Stats", min, max);
            KitChip(row, "sword", atkNote == null ? atk.ToString() : $"{atk}<size=10>{atkNote}</size>", AttackRed, new Vector2(0f, 0f), new Vector2(0.32f, 1f), "Attack: the dice it rolls when it attacks.");
            KitChip(row, "shield", defNote == null ? def.ToString() : $"{def}<size=10>{defNote}</size>", DefenseBlue, new Vector2(0.34f, 0f), new Vector2(0.66f, 1f), "Defense: blocks hits when it's attacked.");
            KitChip(row, "heart", hp.ToString(), HpGreen, new Vector2(0.68f, 0f), new Vector2(1f, 1f), "HP: hits it can take before it's removed.");
        }

        /// <summary>A unit's miniature in a framed square that keeps its shape.</summary>
        RawImage KitPortrait(Transform parent, Texture tex, Vector2 min, Vector2 max, Color glow)
        {
            var holder = KitRect(parent, "PortraitSlot", min, max);
            var frame = new GameObject("Frame", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
            frame.transform.SetParent(holder, false);
            var frt = frame.GetComponent<RectTransform>(); frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
            var fit = frame.GetComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = 1f;
            var fimg = frame.GetComponent<Image>(); fimg.sprite = Kit("kit_slab", 28f); fimg.type = Image.Type.Sliced; fimg.pixelsPerUnitMultiplier = 2.2f; fimg.raycastTarget = false;
            // a soft pool of the faction's color behind the miniature
            var pool = KitImage(frame.transform, "Glow", "kit_pip_full", 0f, new Vector2(0.12f, 0.02f), new Vector2(0.88f, 0.42f), new Color(glow.r, glow.g, glow.b, 0.22f));
            var pic = new GameObject("Pic", typeof(RectTransform), typeof(RawImage));
            pic.transform.SetParent(frame.transform, false);
            var prt = pic.GetComponent<RectTransform>(); prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = new Vector2(4f, 4f); prt.offsetMax = new Vector2(-4f, -4f);
            var raw = pic.GetComponent<RawImage>(); raw.texture = tex; raw.raycastTarget = false; raw.enabled = tex != null;
            return raw;
        }

        /// <summary>A unit as a card: carved wood frame, portrait, name and kind, stat chips, abilities on a parchment plate,
        /// and a footer line (count left, price). Returns the card's rect.</summary>
        RectTransform KitUnitCard(Transform parent, string name, UnitDef def, PlayerState colors, int atk, int dfn, int hp, string kind, string abilities, string footer,
            bool dim = false, string atkNote = null, string defNote = null)
        {
            var card = KitImage(parent, name, "kit_card", 34f, Vector2.zero, Vector2.one, dim ? new Color(0.62f, 0.62f, 0.62f, 1f) : Color.white, 1.5f);
            var rt = card.rectTransform;
            var faction = colors != null ? colors.Faction : null;
            Color glow = faction != null ? faction.AccentColor : RuinTheme.Bronze;
            var tex = def != null && colors != null ? UnitSnapshot.Get(def, colors) : null;
            var pic = KitPortrait(rt, tex, new Vector2(0.05f, 0.635f), new Vector2(0.36f, 0.955f), glow);
            if (dim) pic.color = new Color(1f, 1f, 1f, 0.5f);
            var nm = CreateText(rt, "Name", $"<b>{def?.Name ?? "?"}</b>", 17, TextAnchor.UpperLeft, new Vector2(0.38f, 0.84f), new Vector2(0.96f, 0.955f), Vector2.zero, Vector2.zero, dim ? RuinTheme.Muted : RuinTheme.Cream);
            nm.font = RuinTheme.Bold; nm.raycastTarget = false; nm.resizeTextMinSize = 11;
            var kd = CreateText(rt, "Kind", kind, 12, TextAnchor.UpperLeft, new Vector2(0.38f, 0.64f), new Vector2(0.96f, 0.84f), Vector2.zero, Vector2.zero, RuinTheme.Muted);
            kd.raycastTarget = false; kd.resizeTextMinSize = 9;
            // the stat chips run the card's full width under the portrait, so the numbers stay readable on narrow cards
            KitStatRow(rt, atk, dfn, hp, new Vector2(0.05f, 0.525f), new Vector2(0.95f, 0.615f), atkNote, defNote);
            var plate = KitPlate(rt, "Abilities", abilities, 12, new Vector2(0.05f, footer == null ? 0.05f : 0.145f), new Vector2(0.95f, 0.505f));
            plate.resizeTextMinSize = 9;
            if (footer != null)
            {
                var f = CreateText(rt, "Footer", footer, 13, TextAnchor.MiddleCenter, new Vector2(0.04f, 0.035f), new Vector2(0.96f, 0.14f), Vector2.zero, Vector2.zero, dim ? new Color(0.88f, 0.63f, 0.38f, 1f) : Palette.AuthorityGold);
                f.font = RuinTheme.Bold; f.raycastTarget = false; f.resizeTextMinSize = 9;
            }
            return rt;
        }

        /// <summary>A meter: a recessed track with a colored fill, tick marks at each step, markers where something happens
        /// (with a short label under each), and the value at the right.</summary>
        RectTransform KitMeter(Transform parent, string name, int value, int max, Color fill, Vector2 min, Vector2 maxA, IList<(int at, string label)> marks = null, string valueText = null)
        {
            var root = KitRect(parent, name, min, maxA);
            bool hasMarks = marks != null && marks.Count > 0;
            var trackArea = KitRect(root, "TrackArea", new Vector2(0f, hasMarks ? 0.42f : 0f), new Vector2(0.86f, 1f));
            var track = KitImage(trackArea, "Track", "kit_meter_track", 14f, Vector2.zero, Vector2.one, Color.white, 1.2f);
            float f = max <= 0 ? 0f : Mathf.Clamp01(value / (float)max);
            if (f > 0f)
            {
                var fillImg = KitImage(track.rectTransform, "Fill", "kit_meter_fill", 13f, new Vector2(0f, 0f), new Vector2(f, 1f), fill, 1.2f);
                fillImg.rectTransform.offsetMin = new Vector2(3f, 3f); fillImg.rectTransform.offsetMax = new Vector2(f >= 0.999f ? -3f : 0f, -3f);
            }
            if (max > 1 && max <= 30)
                for (int i = 1; i < max; i++)
                {
                    var tick = new GameObject("Tick", typeof(RectTransform), typeof(Image));
                    tick.transform.SetParent(track.rectTransform, false);
                    var trt = tick.GetComponent<RectTransform>(); float x = i / (float)max;
                    trt.anchorMin = new Vector2(x, 0.2f); trt.anchorMax = new Vector2(x, 0.8f); trt.sizeDelta = new Vector2(1.5f, 0f);
                    var ti = tick.GetComponent<Image>(); ti.color = new Color(0f, 0f, 0f, 0.45f); ti.raycastTarget = false;
                }
            var vt = CreateText(root, "Value", valueText ?? $"{value}/{max}", 15, TextAnchor.MiddleRight, new Vector2(0.86f, hasMarks ? 0.42f : 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
            vt.font = RuinTheme.Bold; vt.raycastTarget = false; vt.resizeTextMinSize = 9;
            if (hasMarks)
            {
                foreach (var m in marks)
                {
                    float x = max <= 0 ? 0f : Mathf.Clamp01(m.at / (float)max) * 0.86f;
                    bool reached = value >= m.at;
                    var pip = KitImage(root, "Mark", reached ? "kit_pip_full" : "kit_pip_empty", 0f, new Vector2(x, 0.50f), new Vector2(x, 1.12f), reached ? fill : Color.white);
                    pip.preserveAspect = true; pip.rectTransform.sizeDelta = new Vector2(28f, 0f);
                    var lab = CreateText(root, "MarkLabel", m.label, 11, TextAnchor.UpperCenter, new Vector2(x, 0f), new Vector2(x, 0.42f), new Vector2(-46f, 0f), new Vector2(46f, 0f), reached ? RuinTheme.Cream : RuinTheme.Muted);
                    lab.raycastTarget = false; lab.resizeTextMinSize = 8;
                }
            }
            return root;
        }

        /// <summary>A row of pips (filled up to value): for small counters such as charges or Faith levels.</summary>
        RectTransform KitPips(Transform parent, string name, int value, int max, Color fill, Vector2 min, Vector2 maxA)
        {
            var root = KitRect(parent, name, min, maxA);
            var hl = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 3f; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true; hl.childAlignment = TextAnchor.MiddleLeft;
            for (int i = 0; i < max; i++)
            {
                var pip = new GameObject("Pip", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                pip.transform.SetParent(root, false);
                var img = pip.GetComponent<Image>(); img.sprite = Kit(i < value ? "kit_pip_full" : "kit_pip_empty", 0f); img.preserveAspect = true; img.raycastTarget = false;
                img.color = i < value ? fill : Color.white;
                pip.GetComponent<LayoutElement>().preferredWidth = 18f;
            }
            return root;
        }

    }
}
