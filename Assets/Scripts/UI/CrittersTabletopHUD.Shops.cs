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

        /// <summary>A selectable deal: a carved wood card with a bold name, a price chip and its effect on a parchment plate.
        /// A deal you can't take is dimmed but still says what it does, with the reason under it.</summary>
        Button ShopBox(Transform parent, string name, string price, string text, string why, Color accent, UnityEngine.Events.UnityAction pick)
        {
            var go = new GameObject("Box", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = Kit("kit_card", 34f); img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1.7f;
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            var cb = btn.colors;
            cb.normalColor = Color.white; cb.highlightedColor = new Color(1.18f, 1.12f, 0.95f, 1f); cb.pressedColor = new Color(0.82f, 0.78f, 0.7f, 1f);
            cb.selectedColor = Color.white; cb.disabledColor = new Color(0.58f, 0.58f, 0.56f, 1f); cb.colorMultiplier = 1f;
            btn.colors = cb;
            btn.interactable = why == null;
            btn.onClick.AddListener(pick);
            bool hasPrice = !string.IsNullOrEmpty(price);
            var head = CreateText(go.transform, "Name", $"<b>{name}</b>", 16, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(hasPrice ? 0.64f : 1f, 1f), new Vector2(16f, -38f), new Vector2(-6f, -10f),
                why == null ? RuinTheme.Cream : RuinTheme.Muted);
            head.font = RuinTheme.Bold; head.raycastTarget = false; head.resizeTextMinSize = 10;
            if (hasPrice)
            {
                var chip = KitChip(go.transform, "coin", price, why == null ? Palette.AuthorityGold : new Color(0.6f, 0.58f, 0.5f, 1f), new Vector2(0.64f, 1f), new Vector2(1f, 1f));
                chip.offsetMin = new Vector2(0f, -36f); chip.offsetMax = new Vector2(-12f, -12f);
                var vt = chip.Find("Value")?.GetComponent<Text>(); if (vt != null) { SetFontSize(vt, 11); vt.resizeTextMinSize = 8; }
            }
            string body = why == null ? text : $"{text}\n<color=#8A2E1C><b>Not now:</b> {why}</color>";
            var plate = KitPlate(go.transform, "Text", body, 13, new Vector2(0f, 0f), new Vector2(1f, 1f));
            var prt = (RectTransform)plate.transform.parent;
            prt.offsetMin = new Vector2(12f, 12f); prt.offsetMax = new Vector2(-12f, -42f);
            plate.resizeTextMinSize = 9;
            if (why != null) plate.color = new Color(0.30f, 0.25f, 0.18f, 1f);
            return btn;
        }

        // ---------------- THE SHREW'S SHOP ----------------
        static readonly string[] DealPrices = { "1 resource", "2 resources", "2 resources", "1 resource", "1 resource", "1 resource" };
        static readonly string[] DealTexts =
        {
            "A Thug, a Thief or a Snitch (your choice) comes up through the Mole's tunnels onto one of your tiles and fights for you for 2 of your turns.",
            "Any 2 of them (Thugs, Thieves, Snitches) come up through the Mole's tunnels and fight for you for 2 of your turns.",
            "Mark an enemy unit with a Weak Point: in its next battle it takes 1 extra HP.",
            "One of your units gets +1 movement this turn. On your next turn it crashes: it can't move or attack.",
            "All your hired mercenaries stay 2 more of your turns.",
            "Equip one of your units. Whenever it attacks, it rolls a 4-sided die (0 to 3) after the battle dice and adds it to its Attack. A 0 breaks the blade.",
        };

        /// <summary>Opened instead of the plain option list when you deal with the Shrewd Negotiators or buy from their stall.
        /// Three sections: the six services on the left; the mercenaries for hire (as unit cards) and the Mole's stall on the right.</summary>
        void ShowShrewShop()
        {
            var neg = _engine.NegotiatorPlayer;
            var p = _engine.Players[_engine.CurrentTurnPlayerIndex];
            if (neg == null) return;
            var win = SpecialWindow("ShrewShop", new Vector2(0.035f, 0.045f), new Vector2(0.965f, 0.955f));
            // behind it all: the Shrew at his Black Market stall, lantern-lit
            SceneBackdrop(win, "UI/ledger_bg", 0.95f);
            Crest(win, FactionId.ShrewdNegotiators, new Vector2(0.012f, 0.875f), new Vector2(0.068f, 0.985f));
            var title = CreateText(win, "Title", "The Shrew's Ledger", 30, TextAnchor.MiddleLeft, new Vector2(0.078f, 0.925f), new Vector2(0.60f, 0.985f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
            title.font = RuinTheme.Display;
            CreateText(win, "Patter", $"<i>\"Psst. Everything has a price, friend. Pay up and the Mole's tunnels do the rest.\"</i>  Every deal gives {neg.DisplayName} 1 Authority and your payment goes to them. One deal and one stall buy a turn.",
                14, TextAnchor.UpperLeft, new Vector2(0.078f, 0.868f), new Vector2(0.64f, 0.928f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
            // your purse, as chips
            var purse = KitRect(win, "Purse", new Vector2(0.66f, 0.905f), new Vector2(0.985f, 0.968f));
            CreateText(purse, "Lbl", "You have", 13, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(0.22f, 1f), Vector2.zero, Vector2.zero, RuinTheme.Muted);
            int w = p.ResourcePile.Count(r => r == ResourceType.Wood), st = p.ResourcePile.Count(r => r == ResourceType.Stone), g = p.ResourcePile.Count(r => r == ResourceType.Gold);
            PurseChip(purse, "icon_wood", w, "Wood", new Vector2(0.22f, 0f), new Vector2(0.47f, 1f));
            PurseChip(purse, "icon_stone", st, "Stone", new Vector2(0.49f, 0f), new Vector2(0.74f, 1f));
            PurseChip(purse, "icon_gold", g, "Gold", new Vector2(0.76f, 0f), new Vector2(1f, 1f));

            var shrewCol = Color.Lerp(RuinTheme.Bronze, Palette.AuthorityGold, 0.3f);
            // services: the six deals
            var services = KitSection(win, "Services", "Services", new Vector2(0.012f, 0.10f), new Vector2(0.43f, 0.855f), "pick one a turn");
            var grid = new GameObject("Deals", typeof(RectTransform), typeof(GridLayoutGroup));
            grid.transform.SetParent(services, false);
            var grt = grid.GetComponent<RectTransform>(); grt.anchorMin = Vector2.zero; grt.anchorMax = Vector2.one; grt.offsetMin = Vector2.zero; grt.offsetMax = Vector2.zero;
            var gl = grid.GetComponent<GridLayoutGroup>();
            float sw = Screen.width * 0.93f * 0.418f / Mathf.Max(0.01f, _canvas.scaleFactor) - 24f, sh = Screen.height * 0.91f * 0.755f / Mathf.Max(0.01f, _canvas.scaleFactor) - 62f;
            gl.spacing = new Vector2(10f, 10f);
            gl.cellSize = new Vector2((sw - 10f) / 2f, (sh - 20f) / 3f);
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 2;
            for (int i = 0; i < CrittersGameEngine.DealNames.Length; i++)
            {
                int o = i;
                string why = _engine.DealProblem(p, i);
                ShopBox(grid.transform, CrittersGameEngine.DealNames[i], DealPrices[i], DealTexts[i], why, shrewCol, () =>
                {
                    CloseSpecialWindow(); ClearTileState();
                    _mpManager.Submit(GameCommand.Ability("shrewd_deal", default(HexCoord), default(HexCoord), o));
                    RefreshTurnGuide();
                });
            }

            // the mercenaries for hire, as unit cards
            var mercs = KitSection(win, "Mercs", "Mercenaries for hire", new Vector2(0.44f, 0.53f), new Vector2(0.988f, 0.855f),
                "fight for you 2 of your turns, then go home");
            for (int i = 0; i < CrittersGameEngine.MercIds.Length; i++)
            {
                var id = CrittersGameEngine.MercIds[i];
                var d = neg.Faction.Units.FirstOrDefault(x => x.Id == id);
                if (d == null) continue;
                int left = _engine.MercsForHire(neg, id);
                var slot = KitRect(mercs, "Merc" + i, new Vector2(i / 3f, 0f), new Vector2((i + 1) / 3f, 1f), new Vector2(i == 0 ? 0f : 5f, 0f), new Vector2(i == 2 ? 0f : -5f, 0f));
                KitUnitCard(slot, "Card", d, neg, d.BaseAttack, d.BaseDefense, d.BaseMaxHP, d.IsSpecialUnit ? "Special mercenary" : "Basic mercenary",
                    string.IsNullOrEmpty(d.AbilitiesText) ? "No abilities: a plain fighter." : d.AbilitiesText,
                    left > 0 ? $"{left} left to hire" : "None left: all out on contracts", left <= 0);
            }

            StallCell(win, p, neg, shrewCol);
            CreateButton(win, "BtnLeave", "Walk away", new Vector2(0.40f, 0.025f), new Vector2(0.60f, 0.085f), Palette.FromHex("#5A4632"),
                () => { CloseSpecialWindow(); ClearTileState(); RefreshTurnGuide(); });
        }

        /// <summary>A resource count with its icon, for the purse line.</summary>
        void PurseChip(Transform parent, string icon, int n, string what, Vector2 min, Vector2 max)
        {
            var chip = KitImage(parent, "Purse" + what, "kit_chip", 14f, min, max, new Color(0.85f, 0.80f, 0.68f, 1f), 1.3f);
            var tex = Resources.Load<Texture2D>("UIToolkit/Textures/" + icon);
            if (tex != null)
            {
                var ic = new GameObject("Icon", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
                ic.transform.SetParent(chip.transform, false);
                var irt = ic.GetComponent<RectTransform>(); irt.anchorMin = new Vector2(0f, 0f); irt.anchorMax = new Vector2(0f, 1f); irt.offsetMin = new Vector2(4f, 3f); irt.offsetMax = new Vector2(28f, -3f);
                ic.GetComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
                var r = ic.GetComponent<RawImage>(); r.texture = tex; r.raycastTarget = false;
            }
            var t = CreateText(chip.transform, "N", $"<b>{n}</b> {what}", 13, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(26f, 0f), new Vector2(-4f, 0f), InkText);
            t.raycastTarget = false; t.resizeTextMinSize = 9;
        }

        /// <summary>The Mole's stall: what a Contracted copy is (and that it keeps its abilities), then the 3 slots as unit
        /// cards. Buying one puts a Contracted copy at one of your buildings.</summary>
        void StallCell(Transform win, PlayerState buyer, PlayerState neg, Color accent)
        {
            var sec = KitSection(win, "Stall", "The Mole's stall", new Vector2(0.44f, 0.10f), new Vector2(0.988f, 0.52f), "one buy a turn");
            KitPlate(sec, "Rules",
                "<b>Stolen units, sold as Contracted copies.</b>\nA copy gets <b>+1 Attack and +1 Defense</b>, wears a black top hat and <b>keeps every ability</b> of the original: " +
                "you can use each one whenever you meet its requirements.\nIt never runs out. It goes back only if its side hits the Negotiators' units.\n" +
                "<b>Basic unit:</b> 1 resource.  <b>Special unit:</b> 1 Gold.",
                12, new Vector2(0f, 0f), new Vector2(0.30f, 1f));
            for (int slot = 0; slot < CrittersGameEngine.StallSize; slot++)
            {
                int s = slot;
                var item = slot < _engine.Stall.Count ? _engine.Stall[slot] : null;
                float x0 = 0.315f + slot * (0.685f / 3f), x1 = x0 + 0.685f / 3f;
                var area = KitRect(sec, "Slot" + slot, new Vector2(x0, 0f), new Vector2(x1, 1f), new Vector2(4f, 0f), new Vector2(slot == 2 ? 0f : -4f, 0f));
                if (item == null)
                {
                    var empty = KitImage(area, "Empty", "kit_slab", 28f, Vector2.zero, Vector2.one, new Color(0.8f, 0.8f, 0.8f, 0.8f), 1.6f);
                    var e = CreateText(empty.rectTransform, "T", "Empty slot\n<size=11>A unit the Negotiators steal or a special unit that dies with a Bounty on it lands here.</size>", 13,
                        TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(10f, 8f), new Vector2(-10f, -8f), RuinTheme.Muted);
                    e.raycastTarget = false;
                    continue;
                }
                string why = _engine.StallProblem(buyer, slot);
                var from = item.FromSeat >= 0 && item.FromSeat < _engine.Players.Count ? _engine.Players[item.FromSeat] : neg;
                var d = item.Def;
                string fromName = from?.Faction != null ? from.Faction.Name : "unknown";
                var card = KitUnitCard(area, "Card", d, from, d.BaseAttack + 1, d.BaseDefense + 1, d.BaseMaxHP,
                    $"{(item.Special ? "Special" : "Basic")} unit, taken from the {fromName}. Stats include the copy's +1/+1.",
                    string.IsNullOrEmpty(d.AbilitiesText) ? "No abilities." : d.AbilitiesText,
                    why == null ? $"Buy for {CrittersGameEngine.StallPrice(item)}" : why, why != null);
                var btn = card.gameObject.AddComponent<Button>();
                btn.targetGraphic = card.GetComponent<Image>();
                card.GetComponent<Image>().raycastTarget = true;
                var cb = btn.colors; cb.highlightedColor = new Color(1.18f, 1.12f, 0.95f, 1f); cb.disabledColor = Color.white; btn.colors = cb;
                btn.interactable = why == null;
                btn.onClick.AddListener(() =>
                {
                    CloseSpecialWindow(); ClearTileState();
                    _mpManager.Submit(GameCommand.Ability("buy_stall", default(HexCoord), default(HexCoord), s));
                    RefreshTurnGuide();
                });
            }
        }

        // ---------------- CARD PICKERS: the Queen's Mutations and the Toads' potions ----------------
        /// <summary>One card in a card-picking window: its art, whether it can be picked (why not), and the option to send.</summary>
        class PickCard { public string Art, Name, Effect, Why, Action, Note; public int Option = -1; }

        /// <summary>A window of cards to look over: the cards in a grid on the left; the one you click shows large on the
        /// right with its effect in full and the button that picks it.</summary>
        void CardPickWindow(string name, FactionId crest, string title, string sub, string status, List<PickCard> cards, string leaveLabel, System.Action<int> pick)
        {
            var win = SpecialWindow(name, new Vector2(0.06f, 0.07f), new Vector2(0.94f, 0.93f));
            Crest(win, crest, new Vector2(0.02f, 0.86f), new Vector2(0.09f, 0.98f));
            var t = CreateText(win, "Title", title, 30, TextAnchor.MiddleLeft, new Vector2(0.10f, 0.90f), new Vector2(0.70f, 0.98f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
            t.font = RuinTheme.Display;
            CreateText(win, "Sub", sub, 15, TextAnchor.UpperLeft, new Vector2(0.10f, 0.84f), new Vector2(0.66f, 0.905f), Vector2.zero, Vector2.zero, RuinTheme.Muted);
            if (!string.IsNullOrEmpty(status))
                CreateText(win, "Status", status, 16, TextAnchor.MiddleRight, new Vector2(0.66f, 0.86f), new Vector2(0.98f, 0.96f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);

            int cols = cards.Count > 4 ? 4 : cards.Count, rows = Mathf.CeilToInt(cards.Count / (float)Mathf.Max(1, cols));
            var grid = new GameObject("Cards", typeof(RectTransform), typeof(GridLayoutGroup));
            grid.transform.SetParent(win, false);
            var grt = grid.GetComponent<RectTransform>(); grt.anchorMin = new Vector2(0.02f, 0.11f); grt.anchorMax = new Vector2(0.64f, 0.83f); grt.offsetMin = Vector2.zero; grt.offsetMax = Vector2.zero;
            var gl = grid.GetComponent<GridLayoutGroup>();
            float gw = Screen.width * 0.88f * 0.62f / Mathf.Max(0.01f, _canvas.scaleFactor), gh = Screen.height * 0.86f * 0.72f / Mathf.Max(0.01f, _canvas.scaleFactor);
            float ch = Mathf.Min((gh - 14f * (rows - 1)) / rows, ((gw - 14f * (cols - 1)) / cols) / RelicArt.Aspect);
            gl.cellSize = new Vector2(ch * RelicArt.Aspect, ch);
            gl.spacing = new Vector2(14f, 14f);
            gl.childAlignment = TextAnchor.MiddleCenter;
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = cols;

            // the large card and its button on the right
            var bigGo = new GameObject("Big", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            var slot = new GameObject("BigSlot", typeof(RectTransform));
            slot.transform.SetParent(win, false);
            var srt = slot.GetComponent<RectTransform>(); srt.anchorMin = new Vector2(0.67f, 0.22f); srt.anchorMax = new Vector2(0.98f, 0.83f); srt.offsetMin = Vector2.zero; srt.offsetMax = Vector2.zero;
            bigGo.transform.SetParent(slot.transform, false);
            var brt = bigGo.GetComponent<RectTransform>(); brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
            bigGo.GetComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            bigGo.GetComponent<AspectRatioFitter>().aspectRatio = RelicArt.Aspect;
            var big = bigGo.GetComponent<RawImage>(); big.raycastTarget = false;
            var info = CreateText(win, "Info", "", 15, TextAnchor.UpperCenter, new Vector2(0.67f, 0.135f), new Vector2(0.98f, 0.215f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
            Button act = null;
            var frames = new List<Outline>();
            int selected = -1;
            System.Action<int> select = null;
            select = pickIx =>
            {
                selected = pickIx;
                var c = cards[pickIx];
                big.texture = RelicArt.Get(c.Art);
                big.color = c.Why == null ? Color.white : new Color(0.62f, 0.62f, 0.62f, 1f);
                info.text = c.Why != null ? $"<color=#D98C6A>{c.Why}</color>" : (c.Note ?? "");
                for (int k = 0; k < frames.Count; k++) { frames[k].effectColor = k == pickIx ? Palette.AuthorityGold : new Color(0, 0, 0, 0.6f); frames[k].effectDistance = k == pickIx ? new Vector2(5f, -5f) : new Vector2(2f, -2f); }
                if (act != null)
                {
                    act.interactable = c.Why == null && c.Option >= 0;
                    var lt = act.GetComponentInChildren<Text>(); if (lt != null) lt.text = c.Action;
                }
            };
            for (int i = 0; i < cards.Count; i++)
            {
                int ix = i;
                var go = new GameObject("Card" + i, typeof(RectTransform), typeof(RawImage), typeof(Button), typeof(Outline));
                go.transform.SetParent(grid.transform, false);
                var raw = go.GetComponent<RawImage>(); raw.texture = RelicArt.Get(cards[i].Art);
                raw.color = cards[i].Why == null ? Color.white : new Color(0.45f, 0.45f, 0.45f, 1f);
                go.GetComponent<Button>().onClick.AddListener(() => select(ix));
                frames.Add(go.GetComponent<Outline>());
                if (cards[i].Why != null)
                {
                    var tag = CreatePanel(go.transform, "Tag", new Vector2(0.06f, 0.44f), new Vector2(0.94f, 0.56f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.08f, 0.06f, 0.04f, 0.85f));
                    CreateText(tag, "T", cards[i].Why.Length > 28 ? "not now" : cards[i].Why, 13, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, RuinTheme.Cream);
                }
            }
            act = CreateButton(win, "BtnPick", "", new Vector2(0.69f, 0.035f), new Vector2(0.96f, 0.12f), Palette.FromHex("#3E6B2E"),
                () => { if (selected >= 0 && cards[selected].Why == null && cards[selected].Option >= 0) { int o = cards[selected].Option; CloseSpecialWindow(); pick(o); } });
            CreateButton(win, "BtnLeave", leaveLabel, new Vector2(0.20f, 0.025f), new Vector2(0.44f, 0.09f), Palette.FromHex("#5A4632"),
                () => { CloseSpecialWindow(); ClearTileState(); RefreshTurnGuide(); });
            int first = cards.FindIndex(pc => pc.Why == null);
            select(first >= 0 ? first : 0);
        }

        /// <summary>Survival of the Fittest: every Mutation as a card; the ones the Queen already grew are greyed out.</summary>
        void ShowMutationDraft(PlayerState who = null)
        {
            var p = who ?? _engine.Players[_engine.CurrentTurnPlayerIndex];
            var id = _ability != null ? _ability.Id : "evolve";
            var pool = p.Faction.Equipment.Where(e => !p.QueenMutations.Contains(e.Id)).ToList();
            var cards = new List<PickCard>();
            foreach (var m in p.Faction.Equipment)
            {
                bool had = p.QueenMutations.Contains(m.Id);
                cards.Add(new PickCard { Art = m.Id, Name = m.Name, Effect = m.EffectText, Why = had ? "Already grown" : null, Action = $"Draft {m.Name}", Option = had ? -1 : pool.FindIndex(x => x.Id == m.Id), Note = m.EffectText });
            }
            int next = p.QueenStage + 1;
            CardPickWindow("MutationDraft", FactionId.CarnivorousQueen, "Survival of the Fittest",
                $"The Queen sheds her skin and evolves to Stage {next}, {CrittersGameEngine.QueenStageNames[Mathf.Clamp(next, 0, CrittersGameEngine.QueenStageNames.Length - 1)]}. Click a Mutation to look it over, then draft it.",
                $"Feeding {p.QueenFeeding}  •  {p.QueenMutations.Count} Mutation{(p.QueenMutations.Count == 1 ? "" : "s")} grown", cards, "Not yet",
                o => { ClearTileState(); _mpManager.Submit(GameCommand.Ability(id, default(HexCoord), default(HexCoord), o)); RefreshTurnGuide(); });
        }

        /// <summary>Brewing: the four potions as cards, with what each costs and how many of it you hold.</summary>
        void ShowBrewWindow(PlayerState who = null)
        {
            var p = who ?? _engine.Players[_engine.CurrentTurnPlayerIndex];
            var id = _ability != null ? _ability.Id : "brew";
            var brewable = CrittersGameEngine.PotionKinds.Where(k => p.ForagingBag >= CrittersGameEngine.PotionCost(k) && p.Potions.Count(x => x == k) < CrittersGameEngine.PotionsPerType).ToList();
            var cards = new List<PickCard>();
            foreach (var k in CrittersGameEngine.PotionKinds)
            {
                int cost = CrittersGameEngine.PotionCost(k), held = p.Potions.Count(x => x == k);
                string why = held >= CrittersGameEngine.PotionsPerType ? $"All {CrittersGameEngine.PotionsPerType} brewed"
                           : p.ForagingBag < cost ? $"Needs {cost} mushroom{(cost == 1 ? "" : "s")}" : null;
                cards.Add(new PickCard { Art = "potion_" + k, Name = CrittersGameEngine.PotionName(k), Why = why, Option = brewable.IndexOf(k),
                    Action = $"Brew {CrittersGameEngine.PotionName(k)} ({cost} mushroom{(cost == 1 ? "" : "s")})",
                    Note = $"You hold {held} of {CrittersGameEngine.PotionsPerType}. Potions count toward your 6-card limit." });
            }
            CardPickWindow("Brewing", FactionId.ToadstoolApothecaries, "The Brewing Bench",
                "The Toad Herbalist stirs mushrooms from the Foraging Bag into a potion. Click a potion to look it over, then brew it.",
                $"Foraging Bag: {p.ForagingBag} mushroom{(p.ForagingBag == 1 ? "" : "s")}", cards, "Not now",
                o => { ClearTileState(); _mpManager.Submit(GameCommand.Ability(id, default(HexCoord), default(HexCoord), o)); RefreshTurnGuide(); });
        }

        // ---------------- THE CAPYBARA TRADER'S VISIT ----------------
        /// <summary>Shown instead of the plain choice popup when the Capybara Trader arrives on your tile: the Trader pulling
        /// his sled up the path on the right, his goods as cards on the left. Returns false when it isn't that choice.</summary>
        bool RefreshTraderWindow(PendingChoiceState c, bool mine)
        {
            if (c == null || c.Kind != "trader_visit" || !mine)
            {
                if (_specialKey != null && _specialKey.StartsWith("trader")) CloseSpecialWindow();
                return false;
            }
            string key = "trader|" + c.PlayerIndex + "|" + string.Join(",", _engine.TradedGoodsStall.Select(g => g.Id)) + "|" + _engine.TurnNumber;
            if (_specialKey == key && _specialWindow != null) return true;
            var buyer = _engine.Players[c.PlayerIndex];
            var win = SpecialWindow("TraderVisit", new Vector2(0.12f, 0.08f), new Vector2(0.88f, 0.92f));
            _specialKey = key;
            SceneBackdrop(win, "UI/trader_bg", 0.62f);
            Crest(win, FactionId.CapybaraCaravan, new Vector2(0.025f, 0.84f), new Vector2(0.11f, 0.97f));
            var title = CreateText(win, "Title", "The Capybara Trader arrives", 30, TextAnchor.MiddleLeft, new Vector2(0.125f, 0.89f), new Vector2(0.70f, 0.97f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
            title.font = RuinTheme.Display;
            CreateText(win, "Patter", "<i>\"Fresh from the riverbed, friend! One for you, and the kettle's on at the Wallow.\"</i>\n" + c.Prompt,
                14, TextAnchor.UpperLeft, new Vector2(0.125f, 0.76f), new Vector2(0.62f, 0.89f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
            CreateText(win, "Purse", $"You have {buyer.SpendableCount} to spend.", 15, TextAnchor.MiddleLeft,
                new Vector2(0.025f, 0.71f), new Vector2(0.62f, 0.76f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            int n = Mathf.Min(c.Options.Count, _engine.TradedGoodsStall.Count);
            float x0 = 0.025f, x1 = 0.62f, gap = 0.015f, cw = (x1 - x0 - gap * (Mathf.Max(n, 1) - 1)) / Mathf.Max(n, 3);
            for (int i = 0; i < n; i++)
            {
                int opt = i;
                var g = _engine.TradedGoodsStall[i];
                float a = x0 + i * (cw + gap);
                var slot = new GameObject("Good" + i, typeof(RectTransform));
                slot.transform.SetParent(win, false);
                var srt = slot.GetComponent<RectTransform>(); srt.anchorMin = new Vector2(a, 0.20f); srt.anchorMax = new Vector2(a + cw, 0.69f); srt.offsetMin = Vector2.zero; srt.offsetMax = Vector2.zero;
                var pic = new GameObject("Card", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter), typeof(Outline));
                pic.transform.SetParent(slot.transform, false);
                var prt = pic.GetComponent<RectTransform>(); prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
                var fit = pic.GetComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = RelicArt.Aspect;
                var raw = pic.GetComponent<RawImage>(); raw.texture = RelicArt.Get(g.Id);
                bool ok = c.OptionEnabled[i];
                raw.color = ok ? Color.white : new Color(0.5f, 0.5f, 0.5f, 1f);
                var ol = pic.GetComponent<Outline>(); ol.effectColor = new Color(0, 0, 0, 0.7f); ol.effectDistance = new Vector2(3f, -3f);
                AttachCardHover(pic, TradedGoodAsCrafted(g));
                var b = CreateButton(win, "Buy" + i, ok ? $"Buy {g.Title} ({g.Cost})" : $"Can't afford ({g.Cost})", new Vector2(a, 0.115f), new Vector2(a + cw, 0.185f),
                    Palette.FromHex("#3A6B6C"), () => { CloseSpecialWindow(); _mpManager.Submit(GameCommand.Choice(opt, default(HexCoord))); });
                b.interactable = ok;
                var bt = b.GetComponentInChildren<Text>(); if (bt != null) { bt.resizeTextForBestFit = true; bt.resizeTextMinSize = 10; bt.resizeTextMaxSize = 16; }
            }
            CreateButton(win, "BtnLeave", c.CanSkip ? c.SkipLabel : "Close", new Vector2(0.20f, 0.025f), new Vector2(0.45f, 0.09f), Palette.FromHex("#5A4632"),
                () => { CloseSpecialWindow(); _mpManager.Submit(GameCommand.Choice(CrittersGameEngine.ChooseSkip, default(HexCoord))); });
            return true;
        }

        // ---------------- THE GIZZARD ----------------
        static Color GemColor(GemType g) => g == GemType.Ruby ? new Color(0.86f, 0.10f, 0.20f) : g == GemType.Emerald ? new Color(0.10f, 0.72f, 0.38f)
                                          : g == GemType.Lapis ? new Color(0.14f, 0.30f, 0.86f) : new Color(1f, 0.74f, 0.12f);
        static string GizzardBonus(GemType g) => g == GemType.Ruby ? "+1 Attack" : g == GemType.Emerald ? "+1 HP" : g == GemType.Lapis ? "+1 Defense" : "+1 move";

        /// <summary>The Gizzard cheatsheet: what each gem gives while it sits in the Gizzard, and which gems each combination needs.
        /// Anyone can open it from the Turn Guide or the Gizzard window.</summary>
        void ShowGizzardCheatsheet(PlayerState ck)
        {
            var win = SpecialWindow("GizzardSheet", new Vector2(0.22f, 0.14f), new Vector2(0.78f, 0.88f));
            _specialKey = "sheet_gizzard";
            Crest(win, FactionId.Cockatrice, new Vector2(0.03f, 0.85f), new Vector2(0.12f, 0.97f));
            var title = CreateText(win, "Title", "Gizzard cheatsheet", 30, TextAnchor.MiddleLeft, new Vector2(0.14f, 0.88f), new Vector2(0.97f, 0.97f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
            title.font = RuinTheme.Display;
            CreateText(win, "Sub", "Each shiny the Cockatrice eats goes into its Gizzard (4 gems at most). Gems give their bonus while they stay; spending a combination grinds those gems away.",
                14, TextAnchor.UpperLeft, new Vector2(0.14f, 0.80f), new Vector2(0.97f, 0.88f), Vector2.zero, Vector2.zero, RuinTheme.Muted);

            // gem bonuses
            CreateText(win, "GemsHead", "Gems", 18, TextAnchor.MiddleLeft, new Vector2(0.04f, 0.73f), new Vector2(0.45f, 0.79f), Vector2.zero, Vector2.zero, Palette.AuthorityGold).font = RuinTheme.Bold;
            var gems = new[] { GemType.Ruby, GemType.Emerald, GemType.Lapis, GemType.Topaz };
            for (int i = 0; i < gems.Length; i++)
            {
                float y1 = 0.72f - i * 0.12f, y0 = y1 - 0.10f;
                var row = CreatePanel(win, "Gem" + i, new Vector2(0.04f, y0), new Vector2(0.45f, y1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, RuinTheme.PanelRaised);
                GemDiamond(row, gems[i], new Vector2(0.03f, 0.15f), new Vector2(0.03f, 0.85f));
                CreateText(row, "Name", $"<b>{CrittersGameEngine.GemName(gems[i])}</b>   <color=#B9AE92>{GizzardBonus(gems[i])} to the Cockatrice</color>", 15, TextAnchor.MiddleLeft,
                    new Vector2(0.22f, 0f), new Vector2(0.98f, 1f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
            }

            // combinations
            CreateText(win, "CombosHead", "Combinations (once per Main phase, free)", 18, TextAnchor.MiddleLeft, new Vector2(0.49f, 0.73f), new Vector2(0.97f, 0.79f), Vector2.zero, Vector2.zero, Palette.AuthorityGold).font = RuinTheme.Bold;
            var combos = new (string Name, string Need, GemType[] Example, string Effect)[]
            {
                ("Gem Fever", "Any 2 different gems", new[] { GemType.Ruby, GemType.Lapis }, "One extra Oh Shiny! this turn."),
                ("Confounding Glare", "Any 3 different gems", new[] { GemType.Ruby, GemType.Emerald, GemType.Topaz }, "Push every enemy unit within 2 tiles of the Cockatrice 1 tile away (not shiny holders)."),
                ("Bird Brain", "2 of the same gem", new[] { GemType.Topaz, GemType.Topaz }, "Rampage up to 3 tiles on a route you choose: peck 1 enemy unit for 1 HP once, push non-shiny enemy units aside, eat a shiny whose holder it removes."),
            };
            for (int i = 0; i < combos.Length; i++)
            {
                float y1 = 0.72f - i * 0.16f, y0 = y1 - 0.145f;
                var row = CreatePanel(win, "Combo" + i, new Vector2(0.49f, y0), new Vector2(0.97f, y1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, RuinTheme.PanelRaised);
                for (int k = 0; k < combos[i].Example.Length; k++)
                    GemDiamond(row, combos[i].Example[k], new Vector2(0.02f + k * 0.065f, 0.55f), new Vector2(0.02f + k * 0.065f, 0.92f));
                CreateText(row, "Name", $"<b>{combos[i].Name}</b>  <color=#E9C46A>{combos[i].Need}</color>", 15, TextAnchor.MiddleLeft,
                    new Vector2(0.24f, 0.52f), new Vector2(0.98f, 0.97f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
                CreateText(row, "Effect", $"<color=#B9AE92>{combos[i].Effect}</color>", 13, TextAnchor.UpperLeft,
                    new Vector2(0.03f, 0.04f), new Vector2(0.98f, 0.52f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
            }

            // what is in the Gizzard now
            string now = ck == null || ck.Gizzard.Count == 0 ? "nothing yet" : string.Join(", ", ck.Gizzard.Select(x => CrittersGameEngine.GemName((GemType)x)));
            CreateText(win, "Now", $"In the Gizzard now: <b>{now}</b>", 16, TextAnchor.MiddleLeft, new Vector2(0.04f, 0.14f), new Vector2(0.97f, 0.22f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
            // closing the sheet brings the Gizzard window back if its choice is still waiting (otherwise the turn would be stuck)
            CreateButton(win, "BtnClose", "Close", new Vector2(0.40f, 0.03f), new Vector2(0.60f, 0.11f), Palette.FromHex("#5A4632"), () => { CloseSpecialWindow(); RefreshChoicePopup(); });
        }

        /// <summary>The Carnivorous Queen's evolution cheat sheet: every stage with its stats, the Feeding it needs, the
        /// Voracity and Authority it gives and how many Mutations she has by then. Anyone can open it from the Turn Guide.</summary>
        void ShowQueenEvolutionSheet(PlayerState q) => ShowQueenEvolutionSheet(q, false);

        /// <summary>The Queen's cheat sheet, with two tabs: the 5 stages (with the Feeding meter and where each evolution
        /// happens), and the Mutation cards she can draft when she evolves (each card beside its effect, lined up).</summary>
        void ShowQueenEvolutionSheet(PlayerState q, bool mutationsTab)
        {
            var win = SpecialWindow("QueenSheet", new Vector2(0.12f, 0.07f), new Vector2(0.88f, 0.93f));
            _specialKey = "sheet_queen";
            Crest(win, FactionId.CarnivorousQueen, new Vector2(0.02f, 0.875f), new Vector2(0.09f, 0.985f));
            var title = CreateText(win, "Title", mutationsTab ? "Mutation cards" : "Evolution cheat sheet", 30, TextAnchor.MiddleLeft, new Vector2(0.10f, 0.915f), new Vector2(0.70f, 0.985f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
            title.font = RuinTheme.Display;
            // tabs along the bottom, either side of Close
            CreateButton(win, "TabStages", "Stages", new Vector2(0.12f, 0.025f), new Vector2(0.34f, 0.09f),
                mutationsTab ? Palette.UIPanelMid : Palette.UIButtonWarm, () => ShowQueenEvolutionSheet(q, false));
            CreateButton(win, "TabMutations", "Mutation cards", new Vector2(0.66f, 0.025f), new Vector2(0.88f, 0.09f),
                mutationsTab ? Palette.UIButtonWarm : Palette.UIPanelMid, () => ShowQueenEvolutionSheet(q, true));
            CreateButton(win, "BtnClose", "Close", new Vector2(0.40f, 0.025f), new Vector2(0.60f, 0.09f), Palette.FromHex("#5A4632"), () => { CloseSpecialWindow(); RefreshChoicePopup(); });
            if (mutationsTab) { QueenMutationsTab(win, q); return; }

            CreateText(win, "Sub", "Survival of the Fittest: in your Draw phase, with the Queen on the board and the Feeding a stage needs, she evolves, drafts 1 Mutation and grows 5% bigger.",
                14, TextAnchor.UpperLeft, new Vector2(0.10f, 0.865f), new Vector2(0.97f, 0.918f), Vector2.zero, Vector2.zero, RuinTheme.Muted);
            int cur = q == null ? 1 : Mathf.Clamp(q.QueenStage, 1, CrittersGameEngine.QueenTopStage);
            int feed = q == null ? 0 : q.QueenFeeding;
            // the Feeding meter, with a gem at each evolution
            var meterSec = KitSection(win, "FeedingSec", "Feeding", new Vector2(0.02f, 0.69f), new Vector2(0.98f, 0.855f),
                $"+1 for each basic unit she removes or Ensnares, +2 for a special unit");
            var marks = new List<(int, string)>();
            for (int st = 2; st <= CrittersGameEngine.QueenTopStage; st++) marks.Add((CrittersGameEngine.QueenEvolveAt[st], $"{st}. {CrittersGameEngine.QueenStageNames[st]}"));
            KitMeter(meterSec, "Feeding", feed, CrittersGameEngine.QueenFeedingMax, new Color(0.86f, 0.36f, 0.30f), new Vector2(0f, 0f), new Vector2(1f, 1f), marks, $"{feed}/{CrittersGameEngine.QueenFeedingMax}");

            // the stages as a table of slabs
            var table = KitSection(win, "StagesSec", "The five stages", new Vector2(0.02f, 0.11f), new Vector2(0.98f, 0.68f),
                $"Voracity tops out at {CrittersGameEngine.QueenVoracityMax}");
            string[] heads = { "Stage", "Attack / Defense / HP", "Feeding needed", "Voracity", "Authority", "Mutations" };
            float[] cols = { 0f, 0.30f, 0.52f, 0.67f, 0.79f, 0.895f, 1f };
            for (int c = 0; c < heads.Length; c++)
            {
                var h = CreateText(table, "Head" + c, $"<b>{heads[c]}</b>", 13, TextAnchor.MiddleLeft, new Vector2(cols[c] + 0.012f, 0.88f), new Vector2(cols[c + 1], 1f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
                h.raycastTarget = false;
            }
            for (int st = 1; st <= CrittersGameEngine.QueenTopStage; st++)
            {
                float y1 = 0.87f - (st - 1) * 0.174f, y0 = y1 - 0.158f;
                bool now = st == cur, done = st < cur;
                var row = KitImage(table, "Stage" + st, now ? "kit_card" : "kit_slab", now ? 34f : 28f, new Vector2(0f, y0), new Vector2(1f, y1), done ? new Color(0.75f, 0.75f, 0.72f, 1f) : Color.white, now ? 2.2f : 2f);
                string[] cells =
                {
                    $"<b>{st}. {CrittersGameEngine.QueenStageNames[st]}</b>" + (now ? "  <color=#E9C46A>(now)</color>" : done ? "  <color=#B9AE92>(passed)</color>" : ""),
                    null,
                    st == 1 ? "start" : CrittersGameEngine.QueenEvolveAt[st].ToString(),
                    st == 1 ? $"{CrittersGameEngine.QueenStartVoracity} to start" : $"+{CrittersGameEngine.QueenVoracityPerEvolution}",
                    st == 1 ? "-" : $"+{CrittersGameEngine.EvolveAuthority}",
                    st == 1 ? "0" : $"+1 ({st - 1} in all)",
                };
                for (int c = 0; c < cells.Length; c++)
                {
                    if (c == 1)
                    {
                        KitStatRow(row.rectTransform, CrittersGameEngine.QueenStageAtk[st], CrittersGameEngine.QueenStageDef[st], CrittersGameEngine.QueenStageHp[st],
                            new Vector2(cols[1] + 0.01f, 0.2f), new Vector2(cols[2] - 0.03f, 0.8f));
                        continue;
                    }
                    var t = CreateText(row.rectTransform, "Cell" + c, cells[c], 15, TextAnchor.MiddleLeft, new Vector2(cols[c] + 0.012f, 0f), new Vector2(cols[c + 1], 1f), new Vector2(c == 0 ? 6f : 0f, 0f), Vector2.zero,
                        done ? RuinTheme.Muted : RuinTheme.Cream);
                    t.raycastTarget = false;
                }
            }
        }

        /// <summary>The Mutation tab: each Mutation in its own frame, its card on the left at a fixed size and its name,
        /// state and effect on the right, starting at the card's top edge so they line up. Hover a card to see it large.</summary>
        void QueenMutationsTab(RectTransform win, PlayerState q)
        {
            var queenFaction = q != null ? q.Faction : RulebookDatabase.GetAllFactions().First(f => f.Id == FactionId.CarnivorousQueen);
            var muts = queenFaction.Equipment.ToList();
            CreateText(win, "SubM", "Each evolution drafts 1 of these (a Mutation she already grew can't be drafted again). Hover a card to see it full size.",
                14, TextAnchor.UpperLeft, new Vector2(0.10f, 0.865f), new Vector2(0.97f, 0.918f), Vector2.zero, Vector2.zero, RuinTheme.Muted);
            int n = muts.Count, perRow = 2, rows = Mathf.CeilToInt(n / (float)perRow);
            float top = 0.855f, bottom = 0.11f, gapY = 0.012f;
            float rowH = (top - bottom - gapY * (rows - 1)) / rows;
            // the card's width follows the row's height in pixels, so every card and its text start at the same place
            float winH = Screen.height * 0.86f / Mathf.Max(0.01f, _canvas.scaleFactor);
            float artH = rowH * winH - 28f, artW = artH * RelicArt.Aspect;
            for (int i = 0; i < n; i++)
            {
                var m = muts[i];
                bool had = q != null && q.QueenMutations.Contains(m.Id);
                int col = i % perRow, r = i / perRow;
                float x0 = 0.02f + col * 0.485f, x1 = x0 + 0.475f;
                float y1 = top - r * (rowH + gapY), y0 = y1 - rowH;
                var frame = KitImage(win, "Mut" + i, "kit_card", 34f, new Vector2(x0, y0), new Vector2(x1, y1), Color.white, 2f);
                var frt = frame.rectTransform;
                var tex = RelicArt.Get(m.Id);
                var art = new GameObject("Art", typeof(RectTransform), typeof(RawImage));
                art.transform.SetParent(frt, false);
                var art_rt = art.GetComponent<RectTransform>();
                art_rt.anchorMin = new Vector2(0f, 0.5f); art_rt.anchorMax = new Vector2(0f, 0.5f); art_rt.pivot = new Vector2(0f, 0.5f);
                art_rt.sizeDelta = new Vector2(artW, artH); art_rt.anchoredPosition = new Vector2(14f, 0f);
                var raw = art.GetComponent<RawImage>(); raw.texture = tex; raw.enabled = tex != null;
                if (had) raw.color = new Color(0.7f, 0.7f, 0.7f, 1f);
                if (tex != null)
                {
                    var trig = art.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                    var enter = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
                    enter.callback.AddListener(_ => ShowCardArtPreview(tex, art_rt, false));
                    var exit = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
                    exit.callback.AddListener(_ => HideCardPreview());
                    trig.triggers.Add(enter); trig.triggers.Add(exit);
                }
                float textLeft = 14f + artW + 14f;
                var nm = CreateText(frt, "Name", $"<b>{m.Name}</b>", 19, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(textLeft, -44f), new Vector2(-120f, -14f), RuinTheme.Cream);
                nm.font = RuinTheme.Heading; nm.raycastTarget = false;
                var chip = KitChip(frt, "bolt", had ? "Grown" : "Draftable", had ? Palette.AuthorityGold : HpGreen, new Vector2(1f, 1f), new Vector2(1f, 1f));
                chip.offsetMin = new Vector2(-116f, -42f); chip.offsetMax = new Vector2(-14f, -16f);
                var vt = chip.Find("Value")?.GetComponent<Text>(); if (vt != null) SetFontSize(vt, 11);
                var plate = KitPlate(frt, "Effect", m.EffectText, 16, new Vector2(0f, 0f), new Vector2(1f, 1f));
                var prt = (RectTransform)plate.transform.parent;
                prt.offsetMin = new Vector2(textLeft, 14f); prt.offsetMax = new Vector2(-14f, -50f);
            }
        }

        /// <summary>A cut gem (the faceted kit gem, in the gem's color) that keeps its shape at the given height.</summary>
        void GemDiamond(RectTransform parent, GemType g, Vector2 min, Vector2 max)
        {
            var holder = KitRect(parent, "GemSlot", min, max);
            holder.pivot = new Vector2(0f, 0.5f);
            var fit = holder.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth; fit.aspectRatio = 1f;
            var glow = KitImage(holder, "Glow", "kit_pip_full", 0f, new Vector2(-0.25f, -0.25f), new Vector2(1.25f, 1.25f), new Color(GemColor(g).r, GemColor(g).g, GemColor(g).b, 0.25f));
            var gem = KitImage(holder, "Gem", "kit_pip_full", 0f, Vector2.zero, Vector2.one, Color.Lerp(GemColor(g), Color.white, 0.1f));
            gem.preserveAspect = true; glow.preserveAspect = true;
        }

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
            if (_specialKey == "sheet_gizzard" && _specialWindow != null) return true;   // the cheatsheet is open on top: leave it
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
                    GemDiamond(slot, g, new Vector2(0.04f, 0.15f), new Vector2(0.04f, 0.85f));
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
                box.gameObject.AddComponent<LayoutElement>().preferredHeight = 110f;
            }
            CreateButton(win, "BtnSheet", "Cheatsheet", new Vector2(0.03f, 0.025f), new Vector2(0.20f, 0.09f), Palette.FromHex("#3A4B63"),
                () => ShowGizzardCheatsheet(ck));
            CreateButton(win, "BtnKeep", "Keep the gems", new Vector2(0.38f, 0.025f), new Vector2(0.62f, 0.09f), Palette.FromHex("#5A4632"),
                () => { CloseSpecialWindow(); _mpManager.Submit(GameCommand.Choice(CrittersGameEngine.ChooseSkip, default(HexCoord))); });
            return true;
        }
    }
}
