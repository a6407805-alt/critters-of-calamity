using System.Collections.Generic;
using System.Linq;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    /// <summary>
    /// All At Once (experimental mode, since 0.9.0), after the round of Seas of Calamity. Since 0.9.4 every round has five phases:
    /// 1. Excavation: each player in turn loots up to 4 tiles, then picks 1 of 3 relic cards (the engine's Draw phase).
    /// 2. Preparation: right after, that player recruits (once: 1 basic unit at each building, at most 3), crafts and builds,
    ///    and uses Preparation abilities (the engine's Excavation phase). Steps 1 and 2 together are the Develop step.
    /// 3. Strategy: everyone takes one go at a time, in initiative order. A go is: use 1 ability if you like, then move 1 group
    ///    (the move ends the go). 5 movements and 3 ability uses a round, each ability once. Every unit has energy (from its
    ///    role) = how many times it can move a round; a group that moves onto enemy units stops there (spent).
    ///    The first player to pass or run out of movements takes the Tide marker.
    /// 4. Battle: every tile shared with an enemy is settled once, in the order the Tide marker's holder picks. The side that
    ///    arrived last decides first: attack one opponent, hold, or (with 3 or more factions there) offer one of them a truce.
    ///    An attacked defender whose units all have energy left may withdraw without damage. At most one battle a tile a round.
    /// 5. End: every player's End phase, one after another.
    /// Initiative (who goes first in each step) passes to the next player every round.
    /// Each player keeps their own turn (once-per-turn abilities, movements left, Preparation crafts) for the whole round,
    /// so "your turn" in a card means your share of the round.
    /// </summary>
    public partial class CrittersGameEngine
    {
        /// <summary>Develop = Excavation and Preparation, Maneuver = Strategy.</summary>
        public enum AllAtOnceStep { Develop, Maneuver, End, Battle }

        /// <summary>Set before StartPreGame (like DraftMode). Saved games and online matches carry it.</summary>
        public bool AllAtOnce;
        public AllAtOnceStep AaoStep = AllAtOnceStep.Develop;
        /// <summary>This round's seats in initiative order.</summary>
        public List<int> AaoOrder = new List<int>();
        /// <summary>Seats that passed in this round's Strategy phase.</summary>
        public HashSet<int> AaoPassed = new HashSet<int>();
        /// <summary>Who holds the Tide marker this round (the first to pass or run out of movements), or -1.</summary>
        public int AaoTideSeat = -1;
        int _aaoPos;
        int _aaoStartActions, _aaoStartExtra, _aaoStartFree;

        /// <summary>All At Once: ability uses a player gets in each Strategy phase.</summary>
        public const int AaoAbilitiesPerTurn = 3;
        /// <summary>All At Once: the most units one Recruit places.</summary>
        public const int AaoRecruitCap = 3;
        int _aaoAbilitiesLeft = AaoAbilitiesPerTurn;
        HashSet<string> _aaoUsedAbilities = new HashSet<string>();
        /// <summary>This go, the player used an ability (and may still move, or end the go).</summary>
        bool _aaoGoAbility;
        /// <summary>Recruit used in this Preparation phase.</summary>
        bool _aaoRecruited;
        /// <summary>When each seat last arrived on a tile ("q,r,seat" -> clock): the side that arrived last decides first in a standoff.</summary>
        Dictionary<string, int> _aaoArrive = new Dictionary<string, int>();
        int _aaoClock;

        class AaoTurnContext
        {
            public int Actions, Extra, Free, Taiko, AbilitiesLeft;
            public bool Unearth, FactionCraft, Assemble, Disassemble, HarborExtra;
            public Dictionary<string, int> Uses = new Dictionary<string, int>();
            public HashSet<string> UsedAbilities = new HashSet<string>();
        }
        readonly Dictionary<int, AaoTurnContext> _aaoCtx = new Dictionary<int, AaoTurnContext>();

        /// <summary>Main phase actions a turn starts with: 3, or in All At Once 5 movements (abilities have their own 3 uses).</summary>
        public int MainActionsPerTurn => AllAtOnce ? 5 : 3;

        /// <summary>All At Once: how many tiles a player may loot in their Draw phase.</summary>
        public const int AaoLootTiles = 4;

        // ------------------------------------------------------------------ the Excavation phase (the engine's Draw phase)
        // In All At Once there is no Excavation Area. Each player's Excavation phase (since 0.9.4, looting comes first):
        // 1. Loot up to 4 tiles your units stand on with no enemy pieces, clicking them one at a time. Each gives what
        //    looting that tile always gives (Forest: a resource card; Stream: Stone or Gold; Ruin: Stone; Fallen Leaves: Wood...).
        // 2. Look at 3 random relic cards from the relic deck and add 1 to your hand (the others are shuffled back in).
        // 3. Anything else the Draw phase does (the Grimoire, Draw phase abilities), then Preparation.

        /// <summary>How many tiles this seat has looted in this Excavation phase.</summary>
        int _aaoLooted;
        /// <summary>The tiles ticked to loot ("q,r"), since 0.9.5: the best 4 start ticked and the player changes them before looting.</summary>
        HashSet<string> _aaoLootPick = new HashSet<string>();
        static string CKey(HexCoord c) => c.q + "," + c.r;

        void AaoStartExcavation(PlayerState p)
        {
            _aaoLooted = 0;
            AaoOfferLoot(p);
        }

        /// <summary>Roughly what looting a tile is worth (Gold 3, Stone 2, Wood 1.5, a random card about 1.8), for picking the best 4.</summary>
        public int AaoLootValue(HexTileState t, PlayerState p)
        {
            if (t.Overlay == FactionOverlayTileType.Fire) return 20;                                    // Charcoal for the Squirrels
            if (IsGlacier(t)) return p.Faction.Id == FactionId.GlacierKingdom ? 26 : 20;               // Ice Fishing: Stone or Gold
            if (t.Overlay == FactionOverlayTileType.Miasma_Revealed || t.Overlay == FactionOverlayTileType.Miasma_Hidden) return 23;
            if (IsFallenLeaves(t)) return 15;
            switch (t.EffectiveTerrain)
            {
                case TileTerrainType.Stream: return 25;   // Stone or Gold
                case TileTerrainType.Ruin: return 21;     // Stone
                default: return 18;                       // a random resource card
            }
        }

        /// <summary>Whether a tile is ticked in the loot popup.</summary>
        public bool AaoLootSelected(HexCoord t) => _aaoLootPick.Contains(CKey(t));
        public int AaoLootSelectedCount => _aaoLootPick.Count;

        void AaoLootLabel(PendingChoiceState c)
        {
            int n = _aaoLootPick.Count;
            string label = n == 0 ? "Tick a tile to loot" : $"Loot the {n} ticked tile{(n == 1 ? "" : "s")}";
            if (c.Options.Count == 0) AddOption(c, label, n > 0);
            else { c.Options[0] = label; c.OptionEnabled[0] = n > 0; }
        }

        void AaoOfferRelicPick(PlayerState p)
        {
            var cards = new List<RelicCardDef>();
            for (int i = 0; i < 3; i++) { var d = DrawRelicCard(); if (d != null) cards.Add(d); }
            if (cards.Count == 0) { Log("The relic deck is empty: no relic card to pick."); AaoAfterDrawLoot(p); return; }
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
            var tiles = AaoLootableTiles(p);
            if (tiles.Count == 0) { AaoOfferRelicPick(p); return; }
            // the best tiles start ticked; the player can untick them and tick others (at most 4)
            _aaoLootPick = new HashSet<string>(tiles.OrderByDescending(t => AaoLootValue(Board[t], p)).ThenBy(t => t.q).ThenBy(t => t.r)
                                                     .Take(AaoLootTiles).Select(CKey));
            var c = NewChoice("aao_loot", p.PlayerIndex, "Loot",
                tiles.Count <= AaoLootTiles
                    ? $"These are the {tiles.Count} tile{(tiles.Count == 1 ? "" : "s")} you can loot (your units, no enemy pieces), all ticked. Click a tile to untick or tick it, then loot."
                    : $"You can loot {AaoLootTiles} of these {tiles.Count} tiles (your units, no enemy pieces). The best {AaoLootTiles} are ticked; click tiles to change them, then loot.");
            c.Tiles = tiles;
            c.Number = 0;   // bumped on every change (the popup redraws)
            AaoLootLabel(c);
            c.CanSkip = true;
            c.SkipLabel = "Don't loot";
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
                if (gained.Count > 0) LastLootResult = (LastLootResult == null ? "Looted " : LastLootResult + "; ") + $"{coord}: {string.Join(", ", gained)}";
                OnLooted?.Invoke(p.PlayerIndex, coord, p.ResourcePile.Skip(resBefore).ToList(), System.Math.Max(0, p.RelicHand.Count - relicsBefore));
                _aaoLooted++;
            }
            MainPhaseActionsRemaining = keep;   // Draw phase looting costs no action
        }

        /// <summary>After the looting and the pick: the rest of the Draw phase, as after a normal draw.</summary>
        void AaoAfterDrawLoot(PlayerState p)
        {
            if (p.Faction.Id == FactionId.GoatCabal) MillGrimoire(p, 1);   // Secrets of the Ancients: after drawing, read the top Grimoire card
            if (WinnerPlayerIndex >= 0) return;
            if (PendingChoice != null) return;
            if (!HasDrawPhaseOptions(p)) EnterExcavationPhase(p);
        }

        // ------------------------------------------------------------------ the Recruit popup (since 0.9.5)
        // Rapidfire's Recruit opens a popup listing each of your buildings with a choice of unit (or none) for each,
        // at most 3 units in all. Factions with their own way of recruiting (the Chicken Consul, the Cockatrice, the
        // Shrewd Negotiators, the Carnivorous Queen's eggs) keep it.

        /// <summary>The unit picked for each building ("q,r" -> unit id).</summary>
        Dictionary<string, string> _aaoRecruitPick = new Dictionary<string, string>();

        public bool AaoUsesRecruitPopup(PlayerState p)
        {
            var f = p.Faction.Id;
            return f != FactionId.Necromouser && f != FactionId.Kaiser && f != FactionId.Cockatrice && f != FactionId.ShrewdNegotiators && f != FactionId.CarnivorousQueen;
        }

        /// <summary>The units a faction can pick from when it recruits in Rapidfire (its basic units).</summary>
        public List<string> AaoRecruitTypes(PlayerState p)
        {
            if (p.Faction.Id == FactionId.PlatypusPapacy)
                return p.PlatyPopeLevel >= 1 ? new List<string> { "pilgrim", "crusader" } : new List<string> { "pilgrim" };
            return p.Faction.Units.Where(u => !u.IsSpecialUnit && u.Id != "ensnared" && u.Id != "chrysalis").Select(u => u.Id).ToList();
        }

        /// <summary>How many of a unit one pick places (the Toadstool Apothecaries hatch 2 Frogs at a Garden).</summary>
        int AaoRecruitPer(PlayerState p) => p.Faction.Id == FactionId.ToadstoolApothecaries ? 2 : 1;

        public string AaoRecruitPickAt(HexCoord t) => _aaoRecruitPick.TryGetValue(CKey(t), out var id) ? id : null;
        public int AaoRecruitPickedUnits(PlayerState p) => _aaoRecruitPick.Values.Count(v => v != null) * AaoRecruitPer(p);

        bool AaoOfferRecruit(PlayerState p)
        {
            var types = AaoRecruitTypes(p).Where(id => UnitSupplyLeft(p, id) > 0).ToList();
            if (types.Count == 0) return Nope("all your basic units are already on the board.");
            var buildings = Board.Values.Where(t => t.Building != null && t.Building.OwnerPlayerIndex == p.PlayerIndex && CanAddUnitToTile(t, p.PlayerIndex))
                                        .Select(t => t.Coord).OrderBy(x => x.q).ThenBy(x => x.r).ToList();
            if (buildings.Count == 0) return Nope("Recruit places units at your buildings, and none of them has room.");
            _aaoRecruitPick.Clear();
            int per = AaoRecruitPer(p), units = 0;
            foreach (var b in buildings)
            {
                bool room = units + per <= AaoRecruitCap || units == 0;
                _aaoRecruitPick[CKey(b)] = room ? types[0] : null;
                if (room) units += per;
            }
            var c = NewChoice("aao_recruit", p.PlayerIndex, "Recruit",
                $"Pick which unit joins each of your buildings, or none (at most {AaoRecruitCap} units in all), then recruit.");
            c.Tiles = buildings;
            c.UnitIds = types;
            c.Number = 0;
            AddOption(c, "Recruit");
            c.CanSkip = true;
            c.SkipLabel = "Cancel";
            OnStateChanged?.Invoke();
            return true;
        }

        bool ResolveAaoRecruit(PendingChoiceState c, PlayerState p, int option, HexCoord tile, bool skip)
        {
            if (skip) { _aaoRecruitPick.Clear(); Log($"{p.DisplayName} didn't recruit."); return true; }
            int per = AaoRecruitPer(p);
            if (option >= 99)
            {
                string k = CKey(tile);
                if (c.Tiles.Contains(tile))
                {
                    string want = option == 99 ? null : c.UnitIds[UnityEngine.Mathf.Clamp(option - 100, 0, c.UnitIds.Count - 1)];
                    bool had = _aaoRecruitPick.TryGetValue(k, out var cur) && cur != null;
                    if (want != null && !had && AaoRecruitPickedUnits(p) + per > AaoRecruitCap)
                        Log($"{p.DisplayName} can recruit at most {AaoRecruitCap} units: set another building to none first.");
                    else _aaoRecruitPick[k] = want;
                }
                c.Number++;
                PendingChoice = c;   // still choosing
                return true;
            }
            int placed = 0;
            var lines = new List<string>();
            foreach (var t in c.Tiles)
            {
                if (!_aaoRecruitPick.TryGetValue(CKey(t), out var id) || id == null) continue;
                int n = System.Math.Min(per, AaoRecruitCap - placed);
                if (n <= 0) break;
                int made = SpawnUnit(t, id, p, n).Count;
                placed += made;
                if (made > 0) lines.Add($"{made} {p.Faction.Units.First(u => u.Id == id).Name} at {t}");
            }
            _aaoRecruitPick.Clear();
            if (placed == 0) { Log($"{p.DisplayName}'s Recruit placed nothing (no room, or none picked)."); return true; }
            _aaoRecruited = true;
            Log($"{p.DisplayName} used Recruit -> {string.Join(", ", lines)}.");
            return true;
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
                    AaoAfterDrawLoot(p);
                    return true;
                }
                case "aao_loot":
                    if (skip) { _aaoLootPick.Clear(); AaoOfferRelicPick(p); return true; }
                    if (option == ChooseTile)
                    {
                        string k = CKey(tile);
                        if (_aaoLootPick.Contains(k)) _aaoLootPick.Remove(k);
                        else if (_aaoLootPick.Count < AaoLootTiles) _aaoLootPick.Add(k);
                        else Log($"{p.DisplayName} can loot {AaoLootTiles} tiles: untick one first.");
                        c.Number++;
                        AaoLootLabel(c);
                        PendingChoice = c;   // still choosing
                        return true;
                    }
                    {
                        LastLootResult = null;
                        var order = c.Tiles.Where(t => _aaoLootPick.Contains(CKey(t))).OrderByDescending(t => AaoLootValue(Board[t], p)).ToList();
                        _aaoLootPick.Clear();
                        foreach (var t in order)
                            if (AaoLootableTiles(p).Contains(t)) AaoLoot(p, t);
                        if (LastLootResult != null) LastLootResult += ".";
                        AaoOfferRelicPick(p);
                    }
                    return true;
                case "aao_recruit":
                    return ResolveAaoRecruit(c, p, option, tile, skip);
                case "aao_council":
                    return ResolveAaoCouncil(c, p, option, skip);
                case "aao_tide":
                {
                    var t = c.Tiles.Contains(tile) ? tile : c.Tiles[UnityEngine.Mathf.Clamp(option, 0, c.Tiles.Count - 1)];
                    Log($"{p.DisplayName} (Tide marker) picked the battle at {t} next.");
                    AaoStartTile(t);
                    AaoSettleNext();
                    return true;
                }
                case "aao_withdraw":
                {
                    int attacker = c.Number;
                    if (option == 1) AaoWithdraw(p.PlayerIndex, attacker);
                    else { Log($"{p.DisplayName} stands and fights at {_aaoTile}."); AaoFight(attacker, p.PlayerIndex); }
                    AaoSettleNext();
                    return true;
                }
            }
            return false;
        }

        /// <summary>Movements this seat still has this round (All At Once), counting free moves.</summary>
        public int AaoActionsLeft(int seat)
        {
            if (!AllAtOnce) return seat == CurrentTurnPlayerIndex ? MainPhaseActionsRemaining : 0;
            if (seat == CurrentTurnPlayerIndex && CurrentPhase == TurnPhase.MainPhase && AaoStep == AllAtOnceStep.Maneuver) return MainPhaseActionsRemaining;
            return _aaoCtx.TryGetValue(seat, out var c) ? c.Actions : AaoStep == AllAtOnceStep.Develop ? MainActionsPerTurn : 0;
        }

        /// <summary>Ability uses this seat still has in this round's Strategy phase.</summary>
        public int AaoAbilitiesLeft(int seat)
        {
            if (!AllAtOnce) return 0;
            if (seat == CurrentTurnPlayerIndex && CurrentPhase == TurnPhase.MainPhase && AaoStep == AllAtOnceStep.Maneuver) return _aaoAbilitiesLeft;
            return _aaoCtx.TryGetValue(seat, out var c) ? c.AbilitiesLeft : AaoStep == AllAtOnceStep.Develop ? AaoAbilitiesPerTurn : 0;
        }

        /// <summary>Whether the player's go can end now without moving (they used an ability this go).</summary>
        public bool AaoCanEndGo => AllAtOnce && AaoStep == AllAtOnceStep.Maneuver && CurrentPhase == TurnPhase.MainPhase &&
                                   _aaoGoAbility && PendingBattle == null && PendingChoice == null && WinnerPlayerIndex < 0;

        /// <summary>The phase name a seat is in right now, in All At Once words.</summary>
        public string AaoPhaseName()
        {
            if (!AllAtOnce) return "";
            switch (AaoStep)
            {
                case AllAtOnceStep.Develop: return CurrentPhase == TurnPhase.DrawPhase ? "Excavation" : "Preparation";
                case AllAtOnceStep.Maneuver: return "Strategy";
                case AllAtOnceStep.Battle: return "Battle";
                default: return "End";
            }
        }

        /// <summary>A short line for the HUD: the step, the round and whose go it is.</summary>
        public string AaoStatusLine()
        {
            if (!AllAtOnce || Players.Count == 0) return "";
            string who = Players[CurrentTurnPlayerIndex].DisplayName;
            switch (AaoStep)
            {
                case AllAtOnceStep.Develop:
                    return CurrentPhase == TurnPhase.DrawPhase ? $"Rapidfire, round {RoundNumber}: Excavation. {who} loots and picks a relic card."
                                                               : $"Rapidfire, round {RoundNumber}: Preparation. {who} recruits, crafts and builds.";
                case AllAtOnceStep.Maneuver:
                    var left = AaoOrder.Where(s => !AaoPassed.Contains(s) && s != CurrentTurnPlayerIndex && (AaoActionsLeft(s) > 0 || AaoAbilitiesLeft(s) > 0))
                                       .Select(s => $"{Players[s].DisplayName} {AaoActionsLeft(s)}");
                    string others = string.Join(", ", left);
                    return $"Rapidfire, round {RoundNumber}: Strategy. {who}'s go ({MainPhaseActionsRemaining} movements, {_aaoAbilitiesLeft} abilities left)." +
                           (others.Length > 0 ? $" Still to move: {others}." : "") +
                           (AaoTideSeat >= 0 ? $" {Players[AaoTideSeat].DisplayName} has the Tide marker." : "");
                case AllAtOnceStep.Battle:
                    return $"Rapidfire, round {RoundNumber}: Battle. {AaoToSettle.Count} shared tile(s) to settle" +
                           (AaoTideSeat >= 0 ? $", in the order {Players[AaoTideSeat].DisplayName} (Tide marker) picks." : ".");
                default: return $"Rapidfire, round {RoundNumber}: End phases. {who}'s End phase.";
            }
        }

        AaoTurnContext SaveTurnContext()
        {
            return new AaoTurnContext
            {
                Actions = MainPhaseActionsRemaining, Extra = ExtraBattleActions, Free = FreeMoveActions, Taiko = _taikoSeat,
                Unearth = UsedUnearthThisTurn, FactionCraft = UsedFactionCraftThisTurn, Assemble = UsedAssembleThisTurn,
                Disassemble = UsedDisassembleThisTurn, HarborExtra = _harborExtraUsed, AbilitiesLeft = _aaoAbilitiesLeft,
                Uses = new Dictionary<string, int>(AbilityUses), UsedAbilities = new HashSet<string>(_aaoUsedAbilities)
            };
        }

        void RestoreTurnContext(int seat)
        {
            CurrentTurnPlayerIndex = seat;
            if (!_aaoCtx.TryGetValue(seat, out var c)) return;
            MainPhaseActionsRemaining = c.Actions; ExtraBattleActions = c.Extra; FreeMoveActions = c.Free; _taikoSeat = c.Taiko;
            UsedUnearthThisTurn = c.Unearth; UsedFactionCraftThisTurn = c.FactionCraft; UsedAssembleThisTurn = c.Assemble;
            UsedDisassembleThisTurn = c.Disassemble; _harborExtraUsed = c.HarborExtra; _aaoAbilitiesLeft = c.AbilitiesLeft;
            AbilityUses.Clear();
            foreach (var kv in c.Uses) AbilityUses[kv.Key] = kv.Value;
            _aaoUsedAbilities = new HashSet<string>(c.UsedAbilities);
        }

        // ------------------------------------------------------------------ energy (since 0.9.4)

        /// <summary>All At Once: how many times a unit can be moved each round, from its role. Scouts 3; Followers and
        /// Vanguards 2; Guardians and Supports 1.</summary>
        public static int EnergyOf(UnitDef d)
        {
            switch (RoleOf(d))
            {
                case LaneRole.Scout: return 3;
                case LaneRole.Follower: case LaneRole.Vanguard: return 2;
                default: return 1;
            }
        }

        /// <summary>Moves this unit has left this round (All At Once).</summary>
        public int EnergyLeft(UnitInstance u) => u == null ? 0 : System.Math.Max(0, EnergyOf(u.Definition) - u.AaoMoves);

        static string ArriveKey(HexCoord c, int seat) => c.q + "," + c.r + "," + seat;

        /// <summary>A Move just finished (All At Once): energy is spent, a group that ran into enemy units stops there, and the tile notes who arrived last.</summary>
        void AaoAfterMove(HexTileState toTile, List<UnitInstance> moved, int seat)
        {
            if (!AllAtOnce) return;
            var here = moved.Where(u => toTile.Units.Contains(u)).ToList();
            bool enemies = toTile.Units.Any(u => u.OwnerPlayerIndex != seat && !u.IsGuest);
            foreach (var u in here)
            {
                u.AaoMoves++;
                if (enemies && !u.IsGuest) u.AaoMoves = System.Math.Max(u.AaoMoves, EnergyOf(u.Definition));   // stopped by the enemy: spent
            }
            if (here.Count > 0) _aaoArrive[ArriveKey(toTile.Coord, seat)] = ++_aaoClock;
            if (enemies && here.Count > 0) Log($"{Players[seat].DisplayName}'s units ran into enemy units at {toTile.Coord} and stop there. It will be settled in the Battle phase.");
        }

        // ------------------------------------------------------------------ the round

        /// <summary>Starts a new All At Once round with the Excavation and Preparation phases.</summary>
        void AaoBeginRound()
        {
            if (WinnerPlayerIndex >= 0) return;
            int n = Players.Count;
            int lead = ((FirstPlayerIndex + RoundNumber - 1) % n + n) % n;
            AaoOrder = Enumerable.Range(0, n).Select(i => (lead + i) % n).ToList();
            AaoPassed.Clear();
            _aaoCtx.Clear();
            AaoTideSeat = -1;
            AaoToSettle.Clear();
            _aaoTile = null;
            foreach (var t in Board.Values) foreach (var u in t.Units) u.AaoMoves = 0;   // energy back to full
            AaoStep = AllAtOnceStep.Develop;
            _aaoPos = 0;
            Log($"Rapidfire, round {RoundNumber}: Excavation and Preparation ({string.Join(", ", AaoOrder.Select(s => Players[s].DisplayName))}).");
            BeginTurn(AaoOrder[0]);
        }

        /// <summary>Develop: a seat has just entered its Main phase. Park it and start the next seat's Excavation phase.</summary>
        bool AaoAfterEnteringMain()
        {
            if (!AllAtOnce || AaoStep != AllAtOnceStep.Develop) return false;
            _aaoCtx[CurrentTurnPlayerIndex] = SaveTurnContext();
            _aaoPos++;
            if (_aaoPos < AaoOrder.Count) { BeginTurn(AaoOrder[_aaoPos]); return true; }

            AaoStep = AllAtOnceStep.Maneuver;
            Log($"Rapidfire, round {RoundNumber}: Strategy. Everyone takes one go at a time.");
            Announce("Strategy", "Everyone has excavated and prepared. Now each player takes one go at a time: use 1 ability if you like, " +
                                  "then move 1 group (5 movements and 3 abilities a round). A group that moves onto enemy units stops there. " +
                                  "Battles happen afterwards, in the Battle phase.");
            AaoGiveGo(AaoOrder[0], true);
            return true;
        }

        bool AaoHasGo(int seat) => !AaoPassed.Contains(seat) && _aaoCtx.TryGetValue(seat, out var c) && (c.Actions > 0 || c.Free > 0 || c.AbilitiesLeft > 0);

        void AaoGiveGo(int seat, bool first)
        {
            if (!AaoHasGo(seat))
            {
                int next = AaoNextSeatWithGo(seat, first);
                if (next < 0) { AaoBeginBattleStep(); return; }
                seat = next;
            }
            RestoreTurnContext(seat);
            CurrentPhase = TurnPhase.MainPhase;
            _aaoGoAbility = false;
            _aaoStartActions = MainPhaseActionsRemaining; _aaoStartExtra = ExtraBattleActions; _aaoStartFree = FreeMoveActions;
            Log($"{Players[seat].DisplayName} takes their next go ({MainPhaseActionsRemaining} movement(s) and {_aaoAbilitiesLeft} ability use(s) left this round).");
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
        /// Called after every command (see GameCommandExecutor.Apply). In the Strategy phase a move ends the go (so does an
        /// ability once no movements are left). In the Battle phase it carries on with the next standoff once a battle is over.
        /// </summary>
        public void AaoAfterCommand()
        {
            if (!AllAtOnce || WinnerPlayerIndex >= 0) return;
            if (AaoStep == AllAtOnceStep.Battle) { AaoSettleNext(); return; }
            if (AaoStep != AllAtOnceStep.Maneuver) return;
            if (CurrentPhase != TurnPhase.MainPhase || PendingBattle != null || PendingChoice != null) return;
            bool moved = MainPhaseActionsRemaining < _aaoStartActions || FreeMoveActions < _aaoStartFree;
            bool noMoves = MainPhaseActionsRemaining <= 0 && FreeMoveActions <= 0;
            bool nothingLeft = noMoves && _aaoAbilitiesLeft <= 0;
            if (moved || nothingLeft || (_aaoGoAbility && noMoves)) AaoPassGo();
        }

        /// <summary>End go (after an ability, without moving).</summary>
        public bool AaoEndGo()
        {
            if (!AaoCanEndGo) return Nope("you can end your go without moving only after using an ability in it.");
            Log($"{Players[CurrentTurnPlayerIndex].DisplayName} ends their go.");
            AaoPassGo();
            OnStateChanged?.Invoke();
            return true;
        }

        void AaoPassGo()
        {
            int cur = CurrentTurnPlayerIndex;
            _aaoCtx[cur] = SaveTurnContext();
            if (AaoTideSeat < 0 && MainPhaseActionsRemaining <= 0 && FreeMoveActions <= 0) AaoTakeTide(cur, "ran out of movements");
            int next = AaoNextSeatWithGo(cur, false);
            if (next < 0) next = AaoHasGo(cur) ? cur : -1;
            if (next < 0) { AaoBeginBattleStep(); return; }
            AaoGiveGo(next, true);
        }

        void AaoTakeTide(int seat, string why)
        {
            AaoTideSeat = seat;
            Log($"{Players[seat].DisplayName} {why} first and takes the Tide marker: they pick the order of this round's battles.");
        }

        /// <summary>End phase pressed during Strategy: the player passes for the rest of the round.</summary>
        bool AaoPass()
        {
            if (!AllAtOnce || AaoStep != AllAtOnceStep.Maneuver) return false;
            AaoPassed.Add(CurrentTurnPlayerIndex);
            Log($"{Players[CurrentTurnPlayerIndex].DisplayName} passed for the rest of the round.");
            if (AaoTideSeat < 0) AaoTakeTide(CurrentTurnPlayerIndex, "passed");
            AaoPassGo();
            OnStateChanged?.Invoke();
            return true;
        }

        // ------------------------------------------------------------------ the Battle phase (since 0.9.4, after Seas of Calamity)

        /// <summary>Shared tiles still to settle this round.</summary>
        public List<HexCoord> AaoToSettle = new List<HexCoord>();
        HexCoord? _aaoTile;
        bool _aaoFought;

        /// <summary>The tile being settled right now (Battle phase), if any.</summary>
        public HexCoord? AaoSettlingTile => AaoStep == AllAtOnceStep.Battle ? _aaoTile : null;


        /// <summary>Seats with something on a tile: units (not guests), a building, tokens or a revealed overlay.</summary>
        List<int> AaoPresent(HexTileState t)
        {
            var seats = new HashSet<int>();
            foreach (var u in t.Units) if (!u.IsGuest) seats.Add(u.OwnerPlayerIndex);
            if (t.Building != null) seats.Add(t.Building.OwnerPlayerIndex);
            foreach (var k in t.Tokens) if (k.Type != TokenType.Coin) seats.Add(k.OwnerPlayerIndex);
            if (t.OverlayOwnerPlayerIndex >= 0 && (t.Overlay == FactionOverlayTileType.Miasma_Revealed ||
                t.Overlay == FactionOverlayTileType.FallenLeaf_Trap || t.Overlay == FactionOverlayTileType.FallenLeaf_Prank))
                seats.Add(t.OverlayOwnerPlayerIndex);
            seats.RemoveWhere(s => s < 0 || s >= Players.Count);
            return seats.OrderBy(s => s).ToList();
        }

        /// <summary>Whether a seat has units on the tile that can start a battle.</summary>
        bool AaoCanAttack(HexTileState t, int seat) =>
            t.Units.Any(u => u.OwnerPlayerIndex == seat && !u.IsGuest && !IsRooted(u) && u.StimTurns != 1 && u.Definition.Id != "capybara_trader");

        bool AaoContested(HexTileState t)
        {
            var present = AaoPresent(t);
            return present.Count >= 2 && present.Any(s => AaoCanAttack(t, s));
        }

        // The war table (since 0.9.5): once movement is over, every player who shares a tile with an enemy sets, for each
        // enemy and each shared tile, Truce or Battle (in turn, starting with the Tide marker's holder). Then the tiles are
        // settled in the order the Tide marker's holder picks: where nobody chose Battle there is no fight; otherwise the
        // side that arrived last among those that chose Battle attacks. A defender that didn't choose Battle there, and
        // whose units all still have energy, may withdraw. At most one battle a tile a round.

        /// <summary>Battle stances ("seat|q,r|enemy"): in the set = Battle, otherwise Truce.</summary>
        HashSet<string> _aaoBattle = new HashSet<string>();
        List<int> _aaoCouncil = new List<int>();
        int _aaoCouncilPos;
        bool _aaoCouncilDone;

        static string SKey(int seat, HexCoord t, int enemy) => seat + "|" + t.q + "," + t.r + "|" + enemy;
        public bool AaoStanceBattle(int seat, HexCoord t, int enemy) => _aaoBattle.Contains(SKey(seat, t, enemy));

        /// <summary>The (tile, enemy) pairs a seat sets a stance for: tiles still to settle where it has units that can attack.</summary>
        public List<KeyValuePair<HexCoord, int>> AaoPairsFor(int seat)
        {
            var list = new List<KeyValuePair<HexCoord, int>>();
            foreach (var coord in AaoToSettle)
            {
                if (!Board.TryGetValue(coord, out var t) || !AaoCanAttack(t, seat)) continue;
                var present = AaoPresent(t);
                if (!present.Contains(seat)) continue;
                foreach (int o in present) if (o != seat) list.Add(new KeyValuePair<HexCoord, int>(coord, o));
            }
            return list;
        }

        void AaoBeginBattleStep()
        {
            AaoStep = AllAtOnceStep.Battle;
            AaoToSettle = Board.Values.Where(AaoContested).Select(t => t.Coord).OrderBy(c => c.q).ThenBy(c => c.r).ToList();
            if (AaoTideSeat < 0) AaoTideSeat = AaoOrder[0];
            _aaoTile = null;
            _aaoBattle.Clear();
            int ti = AaoOrder.IndexOf(AaoTideSeat);
            _aaoCouncil = Enumerable.Range(0, AaoOrder.Count).Select(i => AaoOrder[(System.Math.Max(0, ti) + i) % AaoOrder.Count]).ToList();
            _aaoCouncilPos = 0;
            _aaoCouncilDone = AaoToSettle.Count == 0;
            Log($"Rapidfire, round {RoundNumber}: Battle. {AaoToSettle.Count} shared tile(s) to settle.");
            if (AaoToSettle.Count > 0)
                Announce("Battle", $"Movement is over. {AaoToSettle.Count} tile(s) are shared with an enemy. At the war table, everyone there chooses Truce or Battle " +
                                   $"for each enemy and tile. Then {Players[AaoTideSeat].DisplayName} (Tide marker) picks the order the tiles are settled in.");
            AaoSettleNext();
        }

        /// <summary>Carries the Battle phase on until it needs an answer (the war table, a tile pick, a battle), then the End phases.</summary>
        void AaoSettleNext()
        {
            for (int guard = 0; guard < 200; guard++)
            {
                if (AaoStep != AllAtOnceStep.Battle || PendingChoice != null || PendingBattle != null || WinnerPlayerIndex >= 0) return;
                if (!_aaoCouncilDone)
                {
                    if (_aaoCouncilPos >= _aaoCouncil.Count) { AaoCouncilSummary(); _aaoCouncilDone = true; continue; }
                    int seat = _aaoCouncil[_aaoCouncilPos];
                    var pairs = AaoPairsFor(seat);
                    if (pairs.Count == 0) { _aaoCouncilPos++; continue; }
                    var c = NewChoice("aao_council", seat, "War table",
                        "For each enemy you share a tile with, choose Truce or Battle there. Where nobody chooses Battle, nobody fights.");
                    foreach (var kv in pairs) c.UnitIds.Add(kv.Key.q + "," + kv.Key.r + "," + kv.Value);
                    c.Tiles = pairs.Select(kv => kv.Key).Distinct().ToList();
                    c.Number = 0;
                    AddOption(c, "Done");
                    c.CanSkip = false;
                    OnStateChanged?.Invoke();
                    return;
                }
                if (_aaoTile == null)
                {
                    AaoToSettle = AaoToSettle.Where(x => Board.TryGetValue(x, out var xt) && AaoContested(xt)).ToList();
                    if (AaoToSettle.Count == 0) { AaoBeginEndStep(); return; }
                    // tiles where nobody chose Battle are settled at once, in peace
                    var peaceful = AaoToSettle.Where(x => AaoDeclared(x).Count == 0).ToList();
                    if (peaceful.Count > 0)
                    {
                        foreach (var x in peaceful) Log($"Peace at {x}: nobody chose to battle there.");
                        AaoToSettle.RemoveAll(peaceful.Contains);
                        continue;
                    }
                    if (AaoToSettle.Count == 1) { AaoStartTile(AaoToSettle[0]); continue; }
                    var tc = NewChoice("aao_tide", AaoTideSeat, "Tide marker: the next battle",
                        $"You hold the Tide marker. Click the tile to settle next ({AaoToSettle.Count} with battles to come).");
                    tc.Tiles = new List<HexCoord>(AaoToSettle);
                    tc.CanSkip = false;
                    OnStateChanged?.Invoke();
                    return;
                }
                if (!AaoResolveTile()) return;
            }
        }

        bool ResolveAaoCouncil(PendingChoiceState c, PlayerState p, int option, bool skip)
        {
            if (option >= 100)
            {
                int i = option - 100;
                if (i >= 0 && i < c.UnitIds.Count)
                {
                    var parts = c.UnitIds[i].Split(',');
                    string k = SKey(p.PlayerIndex, new HexCoord(int.Parse(parts[0]), int.Parse(parts[1])), int.Parse(parts[2]));
                    if (!_aaoBattle.Remove(k)) _aaoBattle.Add(k);
                }
                c.Number++;
                PendingChoice = c;   // still choosing
                return true;
            }
            Log($"{p.DisplayName} has set their stances at the war table.");
            _aaoCouncilPos++;
            AaoSettleNext();
            return true;
        }

        /// <summary>Who chose Battle against whom on a tile (attacker, target), among sides still there.</summary>
        List<KeyValuePair<int, int>> AaoDeclared(HexCoord coord)
        {
            var list = new List<KeyValuePair<int, int>>();
            if (!Board.TryGetValue(coord, out var t)) return list;
            var present = AaoPresent(t);
            foreach (int a in present)
            {
                if (!AaoCanAttack(t, a)) continue;
                foreach (int d in present) if (d != a && AaoStanceBattle(a, coord, d)) list.Add(new KeyValuePair<int, int>(a, d));
            }
            return list;
        }

        /// <summary>Everyone has chosen: say who will battle whom.</summary>
        void AaoCouncilSummary()
        {
            var lines = new List<string>();
            foreach (var coord in AaoToSettle)
                foreach (var kv in AaoDeclared(coord))
                    lines.Add($"{Players[kv.Key].DisplayName} battles {Players[kv.Value].DisplayName} at {coord}");
            if (lines.Count == 0) { Log("The war table: everyone keeps the peace this round."); Announce("War table", "Everyone chose Truce: no battles this round."); return; }
            Log("The war table: " + string.Join("; ", lines) + ".");
            Announce("War table", string.Join(".\n", lines) + ".\nEverywhere else, everyone keeps the peace.");
        }

        int ArrivedAt(HexCoord coord, int seat) => _aaoArrive.TryGetValue(ArriveKey(coord, seat), out int k) ? k : 0;

        void AaoStartTile(HexCoord coord)
        {
            _aaoTile = coord;
            _aaoFought = false;
            Log($"Settling {coord}: {string.Join(", ", AaoPresent(Board[coord]).Select(s => Players[s].DisplayName))}.");
        }

        void AaoFinishTile(string why)
        {
            if (why != null) Log(why);
            if (_aaoTile.HasValue) AaoToSettle.Remove(_aaoTile.Value);
            _aaoTile = null;
        }

        /// <summary>Settles the current tile. True when the loop should carry on, false when it waits on an answer.</summary>
        bool AaoResolveTile()
        {
            var coord = _aaoTile.Value;
            if (_aaoFought) { AaoFinishTile(null); return true; }
            var decl = AaoDeclared(coord);
            if (decl.Count == 0) { AaoFinishTile($"Peace at {coord}: nobody chose to battle there."); return true; }
            // the side that arrived last among those that chose Battle attacks the enemy it chose that arrived last
            var pick = decl.OrderByDescending(kv => ArrivedAt(coord, kv.Key)).ThenByDescending(kv => AaoOrder.IndexOf(kv.Key))
                           .ThenByDescending(kv => ArrivedAt(coord, kv.Value)).First();
            _aaoFought = true;   // one battle a tile a round
            AaoAttack(pick.Key, pick.Value);
            return PendingChoice == null && PendingBattle == null;
        }

        public string AaoSideSummary(HexTileState t, int seat)
        {
            var us = t.Units.Where(u => u.OwnerPlayerIndex == seat && !u.IsGuest).ToList();
            var bits = new List<string>();
            if (us.Count > 0) bits.Add(us.Count == 1 ? us[0].Definition.Name : $"{us.Count} units");
            if (t.Building != null && t.Building.OwnerPlayerIndex == seat) bits.Add(t.Building.Type.ToString());
            int tk = t.Tokens.Count(k => k.OwnerPlayerIndex == seat && k.Type != TokenType.Coin);
            if (tk > 0) bits.Add(tk == 1 ? "a token" : $"{tk} tokens");
            if (bits.Count == 0) bits.Add("their tile");
            return string.Join(", ", bits);
        }

        /// <summary>Whether a defender may withdraw: every one of its units there that can move still has energy, and there is somewhere to go.</summary>
        bool AaoCanWithdraw(HexTileState t, int seat, out HexTileState dest)
        {
            dest = null;
            var movers = t.Units.Where(u => u.OwnerPlayerIndex == seat && !u.IsGuest && !IsRooted(u) && !u.CannotMoveThisTurn && !u.IsTrapped).ToList();
            if (movers.Count == 0 || movers.Any(u => EnergyLeft(u) <= 0)) return false;
            dest = AaoRetreatTile(t, seat, movers.Count);
            return dest != null;
        }

        /// <summary>1 tile closer to the seat's nearest building, with no enemy units and room (any free neighbor when it has no buildings).</summary>
        HexTileState AaoRetreatTile(HexTileState from, int seat, int count)
        {
            var homes = Board.Values.Where(x => x.Building != null && x.Building.OwnerPlayerIndex == seat).Select(x => x.Coord).ToList();
            System.Func<HexCoord, int> dist = c => homes.Count == 0 ? 0 : homes.Min(h => HexCoord.Distance(h, c));
            int here = dist(from.Coord);
            HexTileState best = null; int bestD = int.MaxValue;
            foreach (var n in from.Coord.GetNeighbors())
            {
                if (!Board.TryGetValue(n, out var t)) continue;
                if (t.Units.Any(u => u.OwnerPlayerIndex != seat && !u.IsGuest) || RoomOnTile(t, seat) < count || WallBetween(from.Coord, n) != null) continue;
                int dn = dist(n);
                if (homes.Count > 0 && here > 0 && dn >= here) continue;
                if (dn < bestD) { bestD = dn; best = t; }
            }
            return best;
        }

        void AaoAttack(int attacker, int defender)
        {
            var t = Board[_aaoTile.Value];
            Log($"{Players[attacker].DisplayName} attacks {Players[defender].DisplayName} at {t.Coord}.");
            if (t.Units.Any(u => u.OwnerPlayerIndex == defender && !u.IsGuest) && !AaoStanceBattle(defender, t.Coord, attacker) && AaoCanWithdraw(t, defender, out var dest))
            {
                var c = NewChoice("aao_withdraw", defender, "Withdraw or stand?",
                    $"{Players[attacker].DisplayName} attacks you at {t.Coord}. Your units there still have energy, so they can withdraw to {dest.Coord} without damage " +
                    "(giving up the tile), or stand and fight.");
                c.Number = attacker;
                c.Coord = t.Coord;
                AddOption(c, "Stand and fight");
                AddOption(c, $"Withdraw to {dest.Coord}");
                c.CanSkip = false;
                return;
            }
            AaoFight(attacker, defender);
        }

        void AaoWithdraw(int seat, int attacker)
        {
            var t = Board[_aaoTile.Value];
            if (!AaoCanWithdraw(t, seat, out var dest)) { AaoFight(attacker, seat); return; }
            var movers = t.Units.Where(u => u.OwnerPlayerIndex == seat && !u.IsGuest && !IsRooted(u) && !u.CannotMoveThisTurn && !u.IsTrapped).ToList();
            RelocateUnits(t, dest, movers);
            foreach (var u in movers) u.AaoMoves++;
            Log($"{Players[seat].DisplayName} withdrew from {t.Coord} to {dest.Coord} without a fight.");
            // anything of theirs left behind (a building, tokens, units that can't move) can still be attacked
            if (AaoPresent(t).Contains(seat) && AaoCanAttack(t, attacker)) AaoFight(attacker, seat);
            else AaoFinishTile(null);
        }

        void AaoFight(int attacker, int defender)
        {
            var coord = _aaoTile.Value;
            _aaoFought = true;   // one battle a tile a round
            _aaoCtx[CurrentTurnPlayerIndex] = SaveTurnContext();
            RestoreTurnContext(attacker);
            CurrentPhase = TurnPhase.MainPhase;
            LastRejectReason = null;
            TryBattleOnTile(coord, defender, consumesMainPhaseAction: false);
            if (PendingBattle == null && PendingChoice == null && LastRejectReason != null)
                Log($"The battle at {coord} couldn't start: {LastRejectReason}");
        }

        // ------------------------------------------------------------------ the End phases

        void AaoBeginEndStep()
        {
            if (AaoStep == AllAtOnceStep.Battle && _aaoCtx.ContainsKey(CurrentTurnPlayerIndex)) _aaoCtx[CurrentTurnPlayerIndex] = SaveTurnContext();
            AaoStep = AllAtOnceStep.End;
            _aaoPos = 0;
            Log($"Rapidfire, round {RoundNumber}: every player's End phase.");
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
