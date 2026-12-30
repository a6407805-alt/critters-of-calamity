using UnityEngine;
using UnityEngine.UI;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Multiplayer;
using CrittersOfCalamity.Visuals;

namespace CrittersOfCalamity.UI
{
    /// <summary>
    /// The popup for a decision the game is waiting on (Prophetic Vision, Martyrdom, "When Crafted" relic choices,
    /// Plague, Ignite...). The deciding player sees buttons and/or green tiles to click; everyone else sees who
    /// the game is waiting on.
    /// </summary>
    public partial class CrittersTabletopHUD
    {
        private GameObject _choicePopup;
        private Text _choiceTitle;
        private Text _choicePrompt;
        private Transform _choiceList;
        private string _choiceShownKey;

        private void BuildChoicePopup(Transform canvasParent)
        {
            // a decision card: carved wood frame, the title on a teal band, the prompt on parchment, the options below
            var root = KitImage(canvasParent, "ChoicePopup", "kit_card", 34f, new Vector2(0.27f, 0.46f), new Vector2(0.58f, 0.88f), Color.white, 1.3f).rectTransform;
            root.GetComponent<Image>().raycastTarget = true;
            root.gameObject.AddComponent<DragWindow>();
            _choicePopup = root.gameObject;
            var band = KitImage(root, "Band", "kit_band", 16f, new Vector2(0f, 1f), new Vector2(1f, 1f), Color.white, 1f);
            band.rectTransform.offsetMin = new Vector2(20f, -66f); band.rectTransform.offsetMax = new Vector2(-20f, -18f);
            _choiceTitle = CreateText(band.rectTransform, "Title", "", 20, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(12f, 2f), new Vector2(-12f, -2f), RuinTheme.Cream);
            _choiceTitle.font = RuinTheme.Heading;
            _choicePrompt = KitPlate(root, "Prompt", "", 15, new Vector2(0f, 0.62f), new Vector2(1f, 1f));
            var prt = (RectTransform)_choicePrompt.transform.parent; prt.offsetMin = new Vector2(22f, 0f); prt.offsetMax = new Vector2(-22f, -76f);
            _choicePrompt.resizeTextMinSize = 11;
            _choiceList = BuildScrollList(root, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.60f));
            _choicePopup.SetActive(false);
        }

        internal void RefreshChoicesAfterBattle() => RefreshChoicePopup();

        private void RefreshChoicePopup()
        {
            if (_choicePopup == null) return;
            var c = _engine != null && _engine.Players.Count > 0 ? _engine.PendingChoice : null;
            if (c == null) { _choicePopup.SetActive(false); _choiceShownKey = null; RefreshGizzardWindow(null, false); RefreshTraderWindow(null, false); return; }

            // A choice (Prophetic Vision and others) waits until the table-wide popups (End phase summary etc.) are closed.
            if ((_announcePopup != null && _announcePopup.activeSelf) || _diceRolling || InTutorial) { _choicePopup.SetActive(false); return; }
            // the Spoils of War / Pillage popups after a battle wait until its result popup has been closed
            if ((ToolkitOn && _toolkit.BattleResultPending) || (_battlePopupModal != null && _battlePopupModal.activeSelf)) { _choicePopup.SetActive(false); return; }

            bool mine = ControlsSeat(c.PlayerIndex);
            // All At Once: the Draw phase relic pick has its own window with the three cards
            if (ToolkitOn && c.Kind == "aao_relic_pick") { _choicePopup.SetActive(false); _choiceShownKey = null; return; }
            // Rapidfire's Recruit popup and war table have their own screen (shown to the player choosing)
            if (ToolkitOn && (c.Kind == "aao_recruit" || c.Kind == "aao_council") && mine) { _choicePopup.SetActive(false); _choiceShownKey = null; return; }
            // the Cockatrice's Gizzard has its own window (gems on one side, combinations on the other)
            if (RefreshGizzardWindow(c, mine)) { _choicePopup.SetActive(false); _choiceShownKey = null; return; }
            // the Capybara Trader's visit: his goods as cards, with the Trader arriving behind them
            if (RefreshTraderWindow(c, mine)) { _choicePopup.SetActive(false); _choiceShownKey = null; return; }
            string key = $"{c.Kind}|{c.PlayerIndex}|{c.Options.Count}|{c.Tiles.Count}|{mine}|{_engine.TurnNumber}|{c.Number}|{(c.Options.Count > 0 ? c.Options[0] : "")}";
            _choicePopup.SetActive(true);
            _choicePopup.transform.SetAsLastSibling();
            if (key == _choiceShownKey) return; // don't rebuild (and lose scroll) on every refresh
            _choiceShownKey = key;

            foreach (Transform t in _choiceList) Destroy(t.gameObject);
            var who = _engine.Players[c.PlayerIndex];
            _choiceTitle.text = c.Title;
            if (!mine)
            {
                _choicePrompt.text = $"Waiting on <b>{who.DisplayName}</b> to decide.";
                return;
            }
            _choicePrompt.text = (_mpManager.OneSeat ? "" : $"<b>{who.DisplayName}</b>: ") + c.Prompt +
                                 (c.Tiles.Count > 0 ? "\n<color=#2E6B1E><b>Click one of the green tiles on the board.</b></color>" : "");

            for (int i = 0; i < c.Options.Count; i++)
            {
                int opt = i;
                var btn = CreateLayoutButton(_choiceList, "Opt", c.Options[i], new Color(0.30f, 0.18f, 0.38f, 1f),
                    () => _mpManager.Submit(GameCommand.Choice(opt, default(HexCoord))));
                bool stall = c.Kind == "trader_visit";   // Traded Goods carry their full card text, so give them room
                btn.gameObject.AddComponent<LayoutElement>().preferredHeight = stall ? 84f : 40f;
                btn.interactable = c.OptionEnabled[i];
                SetFontSize(btn.GetComponentInChildren<Text>(), stall ? 17 : 14);
                GrowToText.On(btn, stall ? 84f : 40f);
                // Choices about relic cards (Prophetic Vision, Ignite, ...): hover a card's button to see the whole card
                if (c.Cards != null && i < c.Cards.Count) AttachCardHover(btn.gameObject, c.Cards[i]);
                else AttachLabelHover(btn.gameObject, c.Options[i]);   // any other option that names a card shows it too
            }
            if (c.CanSkip)
            {
                var skip = CreateLayoutButton(_choiceList, "Skip", c.SkipLabel, Palette.FromHex("#4A4F5A"),
                    () => _mpManager.Submit(GameCommand.Choice(CrittersGameEngine.ChooseSkip, default(HexCoord))));
                skip.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;
                SetFontSize(skip.GetComponentInChildren<Text>(), 14);
                // A long list (the Trader's stall, for one) puts "Don't buy" / Skip at the top so it shows without scrolling
                if (c.Kind == "trader_visit" || c.Options.Count > 4) skip.transform.SetAsFirstSibling();
            }
        }

        /// <summary>A board click while a choice wants a tile. Returns true if the click was used.</summary>
        private bool HandleChoiceTileClick(HexCoord coord)
        {
            var c = _engine?.PendingChoice;
            if (c == null || c.Tiles.Count == 0 || !ControlsSeat(c.PlayerIndex)) return false;
            if (!c.Tiles.Contains(coord)) { ShowLocalNotice("Pick one of the green tiles."); return true; }
            _mpManager.Submit(GameCommand.Choice(CrittersGameEngine.ChooseTile, coord));
            return true;
        }
    }
}
