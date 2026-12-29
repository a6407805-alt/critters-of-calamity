using System.Collections.Generic;
using System.Linq;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    /// <summary>
    /// All At Once (experimental mode, since 0.9.0), after the round of Seas of Calamity. Every round has three steps:
    /// 1. Develop: each player in turn does their Draw and Excavation phases, one right after another.
    /// 2. Maneuver: everyone takes 1 Main phase action at a time, in initiative order, going around until every player
    ///    has used their actions or passed. Battles still resolve the moment they are declared.
    /// 3. End: every player's End phase, one after another.
    /// Initiative (who goes first in each step) passes to the next player every round.
    /// Each player keeps their own turn (once-per-turn abilities, actions left, Excavation crafts) for the whole round,
    /// so "your turn" in a card means your share of the round.
    /// </summary>
    public partial class CrittersGameEngine
    {
        public enum AllAtOnceStep { Develop, Maneuver, End }

        /// <summary>Set before StartPreGame (like DraftMode). Saved games and online matches carry it.</summary>
        public bool AllAtOnce;
        public AllAtOnceStep AaoStep = AllAtOnceStep.Develop;
        /// <summary>This round's seats in initiative order.</summary>
        public List<int> AaoOrder = new List<int>();
        /// <summary>Seats that passed in this round's Maneuver step.</summary>
        public HashSet<int> AaoPassed = new HashSet<int>();
        int _aaoPos;
        int _aaoStartActions, _aaoStartExtra, _aaoStartFree;

        class AaoTurnContext
        {
            public int Actions, Extra, Free, Taiko;
            public bool Unearth, FactionCraft, Assemble, Disassemble, HarborExtra;
            public Dictionary<string, int> Uses = new Dictionary<string, int>();
        }
        readonly Dictionary<int, AaoTurnContext> _aaoCtx = new Dictionary<int, AaoTurnContext>();

        /// <summary>Main phase actions a turn starts with: 3, or 5 in All At Once (Move, Battle, Recruit and Main phase abilities each cost 1).</summary>
        public int MainActionsPerTurn => AllAtOnce ? 5 : 3;

        /// <summary>All At Once: how many tiles a player may loot in their Draw phase.</summary>
        public const int AaoLootTiles = 4;

        // ------------------------------------------------------------------ the Draw phase (since 0.9.2)
        // In All At Once there is no Excavation Area. Each player's Draw phase:
        // 1. Look at 3 random relic cards from the relic deck and add 1 to your hand (the others are shuffled back in).
        // 2. Loot up to 4 tiles your units stand on with no enemy pieces, clicking them one at a time. Each gives what
        //    looting that tile always gives (Forest: a resource card; Stream: Stone or Gold; Ruin: Stone; Fallen Leaves: Wood...).
        // 3. Anything else the Draw phase does (the Grimoire, Draw phase abilities), then Excavation.

        /// <summary>How many tiles this seat has looted in this Draw phase.</summary>
        int _aaoLooted;

        void AaoOfferRelicPick(PlayerState p)
        {
            _aaoLooted = 0;
            var cards = new List<RelicCardDef>();
            for (int i = 0; i < 3; i++) { var d = DrawRelicCard(); if (d != null) cards.Add(d); }
            if (cards.Count == 0) { Log("The relic deck is empty: no relic card to pick."); AaoOfferLoot(p); return; }
            var c = NewChoice("aao_relic_pick", p.PlayerIndex, "Pick a relic card",
                cards.Count == 1 ? "One card is left in the relic deck. Add it to your hand." : $"{cards.Count} random relic cards from the relic deck. Add 1 to your hand; the others are shuffled back in.");
            c.Cards = cards;
            foreach (var card in cards) AddOption(c, $"Keep {card.Name}");
            c.CanSkip = false;
        }

        /// <summary>Tiles this seat could loot in its All At Once Draw phase right now.</summary>
        public List<HexCoord> AaoLootableTiles(PlayerState p)
        {
            var list = new List<HexCoord>();
            foreach (var tile in Board.Values)
            {
                if (tile.LootedThisTurn || !tile.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex)) continue;
                if (HasBlockingEnemyUnits(tile, p) || BuildingBlocksLoot(tile, p) ||
                    tile.Tokens.Any(tk => tk.OwnerPlayerIndex != p.PlayerIndex && tk.Type != TokenType.Coin)) continue;
                if (IsGlacier(tile) && p.Faction.Id == FactionId.GlacierKingdom && !Has(tile, p, "penguin")) continue;
                if (tile.Overlay == FactionOverlayTileType.Fire &&
                    !(p.Faction.Id == FactionId.FirestartingSquirrels && tile.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex && (u.Definition.Id == "squirrel" || u.Definition.Id == "pyromaniac")) &&
                      p.ResourcePile.Count(r => r == ResourceType.Charcoal) < 6)) continue;
                list.Add(tile.Coord);
            }
            return list;
        }

        void AaoOfferLoot(PlayerState p)
        {
            var tiles = _aaoLooted < AaoLootTiles ? AaoLootableTiles(p) : new List<HexCoord>();
            if (tiles.Count == 0) { AaoAfterDrawLoot(p); return; }
            int left = AaoLootTiles - _aaoLooted;
            var c = NewChoice("aao_loot", p.PlayerIndex, "Loot",
                $"Click a green tile to loot it ({left} of {AaoLootTiles} left). You can loot tiles your units stand on with no enemy pieces.");
            c.Tiles = tiles;
            c.Number = left;
            c.CanSkip = true;
            c.SkipLabel = _aaoLooted == 0 ? "Don't loot" : "Done looting";
        }

        void AaoLoot(PlayerState p, HexCoord coord)
        {
            int keep = MainPhaseActionsRemaining;
            int resBefore = p.ResourcePile.Count, relicsBefore = p.RelicHand.Count;
            if (LootTileInner(coord))
            {
                if (p.ResourcePile.Count <= resBefore && p.RelicHand.Count <= relicsBefore)
                {
                    var r = DrawRandomResourceCard();
                    p.ResourcePile.Add(r);
                    Log($"{p.DisplayName}'s loot came up empty, so they drew 1 {r} instead.");
                }
                var gained = new List<string>();
                foreach (var g in p.ResourcePile.Skip(resBefore).GroupBy(x => x)) gained.Add($"{g.Count()} {g.Key}");
                foreach (var card in p.RelicHand.Skip(relicsBefore)) gained.Add($"the relic card '{card.Name}'");
                LastLootResult = gained.Count > 0 ? $"Looted {coord}: you got {string.Join(", ", gained)}." : null;
                OnLooted?.Invoke(p.PlayerIndex, coord, p.ResourcePile.Skip(resBefore).ToList(), System.Math.Max(0, p.RelicHand.Count - relicsBefore));
                _aaoLooted++;
            }
            MainPhaseActionsRemaining = keep;   // Draw phase looting costs no action
        }

        /// <summary>After the pick and the looting: the rest of the Draw phase, as after a normal draw.</summary>
        void AaoAfterDrawLoot(PlayerState p)
        {
            if (p.Faction.Id == FactionId.GoatCabal) MillGrimoire(p, 1);   // Secrets of the Ancients: after drawing, read the top Grimoire card
            if (WinnerPlayerIndex >= 0) return;
            if (PendingChoice != null) return;
            if (!HasDrawPhaseOptions(p)) EnterExcavationPhase(p);
        }

        /// <summary>All At Once choices. Returns true when it handled the kind.</summary>
        bool ResolveAaoChoice(PendingChoiceState c, PlayerState p, int option, HexCoord tile, bool skip)
        {
            switch (c.Kind)
            {
                case "aao_relic_pick":
                {
                    var keep = c.Cards[UnityEngine.Mathf.Clamp(option, 0, c.Cards.Count - 1)];
                    p.RelicHand.Add(keep);
                    foreach (var other in c.Cards.Where(x => x != keep)) RelicDeck.Add(other);
                    Shuffle(RelicDeck);
                    Log($"{p.DisplayName} picked a relic card from {c.Cards.Count} and shuffled the rest back into the relic deck.");
                    AaoOfferLoot(p);
                    return true;
                }
                case "aao_loot":
                    if (skip) { AaoAfterDrawLoot(p); return true; }
                    AaoLoot(p, c.Tiles.Contains(tile) ? tile : c.Tiles[0]);
                    AaoOfferLoot(p);
                    return true;
            }
            return false;
        }

        /// <summary>Main phase actions this seat still has this round (All At Once), counting free moves and extra battles.</summary>
        public int AaoActionsLeft(int seat)
        {
            if (!AllAtOnce) return seat == CurrentTurnPlayerIndex ? MainPhaseActionsRemaining : 0;
            if (seat == CurrentTurnPlayerIndex && CurrentPhase == TurnPhase.MainPhase) return MainPhaseActionsRemaining;
            return _aaoCtx.TryGetValue(seat, out var c) ? c.Actions : 0;
        }

        /// <summary>A short line for the HUD: the step, the round and whose go it is.</summary>
        public string AaoStatusLine()
        {
            if (!AllAtOnce || Players.Count == 0) return "";
            string who = Players[CurrentTurnPlayerIndex].DisplayName;
            switch (AaoStep)
            {
                case AllAtOnceStep.Develop: return $"All At Once, round {RoundNumber}: Develop. {who} draws and excavates.";
                case AllAtOnceStep.Maneuver:
                    var left = AaoOrder.Where(s => !AaoPassed.Contains(s) && s != CurrentTurnPlayerIndex && AaoActionsLeft(s) > 0)
                                       .Select(s => $"{Players[s].DisplayName} {AaoActionsLeft(s)}");
                    string others = string.Join(", ", left);
                    return $"All At Once, round {RoundNumber}: Maneuver. {who} takes 1 action ({MainPhaseActionsRemaining} left)." +
                           (others.Length > 0 ? $" Still to act: {others}." : "");
                default: return $"All At Once, round {RoundNumber}: End phases. {who}'s End phase.";
            }
        }

        AaoTurnContext SaveTurnContext()
        {
            return new AaoTurnContext
            {
                Actions = MainPhaseActionsRemaining, Extra = ExtraBattleActions, Free = FreeMoveActions, Taiko = _taikoSeat,
                Unearth = UsedUnearthThisTurn, FactionCraft = UsedFactionCraftThisTurn, Assemble = UsedAssembleThisTurn,
                Disassemble = UsedDisassembleThisTurn, HarborExtra = _harborExtraUsed,
                Uses = new Dictionary<string, int>(AbilityUses)
            };
        }

        void RestoreTurnContext(int seat)
        {
            CurrentTurnPlayerIndex = seat;
            if (!_aaoCtx.TryGetValue(seat, out var c)) return;
            MainPhaseActionsRemaining = c.Actions; ExtraBattleActions = c.Extra; FreeMoveActions = c.Free; _taikoSeat = c.Taiko;
            UsedUnearthThisTurn = c.Unearth; UsedFactionCraftThisTurn = c.FactionCraft; UsedAssembleThisTurn = c.Assemble;
            UsedDisassembleThisTurn = c.Disassemble; _harborExtraUsed = c.HarborExtra;
            AbilityUses.Clear();
            foreach (var kv in c.Uses) AbilityUses[kv.Key] = kv.Value;
        }

        /// <summary>Starts a new All At Once round with the Develop step.</summary>
        void AaoBeginRound()
        {
            if (WinnerPlayerIndex >= 0) return;
            int n = Players.Count;
            int lead = ((FirstPlayerIndex + RoundNumber - 1) % n + n) % n;
            AaoOrder = Enumerable.Range(0, n).Select(i => (lead + i) % n).ToList();
            AaoPassed.Clear();
            _aaoCtx.Clear();
            AaoStep = AllAtOnceStep.Develop;
            _aaoPos = 0;
            Log($"All At Once, round {RoundNumber}: everyone develops ({string.Join(", ", AaoOrder.Select(s => Players[s].DisplayName))}).");
            BeginTurn(AaoOrder[0]);
        }

        /// <summary>Develop: a seat has just entered its Main phase. Park it and start the next seat's Draw phase.</summary>
        bool AaoAfterEnteringMain()
        {
            if (!AllAtOnce || AaoStep != AllAtOnceStep.Develop) return false;
            _aaoCtx[CurrentTurnPlayerIndex] = SaveTurnContext();
            _aaoPos++;
            if (_aaoPos < AaoOrder.Count) { BeginTurn(AaoOrder[_aaoPos]); return true; }

            AaoStep = AllAtOnceStep.Maneuver;
            Log($"All At Once, round {RoundNumber}: Maneuver. Everyone takes 1 Main phase action at a time.");
            Announce("Maneuver", "Everyone has drawn and excavated. Now each player takes 1 Main phase action at a time, in turn, " +
                                  "until everyone has used their actions or passed. Battles happen right away.");
            AaoGiveGo(AaoOrder[0], true);
            return true;
        }

        bool AaoHasGo(int seat) => !AaoPassed.Contains(seat) && _aaoCtx.TryGetValue(seat, out var c) && (c.Actions > 0 || c.Extra > 0 || c.Free > 0);

        void AaoGiveGo(int seat, bool first)
        {
            if (!AaoHasGo(seat))
            {
                int next = AaoNextSeatWithGo(seat, first);
                if (next < 0) { AaoBeginEndStep(); return; }
                seat = next;
            }
            RestoreTurnContext(seat);
            CurrentPhase = TurnPhase.MainPhase;
            _aaoStartActions = MainPhaseActionsRemaining; _aaoStartExtra = ExtraBattleActions; _aaoStartFree = FreeMoveActions;
            Log($"{Players[seat].DisplayName} takes their next action ({MainPhaseActionsRemaining} Main phase action(s) left this round).");
            OnStateChanged?.Invoke();
        }

        /// <summary>The next seat after this one (in initiative order) that still has a go, or -1.</summary>
        int AaoNextSeatWithGo(int after, bool includeSelf)
        {
            int n = AaoOrder.Count, i = AaoOrder.IndexOf(after);
            if (i < 0) i = 0;
            for (int k = includeSelf ? 0 : 1; k < n; k++)
            {
                int s = AaoOrder[(i + k) % n];
                if (AaoHasGo(s)) return s;
            }
            return -1;
        }

        /// <summary>
        /// Called after every command (see GameCommandExecutor.Apply). In the Maneuver step, once the player has spent an action
        /// (and any battle or choice it caused is finished), the go passes to the next player.
        /// </summary>
        public void AaoAfterCommand()
        {
            if (!AllAtOnce || AaoStep != AllAtOnceStep.Maneuver || WinnerPlayerIndex >= 0) return;
            if (CurrentPhase != TurnPhase.MainPhase || PendingBattle != null || PendingChoice != null) return;
            bool spent = MainPhaseActionsRemaining < _aaoStartActions || ExtraBattleActions < _aaoStartExtra || FreeMoveActions < _aaoStartFree;
            bool outOfActions = MainPhaseActionsRemaining <= 0 && ExtraBattleActions <= 0 && FreeMoveActions <= 0;
            if (spent || outOfActions) AaoPassGo();
        }

        void AaoPassGo()
        {
            int cur = CurrentTurnPlayerIndex;
            _aaoCtx[cur] = SaveTurnContext();
            int next = AaoNextSeatWithGo(cur, false);
            if (next < 0) next = AaoHasGo(cur) ? cur : -1;
            if (next < 0) { AaoBeginEndStep(); return; }
            AaoGiveGo(next, true);
        }

        /// <summary>End phase pressed during Maneuver: the player passes for the rest of the round.</summary>
        bool AaoPass()
        {
            if (!AllAtOnce || AaoStep != AllAtOnceStep.Maneuver) return false;
            AaoPassed.Add(CurrentTurnPlayerIndex);
            Log($"{Players[CurrentTurnPlayerIndex].DisplayName} passed for the rest of the round.");
            AaoPassGo();
            OnStateChanged?.Invoke();
            return true;
        }

        void AaoBeginEndStep()
        {
            AaoStep = AllAtOnceStep.End;
            _aaoPos = 0;
            Log($"All At Once, round {RoundNumber}: every player's End phase.");
            AaoRunEndPhaseFor(AaoOrder[0]);
        }

        void AaoRunEndPhaseFor(int seat)
        {
            RestoreTurnContext(seat);
            CurrentPhase = TurnPhase.MainPhase;
            var p = Players[seat];
            // Curly Tail's meters resolve at the end of his Main phase, as in a normal turn
            if (p.Faction.Id == FactionId.CurlyTail && !ResolveCurlyTailEndOfMainPhaseMeters(p))
            {
                OnStateChanged?.Invoke();
                return;
            }
            ExecuteEndPhase();
        }

        /// <summary>A seat's End phase finished. Run the next one, or start the next round.</summary>
        void AaoAfterEndPhase()
        {
            TurnNumber++;
            if (WinnerPlayerIndex >= 0) return;
            _aaoPos++;
            if (_aaoPos < AaoOrder.Count) { AaoRunEndPhaseFor(AaoOrder[_aaoPos]); return; }
            RoundNumber++;
            RotAwayExcavation();
            AaoBeginRound();
        }
    }
}
