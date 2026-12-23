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

        /// <summary>Opened instead of the plain option list when you deal with the Shrewd Negotiators or buy from their stall.</summary>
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
            CreateText(win, "Patter", $"<i>\"Psst. Everything has a price, friend. Pay up and the Mole's tunnels do the rest.\"</i>\nEvery deal gives {neg.DisplayName} Authority, and your payment goes to them. One deal and one buy from the stall a turn.",
                15, TextAnchor.UpperLeft, new Vector2(0.17f, 0.79f), new Vector2(0.62f, 0.88f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
            int spend = p.SpendableCount;
            CreateText(win, "Purse", $"You have <b>{p.ResourcePile.Count(r => r == ResourceType.Wood)}</b> Wood, <b>{p.ResourcePile.Count(r => r == ResourceType.Stone)}</b> Stone, <b>{p.ResourcePile.Count(r => r == ResourceType.Gold)}</b> Gold ({spend} to spend).",
                14, TextAnchor.MiddleLeft, new Vector2(0.03f, 0.74f), new Vector2(0.62f, 0.785f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            // the boxes: two rows of services with the Mole's stall in the middle row
            var grid = new GameObject("Deals", typeof(RectTransform), typeof(GridLayoutGroup));
            grid.transform.SetParent(win, false);
            var grt = grid.GetComponent<RectTransform>(); grt.anchorMin = new Vector2(0.03f, 0.11f); grt.anchorMax = new Vector2(0.62f, 0.73f); grt.offsetMin = Vector2.zero; grt.offsetMax = Vector2.zero;
            const int cols = 2, rowsN = 4;   // 6 deals and the stall
            var gl = grid.GetComponent<GridLayoutGroup>();
            gl.spacing = new Vector2(10f, 10f);
            float w = grt.rect.width > 1f ? grt.rect.width : 560f, h = grt.rect.height > 1f ? grt.rect.height : 420f;
            gl.cellSize = new Vector2((w - 10f * (cols - 1)) / cols, Mathf.Min(150f, (h - 10f * (rowsN - 1)) / rowsN));
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = cols;
            var shrewCol = Color.Lerp(RuinTheme.Bronze, Palette.AuthorityGold, 0.3f);
            for (int i = 0; i < CrittersGameEngine.DealNames.Length; i++)
            {
                if (i == 2) StallCell(grid.transform, p, neg, shrewCol);   // the stall sits where Whispers used to be
                int o = i;
                string why = _engine.DealProblem(p, i);
                ShopBox(grid.transform, CrittersGameEngine.DealNames[i], DealPrices[i], DealTexts[i], why, shrewCol, () =>
                {
                    CloseSpecialWindow(); ClearTileState();
                    _mpManager.Submit(GameCommand.Ability("shrewd_deal", default(HexCoord), default(HexCoord), o));
                    RefreshTurnGuide();
                });
            }
            // the mercenaries for hire, with their stats and abilities, so a buyer knows what each one does
            var mercBox = CreatePanel(win, "Mercs", new Vector2(0.64f, 0.11f), new Vector2(0.97f, 0.50f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.06f, 0.05f, 0.04f, 0.86f));
            var mercText = CreateText(mercBox, "MercText", "<b><color=#F2B83B>MERCENARIES FOR HIRE</color></b>\n" +
                string.Join("\n", CrittersGameEngine.MercIds.Select(id => $"{CrittersGameEngine.MercCard(neg, id)} ({_engine.MercsForHire(neg, id)} left)")),
                13, TextAnchor.UpperLeft, Vector2.zero, Vector2.one, new Vector2(10f, 8f), new Vector2(-10f, -8f), RuinTheme.Cream);
            mercText.resizeTextForBestFit = true; mercText.resizeTextMinSize = 9; mercText.resizeTextMaxSize = 13;
            CreateButton(win, "BtnLeave", "Walk away", new Vector2(0.20f, 0.025f), new Vector2(0.45f, 0.09f), Palette.FromHex("#5A4632"),
                () => { CloseSpecialWindow(); ClearTileState(); RefreshTurnGuide(); });
        }

        /// <summary>The Mole's stall: 3 buttons, each with a picture of the unit for sale (an abducted unit, or a special
        /// unit that died with a Bounty on it). Buying one puts a Contracted copy at one of your buildings.</summary>
        void StallCell(Transform parent, PlayerState buyer, PlayerState neg, Color accent)
        {
            var cell = new GameObject("Stall", typeof(RectTransform), typeof(Image));
            cell.transform.SetParent(parent, false);
            cell.GetComponent<Image>().color = new Color(0.10f, 0.11f, 0.09f, 0.92f);
            var edge = cell.AddComponent<Outline>(); edge.effectColor = accent; edge.effectDistance = new Vector2(2f, -2f);
            var head = CreateText(cell.transform, "Name", "<b>The Mole's stall</b>  <size=12>(once per turn)</size>", 16, TextAnchor.UpperLeft, new Vector2(0f, 0.80f), new Vector2(1f, 1f), new Vector2(10f, 0f), new Vector2(-10f, -5f), RuinTheme.Cream);
            head.font = RuinTheme.Bold; head.raycastTarget = false;
            var row = new GameObject("Slots", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(cell.transform, false);
            var rrt = row.GetComponent<RectTransform>(); rrt.anchorMin = new Vector2(0f, 0f); rrt.anchorMax = new Vector2(1f, 0.80f); rrt.offsetMin = new Vector2(8f, 6f); rrt.offsetMax = new Vector2(-8f, -2f);
            var hl = row.GetComponent<HorizontalLayoutGroup>(); hl.spacing = 8f; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
            for (int slot = 0; slot < CrittersGameEngine.StallSize; slot++)
            {
                int s = slot;
                var item = slot < _engine.Stall.Count ? _engine.Stall[slot] : null;
                string why = item == null ? "Empty" : _engine.StallProblem(buyer, slot);
                var go = new GameObject("Slot" + slot, typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(row.transform, false);
                var img = go.GetComponent<Image>(); var btn = go.GetComponent<Button>(); btn.targetGraphic = img;
                RuinTheme.StyleButton(btn, img, why == null ? RuinTheme.PanelRaised : new Color(0.14f, 0.15f, 0.12f, 1f));
                var ol = go.AddComponent<Outline>(); ol.effectColor = why == null ? accent : new Color(0.3f, 0.3f, 0.26f, 1f); ol.effectDistance = new Vector2(1.5f, -1.5f);
                btn.interactable = why == null;
                if (item == null)
                {
                    var e = CreateText(go.transform, "Empty", "empty", 12, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, RuinTheme.Muted);
                    e.raycastTarget = false;
                    continue;
                }
                var from = item.FromSeat >= 0 && item.FromSeat < _engine.Players.Count ? _engine.Players[item.FromSeat] : neg;
                // the unit's picture: its miniature in the colors of the faction it was taken from
                // (the fitter sits inside its own slot, so the picture stays above the name and price)
                var picArea = new GameObject("PicSlot", typeof(RectTransform));
                picArea.transform.SetParent(go.transform, false);
                var art = picArea.GetComponent<RectTransform>(); art.anchorMin = new Vector2(0f, 0.37f); art.anchorMax = new Vector2(1f, 1f); art.offsetMin = new Vector2(4f, 0f); art.offsetMax = new Vector2(-4f, -3f);
                var picSlot = new GameObject("Pic", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
                picSlot.transform.SetParent(picArea.transform, false);
                var prt = picSlot.GetComponent<RectTransform>(); prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
                picSlot.GetComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                picSlot.GetComponent<AspectRatioFitter>().aspectRatio = 1f;
                var raw = picSlot.GetComponent<RawImage>(); raw.raycastTarget = false;
                raw.texture = UnitSnapshot.Get(item.Def, from);
                raw.enabled = raw.texture != null;
                if (why != null) raw.color = new Color(1f, 1f, 1f, 0.55f);
                var nm = CreateText(go.transform, "Unit", $"<b>{item.Def.Name}</b> <size=10>{item.Def.BaseAttack + 1}/{item.Def.BaseDefense + 1}/{item.Def.BaseMaxHP}</size>", 12, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0.19f), new Vector2(1f, 0.37f), new Vector2(3f, 0f), new Vector2(-3f, 0f), why == null ? RuinTheme.Cream : RuinTheme.Muted);
                nm.raycastTarget = false; nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 8; nm.resizeTextMaxSize = 12;
                var pr = CreateText(go.transform, "Price", why == null ? CrittersGameEngine.StallPrice(item) : $"<color=#E0A060>{why}</color>", 11, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0.01f), new Vector2(1f, 0.20f), new Vector2(3f, 0f), new Vector2(-3f, 0f), why == null ? Palette.AuthorityGold : RuinTheme.Muted);
                pr.raycastTarget = false; pr.resizeTextForBestFit = true; pr.resizeTextMinSize = 7; pr.resizeTextMaxSize = 11;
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

        /// <summary>The Queen's cheat sheet, with two tabs: the 5 stages, and the Mutation cards she can draft when she evolves.</summary>
        void ShowQueenEvolutionSheet(PlayerState q, bool mutationsTab)
        {
            var win = SpecialWindow("QueenSheet", new Vector2(0.20f, 0.14f), new Vector2(0.80f, 0.88f));
            _specialKey = "sheet_queen";
            Crest(win, FactionId.CarnivorousQueen, new Vector2(0.03f, 0.85f), new Vector2(0.12f, 0.97f));
            var title = CreateText(win, "Title", mutationsTab ? "Evolution cheat sheet: Mutation cards" : "Evolution cheat sheet", 30, TextAnchor.MiddleLeft, new Vector2(0.14f, 0.88f), new Vector2(0.97f, 0.97f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
            title.font = RuinTheme.Display;
            // tabs along the bottom, either side of Close: Stages and Mutation cards
            CreateButton(win, "TabStages", "Stages", new Vector2(0.12f, 0.03f), new Vector2(0.36f, 0.11f),
                mutationsTab ? Palette.UIPanelMid : Palette.UIButtonWarm, () => ShowQueenEvolutionSheet(q, false));
            CreateButton(win, "TabMutations", "Mutation cards", new Vector2(0.64f, 0.03f), new Vector2(0.88f, 0.11f),
                mutationsTab ? Palette.UIButtonWarm : Palette.UIPanelMid, () => ShowQueenEvolutionSheet(q, true));
            if (mutationsTab)
            {
                var queenFaction = q != null ? q.Faction : RulebookDatabase.GetAllFactions().First(f => f.Id == FactionId.CarnivorousQueen);
                var muts = queenFaction.Equipment.ToList();
                CreateText(win, "SubM", "Each evolution drafts 1 of these Mutation cards (the ones she already grew can't be drafted again). Look ahead and plan which you want.",
                    14, TextAnchor.UpperLeft, new Vector2(0.14f, 0.80f), new Vector2(0.97f, 0.88f), Vector2.zero, Vector2.zero, RuinTheme.Muted);
                int n = muts.Count, perRow = 3;
                for (int i = 0; i < n; i++)
                {
                    var m = muts[i];
                    bool had = q != null && q.QueenMutations.Contains(m.Id);
                    int col = i % perRow, rowN = i / perRow;
                    float x0 = 0.04f + col * 0.315f, x1 = x0 + 0.30f;
                    float y1 = 0.79f - rowN * 0.335f, y0 = y1 - 0.32f;
                    var cell = CreatePanel(win, "Mut" + i, new Vector2(x0, y0), new Vector2(x1, y1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                        had ? Color.Lerp(RuinTheme.PanelRaised, Palette.AuthorityGold, 0.25f) : RuinTheme.PanelRaised);
                    var tex = RelicArt.Get(m.Id);
                    if (tex != null)
                    {
                        // the card art keeps its shape inside a holder on the left of the box (the fitter sizes to its parent)
                        var holder = new GameObject("ArtHolder", typeof(RectTransform));
                        holder.transform.SetParent(cell, false);
                        var hr = holder.GetComponent<RectTransform>();
                        hr.anchorMin = new Vector2(0.02f, 0.04f); hr.anchorMax = new Vector2(0.38f, 0.96f); hr.offsetMin = Vector2.zero; hr.offsetMax = Vector2.zero;
                        var artGo = new GameObject("Art", typeof(RectTransform), typeof(RawImage));
                        artGo.transform.SetParent(holder.transform, false);
                        var art = artGo.GetComponent<RectTransform>();
                        art.anchorMin = Vector2.zero; art.anchorMax = Vector2.one; art.offsetMin = Vector2.zero; art.offsetMax = Vector2.zero;
                        var img = artGo.GetComponent<RawImage>(); img.texture = tex; img.raycastTarget = false;
                        artGo.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                        artGo.GetComponent<AspectRatioFitter>().aspectRatio = RelicArt.Aspect;
                    }
                    var txt = CreateText(cell, "Text", $"<b>{m.Name}</b>" + (had ? " <color=#E9C46A>(grown)</color>" : "") + $"\n{m.EffectText}", 13, TextAnchor.UpperLeft,
                        new Vector2(tex != null ? 0.41f : 0.04f, 0.04f), new Vector2(0.97f, 0.96f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
                    txt.resizeTextForBestFit = true; txt.resizeTextMinSize = 9; txt.resizeTextMaxSize = 13;
                }
                CreateButton(win, "BtnClose", "Close", new Vector2(0.40f, 0.03f), new Vector2(0.60f, 0.11f), Palette.FromHex("#5A4632"), () => { CloseSpecialWindow(); RefreshChoicePopup(); });
                return;
            }
            CreateText(win, "Sub", "Survival of the Fittest: in your Draw phase, once the Queen has the Feeding a stage needs, she evolves. Each evolution makes her 5% bigger.",
                14, TextAnchor.UpperLeft, new Vector2(0.14f, 0.80f), new Vector2(0.97f, 0.88f), Vector2.zero, Vector2.zero, RuinTheme.Muted);
            string[] heads = { "Stage", "Attack / Defense / HP", "Feeding needed", "Voracity", "Authority", "Mutations" };
            float[] cols = { 0.04f, 0.33f, 0.53f, 0.68f, 0.79f, 0.89f, 0.97f };
            for (int c = 0; c < heads.Length; c++)
                CreateText(win, "Head" + c, $"<b>{heads[c]}</b>", 14, TextAnchor.MiddleLeft, new Vector2(cols[c] + 0.01f, 0.73f), new Vector2(cols[c + 1], 0.79f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            int cur = q == null ? 0 : q.QueenStage;
            for (int st = 1; st <= CrittersGameEngine.QueenTopStage; st++)
            {
                float y1 = 0.72f - (st - 1) * 0.105f, y0 = y1 - 0.095f;
                var row = CreatePanel(win, "Stage" + st, new Vector2(0.04f, y0), new Vector2(0.97f, y1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                    st == cur ? Color.Lerp(RuinTheme.PanelRaised, Palette.AuthorityGold, 0.25f) : RuinTheme.PanelRaised);
                string[] cells =
                {
                    $"<b>{st}. {CrittersGameEngine.QueenStageNames[st]}</b>" + (st == cur ? " <color=#E9C46A>(now)</color>" : ""),
                    $"{CrittersGameEngine.QueenStageAtk[st]} / {CrittersGameEngine.QueenStageDef[st]} / {CrittersGameEngine.QueenStageHp[st]}",
                    st == 1 ? "start" : CrittersGameEngine.QueenEvolveAt[st].ToString(),
                    st == 1 ? $"{CrittersGameEngine.QueenStartVoracity} to start" : $"+{CrittersGameEngine.QueenVoracityPerEvolution}",
                    st == 1 ? "-" : $"+{CrittersGameEngine.EvolveAuthority}",
                    st == 1 ? "0" : $"+1 ({st - 1} in all)",
                };
                for (int c = 0; c < cells.Length; c++)
                {
                    float x0 = (cols[c] - 0.04f) / 0.93f + 0.01f, x1 = (cols[c + 1] - 0.04f) / 0.93f;
                    CreateText(row, "Cell" + c, cells[c], 15, TextAnchor.MiddleLeft, new Vector2(x0, 0f), new Vector2(x1, 1f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
                }
            }
            CreateText(win, "Note", $"Feeding: +1 for each basic unit she removes or ensnares, +2 for a special unit (meter 0 to {CrittersGameEngine.QueenFeedingMax}). Voracity tops out at {CrittersGameEngine.QueenVoracityMax}.",
                14, TextAnchor.MiddleLeft, new Vector2(0.04f, 0.13f), new Vector2(0.97f, 0.19f), Vector2.zero, Vector2.zero, RuinTheme.Muted);
            CreateButton(win, "BtnClose", "Close", new Vector2(0.40f, 0.03f), new Vector2(0.60f, 0.11f), Palette.FromHex("#5A4632"), () => { CloseSpecialWindow(); RefreshChoicePopup(); });
        }

        void GemDiamond(RectTransform parent, GemType g, Vector2 min, Vector2 max)
        {
            var stone = CreatePanel(parent, "Stone", min, max, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, GemColor(g));
            var sImg = stone.GetComponent<Image>(); sImg.sprite = null; sImg.color = GemColor(g);
            var sFit = stone.gameObject.AddComponent<AspectRatioFitter>(); sFit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth; sFit.aspectRatio = 1f;
            stone.localRotation = Quaternion.Euler(0f, 0f, 45f);
            stone.localScale = Vector3.one * 0.72f;
            var so = stone.gameObject.AddComponent<Outline>(); so.effectColor = Color.Lerp(GemColor(g), Color.white, 0.6f); so.effectDistance = new Vector2(2f, -2f);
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
            CreateButton(win, "BtnSheet", "Cheatsheet", new Vector2(0.03f, 0.025f), new Vector2(0.20f, 0.09f), Palette.FromHex("#3A4B63"),
                () => ShowGizzardCheatsheet(ck));
            CreateButton(win, "BtnKeep", "Keep the gems", new Vector2(0.38f, 0.025f), new Vector2(0.62f, 0.09f), Palette.FromHex("#5A4632"),
                () => { CloseSpecialWindow(); _mpManager.Submit(GameCommand.Choice(CrittersGameEngine.ChooseSkip, default(HexCoord))); });
            return true;
        }
    }
}
