using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.UI
{
    /// <summary>
    /// The bridge to the UI Toolkit layer (UI/Toolkit). Phased switch: the toolkit draws the main HUD, faction board,
    /// relic crafting, lobby and faction pick, combat result and scoreboard; this uGUI canvas keeps the Turn Guide,
    /// popups, tutorial, saves and settings, and hides the parts the toolkit replaces. The tutorial keeps the uGUI HUD,
    /// because its steps point at those panels. Set UseToolkitUI to false to go back to the uGUI HUD entirely.
    /// </summary>
    public partial class CrittersTabletopHUD
    {
        public static bool UseToolkitUI = true;
        private Toolkit.ToolkitUI _toolkit;
        private static readonly string[] ToolkitReplaces = { "TopBar", "TurnTracker", "BottomBar", "HandCards", "BtnEndTurn" };
        private readonly List<GameObject> _toolkitHidden = new List<GameObject>();

        /// <summary>True when the toolkit layer is running and drawing the HUD (not in the tutorial).</summary>
        public bool ToolkitOn => UseToolkitUI && _toolkit != null && !(_mpManager != null && _mpManager.IsTutorial);

        private void StartToolkitUI()
        {
            if (!UseToolkitUI) return;
            try
            {
                _canvas.sortingOrder = 10;   // uGUI popups stay above the toolkit HUD
                var go = new GameObject("ToolkitUI");
                go.transform.SetParent(transform, false);
                _toolkit = go.AddComponent<Toolkit.ToolkitUI>();
                _toolkit.Init(this, _mpManager, _boardRenderer);
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[ToolkitUI] Couldn't start; keeping the uGUI HUD. " + ex);
                _toolkit = null;
            }
        }

        /// <summary>Hides the uGUI pieces the toolkit draws instead (every frame, since older code may switch them back on).</summary>
        private void ApplyToolkitTakeover()
        {
            if (_canvas == null) return;
            if (_toolkitHidden.Count == 0)
                foreach (var n in ToolkitReplaces)
                {
                    var t = _canvas.transform.Find(n);
                    if (t != null) _toolkitHidden.Add(t.gameObject);
                }
            bool on = ToolkitOn;
            foreach (var go in _toolkitHidden)
                if (on && go.activeSelf) go.SetActive(false);
                else if (!on && !go.activeSelf && _engine != null && _engine.Players.Count > 0 && !_engine.IsPreGame) go.SetActive(true);
        }

        // ---- read-only views the toolkit uses (they reuse the HUD's existing summaries, so no rule is written twice) ----
        public CrittersGameEngine ToolkitEngine => _engine;
        public string ToolkitMeterSummary(PlayerState p) => GetFactionMeterSummary(p);
        public string ToolkitSupply(PlayerState p) => SupplySummary(p);
        public List<RelicCardDef> ToolkitCraftedCards(PlayerState p)
        {
            return CraftedCardsOf(p);
        }
        public bool ToolkitDiceRolling => _diceRolling;
        /// <summary>Units knocked out are still falling over on the board (the battle result waits for them).</summary>
        public bool BoardRemovalsPlaying => _boardRenderer != null && _boardRenderer.RemovalsPlaying;
        public bool ToolkitActivityExpanded => !_activityMin;
        public bool ToolkitTraderAvailable => _stallButton != null && _stallButton.activeSelf;
        public string ToolkitPlayerName
        {
            get => _playerNameInput != null ? _playerNameInput.text : "Player";
            set { if (_playerNameInput != null) _playerNameInput.text = value; }
        }

        // ---- actions the toolkit asks for (same code paths as the uGUI buttons) ----
        public void ToolkitEndTurn() => OnEndTurnClicked();
        public void ToolkitOpenFactions() { if (_toolkit != null && _toolkit.Codex != null) _toolkit.Codex.Toggle(); else ToggleInfoModal(); }
        /// <summary>The top bar's menu button: shows or hides the Activity panel (the log and the selected tile).</summary>
        public void ToolkitToggleActivity()
        {
            _activityMin = !_activityMin;
            ApplyRightColumnLayout();
            FitObjectiveToText();
            RefreshRightColumn();
        }
        public void ToolkitOpenSettings() => OpenSettings();
        public void ToolkitToggleTrader() { ToggleModal(_stallModal); RefreshStallModal(); }
        public void ToolkitShowTitle() { _onTitle = true; ShowMainMenu(); }
        public void ToolkitShowMenuPanel(string key) { _onTitle = false; ShowMainMenu(); ShowPlayPanel(key); RefreshMainMenu(); }
        public void ToolkitHideMenu() => HideMainMenu();
    }
}
