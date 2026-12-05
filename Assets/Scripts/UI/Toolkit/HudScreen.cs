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
    /// Turn, the notification stack, the fanned hand of relic cards and the tile tooltip.
    /// </summary>
    internal class HudScreen
    {
        const int MaxNotifications = 4;
        const long NotificationLifeMs = 9000;

        readonly ToolkitUI _ui;
        readonly VisualElement _hud;
        readonly VisualElement _hand;
        readonly VisualElement _notifications;
        readonly VisualElement _tooltip;
        readonly Label _factionName, _playerName, _round, _who, _tileTitle, _tileBody, _endSub, _pileCap;
        readonly FactionCrest _crest;
        readonly AuthorityTrack _track;
        readonly PhaseTracker _phases;
        readonly Dictionary<ResourceType, ResourceCounter> _counters = new Dictionary<ResourceType, ResourceCounter>();
        readonly Button _btnEnd, _btnPhase, _btnTrader;
        string _handKey;
        HexCoord? _tooltipHex;

        public bool IsVisible { get; private set; }

        public HudScreen(ToolkitUI ui, VisualElement root)
        {
            _ui = ui;
            _hud = root.Q("hud");
            _hand = root.Q("hand");
            _notifications = root.Q("notifications");
            _tooltip = root.Q("tile-tooltip");
            _factionName = root.Q<Label>("faction-name");
            _playerName = root.Q<Label>("player-name");
            _round = root.Q<Label>("turn-round");
            _who = root.Q<Label>("turn-who");
            _tileTitle = root.Q<Label>("tile-title");
            _tileBody = root.Q<Label>("tile-body");
            _endSub = root.Q<Label>("end-turn-sub");

            _crest = new FactionCrest();
            _crest.SetSize("lg");
            root.Q("crest-host").Add(_crest);

            var res = root.Q("top-resources");
            foreach (var r in new[] { ResourceType.Wood, ResourceType.Stone, ResourceType.Gold, ResourceType.Charcoal })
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

            root.Q<Button>("btn-board").clicked += () => _ui.BoardView.Toggle();
            root.Q<Button>("btn-relics").clicked += () => _ui.Crafting.Open();
            _btnTrader = root.Q<Button>("btn-trader");
            _btnTrader.clicked += () => _ui.Hud.ToolkitToggleTrader();
            root.Q<Button>("btn-factions").clicked += () => _ui.Hud.ToolkitOpenFactions();
            root.Q<Button>("btn-overview").clicked += () => { if (_ui.Board != null) _ui.Board.ResetCameraToOverview(); };
            root.Q<Button>("btn-settings").clicked += () => _ui.Hud.ToolkitOpenSettings();
            _btnEnd = root.Q<Button>("btn-end-turn");
            _btnEnd.clicked += () => { if (_ui.CanAct) _ui.Hud.ToolkitEndTurn(); };
            _btnPhase = root.Q<Button>("btn-next-phase");
            _btnPhase.clicked += () => { if (_ui.CanAct) _ui.Session.Submit(GameCommand.Make(GameCommandType.AdvancePhase)); };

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
                if (!kv.Value.ClassListContains("is-ticking")) kv.Value.SetValue(n, n != kv.Value.Value);
            }
            Ui.Hide(_counters[ResourceType.Charcoal], p.Faction.Id != FactionId.FirestartingSquirrels);
            _pileCap.text = p.Faction.Id == FactionId.GoatCabal ? "" : $"{p.ResourcePile.Count}/{CrittersGameEngine.ResourceCap(p)}";

            // the Authority track
            _track.Bind(e.Players.Where(x => x.Faction != null).Select(x => new AuthorityTrack.Entry
            {
                Faction = x.Faction, Authority = x.Authority, IsViewer = x == p
            }).ToList());

            // round, whose turn, phase
            var current = e.Players[e.CurrentTurnPlayerIndex];
            _round.text = $"Round {e.RoundNumber} · Turn {e.TurnNumber}";
            _who.text = current == p ? "Your turn" : $"{current.DisplayName}'s turn";
            _phases.SetPhase(e.CurrentPhase, PhaseDetail(e));

            // End Phase / End Turn
            bool can = _ui.CanAct;
            _btnEnd.SetEnabled(can);
            _btnPhase.SetEnabled(can);
            _btnEnd.EnableInClassList("is-urgent", can && e.CurrentPhase == TurnPhase.MainPhase && e.MainPhaseActionsRemaining <= 0);
            _btnPhase.text = e.CurrentPhase == TurnPhase.MainPhase ? "End Main phase" : $"End {Ui.PhaseName(e.CurrentPhase)} phase";
            Ui.Hide(_btnPhase, e.CurrentPhase == TurnPhase.EndPhase || e.CurrentPhase == TurnPhase.GameOver);
            _endSub.text = _ui.Previewing ? "preview" : can ? "finish the rest of your turn" : $"waiting for {current.DisplayName}";

            Ui.Hide(_btnTrader, !_ui.Hud.ToolkitTraderAvailable);
            Ui.Hide(_notifications, _ui.Hud.ToolkitActivityExpanded);

            RefreshHand(p);
        }

        static string PhaseDetail(CrittersGameEngine e)
        {
            switch (e.CurrentPhase)
            {
                case TurnPhase.DrawPhase: return "draw a relic card";
                case TurnPhase.ExcavationPhase:
                    int left = (e.UsedUnearthThisTurn ? 0 : 1) + (e.UsedFactionCraftThisTurn ? 0 : 1) + (e.UsedAssembleThisTurn ? 0 : 1) + (e.UsedDisassembleThisTurn ? 0 : 1);
                    return $"{left} of 4 actions left";
                case TurnPhase.MainPhase:
                    int a = Mathf.Max(0, e.MainPhaseActionsRemaining);
                    return $"{a} of 3 action{(a == 1 ? "" : "s")} left";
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
                rc.Clicked += _ => _ui.Crafting.Open();
                _hand.Add(rc);
            }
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

        /// <summary>Shows what's on the tile under the mouse: terrain, owner, buildings, tokens and units.</summary>
        public void UpdateTooltip(CrittersGameEngine e, HexCoord? hex)
        {
            if (hex.Equals(_tooltipHex)) return;
            _tooltipHex = hex;
            if (!hex.HasValue || !e.Board.TryGetValue(hex.Value, out var t)) { Ui.Hide(_tooltip, true); return; }

            _tileTitle.text = $"Tile {t.Coord} · {t.EffectiveTerrain}" + (t.IsBoardEdge ? " (coast)" : "");
            var sb = new StringBuilder();
            int owner = t.Building != null ? t.Building.OwnerPlayerIndex : t.OverlayOwnerPlayerIndex;
            if (owner >= 0 && owner < e.Players.Count && e.Players[owner].Faction != null)
                sb.AppendLine($"Held by {e.Players[owner].DisplayName} ({e.Players[owner].Faction.Name})");
            if (t.Overlay != FactionOverlayTileType.None) sb.AppendLine($"Faction tile: {OverlayName(t.Overlay)}");
            if (t.Building != null) sb.AppendLine($"Building: {t.Building.Type}");
            if (t.Tokens.Count > 0) sb.AppendLine("Tokens: " + string.Join(", ", t.Tokens.Select(k => k.Type.ToString())));
            if (t.Units.Count == 0) sb.AppendLine("No units.");
            foreach (var grp in t.Units.GroupBy(u => u.OwnerPlayerIndex))
            {
                var pl = e.Players[grp.Key];
                sb.AppendLine($"{pl.DisplayName}: " + string.Join(", ", grp.GroupBy(u => u.Definition.Name).Select(g => (g.Count() > 1 ? $"{g.Count()} " : "") + g.Key)));
            }
            if (t.LootedThisTurn) sb.AppendLine("Already looted this turn.");
            _tileBody.text = sb.ToString().TrimEnd();
            Ui.Hide(_tooltip, false);
        }

        /// <summary>A readable name for a faction tile; a facedown Miasma Tile stays facedown.</summary>
        static string OverlayName(FactionOverlayTileType o)
        {
            string s = o.ToString();
            if (s == "Miasma_Hidden") return "Miasma Tile (facedown)";
            return s.Replace("_", " ");
        }
    }
}
