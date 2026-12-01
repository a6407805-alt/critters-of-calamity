using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Visuals;
using CrittersOfCalamity.Multiplayer;

namespace CrittersOfCalamity.UI
{
    /// <summary>
    /// Full uGUI Tabletop Interface (no OnGUI) for Eben's Critters of Calamity - Core Rulebook: Eight Faction Edition:
    /// - Top Bar: 4-Player Authority Scoreboard (click any player badge to focus camera on their stronghold), Turn/Phase Banner, Capybara Stall toggle, 8-Faction Codex & Room Lobby toggle
    /// - Left Panel (Collapsible): 5-Card Excavation Area (Unearth button per slot), Relic & Resource Deck counters, Selected Hex Inspector (showing 6-unit stacking limit)
    /// - Right Panel (Collapsible): Active Player's Faction Board (Meters, Species Traits, Table Relics, Battle Log)
    /// - Bottom Bar: Active Player's Resource Pile, Relic Hand with SEPARATE [Assemble] and [Disassemble] buttons per card, and Phase Actions (Craft Building, Move, Battle, Loot, Recruit, Faction Abilities Drawer, Next Phase)
    /// </summary>
    public partial class CrittersTabletopHUD : MonoBehaviour
    {
        private CrittersGameEngine _engine;
        private Tabletop3DBoardRenderer _boardRenderer;
        private CrittersMultiplayerSessionManager _mpManager;

        private Font _uiFont;
        private Canvas _canvas;
        private GameObject _stallButton;
        private GameObject _activityPanel;
        private GameObject _bottomBar;

        // UI References
        private Text _topStatusText;
        private Text[] _playerScoreBadges = new Text[4];
        private RectTransform _leftPanelRt;
        private RectTransform _burnedPanelRt;
        private GameObject _burnedTab;
        private Transform _burnedList;
        private string _burnedShownKey;

        /// <summary>The Burned Area drawer: burned resource cards by kind, and every burned relic card (hover for its text).</summary>
        private void RefreshBurnedDrawer()
        {
            if (_burnedTab == null || _engine == null) return;
            bool squirrels = !_engine.IsPreGame && _engine.Players.Any(p => p.Faction != null && p.Faction.Id == FactionId.FirestartingSquirrels);
            _burnedTab.SetActive(false);   // the Burned Area now lives on the table; click it there to open this list
            if (!squirrels) { _burnedPanelRt.gameObject.SetActive(false); return; }
            if (!_burnedPanelRt.gameObject.activeSelf) return;
            string key = string.Join(",", _engine.BurnedResources.Select(x => (int)x)) + "|" + string.Join(",", _engine.BurnedRelics.Select(c => c.Id));
            if (key == _burnedShownKey) return;
            _burnedShownKey = key;
            foreach (Transform c in _burnedList) Destroy(c.gameObject);
            void Line(string text)
            {
                var t = CreateText(_burnedList, "Line", text, 14, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.ParchmentMap);
                t.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;
            }
            Line($"<b>Resource cards burned: {_engine.BurnedResources.Count}</b>");
            foreach (var kind in new[] { ResourceType.Wood, ResourceType.Stone, ResourceType.Gold, ResourceType.Charcoal })
            {
                int n = _engine.BurnedResources.Count(x => x == kind);
                if (n > 0) Line($"   {kind}: {n}");
            }
            Line($"<b>Relic cards burned: {_engine.BurnedRelics.Count}</b>" + (_engine.BurnedRelics.Count > 0 ? "  (hover for the card)" : ""));
            foreach (var card in _engine.BurnedRelics)
            {
                var b = CreateLayoutButton(_burnedList, "Burned", $"   {card.Name}", new Color(0.32f, 0.16f, 0.12f, 1f), () => { });
                b.gameObject.AddComponent<LayoutElement>().preferredHeight = 30f;
                SetFontSize(b.GetComponentInChildren<Text>(), 14);
                AttachCardHover(b.gameObject, card);
            }
        }
        private RectTransform _rightPanelRt;
        private Text _selectedHexText;
        private Text _factionBoardText;
        private Text _gameLogText;
        private Text _handAndResourcesText;
        private Transform _excavationButtonsRoot;
        private Transform _handButtonsRoot;

        // Modals
        private GameObject _lobbyCodexModal;
        private Text _codexDetailText;


        private GameObject _stallModal;
        private Transform _stallButtonsRoot;

        private GameObject _battlePopupModal;
        private Text _battlePopupText;

        private GameObject _battleDecisionModal;
        private Text _battleDecisionHeaderText;
        private Text _battleDecisionBodyText;

        // Move action two-click state
        private bool _awaitingMoveDestination = false;
        private HexCoord _moveOriginCoord;


        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrapScene()
        {
            var existing = FindObjectsByType<CrittersTabletopHUD>();
            if (existing.Length > 0)
            {
                existing[0].EnsureInitialized();
                return;
            }

            var rootGo = new GameObject("CrittersOfCalamity_GameController");
            DontDestroyOnLoad(rootGo);

            var mp = rootGo.AddComponent<CrittersMultiplayerSessionManager>();
            var board = rootGo.AddComponent<Tabletop3DBoardRenderer>();
            var hud = rootGo.AddComponent<CrittersTabletopHUD>();
            hud.Initialize(board, mp);
        }

        void Start()
        {
            EnsureInitialized();
        }

        public void EnsureInitialized()
        {
            if (_engine != null) return;
            var board = GetComponent<Tabletop3DBoardRenderer>() ?? gameObject.AddComponent<Tabletop3DBoardRenderer>();
            var mp = GetComponent<CrittersMultiplayerSessionManager>() ?? gameObject.AddComponent<CrittersMultiplayerSessionManager>();
            Initialize(board, mp);
        }

        public void Initialize(Tabletop3DBoardRenderer boardRenderer, CrittersMultiplayerSessionManager mpManager)
        {
            if (_engine != null) return;

            _boardRenderer = boardRenderer;
            _mpManager = mpManager;
            _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_uiFont == null)
                _uiFont = Font.CreateDynamicFontFromOSFont("Arial", 14);

            EnsureEventSystem();
            BuildCanvasHierarchy();

            _engine = new CrittersGameEngine(); // empty until a match starts
            _boardRenderer.OnHexClicked += HandleHexClicked;
            _boardRenderer.OnPieceClicked += HandlePieceClicked;
            _boardRenderer.OnTableObjectClicked += HandleTableObjectClicked;
            _mpManager.OnSessionUpdated += HandleSessionUpdated;
            _mpManager.OnMatchStarted += HandleMatchStarted;
            _mpManager.OnCommandApplied += HandleCommandApplied;
            _mpManager.OnLocalNotice += ShowLocalNotice;
            _mpManager.OnReturnedToMenu += HandleReturnedToMenu;

            SetupMusic();
            ShowMainMenu();
        }

        /// <summary>Every computer builds the same match from the same seed; this hooks the HUD and board up to it.</summary>
        private void HandleMatchStarted(MatchStartInfo info)
        {
            ResetActivity();
            _guideMinimized = false;
            BindToEngine(_mpManager.Engine);
            // Coming back mid-game: if a battle is waiting on this player, the "decision needed" event already fired, so ask again
            var waiting = _mpManager.Engine.PendingBattle?.CurrentDecision;
            if (waiting != null && _mpManager.Engine.Players.Count > 0) ShowBattleDecisionModal(waiting);
            HideMainMenu();
            if (_tutorialPanel != null) _tutorialPanel.SetActive(false);
            if (_mpManager.IsTutorial) StartTutorialUI();
        }

        private void BindToEngine(CrittersGameEngine engine)
        {
            if (_engine != null)
            {
                _engine.OnStateChanged -= RefreshHUD;
                _engine.OnBattleResolved -= ShowBattleReportPopup;
                _engine.OnBattleDecisionRequired -= ShowBattleDecisionModal;
                _engine.OnAnnouncement -= OnEngineAnnouncement;
                _engine.OnPrivateNotice -= OnEnginePrivateNotice;
                _engine.OnDiceRolled -= StartDiceTumble;
            }
            _engine = engine;
            _engine.OnStateChanged += RefreshHUD;
            _engine.OnBattleResolved += ShowBattleReportPopup;
            _engine.OnBattleDecisionRequired += ShowBattleDecisionModal;
            _engine.OnAnnouncement += OnEngineAnnouncement;
            _engine.OnPrivateNotice += OnEnginePrivateNotice;
            _engine.OnDiceRolled += StartDiceTumble;
            _announcements.Clear();
            _afterDice.Clear();
            _diceRolling = false;

            _awaitingMoveDestination = false;
            _boardRenderer.BindEngine(_engine);
            _boardRenderer.ResetCameraToOverview();
            RefreshHUD();
        }

        private void HandleSessionUpdated()
        {
            RefreshMainMenu();
            RefreshHUD();
        }

        private void HandleReturnedToMenu(string reason)
        {
            if (_tutorialPanel != null) _tutorialPanel.SetActive(false);
            if (_battleDecisionModal != null) _battleDecisionModal.SetActive(false);
            if (_battlePopupModal != null) _battlePopupModal.SetActive(false);
            // nothing from the game that just ended stays on screen
            _announcements.Clear();
            if (_announcePopup != null) _announcePopup.SetActive(false);
            if (_choicePopup != null) _choicePopup.SetActive(false);
            if (_diceOverlay != null) _diceOverlay.SetActive(false);
            _goalIntroShown = false;
            _revealStart = -1f;
            if (_goalIntro != null) { Destroy(_goalIntro); _goalIntro = null; }
            if (_cardModal != null) { Destroy(_cardModal); _cardModal = null; }
            if (_trackerRoot != null) _trackerRoot.SetActive(false);
            if (_handCardsRoot != null) _handCardsRoot.gameObject.SetActive(false);
            if (_craftedRowRoot != null) _craftedRowRoot.gameObject.SetActive(false);
            _afterDice.Clear();
            _diceRolling = false;
            ShowMainMenu();
        }

        /// <summary>A message just for this player (not part of the shared game).</summary>
        private void ShowLocalNotice(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            if (_engine != null && _engine.Players.Count > 0)
            {
                _engine.Log($"[You] {message}");
                AddActivity($"<color=#E07070>{message}</color>");
                RefreshHUD();
            }
            else
            {
                RefreshMainMenu();
            }
        }

        /// <summary>Tells the player who sent an action when the rules didn't allow it.</summary>
        private void HandleCommandApplied(GameCommand cmd, bool ok)
        {
            bool mine = !_mpManager.IsOnline || cmd.Seat == _mpManager.LocalSeat;
            if (!ok && mine)
            {
                string why;
                switch (cmd.Type)
                {
                    case GameCommandType.Move: why = $"Move from ({cmd.A}, {cmd.B}) to ({cmd.C}, {cmd.D}) isn't legal."; break;
                    case GameCommandType.Loot: why = "Can't Loot there (you need units on the tile, no enemy pieces, and it can't have been looted this turn)."; break;
                    case GameCommandType.Recruit: why = "Can't Recruit right now (Main phase, an action left, and a recruitment building with room)."; break;
                    case GameCommandType.CraftBuilding: why = "Can't craft your building there (Excavation phase, unused Craft action, the cost, and a legal tile)."; break;
                    case GameCommandType.Unearth: why = "Can't Unearth that card (Excavation phase, unused Unearth, and its cost)."; break;
                    case GameCommandType.Assemble: why = "Can't Assemble that card (Excavation phase, unused Assemble, and its cost)."; break;
                    case GameCommandType.Disassemble: why = "Can't Disassemble that card (Excavation phase and unused Disassemble)."; break;
                    case GameCommandType.FactionAction: why = "That faction action can't be used right now (check costs, meters and the selected tile)."; break;
                    case GameCommandType.CraftEquipment: why = $"Can't craft '{cmd.S}' right now (cost and target unit on the board)."; break;
                    case GameCommandType.BuyTradedGood: why = "Can't buy that Traded Good (needs the Capybara Trader nearby and its cost)."; break;
                    default: why = "That action isn't allowed right now."; break;
                }
                _engine.Log($"[You] {why}");
                AddActivity($"<color=#E07070>{why}</color>");
            }
            RecordActivity(cmd, ok);
            if (cmd.Type == GameCommandType.RollDice && ok) PlayDiceRollAnimation(cmd.Seat);
            RefreshHUD();
            if (_stallModal != null && _stallModal.activeSelf) RefreshStallModal();
        }

        private void HandleHexClicked(HexCoord coord)
        {
            _clickUsedByAction = false;
            if (HandleSetupTileClick(coord) || HandleGuideTileClick(coord))
            {
                _clickUsedByAction = true; // don't also open the piece details popup
                RefreshHUD();
                return;
            }
            if (_awaitingMoveDestination)
            {
                _awaitingMoveDestination = false;
                _mpManager.Submit(GameCommand.Move(_moveOriginCoord, coord));
            }
            RefreshHUD();
        }

        private void EnsureEventSystem()
        {
            if (FindObjectsByType<EventSystem>().Length == 0)
            {
                var esGo = new GameObject("EventSystem");
                esGo.AddComponent<EventSystem>();
                esGo.AddComponent<InputSystemUIInputModule>();
            }
        }

        private void BuildCanvasHierarchy()
        {
            var canvasGo = new GameObject("TabletopHUD_Canvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            // Layout (1920x1080 reference): a slim top bar; the Turn Guide owns the right-hand column; the board keeps
            // the middle. Your faction board and the table info are drawers on the left (closed by default); a small
            // Activity feed sits bottom-left; your resources and hand are a compact strip along the bottom.

            // 1. TOP BAR: turn and phase, the players' Authority, camera and menu buttons
            var topBar = CreatePanel(canvasGo.transform, "TopBar",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, 74f), Palette.UIPanelDark);

            _topStatusText = CreateText(topBar, "TopStatusText", "CRITTERS OF CALAMITY", 17, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.24f, 1f), new Vector2(14f, 0f), new Vector2(-6f, 0f), Palette.AuthorityGold);

            for (int i = 0; i < 4; i++)
            {
                int capturedIdx = i;
                float xMin = 0.245f + i * 0.116f;
                float xMax = xMin + 0.112f;
                var badgeBtn = CreateButton(topBar, $"PlayerBadge_{i}", $"P{i + 1}",
                    new Vector2(xMin, 0.06f), new Vector2(xMax, 0.94f), Palette.UIPanelMid, () => FocusCameraOnPlayer(capturedIdx));
                _playerScoreBadges[i] = badgeBtn.GetComponentInChildren<Text>();
                SetFontSize(_playerScoreBadges[i], 17);
            }

            CreateButton(topBar, "BtnResetCam", "Overview [Space]",
                new Vector2(0.715f, 0.15f), new Vector2(0.785f, 0.85f), Palette.UIButtonBlue, () => _boardRenderer.ResetCameraToOverview());
            _stallButton = CreateButton(topBar, "BtnCapybaraStall", "Trader Stall",
                new Vector2(0.79f, 0.15f), new Vector2(0.86f, 0.85f), Palette.UIButtonTeal, () =>
                {
                    ToggleModal(_stallModal);
                    RefreshStallModal();
                }).gameObject;
            CreateButton(topBar, "BtnRulebook", "Rulebook & Factions",
                new Vector2(0.865f, 0.15f), new Vector2(0.945f, 0.85f), Palette.UIButtonWarm, () => ToggleInfoModal());
            CreateButton(topBar, "BtnSettings", "Settings",
                new Vector2(0.948f, 0.15f), new Vector2(0.997f, 0.85f), Palette.UIPanelMid, () => OpenSettings());

            // 2. LEFT DRAWER TABS (just under the top bar)
            CreateButton(canvasGo.transform, "TabMyFaction", "My Faction",
                new Vector2(0.005f, 0.882f), new Vector2(0.090f, 0.925f), Palette.UIPanelMid, () => ToggleDrawer(_rightPanelRt));
            CreateButton(canvasGo.transform, "TabTable", "Selected Tile",
                new Vector2(0.093f, 0.882f), new Vector2(0.178f, 0.925f), Palette.UIPanelMid, () => ToggleDrawer(_leftPanelRt));

            // 2a. Selected Tile drawer (the Excavation Area is on the table around the board now)
            _leftPanelRt = CreatePanel(canvasGo.transform, "TableDrawer",
                new Vector2(0.005f, 0.33f), new Vector2(0.235f, 0.877f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, Palette.UIPanelDark);

            CreateText(_leftPanelRt, "ExcavationHeader", "EXCAVATION AREA  (Unearth: pay the cost to craft)", 14, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.945f), new Vector2(1f, 0.995f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);

            var excRootGo = new GameObject("ExcavationSlots");
            excRootGo.transform.SetParent(_leftPanelRt, false);
            var excRt = excRootGo.AddComponent<RectTransform>();
            // the card boxes take most of the drawer; the selected-tile text below gets the rest
            excRt.anchorMin = new Vector2(0.02f, 0.27f);
            excRt.anchorMax = new Vector2(0.98f, 0.94f);
            excRt.offsetMin = Vector2.zero;
            excRt.offsetMax = Vector2.zero;
            var excLayout = excRootGo.AddComponent<VerticalLayoutGroup>();
            excLayout.spacing = 3f;
            excLayout.childControlHeight = true;
            excLayout.childControlWidth = true;
            excLayout.childForceExpandHeight = true;
            excLayout.childForceExpandWidth = true;
            _excavationButtonsRoot = excRootGo.transform;
            excRootGo.SetActive(false);   // replaced by the physical Excavation Area on the table

            _excavationRt = excRt;
            _selectedHexText = CreateText(_leftPanelRt, "SelectedHexInspector", "", 15, TextAnchor.UpperLeft,
                new Vector2(0.04f, 0.02f), new Vector2(0.96f, 0.98f), Vector2.zero, Vector2.zero, Palette.ParchmentMap);
            _selectedHexText.resizeTextMinSize = 11;
            _hexToggle = null;

            // 2b. My Faction drawer: meters, Table relics, supply, and the full log
            _rightPanelRt = CreatePanel(canvasGo.transform, "FactionDrawer",
                new Vector2(0.005f, 0.33f), new Vector2(0.235f, 0.877f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, Palette.UIPanelDark);

            // The faction board scrolls at a readable size instead of shrinking its font to fit
            _factionBoardText = CreateScrollingText(_rightPanelRt, "FactionBoard", new Vector2(0.03f, 0.40f), new Vector2(0.97f, 0.985f), 16, Palette.ParchmentMap);
            _gameLogText = CreateText(_rightPanelRt, "GameLogText", "", 12, TextAnchor.LowerLeft,
                new Vector2(0.04f, 0.02f), new Vector2(0.96f, 0.34f), Vector2.zero, Vector2.zero, Palette.UITextMuted);
            _gameLogText.lineSpacing = 1.1f;
            // The Tabletop and battle log can be minimized to give the faction board the whole drawer
            _logToggle = CreateButton(_rightPanelRt, "BtnToggleLog", "Hide log", new Vector2(0.78f, 0.345f), new Vector2(0.97f, 0.385f),
                Palette.UIPanelMid, () => { _logMinimized = !_logMinimized; ApplyDrawerLayouts(); });
            ApplyDrawerLayouts();

            // 2c. Burned Area drawer (only shown when the Firestarting Squirrels are in the game)
            _burnedTab = CreateButton(canvasGo.transform, "TabBurned", "Burned Area",
                new Vector2(0.181f, 0.882f), new Vector2(0.250f, 0.925f), Palette.FromHex("#6B2E1E"), () => ToggleDrawer(_burnedPanelRt)).gameObject;
            _burnedPanelRt = CreatePanel(canvasGo.transform, "BurnedDrawer",
                new Vector2(0.005f, 0.33f), new Vector2(0.235f, 0.877f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, Palette.UIPanelDark);
            CreateText(_burnedPanelRt, "BurnedHeader", "BURNED AREA  (cards burned by the Squirrels leave the game)", 13, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.93f), new Vector2(1f, 0.995f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            _burnedList = BuildScrollList(_burnedPanelRt, new Vector2(0.03f, 0.02f), new Vector2(0.97f, 0.92f));
            _burnedTab.SetActive(false);

            _leftPanelRt.gameObject.SetActive(false);
            _rightPanelRt.gameObject.SetActive(false);
            _burnedPanelRt.gameObject.SetActive(false);

            // 3. ACTIVITY FEED: what everyone is doing (always visible, small, bottom-left)
            var activity = CreatePanel(canvasGo.transform, "ActivityFeed",
                new Vector2(0.005f, 0.075f), new Vector2(0.255f, 0.32f), new Vector2(0f, 0f),
                Vector2.zero, Vector2.zero, Palette.UIScrim);
            _activityPanel = activity.gameObject;
            _activityText = CreateText(activity, "ActivityText", "<b>ACTIVITY</b>", 14, TextAnchor.LowerLeft,
                new Vector2(0.03f, 0.03f), new Vector2(0.97f, 0.97f), Vector2.zero, Vector2.zero, Palette.ParchmentMap);
            _activityText.verticalOverflow = VerticalWrapMode.Truncate;
            _activityToggle = CreateButton(activity, "BtnToggleActivity", "Hide", new Vector2(0.74f, 0.88f), new Vector2(0.99f, 0.99f),
                Palette.UIPanelMid, () => { _activityMinimized = !_activityMinimized; ApplyActivityLayout(); });
            _activityPanel.SetActive(false);

            // 4. BOTTOM STRIP: the viewing player's resources and relic hand (actions live in the Turn Guide)
            var bottomBar = CreatePanel(canvasGo.transform, "BottomBar",
                new Vector2(0f, 0f), new Vector2(0.79f, 0.068f), new Vector2(0.5f, 0f),
                Vector2.zero, Vector2.zero, Palette.UIPanelDark);
            _bottomBar = bottomBar.gameObject;

            _handAndResourcesText = CreateText(bottomBar, "HandAndResourcesText", "", 19, TextAnchor.MiddleLeft,
                new Vector2(0.008f, 0.05f), new Vector2(0.33f, 0.95f), Vector2.zero, Vector2.zero, Palette.ParchmentMap);
            BuildCardRows(canvasGo.transform);

            // 5. MODALS
            BuildLobbyCodexModal(canvasGo.transform);
            BuildStallModal(canvasGo.transform);
            BuildBattlePopupModal(canvasGo.transform);
            BuildBattleDecisionModal(canvasGo.transform);
            BuildDiceOverlay(canvasGo.transform);
            BuildTutorialPanel(canvasGo.transform);
            BuildTurnGuide(canvasGo.transform);
            BuildTurnTracker(canvasGo.transform);
            BuildInfoScreens(canvasGo.transform);
            BuildChoicePopup(canvasGo.transform);
            BuildPopups(canvasGo.transform);
            BuildPreGamePanel(canvasGo.transform);
            BuildMainMenu(canvasGo.transform);
        }

        /// <summary>Opens one left drawer (closing the other), or closes it if it was open.</summary>
        private void ToggleDrawer(RectTransform drawer)
        {
            bool open = !drawer.gameObject.activeSelf;
            _leftPanelRt.gameObject.SetActive(false);
            _rightPanelRt.gameObject.SetActive(false);
            if (_burnedPanelRt != null) _burnedPanelRt.gameObject.SetActive(false);
            drawer.gameObject.SetActive(open);
            _burnedShownKey = null;
            if (open) RefreshHUD();
        }

        private void ToggleModal(GameObject targetModal)
        {
            bool nextState = !targetModal.activeSelf;
            if (_lobbyCodexModal != null) _lobbyCodexModal.SetActive(false);
            if (_stallModal != null) _stallModal.SetActive(false);
            if (_battlePopupModal != null) _battlePopupModal.SetActive(false);
            targetModal.SetActive(nextState);
        }

        private void FocusCameraOnPlayer(int playerIndex)
        {
            if (_engine == null || playerIndex < 0 || playerIndex >= _engine.Players.Count) return;
            var tile = _engine.Board.Values.FirstOrDefault(t =>
                (t.Building != null && t.Building.OwnerPlayerIndex == playerIndex) ||
                t.Units.Any(u => u.OwnerPlayerIndex == playerIndex));
            if (tile != null)
            {
                _boardRenderer.SelectHex(tile.Coord);
                _boardRenderer.FocusCameraOnCoord(tile.Coord, 13f);
            }
        }

        private void BuildLobbyCodexModal(Transform canvasParent)
        {
            var modalRt = CreatePanel(canvasParent, "LobbyCodexModal",
                new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.90f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.08f, 0.10f, 0.14f, 0.98f));
            _lobbyCodexModal = modalRt.gameObject;

            CreateText(modalRt, "ModalTitle",
                "CRITTERS OF CALAMITY: CORE RULEBOOK (90-TILE BOARD)",
                16, TextAnchor.MiddleLeft, new Vector2(0.02f, 0.92f), new Vector2(0.55f, 0.99f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);

            CreateButton(modalRt, "BtnCloseModal", "Close [X]",
                new Vector2(0.92f, 0.925f), new Vector2(0.985f, 0.985f), Palette.FromHex("#7A2828"), () =>
                {
                    _lobbyCodexModal.SetActive(false);
                });

            // 8 Core Faction Picker Buttons on Left of Modal
            var allFactions = RulebookDatabase.GetAllFactions();
            for (int fIdx = 0; fIdx < allFactions.Count; fIdx++)
            {
                var fac = allFactions[fIdx];
                float step = 0.78f / allFactions.Count;
                float yMax = 0.80f - fIdx * step;
                float yMin = yMax - step * 0.9f;
                CreateButton(modalRt, $"BtnFac_{fac.Id}",
                    $"{fac.Name} (Difficulty {fac.DifficultyRatingOutOf10}/10)",
                    new Vector2(0.02f, yMin), new Vector2(0.40f, yMax), fac.UiColor * 0.78f, () =>
                    {
                        RefreshCodexModal(fac);
                    });
            }

            _codexDetailText = CreateText(modalRt, "CodexDetailText", "", 12, TextAnchor.UpperLeft,
                new Vector2(0.42f, 0.03f), new Vector2(0.98f, 0.82f), Vector2.zero, Vector2.zero, Palette.ParchmentMap);

            _lobbyCodexModal.SetActive(false);
        }

        private void BuildStallModal(Transform canvasParent)
        {
            var modalRt = CreatePanel(canvasParent, "CapybaraStallModal",
                new Vector2(0.22f, 0.26f), new Vector2(0.78f, 0.78f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.10f, 0.13f, 0.17f, 0.98f));
            _stallModal = modalRt.gameObject;

            CreateText(modalRt, "Header", "THE CAPYBARA CARAVAN: TRADED GOODS STALL",
                20, TextAnchor.MiddleLeft, new Vector2(0.03f, 0.87f), new Vector2(0.85f, 0.97f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);

            CreateButton(modalRt, "BtnClose", "Close [X]",
                new Vector2(0.87f, 0.88f), new Vector2(0.97f, 0.96f), Palette.FromHex("#7A2828"), () =>
                {
                    _stallModal.SetActive(false);
                });

            var stallGo = new GameObject("StallSection");
            stallGo.transform.SetParent(modalRt, false);
            var stallRt = stallGo.AddComponent<RectTransform>();
            stallRt.anchorMin = new Vector2(0.04f, 0.08f);
            stallRt.anchorMax = new Vector2(0.96f, 0.84f);
            stallRt.offsetMin = Vector2.zero;
            stallRt.offsetMax = Vector2.zero;
            var sLayout = stallGo.AddComponent<VerticalLayoutGroup>();
            sLayout.spacing = 10f;
            sLayout.childControlHeight = true;
            sLayout.childControlWidth = true;
            sLayout.childForceExpandHeight = true;
            sLayout.childForceExpandWidth = true;
            _stallButtonsRoot = stallGo.transform;

            _stallModal.SetActive(false);
        }

        private void RefreshStallModal()
        {
            if (_engine == null) return;
            foreach (Transform c in _stallButtonsRoot) Destroy(c.gameObject);

            for (int i = 0; i < _engine.TradedGoodsStall.Count; i++)
            {
                int slot = i;
                var tg = _engine.TradedGoodsStall[i];
                var sb = CreateLayoutButton(_stallButtonsRoot, $"Stall_{i}",
                    $"<b>Buy {tg.Title}</b>  (cost {tg.Cost})\n{tg.EffectText}\n<i>You and the Capybaras each gain 1 Authority, and 1 of your basic units visits a Wallow as a guest.</i>",
                    Palette.FromHex("#3A6B6C"), () =>
                    {
                        _mpManager.Submit(GameCommand.Make(GameCommandType.BuyTradedGood, slot));
                        RefreshStallModal();
                        RefreshHUD();
                    });
                SetFontSize(sb.GetComponentInChildren<Text>(), 19);
            }
        }

        private void BuildBattlePopupModal(Transform canvasParent)
        {
            // A battle result is a toast under the top bar: it never blocks the board and hides itself
            var modalRt = CreatePanel(canvasParent, "BattleResultToast",
                new Vector2(0.27f, 0.74f), new Vector2(0.73f, 0.925f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, Palette.UIBattle);
            _battlePopupModal = modalRt.gameObject;

            CreateText(modalRt, "Header", "BATTLE RESULT", 14, TextAnchor.MiddleLeft,
                new Vector2(0.03f, 0.80f), new Vector2(0.80f, 0.97f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            _battlePopupText = CreateText(modalRt, "Body", "", 13, TextAnchor.UpperLeft,
                new Vector2(0.03f, 0.05f), new Vector2(0.97f, 0.80f), Vector2.zero, Vector2.zero, Palette.ParchmentMap);
            CreateButton(modalRt, "BtnDismissBattle", "Close",
                new Vector2(0.84f, 0.78f), new Vector2(0.985f, 0.97f), Palette.FromHex("#2F7A3E"), () => _battlePopupModal.SetActive(false));

            _battlePopupModal.SetActive(false);
        }

        private GameObject _battleDecisionUse, _battleDecisionPass;
        private Transform _battleDecisionOptions;

        private void BuildBattleDecisionModal(Transform canvasParent)
        {
            var modalRt = CreatePanel(canvasParent, "BattleDecisionModal",
                new Vector2(0.30f, 0.34f), new Vector2(0.70f, 0.70f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.10f, 0.08f, 0.14f, 0.98f));
            _battleDecisionModal = modalRt.gameObject;

            _battleDecisionHeaderText = CreateText(modalRt, "Header", "", 16, TextAnchor.MiddleCenter,
                new Vector2(0.03f, 0.80f), new Vector2(0.97f, 0.97f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);

            _battleDecisionBodyText = CreateText(modalRt, "Body", "", 13, TextAnchor.MiddleLeft,
                new Vector2(0.05f, 0.26f), new Vector2(0.95f, 0.78f), Vector2.zero, Vector2.zero, Color.white);

            _battleDecisionUse = CreateButton(modalRt, "BtnUse", "Use It",
                new Vector2(0.12f, 0.05f), new Vector2(0.46f, 0.20f), Palette.FromHex("#2F7A3E"), () => AnswerBattleDecision(true)).gameObject;
            _battleDecisionPass = CreateButton(modalRt, "BtnPass", "Pass",
                new Vector2(0.54f, 0.05f), new Vector2(0.88f, 0.20f), Palette.FromHex("#7A2828"), () => AnswerBattleDecision(false)).gameObject;
            var optGo = new GameObject("Options");
            optGo.transform.SetParent(modalRt, false);
            var optRt = optGo.AddComponent<RectTransform>();
            optRt.anchorMin = new Vector2(0.04f, 0.04f);
            optRt.anchorMax = new Vector2(0.96f, 0.40f);
            optRt.offsetMin = optRt.offsetMax = Vector2.zero;
            var optGrid = optGo.AddComponent<GridLayoutGroup>();
            optGrid.cellSize = new Vector2(150f, 34f);
            optGrid.spacing = new Vector2(6f, 6f);
            optGrid.childAlignment = TextAnchor.MiddleCenter;
            _battleDecisionOptions = optGo.transform;

            _battleDecisionModal.SetActive(false);
        }

        private void ShowBattleDecisionModal(BattleDecision d)
        {
            if (d == null || _battleDecisionModal == null) return;
            if (InTutorial) return;   // the tutorial answers battle prompts itself
            if (_diceRolling) { _afterDice.Add(() => { if (_engine.PendingBattle != null && _engine.PendingBattle.CurrentDecision == d) ShowBattleDecisionModal(d); }); return; }
            if (_mpManager.IsOnline && d.PlayerIndex != _mpManager.LocalSeat) return; // only the player being asked sees the prompt
            var p = _engine.Players[d.PlayerIndex];
            bool pickOne = d.Options.Count > 0;
            _battleDecisionHeaderText.text = pickOne ? $"{p.DisplayName} ({p.Faction.Name}): {d.Title}" : $"{p.DisplayName} ({p.Faction.Name}): use {d.Title}?";
            var pr = _engine.PendingBattle != null ? _engine.PendingBattle.Report : null;
            string sides = "";
            if (pr != null && pr.AttackerPlayerIndex >= 0 && pr.DefenderPlayerIndex >= 0)
            {
                var pa = _engine.Players[pr.AttackerPlayerIndex];
                var pd = _engine.Players[pr.DefenderPlayerIndex];
                sides = $"<b>Attacker:</b> {pa.DisplayName} ({pa.Faction.Name})   <b>Defender:</b> {pd.DisplayName} ({pd.Faction.Name})\n";
            }
            _battleDecisionBodyText.text = sides + d.Prompt;
            _battleDecisionUse.SetActive(!pickOne);
            _battleDecisionPass.SetActive(!pickOne);
            var bodyRt = _battleDecisionBodyText.rectTransform;
            bodyRt.anchorMin = new Vector2(0.05f, pickOne ? 0.42f : 0.26f);
            foreach (Transform c in _battleDecisionOptions) Destroy(c.gameObject);
            for (int i = 0; i < d.Options.Count; i++)
            {
                int captured = i;
                var b = CreateLayoutButton(_battleDecisionOptions, $"Opt{i}", d.Options[i], Palette.FromHex("#7A4A28"), () =>
                {
                    _battleDecisionModal.SetActive(false);
                    _mpManager.Submit(GameCommand.BattleOption(captured));
                    RefreshHUD();
                });
                SetFontSize(b.GetComponentInChildren<Text>(), 14);
            }
            _battleDecisionModal.transform.SetAsLastSibling();
            _battleDecisionModal.SetActive(true);
        }

        private void AnswerBattleDecision(bool use)
        {
            // Hide first: answering can immediately raise the next decision, which re-opens this modal.
            _battleDecisionModal.SetActive(false);
            _mpManager.Submit(GameCommand.BattleDecision(use));
            RefreshHUD();
        }

        private void ShowBattleReportPopup(BattleReport r)
        {
            if (r == null || _battlePopupModal == null) return;
            if (_diceRolling) { _afterDice.Add(() => ShowBattleReportPopup(r)); return; }
            var atk = _engine.Players[r.AttackerPlayerIndex];
            var def = _engine.Players[r.DefenderPlayerIndex];

            var sb = new StringBuilder();
            sb.AppendLine($"<b>Attacker:</b> {atk.DisplayName} ({atk.Faction.Name})     <b>Defender:</b> {def.DisplayName} ({def.Faction.Name})");
            sb.AppendLine($"Battle at {r.TileCoord}.");
            sb.AppendLine($"Dice (3-sided): {r.AttackerDice1}{Bonus(r.AttackerDiceBonus)} vs {r.DefenderDice1}{Bonus(r.DefenderDiceBonus)}.   " +
                          $"Totals: <b>{r.AttackerTotal}</b> (Attack {r.AttackerUnitAttackSum}) vs <b>{r.DefenderTotal}</b> (Defense {r.DefenderUnitDefenseSum}).");
            if (r.IsTie) sb.AppendLine("<b>Tie:</b> each side takes 1 HP.");
            else sb.AppendLine($"<b>{_engine.Players[r.WinnerPlayerIndex].DisplayName} ({(r.WinnerPlayerIndex == r.AttackerPlayerIndex ? "attacker" : "defender")}) wins</b>: {r.WinnerDamageDealt} HP dealt, {r.MandatoryLoserDamageDealt} HP back from the loser.");
            sb.Append(r.DestroyedUnitNames.Count > 0 ? $"Removed: {string.Join(", ", r.DestroyedUnitNames)}." : "No units removed.");
            _battlePopupText.text = sb.ToString();
            _battlePopupModal.SetActive(true);
            _battlePopupModal.transform.SetAsLastSibling();   // stays up until a player presses Close
        }

        private static string Bonus(int b) => b > 0 ? $" (+{b})" : b < 0 ? $" ({b})" : "";

        private void RefreshCodexModal(FactionDef inspectFaction = null)
        {
            if (_codexDetailText == null) return;
            var allFactions = RulebookDatabase.GetAllFactions();
            if (inspectFaction == null)
                inspectFaction = _engine.Players.Count > 0 ? _engine.Players[_engine.CurrentTurnPlayerIndex].Faction : allFactions[0];

            var sb = new StringBuilder();
            if (_mpManager.IsOnline)
                sb.AppendLine($"<b>ONLINE ROOM:</b> join code <b>{_mpManager.ActiveJoinCode}</b>");
            sb.AppendLine("<b>PLAYERS IN THIS GAME:</b>");
            foreach (var pl in _engine.Players)
                sb.AppendLine($"   {pl.DisplayName}: <b>{pl.Faction.Name}</b> (Difficulty {pl.Faction.DifficultyRatingOutOf10}/10)");
            sb.AppendLine("------------------------------------------------------------------");
            sb.AppendLine($"<b>{inspectFaction.Name.ToUpperInvariant()}</b> — Difficulty {inspectFaction.DifficultyRatingOutOf10}/10 (Recommended for New Players)");
            sb.AppendLine(inspectFaction.ShortSummary);
            sb.AppendLine($"\n<b>Setup:</b> {inspectFaction.SetupInstructions}");
            sb.AppendLine($"<b>Buildings:</b> {inspectFaction.BuildingRules}");
            sb.AppendLine("\n<b>Species Traits:</b>");
            foreach (var tr in inspectFaction.SpeciesTraits)
                sb.AppendLine($" • {tr}");
            sb.AppendLine("\n<b>Units & Special Units (ATK/DEF/HP):</b>");
            foreach (var u in inspectFaction.Units)
                sb.AppendLine($" • <b>{u.Name}</b> ({u.BaseAttack}/{u.BaseDefense}/{u.BaseMaxHP}) [x{u.SupplyCount}]: {u.AbilitiesText}");
            if (inspectFaction.MaterialsManifest.Count > 0)
                sb.AppendLine($"\n<b>Rulebook Materials List:</b> {string.Join(" · ", inspectFaction.MaterialsManifest)}");

            _codexDetailText.text = sb.ToString();
        }

        public void RefreshHUD()
        {
            if (_engine == null || _engine.Players.Count == 0) return;

            RefreshPreGame();
            RefreshTurnGuide();
            RefreshWinPopup();
            RefreshSetupBanner();
            RefreshChoicePopup();
            RefreshGuideHighlights();
            RefreshCrusadePanel();
            RefreshBurnedDrawer();
            RefreshTurnTracker();
            MaybeShowGoalIntro();
            if (_infoModal != null && _infoModal.activeSelf && !_infoShowingRulebook) RefreshInfoModal();

            if (_activityPanel != null) _activityPanel.SetActive(!_engine.IsPreGame);
            if (_bottomBar != null) _bottomBar.SetActive(!_engine.IsPreGame);
            if (_handCardsRoot != null) _handCardsRoot.gameObject.SetActive(!_engine.IsPreGame);
            if (_craftedRowRoot != null) _craftedRowRoot.gameObject.SetActive(!_engine.IsPreGame);
            if (_engine.IsPreGame)
            {
                _topStatusText.text = $"<b>CRITTERS OF CALAMITY</b>\nSetting up: {(_engine.CurrentPhase == TurnPhase.PreGame_ReverseFactionSetup ? "Placing starting pieces" : PhaseName(_engine.CurrentPhase))}";
                for (int i = 0; i < 4; i++)
                {
                    bool exists = i < _engine.Players.Count;
                    _playerScoreBadges[i].transform.parent.gameObject.SetActive(exists);
                    if (!exists) continue;
                    var pp = _engine.Players[i];
                    _playerScoreBadges[i].text = $"<b>{pp.DisplayName}</b>\n{(pp.Faction != null ? pp.Faction.Name : "No faction yet")}";
                    _playerScoreBadges[i].color = Color.white;
                }
                return;
            }

            if (_stallButton != null) _stallButton.SetActive(_engine.Players.Any(p => p.Faction != null && p.Faction.Id == FactionId.CapybaraCaravan));

            var activePlayer = _engine.Players[_engine.CurrentTurnPlayerIndex];
            int viewSeat = Mathf.Clamp(_mpManager.ViewingSeat, 0, _engine.Players.Count - 1);
            var viewer = _engine.Players[viewSeat]; // whose hand and Resource Pile this screen shows

            // 1. Top Bar
            string moveHint = _awaitingMoveDestination ? $" | [CLICK DESTINATION HEX FROM {_moveOriginCoord}]" : "";
            if (_engine.IsBattlePending && _engine.PendingBattle.CurrentDecision != null)
                moveHint += $" | [BATTLE PAUSED: waiting on {_engine.Players[_engine.PendingBattle.CurrentDecision.PlayerIndex].DisplayName}]";
            if (_mpManager.IsOnline)
                moveHint += $" | You: {viewer.DisplayName} ({viewer.Faction.Name})" + (_mpManager.OutOfSync ? " | OUT OF SYNC" : "");
            _topStatusText.text = $"<b>ROUND {_engine.RoundNumber}, TURN {_engine.TurnNumber}: {activePlayer.DisplayName} ({activePlayer.Faction.Name})</b>\n" +
                                  $"{PhaseName(_engine.CurrentPhase)}" + (_engine.CurrentPhase == TurnPhase.MainPhase ? $" ({_engine.MainPhaseActionsRemaining}/3 actions left)" : "") + moveHint;

            for (int i = 0; i < 4; i++)
                _playerScoreBadges[i].transform.parent.gameObject.SetActive(i < _engine.Players.Count);
            for (int i = 0; i < _engine.Players.Count && i < 4; i++)
            {
                var p = _engine.Players[i];
                bool isTurn = (i == _engine.CurrentTurnPlayerIndex);
                string turnMark = isTurn ? "> " : "";
                // dark faction colors (Curly Tail's grey) are lifted so the name stays readable on the dark badge
                var fc = p.Faction.UiColor;
                if (Mathf.Max(fc.r, Mathf.Max(fc.g, fc.b)) < 0.45f) fc = Color.Lerp(fc, Color.white, 0.45f);   // only greys, so reds stay red
                string facColor = ColorUtility.ToHtmlStringRGB(fc);
                _playerScoreBadges[i].text = $"{turnMark}<b>{p.DisplayName}</b>  <color=#{facColor}>{p.Faction.Name}</color>\n" +
                                             $"<size=21><b>{p.Authority}</b>/30 Authority</size>   <size=15>Resources {p.ResourcePile.Count} · Hand {p.RelicHand.Count} · <color=#F2B83B>Crafted {CraftedCardCount(p)}</color></size>";
                _playerScoreBadges[i].color = isTurn ? Palette.AuthorityGold : Color.white;
            }

            // 2. Left Panel: Excavation Area (5 faceup Relic cards)
            foreach (Transform child in _excavationButtonsRoot)
                Destroy(child.gameObject);

            for (int i = 0; i < _engine.ExcavationArea.Count; i++)
            {
                int slotIdx = i;
                var card = _engine.ExcavationArea[i];
                var excBtn = CreateLayoutButton(_excavationButtonsRoot, $"ExcSlot_{i}",
                    $"<b>{card.Name}</b>  <color=#F2B83B>Craft: {card.Cost}</color>\n{card.EffectText}",
                    new Color(0.20f, 0.25f, 0.32f, 0.95f), () =>
                    {
                        _mpManager.Submit(GameCommand.Make(GameCommandType.Unearth, slotIdx));
                        RefreshHUD();
                    });
                var excLabel = excBtn.GetComponentInChildren<Text>();
                SetFontSize(excLabel, 18);
                excLabel.resizeTextMinSize = 13;
                excLabel.alignment = TextAnchor.UpperLeft;
                AttachCardHover(excBtn.gameObject, card);   // hovering shows the full card
            }

            // Selected Hex Inspector
            if (_boardRenderer.SelectedCoord.HasValue && _engine.Board.TryGetValue(_boardRenderer.SelectedCoord.Value, out var tile))
            {
                var sbHex = new StringBuilder();
                sbHex.AppendLine($"<b>SELECTED HEX {tile.Coord}</b> — Terrain: <b>{tile.EffectiveTerrain}</b>{(tile.IsBoardEdge ? " (Edge)" : "")}");
                if (tile.Overlay != FactionOverlayTileType.None)
                    sbHex.AppendLine($"Unique Faction Tile: <b>{tile.Overlay}</b>");
                if (tile.Building != null)
                    sbHex.AppendLine($"Building (1/1): <b>{tile.Building.Type}</b> ({_engine.Players[tile.Building.OwnerPlayerIndex].Faction.Name})");
                if (tile.Tokens.Count > 0)
                    sbHex.AppendLine($"Tokens ({tile.Tokens.Count}/2): {string.Join(", ", tile.Tokens.Select(t => t.Type.ToString()))}");
                sbHex.AppendLine($"Looted This Turn: {(tile.LootedThisTurn ? "Yes" : "No")}");
                sbHex.AppendLine($"<b>Units on Tile ({tile.Units.Count}/12 | Max 6 per faction, 4 factions):</b>");
                foreach (var u in tile.Units)
                {
                    var uOwner = _engine.Players[u.OwnerPlayerIndex];
                    string tags = (u.TrapLeafTurnsRemaining > 0 ? " [TRAP LEAF]" : "") + (u.IsGuest ? " <color=#68B5D6>[GUEST]</color>" : "");
                    sbHex.AppendLine($" • [{uOwner.Faction.Name}] <b>{u.Definition.Name}</b> ({u.EffectiveAttack}/{u.EffectiveDefense}/{u.CurrentHP}HP){tags}");
                }
                _selectedHexText.text = sbHex.ToString();
            }
            else
            {
                _selectedHexText.text = $"<b>90-TILE CONTINENT BOARD & DECKS</b>\n" +
                                        $"Board: 75 Forest (green) · 11 Stream (light blue) · 4 Ruin (gray)\n" +
                                        $"Relic Deck: {_engine.RelicDeck.Count}/40 (Discard: {_engine.RelicDiscardPile.Count})\n" +
                                        $"Resource Deck: {_engine.ResourceDeck.Count}/50 (Burned: {_engine.BurnedResources.Count})\n" +
                                        $"Forage Deck: {_engine.ForageDeck.Count} (discard {_engine.ForageDiscard.Count}) | Traded Goods: {_engine.TradedGoodsDeck.Count}/8\n\n" +
                                        "Camera: WASD/Arrows or Middle-Mouse Pan, Right-Click Orbit, Scroll Zoom, Space Reset.";
            }

            // 3. Right Panel: YOUR faction board (meters, traits, Table relics, supply) + Activity + Log
            var sbFac = new StringBuilder();
            sbFac.AppendLine($"<size=20><b><color=#F2B83B>{(_mpManager.IsOnline ? "YOUR FACTION" : viewer.DisplayName.ToUpperInvariant())}: {viewer.Faction.Name.ToUpperInvariant()}</color></b></size>");
            sbFac.AppendLine();
            sbFac.AppendLine($"<b><color=#9BE07A>OBJECTIVE:</color></b> be the first to reach <b>30 Authority</b>. You have <b>{viewer.Authority}</b>, so you need <b>{Mathf.Max(0, 30 - viewer.Authority)}</b> more.");
            var guide = FactionGuides.For(viewer.Faction.Id);
            if (guide != null) sbFac.AppendLine($"<b>How {viewer.Faction.Name} gets there:</b> {guide.Plan}");
            sbFac.AppendLine("<i>(Rulebook & Factions has the full turn-by-turn guide for your faction.)</i>");
            sbFac.AppendLine();
            sbFac.AppendLine("<b><color=#F2B83B>METERS AND COUNTERS</color></b>");
            // one meter per line instead of a run of " | " separated values
            sbFac.AppendLine(GetFactionMeterSummary(viewer).Replace(" | ", "\n"));
            if (viewer.TableRelics.Count > 0)
            {
                sbFac.AppendLine();
                sbFac.AppendLine("<b>Table relics (facedown):</b>");
                foreach (var r in viewer.TableRelics) sbFac.AppendLine($"   •  {r.Name}");
            }
            sbFac.AppendLine();
            sbFac.AppendLine("<b>Supply:</b>");
            foreach (var line in SupplySummary(viewer).Replace("\r", "").Split('\n'))
                if (line.Trim().Length > 0) sbFac.AppendLine($"   •  {line}");
            _factionBoardText.text = sbFac.ToString();

            var recentLogs = _engine.GameLog.Skip(Mathf.Max(0, _engine.GameLog.Count - 10));
            _gameLogText.text = "<b>TABLETOP EVENT & BATTLE LOG:</b>\n" + string.Join("\n", recentLogs);

            // 4. Bottom Bar: Active Player's Resource Pile & Relic Hand
            int wCount = viewer.ResourcePile.Count(r => r == ResourceType.Wood);
            int sCount = viewer.ResourcePile.Count(r => r == ResourceType.Stone);
            int gCount = viewer.ResourcePile.Count(r => r == ResourceType.Gold);
            int cCount = viewer.ResourcePile.Count(r => r == ResourceType.Charcoal);
            _handAndResourcesText.text =
                $"<b>{(_mpManager.IsOnline ? "Your resources" : viewer.DisplayName + "'s resources")}:</b>  " +
                $"<color=#{ColorUtility.ToHtmlStringRGB(Palette.WoodPlank)}>Wood</color> <b>{wCount}</b>   " +
                $"<color=#{ColorUtility.ToHtmlStringRGB(Palette.RuinStoneLight)}>Stone</color> <b>{sCount}</b>   " +
                $"<color=#{ColorUtility.ToHtmlStringRGB(Palette.AuthorityGold)}>Gold</color> <b>{gCount}</b>" +
                (cCount > 0 || viewer.Faction.Id == FactionId.FirestartingSquirrels ? $"   <color=#{ColorUtility.ToHtmlStringRGB(Palette.FireTile)}>Charcoal</color> <b>{cCount}</b>" : "") +
                (viewer.PurchasedTradedGoods.Count > 0 ? $"\n<size=15>Traded Goods: {string.Join(", ", viewer.PurchasedTradedGoods.Select(g => g.Title))}</size>" : "");

            RefreshCardRows(viewer);
        }

        /// <summary>The Firestarting Squirrels' Acorn Firestarter, shown as a crafted card.</summary>
        private static readonly RelicCardDef AcornFirestarterCard = new RelicCardDef
        {
            Id = "acorn_firestarter", Name = "Acorn Firestarter", Cost = new ResourceCost(wood: 1, charcoal: 1),
            DisassembleGain = new ResourceCost(),
            EffectText = "Crafted card (Firestarting Squirrels). Once per Main phase, discard it to place a Fire Tile on a forest tile with a Squirrel."
        };

        /// <summary>A compact hand card: name, cost and effect. (Assemble and Disassemble are in the Turn Guide.)</summary>
        private void CreateRelicHandCardWidget(Transform parent, RelicCardDef card, int handIdx, bool crafted = false)
        {
            var cardBox = new GameObject($"RelicCard_{handIdx}");
            cardBox.transform.SetParent(parent, false);
            cardBox.AddComponent<RectTransform>();
            cardBox.AddComponent<LayoutElement>().preferredWidth = 230f;
            var bg = cardBox.AddComponent<Image>();
            bg.color = crafted ? new Color(0.16f, 0.30f, 0.18f, 0.97f) : Palette.UICard;
            string tag = crafted ? "<color=#9BE07A><b>CRAFTED</b></color>  " : "";
            var t = CreateText(cardBox.transform, "Text", $"{tag}<b>{card.Name}</b>  <size=14>({card.Cost})</size>\n<size=14>{card.EffectText}</size>",
                14, TextAnchor.UpperLeft, Vector2.zero, Vector2.one, new Vector2(6f, 3f), new Vector2(-6f, -3f), Palette.ParchmentMap);
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextMinSize = 9;   // long effects shrink to fit the small card; hover shows the full card
            t.raycastTarget = false;

            // Hovering a card pops up the full card above the hand
            var trigger = cardBox.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => ShowCardPreview(card, cardBox.GetComponent<RectTransform>(), crafted));
            trigger.triggers.Add(enter);
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => HideCardPreview());
            trigger.triggers.Add(exit);
        }

        /// <summary>Hovering this UI element pops up the full relic card (name, cost, effect, disassemble).</summary>
        private void AttachCardHover(GameObject go, RelicCardDef card)
        {
            var trig = go.GetComponent<EventTrigger>() ?? go.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => ShowCardPreview(card, go.GetComponent<RectTransform>()));
            trig.triggers.Add(enter);
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => HideCardPreview());
            trig.triggers.Add(exit);
        }

        private GameObject _cardPreview;
        private Text _cardPreviewText;

        /// <summary>Hovering this control shows a text card (a Mutation, a rule) in the card preview box.</summary>
        private void AttachTextHover(GameObject go, string text)
        {
            var trig = go.GetComponent<EventTrigger>() ?? go.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => ShowPreviewText(text, go.GetComponent<RectTransform>()));
            trig.triggers.Add(enter);
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => HideCardPreview());
            trig.triggers.Add(exit);
        }

        private GameObject _cardArtPreview;
        private RawImage _cardArtPreviewImg;
        private Text _cardArtPreviewTag;
        private const float ArtPreviewH = 540f;

        private void ShowCardPreview(RelicCardDef card, RectTransform anchor, bool crafted = false)
        {
            var tex = RelicArt.Get(card.Id);
            if (tex != null) { ShowCardArtPreview(tex, anchor, crafted); return; }
            var sb = new StringBuilder();
            sb.AppendLine($"<size=20><b>{card.Name}</b></size>" + (crafted ? "   <color=#9BE07A>CRAFTED (on your Table)</color>" : ""));
            sb.AppendLine($"<color=#{ColorUtility.ToHtmlStringRGB(Palette.AuthorityGold)}>Cost: {card.Cost}</color>");
            sb.AppendLine();
            sb.AppendLine(card.EffectText);
            sb.AppendLine();
            if (card.Id != "acorn_firestarter")
                sb.Append(card.DisassembleChoiceWoodOrStone ? "<b>Disassemble:</b> gain 1 Wood or 1 Stone (your choice)" : $"<b>Disassemble:</b> gain {card.DisassembleGain}");
            ShowPreviewText(sb.ToString(), anchor);
        }

        /// <summary>The illustrated card shown big above the hovered card (or beside it when there is no room above).</summary>
        private void ShowCardArtPreview(Texture2D tex, RectTransform anchor, bool crafted)
        {
            if (_cardPreview != null) _cardPreview.SetActive(false);
            if (_cardArtPreview == null)
            {
                float w = ArtPreviewH * RelicArt.Aspect;
                var rt = CreatePanel(_canvas.transform, "CardArtPreview", Vector2.zero, Vector2.zero, new Vector2(0.5f, 0f),
                    Vector2.zero, new Vector2(w, ArtPreviewH), new Color(0f, 0f, 0f, 0f));
                _cardArtPreview = rt.gameObject;
                _cardArtPreview.GetComponent<Image>().raycastTarget = false;
                var go = new GameObject("Art", typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(rt, false);
                var art = go.GetComponent<RectTransform>();
                art.anchorMin = Vector2.zero; art.anchorMax = Vector2.one; art.offsetMin = Vector2.zero; art.offsetMax = Vector2.zero;
                _cardArtPreviewImg = go.GetComponent<RawImage>();
                _cardArtPreviewImg.raycastTarget = false;
                var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.7f); sh.effectDistance = new Vector2(6f, -6f);
                var tag = CreatePanel(rt, "Tag", new Vector2(0.18f, 1f), new Vector2(0.82f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(0f, 30f), new Color(0.12f, 0.30f, 0.12f, 0.95f));
                tag.GetComponent<Image>().raycastTarget = false;
                _cardArtPreviewTag = CreateText(tag, "T", "<b>CRAFTED (on your Table)</b>", 15, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.75f, 1f, 0.6f));
                _cardArtPreviewTag.raycastTarget = false;
            }
            _cardArtPreviewImg.texture = tex;
            _cardArtPreviewTag.transform.parent.gameObject.SetActive(crafted);

            var prt = (RectTransform)_cardArtPreview.transform;
            var canvasRt = (RectTransform)_canvas.transform;
            var corners = new Vector3[4];
            anchor.GetWorldCorners(corners);
            Vector2 bl = canvasRt.InverseTransformPoint(corners[0]);
            Vector2 tr = canvasRt.InverseTransformPoint(corners[2]);
            float halfW = canvasRt.rect.width * 0.5f, halfH = canvasRt.rect.height * 0.5f;
            float pw = ArtPreviewH * RelicArt.Aspect;
            float x, y;
            if (tr.y + 10f + ArtPreviewH + 40f <= halfH)
            {
                // room above the card: centered over it
                x = (bl.x + tr.x) * 0.5f;
                y = tr.y + 10f;
            }
            else
            {
                // no room above (a card in a side panel): beside it, on whichever side has more space
                x = bl.x > 0f ? bl.x - 12f - pw * 0.5f : tr.x + 12f + pw * 0.5f;
                y = Mathf.Clamp((bl.y + tr.y) * 0.5f - ArtPreviewH * 0.5f, -halfH + 10f, halfH - ArtPreviewH - 40f);
            }
            x = Mathf.Clamp(x, -halfW + pw * 0.5f + 10f, halfW - pw * 0.5f - 10f);
            prt.anchoredPosition = new Vector2(x + halfW, y + halfH);
            _cardArtPreview.SetActive(true);
            _cardArtPreview.transform.SetAsLastSibling();
        }

        private void ShowPreviewText(string text, RectTransform anchor)
        {
            if (_cardArtPreview != null) _cardArtPreview.SetActive(false);
            if (_cardPreview == null)
            {
                var rt = CreatePanel(_canvas.transform, "CardPreview", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0f),
                    Vector2.zero, new Vector2(340f, 250f), Palette.UICard);
                _cardPreview = rt.gameObject;
                var outline = _cardPreview.AddComponent<Outline>();
                outline.effectColor = Palette.AuthorityGold;
                outline.effectDistance = new Vector2(2f, -2f);
                _cardPreviewText = CreateText(rt, "Text", "", 15, TextAnchor.UpperLeft, Vector2.zero, Vector2.one,
                    new Vector2(14f, 12f), new Vector2(-14f, -12f), Palette.ParchmentMap);
                _cardPreviewText.raycastTarget = false;
                _cardPreview.GetComponent<Image>().raycastTarget = false;
            }
            _cardPreviewText.text = text;

            // place it just above the hovered card, kept on screen
            var prt = (RectTransform)_cardPreview.transform;
            var canvasRt = (RectTransform)_canvas.transform;
            var corners = new Vector3[4];
            anchor.GetWorldCorners(corners);
            Vector2 topMid = canvasRt.InverseTransformPoint((corners[1] + corners[2]) * 0.5f);
            float halfW = canvasRt.rect.width * 0.5f;
            float x = Mathf.Clamp(topMid.x, -halfW + 180f, halfW - 180f) + halfW;
            float y = topMid.y + canvasRt.rect.height * 0.5f + 10f;
            prt.anchoredPosition = new Vector2(x, y);
            _cardPreview.SetActive(true);
            _cardPreview.transform.SetAsLastSibling();
        }

        private void HideCardPreview()
        {
            if (_cardPreview != null) _cardPreview.SetActive(false);
            if (_cardArtPreview != null) _cardArtPreview.SetActive(false);
        }

        /// <summary>Crafted cards a player keeps on their Table (facedown relics, plus the Squirrels' Acorn Firestarters).</summary>
        private static int CraftedCardCount(PlayerState p) =>
            p.TableRelics.Count + (p.Faction != null && p.Faction.Id == FactionId.FirestartingSquirrels ? p.SquirrelsCraftedFirestarters : 0);

        private string GetFactionMeterSummary(PlayerState p)
        {
            switch (p.Faction.Id)
            {
                case FactionId.CurlyTail:
                    return $"<b>Meters:</b> Thirst for Glory Lv.{p.CurlyTailThirstForGlory}/4 | Hunger Lv.{p.CurlyTailHunger}/4 | Momentum Lv.{p.CurlyTailMomentum}/4";
                case FactionId.HordeOfTheMillions:
                    return $"<b>Forage Deck:</b> {_engine.ForageDeck.Count} cards left, {_engine.ForageDiscard.Count} in the discard pile";
                case FactionId.PlatypusPapacy:
                    return $"<b>Faith Meter:</b> {p.PlatypusFaith}/5 | <b>Platy-Pope Level:</b> {p.PlatyPopeLevel}/5 | Crusade Turns: {p.CrusadeTurnsRemaining}";
                case FactionId.TroubleMakingTanukis:
                    return $"<b>Fallen Leaves Stack:</b> {p.FallenLeavesStack.Count}/13 tiles remaining";
                case FactionId.Necromouser:
                    return $"<b>Cauldron Dead Units:</b> {p.NecromouserCauldronDeadCount} | Special Summons: {p.NecromouserSpecialSummonsUsed}/4 | Awakened: {p.NecromouserAwakened}";
                case FactionId.FirestartingSquirrels:
                    return $"<b>Crafted Acorn Firestarters:</b> {p.SquirrelsCraftedFirestarters} | Burned Area: {_engine.BurnedResources.Count}";
                case FactionId.CapybaraCaravan:
                    return $"<b>Traded Goods Stall:</b> {_engine.TradedGoodsStall.Count}/3 cards faceup";
                case FactionId.BriaredFlower:
                    return $"<b>Thorn Meter:</b> {p.BriaredFlowerThorns}/6 Thorns ({(p.BriaredFlowerThorns == 0 ? "FRENZIED BLOOM ACTIVE!" : "Thorned Body")})";
                case FactionId.GoatCabal:
                {
                    var demons = string.Join(" | ", CrittersGameEngine.DemonIds.Select(id =>
                    {
                        string name = p.Faction.Units.First(u => u.Id == id).Name;
                        int st = _engine.DemonState(p, id);
                        string state = st == CrittersGameEngine.DemonBound ? "<color=#D2462F>BOUND</color>"
                                     : st == CrittersGameEngine.DemonUnbound ? "unbound (rebind: Purged only)"
                                     : st == CrittersGameEngine.DemonRemoved ? "removed" : "unsummoned";
                        return $"{name}: {state}";
                    }));
                    return $"<b>Purgatory:</b> {p.GoatPurged} Purged | <b>Grimoire:</b> {p.Grimoire.Count} left, {p.GrimoireDiscard.Count} milled" +
                           (string.IsNullOrEmpty(p.LastGrimoireText) ? "" : $"\n<b>Last milled:</b> {p.LastGrimoireText}") +
                           $"\n<b>Demons:</b> {demons}";
                }
                case FactionId.CarnivorousQueen:
                {
                    var q = _engine.QueenUnit(p);
                    int next = p.QueenStage < 4 ? CrittersGameEngine.QueenEvolveAt[p.QueenStage + 1] : 0;
                    string muts = p.QueenMutations.Count == 0 ? "none yet"
                        : string.Join(", ", p.Faction.Equipment.Where(e => p.QueenMutations.Contains(e.Id)).Select(e => e.Name));
                    return $"<b>Stage {p.QueenStage}:</b> {CrittersGameEngine.QueenStageNames[p.QueenStage]}" +
                           (q == null ? " (off the board: Darwinism brings her back)" : $" ({_engine.DisplayAttack(q)}/{_engine.DisplayDefense(q)}/{q.CurrentHP} of {q.MaxHP} HP)") +
                           $"\n<b>Voracity:</b> {p.QueenVoracity}/{CrittersGameEngine.QueenVoracityMax} | <b>Feeding:</b> {p.QueenFeeding}/{CrittersGameEngine.QueenFeedingMax}" +
                           (p.QueenStage < 4 ? $" (evolve at {next})" : " (fully evolved)") +
                           $"\n<b>Mutations:</b> {muts}";
                }
                case FactionId.GlacierKingdom:
                {
                    int glaciers = _engine.Board.Values.Count(t => t.Overlay == FactionOverlayTileType.Glacier && t.OverlayOwnerPlayerIndex == p.PlayerIndex);
                    int walls = _engine.IcebergWalls.Count(w => w.OwnerPlayerIndex == p.PlayerIndex);
                    return $"<b>Glacier Tiles:</b> {glaciers}/12 | <b>Iceberg Walls:</b> {walls}/16" +
                           "\n<b>Cold Shoulder:</b> 1 Authority each time your effects move another faction's units off a tile.";
                }
                default:
                    return $"<b>Difficulty:</b> {p.Faction.DifficultyRatingOutOf10}/10";
            }
        }

        // =====================================================================
        // uGUI FACTORY HELPERS
        // =====================================================================

        private RectTransform _excavationRt;
        private Button _hexToggle, _logToggle;
        private bool _hexMinimized = true, _logMinimized;   // the selected-tile box starts minimized
        private bool _activityMinimized;
        private Button _activityToggle;

        /// <summary>The Activity feed shrinks to a small bar when minimized.</summary>
        private void ApplyActivityLayout()
        {
            if (_activityPanel == null || _activityText == null || _activityToggle == null) return;
            var pr = (RectTransform)_activityPanel.transform;
            pr.anchorMax = new Vector2(0.255f, _activityMinimized ? 0.11f : 0.32f);
            _activityText.gameObject.SetActive(!_activityMinimized);
            var tr = (RectTransform)_activityToggle.transform;
            tr.anchorMin = _activityMinimized ? new Vector2(0.03f, 0.08f) : new Vector2(0.74f, 0.88f);
            tr.anchorMax = _activityMinimized ? new Vector2(0.97f, 0.92f) : new Vector2(0.99f, 0.99f);
            _activityToggle.GetComponentInChildren<Text>().text = _activityMinimized ? "Show activity" : "Hide";
        }

        /// <summary>Lays out the two drawers for the minimized or shown log and selected-tile boxes.</summary>
        private void ApplyDrawerLayouts()
        {
            if (_selectedHexText != null && _excavationRt != null && _hexToggle != null)
            {
                _selectedHexText.gameObject.SetActive(!_hexMinimized);
                _excavationRt.anchorMin = new Vector2(0.02f, _hexMinimized ? 0.06f : 0.27f);
                var hr = (RectTransform)_hexToggle.transform;
                hr.anchorMin = new Vector2(0.62f, _hexMinimized ? 0.008f : 0.215f);
                hr.anchorMax = new Vector2(0.98f, _hexMinimized ? 0.052f : 0.26f);
                _hexToggle.GetComponentInChildren<Text>().text = _hexMinimized ? "Show selected tile" : "Hide tile";
            }
            if (_gameLogText != null && _factionBoardText != null && _logToggle != null)
            {
                _gameLogText.gameObject.SetActive(!_logMinimized);
                var view = (RectTransform)_factionBoardText.transform.parent;
                view.anchorMin = new Vector2(0.03f, _logMinimized ? 0.06f : 0.40f);
                var lr = (RectTransform)_logToggle.transform;
                lr.anchorMin = new Vector2(0.55f, _logMinimized ? 0.008f : 0.345f);
                lr.anchorMax = new Vector2(0.97f, _logMinimized ? 0.052f : 0.385f);
                _logToggle.GetComponentInChildren<Text>().text = _logMinimized ? "Show battle log" : "Hide log";
            }
        }

        /// <summary>A text block inside its own scroll area: it keeps its font size and scrolls when there's more text.</summary>
        private Text CreateScrollingText(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, int size, Color color)
        {
            var viewGo = new GameObject(name + "View");
            viewGo.transform.SetParent(parent, false);
            var viewRt = viewGo.AddComponent<RectTransform>();
            viewRt.anchorMin = anchorMin; viewRt.anchorMax = anchorMax;
            viewRt.offsetMin = Vector2.zero; viewRt.offsetMax = Vector2.zero;
            viewGo.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.12f);
            viewGo.AddComponent<RectMask2D>();
            var scroll = viewGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 25f;

            var bodyGo = new GameObject(name + "Text");
            bodyGo.transform.SetParent(viewGo.transform, false);
            var bodyRt = bodyGo.AddComponent<RectTransform>();
            bodyRt.anchorMin = new Vector2(0f, 1f); bodyRt.anchorMax = new Vector2(1f, 1f);
            bodyRt.pivot = new Vector2(0.5f, 1f);
            bodyRt.offsetMin = new Vector2(8f, 0f); bodyRt.offsetMax = new Vector2(-8f, 0f);
            var t = bodyGo.AddComponent<Text>();
            t.font = _uiFont;
            t.fontSize = size + FontBump;
            t.resizeTextForBestFit = false;
            t.lineSpacing = 1.15f;
            t.color = color;
            t.supportRichText = true;
            t.alignment = TextAnchor.UpperLeft;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            bodyGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = bodyRt;
            scroll.viewport = viewRt;
            return t;
        }

        private RectTransform CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            var img = go.AddComponent<Image>();
            img.color = color;
            return rt;
        }

        private Text CreateText(Transform parent, string name, string content, int fontSize, TextAnchor align, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            var txt = go.AddComponent<Text>();
            txt.font = _uiFont;
            txt.text = content;
            // Text runs a couple of points larger than its box was designed for; if it doesn't fit, it shrinks back.
            txt.fontSize = fontSize + FontBump;
            txt.resizeTextForBestFit = true;
            txt.resizeTextMaxSize = fontSize + FontBump;
            txt.resizeTextMinSize = Mathf.Max(8, fontSize - 2);
            txt.alignment = align;
            txt.color = color;
            txt.supportRichText = true;
            return txt;
        }

        private const int FontBump = 3;

        /// <summary>Sets a text's size (plus the same bump CreateText gives) and keeps its shrink-to-fit range in step.</summary>
        private static void SetFontSize(Text t, int size)
        {
            if (t == null) return;
            t.fontSize = size + FontBump;
            t.resizeTextMaxSize = size + FontBump;
            t.resizeTextMinSize = Mathf.Max(8, size - 2);
        }

        private Button CreateButton(Transform parent, string name, string label, Vector2 anchorMin, Vector2 anchorMax, Color bgColor, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var img = go.AddComponent<Image>();
            img.color = bgColor;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            var txt = CreateText(go.transform, "Label", label, 13, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(3f, 2f), new Vector2(-3f, -2f), Color.white);
            txt.raycastTarget = false;
            return btn;
        }

        private Button CreateLayoutButton(Transform parent, string name, string label, Color bgColor, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();

            var img = go.AddComponent<Image>();
            img.color = bgColor;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            var txt = CreateText(go.transform, "Label", label, 13, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(6f, 2f), new Vector2(-6f, -2f), Color.white);
            txt.raycastTarget = false;
            return btn;
        }
    }
}
