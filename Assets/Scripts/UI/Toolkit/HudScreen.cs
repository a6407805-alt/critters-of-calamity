using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Multiplayer;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>
    /// The main HUD over the board: top bar (crest, resources, Authority track, round), phase tracker, End Phase / End
    /// Turn, the notification stack, and the fanned hand of relic cards.
    /// </summary>
    internal class HudScreen
    {
        const int MaxNotifications = 4;
        const long NotificationLifeMs = 9000;

        readonly ToolkitUI _ui;
        readonly VisualElement _hud;
        readonly VisualElement _hand;
        readonly VisualElement _handPreview;
        readonly RelicCard _handPreviewCard;
        readonly VisualElement _notifications;
        readonly Label _factionName, _playerName, _round, _who, _endSub, _pileCap;
        readonly FactionCrest _crest;
        readonly AuthorityTrack _track;
        readonly PhaseTracker _phases;
        readonly Dictionary<ResourceType, ResourceCounter> _counters = new Dictionary<ResourceType, ResourceCounter>();
        readonly Button _btnEnd, _btnPhase, _btnTrader, _btnUndo, _btnActivity;
        readonly VisualElement _pileBoxes;
        string _pileKey;
        readonly VisualElement _opponents, _oppCard;
        string _oppKey;
        int _oppHover = -1;
        string _handKey;

        public bool IsVisible { get; private set; }

        public HudScreen(ToolkitUI ui, VisualElement root)
        {
            _ui = ui;
            _hud = root.Q("hud");
            _hand = root.Q("hand");
            _handPreview = root.Q("hand-preview");
            _handPreviewCard = new RelicCard();
            _handPreviewCard.pickingMode = PickingMode.Ignore;
            _handPreview?.Add(_handPreviewCard);
            _notifications = root.Q("notifications");
            _factionName = root.Q<Label>("faction-name");
            _playerName = root.Q<Label>("player-name");
            _round = root.Q<Label>("turn-round");
            _who = root.Q<Label>("turn-who");
            _endSub = root.Q<Label>("end-turn-sub");
            _pileBoxes = root.Q("pile-boxes");
            _opponents = root.Q("opponents");
            _oppCard = root.Q("opponent-card");

            _crest = new FactionCrest();
            _crest.SetSize("lg");
            root.Q("crest-host").Add(_crest);

            var res = root.Q("top-resources");
            foreach (var r in new[] { ResourceType.Wood, ResourceType.Stone, ResourceType.Gold, ResourceType.Charcoal, ResourceType.Rotten })
            {
                var c = new ResourceCounter(r.ToString().ToLowerInvariant(), r.ToString());
                _counters[r] = c;
                res.Add(c);
            }
            _pileCap = Ui.Text("", "top-bar__cap", "t-number");
            res.Add(_pileCap);

            _track = new AuthorityTrack();
            root.Q("track-host").Add(_track);

            _phases = new PhaseTracker();
            root.Q("phase-host").Add(_phases);

            root.Q<Button>("btn-board").clicked += () => _ui.Codex.Toggle("sheet");   // the faction book: your sheet, the factions, relics and rules
            root.Q<Button>("btn-relics").clicked += () => _ui.Crafting.Open();
            _btnTrader = root.Q<Button>("btn-trader");
            _btnTrader.clicked += () => _ui.Hud.ToolkitToggleTrader();
            _btnActivity = root.Q<Button>("btn-activity");
            _btnActivity.clicked += () => { _ui.Hud.ToolkitToggleActivity(); _btnActivity.EnableInClassList("is-on", _ui.Hud.ToolkitActivityExpanded); };
            root.Q<Button>("btn-overview").clicked += () => { if (_ui.Board != null) _ui.Board.ResetCameraToOverview(); };
            root.Q<Button>("btn-settings").clicked += () => _ui.Hud.ToolkitOpenSettings();
            _btnEnd = root.Q<Button>("btn-end-turn");
            _btnEnd.clicked += () => { if (_ui.CanAct && NotDoubleClick()) _ui.Hud.ToolkitEndTurn(); };
            _btnUndo = root.Q<Button>("btn-undo");
            _btnUndo.clicked += () => _ui.Session.RequestUndo();
            _btnPhase = root.Q<Button>("btn-next-phase");
            _btnPhase.clicked += () =>
            {
                if (!_ui.CanAct || !NotDoubleClick()) return;
                var en = _ui.Engine;
                // All At Once Strategy: after an ability this button ends the go; otherwise it passes for the round (End Turn asks first)
                if (en != null && en.AaoCanEndGo) _ui.Session.Submit(GameCommand.Make(GameCommandType.AaoEndGo));
                else if (en != null && en.AllAtOnce && en.AaoStep == CrittersGameEngine.AllAtOnceStep.Maneuver) _ui.Hud.ToolkitEndTurn();
                else _ui.Session.Submit(GameCommand.Make(GameCommandType.AdvancePhase));
            };

            SetVisible(false);
        }

        public void SetVisible(bool v)
        {
            IsVisible = v;
            Ui.Hide(_hud, !v);
        }

        public void Refresh(CrittersGameEngine e, PlayerState p)
        {
            // identity
            _crest.SetFaction(p.Faction);
            _factionName.text = p.Faction.Name;
            _factionName.EnableInClassList("is-long", p.Faction.Name.Length > 18);
            _playerName.text = p.DisplayName;
            Ui.SwapClass(_playerName, "faction--", Ui.FactionSlug(p.Faction.Id));

            // resources (Charcoal only for the Squirrels, the one faction that uses it)
            foreach (var kv in _counters)
            {
                int n = p.ResourcePile.Count(r => r == kv.Key);
                if (n != kv.Value.Value) kv.Value.SetValue(n, true);   // retargets a count already running
            }
            Ui.Hide(_counters[ResourceType.Charcoal], p.Faction.Id != FactionId.FirestartingSquirrels);
            Ui.Hide(_counters[ResourceType.Rotten], !p.ResourcePile.Contains(ResourceType.Rotten));   // Toadstool Apothecaries' Rotten Resources
            _counters[ResourceType.Rotten].tooltip = "Rotten Resources (Toadstool Apothecaries): they can't be spent and count toward your resource limit. Discard them at the end of your turn when you're over the limit.";
            int myGold = p.ResourcePile.Count(r => r == ResourceType.Gold);
            _pileCap.text = p.Faction.Id == FactionId.GoatCabal ? $"{p.ResourcePile.Count - myGold}/6, Gold {myGold}/10" : $"{p.ResourcePile.Count}/{CrittersGameEngine.ResourceCap(p)}";
            _pileCap.tooltip = p.Faction.Id == FactionId.GoatCabal ? "Resource cap: 6 resources plus up to 10 Gold (Kleptomancy)."
                             : p.Faction.Id == FactionId.Necromouser ? $"Resource cap: {CrittersGameEngine.ResourceCap(p)} (the Necromouser keeps 2 more than other factions)."
                             : $"Resource cap: {CrittersGameEngine.ResourceCap(p)}.";

            // the Authority track
            _track.Bind(e.Players.Where(x => x.Faction != null).Select(x => new AuthorityTrack.Entry
            {
                Faction = x.Faction, Authority = x.Authority, IsViewer = x == p, PlayerName = x.DisplayName
            }).ToList());

            // round, whose turn, phase
            var current = e.Players[e.CurrentTurnPlayerIndex];
            _round.text = $"Round {e.RoundNumber} · Turn {e.TurnNumber}";
            _who.text = current == p ? "Your turn" : $"{current.DisplayName}'s turn";
            bool aaoManeuver = e.AllAtOnce && e.AaoStep == CrittersGameEngine.AllAtOnceStep.Maneuver;
            bool aaoBattle = e.AllAtOnce && e.AaoStep == CrittersGameEngine.AllAtOnceStep.Battle;
            if (e.AllAtOnce)
            {
                _round.text = $"All At Once · Round {e.RoundNumber} · {e.AaoPhaseName()}";
                if (aaoManeuver) _who.text = current == p ? "Your go" : $"{current.DisplayName}'s go";
                if (aaoBattle) _who.text = "Battles";
                _round.tooltip = e.AaoStatusLine();
                _phases.Configure(AaoPhases);
                _phases.SetIndex(AaoIndex(e), AaoDetail(e));
            }
            else _phases.SetPhase(e.CurrentPhase, PhaseDetail(e));

            // End Phase / End Turn
            bool can = _ui.CanAct && !aaoBattle;
            _btnEnd.SetEnabled(can);
            _btnPhase.SetEnabled(can);
            var session = _ui.Session;
            _btnUndo.SetEnabled(session != null && session.CanUndo(session.UndoSeat, out _));
            _btnEnd.EnableInClassList("is-urgent", can && e.CurrentPhase == TurnPhase.MainPhase && e.MainPhaseActionsRemaining <= 0 && e.FreeMoveActions <= 0);
            _btnPhase.text = e.CurrentPhase == TurnPhase.MainPhase ? "End Main phase" : $"End {Ui.PhaseName(e.CurrentPhase)} phase";
            if (e.AllAtOnce && e.AaoStep == CrittersGameEngine.AllAtOnceStep.Develop)
                _btnPhase.text = e.CurrentPhase == TurnPhase.DrawPhase ? "End Excavation phase" : "End Preparation phase";
            if (aaoManeuver) _btnPhase.text = e.AaoCanEndGo ? "End my go" : "Pass for the round";
            Ui.Hide(_btnPhase, e.CurrentPhase == TurnPhase.EndPhase || e.CurrentPhase == TurnPhase.GameOver);
            _endSub.text = _ui.Previewing ? "preview" : can ? "finish the rest of your turn" : $"waiting for {current.DisplayName}";
            if (e.AllAtOnce && can && !_ui.Previewing)
                _endSub.text = aaoManeuver ? "pass for the rest of the round"
                             : e.AaoStep == CrittersGameEngine.AllAtOnceStep.Develop ? "finish excavating and preparing" : "finish your End phase";
            if (aaoBattle) _endSub.text = "the Battle phase";

            Ui.Hide(_btnTrader, !_ui.Hud.ToolkitTraderAvailable);
            Ui.Hide(_notifications, _ui.Hud.ToolkitActivityExpanded);
            _btnActivity.EnableInClassList("is-on", _ui.Hud.ToolkitActivityExpanded);

            RefreshPileBoxes(e);
            RefreshOpponents(e, p);
            RefreshHand(p);
        }

        float _lastEndClick = -10f;
        /// <summary>The phase and turn buttons ignore a second click right after the first (a double click would end two phases).</summary>
        bool NotDoubleClick()
        {
            if (Time.unscaledTime - _lastEndClick < 0.6f) return false;
            _lastEndClick = Time.unscaledTime;
            return true;
        }

        /// <summary>Where a resource counter sits on screen (the disassemble animation flies resources to it).</summary>
        public Rect? CounterRect(ResourceType r) =>
            _counters.TryGetValue(r, out var c) && c.resolvedStyle.display != DisplayStyle.None ? c.worldBound : (Rect?)null;

        /// <summary>The portrait strip: a crest for every other player; hovering one shows their details.</summary>
        void RefreshOpponents(CrittersGameEngine e, PlayerState viewer)
        {
            if (_opponents == null) return;
            var others = e.Players.Where(x => x != viewer && x.Faction != null).ToList();
            // rebuilt only when the seats change; the turn highlight is just a class, so the chips never jump under the mouse
            string key = string.Join("|", others.Select(x => $"{x.PlayerIndex}:{x.Faction.Id}"));
            if (key != _oppKey)
            {
                _oppKey = key;
                _oppHover = -1;
                if (_oppCard != null) Ui.Hide(_oppCard, true);
                _opponents.Clear();
                foreach (var x in others)
                {
                    int seat = x.PlayerIndex;
                    var chip = Ui.El("opp-chip");
                    chip.userData = seat;
                    chip.tooltip = "";
                    var crest = new FactionCrest();
                    crest.SetSize("sm");
                    crest.SetFaction(x.Faction);
                    crest.pickingMode = PickingMode.Ignore;
                    chip.Add(crest);
                    foreach (var el in chip.Query<VisualElement>().ToList()) if (el != chip) el.pickingMode = PickingMode.Ignore;
                    chip.RegisterCallback<PointerEnterEvent>(_ => { _oppHover = seat; ShowOpponentCard(chip, seat); });
                    chip.RegisterCallback<PointerLeaveEvent>(_ => { if (_oppHover == seat) { _oppHover = -1; Ui.Hide(_oppCard, true); } });
                    chip.RegisterCallback<ClickEvent>(_ => { var fx = _ui.Engine?.Players[seat].Faction; if (fx != null) _ui.Codex.Open("f:" + (int)fx.Id); });
                    // how much of each resource they hold, as mini pictures beside the crest
                    var res = Ui.El("opp-chip__res");
                    res.name = "res";
                    res.pickingMode = PickingMode.Ignore;
                    chip.Add(res);
                    _opponents.Add(chip);
                }
            }
            foreach (var chip in _opponents.Children())
                if (chip.userData is int st)
                {
                    chip.EnableInClassList("is-turn", e.CurrentTurnPlayerIndex == st);
                    FillChipResources(chip.Q("res"), e.Players[st]);
                }
            // keep an open card current as the numbers change
            if (_oppHover >= 0 && _oppCard != null && !_oppCard.ClassListContains("is-hidden")) FillOpponentCard(e, _oppHover);
        }

        static readonly Dictionary<ResourceType, Texture2D> _resIcons = new Dictionary<ResourceType, Texture2D>();

        /// <summary>An opponent's resources beside their crest: Wood, Stone and Gold always, Charcoal and Rotten when they hold some.</summary>
        static void FillChipResources(VisualElement box, PlayerState x)
        {
            if (box == null || x == null) return;
            box.Clear();
            foreach (var rt in new[] { ResourceType.Wood, ResourceType.Stone, ResourceType.Gold, ResourceType.Charcoal, ResourceType.Rotten })
            {
                int n = x.ResourcePile.Count(r => r == rt);
                if (n == 0 && (rt == ResourceType.Charcoal || rt == ResourceType.Rotten)) continue;
                if (!_resIcons.TryGetValue(rt, out var tex) || tex == null)
                    _resIcons[rt] = tex = Resources.Load<Texture2D>("UIToolkit/Textures/icon_" + rt.ToString().ToLowerInvariant());
                var item = Ui.El("opp-chip__resitem", n == 0 ? "is-zero" : "");
                var icon = Ui.El("opp-chip__resicon");
                if (tex != null) icon.style.backgroundImage = new StyleBackground(tex);
                item.Add(icon);
                item.Add(Ui.Text(n.ToString(), "opp-chip__resnum"));
                item.tooltip = $"{n} {rt}";
                foreach (var el in new VisualElement[] { item, icon }) el.pickingMode = PickingMode.Ignore;
                box.Add(item);
            }
        }

        /// <summary>Debug (F2): show the next opponent's hover card as if its crest were hovered; past the last, hide it.</summary>
        internal void DebugCycleOpponentCard()
        {
            var chips = _opponents?.Children().ToList();
            if (chips == null || chips.Count == 0) return;
            int idx = chips.FindIndex(c => c.userData is int st && st == _oppHover);
            if (idx + 1 >= chips.Count) { _oppHover = -1; Ui.Hide(_oppCard, true); return; }
            var chip = chips[idx + 1];
            _oppHover = (int)chip.userData;
            ShowOpponentCard(chip, _oppHover);
        }

        /// <summary>True while an opponent's hover card is showing (the toolkit panel is raised above the uGUI panels then).</summary>
        internal bool OpponentCardOpen => _oppHover >= 0 && _oppCard != null && !_oppCard.ClassListContains("is-hidden");

        void ShowOpponentCard(VisualElement chip, int seat)
        {
            var e = _ui.Engine;
            if (_oppCard == null || e == null || seat >= e.Players.Count) return;
            FillOpponentCard(e, seat);
            var local = _hud.WorldToLocal(new Vector2(chip.worldBound.center.x, chip.worldBound.yMax));
            float w = 330f, maxLeft = Mathf.Max(0f, _hud.layout.width - w - 8f);
            _oppCard.style.left = Mathf.Clamp(local.x - w * 0.5f, 8f, maxLeft);
            _oppCard.style.top = local.y + 6f;
            Ui.Hide(_oppCard, false);
            _oppCard.BringToFront();
        }

        void FillOpponentCard(CrittersGameEngine e, int seat)
        {
            var x = e.Players[seat];
            if (x.Faction == null) return;
            _oppCard.Clear();
            var head = Ui.El("opponent-card__head");
            var crest = new FactionCrest(); crest.SetSize("md"); crest.SetFaction(x.Faction);
            head.Add(crest);
            var names = Ui.El("opponent-card__names");
            names.Add(Ui.Text(x.Faction.Name, "opponent-card__faction", "t-display-heavy"));
            var tag = Ui.Text(x.DisplayName + (e.CurrentTurnPlayerIndex == seat ? " (their turn)" : ""), "opponent-card__player", "player-tag");
            Ui.SwapClass(tag, "faction--", Ui.FactionSlug(x.Faction.Id));
            names.Add(tag);
            head.Add(names);
            _oppCard.Add(head);

            void Row(string label, string value)
            {
                var row = Ui.El("opponent-card__row");
                row.Add(Ui.Text(label, "opponent-card__label"));
                row.Add(Ui.Text(value, "opponent-card__value", "t-number"));
                _oppCard.Add(row);
            }
            Row("Authority", $"{x.Authority} / {AuthorityTrack.Goal}");
            var parts = new List<string>();
            foreach (var rt in new[] { ResourceType.Wood, ResourceType.Stone, ResourceType.Gold, ResourceType.Charcoal, ResourceType.Rotten })
            {
                int n = x.ResourcePile.Count(r => r == rt);
                if (n > 0 || (rt != ResourceType.Charcoal && rt != ResourceType.Rotten)) parts.Add($"{n} {rt}");
            }
            if (x.Faction.Id == FactionId.GoatCabal)
            {
                int gold = x.ResourcePile.Count(r => r == ResourceType.Gold);
                Row("Resources", $"{x.ResourcePile.Count - gold} / 6");
                Row("Gold (Kleptomancy)", $"{gold} / 10");
            }
            else Row("Resources", $"{x.ResourcePile.Count} / {CrittersGameEngine.ResourceCap(x)}");
            if (x.Faction.Id == FactionId.GoatCabal)
                _oppCard.Add(Ui.Text("Resource cap: 6 resources plus up to 10 Gold. Extra goes back at the end of their turn.", "opponent-card__line"));
            else if (x.Faction.Id == FactionId.Necromouser)
                _oppCard.Add(Ui.Text($"Resource cap: {CrittersGameEngine.ResourceCap(x)} (the Necromouser keeps 2 more than other factions). Extra goes back at the end of their turn.", "opponent-card__line"));
            _oppCard.Add(Ui.Text(string.Join(", ", parts), "opponent-card__line"));
            Row("Relic cards in hand", x.RelicHand.Count.ToString());
            var crafted = _ui.Hud.ToolkitCraftedCards(x);
            Row("Crafted relics", crafted.Count.ToString());
            if (crafted.Count > 0)
                _oppCard.Add(Ui.Text(string.Join(", ", crafted.GroupBy(c => c.Name).Select(g => g.Count() > 1 ? $"{g.Key} x{g.Count()}" : g.Key)), "opponent-card__line"));
            string meters = System.Text.RegularExpressions.Regex.Replace(_ui.Hud.ToolkitMeterSummary(x) ?? "", "<.*?>", "").Trim();
            if (meters.Length > 0 && !meters.StartsWith("Difficulty"))
            {
                _oppCard.Add(Ui.Text("Faction", "opponent-card__section", "t-strong"));
                foreach (var line in meters.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Take(4))
                    _oppCard.Add(Ui.Text(line, "opponent-card__line"));
            }
            var subs = CrittersGameEngine.SubservienceText(x);
            if (subs != null) _oppCard.Add(Ui.Text(subs, "opponent-card__line", "opponent-card__restriction"));
            _oppCard.Add(Ui.Text("Click to open their page in the faction book.", "opponent-card__section"));
        }

        /// <summary>A box for each Goat Cabal's Purgatory, each Necromouser's dead units, each Toads' Foraging Bag and the Papacy's Crusade (turns left), for everyone to see.</summary>
        void RefreshPileBoxes(CrittersGameEngine e)
        {
            if (_pileBoxes == null) return;
            var rows = new List<(string label, string sub, int n, string kind, string effect)>();
            int goats = e.Players.Count(x => x.Faction != null && x.Faction.Id == FactionId.GoatCabal);
            int mice = e.Players.Count(x => x.Faction != null && x.Faction.Id == FactionId.Necromouser);
            int toads = e.Players.Count(x => x.Faction != null && x.Faction.Id == FactionId.ToadstoolApothecaries);
            foreach (var x in e.Players)
            {
                if (x.Faction == null) continue;
                if (x.Faction.Id == FactionId.GoatCabal)
                    rows.Add(("Purgatory", (goats > 1 ? x.DisplayName + ": " : "") + "Goats purged", x.GoatPurged, "purgatory", null));
                else if (x.Faction.Id == FactionId.Necromouser)
                    rows.Add(("The Cauldron", (mice > 1 ? x.DisplayName + ": " : "") + "dead units brewing", x.NecromouserCauldronDeadCount, "cauldron", null));
                else if (x.Faction.Id == FactionId.ToadstoolApothecaries)
                    rows.Add(("Foraging Bag", (toads > 1 ? x.DisplayName + ": " : "") + "mushrooms for potions", x.ForagingBag, "foraging", null));
                else if (x.Faction.Id == FactionId.PlatypusPapacy && (x.CrusadeActive || x.CrusadeTurnsRemaining > 0))
                {
                    int turns = x.CrusadeActive ? x.CrusadeTurnsRemaining + 1 : x.CrusadeTurnsRemaining;
                    // what the Crusade does, so nobody has to open the Papacy board to find out
                    string effect = "Crusaders +1 Attack. +1 Authority for removing an enemy building, token or special unit. +1 Faith per battle won."
                        + (x.PlatyPopeLevel >= 2 ? " Each enemy unit a Crusader removes gives 1 Authority." : "");
                    rows.Add(("Crusade!", x.CrusadeActive ? "turns left" : "starts next turn", turns, "crusade", effect));
                }
            }
            string key = string.Join("|", rows.Select(r => r.label + r.sub + r.n + r.effect));
            if (key == _pileKey) return;
            _pileKey = key;
            _pileBoxes.Clear();
            foreach (var r in rows)
            {
                var box = Ui.El("pile-box");
                box.AddToClassList("pile-box--" + r.kind);
                box.pickingMode = PickingMode.Ignore;
                var col = Ui.El("pile-box__text");
                col.pickingMode = PickingMode.Ignore;
                col.Add(Ui.Text(r.label, "pile-box__label", "t-strong"));
                col.Add(Ui.Text(r.sub, "pile-box__sub"));
                if (r.effect != null) col.Add(Ui.Text(r.effect, "pile-box__effect"));
                box.Add(col);
                box.Add(Ui.Text(r.n.ToString(), "pile-box__count", "t-number"));
                _pileBoxes.Add(box);
            }
            Ui.Hide(_pileBoxes, rows.Count == 0);
        }

        static readonly string[] AaoPhases = { "Excavation", "Preparation", "Strategy", "Battle", "End" };

        static int AaoIndex(CrittersGameEngine e)
        {
            switch (e.AaoStep)
            {
                case CrittersGameEngine.AllAtOnceStep.Develop: return e.CurrentPhase == TurnPhase.DrawPhase ? 0 : e.CurrentPhase == TurnPhase.ExcavationPhase ? 1 : 2;
                case CrittersGameEngine.AllAtOnceStep.Maneuver: return 2;
                case CrittersGameEngine.AllAtOnceStep.Battle: return 3;
                default: return 4;
            }
        }

        static string AaoDetail(CrittersGameEngine e)
        {
            switch (AaoIndex(e))
            {
                case 0: return "loot, then pick a relic";
                case 1:
                    int crafts = (e.UsedFactionCraftThisTurn ? 0 : 1) + (e.UsedAssembleThisTurn ? 0 : 1) + (e.UsedDisassembleThisTurn ? 0 : 1);
                    return (e.AaoCanRecruit ? "recruit, " : "") + $"{crafts} of 3 crafts left";
                case 2:
                    int m = Mathf.Max(0, e.MainPhaseActionsRemaining), ab = e.AaoAbilitiesLeft(e.CurrentTurnPlayerIndex);
                    return $"{m} moves, {ab} abilities left";
                case 3: return $"{e.AaoToSettle.Count} to settle";
                default: return "scoring and cleanup";
            }
        }

        static string PhaseDetail(CrittersGameEngine e)
        {
            switch (e.CurrentPhase)
            {
                case TurnPhase.DrawPhase: return e.AllAtOnce ? "pick a relic card and loot" : "draw a relic card";
                case TurnPhase.ExcavationPhase:
                    int left = (e.UsedUnearthThisTurn ? 0 : 1) + (e.UsedFactionCraftThisTurn ? 0 : 1) + (e.UsedAssembleThisTurn ? 0 : 1) + (e.UsedDisassembleThisTurn ? 0 : 1);
                    return $"{left} of {(e.AllAtOnce ? 3 : 4)} actions left";
                case TurnPhase.MainPhase:
                    int a = Mathf.Max(0, e.MainPhaseActionsRemaining);
                    return $"{a} of {e.MainActionsPerTurn} action{(a == 1 ? "" : "s")} left";
                case TurnPhase.EndPhase: return "scoring and cleanup";
            }
            return "";
        }

        void RefreshHand(PlayerState p)
        {
            var crafted = _ui.Hud.ToolkitCraftedCards(p);
            string key = string.Join(",", p.RelicHand.Select(c => c.Id)) + "|" + string.Join(",", crafted.Select(c => c.Id));
            if (key == _handKey) return;
            _handKey = key;
            BuildHand(p, crafted, false);
        }

        void BuildHand(PlayerState p, List<RelicCardDef> crafted, bool dealing)
        {
            HideHandPreview();
            _hand.Clear();
            var cards = p.RelicHand.Select(c => (c, false)).Concat(crafted.Select(c => (c, true))).ToList();
            int n = cards.Count;
            for (int i = 0; i < n; i++)
            {
                var (card, isCrafted) = cards[i];
                var rc = new RelicCard();
                rc.Bind(card, isCrafted, "");   // costs are on the card art and in the Relics screen
                rc.AddToClassList("hand-card");
                if (i == 0) rc.AddToClassList("is-first");
                int k = Mathf.RoundToInt(i - (n - 1) / 2f);
                k = Mathf.Clamp(k, -6, 6);
                rc.AddToClassList("fan--" + (k < 0 ? "m" + (-k) : "p" + k));
                if (dealing) rc.AddToClassList("deal-delay--" + Mathf.Min(i, 11));
                rc.Clicked += _ => { HideHandPreview(); _ui.Crafting.Open(); };
                rc.RegisterCallback<PointerEnterEvent>(_ => ShowHandPreview(rc));
                rc.RegisterCallback<PointerLeaveEvent>(_ => HideHandPreview());
                _hand.Add(rc);
            }
        }

        /// <summary>Hovering a hand card shows it full size above the hand.</summary>
        void ShowHandPreview(RelicCard rc)
        {
            if (_handPreview == null || rc.Card == null) return;
            _handPreviewCard.Bind(rc.Card, rc.Crafted, "");
            Ui.Hide(_handPreview, false);
            var parent = _handPreview.parent;
            if (parent == null) return;
            // centred over the hovered card, kept on screen
            float cx = parent.WorldToLocal(rc.worldBound.center).x;
            float w = 300f, max = parent.layout.width - w - 12f;
            _handPreview.style.left = Mathf.Clamp(cx - w / 2f, 12f, Mathf.Max(12f, max));
        }

        void HideHandPreview()
        {
            if (_handPreview != null) Ui.Hide(_handPreview, true);
        }

        /// <summary>
        /// The turn-start reveal: the top bar drops in, the phase tracker sweeps left to right, the resources tick up
        /// from zero and the hand is dealt in, card by card. Everything else in the UI stays under 400 ms.
        /// </summary>
        public void Reveal(CrittersGameEngine e, PlayerState p, bool firstTurn)
        {
            _hud.AddToClassList("is-prep");
            _hand.AddToClassList("is-prep");
            BuildHand(p, _ui.Hud.ToolkitCraftedCards(p), true);
            _phases.Sweep();
            _hud.schedule.Execute(() =>
            {
                _hud.RemoveFromClassList("is-prep");
                _hand.RemoveFromClassList("is-prep");
                foreach (var kv in _counters) kv.Value.TickFromZero(p.ResourcePile.Count(r => r == kv.Key));
            }).StartingIn(40);
            // drop the stagger once the deal is over, so hovering the hand reacts at once
            _hud.schedule.Execute(() =>
            {
                foreach (var c in _hand.Children())
                    foreach (var cls in c.GetClasses().Where(x => x.StartsWith("deal-delay--")).ToList()) c.RemoveFromClassList(cls);
            }).StartingIn(1400);
        }

        public void Notify(string kind, string title, string body)
        {
            var item = new NotificationItem(kind, title, body);
            _notifications.Add(item);
            item.Enter();
            var live = _notifications.Children().Where(c => !c.ClassListContains("is-leaving")).ToList();
            for (int i = 0; i < live.Count - MaxNotifications; i++) (live[i] as NotificationItem)?.Dismiss();
            item.schedule.Execute(item.Dismiss).StartingIn(NotificationLifeMs);
        }

        public void ClearNotifications() => _notifications.Clear();
    }
}
