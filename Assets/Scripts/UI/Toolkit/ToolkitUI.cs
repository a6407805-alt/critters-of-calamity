using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Multiplayer;
using CrittersOfCalamity.Visuals;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>
    /// The UI Toolkit layer: the main HUD, the faction board, relic crafting, the lobby and faction pick, the combat
    /// result and the scoreboard. It reads game state through the engine's events and the session manager and never
    /// holds game rules: every action is a GameCommand, checked by the engine.
    ///
    /// Phased switch: the legacy uGUI canvas still draws the Turn Guide, every choice and battle-decision popup, the
    /// tutorial, saves and settings. CrittersTabletopHUD hides the uGUI parts this layer replaces.
    ///
    /// Preview with placeholder data (outside a match): F7 shows the HUD on a sample 4-faction game, Shift+F7 a sample
    /// combat result, Ctrl+F7 the scoreboard, Alt+F7 cycles the faction board, relics and lobby. F7 again ends the preview.
    /// </summary>
    public class ToolkitUI : MonoBehaviour
    {
        public CrittersTabletopHUD Hud { get; private set; }
        public CrittersMultiplayerSessionManager Session { get; private set; }
        public Tabletop3DBoardRenderer Board { get; private set; }
        public VisualElement Root { get; private set; }

        internal HudScreen HudView;
        internal FactionBoardScreen BoardView;
        internal CraftingScreen Crafting;
        internal LobbyScreen Lobby;
        internal FactionPickScreen Pick;
        internal CombatScreen Combat;
        internal ScoreboardScreen Score;
        internal CodexScreen Codex;
        internal LaneBattleScreen Lanes;
        internal RelicPickScreen RelicPick;
        internal RapidfireScreen Rapidfire;

        UIDocument _doc;
        CrittersGameEngine _bound;
        CrittersGameEngine _preview;
        bool _dirty = true;
        bool _lobbyOpen;
        bool _scoreShown;
        int _previewScreen;
        bool _previewLobby;
        int _logSeen = -1;
        int _fxSeen = -1;
        RelicFx _fx;
        int _revealTurn = -1, _revealPlayer = -1;
        readonly Queue<BattleReport> _battles = new Queue<BattleReport>();

        public bool Previewing => _preview != null;
        public CrittersGameEngine Engine => _preview ?? Session?.Engine;
        public int Viewer => Previewing ? 0 : Session.ViewingSeat;

        public void Init(CrittersTabletopHUD hud, CrittersMultiplayerSessionManager session, Tabletop3DBoardRenderer board)
        {
            Hud = hud;
            Session = session;
            Board = board;

            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.name = "CrittersPanelSettings";
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1920, 1080);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 0.5f;
            ps.sortingOrder = UnderUgui;   // under the uGUI canvas, so its popups stay on top (raised while a window is open)
            _ps = ps;
            ps.themeStyleSheet = Resources.Load<ThemeStyleSheet>("UIToolkit/CrittersTheme");
            ps.clearColor = false;

            var go = new GameObject("UIDocument");
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            _doc = go.AddComponent<UIDocument>();
            _doc.panelSettings = ps;
            go.SetActive(true);

            Root = _doc.rootVisualElement;
            Root.pickingMode = PickingMode.Ignore;
            Root.AddToClassList("ccu-root");

            HudView = new HudScreen(this, Load("Hud"));
            BoardView = new FactionBoardScreen(this, Load("FactionBoard"));
            Crafting = new CraftingScreen(this, Load("Crafting"));
            Pick = new FactionPickScreen(this, Load("FactionPick"));
            Combat = new CombatScreen(this, Load("Combat"));
            Score = new ScoreboardScreen(this, Load("Scoreboard"));
            Lobby = new LobbyScreen(this, Load("Lobby"));
            Codex = new CodexScreen(this, Load("Codex"));
            var aao = Load("AllAtOnce");   // All At Once: the lane battle and the Draw phase relic pick
            Lanes = new LaneBattleScreen(this, aao);
            RelicPick = new RelicPickScreen(this, aao);
            Rapidfire = new RapidfireScreen(this, aao);   // Rapidfire's Recruit popup and war table
            _fx = new RelicFx(Root, r => HudView.CounterRect(r));

            Session.OnMatchStarted += _ => { BindEngine(Session.Engine); ResetMatchState(); };
            // after Take back the game is rebuilt: rebind quietly (no turn reveal, no repeat notifications)
            Session.OnEngineReplaced += () => { BindEngine(Session.Engine); _logSeen = Engine != null ? Engine.LogTotal : -1; _fxSeen = Engine != null ? Engine.RelicFxCount : -1; _dirty = true; };
            Session.OnReturnedToMenu += _ => { BindEngine(null); ResetMatchState(); CloseAll(); };
            Session.OnSessionUpdated += () => _dirty = true;
            Session.OnCommandApplied += (c, ok) => _dirty = true;
            if (Session.Engine != null && Session.InMatch) BindEngine(Session.Engine);
        }

        internal VisualElement Load(string name)
        {
            var vta = Resources.Load<VisualTreeAsset>("UIToolkit/" + name);
            if (vta == null) { Debug.LogError("[ToolkitUI] missing UXML: " + name); return new VisualElement(); }
            var tc = vta.Instantiate();
            tc.pickingMode = PickingMode.Ignore;
            tc.AddToClassList("screen");
            Root.Add(tc);
            return tc;
        }

        void BindEngine(CrittersGameEngine e)
        {
            if (_bound != null)
            {
                _bound.OnStateChanged -= MarkDirty;
                _bound.OnBattleResolved -= QueueBattle;
            }
            _bound = e;
            if (_bound != null)
            {
                _bound.OnStateChanged += MarkDirty;
                _bound.OnBattleResolved += QueueBattle;
            }
            _dirty = true;
        }

        void ResetMatchState()
        {
            _scoreShown = false;
            _logSeen = Engine != null ? Engine.LogTotal : -1;
            _fxSeen = Engine != null ? Engine.RelicFxCount : -1;
            _revealTurn = _revealPlayer = -1;
            _battles.Clear();
            HudView.ClearNotifications();
            _dirty = true;
        }

        public void MarkDirty() => _dirty = true;
        /// <summary>A battle result is on screen or about to be (choices that follow a battle wait for it).</summary>
        public bool BattleResultPending => (Combat != null && (Combat.IsOpen || _battles.Count > 0)) || (Lanes != null && Lanes.IsOpen);
        void QueueBattle(BattleReport r)
        {
            if (r == null) return;
            if (r.Lanes) { Lanes.ShowResult(r); return; }   // a lane battle shows its result on its own screen
            _battles.Enqueue(r);
        }

        public void OpenLobby() { _lobbyOpen = true; Lobby.Open(); _dirty = true; }
        public void CloseLobby() { _lobbyOpen = false; Lobby.Close(); }

        void CloseAll()
        {
            BoardView.Close();
            Crafting.Close();
            Combat.Close();
            Score.Close();
            Codex?.Close();
            if (Lanes != null && Lanes.IsOpen) Lanes.Close();
        }

        /// <summary>True when the viewing player may act right now (their turn, nothing pending, on this computer or their seat).</summary>
        public bool CanAct
        {
            get
            {
                var e = Engine;
                if (Previewing || e == null || !Session.InMatch || e.Players.Count == 0 || e.IsPreGame) return false;
                if (e.CurrentPhase == TurnPhase.GameOver || e.PendingChoice != null || e.PendingBattle != null) return false;
                if (Session.OneSeat && Session.MySeat != e.CurrentTurnPlayerIndex) return false;
                return true;
            }
        }

        void Update()
        {
#if UNITY_EDITOR
            CrittersOfCalamity.Visuals.PortraitRenderer.Poll();
#endif
            var kb = Keyboard.current;
            if (kb != null && kb.f7Key.wasPressedThisFrame && !Session.InMatch)
            {
                bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                bool ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
                bool alt = kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;
                if (alt)
                {
                    // cycle the other screens on the placeholder game: faction board, relics, lobby, back to the HUD
                    if (!Previewing) StartPreview();
                    _previewScreen = (_previewScreen + 1) % 4;
                    BoardView.Close(); Crafting.Close(); _previewLobby = false;
                    if (_previewScreen == 1) BoardView.Open();
                    else if (_previewScreen == 2) Crafting.Open();
                    else if (_previewScreen == 3) _previewLobby = true;
                    _dirty = true;
                }
                else if (shift || ctrl)
                {
                    if (!Previewing) StartPreview();
                    if (shift) Combat.Show(PlaceholderGame.SampleBattle(_preview), _preview);
                    else Score.Show(PlaceholderGame.Finish(_preview));
                }
                else if (Previewing) StopPreview();
                else StartPreview();
            }

            Codex?.Tick();

            // a battle result waits for the dice animation to finish
            if (_battles.Count > 0 && !Combat.IsOpen && !Hud.ToolkitDiceRolling && !Hud.BoardRemovalsPlaying) Combat.Show(_battles.Dequeue(), Engine);
        }

        void StartPreview()
        {
            _preview = PlaceholderGame.Create();
            Hud.ToolkitHideMenu();
            CloseLobby();
            ResetMatchState();
            HudView.Notify("relic", "Relic unearthed", "Player 2 unearthed the War Horn from the Excavation Area.");
            HudView.Notify("battle", "Battle at 1,-2", "Player 3 (attacker) won: 2 HP to the defenders.");
            HudView.Notify("opponent", "Player 4", "Player 4 moved 2 units to tile 0,3.");
            _dirty = true;
        }

        void StopPreview()
        {
            _preview = null;
            _previewLobby = false;
            _previewScreen = 0;
            CloseAll();
            HudView.ClearNotifications();
            Hud.ToolkitShowTitle();
            _dirty = true;
        }

        const int UnderUgui = -10, OverUgui = 20;
        PanelSettings _ps;

        void LateUpdate()
        {
            // An open window (Relics, faction board, battle, scoreboard) sits above the older uGUI panels so nothing
            // covers it; while a choice popup (still uGUI) is waiting, it drops back so the popup can be answered.
            if (_ps != null)
            {
                var e = Engine;
                bool laneBattle = e != null && e.PendingBattle != null && e.PendingBattle.Lanes != null;
                bool window = (Lanes != null && Lanes.IsOpen) || (RelicPick != null && RelicPick.IsOpen) || (Codex != null && Codex.IsOpen) || (Crafting != null && Crafting.IsOpen) || (BoardView != null && BoardView.IsOpen) || (Combat != null && Combat.IsOpen) || (Score != null && Score.IsOpen);   // null after a script reload mid-play
                bool rfOpen = Rapidfire != null && Rapidfire.IsOpen;
                bool choiceWaiting = (e != null && ((e.PendingChoice != null && !(RelicPick != null && RelicPick.IsOpen) && !rfOpen) || (e.PendingBattle != null && !laneBattle))) || (Hud != null && Hud.ConfirmOpen);
                // an opponent's hover card from the top bar must sit over the Objective and Crusade panels
                bool hoverCard = HudView != null && HudView.OpponentCardOpen;
                if (Lanes != null && Lanes.IsOpen) choiceWaiting = false;   // a lane battle's choices are on its own screen; popups after it wait
                int want = (window && !choiceWaiting) || hoverCard ? OverUgui : UnderUgui;
                if (Codex != null && Codex.IsOpen && !choiceWaiting) want = 900;
                if ((Lanes != null && Lanes.IsOpen) || (RelicPick != null && RelicPick.IsOpen) || rfOpen) want = 900;   // the lane battle and the relic pick cover the whole screen   // the faction book covers the whole screen, uGUI panels too
                if (_ps.sortingOrder != want) _ps.sortingOrder = want;
            }
            if (!_dirty) return;
            _dirty = false;
            Refresh();
        }

        void Refresh()
        {
            var e = Engine;
            bool tutorial = Session.IsTutorial;
            bool inMatch = Previewing || (Session.InMatch && e != null && e.Players.Count > 0);
            bool pregame = inMatch && e.IsPreGame;
            bool hudOn = inMatch && !pregame && !tutorial;

            HudView.SetVisible(hudOn);
            if (!hudOn) { BoardView.Close(); Crafting.Close(); }
            Pick.SetVisible(inMatch && !tutorial && e.CurrentPhase == TurnPhase.PreGame_FactionPick);
            bool lobbyOn = (!Session.InMatch && !Previewing && (_lobbyOpen || Session.Mode != SessionMode.Menu)) || (Previewing && _previewLobby);
            if (lobbyOn) Lobby.Open(); else Lobby.Close();
            if (lobbyOn) Lobby.Refresh();

            if (!inMatch) return;
            if (Pick.IsVisible) Pick.Refresh(e);
            if (!hudOn) return;

            int viewer = Mathf.Clamp(Viewer, 0, e.Players.Count - 1);
            var p = e.Players[viewer];
            if (p.Faction == null) return;

            ProcessLog(e, viewer);
            // a relic was just crafted or disassembled: play its card animation
            if (_fxSeen < 0) _fxSeen = e.RelicFxCount;
            else if (e.RelicFxCount != _fxSeen)
            {
                _fxSeen = e.RelicFxCount;
                if (e.RelicFxCard != null && e.RelicFxPlayer >= 0 && e.RelicFxPlayer < e.Players.Count)
                    _fx.Play(e.RelicFxCard, e.RelicFxDisassemble, e.RelicFxGain, e.Players[e.RelicFxPlayer].DisplayName);
            }
            HudView.Refresh(e, p);
            if (BoardView.IsOpen) BoardView.Refresh(e, p);
            if (Crafting.IsOpen) Crafting.Refresh(e, p);
            if (Codex.IsOpen) Codex.Refresh();
            Lanes.Sync();
            RelicPick.Sync();
            Rapidfire.Sync();

            // the turn-start reveal: once per turn, when the turn changes
            if (e.TurnNumber != _revealTurn || e.CurrentTurnPlayerIndex != _revealPlayer)
            {
                bool first = _revealTurn < 0;
                _revealTurn = e.TurnNumber;
                _revealPlayer = e.CurrentTurnPlayerIndex;
                HudView.Reveal(e, p, first);
            }

            if (!_scoreShown && e.CurrentPhase == TurnPhase.GameOver && e.WinnerPlayerIndex >= 0)
            {
                _scoreShown = true;
                Score.Show(e);
            }
        }

        /// <summary>Turns new log lines into notifications: relics unearthed, battles, and what opponents did on their turn.</summary>
        void ProcessLog(CrittersGameEngine e, int viewer)
        {
            if (_logSeen < 0) { _logSeen = e.LogTotal; return; }
            int added = Mathf.Min(e.GameLog.Count, e.LogTotal - _logSeen);
            _logSeen = e.LogTotal;
            if (added <= 0) return;
            var me = e.Players[viewer];
            var current = e.Players[e.CurrentTurnPlayerIndex];
            bool opponentsTurn = current != me;
            foreach (var raw in e.GameLog.Skip(e.GameLog.Count - added))
            {
                string line = raw.StartsWith("[T") && raw.Contains("] ") ? raw.Substring(raw.IndexOf("] ") + 2) : raw;
                if (line.Contains("unearthed") || line.Contains("Unearthed"))
                    HudView.Notify("relic", "Relic unearthed", line);
                else if (line.Contains("declared a battle"))
                    HudView.Notify("battle", "Battle declared", line);
                else if (opponentsTurn && line.StartsWith(current.DisplayName) &&
                         (line.Contains(" moved") || line.Contains("Recruit") || line.Contains(" crafted") || line.Contains(" looted") ||
                          line.Contains(" assembled") || line.Contains(" placed") || line.Contains(" used ")))
                    HudView.Notify("opponent", current.DisplayName, line);
            }
        }
    }
}
