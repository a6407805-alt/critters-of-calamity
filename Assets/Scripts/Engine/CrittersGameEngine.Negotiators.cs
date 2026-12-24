using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    /// <summary>
    /// Faction 15: the Shrewd Negotiators. A mole and a shrew who run the forest's black market. The Mole abducts enemy basic
    /// units for the stall (3 slots; other players buy copies as Contracted units in brown hats that keep their abilities) and
    /// hires out Thugs, Thieves and Snitches; the Shrew puts Bounties on special units (a dead one joins the stall) and sells
    /// Ledger services. Every deal is 1 Authority, every hired Snatchling that comes home 1 more.
    /// </summary>
    public partial class CrittersGameEngine
    {
        public const int StallSize = 3, WeakPointSupply = 4, HireTurns = 2;
        public static readonly string[] SnatchlingIds = { "thug", "bandit", "sapper" };
        public static bool IsSnatchling(UnitInstance u) => u != null && (u.Definition.Id == "thug" || u.Definition.Id == "bandit" || u.Definition.Id == "sapper");
        static bool IsHired(UnitInstance u) => u.HiredFromSeat >= 0;

        public PlayerState NegotiatorPlayer => Players.FirstOrDefault(p => p.Faction != null && p.Faction.Id == FactionId.ShrewdNegotiators);
        bool IsNegotiator(PlayerState p) => p != null && p.Faction != null && p.Faction.Id == FactionId.ShrewdNegotiators;

        /// <summary>The unit that can act as the Mole (the duo or the lone Mole), and likewise the Shrew.</summary>
        public UnitInstance MoleOf(int seat) => AllUnits.FirstOrDefault(u => u.OwnerPlayerIndex == seat && (u.Definition.Id == "mole_and_shrew" || u.Definition.Id == "mole"));
        public UnitInstance ShrewOf(int seat) => AllUnits.FirstOrDefault(u => u.OwnerPlayerIndex == seat && (u.Definition.Id == "mole_and_shrew" || u.Definition.Id == "shrew"));
        public List<HexTileState> BlackMarketsOf(int seat) =>
            Board.Values.Where(t => t.Building != null && t.Building.Type == BuildingType.BlackMarket && t.Building.OwnerPlayerIndex == seat).ToList();
        /// <summary>Snatchlings for hire: the Negotiators' own (not hired) Snatchlings on their Black Market tiles.</summary>
        public List<UnitInstance> SnatchlingStock(int seat) =>
            BlackMarketsOf(seat).SelectMany(t => t.Units).Where(u => u.OwnerPlayerIndex == seat && IsSnatchling(u) && !IsHired(u)).ToList();
        public int WeakPointsOut => AllUnits.Count(u => u.WeakPoint);
        static string SnatchName(string id) => id == "thug" ? "Thug" : id == "bandit" ? "Thief" : "Snitch";

        /// <summary>A unit in the Mole's stall: one he abducted this game, or a special unit that died with a Bounty on it.
        /// Other players buy copies of it (it stays in the stall): 1 resource for a basic unit, 1 Gold for a special one.</summary>
        [Serializable]
        public class StolenUnit { public UnitDef Def; public int FromSeat; public bool Special => Def != null && Def.IsSpecialUnit; }
        public List<StolenUnit> Stall = new List<StolenUnit>();
        class BountyMark { public UnitDef Def; public int Seat; }
        readonly Dictionary<string, BountyMark> _bountyLive = new Dictionary<string, BountyMark>();
        readonly Dictionary<string, int> _bountyKiller = new Dictionary<string, int>();
        readonly HashSet<string> _bountyCopiesLive = new HashSet<string>();
        readonly Dictionary<string, UnitDef> _strippedDefs = new Dictionary<string, UnitDef>();

        /// <summary>A Contracted unit's card: the same unit (same id, so its abilities still find it) with +1 Attack and +1 Defense.
        /// It can use its abilities, but only when it meets all their requirements under its new owner.</summary>
        UnitDef Stripped(UnitDef def)
        {
            if (!string.IsNullOrEmpty(def.BaseId)) return def;
            if (_strippedDefs.TryGetValue(def.Id, out var d)) return d;
            d = new UnitDef
            {
                Id = def.Id, BaseId = def.Id, Name = def.Name, Faction = def.Faction, IsSpecialUnit = def.IsSpecialUnit,
                BaseAttack = def.BaseAttack + 1, BaseDefense = def.BaseDefense + 1, BaseMaxHP = def.BaseMaxHP, SupplyCount = def.SupplyCount,
                SummoningCondition = "Bought from the Shrewd Negotiators' stall",
                AbilitiesText = "Contracted (+1 Attack, +1 Defense). It keeps its abilities, but can only use one when it meets every requirement (a stolen Emperor Penguin can't fish without its own Frozen Harbor). " + def.AbilitiesText
            };
            _strippedDefs[def.Id] = d;
            return d;
        }

        /// <summary>Called when a unit with a Bounty on it is removed: remembers who did it (they get 1 Gold, the Negotiators 1 Authority).</summary>
        void NoteBountyRemoval(UnitInstance u, int remover) { if (u.Bounty) _bountyKiller[u.InstanceId] = remover; }

        /// <summary>The buyer's buildings with room for one more of their units.</summary>
        List<HexCoord> PurchaseDropTiles(PlayerState buyer) =>
            Board.Values.Where(t => t.Building != null && t.Building.OwnerPlayerIndex == buyer.PlayerIndex && CanAddUnitToTile(t, buyer.PlayerIndex))
                        .Select(t => t.Coord).ToList();

        /// <summary>Places a Contracted unit of another faction for the buyer (a stolen unit, or a Bounty copy).</summary>
        UnitInstance SpawnContracted(HexCoord at, UnitDef def, PlayerState owner, int fromSeat, bool bountyCopy)
        {
            var t = Board[at];
            var inst = new UnitInstance
            {
                InstanceId = $"{def.Id}_{_unitUidCounter++}",
                OwnerPlayerIndex = owner.PlayerIndex,
                Faction = owner.Faction.Id,   // it fights as one of the buyer's own (no faction abilities of its old side)
                Definition = Stripped(def),
                CurrentHP = def.BaseMaxHP,
                MaxHP = def.BaseMaxHP,
                Contracted = true,
                ContractedFromSeat = fromSeat,
                BountyCopy = bountyCopy
            };
            inst.IsGuest = BecomesGuestOnArrival(t, owner.PlayerIndex, def.Id);
            t.Units.Add(inst);
            if (bountyCopy) _bountyCopiesLive.Add(inst.InstanceId);
            return inst;
        }

        void PlaceTunnel(HexCoord c, PlayerState p)
        {
            if (!Board.TryGetValue(c, out var t)) return;
            if (t.Tokens.Any(k => k.Type == TokenType.Tunnel)) return;     // skip any tile that already has one
            if (!CanPlaceTokenOn(t, TokenType.Tunnel) || TokenSupplyLeft(p, TokenType.Tunnel) <= 0) return;
            PlaceToken(c, TokenType.Tunnel, p);
        }

        HexTileState BlackMarketWithRoom(PlayerState p) => BlackMarketsOf(p.PlayerIndex).FirstOrDefault(t => CanAddUnitToTile(t, p.PlayerIndex));

        /// <summary>Damage order: the side's own units first, hired Snatchlings last.</summary>
        // hired Snatchlings take damage last, and the Queen can never put her side's damage on an Ensnared while she has
        // anything else in the battle
        static int DamagePriority(UnitInstance u) => u.Definition.Id == "ensnared" ? 3 : IsHired(u) ? 2 : 1;

        // ---------------- turn hooks ----------------
        /// <summary>Who each player looked at with a Snitch this turn (Swipe needs it), and when each pair last swiped.</summary>
        readonly Dictionary<int, HashSet<int>> _snooped = new Dictionary<int, HashSet<int>>();
        readonly Dictionary<string, int> _swipedRound = new Dictionary<string, int>();
        bool Snooped(int looker, int target) => _snooped.TryGetValue(looker, out var h) && h.Contains(target);
        /// <summary>Swipe: after a swipe, that player can't be swiped by the same player for the next two rounds.</summary>
        bool SwipeResting(int swiper, int target) => _swipedRound.TryGetValue($"{swiper}>{target}", out var r) && RoundNumber - r <= 2;

        void NegotiatorStartOfTurn(PlayerState p)
        {
            _snooped.Clear();
            // Stimulant: the turn after, the unit crashes (can't move or attack)
            foreach (var u in AllUnits.Where(x => x.OwnerPlayerIndex == p.PlayerIndex && x.StimTurns > 0)) u.StimTurns--;
            // Fine Print: hired Snatchlings serve 2 of the buyer's turns
            foreach (var u in AllUnits.Where(x => IsHired(x) && x.OwnerPlayerIndex == p.PlayerIndex).ToList())
            {
                u.HireTurnsLeft--;
                if (u.HireTurnsLeft <= 0) ReturnHired(u, true);
            }
        }

        /// <summary>A hired Snatchling goes home: to the Mole's tile, or a Black Market if the Mole is off the board.</summary>
        void ReturnHired(UnitInstance u, bool debtCollected)
        {
            var from = FindUnitTile(u);
            var neg = Players[u.HiredFromSeat];
            u.OwnerPlayerIndex = neg.PlayerIndex;
            u.HiredFromSeat = -1; u.HireTurnsLeft = 0; u.SapperUsed = false;
            if (from != null) from.Units.Remove(u);
            var mole = MoleOf(neg.PlayerIndex);
            var mt = mole != null ? FindUnitTile(mole) : null;
            var dest = mt != null && CanAddUnitToTile(mt, neg.PlayerIndex) ? mt : BlackMarketWithRoom(neg);
            if (dest == null && mt != null)   // the Mole's tile is full: the nearest tile next to it with room
                dest = mt.Coord.GetNeighbors().Where(n => Board.ContainsKey(n) && CanAddUnitToTile(Board[n], neg.PlayerIndex)).Select(n => Board[n]).FirstOrDefault();
            if (dest == null)
            {
                Log($"Fine Print: {neg.DisplayName}'s {u.Definition.Name} had nowhere to return to and left the board.");
                return;
            }
            dest.Units.Add(u);
            if (debtCollected)
            {
                AwardAuthority(neg.PlayerIndex, 1, "Debt Collected");
                Reaction(neg, "Fine Print", $"A hired {u.Definition.Name} finished its contract and returned to {dest.Coord}. Debt Collected: +1 Authority.");
            }
        }

        // ---------------- the Split ----------------
        /// <summary>The duo took HP damage: it was removed (the remover scored 1). The owner keeps the Mole or the Shrew.</summary>
        void StartSplit(PlayerState owner, HexTileState at)
        {
            var c = NewChoice("split_keep", owner.PlayerIndex, "The Split",
                $"The Mole and Shrew were hit at {at.Coord} and split up. Choose who gets away (the other is removed).");
            c.Coord = at.Coord;
            AddOption(c, "Keep the Mole (Abduction, Tunnels and hiring): he escapes through a Tunnel");
            AddOption(c, "Keep the Shrew (Bounty and the Ledger): she runs to the nearest Black Market");
            c.CanSkip = false;
        }

        List<HexCoord> TunnelTiles(PlayerState p) =>
            Board.Values.Where(t => t.Tokens.Any(k => k.Type == TokenType.Tunnel && k.OwnerPlayerIndex == p.PlayerIndex)).Select(t => t.Coord).ToList();

        /// <summary>The Mole escapes: a Tunnel Token goes down on the duo's tile (if it has none), then he comes up at any
        /// Tunnel on the board. With no Tunnel on the board he stays where the duo was.</summary>
        void SplitKeepMole(PlayerState owner, HexCoord from)
        {
            if (TunnelTiles(owner).Count == 0)
            {
                FinishSplit(owner, from, "mole", "The Mole had no tunnel to escape through and stayed put");
                return;
            }
            PlaceTunnel(from, owner);
            var exits = TunnelTiles(owner).Where(c => CanAddUnitToTile(Board[c], owner.PlayerIndex) || c.Equals(from)).ToList();
            if (exits.Count <= 1) { FinishSplit(owner, exits.Count == 1 ? exits[0] : from, "mole", "The Mole dived into the tunnels"); return; }
            var ch = NewChoice("split_flee", owner.PlayerIndex, "The Split", $"The Mole dives into the tunnels at {from}. Click the Tunnel tile he comes up at.");
            ch.Tiles = exits; ch.Coord = from; ch.UnitIds.Add("mole"); ch.CanSkip = false;
        }

        /// <summary>The Shrew runs to the nearest Black Market with room; with none on the board, to a tile next to the duo's.</summary>
        void SplitKeepShrew(PlayerState owner, HexCoord from)
        {
            var bms = BlackMarketsOf(owner.PlayerIndex).Where(t => CanAddUnitToTile(t, owner.PlayerIndex)).ToList();
            if (bms.Count > 0)
            {
                int best = bms.Min(t => HexCoord.Distance(t.Coord, from));
                var near = bms.Where(t => HexCoord.Distance(t.Coord, from) == best).Select(t => t.Coord).ToList();
                if (near.Count == 1) { FinishSplit(owner, near[0], "shrew", "The Shrew ran to the nearest Black Market"); return; }
                var cb = NewChoice("split_flee", owner.PlayerIndex, "The Split", "The Shrew runs to the nearest Black Market: click which one.");
                cb.Tiles = near; cb.Coord = from; cb.UnitIds.Add("shrew"); cb.CanSkip = false;
                return;
            }
            var spots = from.GetNeighbors().Where(n => Board.ContainsKey(n) && CanAddUnitToTile(Board[n], owner.PlayerIndex)).ToList();
            if (spots.Count == 0) { FinishSplit(owner, from, "shrew", "The Shrew had nowhere to run and stayed put"); return; }
            if (spots.Count == 1) { FinishSplit(owner, spots[0], "shrew", "The Shrew ran"); return; }
            var c = NewChoice("split_flee", owner.PlayerIndex, "The Split", $"You have no Black Market: click a tile next to {from} for the Shrew to run to.");
            c.Tiles = spots; c.Coord = from; c.UnitIds.Add("shrew"); c.CanSkip = false;
        }

        void FinishSplit(PlayerState owner, HexCoord at, string keep, string how = null)
        {
            SpawnUnit(at, keep, owner, 1, true);
            string who = keep == "mole" ? "Mole" : "Shrew";
            Log($"The Split: {(how ?? $"the {who} fled")} ({at}).");
            Reaction(owner, "The Split", $"The Mole and Shrew split up. The {who} got away to {at}" +
                (keep == "mole" ? ". Without the Shrew, nobody can buy from the Ledger." : ". Without the Mole, you can't abduct, use the Tunnel Network or hire mercenaries."));
        }

        /// <summary>After every command: a duo hurt by something other than a battle (poison, Volley, Barrage...) splits too.</summary>
        public void SweepNegotiators()
        {
            var neg = NegotiatorPlayer;
            if (neg == null) return;
            SweepBounties(neg);
            if (PendingBattle != null) return;
            var duo = AllUnits.FirstOrDefault(u => u.OwnerPlayerIndex == neg.PlayerIndex && u.Definition.Id == "mole_and_shrew" && u.CurrentHP < u.MaxHP);
            if (duo == null) return;
            var t = FindUnitTile(duo);
            BeginRemovalEvent();
            RemoveUnitFromBoard(t, duo, CurrentTurnPlayerIndex != neg.PlayerIndex ? CurrentTurnPlayerIndex : -1);
        }

        // ---------------- battles ----------------
        void NegotiatorAfterDamage(PendingBattleState pb)
        {
            var neg = NegotiatorPlayer;
            foreach (var u in pb.AttackerUnits.Concat(pb.DefenderUnits).ToList())
            {
                bool attacker = pb.AttackerUnits.Contains(u);
                int foe = attacker ? pb.Defender.PlayerIndex : pb.Attacker.PlayerIndex;
                var t = FindUnitTile(u);
                u.KnockoffRoll = -1;
                if (u.WeakPoint)
                {
                    u.WeakPoint = false;
                    if (t == null) continue;
                    int extra = 1;
                    var foes = attacker ? pb.DefenderUnits : pb.AttackerUnits;
                    if (neg != null && u.OwnerPlayerIndex != neg.PlayerIndex && foes.Any(x => x.OwnerPlayerIndex == neg.PlayerIndex && IsSnatchling(x) && !IsHired(x) && FindUnitTile(x) != null))
                        extra++;   // Exploit: the Negotiators' own Snatchlings hit Weak Points harder
                    Log($"Weak Point: {Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name} takes {extra} extra HP.");
                    Hurt(t, u, extra, foe);
                }
            }
        }

        void Hurt(HexTileState t, UnitInstance u, int hp, int remover)
        {
            u.CurrentHP -= hp;
            if (u.CurrentHP <= 0) { BeginRemovalEvent(); RemoveUnitFromBoard(t, u, remover); }
        }

        /// <summary>Abduction rests a faction for one turn: the one abducted from on the Negotiators' last turn is safe now.</summary>
        bool AbductionRested(PlayerState neg, int seat) =>
            seat == neg.AbductLastSeat && TurnNumber > neg.AbductLastTurn && TurnNumber - neg.AbductLastTurn <= Players.Count;

        // ---------------- Recruit ----------------
        bool TryNegotiatorRecruit(PlayerState p)
        {
            var bms = BlackMarketsOf(p.PlayerIndex).Where(t => CanAddUnitToTile(t, p.PlayerIndex)).ToList();
            if (bms.Count == 0) return Nope("Recruit places a unit at a Black Market, and none of yours has room.");
            var stall = StallRecruitable(p);
            if (UnitSupplyLeft(p, "thug") <= 0 && stall.Count == 0)
                return Nope("All your Thugs are on the board and nothing in your stall can be recruited.");
            MainPhaseActionsRemaining--;
            MarkUsed("snatch_recruit");
            var c = NewChoice("snatch_recruit", p.PlayerIndex, "Recruit", "Recruit a Thug, or one of the units in the Mole's stall (a special unit costs 1 Gold each time). Choose the unit and the Black Market it joins.");
            foreach (var t in bms)
            {
                if (UnitSupplyLeft(p, "thug") > 0)
                {
                    AddOption(c, $"Thug at {t.Coord} ({UnitSupplyLeft(p, "thug")} left)");
                    c.UnitIds.Add($"thug@{t.Coord.q},{t.Coord.r}");
                }
                foreach (int i in stall)
                {
                    var item = Stall[i];
                    AddOption(c, $"{item.Def.Name} from the stall at {t.Coord}" + (item.Special ? " (1 Gold)" : ""));
                    c.UnitIds.Add($"stall{i}@{t.Coord.q},{t.Coord.r}");
                }
            }
            c.CanSkip = true;   // cancelling gives the action back
            c.SkipLabel = "Cancel the Recruit";
            OnStateChanged?.Invoke();
            return true;
        }

        /// <summary>The stall slots the Negotiators can recruit from right now: a basic unit while its supply has one left, a
        /// special unit for 1 Gold each time (as many as they can pay for).</summary>
        List<int> StallRecruitable(PlayerState p)
        {
            var list = new List<int>();
            for (int i = 0; i < Stall.Count; i++)
            {
                var item = Stall[i];
                if (item.Special) { if (p.ResourcePile.Contains(ResourceType.Gold)) list.Add(i); }   // 1 Gold each time, as many as they can pay for
                else if (item.FromSeat >= 0 && item.FromSeat < Players.Count && UnitSupplyLeft(Players[item.FromSeat], item.Def.Id) > 0) list.Add(i);
            }
            return list;
        }

        // ---------------- the Negotiators' own abilities ----------------
        void AddNegotiators(List<AbilitySpec> L, PlayerState p, int me)
        {
            Func<HexTileState> moleTile = () => { var m = MoleOf(me); return m == null ? null : FindUnitTile(m); };
            Func<HexTileState> shrewTile = () => { var s = ShrewOf(me); return s == null ? null : FindUnitTile(s); };

            // Back in Business: discard 1 relic card to bring back the missing half (or one of them at a Black Market)
            Func<List<string>> missing = () =>
            {
                bool duo = AllUnits.Any(u => u.OwnerPlayerIndex == me && u.Definition.Id == "mole_and_shrew");
                bool mole = AllUnits.Any(u => u.OwnerPlayerIndex == me && u.Definition.Id == "mole");
                bool shrew = AllUnits.Any(u => u.OwnerPlayerIndex == me && u.Definition.Id == "shrew");
                if (duo || (mole && shrew)) return new List<string>();
                if (mole) return new List<string> { "shrew" };
                if (shrew) return new List<string> { "mole" };
                return BlackMarketWithRoom(p) != null ? new List<string> { "mole", "shrew" } : new List<string>();
            };
            L.Add(new AbilitySpec
            {
                Id = "back_in_business", Name = "Back in Business", Phase = TurnPhase.ExcavationPhase, Target = AbilityTarget.None,
                Summary = "Once per Excavation phase: discard 1 relic card to place the missing Mole or Shrew on the other's tile, where they rejoin as the duo at 0/0/2. If neither is on the board, place one of them at a Black Market.",
                Check = pl => Uses("back_in_business") > 0 ? "Already used this Excavation phase." : pl.RelicHand.Count == 0 ? "You need a relic card in hand to discard." :
                              missing().Count == 0 ? "The Mole and Shrew are both on the board (or you have no Black Market with room)." : null,
                Choices = (pl, a, b) =>
                {
                    var ms = missing(); var o = new List<string>();
                    foreach (var card in pl.RelicHand.Take(6))
                        foreach (var m in ms) o.Add($"Discard {card.Name}: bring back the {(m == "mole" ? "Mole" : "Shrew")}");
                    return o;
                },
                Run = (pl, a, b, o) =>
                {
                    var ms = missing();
                    if (ms.Count == 0 || pl.RelicHand.Count == 0) return false;
                    int ci = Mathf.Clamp(o / ms.Count, 0, Mathf.Min(6, pl.RelicHand.Count) - 1);
                    string who = ms[o % ms.Count];
                    var card = pl.RelicHand[ci];
                    var other = AllUnits.FirstOrDefault(u => u.OwnerPlayerIndex == me && (u.Definition.Id == "mole" || u.Definition.Id == "shrew"));
                    HexCoord at;
                    if (other != null)
                    {
                        var t = FindUnitTile(other);
                        t.Units.Remove(other);
                        at = t.Coord;
                        SpawnUnit(at, "mole_and_shrew", pl, 1, true);
                        Log($"Back in Business: the Mole and Shrew are a duo again at {at}.");
                    }
                    else
                    {
                        var bm = BlackMarketWithRoom(pl);
                        if (bm == null) return false;
                        at = bm.Coord;
                        SpawnUnit(at, who, pl, 1, true);
                        Log($"Back in Business: the {(who == "mole" ? "Mole" : "Shrew")} reopens shop at {at}.");
                    }
                    pl.RelicHand.RemoveAt(ci);
                    RelicDiscardPile.Add(card);
                    MarkUsed("back_in_business");
                    return true;
                }
            });

            // Abduction (Mole)
            Func<HexTileState, bool> abductable = t =>
            {
                var mt = moleTile();
                return mt != null && !t.Coord.Equals(mt.Coord) && HexCoord.Distance(t.Coord, mt.Coord) <= 3 && t.EffectiveTerrain != TileTerrainType.Stream &&
                       t.Units.Any(u => u.OwnerPlayerIndex != me && !u.Definition.IsSpecialUnit && u.Definition.Id != "chrysalis" && !IsHired(u) && !u.Contracted && !AbductionRested(p, u.OwnerPlayerIndex));
            };
            L.Add(new AbilitySpec
            {
                Id = "abduction", Name = "Abduction", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Main action, once per turn (the Mole): place a Tunnel Token on the Mole's tile and on a non-stream tile up to 3 tiles away and steal 1 enemy basic unit there (never a Chrysalis). " +
                          $"It goes into your stall ({StallSize} slots; when it is full you choose which one it replaces, or keep the stall as it is). Every other player can buy copies of the stall's units, once per turn " +
                          "(1 resource, paid to you, +1 Authority); each comes out at one of the buyer's buildings as a Contracted unit in a brown hat (+1 Attack and +1 Defense, keeping its abilities when its owner meets their requirements). " +
                          "The faction you abduct from can't be abducted from again on your next turn" + (p.AbductLastSeat >= 0 && AbductionRested(p, p.AbductLastSeat) ? $" ({Players[p.AbductLastSeat].DisplayName} is safe this turn)." : "."),
                Prompt1 = "Click a tile up to 3 tiles from the Mole with an enemy basic unit.",
                Check = pl => Uses("abduction") > 0 ? "Already abducted this turn." : MainPhaseActionsRemaining <= 0 ? "No Main phase actions left." :
                              moleTile() == null ? "The Mole isn't on the board." : Board.Values.Any(abductable) ? null : "No enemy basic unit within 3 tiles of the Mole (off the streams) that you didn't abduct from last turn.",
                Legal1 = (pl, t) => abductable(t),
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a]; var mt = moleTile();
                    var victim = t.Units.Where(u => u.OwnerPlayerIndex != me && !u.Definition.IsSpecialUnit && u.Definition.Id != "chrysalis" && !IsHired(u) && !u.Contracted && !AbductionRested(pl, u.OwnerPlayerIndex)).OrderByDescending(u => u.EffectiveAttack).FirstOrDefault();
                    if (victim == null || mt == null) return false;
                    MarkUsed("abduction");
                    pl.AbductLastSeat = victim.OwnerPlayerIndex; pl.AbductLastTurn = TurnNumber;
                    MainPhaseActionsRemaining--;
                    PlaceTunnel(mt.Coord, pl); PlaceTunnel(a, pl);
                    string vname = $"{Players[victim.OwnerPlayerIndex].DisplayName}'s {victim.Definition.Name}";
                    BeginRemovalEvent();
                    RemoveUnitFromBoard(t, victim, me);
                    Log($"Abduction! The Mole tunnelled to {a} and snatched {vname}.");
                    AddToStall(pl, victim.Definition, victim.OwnerPlayerIndex, $"The Mole stole {vname}.");
                    return true;
                }
            });

            // Tunnel Network (Move action)
            Func<HexTileState, bool> tunnel = t => t.Tokens.Any(k => k.Type == TokenType.Tunnel && k.OwnerPlayerIndex == me);
            Func<HexTileState, List<UnitInstance>> movers = t => t.Units.Where(u => u.OwnerPlayerIndex == me && !u.CannotMoveThisTurn && !u.IsTrapped && !u.HasMovedThisTurn).ToList();
            L.Add(new AbilitySpec
            {
                Id = "tunnel_network", Name = "Tunnel Network", Phase = TurnPhase.MainPhase, Target = AbilityTarget.TwoTiles,
                Summary = "Move action: your units on a tile with one of your Tunnel Tokens travel to any other tile with one.",
                Prompt1 = "Click a Tunnel tile with your units.", Prompt2 = "Click the Tunnel tile to come out at.",
                Check = pl => moleTile() == null ? "The Mole is off the board: no tunnelling without him." :
                              MainPhaseActionsRemaining <= 0 && FreeMoveActions <= 0 ? "No Main phase actions left." :
                              Board.Values.Count(tunnel) < 2 ? "You need 2 Tunnel Tokens on the board." :
                              Board.Values.Any(t => tunnel(t) && movers(t).Count > 0) ? null : "None of your units that can still move stands on a Tunnel tile.",
                Legal1 = (pl, t) => tunnel(t) && movers(t).Count > 0,
                Legal2 = (pl, t1, t2) => t2 != t1 && tunnel(t2) && CanAddUnitToTile(t2, me),
                Run = (pl, a, b, o) =>
                {
                    var from = Board[a]; var to = Board[b];
                    var go = movers(from).Take(Mathf.Max(0, RoomOnTile(to, me))).ToList();
                    if (go.Count == 0) return false;
                    if (FreeMoveActions > 0) FreeMoveActions--; else MainPhaseActionsRemaining--;
                    foreach (var u in go) { from.Units.Remove(u); to.Units.Add(u); u.HasMovedThisTurn = true; NoteTravel(u, a, b, TravelKind.Burrow); }
                    Log($"Tunnel Network: {go.Count} unit(s) went underground at {a} and came up at {b}.");
                    return true;
                }
            });

            // Bounty (the Shrew, free, once per Main phase): mark an enemy special unit
            Func<UnitInstance, bool> bountyable = u => u.OwnerPlayerIndex != me && u.Definition.IsSpecialUnit && !u.Bounty && !u.BountyCopy && !IsHired(u);
            L.Add(new AbilitySpec
            {
                Id = "bounty", Name = "Bounty", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Free (no action), once per Main phase (the Shrew): put a Bounty on 1 enemy special unit (not a hired mercenary). When it dies, by anyone's hand, you gain 1 Authority and the player who removed it gains 1 Gold, " +
                          "and it joins your stall: every other player can buy copies of it, once per turn, for 1 Gold (you gain 2 Authority, and 1 more when that copy dies). Bought copies are Contracted (+1 Attack and +1 Defense, keeping its abilities when their owner meets the requirements).",
                Prompt1 = "Click a tile with an enemy special unit.",
                Check = pl => Uses("bounty") > 0 ? "Already placed a Bounty this Main phase." : shrewTile() == null ? "The Shrew isn't on the board." :
                              AllUnits.Any(bountyable) ? null : "No enemy special unit to put a Bounty on.",
                Legal1 = (pl, t) => t.Units.Any(bountyable),
                Choices = (pl, a, b) => Board.TryGetValue(a, out var t) && t.Units.Count(bountyable) > 1
                    ? t.Units.Where(bountyable).Select(u => $"Bounty on {Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name}").ToList() : null,
                Run = (pl, a, b, o) =>
                {
                    var list = Board[a].Units.Where(bountyable).ToList();
                    if (list.Count == 0) return false;
                    var u = list[Mathf.Clamp(o, 0, list.Count - 1)];
                    u.Bounty = true;
                    _bountyLive[u.InstanceId] = new BountyMark { Def = u.Definition, Seat = u.OwnerPlayerIndex };
                    MarkUsed("bounty");
                    Log($"Bounty: the Shrew put a price on {Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name}.");
                    Reaction(Players[u.OwnerPlayerIndex], "Bounty", $"The Shrew put a Bounty on your {u.Definition.Name}. If it dies, the Negotiators gain 1 Authority, whoever removed it gains 1 Gold, and the Negotiators sell copies of it.");
                    return true;
                }
            });
        }

        /// <summary>Snitches: the player who controls one may, once per turn in their Main phase, look at another player's hand.</summary>
        void AddSappers(List<AbilitySpec> L, PlayerState p, int me)
        {
            if (!AllUnits.Any(u => u.OwnerPlayerIndex == me && u.Definition.Id == "sapper")) return;
            var others = Players.Where(x => x != p).ToList();
            L.Add(new AbilitySpec
            {
                Id = "sapper", Name = "Snitch: snoop", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None, General = !IsNegotiator(p),
                Summary = "Free (no action), once per turn while you control a Snitch: look at another player's hand of your choice.",
                Check = pl => Uses("sapper") > 0 ? "Already snooped this turn." : null,
                Choices = (pl, a, b) => others.Select(x => $"Look at {x.DisplayName}'s hand ({x.RelicHand.Count} cards)").ToList(),
                Run = (pl, a, b, o) =>
                {
                    var who = others[Mathf.Clamp(o, 0, others.Count - 1)];
                    MarkUsed("sapper");
                    string what = who.RelicHand.Count == 0 ? "no cards" : string.Join(", ", who.RelicHand.Select(x => x.Name));
                    if (!_snooped.TryGetValue(me, out var seen)) _snooped[me] = seen = new HashSet<int>();
                    seen.Add(who.PlayerIndex);
                    var show = NewChoice("deal_whisper_show", me, "Snitch", $"Your Snitch snooped: {who.DisplayName} has {what}." +
                        (AllUnits.Any(u => u.OwnerPlayerIndex == me && u.Definition.Id == "bandit") ? " A Thief of yours can Swipe a card from them this turn." : ""));
                    AddOption(show, "Got it");
                    Log($"{pl.DisplayName}'s Snitch looked at {who.DisplayName}'s hand.");
                    return true;
                }
            });
        }

        /// <summary>Thieves: Swipe, once per Main phase, take 1 relic card from a player whose hand you looked at with a
        /// Snitch this turn. That player can't be swiped by you again for the next two rounds.</summary>
        void AddBandits(List<AbilitySpec> L, PlayerState p, int me)
        {
            if (!AllUnits.Any(u => u.OwnerPlayerIndex == me && u.Definition.Id == "bandit")) return;
            Func<List<PlayerState>> marks = () => Players.Where(x => x != p && Snooped(me, x.PlayerIndex) && !SwipeResting(me, x.PlayerIndex) && x.RelicHand.Count > 0).ToList();
            L.Add(new AbilitySpec
            {
                Id = "swipe", Name = "Thief: Swipe", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None, General = !IsNegotiator(p),
                Summary = "Free (no action), once per Main phase while you control a Thief: take 1 relic card of your choice from a player whose hand you looked at with a Snitch this turn. You can't swipe from that player again for the next two rounds.",
                Check = pl => Uses("swipe") > 0 ? "Already swiped this Main phase." :
                              marks().Count > 0 ? null : "Look at a player's hand with a Snitch first (and not one you swiped in the last two rounds).",
                Choices = (pl, a, b) => marks().SelectMany(x => x.RelicHand.Select(rc => $"Take {rc.Name} from {x.DisplayName}")).ToList(),
                Run = (pl, a, b, o) =>
                {
                    PlayerState victim = null; RelicCardDef taken = null; int k = 0;
                    foreach (var x in marks()) foreach (var rc in x.RelicHand) { if (k++ == o) { victim = x; taken = rc; } }
                    if (victim == null) return false;
                    victim.RelicHand.Remove(taken);
                    pl.RelicHand.Add(taken);
                    _swipedRound[$"{me}>{victim.PlayerIndex}"] = RoundNumber;
                    MarkUsed("swipe");
                    Log($"{pl.DisplayName}'s Thief swiped a relic card from {victim.DisplayName}.");
                    Reaction(victim, "Swiped!", $"{pl.DisplayName}'s Thief stole your {taken.Name}.");
                    return true;
                }
            });
        }

        /// <summary>A Snitch blew up a building on a Tunnel tile: the blast caves the tunnel in, and every Negotiators unit on
        /// that tile has to escape through the network to another Tunnel tile (the Negotiators choose which).</summary>
        void SapperCaveIn(HexTileState t)
        {
            var neg = NegotiatorPlayer;
            if (neg == null || !t.Tokens.Any(k => k.Type == TokenType.Tunnel && k.OwnerPlayerIndex == neg.PlayerIndex)) return;
            var mine = t.Units.Where(u => u.OwnerPlayerIndex == neg.PlayerIndex).ToList();
            if (mine.Count == 0) return;
            var exits = Board.Values.Where(x => x != t && x.Tokens.Any(k => k.Type == TokenType.Tunnel && k.OwnerPlayerIndex == neg.PlayerIndex) && CanAddUnitToTile(x, neg.PlayerIndex))
                                    .Select(x => x.Coord).ToList();
            if (exits.Count == 0) { Log($"The blast shook the tunnel at {t.Coord}, but there was no other Tunnel to escape to."); return; }
            if (exits.Count == 1) { TunnelEscape(neg, t.Coord, exits[0]); return; }
            var c = NewChoice("sapper_tunnel", neg.PlayerIndex, "Cave-in!", $"A Snitch blew up a building on your Tunnel at {t.Coord}. Your units there have to escape underground: click the Tunnel tile they come out at.");
            c.Tiles = exits; c.Coord = t.Coord; c.CanSkip = false;
        }

        void TunnelEscape(PlayerState neg, HexCoord from, HexCoord to)
        {
            var a = Board[from]; var b = Board[to];
            var go = a.Units.Where(u => u.OwnerPlayerIndex == neg.PlayerIndex).Take(Mathf.Max(0, RoomOnTile(b, neg.PlayerIndex))).ToList();
            foreach (var u in go) { a.Units.Remove(u); b.Units.Add(u); NoteTravel(u, from, to, TravelKind.Burrow); }
            Log($"Cave-in: {go.Count} Shrewd Negotiators unit(s) fled through the tunnels from {from} to {to}.");
            Reaction(neg, "Cave-in", $"A Snitch's blast at {from} forced {go.Count} of your units through the tunnels to {to}.");
        }

        // ---------------- deals: other players hire and buy ----------------
        public static readonly string[] DealNames = { "Hire a mercenary", "Hire two mercenaries", "Weak Point", "Stimulant", "Extended Contract", "Knockoff Blade" };
        public static readonly string[] MercIds = { "thug", "bandit", "sapper" };

        /// <summary>How many of a Snatchling the Mole can hire out: the ones waiting at the Black Markets plus the rest of the supply.</summary>
        public int MercsForHire(PlayerState neg, string id) =>
            SnatchlingStock(neg.PlayerIndex).Count(u => u.Definition.Id == id) + UnitSupplyLeft(neg, id);

        /// <summary>A mercenary's Attack/Defense/HP, from the Negotiators' unit card.</summary>
        public static string MercStats(PlayerState neg, string id)
        {
            var d = neg?.Faction?.Units.FirstOrDefault(x => x.Id == id);
            return d == null ? "" : $"{d.BaseAttack}/{d.BaseDefense}/{d.BaseMaxHP}";
        }

        /// <summary>A mercenary's card in one line: name, Attack/Defense/HP and what it does.</summary>
        public static string MercCard(PlayerState neg, string id)
        {
            var d = neg?.Faction?.Units.FirstOrDefault(x => x.Id == id);
            return d == null ? SnatchName(id) : $"<b>{d.Name}</b> {d.BaseAttack}/{d.BaseDefense}/{d.BaseMaxHP} (Attack/Defense/HP), {(d.IsSpecialUnit ? "special" : "basic")}: {d.AbilitiesText}";
        }

        public string DealProblem(PlayerState buyer, int o)
        {
            var neg = NegotiatorPlayer;
            int me = buyer.PlayerIndex;
            if (neg == null || neg == buyer) return "Only the other players deal with the Shrewd Negotiators.";
            if (buyer.PlayerIndex == CurrentTurnPlayerIndex && Uses("shrewd_deal") > 0) return "You already made a deal this turn.";
            bool mole = MoleOf(neg.PlayerIndex) != null, shrew = ShrewOf(neg.PlayerIndex) != null;
            int spend = buyer.SpendableCount;
            switch (o)
            {
                case 0: case 1:
                {
                    int n = o + 1;
                    if (!mole) return "Hiring needs the Mole on the board.";
                    int have = MercIds.Sum(id => MercsForHire(neg, id));
                    if (have < n) return n == 1 ? "Every Thug, Thief and Snitch is already out." : "There aren't 2 mercenaries left to hire.";
                    if (spend < n) return $"Hiring {n} costs {n} resource(s).";
                    if (!Board.Values.Any(t => (t.Units.Any(u => u.OwnerPlayerIndex == me) || (t.Building != null && t.Building.OwnerPlayerIndex == me)) && RoomOnTile(t, me) >= n))
                        return "None of your tiles has room for them.";
                    return null;
                }
            }
            if (!shrew) return "The Ledger needs the Shrew on the board.";
            switch (o)
            {
                case 2: return spend < 2 ? "A Weak Point costs 2 resources." : WeakPointsOut >= WeakPointSupply ? "All 4 Weak Point markers are in use." :
                               AllUnits.Any(u => u.OwnerPlayerIndex != me && !u.WeakPoint) ? null : "No enemy unit to mark.";
                case 3: return spend < 1 ? "A Stimulant costs 1 resource." : AllUnits.Any(u => u.OwnerPlayerIndex == me && u.StimTurns == 0 && !IsRooted(u)) ? null : "You have no unit to give it to.";
                case 4: return spend < 1 ? "Extending your contracts costs 1 resource." : AllUnits.Any(u => u.OwnerPlayerIndex == me && u.HiredFromSeat == neg.PlayerIndex) ? null : "You have no hired mercenaries to extend.";
                case 5: return spend < 1 ? "A Knockoff Blade costs 1 resource." : AllUnits.Any(u => u.OwnerPlayerIndex == me && !u.KnockoffBlade) ? null : "You have no unit to arm.";
            }
            return "That deal isn't on offer.";
        }

        void AddShrewdDeals(List<AbilitySpec> L, PlayerState p, int me)
        {
            var neg = NegotiatorPlayer;
            if (neg == null || neg == p || BlackMarketsOf(neg.PlayerIndex).Count == 0) return;
            if (MoleOf(neg.PlayerIndex) == null && ShrewOf(neg.PlayerIndex) == null) return;
            L.Add(new AbilitySpec
            {
                Id = "shrewd_deal", Name = "Deal with the Shrewd Negotiators", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None, General = true,
                Summary = "Free, once per turn in your Main phase: hire a Thug, a Thief or a Snitch through the Mole's tunnels (1 resource each, up to 2; they fight for you for 2 of your turns) or buy from the Shrew's Ledger. The Negotiators gain 1 Authority per deal, and your payment goes to them.",
                Check = pl => Uses("shrewd_deal") > 0 ? "You already made a deal this turn." :
                              Enumerable.Range(0, DealNames.Length).Any(i => DealProblem(pl, i) == null) ? null : "No deal you can afford right now.",
                Choices = (pl, a, b) => new List<string>
                {
                    "Hire 1 Thug, Thief or Snitch (1 resource)", "Hire 2 mercenaries, any mix (2 resources)", "Weak Point: mark an enemy unit (2 resources)",
                    "Stimulant: 1 of your units gets +1 movement this turn, then can't move or attack on your next turn (1 resource)",
                    "Extended Contract: all your hired mercenaries stay 2 more of your turns (1 resource)",
                    "Knockoff Blade: equip one of your units; when it attacks, +0 to +3 Attack, and a 0 breaks it (1 resource)"
                },
                Run = (pl, a, b, o) =>
                {
                    var why = DealProblem(pl, o);
                    if (why != null) return Nope(why);
                    MarkUsed("shrewd_deal");
                    AwardAuthority(neg.PlayerIndex, 1, $"A deal with {pl.DisplayName}");
                    OpenDeal(pl, neg, o);
                    return true;
                }
            });
        }

        // ---------------- the stall: abducted and Bounty units ----------------
        /// <summary>Why a player can't buy from this stall slot right now (null when they can).</summary>
        public string StallProblem(PlayerState buyer, int slot)
        {
            var neg = NegotiatorPlayer;
            if (neg == null || neg == buyer) return "Only the other players buy from the stall.";
            if (slot < 0 || slot >= Stall.Count) return "That slot is empty.";
            if (buyer.PlayerIndex == CurrentTurnPlayerIndex && Uses("buy_stall") > 0) return "You already bought from the stall this turn.";
            var item = Stall[slot];
            if (buyer.Faction != null && item.Def.Faction == buyer.Faction.Id) return "That's one of your own faction's units: you can't buy it back from the stall.";
            if (item.Special) { if (!buyer.ResourcePile.Contains(ResourceType.Gold)) return "A special unit costs 1 Gold."; }
            else
            {
                if (buyer.SpendableCount < 1) return "It costs 1 resource.";
                if (item.FromSeat < 0 || item.FromSeat >= Players.Count || UnitSupplyLeft(Players[item.FromSeat], item.Def.Id) <= 0)
                    return $"No {item.Def.Name} is left in its supply.";
            }
            return PurchaseDropTiles(buyer).Count == 0 ? "None of your buildings has room for it." : null;
        }

        public static string StallPrice(StolenUnit item) => item.Special ? "1 Gold" : "1 resource";

        /// <summary>Puts a unit in the stall. A unit already there isn't added twice; a full stall asks the Negotiators which
        /// slot it replaces (or to keep the stall as it is).</summary>
        void AddToStall(PlayerState neg, UnitDef def, int fromSeat, string what)
        {
            def = BaseDef(def, fromSeat);
            if (Stall.Any(x => x.Def.Id == def.Id && x.FromSeat == fromSeat))
            {
                Log($"{what} The stall already sells the {def.Name}.");
                return;
            }
            if (Stall.Count < StallSize)
            {
                Stall.Add(new StolenUnit { Def = def, FromSeat = fromSeat });
                Announce("The Mole's stall", $"{what} The {def.Name} is now in the Shrewd Negotiators' stall: every other player can buy a copy, once per turn, for {StallPrice(Stall[Stall.Count - 1])}.");
                return;
            }
            var c = NewChoice("stall_replace", neg.PlayerIndex, "The stall is full", $"{what} Your stall is full: choose which unit the {def.Name} replaces, or keep the stall as it is.");
            foreach (var x in Stall) AddOption(c, $"Replace the {x.Def.Name} ({Players[x.FromSeat].DisplayName})");
            AddOption(c, "Keep the stall as it is");
            c.UnitIds.Add(def.Id); c.Number = fromSeat; c.CanSkip = false;
        }

        /// <summary>The faction's own unit card for a unit (never a Contracted unit's stripped copy).</summary>
        UnitDef BaseDef(UnitDef def, int seat)
        {
            string id = def.ModelId;
            if (seat >= 0 && seat < Players.Count && Players[seat].Faction != null)
            {
                var d = Players[seat].Faction.Units.FirstOrDefault(x => x.Id == id);
                if (d != null) return d;
            }
            return def;
        }

        /// <summary>The stall: buy a copy of an abducted or Bounty unit (once per turn; 1 resource for a basic unit, 1 Gold for a special one).</summary>
        void AddStallPurchase(List<AbilitySpec> L, PlayerState p, int me)
        {
            var neg = NegotiatorPlayer;
            if (neg == null || neg == p || Stall.Count == 0) return;
            L.Add(new AbilitySpec
            {
                Id = "buy_stall", Name = "Buy from the Mole's stall", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None, General = true,
                Summary = "Free (no action), once per turn in your Main phase: buy a copy of a unit in the Shrewd Negotiators' stall, 1 resource for a basic unit (+1 Authority to them) or 1 Gold for a special unit (+2 Authority to them). " +
                          "It comes out at one of your buildings with +1 Attack and +1 Defense, keeping its abilities (usable only when you meet their requirements), and is Contracted: if it deals damage to the Negotiators' units, it runs back to the Mole or the Shrew after the battle.",
                Check = pl => Uses("buy_stall") > 0 ? "You already bought from the stall this turn." :
                              Enumerable.Range(0, Stall.Count).Any(i => StallProblem(pl, i) == null) ? null : "Nothing in the stall you can buy right now.",
                Choices = (pl, a, b) => Stall.Select(x => $"Buy a {x.Def.Name} ({StallPrice(x)})").ToList(),
                Run = (pl, a, b, o) =>
                {
                    var why = StallProblem(pl, o);
                    if (why != null) return Nope(why);
                    var item = Stall[o];
                    MarkUsed("buy_stall");
                    var c = NewChoice("stall_place", me, "The Mole's stall", $"Click one of your buildings: the {item.Def.Name} comes out there.");
                    c.Tiles = PurchaseDropTiles(pl); c.CanSkip = false; c.UnitIds.Add(item.Def.Id); c.UnitIds.Add(item.Special ? "special" : "basic"); c.Number = item.FromSeat;
                    if (item.Special)
                    {
                        MoveResource(pl, neg, ResourceType.Gold);
                        AwardAuthority(neg.PlayerIndex, 2, $"Sold a {item.Def.Name} to {pl.DisplayName}");
                    }
                    else
                    {
                        AwardAuthority(neg.PlayerIndex, 1, $"Sold a stolen {item.Def.Name} to {pl.DisplayName}");
                        AskDealPay(pl, neg, 1);
                    }
                    Reaction(neg, "The Mole's stall", $"{pl.DisplayName} bought a {item.Def.Name} from your stall (+{(item.Special ? 2 : 1)} Authority).");
                    return true;
                }
            });
        }

        // ---------------- Bounties, Knockoff Blades and Contracts ----------------
        /// <summary>After every command: Bounty units that died go up for sale; dead Bounty copies score the Negotiators 1.</summary>
        void SweepBounties(PlayerState neg)
        {
            if (_bountyLive.Count > 0)
            {
                var live = new HashSet<string>(AllUnits.Where(u => u.Bounty).Select(u => u.InstanceId));
                foreach (var kv in _bountyLive.ToList())
                    if (!live.Contains(kv.Key))
                    {
                        _bountyLive.Remove(kv.Key);
                        var mark = kv.Value;
                        int killer = _bountyKiller.TryGetValue(kv.Key, out var k) ? k : -1;
                        _bountyKiller.Remove(kv.Key);
                        AwardAuthority(neg.PlayerIndex, 1, $"Bounty collected on the {mark.Def.Name}");
                        string by = "";
                        if (killer >= 0 && killer < Players.Count && killer != mark.Seat)
                        {
                            GainSpecificResourceFromDeck(Players[killer], ResourceType.Gold);
                            Log($"Bounty: {Players[killer].DisplayName} collects 1 Gold for removing the {mark.Def.Name}.");
                            by = killer == neg.PlayerIndex ? " The Negotiators removed it themselves and collect the 1 Gold reward." : $" {Players[killer].DisplayName} removed it and collects 1 Gold.";
                        }
                        AddToStall(neg, mark.Def, mark.Seat, $"Bounty collected: {Players[mark.Seat].DisplayName}'s {mark.Def.Name} is gone (+1 Authority to the Negotiators).{by}");
                    }
            }
            else _bountyKiller.Clear();
            if (_bountyCopiesLive.Count > 0)
            {
                var live = new HashSet<string>(AllUnits.Where(u => u.BountyCopy).Select(u => u.InstanceId));
                foreach (var id in _bountyCopiesLive.ToList())
                    if (!live.Contains(id))
                    {
                        _bountyCopiesLive.Remove(id);
                        AwardAuthority(neg.PlayerIndex, 1, "A Bounty unit died");
                    }
            }
        }

        /// <summary>After the battle dice: every attacking unit with a Knockoff Blade rolls a 4-sided die (0 to 3) for extra Attack.
        /// A 0 breaks the blade, and the Negotiators gain 1 Authority.</summary>
        void KnockoffBladeRolls(PendingBattleState pb)
        {
            foreach (var u in pb.AttackerUnits.Where(x => x.KnockoffBlade))
            {
                int r = EffectRoll(pb.Attacker.PlayerIndex, "Knockoff Blade", 4) - 1;
                u.KnockoffRoll = r;
                if (r > 0) { Log($"Knockoff Blade: {pb.Attacker.DisplayName}'s {u.Definition.Name} rolled +{r} Attack."); continue; }
                u.KnockoffBlade = false;
                Log($"Knockoff Blade: {pb.Attacker.DisplayName}'s {u.Definition.Name} rolled a 0 and the blade broke.");
                var neg = NegotiatorPlayer;
                if (neg != null) AwardAuthority(neg.PlayerIndex, 1, "A Knockoff Blade broke");
            }
        }

        /// <summary>Contracted: a bought unit whose side dealt damage to the Negotiators' units runs back to the nearest Mole or
        /// Shrew after the battle and works for them. A Bounty copy's controller may pay 1 Gold or 2 resources to keep it.</summary>
        void NegotiatorContractCheck(PendingBattleState pb)
        {
            var neg = NegotiatorPlayer;
            if (neg == null || (pb.Attacker != neg && pb.Defender != neg)) return;
            bool negAtk = pb.Attacker == neg;
            int dealt = negAtk ? pb.DamageToAttacker : pb.DamageToDefender;
            if (dealt <= 0) return;
            var other = negAtk ? pb.DefenderUnits : pb.AttackerUnits;
            foreach (var u in other.Where(x => x.Contracted && x.OwnerPlayerIndex != neg.PlayerIndex && FindUnitTile(x) != null).ToList())
            {
                var owner = Players[u.OwnerPlayerIndex];
                if (u.BountyCopy && (owner.ResourcePile.Contains(ResourceType.Gold) || owner.SpendableCount >= 2))
                {
                    var c = NewChoice("contract_keep", owner.PlayerIndex, "Contracted", $"Your {u.Definition.Name} hurt the Shrewd Negotiators and is about to run back to them. Pay to keep it?");
                    c.UnitIds.Add(u.InstanceId); c.OtherPlayer = neg.PlayerIndex;
                    AddOption(c, "Pay 1 Gold to keep it", owner.ResourcePile.Contains(ResourceType.Gold));
                    AddOption(c, "Pay 2 resources to keep it", owner.SpendableCount >= 2);
                    AddOption(c, "Let it go");
                    c.CanSkip = false;
                    continue;
                }
                ContractDefect(u, neg);
            }
        }

        void ContractDefect(UnitInstance u, PlayerState neg)
        {
            var from = FindUnitTile(u);
            if (from == null) return;
            var was = Players[u.OwnerPlayerIndex];
            var bosses = new[] { MoleOf(neg.PlayerIndex), ShrewOf(neg.PlayerIndex) }.Where(x => x != null).Select(FindUnitTile).Where(t => t != null).Distinct().ToList();
            u.OwnerPlayerIndex = neg.PlayerIndex;
            u.IsGuest = false;
            HexTileState dest = null;
            foreach (var bt in bosses.OrderBy(t => HexCoord.Distance(t.Coord, from.Coord)))
            {
                if (bt == from || RoomOnTile(bt, neg.PlayerIndex) > 0) { dest = bt; break; }
                dest = bt.Coord.GetNeighbors().Where(n => Board.ContainsKey(n) && RoomOnTile(Board[n], neg.PlayerIndex) > 0).Select(n => Board[n]).FirstOrDefault();
                if (dest != null) break;
            }
            if (dest != null && dest != from) { from.Units.Remove(u); dest.Units.Add(u); NoteTravel(u, from.Coord, dest.Coord, TravelKind.Burrow); }
            string where = dest != null ? dest.Coord.ToString() : from.Coord.ToString();
            Log($"Contracted: {was.DisplayName}'s {u.Definition.Name} turned on its buyer and ran to the Negotiators at {where}.");
            Reaction(was, "Contracted", $"Your {u.Definition.Name} hurt the Shrewd Negotiators, so it broke its contract and ran back to them at {where}.");
        }

        void OpenDeal(PlayerState buyer, PlayerState neg, int o)
        {
            int me = buyer.PlayerIndex;
            switch (o)
            {
                case 0: case 1:
                {
                    int n = o + 1;
                    string cards = string.Join("\n", MercIds.Select(id => MercCard(neg, id)));
                    var c = NewChoice("deal_hire_pick", me, "Hire mercenaries", (n > 1 ? "Choose the 2 mercenaries you hire (any mix of Thugs, Thieves and Snitches)." : "Choose the mercenary you hire: a Thug, a Thief or a Snitch.") + "\n" + cards);
                    c.Number = n; c.OtherPlayer = neg.PlayerIndex; c.CanSkip = false;
                    var combos = new List<string[]>();
                    if (n == 1) foreach (var id in MercIds) combos.Add(new[] { id });
                    else for (int x = 0; x < MercIds.Length; x++) for (int y = x; y < MercIds.Length; y++) combos.Add(new[] { MercIds[x], MercIds[y] });
                    foreach (var ids in combos)
                    {
                        if (!ids.GroupBy(i => i).All(g => MercsForHire(neg, g.Key) >= g.Count())) continue;
                        AddOption(c, string.Join(" and ", ids.Select(id => $"{SnatchName(id)} ({MercStats(neg, id)})")));
                        c.UnitIds.Add(string.Join(",", ids));
                    }
                    break;
                }
                case 2:
                {
                    var mine = AllUnits.Where(u => u.OwnerPlayerIndex == me).Select(FindUnitTile).Where(t => t != null).ToList();
                    var foes = AllUnits.Where(u => u.OwnerPlayerIndex != me && !u.WeakPoint)
                                       .OrderBy(u => mine.Count == 0 ? 0 : mine.Min(t => HexCoord.Distance(t.Coord, FindUnitTile(u).Coord))).Take(10).ToList();
                    var c = NewChoice("deal_weak", me, "Weak Point", "Choose the enemy unit to mark. In its next battle it takes 1 extra HP.");
                    c.CanSkip = false;
                    foreach (var u in foes) { AddOption(c, $"{Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name} at {FindUnitTile(u).Coord}"); c.UnitIds.Add(u.InstanceId); }
                    AskDealPay(buyer, neg, 2);
                    break;
                }
                case 3:
                {
                    var c = NewChoice("deal_stim", me, "Stimulant", "Choose the unit. It gets +1 tile of movement this turn, and on your next turn it can't move or attack.");
                    c.CanSkip = false;
                    foreach (var u in AllUnits.Where(u => u.OwnerPlayerIndex == me && u.StimTurns == 0 && !IsRooted(u)).Take(12)) { AddOption(c, $"{u.Definition.Name} at {FindUnitTile(u).Coord}"); c.UnitIds.Add(u.InstanceId); }
                    AskDealPay(buyer, neg, 1);
                    break;
                }
                case 4:
                {
                    var hires = AllUnits.Where(u => u.OwnerPlayerIndex == me && u.HiredFromSeat == neg.PlayerIndex).ToList();
                    foreach (var u in hires) u.HireTurnsLeft += 2;
                    Log($"Extended Contract: {buyer.DisplayName}'s {hires.Count} hired mercenar{(hires.Count == 1 ? "y stays" : "ies stay")} 2 more turns.");
                    Reaction(neg, "Extended Contract", $"{buyer.DisplayName} extended their contracts: {hires.Count} mercenar{(hires.Count == 1 ? "y" : "ies")} stay 2 more of their turns.");
                    AskDealPay(buyer, neg, 1);
                    break;
                }
                case 5:
                {
                    var c = NewChoice("deal_blade", me, "Knockoff Blade", "Choose the unit to equip. Whenever it attacks, it rolls a 4-sided die (0 to 3) after the battle dice and adds it to its Attack; a 0 breaks the blade.");
                    c.CanSkip = false;
                    foreach (var u in AllUnits.Where(u => u.OwnerPlayerIndex == me && !u.KnockoffBlade).Take(12)) { AddOption(c, $"{u.Definition.Name} at {FindUnitTile(u).Coord}"); c.UnitIds.Add(u.InstanceId); }
                    AskDealPay(buyer, neg, 1);
                    break;
                }
            }
        }

        void MoveResource(PlayerState from, PlayerState to, ResourceType r)
        {
            int i = from.ResourcePile.IndexOf(r);
            if (i < 0) return;
            from.ResourcePile.RemoveAt(i);
            to.ResourcePile.Add(r);
        }

        /// <summary>The buyer picks which resources pay for a deal; they go into the Negotiators' Resource Pile.</summary>
        void AskDealPay(PlayerState buyer, PlayerState neg, int n)
        {
            if (n <= 0 || buyer.SpendableCount == 0) return;
            var kinds = buyer.ResourcePile.Where(r => r != ResourceType.Rotten).Distinct().ToList();
            if (kinds.Count == 1) { for (int i = 0; i < n; i++) MoveResource(buyer, neg, kinds[0]); return; }
            var c = NewChoice("deal_pay", buyer.PlayerIndex, "Pay the Negotiators", n == 1 ? "Choose the resource to pay." : $"Choose resource 1 of {n} to pay.");
            AddResourceOptions(c, buyer);
            c.Number = n; c.OtherPlayer = neg.PlayerIndex; c.CanSkip = false;
        }

        void Hire(PlayerState buyer, PlayerState neg, List<string> ids, HexCoord dest)
        {
            var mole = MoleOf(neg.PlayerIndex);
            if (mole != null) PlaceTunnel(FindUnitTile(mole).Coord, neg);
            PlaceTunnel(dest, neg);
            var stock = SnatchlingStock(neg.PlayerIndex);
            var hired = new List<UnitInstance>();
            foreach (var id in ids)
            {
                // one waiting at a Black Market goes first; otherwise a fresh one comes out of the Negotiators' supply
                var u = stock.FirstOrDefault(x => x.Definition.Id == id && !hired.Contains(x));
                if (u != null) { var wasAt = FindUnitTile(u); wasAt.Units.Remove(u); Board[dest].Units.Add(u); NoteTravel(u, wasAt.Coord, dest, TravelKind.Burrow); }
                else u = SpawnUnit(dest, id, neg, 1, true).FirstOrDefault();
                if (u == null) continue;
                u.OwnerPlayerIndex = buyer.PlayerIndex; u.HiredFromSeat = neg.PlayerIndex; u.HireTurnsLeft = HireTurns; u.SapperUsed = false;
                hired.Add(u);
            }
            string names = string.Join(" and ", hired.Select(u => u.Definition.Name));
            Log($"Contractual Service: {buyer.DisplayName} hired {names}; they came out of a tunnel at {dest}.");
            Reaction(neg, "Contractual Service", $"{buyer.DisplayName} hired {names} (+1 Authority). They fight for {buyer.DisplayName} for 2 of their turns, then come home (Debt Collected).");
            AskDealPay(buyer, neg, hired.Count);
        }

        bool ResolveNegotiatorChoice(PendingChoiceState c, PlayerState p, int option, HexCoord tile, bool skip)
        {
            switch (c.Kind)
            {
                case "snatch_recruit":
                {
                    if (skip || option < 0)
                    {
                        MainPhaseActionsRemaining++;
                        AbilityUses.Remove("snatch_recruit");
                        Log($"{p.DisplayName} cancelled the Recruit: no action was used.");
                        return true;
                    }
                    int i = Mathf.Clamp(option, 0, c.UnitIds.Count - 1);
                    var parts = c.UnitIds[i].Split('@'); var qr = parts[1].Split(',');
                    var at = new HexCoord(int.Parse(qr[0]), int.Parse(qr[1]));
                    if (parts[0].StartsWith("stall"))
                    {
                        int slot = int.Parse(parts[0].Substring(5));
                        if (slot < 0 || slot >= Stall.Count || !StallRecruitable(p).Contains(slot)) return Nope("That stall unit can't be recruited now.");
                        var item = Stall[slot];
                        if (item.Special) SpendResources(p, new ResourceCost { Gold = 1 });
                        var u = SpawnContracted(at, item.Def, p, item.Special ? -1 : item.FromSeat, false);
                        u.StallRecruit = true;
                        Log($"{p.DisplayName} recruited a {item.Def.Name} from the stall at {at}" + (item.Special ? " for 1 Gold." : "."));
                        return true;
                    }
                    SpawnUnit(at, parts[0], p, 1);
                    Log($"{p.DisplayName} recruited a {SnatchName(parts[0])} at {at}.");
                    return true;
                }
                case "split_keep":
                    if (option == 1) SplitKeepShrew(p, c.Coord); else SplitKeepMole(p, c.Coord);
                    return true;
                case "split_flee":
                {
                    var at = c.Tiles.Contains(tile) ? tile : c.Tiles[0];
                    FinishSplit(p, at, c.UnitIds[0], c.UnitIds[0] == "mole" ? "The Mole came up out of a Tunnel" : "The Shrew ran");
                    return true;
                }
                case "split_snatch":
                {
                    int i = Mathf.Clamp(option, 0, c.UnitIds.Count - 1);
                    foreach (var id in c.UnitIds[i].Split(',')) SpawnUnit(c.Coord, id, p, 1);
                    return true;
                }
                case "deal_hire_pick":
                {
                    int i = Mathf.Clamp(option, 0, c.UnitIds.Count - 1);
                    var ids = c.UnitIds[i];
                    int n = ids.Split(',').Length, me = p.PlayerIndex;
                    var spots = Board.Values.Where(t => (t.Units.Any(u => u.OwnerPlayerIndex == me) || (t.Building != null && t.Building.OwnerPlayerIndex == me)) && RoomOnTile(t, me) >= n)
                                            .Select(t => t.Coord).ToList();
                    if (spots.Count == 0) return true;
                    if (spots.Count == 1) { Hire(p, Players[c.OtherPlayer], ids.Split(',').ToList(), spots[0]); return true; }
                    var t2 = NewChoice("deal_hire_tile", me, "Hire Snatchlings", "Click one of your tiles: a tunnel opens there and the Snatchlings come out.");
                    t2.Tiles = spots; t2.UnitIds.Add(ids); t2.OtherPlayer = c.OtherPlayer; t2.CanSkip = false;
                    return true;
                }
                case "deal_hire_tile":
                    Hire(p, Players[c.OtherPlayer], c.UnitIds[0].Split(',').ToList(), c.Tiles.Contains(tile) ? tile : c.Tiles[0]);
                    return true;
                case "deal_pay":
                {
                    var r = ResourceForOption(option);
                    if (!p.ResourcePile.Contains(r)) r = p.ResourcePile.FirstOrDefault(x => x != ResourceType.Rotten);
                    if (p.ResourcePile.Contains(r) && r != ResourceType.Rotten) MoveResource(p, Players[c.OtherPlayer], r);
                    if (c.Number > 1) AskDealPay(p, Players[c.OtherPlayer], c.Number - 1);
                    return true;
                }
                case "deal_whisper_show":
                    return true;
                case "sapper_tunnel":
                    TunnelEscape(p, c.Coord, c.Tiles.Contains(tile) ? tile : c.Tiles[0]);
                    return true;
                case "deal_weak":
                {
                    int i = Mathf.Clamp(option, 0, c.UnitIds.Count - 1);
                    var u = AllUnits.FirstOrDefault(x => x.InstanceId == c.UnitIds[i]);
                    if (u != null) { u.WeakPoint = true; Log($"Weak Point: {p.DisplayName} paid the Shrew to mark {Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name}."); }
                    return true;
                }
                case "stall_place":
                {
                    int seat = c.Number;
                    var def = seat >= 0 && seat < Players.Count ? Players[seat].Faction.Units.FirstOrDefault(d => d.Id == c.UnitIds[0]) : null;
                    if (def == null) return true;
                    bool special = c.UnitIds.Count > 1 && c.UnitIds[1] == "special";
                    var at = c.Tiles.Contains(tile) ? tile : c.Tiles[0];
                    SpawnContracted(at, def, p, special ? -1 : seat, special);
                    Log($"{p.DisplayName} bought a {def.Name} from the Mole's stall; it came out at {at} wearing a brown hat (Contracted, stats only).");
                    return true;
                }
                case "stall_replace":
                {
                    int seat = c.Number;
                    var def = seat >= 0 && seat < Players.Count ? Players[seat].Faction.Units.FirstOrDefault(d => d.Id == c.UnitIds[0]) : null;
                    if (def == null || option < 0 || option >= Stall.Count) { Log("The Negotiators kept their stall as it is."); return true; }
                    var old = Stall[option];
                    Stall[option] = new StolenUnit { Def = def, FromSeat = seat };
                    Log($"The Negotiators swapped the {old.Def.Name} in their stall for the {def.Name}.");
                    Announce("The Mole's stall", $"The {def.Name} replaced the {old.Def.Name} in the Shrewd Negotiators' stall: every other player can buy a copy, once per turn, for {StallPrice(Stall[option])}.");
                    return true;
                }
                case "contract_keep":
                {
                    var u = AllUnits.FirstOrDefault(x => x.InstanceId == c.UnitIds[0]);
                    var neg = Players[c.OtherPlayer];
                    if (u == null || u.OwnerPlayerIndex != p.PlayerIndex) return true;
                    if (option == 0 && p.ResourcePile.Contains(ResourceType.Gold))
                    {
                        MoveResource(p, neg, ResourceType.Gold);
                        Log($"{p.DisplayName} paid 1 Gold to keep their {u.Definition.Name}.");
                        return true;
                    }
                    if (option == 1 && p.SpendableCount >= 2)
                    {
                        AskDealPay(p, neg, 2);
                        Log($"{p.DisplayName} paid 2 resources to keep their {u.Definition.Name}.");
                        return true;
                    }
                    ContractDefect(u, neg);
                    return true;
                }
                case "deal_stim":
                {
                    int i = Mathf.Clamp(option, 0, c.UnitIds.Count - 1);
                    var u = AllUnits.FirstOrDefault(x => x.InstanceId == c.UnitIds[i]);
                    if (u != null)
                    {
                        u.ClayEdictTurns = Math.Max(u.ClayEdictTurns, 1);   // +1 tile movement this turn
                        u.StimTurns = 2;                                     // next turn: it crashes (no moving, no attacking)
                        Log($"Stimulant: {p.DisplayName}'s {u.Definition.Name} gets +1 movement this turn and can't move or attack on their next turn.");
                    }
                    return true;
                }
                case "deal_blade":
                {
                    int i = Mathf.Clamp(option, 0, c.UnitIds.Count - 1);
                    var u = AllUnits.FirstOrDefault(x => x.InstanceId == c.UnitIds[i]);
                    if (u != null) { u.KnockoffBlade = true; Log($"Knockoff Blade: {p.DisplayName} equipped their {u.Definition.Name} with a Knockoff Blade."); }
                    return true;
                }
            }
            return false;
        }
    }
}
