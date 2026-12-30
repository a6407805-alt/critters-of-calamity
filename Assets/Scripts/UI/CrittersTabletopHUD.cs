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

        /// <summary>The Burned Area drawer: burned resources by kind, and every burned relic card (hover for its text).</summary>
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
            Line($"<b>Resources burned: {_engine.BurnedResources.Count}</b>");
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
                var bt = b.GetComponentInChildren<Text>();
                SetFontSize(bt, 14);
                if (bt != null) { bt.resizeTextForBestFit = true; bt.resizeTextMinSize = 10; bt.resizeTextMaxSize = 14; }   // never cut off the HP
                AttachCardHover(b.gameObject, card);
            }
        }
        private RectTransform _rightPanelRt;
        private Text _selectedHexText;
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
            _uiFont = RuinTheme.Body;   // Libre Baskerville, matching the relic cards (falls back to the built-in font)
            if (_uiFont == null)
                _uiFont = Font.CreateDynamicFontFromOSFont("Arial", 14);

            EnsureEventSystem();
            BuildCanvasHierarchy();
            StartToolkitUI();

            _engine = new CrittersGameEngine(); // empty until a match starts
            _boardRenderer.OnHexClicked += HandleHexClicked;
            _boardRenderer.OnPieceClicked += HandlePieceClicked;
            _boardRenderer.OnTableObjectClicked += HandleTableObjectClicked;
            _mpManager.OnSessionUpdated += HandleSessionUpdated;
            _mpManager.OnMatchStarted += HandleMatchStarted;
            _mpManager.OnEngineReplaced += () => { _awaitingMoveDestination = false; BindToEngine(_mpManager.Engine, keepCamera: true); };
            _mpManager.OnCommandApplied += HandleCommandApplied;
            _mpManager.OnLocalNotice += ShowLocalNotice;
            _mpManager.OnReturnedToMenu += HandleReturnedToMenu;

            ShowMainMenu();
        }

        /// <summary>Every computer builds the same match from the same seed; this hooks the HUD and board up to it.</summary>
        private void HandleMatchStarted(MatchStartInfo info)
        {
            ResetActivity();
            _guideMinimized = false;
            _activityMin = true;   // the Activity panel starts minimized; "Show" opens it
            if (_activityPanelRt != null) ApplyRightColumnLayout();
            BindToEngine(_mpManager.Engine);
            // Coming back mid-game: if a battle is waiting on this player, the "decision needed" event already fired, so ask again
            var waiting = _mpManager.Engine.PendingBattle?.CurrentDecision;
            if (waiting != null && _mpManager.Engine.Players.Count > 0) ShowBattleDecisionModal(waiting);
            HideMainMenu();
            if (_infoModal != null) _infoModal.SetActive(false);   // the menu's Rulebook reopens as Factions in the game
            if (_tutorialPanel != null) _tutorialPanel.SetActive(false);
            if (_mpManager.IsTutorial) StartTutorialUI();
        }

        private void BindToEngine(CrittersGameEngine engine, bool keepCamera = false)
        {
            if (_engine != null)
            {
                _engine.OnStateChanged -= RefreshHUD;
                _engine.OnBattleResolved -= ShowBattleReportPopup;
                _engine.OnBattleDecisionRequired -= ShowBattleDecisionModal;
                _engine.OnAnnouncement -= OnEngineAnnouncement;
                _engine.OnGrimoireRead -= OnEngineGrimoireRead;
                _engine.OnPrivateNotice -= OnEnginePrivateNotice;
                _engine.OnDiceRolled -= StartDiceTumble;
                _engine.OnEffectRoll -= QueueEffectRoll;
            }
            _engine = engine;
            _engine.OnStateChanged += RefreshHUD;
            _engine.OnBattleResolved += ShowBattleReportPopup;
            _engine.OnBattleDecisionRequired += ShowBattleDecisionModal;
            _engine.OnAnnouncement += OnEngineAnnouncement;
            _engine.OnGrimoireRead += OnEngineGrimoireRead;
            _engine.OnPrivateNotice += OnEnginePrivateNotice;
            GameAudio.IsLocalSeat = seat => _mpManager == null || !_mpManager.OneSeat || seat == _mpManager.MySeat;
            _engine.OnDiceRolled += StartDiceTumble;
            _engine.OnEffectRoll += QueueEffectRoll;
            _announcements.Clear();
            _afterDice.Clear();
            _diceRolling = false;

            _awaitingMoveDestination = false;
            // hidden things (a facedown leaf's kind) show only to their owner: online, the local seat; at one screen, the player whose turn it is
            _boardRenderer.HoldRemovals = () => _diceRolling;   // units knocked out fall once the dice are off the screen
            _boardRenderer.ViewerSeesHiddenOf = seat => seat >= 0 && (_mpManager.OneSeat ? seat == _mpManager.MySeat : _engine != null && _engine.CurrentTurnPlayerIndex == seat);
            _boardRenderer.BindEngine(_engine, keepCamera);
            if (!keepCamera) _boardRenderer.ResetCameraToOverview();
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
            if (_objectivePanel != null) _objectivePanel.gameObject.SetActive(false);
            if (_activityPanel != null) _activityPanel.SetActive(false);
            if (_endTurnButton != null) _endTurnButton.gameObject.SetActive(false);
            if (_toastText != null) _toastText.gameObject.SetActive(false);
            foreach (var go in new[] { _crusadePanel, _winModal, _setupBanner, _guideRoot, _infoModal, _pieceModal, _confirmPopup,
                                       _stallModal, _preGameRoot, _bottomBar, _tooltipRoot })
                if (go != null) go.SetActive(false);
            CloseSpecialWindow();   // the Ledger, Gizzard and other building windows
            _shownLogTotal = -1;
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
                ShowToast(message);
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
            bool mine = !_mpManager.OneSeat || cmd.Seat == _mpManager.MySeat;
            if (!ok && mine && !string.IsNullOrEmpty(_engine.LastRejectReason))
            {
                // the rules said exactly why (it's already in the log as "Not allowed: ...")
                ShowToast(Sentence(_engine.LastRejectReason));
            }
            else if (!ok && mine)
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
                ShowToast(why);
            }
            RecordActivity(cmd, ok);
            if (ok && mine && cmd.Type == GameCommandType.Loot && !string.IsNullOrEmpty(_engine.LastLootResult))
                ShowToast(_engine.LastLootResult);
            // All At Once: a tile clicked for the Draw phase loot
            if (ok && mine && _engine.AllAtOnce && cmd.Type == GameCommandType.ResolveChoice && !string.IsNullOrEmpty(_engine.LastLootResult))
            {
                ShowToast(_engine.LastLootResult);
                _engine.LastLootResult = null;
            }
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
            CreateButton(topBar, "BtnRulebook", "Factions",
                new Vector2(0.865f, 0.15f), new Vector2(0.945f, 0.85f), Palette.UIButtonWarm, () => ToggleInfoModal());
            CreateButton(topBar, "BtnSettings", "Settings",
                new Vector2(0.948f, 0.15f), new Vector2(0.997f, 0.85f), Palette.UIPanelMid, () => OpenSettings());

            // 2. RIGHT COLUMN: your Objective (top) and the Activity panel (the log and the selected tile), with the red
            //    End Turn button in the bottom-right corner. The Turn Guide owns the left column.
            BuildRightColumn(canvasGo.transform);

            // 3. BOTTOM STRIP: the viewing player's resources; the hand (crafted cards included) stands above it
            var bottomBar = CreatePanel(canvasGo.transform, "BottomBar",
                new Vector2(0.21f, 0f), new Vector2(0.79f, 0.062f), new Vector2(0.5f, 0f),
                Vector2.zero, Vector2.zero, Palette.UIPanelDark);
            _bottomBar = bottomBar.gameObject;

            _handAndResourcesText = CreateText(bottomBar, "HandAndResourcesText", "", 18, TextAnchor.MiddleLeft,
                new Vector2(0.015f, 0.05f), new Vector2(0.99f, 0.95f), Vector2.zero, Vector2.zero, Palette.ParchmentMap);
            BuildCardRows(canvasGo.transform);
            BuildToast(canvasGo.transform);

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
            if (drawer == null) return;
            bool open = !drawer.gameObject.activeSelf;
            if (_leftPanelRt != null) _leftPanelRt.gameObject.SetActive(false);
            if (_rightPanelRt != null) _rightPanelRt.gameObject.SetActive(false);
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
                new Vector2(0.92f, 0.925f), new Vector2(0.985f, 0.985f), RuinTheme.Ember, () =>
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
                new Vector2(0.87f, 0.88f), new Vector2(0.97f, 0.96f), RuinTheme.Ember, () =>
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
                    $"<b>Buy {tg.Title}</b>  (cost {tg.Cost})\n{tg.EffectText}\n<i>The Capybaras gain 1 Authority, and 1 of your basic units visits a Wallow as a guest.</i>",
                    Palette.FromHex("#3A6B6C"), () =>
                    {
                        _mpManager.Submit(GameCommand.Make(GameCommandType.BuyTradedGood, slot));
                        RefreshStallModal();
                        RefreshHUD();
                    });
                SetFontSize(sb.GetComponentInChildren<Text>(), 19);
                // the card's river art on the left; hovering the button shows the full card
                var art = RelicArt.Get(tg.Id);
                if (art != null)
                {
                    var thumb = new GameObject("Art", typeof(RectTransform), typeof(RawImage));
                    thumb.transform.SetParent(sb.transform, false);
                    var trt = thumb.GetComponent<RectTransform>();
                    trt.anchorMin = new Vector2(0f, 0f); trt.anchorMax = new Vector2(0f, 1f); trt.pivot = new Vector2(0f, 0.5f);
                    trt.offsetMin = new Vector2(6f, 6f); trt.offsetMax = new Vector2(6f, -6f);
                    thumb.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
                    thumb.GetComponent<AspectRatioFitter>().aspectRatio = 750f / 1050f;
                    var ri = thumb.GetComponent<RawImage>(); ri.texture = art; ri.raycastTarget = false;
                    var lrt = sb.GetComponentInChildren<Text>().rectTransform;
                    lrt.offsetMin = new Vector2(110f, lrt.offsetMin.y);
                    var card = TradedGoodAsCrafted(tg);
                    var trig = sb.gameObject.AddComponent<EventTrigger>();
                    var en = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                    en.callback.AddListener(_ => ShowCardPreview(card, sb.GetComponent<RectTransform>()));
                    trig.triggers.Add(en);
                    var ex = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
                    ex.callback.AddListener(_ => HideCardPreview());
                    trig.triggers.Add(ex);
                }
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
                new Vector2(0.84f, 0.78f), new Vector2(0.985f, 0.97f), Palette.FromHex("#2F7A3E"), () => { _battlePopupModal.SetActive(false); RefreshChoicePopup(); });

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
                new Vector2(0.54f, 0.05f), new Vector2(0.88f, 0.20f), RuinTheme.Ember, () => AnswerBattleDecision(false)).gameObject;
            var optGo = new GameObject("Options");
            optGo.transform.SetParent(modalRt, false);
            var optRt = optGo.AddComponent<RectTransform>();
            optRt.anchorMin = new Vector2(0.04f, 0.04f);
            optRt.anchorMax = new Vector2(0.96f, 0.40f);
            optRt.offsetMin = optRt.offsetMax = Vector2.zero;
            var optGrid = optGo.AddComponent<GridLayoutGroup>();
            optGrid.cellSize = new Vector2(230f, 38f);   // wide enough for "Serpentine Sovereign (3/3 HP)"
            optGrid.spacing = new Vector2(6f, 6f);
            optGrid.childAlignment = TextAnchor.MiddleCenter;
            _battleDecisionOptions = optGo.transform;

            _battleDecisionModal.SetActive(false);
        }

        private object _introBattle;

        private System.Collections.IEnumerator BattleIntro(BattleDecision d)
        {
            var pb = _engine.PendingBattle;
            yield return null;
            float waited = 0f;
            while (_boardRenderer.UnitsWalking && waited < 4f) { waited += Time.unscaledDeltaTime; yield return null; }
            if (pb != null && pb.Attacker != null && pb.Attacker.Faction.Id == FactionId.Cockatrice && pb.Tile != null)
            {
                float dur = _boardRenderer.PreBattleClash(pb.Tile.Coord, pb.Attacker.PlayerIndex, pb.Defender.PlayerIndex);
                for (float t = 0f; t < dur; t += Time.unscaledDeltaTime) yield return null;
            }
            if (_engine.PendingBattle == pb && pb != null && pb.CurrentDecision == d) ShowBattleDecisionModal(d);
        }

        private void ShowBattleDecisionModal(BattleDecision d)
        {
            if (d == null || _battleDecisionModal == null) return;
            if (InTutorial) return;   // the tutorial answers battle prompts itself
            if (ToolkitOn && d.Codes.Count > 0) { _battleDecisionModal.SetActive(false); return; }   // All At Once lane battles have their own screen
            if (_diceRolling) { _afterDice.Add(() => { if (_engine.PendingBattle != null && _engine.PendingBattle.CurrentDecision == d) ShowBattleDecisionModal(d); }); return; }
            // a battle's first prompt waits for the move that led to it (Oh Shiny!'s charge, a lure, a pull) and, when the
            // Cockatrice is attacking, a short clash on the tile, so the popup comes after the animation
            if (d.Kind == BattleDecisionKind.RollDice && _engine.PendingBattle != null && _introBattle != _engine.PendingBattle && _boardRenderer != null && BoardAnim.Enabled)
            {
                _introBattle = _engine.PendingBattle;
                StartCoroutine(BattleIntro(d));
                return;
            }
            if (_mpManager.OneSeat && d.PlayerIndex != _mpManager.MySeat) return; // only the player being asked sees the prompt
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
                var bt = b.GetComponentInChildren<Text>();
                SetFontSize(bt, 14);
                if (bt != null) { bt.resizeTextForBestFit = true; bt.resizeTextMinSize = 10; bt.resizeTextMaxSize = 14; }   // never cut off the HP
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

        private System.Collections.IEnumerator AfterRemovals(System.Action then)
        {
            float waited = 0f;
            while (BoardRemovalsPlaying && waited < 4f) { waited += Time.unscaledDeltaTime; yield return null; }
            then();
        }

        private void ShowBattleReportPopup(BattleReport r)
        {
            if (r == null || _battlePopupModal == null) return;
            if (ToolkitOn) return;   // the toolkit's combat result popup shows it
            if (_diceRolling) { _afterDice.Add(() => ShowBattleReportPopup(r)); return; }
            if (BoardRemovalsPlaying) { StartCoroutine(AfterRemovals(() => ShowBattleReportPopup(r))); return; }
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
            // back at the menu or lobby after a game: the old game's panels (Objective, log, popups) must not come back
            if (_mpManager != null && !_mpManager.InMatch) return;

            RefreshPreGame();
            RefreshTurnGuide();
            RefreshWinPopup();
            RefreshSetupBanner();
            RefreshChoicePopup();
            RefreshGuideHighlights();
            RefreshCrusadePanel();
            RefreshBurnedDrawer();
            RefreshTurnTracker();
            RefreshRightColumn();
            MaybeShowGoalIntro();
            if (_infoModal != null && _infoModal.activeSelf && !_infoShowingRulebook) RefreshInfoModal();

            if (_bottomBar != null) _bottomBar.SetActive(!_engine.IsPreGame);
            if (_handCardsRoot != null) _handCardsRoot.gameObject.SetActive(!_engine.IsPreGame);
            // (crafted cards now stand in the hand)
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
            if (_mpManager.OneSeat)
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
                var fc = p.Faction.AccentColor;
                fc = Color.Lerp(fc, RuinTheme.Parchment, 0.45f);   // lifted toward parchment so every faction color reads on the walnut bar
                string facColor = ColorUtility.ToHtmlStringRGB(fc);
                _playerScoreBadges[i].text = $"{turnMark}<b>{p.DisplayName}</b>  <color=#{facColor}>{p.Faction.Name}</color>\n" +
                                             $"<size=21><b>{p.Authority}</b>/30 Authority</size>   <size=15>Resources {p.ResourcePile.Count} · Hand {p.RelicHand.Count} · <color=#F2B83B>Crafted {CraftedCardCount(p)}</color></size>";
                _playerScoreBadges[i].color = isTurn ? Palette.AuthorityGold : Color.white;
            }

            // Selected tile (shown above the log in the Activity panel)
            if (_boardRenderer.SelectedCoord.HasValue && _engine.Board.TryGetValue(_boardRenderer.SelectedCoord.Value, out var tile))
            {
                var sbHex = new StringBuilder();
                string terrain = tile.EffectiveTerrain.ToString() + (tile.IsBoardEdge ? ", on the coast" : "");
                sbHex.AppendLine($"<b>{terrain}</b>" + (tile.LootedThisTurn ? "  (already looted this turn)" : ""));
                if (tile.Overlay != FactionOverlayTileType.None)
                    sbHex.AppendLine($"Faction tile: <b>{tile.Overlay}</b>");
                if (tile.Building != null)
                    sbHex.AppendLine($"Building: <b>{tile.Building.Type}</b> ({_engine.Players[tile.Building.OwnerPlayerIndex].DisplayName}, {_engine.Players[tile.Building.OwnerPlayerIndex].Faction.Name})");
                if (tile.Tokens.Count > 0)
                    sbHex.AppendLine($"Tokens: {string.Join(", ", tile.Tokens.Select(t => t.Type.ToString()))}");
                if (tile.Units.Count == 0) sbHex.AppendLine("No units.");
                foreach (var grp in tile.Units.GroupBy(u => u.OwnerPlayerIndex))
                {
                    var owner = _engine.Players[grp.Key];
                    sbHex.AppendLine($"<b>{owner.DisplayName}</b>: " + string.Join(", ", grp.GroupBy(u => u.Definition.Name).Select(g => (g.Count() > 1 ? $"{g.Count()} " : "") + g.Key)));
                }
                _selectedHexText.text = sbHex.ToString().TrimEnd();
            }
            else _selectedHexText.text = "";


            // 4. Bottom Bar: Active Player's Resource Pile & Relic Hand
            int wCount = viewer.ResourcePile.Count(r => r == ResourceType.Wood);
            int sCount = viewer.ResourcePile.Count(r => r == ResourceType.Stone);
            int gCount = viewer.ResourcePile.Count(r => r == ResourceType.Gold);
            int cCount = viewer.ResourcePile.Count(r => r == ResourceType.Charcoal);
            int rotCount = viewer.ResourcePile.Count(r => r == ResourceType.Rotten);
            _handAndResourcesText.text =
                $"<b>{(_mpManager.OneSeat ? "Your resources" : viewer.DisplayName + "'s resources")}:</b>  " +
                $"<color=#{ColorUtility.ToHtmlStringRGB(Palette.WoodPlank)}>Wood</color> <b>{wCount}</b>   " +
                $"<color=#{ColorUtility.ToHtmlStringRGB(Palette.RuinStoneLight)}>Stone</color> <b>{sCount}</b>   " +
                $"<color=#{ColorUtility.ToHtmlStringRGB(Palette.AuthorityGold)}>Gold</color> <b>{gCount}</b>" +
                (cCount > 0 || viewer.Faction.Id == FactionId.FirestartingSquirrels ? $"   <color=#{ColorUtility.ToHtmlStringRGB(Palette.FireTile)}>Charcoal</color> <b>{cCount}</b>" : "") +
                (rotCount > 0 ? $"   <color=#8CAA3C>Rotten</color> <b>{rotCount}</b>" : "") +
                (viewer.Faction.Id == FactionId.GoatCabal ? "" : $"   <color=#C8B89A>({viewer.ResourcePile.Count} of {CrittersGameEngine.ResourceCap(viewer)})</color>") +
                $"      <color=#C8B89A>Relic cards {CrittersGameEngine.RelicCardsHeld(viewer)} of {CrittersGameEngine.RelicHandLimit} (crafted ones count)</color>";

            RefreshCardRows(viewer);
        }

        /// <summary>The Firestarting Squirrels' Acorn Firestarter, shown as a crafted card.</summary>
        private static readonly RelicCardDef AcornFirestarterCard = new RelicCardDef
        {
            Id = "acorn_firestarter", Name = "Acorn Firestarter", Cost = new ResourceCost(wood: 1, charcoal: 1),
            DisassembleGain = new ResourceCost(),
            EffectText = "Crafted card (Firestarting Squirrels). Once per Main phase, discard it to place a Fire Tile on a tile with a Squirrel or the Pyromaniac: a forest tile, or any tile with an Oil Token."
        };

        /// <summary>A Traded Good bought from the Capybara Trader, shown in the buyer's hand as a crafted card.</summary>
        internal static RelicCardDef TradedGoodAsCrafted(FactionSubDeckCardDef g) => new RelicCardDef
        {
            Id = g.Id, Name = g.Title, Cost = g.Cost, DisassembleGain = new ResourceCost(),
            EffectText = "Crafted Traded Good (bought from the Capybara Trader). " + g.EffectText
        };

        /// <summary>Every crafted card a player holds: Table relics, Acorn Firestarters and bought Traded Goods.</summary>
        internal static List<RelicCardDef> CraftedCardsOf(PlayerState p)
        {
            var l = p.TableRelics.ToList();
            for (int f = 0; f < p.SquirrelsCraftedFirestarters; f++) l.Add(AcornFirestarterCard);
            foreach (var g in p.PurchasedTradedGoods) l.Add(TradedGoodAsCrafted(g));
            return l;
        }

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
        static List<RelicCardDef> _allRelicDefs;
        static List<FactionSubDeckCardDef> _allTradedGoods;

        /// <summary>Any menu option that names a card (a relic card, a Traded Good, a piece of equipment or a Mutation)
        /// shows that card when hovered, wherever the option comes from. Returns true if it found one.</summary>
        internal bool AttachLabelHover(GameObject go, string label)
        {
            if (go == null || string.IsNullOrEmpty(label)) return false;
            if (_allRelicDefs == null) _allRelicDefs = RulebookDatabase.GetAllRelicCardDefs();
            if (_allTradedGoods == null) _allTradedGoods = RulebookDatabase.BuildCapybaraTradedGoodsDeck8().GroupBy(g => g.Id).Select(g => g.First()).ToList();
            var relic = _allRelicDefs.Where(r => label.IndexOf(r.Name, System.StringComparison.OrdinalIgnoreCase) >= 0)
                                     .OrderByDescending(r => r.Name.Length).FirstOrDefault();
            if (relic != null) { AttachCardHover(go, relic); return true; }
            var good = _allTradedGoods.Where(g => label.IndexOf(TradedGoodShortName(g), System.StringComparison.OrdinalIgnoreCase) >= 0)
                                      .OrderByDescending(g => g.Title.Length).FirstOrDefault();
            if (good != null)
            {
                AttachTextHover(go, $"<size=20><b>{good.Title}</b></size>  <color=#F2B83B>Traded Good</color>\n<color=#F2B83B>Cost:</color> {good.Cost}\n\n{good.EffectText}");
                return true;
            }
            if (_engine != null)
                foreach (var pl in _engine.Players)
                {
                    if (pl.Faction == null) continue;
                    var eq = pl.Faction.Equipment.Where(e => label.IndexOf(e.Name, System.StringComparison.OrdinalIgnoreCase) >= 0)
                                                 .OrderByDescending(e => e.Name.Length).FirstOrDefault();
                    if (eq != null)
                    {
                        AttachTextHover(go, $"<size=20><b>{eq.Name}</b></size>  <color=#F2B83B>{pl.Faction.Name}</color>\n\n{eq.EffectText}");
                        return true;
                    }
                }
            return false;
        }

        static string TradedGoodShortName(FactionSubDeckCardDef g)
        {
            // "Equipment - Clay Edict" is offered as "Clay Edict"
            int dash = g.Title.LastIndexOf(" - ", System.StringComparison.Ordinal);
            return dash >= 0 ? g.Title.Substring(dash + 3) : g.Title;
        }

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
            if (tex != null)
            {
                ShowCardArtPreview(tex, anchor, crafted);
                // Rapidfire prices relics higher than the printed card: say so on the tag above the art
                if (!crafted && _engine != null && _engine.AllAtOnce && card.Id != "acorn_firestarter" && _cardArtPreviewTag != null)
                {
                    _cardArtPreviewTag.text = $"<b>Rapidfire cost: {_engine.RelicListCost(card)}</b>";
                    _cardArtPreviewTag.transform.parent.gameObject.SetActive(true);
                }
                else if (_cardArtPreviewTag != null) _cardArtPreviewTag.text = "<b>CRAFTED (on your Table)</b>";
                return;
            }
            var sb = new StringBuilder();
            sb.AppendLine($"<size=20><b>{card.Name}</b></size>" + (crafted ? "   <color=#9BE07A>CRAFTED (on your Table)</color>" : ""));
            sb.AppendLine($"<color=#{ColorUtility.ToHtmlStringRGB(Palette.AuthorityGold)}>Cost: {(_engine != null && _engine.AllAtOnce && card.Id != "acorn_firestarter" ? _engine.RelicListCost(card) + " (Rapidfire)" : card.Cost.ToString())}</color>");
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

            // place it just above the hovered card, kept on screen, as tall as its text needs (nothing cut off)
            var prt = (RectTransform)_cardPreview.transform;
            var canvasRt = (RectTransform)_canvas.transform;
            prt.sizeDelta = new Vector2(340f, Mathf.Max(120f, _cardPreviewText.preferredHeight + 28f));
            var corners = new Vector3[4];
            anchor.GetWorldCorners(corners);
            Vector2 topMid = canvasRt.InverseTransformPoint((corners[1] + corners[2]) * 0.5f);
            float halfW = canvasRt.rect.width * 0.5f;
            float x = Mathf.Clamp(topMid.x, -halfW + 180f, halfW - 180f) + halfW;
            float y = topMid.y + canvasRt.rect.height * 0.5f + 10f;
            y = Mathf.Min(y, canvasRt.rect.height - prt.sizeDelta.y - 8f);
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
                    return $"<b>Cauldron Dead Units:</b> {p.NecromouserCauldronDeadCount} | Special units summoned: {p.NecromouserSpecialSummonsUsed} (no limit) | Awakened: {p.NecromouserAwakened}";
                case FactionId.FirestartingSquirrels:
                    return $"<b>Crafted Acorn Firestarters:</b> {p.SquirrelsCraftedFirestarters} | Burned Area: {_engine.BurnedResources.Count}";
                case FactionId.CapybaraCaravan:
                    return $"<b>Traded Goods Stall:</b> {_engine.TradedGoodsStall.Count}/3 cards faceup";
                case FactionId.BriaredFlower:
                {
                    var briars = _engine.BriarsOf(p);
                    if (briars.Count == 0) return "<b>Thorns:</b> the Blooming Briar isn't on the board.";
                    return string.Join("\n", briars.Select((b, i) => $"<b>{(briars.Count > 1 ? $"Briar {i + 1}" : "Thorn Meter")}:</b> {b.Thorns}/6 Thorns ({(b.Thorns == 0 ? "FRENZIED BLOOM ACTIVE!" : "Thorned Body")})"));
                }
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
                    return $"<b>Purgatory:</b> {p.GoatPurged} Purged | <b>Grimoire:</b> {p.Grimoire.Count} left, {p.GrimoireDiscard.Count} read" +
                           (string.IsNullOrEmpty(p.LastGrimoireText) ? "" : $"\n<b>Last read:</b> {p.LastGrimoireText}") +
                           $"\n<b>Demons:</b> {demons}";
                }
                case FactionId.CarnivorousQueen:
                {
                    var q = _engine.QueenUnit(p);
                    int next = p.QueenStage < CrittersGameEngine.QueenTopStage ? CrittersGameEngine.QueenEvolveAt[p.QueenStage + 1] : 0;
                    string muts = p.QueenMutations.Count == 0 ? "none yet"
                        : string.Join(", ", p.Faction.Equipment.Where(e => p.QueenMutations.Contains(e.Id)).Select(e => e.Name));
                    return $"<b>Stage {p.QueenStage}:</b> {CrittersGameEngine.QueenStageNames[p.QueenStage]}" +
                           (q == null ? " (off the board: Darwinism brings her back)" : $" ({_engine.DisplayAttack(q)}/{_engine.DisplayDefense(q)}/{q.CurrentHP} of {q.MaxHP} HP)") +
                           $"\n<b>Voracity:</b> {p.QueenVoracity}/{CrittersGameEngine.QueenVoracityMax} | <b>Feeding:</b> {p.QueenFeeding}/{CrittersGameEngine.QueenFeedingMax}" +
                           (p.QueenStage < CrittersGameEngine.QueenTopStage ? $" (evolve at {next})" : " (fully evolved)") +
                           $"\n<b>Mutations:</b> {muts}";
                }
                case FactionId.Cockatrice:
                {
                    var bird = _engine.CockatriceUnit(p);
                    string giz = p.Gizzard.Count == 0 ? "empty" : string.Join(", ", p.Gizzard.Select(x => CrittersGameEngine.GemName((GemType)x)));
                    int held = _engine.Shinies.Count(x => x.HolderId != null), lying = _engine.Shinies.Count(x => x.HolderId == null);
                    return $"<b>Cockatrice:</b> " + (bird == null ? "off the board (lay an Egg, then hatch it)" : $"{_engine.DisplayAttack(bird)}/{_engine.DisplayDefense(bird)}/{bird.CurrentHP} of {bird.MaxHP} HP") +
                           $"\n<b>Gizzard ({p.Gizzard.Count}/4):</b> {giz}" +
                           $"\n<b>Shinies:</b> {held} held by units, {lying} Shiny Token(s) on the board";
                }
                case FactionId.ShrewdNegotiators:
                {
                    var mole = _engine.MoleOf(p.PlayerIndex); var shrew = _engine.ShrewOf(p.PlayerIndex);
                    string duo = mole != null && mole == shrew ? "together (the duo)" : $"Mole {(mole != null ? "on the board" : "gone")}, Shrew {(shrew != null ? "on the board" : "gone")}";
                    int hiredOut = _engine.AllUnits.Count(u => u.HiredFromSeat == p.PlayerIndex);
                    int tunnels = _engine.Board.Values.Sum(t => t.Tokens.Count(k => k.Type == TokenType.Tunnel && k.OwnerPlayerIndex == p.PlayerIndex));
                    int forHire = CrittersGameEngine.MercIds.Sum(id => _engine.MercsForHire(p, id));
                    string stall = _engine.Stall.Count == 0 ? "empty" : string.Join(", ", _engine.Stall.Select(x => $"{x.Def.Name} ({CrittersGameEngine.StallPrice(x)})"));
                    return $"<b>Mole and Shrew:</b> {duo} | <b>Mercenaries for hire:</b> {forHire} | <b>Hired out:</b> {hiredOut}" +
                           $"\n<b>Stall ({_engine.Stall.Count}/{CrittersGameEngine.StallSize}):</b> {stall}" +
                           $"\n<b>Tunnels:</b> {tunnels}/8 | <b>Weak Points:</b> {_engine.WeakPointsOut}/4";
                }
                case FactionId.ToadstoolApothecaries:
                {
                    var toad = _engine.AllUnits.FirstOrDefault(u => u.OwnerPlayerIndex == p.PlayerIndex && u.Definition.Id == "toad_alchemist");
                    int gardens = _engine.Board.Values.Count(t => t.Building != null && t.Building.Type == BuildingType.Garden && t.Building.OwnerPlayerIndex == p.PlayerIndex);
                    int poisoned = _engine.AllUnits.Count(u => u.Poison > 0);
                    string pots = p.Potions.Count == 0 ? "none" : string.Join(", ", p.Potions.GroupBy(x => x).Select(g => $"{CrittersGameEngine.PotionName(g.Key)} x{g.Count()}"));
                    return $"<b>Foraging Bag:</b> {p.ForagingBag} mushroom(s) | <b>Gardens:</b> {gardens}/3 | <b>Toad Herbalist:</b> " +
                           (toad == null ? "not summoned (1 Wood and 1 Gold)" : $"{_engine.DisplayAttack(toad)}/{_engine.DisplayDefense(toad)}/{toad.CurrentHP} of {toad.MaxHP} HP") +
                           $"\n<b>Potions:</b> {pots}" +
                           $"\n<b>Seeds and Mushrooms:</b> {_engine.SeedTokensOut}/8 | <b>Rotten cards out:</b> {_engine.RottenRelicsOut} relics, {_engine.RottenResourcesOut} resources | <b>Poisoned units:</b> {poisoned}";
                }
                case FactionId.Kaiser:
                {
                    var forts = _engine.Board.Values.Where(t => t.Building != null && t.Building.Type == BuildingType.Fortress && t.Building.OwnerPlayerIndex == p.PlayerIndex).ToList();
                    string tiers = forts.Count == 0 ? "none on the board" : string.Join(", ", forts.Select(t => $"tier {t.Building.Tier} at {t.Coord}"));
                    return $"<b>Fortresses ({forts.Count}/4):</b> {tiers}" +
                           $"\n<b>Upgrades earned:</b> tier 1 x{p.KaiserCreditsTier1}, tier 2 x{p.KaiserCreditsTier2} | <b>Tier 2 progress:</b> {p.KaiserProgressTier2}/2" +
                           $"\n<b>Veterans:</b> {_engine.Board.Values.Sum(t => t.Units.Count(u => u.OwnerPlayerIndex == p.PlayerIndex && u.Veteran))} | <b>Martial Law:</b> {(p.KaiserMartialLawCooldown == 0 ? "ready" : "resting")}";
                }
                case FactionId.GlacierKingdom:
                {
                    int glaciersLeft = _engine.GlacierTilesLeft(p);
                    int walls = _engine.IcebergWalls.Count(w => w.OwnerPlayerIndex == p.PlayerIndex);
                    return $"<b>Glacier Tiles in supply:</b> {glaciersLeft}/{CrittersGameEngine.GlacierTileSupply} | <b>Iceberg Walls on the board:</b> {walls}/{CrittersGameEngine.IcebergWallSupply}" +
                           "\n<b>Cold Shoulder:</b> 1 Authority each time your effects move another faction's units or tokens off a tile.";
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
        }

        /// <summary>A slim scroll bar along the right edge of a scroll area. It only shows when there is more to scroll to,
        /// and its handle shows how much is above and below; it can be dragged.</summary>
        internal static void AttachScrollbar(ScrollRect scroll, RectTransform viewRt, bool lightBackground = false)
        {
            var barGo = new GameObject("ScrollIndicator");
            barGo.transform.SetParent(viewRt, false);
            var barRt = barGo.AddComponent<RectTransform>();
            barRt.anchorMin = new Vector2(1f, 0f); barRt.anchorMax = new Vector2(1f, 1f);
            barRt.pivot = new Vector2(1f, 0.5f);
            barRt.sizeDelta = new Vector2(7f, -6f);
            barRt.anchoredPosition = new Vector2(-2f, 0f);
            var track = barGo.AddComponent<Image>();
            track.color = lightBackground ? new Color(0.25f, 0.18f, 0.10f, 0.18f) : new Color(1f, 1f, 1f, 0.10f);
            var areaGo = new GameObject("Sliding Area");
            areaGo.transform.SetParent(barGo.transform, false);
            var areaRt = areaGo.AddComponent<RectTransform>();
            areaRt.anchorMin = Vector2.zero; areaRt.anchorMax = Vector2.one; areaRt.offsetMin = Vector2.zero; areaRt.offsetMax = Vector2.zero;
            var handleGo = new GameObject("Handle");
            handleGo.transform.SetParent(areaGo.transform, false);
            var handleRt = handleGo.AddComponent<RectTransform>();
            handleRt.offsetMin = Vector2.zero; handleRt.offsetMax = Vector2.zero;
            var handle = handleGo.AddComponent<Image>();
            handle.color = lightBackground ? new Color(0.45f, 0.30f, 0.12f, 0.85f) : new Color(0.95f, 0.78f, 0.36f, 0.90f);
            var sb = barGo.AddComponent<Scrollbar>();
            sb.handleRect = handleRt;
            sb.targetGraphic = handle;
            sb.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = sb;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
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
            AttachScrollbar(scroll, viewRt);
            return t;
        }

        /// <summary>A scrolling column of text blocks. One legacy Text can't draw more than about 16,000 characters, so long text
        /// (the patch notes, the rulebook) is split into blocks stacked in a vertical layout.</summary>
        private void CreateScrollingTextBlocks(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, int size, Color color, IList<string> blocks)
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

            var contentGo = new GameObject(name + "Content");
            contentGo.transform.SetParent(viewGo.transform, false);
            var contentRt = contentGo.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f); contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.offsetMin = new Vector2(8f, 0f); contentRt.offsetMax = new Vector2(-8f, 0f);
            var vl = contentGo.AddComponent<VerticalLayoutGroup>();
            vl.childControlHeight = true; vl.childControlWidth = true; vl.childForceExpandHeight = false; vl.childForceExpandWidth = true; vl.spacing = 2f;
            contentGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            for (int i = 0; i < blocks.Count; i++)
            {
                var bGo = new GameObject($"{name}Block{i}");
                bGo.transform.SetParent(contentGo.transform, false);
                bGo.AddComponent<RectTransform>();
                var t = bGo.AddComponent<Text>();
                t.font = _uiFont;
                t.fontSize = size + FontBump;
                t.lineSpacing = 1.15f;
                t.color = color;
                t.supportRichText = true;
                t.alignment = TextAnchor.UpperLeft;
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                t.raycastTarget = false;
                t.text = blocks[i];
            }
            scroll.content = contentRt;
            scroll.viewport = viewRt;
            AttachScrollbar(scroll, viewRt);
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
            RuinTheme.StylePanel(img, color);
            if (RuinWindows.Contains(name) || (parent != null && (parent.name == "CardModal" || parent.name == "GoalIntro") && (name == "Card" || name == "Window")))
                RuinTheme.MakeWindow(rt, moss: !NoMossWindows.Contains(name), draggable: true);
            else if (MenuWindows.Contains(name))
                RuinTheme.MakeWindow(rt, moss: true, draggable: false);   // the menu's big panels: framed, but they stay put
            else if (FramedBars.Contains(name))
                RuinTheme.MakeWindow(rt, moss: false, draggable: false);  // the top and bottom bars: carved band like an inventory bar
            return rt;
        }

        /// <summary>Popups and windows that get the ruin frame and can be dragged around.</summary>
        private static readonly HashSet<string> RuinWindows = new HashSet<string>
        {
            "ChoicePopup", "InfoModal", "PieceDetails", "AnnouncementPopup", "ConfirmPopup", "SettingsWindow", "WinnerPopup",
            "LobbyCodexModal", "CapybaraStallModal", "BattleResultToast", "BattleDecisionModal", "CrusadePanel", "PlayersInGame",
            "BurnedWindow", "DiscardWindow", "TutorialPanel", "PreGamePanel"
        };
        private static readonly HashSet<string> MenuWindows = new HashSet<string> { "TitleView", "MenuView", "LobbyView" };
        private static readonly HashSet<string> FramedBars = new HashSet<string> { "TopBar", "BottomBar" };
        /// <summary>Smaller windows keep the frame but skip the moss.</summary>
        private static readonly HashSet<string> NoMossWindows = new HashSet<string>
        {
            "ConfirmPopup", "BattleResultToast", "CrusadePanel", "PlayersInGame"
        };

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
            txt.resizeTextMinSize = Mathf.Max(12, fontSize);   // shrink-to-fit never goes below the size the box was designed for (or 12)
            txt.alignment = align;
            txt.color = color;
            txt.supportRichText = true;
            // Short gold titles are inscriptions: carved Cinzel capitals, like the cards' title bands
            if (fontSize >= 14 && IsInscription(content, color)) txt.font = RuinTheme.Heading;   // Cinzel only when it's big enough to read
            return txt;
        }

        private const int FontBump = 3;

        private static bool IsInscription(string content, Color color)
        {
            if (string.IsNullOrEmpty(content) || content.Length > 40 || content.Contains("\n")) return false;
            bool gold = Mathf.Abs(color.r - Palette.AuthorityGold.r) < 0.08f && Mathf.Abs(color.g - Palette.AuthorityGold.g) < 0.08f && Mathf.Abs(color.b - Palette.AuthorityGold.b) < 0.12f;
            bool bronze = Mathf.Abs(color.r - RuinTheme.Bronze.r) < 0.05f && Mathf.Abs(color.g - RuinTheme.Bronze.g) < 0.05f;
            return gold || bronze;
        }

        /// <summary>Sets a text's size (plus the same bump CreateText gives) and keeps its shrink-to-fit range in step.</summary>
        private static void SetFontSize(Text t, int size)
        {
            if (t == null) return;
            t.fontSize = size + FontBump;
            t.resizeTextMaxSize = size + FontBump;
            t.resizeTextMinSize = Mathf.Max(12, size);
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
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            RuinTheme.StyleButton(btn, img, bgColor);
            btn.onClick.AddListener(onClick);

            var txt = CreateText(go.transform, "Label", label, 13, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(5f, 2f), new Vector2(-5f, -2f), RuinTheme.Parchment);
            txt.font = RuinTheme.Bold;
            txt.raycastTarget = false;
            return btn;
        }

        private Button CreateLayoutButton(Transform parent, string name, string label, Color bgColor, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();

            var img = go.AddComponent<Image>();
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            RuinTheme.StyleButton(btn, img, bgColor);
            btn.onClick.AddListener(onClick);

            var txt = CreateText(go.transform, "Label", label, 13, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(8f, 2f), new Vector2(-8f, -2f), RuinTheme.Parchment);
            txt.raycastTarget = false;
            return btn;
        }
    }
}
