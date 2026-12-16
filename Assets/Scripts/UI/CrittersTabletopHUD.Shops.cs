using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Multiplayer;
using CrittersOfCalamity.Visuals;

namespace CrittersOfCalamity.UI
{
    /// <summary>
    /// Two special windows: the Shrew's shop (a deal with the Shrewd Negotiators, every deal a box you can pick) and the
    /// Cockatrice's Gizzard (the eaten gems on one side, the combinations you can spend on the other).
    /// </summary>
    public partial class CrittersTabletopHUD
    {
        private GameObject _specialWindow;
        private string _specialKey;

        void CloseSpecialWindow()
        {
            if (_specialWindow != null) Destroy(_specialWindow);
            _specialWindow = null; _specialKey = null;
        }

        /// <summary>A dimmed screen with a framed forest-panel window in the middle; returns the window.</summary>
        RectTransform SpecialWindow(string name, Vector2 min, Vector2 max)
        {
            CloseSpecialWindow();
            var shade = CreatePanel(_canvas.transform, name, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.6f));
            _specialWindow = shade.gameObject;
            var cv = _specialWindow.AddComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 450;
            _specialWindow.AddComponent<GraphicRaycaster>();
            var win = CreatePanel(shade, "Window", min, max, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, RuinTheme.Panel);
            var ol = win.gameObject.AddComponent<Outline>(); ol.effectColor = RuinTheme.Bronze; ol.effectDistance = new Vector2(3f, -3f);
            return win;
        }

        /// <summary>A full-size picture behind a window's contents (cropped to fill it, never stretched), with a soft dark
        /// shade over the left part so the text and boxes there stay easy to read.</summary>
        static Texture2D _backdropShade;
        void SceneBackdrop(RectTransform win, string texPath, float shadeTo)
        {
            var tex = Resources.Load<Texture2D>(texPath);
            if (tex == null) return;
            win.gameObject.AddComponent<RectMask2D>();
            var pic = new GameObject("Backdrop", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            pic.transform.SetParent(win, false);
            pic.transform.SetAsFirstSibling();
            var prt = pic.GetComponent<RectTransform>(); prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
            var raw = pic.GetComponent<RawImage>(); raw.texture = tex; raw.raycastTarget = false;
            var fit = pic.GetComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = tex.width / (float)tex.height;
            // the shade: dark on the left, fading out toward the picture's subject
            if (_backdropShade == null)
            {
                _backdropShade = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                for (int i = 0; i < 64; i++) { float t = i / 63f; _backdropShade.SetPixel(i, 0, new Color(0.03f, 0.03f, 0.04f, Mathf.Lerp(0.72f, 0f, Mathf.SmoothStep(0.55f, 1f, t)))); }
                _backdropShade.Apply();
            }
            var grad = _backdropShade;
            var shade = new GameObject("Shade", typeof(RectTransform), typeof(RawImage));
            shade.transform.SetParent(win, false);
            shade.transform.SetSiblingIndex(1);
            var srt = shade.GetComponent<RectTransform>(); srt.anchorMin = Vector2.zero; srt.anchorMax = new Vector2(Mathf.Clamp01(shadeTo + 0.12f), 1f); srt.offsetMin = Vector2.zero; srt.offsetMax = Vector2.zero;
            var sr = shade.GetComponent<RawImage>(); sr.texture = grad; sr.raycastTarget = false;
        }

        RawImage Crest(Transform parent, FactionId f, Vector2 min, Vector2 max)
        {
            var faction = RulebookDatabase.GetAllFactions().FirstOrDefault(x => x.Id == f);
            Color col = faction != null ? faction.AccentColor : RuinTheme.Bronze;
            // the fitter keeps the crest square inside its slot (a fitter on the slot itself would fill the whole window,
            // blowing the small portrait up into a blurry backdrop)
            var slot = new GameObject("CrestSlot", typeof(RectTransform));
            slot.transform.SetParent(parent, false);
            var srt = slot.GetComponent<RectTransform>(); srt.anchorMin = min; srt.anchorMax = max; srt.offsetMin = Vector2.zero; srt.offsetMax = Vector2.zero;
            var crest = new GameObject("Crest", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
            crest.transform.SetParent(slot.transform, false);
            var crt = crest.GetComponent<RectTransform>(); crt.anchorMin = Vector2.zero; crt.anchorMax = Vector2.one; crt.offsetMin = Vector2.zero; crt.offsetMax = Vector2.zero;
            var fit = crest.GetComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = 1f;
            var img = crest.GetComponent<Image>(); img.color = Color.Lerp(col, Color.black, 0.45f); img.raycastTarget = false;
            var edge = crest.AddComponent<Outline>(); edge.effectColor = col; edge.effectDistance = new Vector2(2f, -2f);
            var pic = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage));
            pic.transform.SetParent(crest.transform, false);
            var prt = pic.GetComponent<RectTransform>(); prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
            var raw = pic.GetComponent<RawImage>(); raw.raycastTarget = false;
            raw.texture = Resources.Load<Texture2D>("UIToolkit/Portraits/" + CrittersOfCalamity.UI.Toolkit.Ui.FactionSlug(f));
            raw.enabled = raw.texture != null;
            return raw;
        }

        /// <summary>A selectable box: a raised panel with a bold name, a gold price line and a description. Disabled boxes
        /// are dimmed and say why.</summary>
        Button ShopBox(Transform parent, string name, string price, string text, string why, Color accent, UnityEngine.Events.UnityAction pick)
        {
            var go = new GameObject("Box", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            RuinTheme.StyleButton(btn, img, why == null ? RuinTheme.PanelRaised : new Color(0.14f, 0.15f, 0.12f, 1f));
            var edge = go.AddComponent<Outline>(); edge.effectColor = why == null ? accent : new Color(0.3f, 0.3f, 0.26f, 1f); edge.effectDistance = new Vector2(2f, -2f);
            btn.interactable = why == null;
            btn.onClick.AddListener(pick);
            var head = CreateText(go.transform, "Name", $"<b>{name}</b>", 16, TextAnchor.UpperLeft, new Vector2(0f, 0.66f), new Vector2(1f, 1f), new Vector2(10f, 0f), new Vector2(-10f, -6f),
                why == null ? RuinTheme.Cream : RuinTheme.Muted);
            head.font = RuinTheme.Bold; head.raycastTarget = false;
            var cost = CreateText(go.transform, "Price", price, 14, TextAnchor.UpperLeft, new Vector2(0f, 0.48f), new Vector2(1f, 0.68f), new Vector2(10f, 0f), new Vector2(-10f, 0f),
                why == null ? Palette.AuthorityGold : RuinTheme.Muted);
            cost.raycastTarget = false;
            var body = CreateText(go.transform, "Text", why == null ? text : $"<color=#E0A060>{why}</color>", 13, TextAnchor.UpperLeft, new Vector2(0f, 0f), new Vector2(1f, 0.49f),
                new Vector2(10f, 6f), new Vector2(-10f, 0f), RuinTheme.Cream);
            body.resizeTextMinSize = 10; body.raycastTarget = false;
            return btn;
        }

        // ---------------- THE SHREW'S SHOP ----------------
        static readonly string[] DealPrices = { "1 resource", "2 resources", "1 resource", "2 resources", "1 Gold", "1 resource" };
        static readonly string[] DealTexts =
        {
            "A Snatchling comes up through the Mole's tunnels onto one of your tiles and fights for you for 2 of your turns.",
            "Two Snatchlings come up through the Mole's tunnels and fight for you for 2 of your turns.",
            "Look at another player's hand or Resource Pile.",
            "Mark an enemy unit with a Weak Point: in its next battle it takes 1 extra HP.",
            "Swap a random card from your hand with a random card from another player's hand.",
            "One of your units gets +1 Attack in its next battle (if that battle's die rolls a 1, the blade snaps and the unit takes 1 HP).",
        };

        /// <summary>Opened instead of the plain option list when you deal with the Shrewd Negotiators.</summary>
        void ShowShrewShop()
        {
            var neg = _engine.NegotiatorPlayer;
            var p = _engine.Players[_engine.CurrentTurnPlayerIndex];
            if (neg == null) return;
            var win = SpecialWindow("ShrewShop", new Vector2(0.17f, 0.10f), new Vector2(0.83f, 0.90f));
            // behind it all: the Shrew at his Black Market stall, lantern-lit, on the right; the deals sit in the shade on the left
            SceneBackdrop(win, "UI/ledger_bg", 0.64f);
            Crest(win, FactionId.ShrewdNegotiators, new Vector2(0.03f, 0.80f), new Vector2(0.15f, 0.97f));
            var title = CreateText(win, "Title", "The Shrew's Ledger", 30, TextAnchor.MiddleLeft, new Vector2(0.17f, 0.88f), new Vector2(0.97f, 0.97f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
            title.font = RuinTheme.Display;
            CreateText(win, "Patter", $"<i>\"Psst. Everything has a price, friend. Pay up and the Mole's tunnels do the rest.\"</i>\nEvery deal gives {neg.DisplayName} 1 Authority, and your payment goes to them. One deal a turn.",
                15, TextAnchor.UpperLeft, new Vector2(0.17f, 0.79f), new Vector2(0.62f, 0.88f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
            int spend = p.SpendableCount;
            CreateText(win, "Purse", $"You have <b>{p.ResourcePile.Count(r => r == ResourceType.Wood)}</b> Wood, <b>{p.ResourcePile.Count(r => r == ResourceType.Stone)}</b> Stone, <b>{p.ResourcePile.Count(r => r == ResourceType.Gold)}</b> Gold ({spend} to spend).",
                14, TextAnchor.MiddleLeft, new Vector2(0.03f, 0.74f), new Vector2(0.62f, 0.785f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            // the boxes: services in a grid, then the Fence's stolen relics
            var grid = new GameObject("Deals", typeof(RectTransform), typeof(GridLayoutGroup));
            grid.transform.SetParent(win, false);
            var grt = grid.GetComponent<RectTransform>(); grt.anchorMin = new Vector2(0.03f, 0.11f); grt.anchorMax = new Vector2(0.62f, 0.73f); grt.offsetMin = Vector2.zero; grt.offsetMax = Vector2.zero;
            int total = CrittersGameEngine.DealNames.Length + neg.Fence.Count;
            int cols = 2, rowsN = Mathf.CeilToInt(total / (float)cols);
            var gl = grid.GetComponent<GridLayoutGroup>();
            gl.spacing = new Vector2(10f, 10f);
            float w = grt.rect.width > 1f ? grt.rect.width : 560f, h = grt.rect.height > 1f ? grt.rect.height : 420f;
            gl.cellSize = new Vector2((w - 10f * (cols - 1)) / cols, Mathf.Min(130f, (h - 10f * (rowsN - 1)) / Mathf.Max(1, rowsN)));
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = cols;
            var shrewCol = Color.Lerp(RuinTheme.Bronze, Palette.AuthorityGold, 0.3f);
            for (int i = 0; i < total; i++)
            {
                int o = i;
                string why = _engine.DealProblem(p, i);
                string nm, price, txt;
                if (i < CrittersGameEngine.DealNames.Length) { nm = CrittersGameEngine.DealNames[i]; price = DealPrices[i]; txt = DealTexts[i]; }
                else
                {
                    var card = neg.Fence[i - CrittersGameEngine.DealNames.Length];
                    nm = "Fenced Goods: " + card.Name; price = $"{card.Cost} + 1 resource"; txt = card.EffectText;
                }
                var box = ShopBox(grid.transform, nm, price, txt, why, shrewCol, () =>
                {
                    var id = _ability != null ? _ability.Id : "shrewd_deal";
                    CloseSpecialWindow(); ClearTileState();
                    _mpManager.Submit(GameCommand.Ability(id, default(HexCoord), default(HexCoord), o));
                    RefreshTurnGuide();
                });
                if (i >= CrittersGameEngine.DealNames.Length) AttachCardHover(box.gameObject, neg.Fence[i - CrittersGameEngine.DealNames.Length]);
            }
            CreateButton(win, "BtnLeave", "Walk away", new Vector2(0.20f, 0.025f), new Vector2(0.45f, 0.09f), Palette.FromHex("#5A4632"),
                () => { CloseSpecialWindow(); ClearTileState(); RefreshTurnGuide(); });
        }

        // ---------------- THE GIZZARD ----------------
        static Color GemColor(GemType g) => g == GemType.Ruby ? new Color(0.86f, 0.10f, 0.20f) : g == GemType.Emerald ? new Color(0.10f, 0.72f, 0.38f)
                                          : g == GemType.Lapis ? new Color(0.14f, 0.30f, 0.86f) : new Color(1f, 0.74f, 0.12f);
        static string GizzardBonus(GemType g) => g == GemType.Ruby ? "+1 Attack" : g == GemType.Emerald ? "+1 HP" : g == GemType.Lapis ? "+1 Defense" : "+1 move";

        /// <summary>Shown instead of the plain choice popup while the Cockatrice player picks a Gizzard combination.
        /// Returns false when it isn't the Gizzard's choice (or isn't yours), so the plain popup handles it.</summary>
        bool RefreshGizzardWindow(PendingChoiceState c, bool mine)
        {
            if (c == null || c.Kind != "gizzard_combine" || !mine)
            {
                if (_specialKey != null && _specialKey.StartsWith("gizzard")) CloseSpecialWindow();
                return false;
            }
            var ck = _engine.Players[c.PlayerIndex];
            string key = "gizzard|" + string.Join(",", ck.Gizzard) + "|" + c.Options.Count;
            if (_specialKey == key && _specialWindow != null) return true;
            var win = SpecialWindow("Gizzard", new Vector2(0.20f, 0.16f), new Vector2(0.80f, 0.86f));
            _specialKey = key;
            Crest(win, FactionId.Cockatrice, new Vector2(0.03f, 0.84f), new Vector2(0.13f, 0.97f));
            var title = CreateText(win, "Title", "The Gizzard", 30, TextAnchor.MiddleLeft, new Vector2(0.15f, 0.88f), new Vector2(0.97f, 0.97f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
            title.font = RuinTheme.Display;
            CreateText(win, "Sub", "Gems in the Gizzard feed the Cockatrice. Spending a combination grinds those gems away: their bonuses are lost and the combination's effect replaces them.",
                14, TextAnchor.UpperLeft, new Vector2(0.15f, 0.80f), new Vector2(0.97f, 0.88f), Vector2.zero, Vector2.zero, RuinTheme.Muted);

            // left: the stomach
            var left = CreatePanel(win, "Stomach", new Vector2(0.03f, 0.12f), new Vector2(0.38f, 0.78f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, RuinTheme.PanelRaised);
            CreateText(left, "Head", "In the stomach", 18, TextAnchor.MiddleLeft, new Vector2(0.06f, 0.88f), new Vector2(0.94f, 0.98f), Vector2.zero, Vector2.zero, Palette.AuthorityGold).font = RuinTheme.Bold;
            for (int i = 0; i < 4; i++)
            {
                float y1 = 0.86f - i * 0.21f, y0 = y1 - 0.18f;
                var slot = CreatePanel(left, "Gem" + i, new Vector2(0.06f, y0), new Vector2(0.94f, y1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, RuinTheme.Panel);
                if (i < ck.Gizzard.Count)
                {
                    var g = (GemType)ck.Gizzard[i];
                    var stone = CreatePanel(slot, "Stone", new Vector2(0.04f, 0.18f), new Vector2(0.04f, 0.82f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, GemColor(g));
                    var sImg = stone.GetComponent<Image>(); sImg.sprite = null; sImg.color = GemColor(g);
                    var sFit = stone.gameObject.AddComponent<AspectRatioFitter>(); sFit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth; sFit.aspectRatio = 1f;
                    stone.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    stone.localScale = Vector3.one * 0.72f;
                    var so = stone.gameObject.AddComponent<Outline>(); so.effectColor = Color.Lerp(GemColor(g), Color.white, 0.6f); so.effectDistance = new Vector2(2f, -2f);
                    CreateText(slot, "Name", $"<b>{CrittersGameEngine.GemName(g)}</b>\n<color=#B9AE92>{GizzardBonus(g)} while it stays</color>", 14, TextAnchor.MiddleLeft,
                        new Vector2(0.30f, 0f), new Vector2(0.98f, 1f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
                }
                else CreateText(slot, "Empty", "<color=#6B6250>empty</color>", 13, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, RuinTheme.Muted);
            }

            // right: the combinations
            CreateText(win, "CombosHead", "Combinations", 18, TextAnchor.MiddleLeft, new Vector2(0.41f, 0.72f), new Vector2(0.97f, 0.78f), Vector2.zero, Vector2.zero, Palette.AuthorityGold).font = RuinTheme.Bold;
            var list = BuildScrollList(win, new Vector2(0.41f, 0.12f), new Vector2(0.97f, 0.71f));
            for (int i = 0; i < c.Options.Count; i++)
            {
                int opt = i;
                string label = c.Options[i];
                int colon = label.IndexOf(':');
                string nm = colon > 0 ? label.Substring(0, colon) : label;
                string rest = colon > 0 ? label.Substring(colon + 1).Trim() : "";
                var box = ShopBox(list, nm, "", rest, c.OptionEnabled[i] ? null : "The Cockatrice must be on the board for this.", Palette.AuthorityGold,
                    () => { CloseSpecialWindow(); _mpManager.Submit(GameCommand.Choice(opt, default(HexCoord))); });
                box.gameObject.AddComponent<LayoutElement>().preferredHeight = 78f;
            }
            CreateButton(win, "BtnKeep", "Keep the gems", new Vector2(0.38f, 0.025f), new Vector2(0.62f, 0.09f), Palette.FromHex("#5A4632"),
                () => { CloseSpecialWindow(); _mpManager.Submit(GameCommand.Choice(CrittersGameEngine.ChooseSkip, default(HexCoord))); });
            return true;
        }
    }
}
