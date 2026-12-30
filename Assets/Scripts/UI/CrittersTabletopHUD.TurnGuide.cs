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
    /// Turn Guide: a panel that walks the turn player through each phase (Excavation: Unearth, Craft, Assemble,
    /// Disassemble; Main: Move, Battle, Loot, Recruit; plus faction abilities), with End Phase / End Turn.
    /// It can be minimized and reopened. Also: the Activity feed (what everyone is doing) and the winner popup.
    /// </summary>
    public partial class CrittersTabletopHUD
    {
        private enum TileAction { None, MoveFrom, MoveTo, Battle, Loot, Craft, Ability }

        // ability being targeted
        private FactionAbility _ability;
        private bool _abilityHasFirst;
        private HexCoord _abilityFirst, _abilitySecond;
        private List<string> _abilityChoiceList;   // non-null: waiting for the player to pick an option
        // Move: which of your units on the origin tile go (empty = all)
        private readonly HashSet<string> _moveSelection = new HashSet<string>();
        // Battle: several factions on the tile -> pick which one
        private List<int> _battleDefenderChoices;
        private HexCoord _battleTile;
        private bool _guideHighlightsShown;

        private GameObject _guideRoot;
        private GameObject _guideTab;
        private Text _guideHeader;
        private Text _guidePhaseBar;
        private Text _guideHint;
        private Transform _guideBody;
        private Button _guideEndButton;
        private Text _guideEndLabel;
        private string _guideExpanded;
        private bool _guideMinimized;
        private TileAction _tileAction = TileAction.None;
        private HexCoord _tileActionOrigin;

        private Text _activityText;
        private readonly List<string> _activityLines = new List<string>();
        private TurnPhase _lastSeenPhase;
        private int _lastSeenTurnPlayer = -1;

        private GameObject _winModal;
        private Text _winText;
        private bool _winShown;

        // ------------------------------------------------------------------
        // BUILD
        // ------------------------------------------------------------------

        private void BuildTurnGuide(Transform canvasParent)
        {
            // The Turn Guide owns the left-hand column, from the top bar down to just above the warning line
            var root = CreatePanel(canvasParent, "TurnGuide", new Vector2(0.005f, 0.11f), new Vector2(0.205f, 0.905f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Palette.UIPanelDark);
            _guideRoot = root.gameObject;
            RuinTheme.MakeWindow(root, moss: false, draggable: false);

            CreateText(root, "Title", "Turn Guide", 15, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0.94f), new Vector2(0.80f, 0.99f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            CreateButton(root, "BtnMinimize", "Hide", new Vector2(0.80f, 0.945f), new Vector2(0.97f, 0.99f),
                Palette.UIPanelMid, () => { _guideMinimized = true; RefreshTurnGuide(); });

            _guideHeader = CreateText(root, "Header", "", 17, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0.875f), new Vector2(0.97f, 0.94f), Vector2.zero, Vector2.zero, Color.white);
            _guidePhaseBar = CreateText(root, "Phases", "", 14, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0.83f), new Vector2(0.97f, 0.875f), Vector2.zero, Vector2.zero, Palette.UITextMuted);
            _guideHint = CreateText(root, "Hint", "", 13, TextAnchor.UpperLeft,
                new Vector2(0.04f, 0.75f), new Vector2(0.97f, 0.83f), Vector2.zero, Vector2.zero, Palette.ParchmentMap);

            _guideBody = BuildScrollList(root, new Vector2(0.03f, 0.095f), new Vector2(0.97f, 0.745f));

            _guideEndButton = CreateButton(root, "BtnEndPhase", "End Phase", new Vector2(0.05f, 0.015f), new Vector2(0.95f, 0.08f),
                Palette.UIButtonWarm, () =>
                {
                    // a double click would end two phases: ignore a second click that comes right after
                    if (Time.unscaledTime - _lastPhaseEndClick < 0.6f) return;
                    _lastPhaseEndClick = Time.unscaledTime;
                    CancelTileAction();
                    _guideExpanded = null;
                    _mpManager.Submit(GameCommand.Make(GameCommandType.AdvancePhase));
                });
            _guideEndLabel = _guideEndButton.GetComponentInChildren<Text>();
            SetFontSize(_guideEndLabel, 16);

            var tab = CreateButton(canvasParent, "TurnGuideTab", "Show Turn Guide", new Vector2(0.005f, 0.012f), new Vector2(0.13f, 0.057f),
                Palette.UIButtonWarm, () => { _guideMinimized = false; RefreshTurnGuide(); });
            _guideTab = tab.gameObject;

            _guideRoot.SetActive(false);
            _guideTab.SetActive(false);

            // Winner popup
            var win = CreatePanel(canvasParent, "WinnerPopup", new Vector2(0.30f, 0.33f), new Vector2(0.70f, 0.67f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.12f, 0.10f, 0.05f, 0.98f));
            _winModal = win.gameObject;
            _winText = CreateText(win, "Text", "", 26, TextAnchor.MiddleCenter, new Vector2(0.05f, 0.30f), new Vector2(0.95f, 0.95f),
                Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            CreateButton(win, "BtnLook", "Look at the board", new Vector2(0.08f, 0.06f), new Vector2(0.46f, 0.24f),
                Palette.FromHex("#3E4A59"), () => _winModal.SetActive(false));
            CreateButton(win, "BtnMenu", "Back to Main Menu", new Vector2(0.54f, 0.06f), new Vector2(0.92f, 0.24f),
                Palette.UIButtonWarm, async () =>
                {
                    _winModal.SetActive(false);
                    await _mpManager.LeaveAsync();
                });
            _winModal.SetActive(false);
        }

        /// <summary>A vertical, scrollable list. Returns the content transform to add rows to.</summary>
        private Transform BuildScrollList(Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var viewGo = new GameObject("ScrollView");
            viewGo.transform.SetParent(parent, false);
            var viewRt = viewGo.AddComponent<RectTransform>();
            viewRt.anchorMin = anchorMin;
            viewRt.anchorMax = anchorMax;
            viewRt.offsetMin = Vector2.zero;
            viewRt.offsetMax = Vector2.zero;
            var viewImg = viewGo.AddComponent<Image>();
            viewImg.color = new Color(0f, 0f, 0f, 0.15f);
            viewGo.AddComponent<RectMask2D>();
            var scroll = viewGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 25f;

            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(viewGo.transform, false);
            var contentRt = contentGo.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;
            var layout = contentGo.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 5f;
            layout.padding = new RectOffset(4, 12, 4, 4);   // room on the right for the scroll indicator
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            var fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = contentRt;
            scroll.viewport = viewRt;
            AttachScrollbar(scroll, viewRt);
            return contentGo.transform;
        }

        private Button GuideButton(string label, Color color, UnityEngine.Events.UnityAction onClick, float height = 40f, bool enabled = true)
        {
            var btn = CreateLayoutButton(_guideBody, "Opt", label, color, onClick);
            btn.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            btn.interactable = enabled;
            SetFontSize(btn.GetComponentInChildren<Text>(), 14);
            GrowToText.On(btn, height);   // long descriptions wrap onto more lines instead of being cut off
            return btn;
        }

        /// <summary>Hover text for an ability's options: Disruption shows each Excavation card, Survival of the Fittest each Mutation, Dredge each stall card.</summary>
        private void AttachChoiceHover(GameObject go, string abilityId, int option)
        {
            var p = _engine.Players[_engine.CurrentTurnPlayerIndex];
            if (abilityId == "disruption" && option < _engine.ExcavationArea.Count)
                AttachCardHover(go, _engine.ExcavationArea[option]);
            else if (abilityId == "evolve")
            {
                var muts = p.Faction.Equipment.Where(e => !p.QueenMutations.Contains(e.Id)).ToList();
                if (option < muts.Count) AttachTextHover(go, $"<size=20><b>{muts[option].Name}</b></size>  <color=#F2B83B>Mutation</color>\n\n{muts[option].EffectText}");
            }
            else if (abilityId == "swarm_eggs" && option < p.RelicHand.Count)
                AttachCardHover(go, p.RelicHand[option]);
            else if (abilityId == "dredge" && option < _engine.TradedGoodsStall.Count)
            {
                var g = _engine.TradedGoodsStall[option];
                AttachTextHover(go, $"<size=20><b>{g.Title}</b></size>  <color=#F2B83B>Traded Good in the stall</color>\n<color=#F2B83B>Cost:</color> {g.Cost}\n\n{g.EffectText}\n\n" +
                                    "<color=#C8B89A>Dredge takes this card out of the stall; you then pick any other Traded Good from the deck to replace it.</color>");
            }
            else if (_abilityChoiceList != null && option < _abilityChoiceList.Count)
                AttachLabelHover(go, _abilityChoiceList[option]);   // Broken Pickaxe and every other list that names cards
        }

        /// <summary>What looting each kind of tile gives (shown under the Loot button and while picking a tile).</summary>
        private string LootRulesText(PlayerState p)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("<b>Looting</b> uses 1 Main action. Each tile can be looted once per turn, and you need your units on it with no enemy pieces.\n");
            // Only the tiles that exist in this game (its board and the factions playing)
            var tiles = _engine.Board.Values.ToList();
            bool Has(FactionId f) => _engine.Players.Any(o => o.Faction != null && o.Faction.Id == f);
            sb.Append("• <b>Forest:</b> draw 1 random resource from the deck.");
            if (tiles.Any(t => t.BaseTerrain == TileTerrainType.Stream) || Has(FactionId.CapybaraCaravan))
                sb.Append("\n• <b>Stream:</b> roll a die. Odd: 1 Stone. Even: 1 Gold." + (Has(FactionId.CapybaraCaravan) ? " The Capybaras' Stream Tiles count as streams." : ""));
            if (tiles.Any(t => t.BaseTerrain == TileTerrainType.Ruin))
                sb.Append("\n• <b>Ruin:</b> 1 Stone.");
            if (Has(FactionId.TroubleMakingTanukis))
                sb.Append("\n• <b>Fallen Leaves:</b> 1 Wood.");
            if (Has(FactionId.Necromouser))
                sb.Append("\n• <b>Miasma Tile:</b> 1 Wood, 1 Stone or 1 Gold at random (anyone can loot it).");
            if (Has(FactionId.FirestartingSquirrels))
                sb.Append(p.Faction.Id == FactionId.FirestartingSquirrels ? "\n• <b>Fire Tile:</b> 1 Charcoal." : "\n• <b>Fire Tile:</b> only the Squirrels can loot it.");
            if (Has(FactionId.GlacierKingdom))
                sb.Append(p.Faction.Id == FactionId.GlacierKingdom ? "\n• <b>Glacier Tile:</b> Ice Fishing, 1 Stone or 1 Gold at random (1 Gold at your Frozen Harbor)." : "\n• <b>Glacier Tile:</b> 1 Stone (only the Glacier Kingdom can fish there for Gold).");
            sb.Append($"\nYou can go over {CrittersGameEngine.ResourceCap(p)} resources during your turn; in your End phase you pick which extras go back to the deck.");
            return sb.ToString();
        }

        private void GuideNote(string text)
        {
            var t = CreateText(_guideBody, "Note", text, 13, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.75f, 0.78f, 0.82f));
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
            GrowToText.On(t, 34f, 6f);
        }

        // ------------------------------------------------------------------
        // REFRESH
        // ------------------------------------------------------------------

        private static string PhaseName(TurnPhase phase)
        {
            switch (phase)
            {
                case TurnPhase.DrawPhase: return "Draw Phase";
                case TurnPhase.ExcavationPhase: return "Excavation Phase";
                case TurnPhase.MainPhase: return "Main Phase";
                case TurnPhase.EndPhase: return "End Phase";
                case TurnPhase.GameOver: return "Game Over";
                case TurnPhase.PreGame_DraftRoll: return "Rolling for pick order";
                case TurnPhase.PreGame_FactionPick: return "Picking factions";
                case TurnPhase.PreGame_TurnOrderRoll: return "Rolling for turn order";
                default: return phase.ToString();
            }
        }

        /// <summary>Rebuilds the guide and the green tile highlights together, so every step of a tile action shows its legal tiles at once.</summary>
        private void RefreshTurnGuide()
        {
            RefreshTurnGuideBody();
            RefreshGuideHighlights();
        }

        private void RefreshTurnGuideBody()
        {
            if (_guideRoot == null) return;
            bool inGame = _engine != null && _engine.Players.Count > 0 && !_engine.IsPreGame && _engine.CurrentPhase != TurnPhase.GameOver;
            _guideRoot.SetActive(inGame && !_guideMinimized);
            _guideTab.SetActive(inGame && _guideMinimized);
            if (!inGame || _guideMinimized) return;

            foreach (Transform c in _guideBody) Destroy(c.gameObject);

            var turnPlayer = _engine.Players[_engine.CurrentTurnPlayerIndex];
            bool myTurn = ControlsSeat(_engine.CurrentTurnPlayerIndex);
            var phase = _engine.CurrentPhase;

            _guideHeader.text = myTurn
                ? (_mpManager.OneSeat ? "<b>Your turn</b>" : $"<b>{turnPlayer.DisplayName}'s turn</b>") + $" ({turnPlayer.Faction.Name})"
                : $"<b>{turnPlayer.DisplayName}</b> is taking their turn";
            _guidePhaseBar.text = string.Join("  >  ", new[] { TurnPhase.DrawPhase, TurnPhase.ExcavationPhase, TurnPhase.MainPhase, TurnPhase.EndPhase }
                .Select(p => p == phase ? $"<color=#F2B83B><b>{PhaseName(p).Replace(" Phase", "")}</b></color>"
                    : (int)p < (int)phase ? $"{PhaseName(p).Replace(" Phase", "")} (done)" : PhaseName(p).Replace(" Phase", "")));
            if (_engine.AllAtOnce)
            {
                // All At Once's five phases (Excavation and Preparation are the engine's Draw and Excavation phases)
                int at = AaoPhaseIndex(_engine);
                _guidePhaseBar.text = string.Join("  >  ", AaoPhaseNames.Select((n, i) => i == at ? $"<color=#F2B83B><b>{n}</b></color>" : i < at ? $"{n} (done)" : n));
                if (_engine.AaoStep == CrittersGameEngine.AllAtOnceStep.Battle && !_engine.IsBattlePending)
                {
                    _guideHeader.text = "<b>Battle phase</b>";
                    var ch = _engine.PendingChoice;
                    string tide = _engine.AaoTideSeat >= 0 ? _engine.Players[_engine.AaoTideSeat].DisplayName : "nobody";
                    _guideHint.text = $"Every tile shared with an enemy is settled once. {tide} holds the Tide marker and picks the order. " +
                                      "At the war table everyone chooses Truce or Battle for each enemy and shared tile; where anyone chose Battle, the side that arrived last among them attacks." +
                                      (ch == null ? "" : ControlsSeat(ch.PlayerIndex) ? $"\n\n<b>{ch.Title}:</b> make your choice in the popup." : $"\n\nWaiting on {_engine.Players[ch.PlayerIndex].DisplayName}: {ch.Title}.");
                    _guideEndButton.gameObject.SetActive(false);
                    return;
                }
            }

            // the Horned Beast's restriction on the player whose turn it is, and how long it lasts
            var subs = CrittersGameEngine.SubservienceText(turnPlayer);
            if (subs != null) GuideNote($"<color=#E8826A><b>{subs}</b></color>");

            // A battle waiting on someone's decision blocks everything else.
            if (_engine.IsBattlePending)
            {
                var d = _engine.PendingBattle.CurrentDecision;
                _guideHint.text = d != null
                    ? $"Battle in progress. Waiting on {_engine.Players[d.PlayerIndex].DisplayName} to decide about {d.Title}."
                    : "Battle in progress...";
                _guideEndButton.gameObject.SetActive(false);
                return;
            }

            if (!myTurn && _engine.IsChoicePending && ControlsSeat(_engine.PendingChoice.PlayerIndex))
            {
                _guideHint.text = $"<b>{_engine.PendingChoice.Title}:</b> make your choice in the popup.";
                _guideEndButton.gameObject.SetActive(false);
                return;
            }
            if (!myTurn)
            {
                _guideHint.text = _engine.AllAtOnce && phase == TurnPhase.MainPhase && _engine.AaoStep == CrittersGameEngine.AllAtOnceStep.Maneuver
                    ? $"It's {turnPlayer.DisplayName}'s go in the Strategy phase ({_engine.MainPhaseActionsRemaining} movements and {_engine.AaoAbilitiesLeft(_engine.CurrentTurnPlayerIndex)} abilities left). Open Activity (the menu button in the top bar) to see what they do."
                    : phase == TurnPhase.MainPhase
                    ? $"{turnPlayer.DisplayName} is in the {PhaseName(phase)} with {_engine.MainPhaseActionsRemaining} of {_engine.MainActionsPerTurn} actions left. Open Activity (the menu button in the top bar) to see what they do."
                    : $"{turnPlayer.DisplayName} is in the {PhaseName(phase)}. Open Activity (the menu button in the top bar) to see what they do.";
                _guideEndButton.gameObject.SetActive(false);
                // Everyone at the table can see the Excavation Area (hover a card for its full text); All At Once has none
                if (!_engine.AllAtOnce) GuideNote($"<b>Excavation Area</b> ({_engine.ExcavationArea.Count} faceup):");
                foreach (var card in _engine.ExcavationArea)
                {
                    var cb = GuideButton($"   <b>{card.Name}</b>  <color=#F2B83B>Craft: {card.Cost}</color>", new Color(0.20f, 0.25f, 0.32f, 0.95f), () => { }, 34f);
                    AttachCardHover(cb.gameObject, card);
                }
                return;
            }

            _guideEndButton.gameObject.SetActive(true);

            if (_engine.IsChoicePending)
            {
                var ch = _engine.PendingChoice;
                _guideHint.text = ControlsSeat(ch.PlayerIndex)
                    ? $"<b>{ch.Title}:</b> make your choice in the popup."
                    : $"Waiting on {_engine.Players[ch.PlayerIndex].DisplayName}: {ch.Title}.";
                _guideEndButton.gameObject.SetActive(false);
                return;
            }

            if (_tileAction != TileAction.None || _battleDefenderChoices != null)
            {
                BuildTileActionPrompt(phase);
                _guideEndLabel.text = phase == TurnPhase.MainPhase ? "End Turn" : $"End {PhaseName(phase)}";
                return;
            }

            if (phase == TurnPhase.DrawPhase) BuildDrawOptions(turnPlayer);
            else if (phase == TurnPhase.ExcavationPhase) BuildExcavationOptions(turnPlayer);
            else if (phase == TurnPhase.MainPhase) BuildMainOptions(turnPlayer);
            else _guideHint.text = $"{PhaseName(phase)} resolves automatically.";

            _guideEndLabel.text = phase == TurnPhase.MainPhase ? "End Turn (End Phase runs automatically)" : $"End {PhaseName(phase)}";
            if (_engine.AllAtOnce)
                _guideEndLabel.text = phase == TurnPhase.MainPhase ? "Pass for the round" : phase == TurnPhase.DrawPhase ? "End Excavation" : "End Preparation";
        }

        static bool IsRottenCard(RelicCardDef c) => c != null && c.Id == "rotten_relic";

        private void BuildExcavationOptions(PlayerState p)
        {
            _guideHint.text = "Take each of these once, in any order (or skip them). Click an option to see your choices.";
            bool extra = _engine.HarborExtraFree(p);   // the Frozen Harbor gives one more Excavation action
            if (extra) _guideHint.text += " The Frozen Harbor lets you take one of them a second time.";

            bool queen = p.Faction.Id == FactionId.CarnivorousQueen;   // Lack of Humanity: no Unearth, no Assemble
            bool noUnearth = queen || _engine.AllAtOnce;   // All At Once has no Excavation Area
            if (_engine.AllAtOnce)
            {
                _guideHint.text = "<b>Preparation phase.</b> Recruit once (a popup lets you pick a basic unit for each building, at most 3), then craft, assemble and disassemble, each once, in any order (or skip them). You move later, in the Strategy phase.";
                if (p.Faction.Id != FactionId.Necromouser)
                    RuinTheme.SetButtonFace(GuideButton((p.Faction.Id == FactionId.Cockatrice ? "<b>Recruit</b>: hatch your Cockatrice Egg, turning it back into the Cockatrice"
                        : p.Faction.Id == FactionId.ShrewdNegotiators ? "<b>Recruit</b>: place a Thug, or a unit from the Mole's stall, at a Black Market"
                        : "<b>Recruit</b>: a basic unit at each building (at most 3)") +
                        (_engine.AaoCanRecruit ? "" : " <color=#C8B89A>(done this turn)</color>") +
                        (_engine.RecruitStockNote(p) is string rs ? $"<size=13>\n{rs}</size>" : ""), Palette.FromHex("#2E6299"),
                        () => _mpManager.Submit(GameCommand.Make(GameCommandType.Recruit)), 50f, _engine.AaoCanRecruit), RuinTheme.ButtonBlueSprite);
            }
            if (!noUnearth) OptionHeader("unearth", $"Unearth a relic from the Excavation Area{Used(_engine.UsedUnearthThisTurn && !extra)}", "#35688C", !_engine.UsedUnearthThisTurn || extra);
            if (_guideExpanded == "unearth" && !noUnearth)
            {
                bool unearthOpen = !_engine.UsedUnearthThisTurn || extra;   // once used, every card's button greys out
                for (int i = 0; i < _engine.ExcavationArea.Count; i++)
                {
                    int slot = i;
                    var card = _engine.ExcavationArea[i];
                    if (IsRottenCard(card)) continue;   // a Rotten Relic can't be unearthed (it rots away at the end of the round)
                    var ucost = _engine.RelicCostFor(p, card);
                    var ub = GuideButton($"   Unearth <b>{card.Name}</b> (pay {ucost} to craft it now)", new Color(0.18f, 0.24f, 0.32f, 1f),
                        () => ConfirmAction($"Unearth {card.Name}?", () => _mpManager.Submit(GameCommand.Make(GameCommandType.Unearth, slot))), 40f, unearthOpen && _engine.CanAfford(p, ucost) && _engine.CraftEffectProblem(p, card, false) == null);
                    AttachCardHover(ub.gameObject, card);
                }
            }

            bool canCraft = _engine.CanCraftBuildingNow(p, out var craftWhy);
            bool comeback = _engine.QualifiesForComeback(p);
            // The Papacy's Citadel can only be crafted again once it has been removed (its own comeback rule)
            bool citadelUp = p.Faction.Id == FactionId.PlatypusPapacy &&
                             _engine.Board.Values.Any(t => t.Building != null && t.Building.Type == BuildingType.TheCitadel && t.Building.OwnerPlayerIndex == p.PlayerIndex);
            if (p.Faction.PrimaryBuilding != BuildingType.None && !citadelUp)
            {
                string label = comeback
                    ? $"<b>Comeback</b> (1 Wood, 1 Stone): place a {p.Faction.PrimaryBuilding} and 2 basic units"
                    : $"<b>Craft</b> a {p.Faction.PrimaryBuilding} (cost {(p.Faction.Id == FactionId.PlatypusPapacy ? "1 Wood, 1 Stone" : p.Faction.PrimaryBuildingCost.ToString())}){Used(_engine.UsedFactionCraftThisTurn && !extra)}";
                var where = FactionGuides.For(p.Faction.Id)?.BuildWhere;
                int left = _engine.BuildingSupplyLeft(p, p.Faction.PrimaryBuilding);
                string supply = $"{left} {p.Faction.PrimaryBuilding}{(left == 1 ? "" : "s")} left in your supply.";
                where = string.IsNullOrEmpty(where) ? supply : where + " " + supply;
                string hint = $"\n<size=12><color=#C8B89A>   {where}</color></size>";
                GuideButton(label + (canCraft ? " - then click a green tile" : $"<size=14>\n   {craftWhy}</size>") + hint, RuinTheme.DeepForest,
                    () => { _tileAction = TileAction.Craft; RefreshTurnGuide(); }, string.IsNullOrEmpty(hint) ? 46f : 64f, canCraft && _engine.LegalBuildingTiles(p).Count > 0);
            }

            // Glacier Kingdom's Frozen Harbor is a building: it is crafted here, next to the Igloo, not from the abilities list
            var harbor = _engine.GetFactionAbilities(p).FirstOrDefault(x => x.Id == "frozen_harbor" && x.Phase == _engine.CurrentPhase);
            if (harbor != null)
            {
                var hb = harbor;
                string where = "\n<size=12><color=#C8B89A>   On an outer-ring tile (the sea) with your Penguin or one of your Glacier Tiles, or a Glacier Tile next to a stream.</color></size>";
                var hbBtn = GuideButton("<b>Craft</b> the Frozen Harbor (cost 1 Wood, 1 Stone)" + (hb.Available ? " - then click a green tile" : $"<size=14>\n   {hb.Blocked}</size>") + where,
                    FactionBody(p), () => BeginAbility(hb), 64f, hb.Available);
                RuinTheme.SetTintedFace(hbBtn, FactionBody(p));
            }

            bool noAssemble = queen;
            if (!noAssemble)
                OptionHeader("assemble", $"Assemble a relic from your hand{Used(_engine.UsedAssembleThisTurn && !extra)}", "#6B4E8C", !_engine.UsedAssembleThisTurn || extra);
            if (_guideExpanded == "assemble" && !noAssemble)
            {
                bool assembleOpen = !_engine.UsedAssembleThisTurn || extra;
                if (p.RelicHand.Count(c => !IsRottenCard(c)) == 0) GuideNote(p.RelicHand.Count == 0 ? "   Your hand is empty." : "   Only Rotten Relics in your hand: they can't be assembled.");
                for (int i = 0; i < p.RelicHand.Count; i++)
                {
                    int idx = i;
                    var card = p.RelicHand[i];
                    if (IsRottenCard(card)) continue;
                    var acost = _engine.RelicCostFor(p, card);
                    var ab = GuideButton($"   Assemble <b>{card.Name}</b> (cost {acost})", new Color(0.22f, 0.18f, 0.30f, 1f),
                        () => ConfirmAction($"Assemble {card.Name}?", () => _mpManager.Submit(GameCommand.Make(GameCommandType.Assemble, idx))), 40f, assembleOpen && _engine.CanAfford(p, acost) && _engine.CraftEffectProblem(p, card, true) == null);
                    AttachCardHover(ab.gameObject, card);
                }
            }

            OptionHeader("disassemble", $"Disassemble a relic for resources{Used(_engine.UsedDisassembleThisTurn && !extra)}", "#7A4E24", !_engine.UsedDisassembleThisTurn || extra);
            if (_guideExpanded == "disassemble")
            {
                bool disOpen = !_engine.UsedDisassembleThisTurn || extra;
                if (p.RelicHand.Count(c => !IsRottenCard(c)) == 0 && p.TableRelics.Count == 0) GuideNote("   No relic cards you can disassemble in your Hand or on your Table.");
                foreach (bool table in new[] { false, true })
                {
                    var pile = table ? p.TableRelics : p.RelicHand;
                    for (int i = 0; i < pile.Count; i++)
                    {
                        int idx = i;
                        bool fromTable = table;
                        var card = pile[i];
                        if (IsRottenCard(card)) continue;   // Rotten Relics can't be disassembled
                        string where = table ? " <size=14>(from your Table)</size>" : "";
                        if (card.DisassembleChoiceWoodOrStone)
                        {
                            var d1 = GuideButton($"   Disassemble <b>{card.Name}</b> for 1 Wood{where}", new Color(0.30f, 0.20f, 0.12f, 1f),
                                () => ConfirmAction($"Disassemble {card.Name} for 1 Wood?", () => _mpManager.Submit(GameCommand.Disassemble(idx, fromTable, 0))), 40f, disOpen);
                            AttachCardHover(d1.gameObject, card);
                            var d2 = GuideButton($"   Disassemble <b>{card.Name}</b> for 1 Stone{where}", new Color(0.30f, 0.20f, 0.12f, 1f),
                                () => ConfirmAction($"Disassemble {card.Name} for 1 Stone?", () => _mpManager.Submit(GameCommand.Disassemble(idx, fromTable, 1))), 40f, disOpen);
                            AttachCardHover(d2.gameObject, card);
                        }
                        else
                        {
                            var d3 = GuideButton($"   Disassemble <b>{card.Name}</b> (gain {card.DisassembleGain}){where}", new Color(0.30f, 0.20f, 0.12f, 1f),
                                () => ConfirmAction($"Disassemble {card.Name} for {card.DisassembleGain}?", () => _mpManager.Submit(GameCommand.Disassemble(idx, fromTable, 0))), 40f, disOpen);
                            AttachCardHover(d3.gameObject, card);
                        }
                    }
                }
            }

            BuildFactionAbilityOptions(p);
            BuildTableRelicOptions(p);
        }

        private void BuildMainOptions(PlayerState p)
        {
            if (_engine.AllAtOnce) { BuildAaoStrategyOptions(p); return; }
            int left = _engine.MainPhaseActionsRemaining;
            int extra = _engine.ExtraBattleActions;
            int freeMoves = _engine.FreeMoveActions;   // War Horn, Serrated Claws: these work even with no Main phase actions left
            _guideHint.text = $"<b>{left} of {_engine.MainActionsPerTurn} actions left.</b>" + (extra > 0 ? $" Plus <b>{extra} extra Battle</b> from Rally." : "") +
                              (freeMoves > 0 ? $" Plus <b>{freeMoves} free Move{(freeMoves == 1 ? "" : "s")}</b>." : "") +
                              (_engine.AllAtOnce ? " Move, Battle, Recruit and every Main phase ability each cost 1. You looted in your Draw phase."
                                                 : " Pick any mix, including the same one more than once. Faction abilities are free.");

            GuideButton("<b>Move</b>: move units from one tile to an adjacent tile" + (freeMoves > 0 ? " (uses your free Move first)" : ""), RuinTheme.DeepForest,
                () => { _tileAction = TileAction.MoveFrom; RefreshTurnGuide(); }, 44f, left > 0 || freeMoves > 0);
            GuideButton("<b>Battle</b>: fight another faction on a tile you share" + (extra > 0 ? " (uses your extra Battle first)" : ""), RuinTheme.Ember,
                () => { _tileAction = TileAction.Battle; RefreshTurnGuide(); }, 44f, left > 0 || extra > 0);
            // Loot is yellow with dark ink so it stays easy to read; Recruit is blue (All At Once loots in the Draw phase instead)
            var lootBtn = _engine.AllAtOnce ? null : GuideButton("<b>Loot</b>: gather from a tile with your units and no enemies", Palette.FromHex("#D8B23C"),
                () => { _tileAction = TileAction.Loot; RefreshTurnGuide(); }, 44f, left > 0);
            if (lootBtn != null)
            {
                RuinTheme.SetButtonFace(lootBtn, RuinTheme.ButtonGoldSprite);
                var lootText = lootBtn.GetComponentInChildren<Text>();
                if (lootText != null)
                {
                    lootText.color = RuinTheme.Ink;
                    foreach (var sh in lootText.GetComponents<Shadow>()) sh.enabled = false;   // no light-text outline on the light button
                }
                AttachTextHover(lootBtn.gameObject, LootRulesText(p));   // hover the Loot button for what each tile gives
            }
            if (p.Faction.Id != FactionId.Necromouser)   // the Necromouser has no building and can't Recruit
                RuinTheme.SetButtonFace(GuideButton((p.Faction.Id == FactionId.Cockatrice ? "<b>Recruit</b>: hatch your Cockatrice Egg, turning it back into the Cockatrice (0/0/3, grows back each Draw phase)"
                    : p.Faction.Id == FactionId.ShrewdNegotiators ? "<b>Recruit</b>: place a Thug, or a unit from the Mole's stall (special: 1 Gold each), at a Black Market"
                    : "<b>Recruit</b>: place a basic unit at each recruitment building") +
                    (_engine.RecruitStockNote(p) is string rs ? $"<size=13>\n{rs}</size>" : ""), Palette.FromHex("#2E6299"),
                    () => ConfirmAction("Recruit? This uses 1 Main Phase action.", () => _mpManager.Submit(GameCommand.Make(GameCommandType.Recruit))), 58f, left > 0), RuinTheme.ButtonBlueSprite);

            BuildFactionAbilityOptions(p);
            BuildTableRelicOptions(p);
            if (p.Faction.Id == FactionId.GoatCabal) BuildDemonSummonList(p);
        }

        static readonly string[] AaoPhaseNames = { "Excavation", "Preparation", "Strategy", "Battle", "End" };

        /// <summary>Which of All At Once's five phases the game is in (0 Excavation ... 4 End).</summary>
        static int AaoPhaseIndex(CrittersGameEngine e)
        {
            switch (e.AaoStep)
            {
                case CrittersGameEngine.AllAtOnceStep.Develop: return e.CurrentPhase == TurnPhase.DrawPhase ? 0 : e.CurrentPhase == TurnPhase.ExcavationPhase ? 1 : 2;
                case CrittersGameEngine.AllAtOnceStep.Maneuver: return 2;
                case CrittersGameEngine.AllAtOnceStep.Battle: return 3;
                default: return 4;
            }
        }

        /// <summary>All At Once's Strategy phase: one go at a time, an ability if you like, then a move.</summary>
        private void BuildAaoStrategyOptions(PlayerState p)
        {
            int left = _engine.MainPhaseActionsRemaining, freeMoves = _engine.FreeMoveActions, abil = _engine.AaoAbilitiesLeft(p.PlayerIndex);
            _guideHint.text = $"<b>Your go: {left} of {_engine.MainActionsPerTurn} movements and {abil} of {CrittersGameEngine.AaoAbilitiesPerTurn} abilities left this round.</b>" +
                              (freeMoves > 0 ? $" Plus <b>{freeMoves} free Move{(freeMoves == 1 ? "" : "s")}</b>." : "") +
                              " Use 1 ability if you like, then move 1 group: the move ends your go. Each unit can move as many times a round as its energy (hover it). " +
                              "Moving onto enemy units stops them there; battles come in the Battle phase.";
            GuideButton("<b>Move</b>: move a group from one tile to an adjacent tile (ends your go)" + (freeMoves > 0 ? " (uses your free Move first)" : ""), RuinTheme.DeepForest,
                () => { _tileAction = TileAction.MoveFrom; RefreshTurnGuide(); }, 44f, left > 0 || freeMoves > 0);
            if (_engine.AaoCanEndGo)
                GuideButton("<b>End my go</b>: don't move this go (you used an ability)", RuinTheme.Ember,
                    () => _mpManager.Submit(GameCommand.Make(GameCommandType.AaoEndGo)), 40f);
            BuildFactionAbilityOptions(p);
            BuildTableRelicOptions(p);
            if (p.Faction.Id == FactionId.GoatCabal) BuildDemonSummonList(p);
        }

        /// <summary>Goat Cabal's demons: what each costs to summon, whether you can pay it now, and its state.</summary>
        private void BuildDemonSummonList(PlayerState p)
        {
            int rites = _engine.TokensOnBoard(TokenType.InitiationRite, p.PlayerIndex);
            GuideNote($"<b>Demon summoning</b> (Canto Inferno on an Invocation Token; you have {rites} on the board, {p.GoatPurged} Purged):");
            foreach (var id in CrittersGameEngine.DemonIds)
            {
                var def = p.Faction.Units.First(u => u.Id == id);
                int st = _engine.DemonState(p, id);
                string state = st == CrittersGameEngine.DemonBound ? "<color=#D2462F>bound (on the board)</color>"
                             : st == CrittersGameEngine.DemonUnbound ? "unbound"
                             : st == CrittersGameEngine.DemonRemoved ? "removed" : "unsummoned";
                string cost = _engine.DemonCostLabel(p, id);
                bool can = _engine.CanAffordDemon(p, id);
                string label = $"   <b>{def.Name}</b> ({def.BaseAttack}/{def.BaseDefense}/{def.BaseMaxHP}): {state}" +
                               (cost != null ? $"  <color=#F2B83B>{cost}</color> {(can ? (rites > 0 ? "<color=#7CE07C>ready</color>" : "<color=#E0C060>needs a Rite Token</color>") : "<color=#E06060>can't pay yet</color>")}" : "") +
                               (p.DemonsEverSummoned.Contains(id) ? "" : "  <color=#7CE07C>+2 Authority first time</color>");
                var b = GuideButton(label, FactionBody(p), () => { }, 34f);
                RuinTheme.SetTintedFace(b, FactionBody(p));
                SetFontSize(b.GetComponentInChildren<Text>(), 13);
                AttachTextHover(b.gameObject, DemonHoverText(def, !p.DemonsEverSummoned.Contains(id)));
            }
        }

        /// <summary>A demon's hover card: summoning cost, abilities, then its Binding and Unbound penalty on their own lines.</summary>
        private static string DemonHoverText(UnitDef def, bool firstTime)
        {
            string text = def.AbilitiesText ?? "", binding = null, unbound = null;
            int ub = text.IndexOf("Unbound:", System.StringComparison.Ordinal);
            if (ub >= 0) { unbound = text.Substring(ub + 8).Trim(); text = text.Substring(0, ub).Trim(); }
            int bi = text.IndexOf("Binding:", System.StringComparison.Ordinal);
            if (bi >= 0) { binding = text.Substring(bi + 8).Trim(); text = text.Substring(0, bi).Trim(); }
            string summon = (def.SummoningCondition ?? "").Replace("Canto Inferno: ", "");
            return $"<size=20><b>{def.Name}</b></size>  {def.BaseAttack}/{def.BaseDefense}/{def.BaseMaxHP}\n" +
                   $"<color=#F2B83B>Summon:</color> {summon}\n" +
                   (firstTime ? "<color=#7CE07C>First summoning: +2 Authority</color> (each demon pays this once per game)\n" : "<color=#C8B89A>Already summoned once, so no first-summoning bonus.</color>\n") +
                   $"\n{text}" +
                   (binding != null ? $"\n\n<color=#F2B83B><b>Binding</b> (paid every End phase while it's on the board):</color> {binding}" : "") +
                   (unbound != null ? $"\n<color=#E06060><b>Unbound penalty</b> (if you can't or don't pay the Binding, it leaves the board):</color> {unbound}" : "");
        }

        /// <summary>Relic cards on your Table that can be used now, on your own turn (Rally, Ceremonial Bow and Arrow).</summary>
        private void BuildTableRelicOptions(PlayerState p)
        {
            bool road = _engine.CanUseTableRelic(p, "abandoned_road");
            bool bow = _engine.CanUseTableRelic(p, "ceremonial_bow_and_arrow");
            if (!road && !bow) return;

            OptionHeader("relics", "Relic cards on your Table you can use now", "#8C5328", true);
            if (_guideExpanded != "relics") return;
            if (road)
                GuideButton(_engine.AllAtOnce ? "   <b>Rally</b>: discard it for 1 extra movement this round (Rapidfire)" : "   <b>Rally</b>: discard it for 1 extra Battle action this turn (not one of your 3)",
                    new Color(0.30f, 0.20f, 0.12f, 1f), () => ConfirmAction("Use the Abandoned Road?", () => _mpManager.Submit(GameCommand.UseTableRelic("abandoned_road"))), 48f);
            if (bow)
            {
                GuideNote("   <b>Ceremonial Bow and Arrow</b>: pick another player's crafted card (a facedown Table card, an Acorn Firestarter or a Traded Good) to destroy it:");
                foreach (var other in _engine.Players.Where(o => o.PlayerIndex != p.PlayerIndex))
                {
                    for (int i = 0; i < CrittersGameEngine.BowTargetCount(other); i++)
                    {
                        int target = other.PlayerIndex, index = i;
                        GuideButton($"      {other.DisplayName}'s {CrittersGameEngine.BowTargetName(other, i)}", new Color(0.30f, 0.20f, 0.12f, 1f),
                            () => ConfirmAction("Use the Ceremonial Bow and Arrow on that card?", () => _mpManager.Submit(GameCommand.UseTableRelic("ceremonial_bow_and_arrow", target, index))), 36f);
                    }
                }
            }
        }

        private void BuildDrawOptions(PlayerState p)
        {
            _guideHint.text = "You drew your relic card. You have Draw phase abilities you can use now (or end the phase).";
            BuildFactionAbilityOptions(p);
        }

        /// <summary>Faction abilities for the current phase (and general ones such as the Catapult), with why any are unavailable.</summary>
        private void BuildFactionAbilityOptions(PlayerState p)
        {
            var abilities = _engine.GetFactionAbilities(p).Where(a => (a.Phase == _engine.CurrentPhase || a.Phase2 == _engine.CurrentPhase) && !BuildingCrafts.Contains(a.Id)).ToList();
            if (abilities.Count == 0) return;
            bool drawPhase = _engine.CurrentPhase == TurnPhase.DrawPhase;
            string key = "faction";
            // the faction's own color, darkened enough for white text
            Color head = FactionHead(p), body = FactionBody(p);
            RuinTheme.SetTintedFace(OptionHeader(key, $"{p.Faction.Name} abilities ({abilities.Count(a => a.Available)} usable now)", "#" + ColorUtility.ToHtmlStringRGB(head), true), head);
            if (_guideExpanded != key && !drawPhase) return;
            // the ones you can use right now first, the rest (with why not) below them
            foreach (var ab in abilities.OrderBy(x => x.Available ? 0 : 1))
            {
                var a = ab;
                string tag = a.IsGeneral ? " <size=13>(any faction)</size>" : "";
                string cost = AbilityActionCost(a.Summary);
                string costTag = cost == "Free action" ? $" <size=13><color=#9FD889>[{cost}]</color></size>" : $" <size=13><color=#F2B83B>[{cost}]</color></size>";
                string stock = _engine.AbilityStockNote(p, a.Id);
                string text = $"   <b>{a.Name}</b>{costTag}{tag}<size=14>\n   {a.Summary}" +
                              (stock != null ? $"\n   <color=#9FD8E8>{stock}</color>" : "") +
                              (a.Available ? "" : $"\n   <color=#E0A060>{a.Blocked}</color>") + "</size>";
                var abBtn = GuideButton(text, a.Available ? body : new Color(0.20f, 0.18f, 0.22f, 1f),
                    () => BeginAbility(a), 30f + 15f * Mathf.Ceil(text.Length / 95f) + (stock != null ? 8f : 0f), a.Available);
                if (a.Available) RuinTheme.SetTintedFace(abBtn, body);   // the faction's own color, whatever its hue
            }
            // the Cockatrice: a cheatsheet of what each gem does and what each Gizzard combination needs
            if (p.Faction.Id == FactionId.Cockatrice && abilities.Any(x => x.Id == "gizzard"))
                GuideButton("   <b>Gizzard cheatsheet</b> <size=14>(which gems each combination needs)</size>", new Color(0.22f, 0.26f, 0.34f, 1f),
                    () => ShowGizzardCheatsheet(p), 40f);
            // the Carnivorous Queen: every stage of her evolution at a glance
            if (p.Faction.Id == FactionId.CarnivorousQueen)
                GuideButton("   <b>Evolution cheat sheet</b> <size=14>(stages, stats, Feeding, Voracity, Mutations)</size>", new Color(0.22f, 0.26f, 0.34f, 1f),
                    () => ShowQueenEvolutionSheet(p), 40f);
        }

        /// <summary>The Turn Guide's colors for a faction's own abilities: its faction color, kept bright enough to read as
        /// that color, and darker for the ability buttons than for the list header.</summary>
        private static Color FactionHead(PlayerState p) => p?.Faction == null ? new Color(0.30f, 0.18f, 0.38f, 1f) : GuideShade(p.Faction.UiColor, LightGuide(p) ? 0.60f : 0.50f);
        private static Color FactionBody(PlayerState p) => p?.Faction == null ? new Color(0.30f, 0.18f, 0.38f, 1f) :
            LightGuide(p) ? GuideShade(p.Faction.UiColor, 0.52f) : GuideShade(Color.Lerp(p.Faction.UiColor, Color.black, 0.15f), 0.40f);
        /// <summary>The Papacy's tan darkens to a brown that is hard to tell from a greyed-out button, so it stays lighter.</summary>
        private static bool LightGuide(PlayerState p) => p.Faction.Id == FactionId.PlatypusPapacy;

        /// <summary>A faction color darkened until white text on it stays readable (relative luminance at most maxLum).</summary>
        private static Color GuideShade(Color c, float maxLum)
        {
            for (int i = 0; i < 20; i++)
            {
                float lum = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                if (lum <= maxLum) break;
                c = Color.Lerp(c, Color.black, 0.12f);
            }
            c.a = 1f;
            return c;
        }

        /// <summary>Abilities that are really building crafts, listed with the faction's building instead of its abilities.</summary>
        private static readonly HashSet<string> BuildingCrafts = new HashSet<string> { "frozen_harbor" };

        private float _lastPhaseEndClick = -10f;

        /// <summary>What an ability costs in actions, read from its description: free, or which action it uses.</summary>
        public static string AbilityActionCost(string summary)
        {
            var t = (summary ?? "").ToLowerInvariant();
            if (t.Contains("whole excavation")) return "Takes your Excavation phase";
            if (t.StartsWith("free") || t.Contains("without using") || t.Contains("costs no action") || t.Contains("without an action")) return "Free action";
            if (t.Contains("move action")) return "Uses 1 Move action";
            if (t.Contains("battle action")) return "Uses 1 Battle action";
            if (t.Contains("main phase action") || t.Contains("recruitment action") || t.Contains("uses 1 action")) return "Uses 1 Main action";
            return "Free action";
        }

        private void BeginAbility(FactionAbility a)
        {
            ClearTileState();
            _ability = a;
            if (a.Target == AbilityTarget.None)
            {
                FinishAbilityTargets();
                return;
            }
            _tileAction = TileAction.Ability;
            RefreshTurnGuide();
        }

        /// <summary>All tiles are chosen: ask for an option if there is more than one, else submit.</summary>
        private void FinishAbilityTargets()
        {
            var p = _engine.Players[_engine.CurrentTurnPlayerIndex];
            var choices = _engine.AbilityChoices(p, _ability.Id, _abilityFirst, _abilitySecond);
            if (_ability.Id == "shrewd_deal" || _ability.Id == "buy_stall") { ShowShrewShop(); return; }   // the Shrew's shop window (deals and the stall)
            if (_ability.Id == "evolve") { ShowMutationDraft(); return; }    // the Queen's Mutations as cards
            if (_ability.Id == "brew" || _ability.Id == "field_kit") { ShowBrewWindow(); return; }   // the Toads' brewing bench
            if (choices.Count > 1)
            {
                _abilityChoiceList = choices;
                _tileAction = TileAction.Ability;
                RefreshTurnGuide();
                return;
            }
            SubmitAbility(0);
        }

        private void SubmitAbility(int option)
        {
            var id = _ability.Id;
            var name = _ability.Name;
            bool noBoard = _ability.Target == AbilityTarget.None;
            var c1 = _abilityFirst; var c2 = _abilitySecond;
            ClearTileState();
            System.Action go = () => { _mpManager.Submit(GameCommand.Ability(id, c1, c2, option)); RefreshTurnGuide(); };
            // no board click went into it: ask first, so a double click can't fire it by accident
            if (noBoard) ConfirmAction($"Use {name}?", go);
            else go();
            RefreshTurnGuide();
        }

        private void ClearTileState()
        {
            _tileAction = TileAction.None;
            _ability = null;
            _abilityHasFirst = false;
            _abilityFirst = default(HexCoord);
            _abilitySecond = default(HexCoord);
            _abilityChoiceList = null;
            _moveSelection.Clear();
            _battleDefenderChoices = null;
        }

        /// <summary>The guide while it waits for a tile click (or an option) for Move, Battle, Loot, Craft or an ability.</summary>
        private void BuildTileActionPrompt(TurnPhase phase)
        {
            var p = _engine.Players[_engine.CurrentTurnPlayerIndex];
            if (_battleDefenderChoices != null)
            {
                _guideHint.text = $"<b>Battle at {_battleTile}:</b> more than one faction is here. Who do you attack?";
                foreach (var seat in _battleDefenderChoices)
                {
                    int s2 = seat;
                    GuideButton($"Attack {_engine.Players[seat].DisplayName} ({_engine.Players[seat].Faction.Name})", RuinTheme.Ember,
                        () => { var t = _battleTile; ClearTileState(); _mpManager.Submit(GameCommand.BattleAgainst(t, s2)); RefreshTurnGuide(); });
                }
            }
            else switch (_tileAction)
            {
                case TileAction.MoveFrom: _guideHint.text = "<b>Move:</b> click the tile your units are on."; break;
                case TileAction.MoveTo:
                {
                    _guideHint.text = _moveSelection.Count == 0
                        ? $"<b>Move</b> from {_tileActionOrigin}: tick the box [  ] next to each unit you want to move, then click a green tile."
                        : $"<b>Move</b> from {_tileActionOrigin}: {_moveSelection.Count} unit{(_moveSelection.Count == 1 ? "" : "s")} going (all start ticked). Untick any that should stay, then click a green tile.";
                    var tile = _engine.Board[_tileActionOrigin];
                    var movable = tile.Units.Where(x => x.OwnerPlayerIndex == p.PlayerIndex && !NeverMoves(x) && !x.CannotMoveThisTurn).ToList();
                    if (movable.Count > 1)
                    {
                        bool all = movable.All(x => _moveSelection.Contains(x.InstanceId));
                        GuideButton(all ? "Untick all" : "Tick all", new Color(0.24f, 0.30f, 0.38f, 1f), () =>
                        {
                            if (all) _moveSelection.Clear(); else foreach (var x in movable) _moveSelection.Add(x.InstanceId);
                            RefreshTurnGuide();
                        }, 30f);
                    }
                    // units that never move themselves (the Platy-Pope, the Chrysalis, the Ensnared) aren't listed
                    foreach (var u in tile.Units.Where(x => x.OwnerPlayerIndex == p.PlayerIndex && !NeverMoves(x)))
                    {
                        var unit = u;
                        bool on = _moveSelection.Contains(u.InstanceId);   // every movable unit starts ticked
                        string state = u.CannotMoveThisTurn ? " <size=13>(can't move this turn)</size>" : "";
                        GuideButton($"{(on ? "[x]" : "[  ]")} {u.Definition.Name} ({u.CurrentHP} HP){state}", on ? new Color(0.20f, 0.32f, 0.44f, 1f) : new Color(0.18f, 0.18f, 0.22f, 1f),
                            () => ToggleMoveUnit(unit, tile, p), 32f, !u.CannotMoveThisTurn);
                    }
                    break;
                }
                case TileAction.Battle: _guideHint.text = "<b>Battle:</b> click a green tile where your units and an enemy are."; break;
                case TileAction.Loot:
                    _guideHint.text = "<b>Loot:</b> click a green tile with your units and no enemy pieces.";
                    GuideNote(LootRulesText(p));
                    break;
                case TileAction.Craft: _guideHint.text = $"<b>Craft:</b> click a green tile for your {p.Faction.PrimaryBuilding}."; break;
                case TileAction.Ability:
                    if (_abilityChoiceList != null)
                    {
                        _guideHint.text = $"<b>{_ability.Name}:</b> choose one.";
                        for (int i = 0; i < _abilityChoiceList.Count; i++)
                        {
                            int opt = i;
                            var ob = GuideButton(_abilityChoiceList[i], FactionBody(p), () => SubmitAbility(opt));
                            RuinTheme.SetTintedFace(ob, FactionBody(p));
                            AttachChoiceHover(ob.gameObject, _ability.Id, i);
                        }
                    }
                    else
                        _guideHint.text = $"<b>{_ability.Name}:</b> {(_abilityHasFirst ? _ability.Prompt2 : _ability.Prompt1)} (Green tiles are legal.)";
                    break;
            }
            GuideButton("Cancel", RuinTheme.Ember, () => { ClearTileState(); RefreshTurnGuide(); });
        }

        private void ToggleMoveUnit(UnitInstance u, HexTileState tile, PlayerState p)
        {
            if (u.CannotMoveThisTurn) return;
            if (!_moveSelection.Remove(u.InstanceId)) _moveSelection.Add(u.InstanceId);
            RefreshTurnGuide();
        }

        /// <summary>The tiles to highlight for the current tile action (green).</summary>
        private List<HexCoord> GuideLegalTiles()
        {
            var p = _engine.Players[_engine.CurrentTurnPlayerIndex];
            int me = p.PlayerIndex;
            var board = _engine.Board.Values;
            switch (_tileAction)
            {
                case TileAction.MoveFrom:
                    return board.Where(t => t.Units.Any(u => u.OwnerPlayerIndex == me && !u.CannotMoveThisTurn && !NeverMoves(u))).Select(t => t.Coord).ToList();
                case TileAction.MoveTo:
                    // nothing ticked yet: no destinations (an empty list would mean "everyone" to the engine)
                    if (_moveSelection.Count == 0) return new List<HexCoord>();
                    return _engine.LegalMoveDestinations(_tileActionOrigin, _moveSelection.ToList());
                case TileAction.Battle:
                    return board.Where(t => t.Units.Any(u => u.OwnerPlayerIndex == me) &&
                        (t.Units.Any(u => u.OwnerPlayerIndex != me) || (t.Building != null && t.Building.OwnerPlayerIndex != me) ||
                         t.Tokens.Any(k => k.OwnerPlayerIndex != me && k.Type != TokenType.Coin) ||
                         (t.OverlayOwnerPlayerIndex >= 0 && t.OverlayOwnerPlayerIndex != me && t.Overlay != FactionOverlayTileType.FallenLeaf_Unflipped &&
                          t.Overlay != FactionOverlayTileType.CapybaraStream && t.Overlay != FactionOverlayTileType.Fire))).Select(t => t.Coord).ToList();
                case TileAction.Loot:
                    return board.Where(t => _engine.CanLootTile(t.Coord)).Select(t => t.Coord).ToList();
                case TileAction.Craft:
                    return _engine.LegalBuildingTiles(p);
                case TileAction.Ability:
                    if (_ability == null || _abilityChoiceList != null) return new List<HexCoord>();
                    return _engine.AbilityTargets(p, _ability.Id, _abilityHasFirst ? (HexCoord?)_abilityFirst : null);
            }
            return new List<HexCoord>();
        }

        /// <summary>Shows green tiles for whatever the guide (or a pending choice) is waiting on.</summary>
        private void RefreshGuideHighlights()
        {
            if (_boardRenderer == null || _engine == null || _engine.Players.Count == 0 || _engine.IsPreGame) return;
            List<HexCoord> legal = null;
            var picked = new List<HexCoord>();
            if (_engine.IsChoicePending)
            {
                var pc = _engine.PendingChoice;
                if (_engine.AllAtOnce && pc.Kind == "aao_withdraw") picked.Add(pc.Coord);   // the tile being settled, in gold
                else if (_engine.AllAtOnce && pc.Kind == "aao_loot" && ControlsSeat(pc.PlayerIndex))
                {
                    // the loot popup: ticked tiles in gold, the other lootable ones in green
                    legal = pc.Tiles.Where(t => !_engine.AaoLootSelected(t)).ToList();
                    picked.AddRange(pc.Tiles.Where(t => _engine.AaoLootSelected(t)));
                }
                else if (_engine.AllAtOnce && (pc.Kind == "aao_council" || pc.Kind == "aao_recruit")) picked.AddRange(pc.Tiles);
                else if (ControlsSeat(pc.PlayerIndex) && pc.Tiles.Count > 0) legal = pc.Tiles;
                else if (ControlsSeat(pc.PlayerIndex) && pc.UnitIds != null && pc.UnitIds.Count > 0)   // choices about units: green where those units stand
                    legal = _engine.Board.Values.Where(t => t.Units.Any(u => pc.UnitIds.Contains(u.InstanceId))).Select(t => t.Coord).ToList();
            }
            else if (_tileAction != TileAction.None && ControlsSeat(_engine.CurrentTurnPlayerIndex))
            {
                legal = GuideLegalTiles();
                if (_tileAction == TileAction.MoveTo) picked.Add(_tileActionOrigin);
                if (_tileAction == TileAction.Ability && _abilityHasFirst) picked.Add(_abilityFirst);
            }
            // Necrosis range indicator: every tile each Bloat's explosion would hit, in red.
            List<HexCoord> blast = null;
            if (_tileAction == TileAction.Ability && _ability != null && _ability.Id == "necrosis" && ControlsSeat(_engine.CurrentTurnPlayerIndex))
                blast = NecrosisBlastTiles(_engine.CurrentTurnPlayerIndex);
            if (legal != null || picked.Count > 0)
            {
                _boardRenderer.SetHighlights(legal, new Color(0.30f, 0.85f, 0.35f, 1f), picked, Palette.AuthorityGold, blast, new Color(0.90f, 0.25f, 0.25f, 1f));
                _guideHighlightsShown = true;
            }
            else if (_guideHighlightsShown)
            {
                _boardRenderer.SetHighlights(null, Color.clear, null, Color.clear);
                _guideHighlightsShown = false;
            }
        }

        /// <summary>The tiles a Bloat's explosion would hit: its own tile, plus the adjacent tiles with a Locket of Memory.</summary>
        private List<HexCoord> NecrosisBlastTiles(int seat)
        {
            var tiles = new List<HexCoord>();
            foreach (var t in _engine.Board.Values)
                foreach (var b in t.Units.Where(u => u.OwnerPlayerIndex == seat && u.Definition.Id == "the_bloat"))
                {
                    if (!tiles.Contains(t.Coord)) tiles.Add(t.Coord);
                    if (b.EquippedItems.Any(e => e.Id == "locket_of_memory"))
                        foreach (var n in t.Coord.GetNeighbors()) if (_engine.Board.ContainsKey(n) && !tiles.Contains(n)) tiles.Add(n);
                }
            return tiles;
        }

        private Button OptionHeader(string key, string label, string hexColor, bool available)
        {
            bool open = _guideExpanded == key;
            return GuideButton($"{(open ? "[-]" : "[+]")} <b>{label}</b>", Palette.FromHex(hexColor), () =>
            {
                _guideExpanded = open ? null : key;
                RefreshTurnGuide();
            }, 42f, available);
        }

        private static string Used(bool used) => used ? " (used)" : "";

        private void CancelTileAction() => ClearTileState();

        /// <summary>The Platy-Pope (Unyielding), the Chrysalis and the Ensnared never move with a Move action.</summary>
        private static bool NeverMoves(UnitInstance u) => u.Definition.Id == "platy_pope" || u.Definition.Id == "chrysalis" || u.Definition.Id == "ensnared";

        /// <summary>Board clicks while the guide is waiting for a tile. Returns true if the click was used.</summary>
        private bool HandleGuideTileClick(HexCoord coord)
        {
            if (HandleChoiceTileClick(coord)) return true;
            if (_tileAction == TileAction.None) return false;
            var p = _engine.Players[_engine.CurrentTurnPlayerIndex];
            switch (_tileAction)
            {
                case TileAction.MoveFrom:
                    if (!_engine.Board[coord].Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex && !NeverMoves(u))) return true;
                    _tileActionOrigin = coord;
                    _moveSelection.Clear();
                    // every unit there that can move starts ticked; untick the ones that stay
                    foreach (var u in _engine.Board[coord].Units.Where(u => u.OwnerPlayerIndex == p.PlayerIndex && !NeverMoves(u) && !u.CannotMoveThisTurn))
                        _moveSelection.Add(u.InstanceId);
                    _tileAction = TileAction.MoveTo;
                    RefreshTurnGuide();
                    return true;
                case TileAction.MoveTo:
                {
                    if (coord.Equals(_tileActionOrigin)) return true;
                    if (_moveSelection.Count == 0) { ShowLocalNotice("Tick the units you want to move first."); return true; }
                    var ids = _moveSelection.ToList();
                    var from = _tileActionOrigin;
                    ClearTileState();
                    _mpManager.Submit(GameCommand.MoveUnits(from, coord, ids));
                    return true;
                }
                case TileAction.Battle:
                {
                    var t = _engine.Board[coord];
                    var defenders = t.Units.Where(u => u.OwnerPlayerIndex != p.PlayerIndex).Select(u => u.OwnerPlayerIndex).Distinct().ToList();
                    ClearTileState();
                    if (defenders.Count > 1)
                    {
                        _battleDefenderChoices = defenders;
                        _battleTile = coord;
                        RefreshTurnGuide();
                    }
                    else _mpManager.Submit(GameCommand.Battle(coord));
                    return true;
                }
                case TileAction.Loot:
                    ClearTileState();
                    _mpManager.Submit(GameCommand.Loot(coord));
                    return true;
                case TileAction.Craft:
                    ClearTileState();
                    _mpManager.Submit(GameCommand.CraftBuilding(coord));
                    return true;
                case TileAction.Ability:
                {
                    if (_ability == null || _abilityChoiceList != null) return true;
                    var legal = _engine.AbilityTargets(p, _ability.Id, _abilityHasFirst ? (HexCoord?)_abilityFirst : null);
                    if (!legal.Contains(coord)) { ShowLocalNotice($"{_ability.Name}: pick one of the green tiles."); return true; }
                    if (!_abilityHasFirst)
                    {
                        _abilityFirst = coord;
                        _abilityHasFirst = true;
                        if (_ability.Target == AbilityTarget.TwoTiles) { RefreshTurnGuide(); return true; }
                    }
                    else _abilitySecond = coord;
                    FinishAbilityTargets();
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------
        // ACTIVITY FEED
        // ------------------------------------------------------------------

        private void RecordActivity(GameCommand cmd, bool ok)
        {
            if (_engine == null || _engine.Players.Count == 0) return;
            if (cmd.Seat >= 0 && cmd.Seat < _engine.Players.Count && (ok || cmd.Type == GameCommandType.Battle || cmd.Type == GameCommandType.BattleDecision))
            {
                string who = _engine.Players[cmd.Seat].DisplayName;
                string what = DescribeCommand(cmd);
                if (!string.IsNullOrEmpty(what))
                {
                    string when = _engine.IsPreGame || cmd.Type == GameCommandType.PickFaction || cmd.Type == GameCommandType.RollDice
                        ? "" : $" <color=#8899AA>({PhaseName(_lastSeenPhase).Replace(" Phase", "")})</color>";
                    AddActivity($"<b>{who}</b> {what}{when}");
                }
            }
            NoteTurnAndPhaseChanges();
        }

        private void NoteTurnAndPhaseChanges()
        {
            if (_engine == null || _engine.Players.Count == 0 || _engine.IsPreGame) { if (_engine != null) _lastSeenPhase = _engine.CurrentPhase; return; }
            if (_engine.CurrentTurnPlayerIndex != _lastSeenTurnPlayer)
            {
                var p = _engine.Players[_engine.CurrentTurnPlayerIndex];
                AddActivity($"<color=#F2B83B>Round {_engine.RoundNumber}, turn {_engine.TurnNumber}: {p.DisplayName}'s turn ({p.Faction.Name})</color>");
            }
            else if (_engine.CurrentPhase != _lastSeenPhase && _engine.CurrentPhase != TurnPhase.GameOver)
            {
                AddActivity($"<color=#8899AA>{_engine.Players[_engine.CurrentTurnPlayerIndex].DisplayName} moved to the {PhaseName(_engine.CurrentPhase)}</color>");
            }
            _lastSeenTurnPlayer = _engine.CurrentTurnPlayerIndex;
            _lastSeenPhase = _engine.CurrentPhase;
        }

        private string DescribeCommand(GameCommand cmd)
        {
            switch (cmd.Type)
            {
                case GameCommandType.RollDice:
                {
                    int s = cmd.Seat;
                    return s < _engine.PreGameLastDie1.Count && _engine.PreGameLastDie1[s] > 0
                        ? $"rolled {_engine.PreGameLastDie1[s]}"
                        : "rolled the dice";
                }
                case GameCommandType.PickFaction: return $"picked {_engine.Players[cmd.Seat].Faction?.Name}";
                case GameCommandType.BanVote: return "cast a ban vote";
                case GameCommandType.AdvancePhase: return $"ended the {PhaseName(_lastSeenPhase)}";
                case GameCommandType.Move: return $"moved units from ({cmd.A}, {cmd.B}) to ({cmd.C}, {cmd.D})";
                case GameCommandType.Battle: return $"started a battle at ({cmd.A}, {cmd.B})";
                case GameCommandType.Loot: return $"looted ({cmd.A}, {cmd.B})";
                case GameCommandType.Recruit: return "recruited";
                case GameCommandType.CraftBuilding: return $"built a {_engine.Players[cmd.Seat].Faction.PrimaryBuilding} at ({cmd.A}, {cmd.B})";
                case GameCommandType.Unearth: return "unearthed a relic";
                case GameCommandType.Assemble: return "assembled a relic";
                case GameCommandType.Disassemble: return "disassembled a relic";
                case GameCommandType.FactionAction:
                {
                    string id = (cmd.S ?? "").Split('#')[0];
                    var ab = _engine.GetFactionAbilities(_engine.Players[cmd.Seat]).FirstOrDefault(a => a.Id == id);
                    return $"used {(ab != null ? ab.Name : "a faction ability")}";
                }
                case GameCommandType.ResolveChoice: return "made a choice";
                case GameCommandType.CraftEquipment: return $"crafted {cmd.S.Replace('_', ' ')}";
                case GameCommandType.BuyTradedGood: return "bought a Traded Good from the Capybara Trader";
                case GameCommandType.BattleDecision: return cmd.A == 1 ? "used a card in the battle" : "passed on a battle card";
                case GameCommandType.SetupPlace: return $"picked tile ({cmd.A}, {cmd.B}) for setup";
                case GameCommandType.UseTableRelic:
                    return cmd.S == "abandoned_road" ? "used Rally for an extra Battle"
                         : $"used Ceremonial Bow and Arrow on {(cmd.A >= 0 && cmd.A < _engine.Players.Count ? _engine.Players[cmd.A].DisplayName : "another player")}";
            }
            return null;
        }

        private void AddActivity(string line)
        {
            _activityLines.Add(line);
            while (_activityLines.Count > 14) _activityLines.RemoveAt(0);
            if (_activityText != null) _activityText.text = "<b>ACTIVITY</b>\n" + string.Join("\n", _activityLines);
        }

        private void ResetActivity()
        {
            _activityLines.Clear();
            _lastSeenTurnPlayer = -1;
            _winShown = false;
            _guideExpanded = null;
            _tileAction = TileAction.None;
            if (_activityText != null) _activityText.text = "<b>ACTIVITY</b>";
        }

        // ------------------------------------------------------------------
        // WINNER
        // ------------------------------------------------------------------

        private void RefreshWinPopup()
        {
            if (_winModal == null || _engine == null) return;
            if (_engine.WinnerPlayerIndex < 0 || _engine.CurrentPhase != TurnPhase.GameOver)
            {
                if (_winShown && _engine.Players.Count == 0) _winModal.SetActive(false);
                return;
            }
            if (_winShown) return;
            _winShown = true;
            var w = _engine.Players[_engine.WinnerPlayerIndex];
            _winText.text = $"<size=40><b>{w.DisplayName} wins!</b></size>\n\n{w.Faction.Name} reached {w.Authority} Authority.";
            if (!ToolkitOn)   // the toolkit shows its scoreboard instead
            {
                _winModal.SetActive(true);
                _winModal.transform.SetAsLastSibling();
            }
            AddActivity($"<color=#F2B83B><b>{w.DisplayName} wins with {w.Authority} Authority!</b></color>");
        }
    }
}
