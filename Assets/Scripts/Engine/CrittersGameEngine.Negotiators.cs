using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    /// <summary>
    /// Faction 15: the Shrewd Negotiators. A mole and a shrew who run the forest's black market. The Mole abducts enemy basic
    /// units and sells them on to the other players (Contracted units in black hats) and hires out Sappers and Bodyguards;
    /// the Shrew dumpster dives for discarded relics, puts Bounties on special units and sells Ledger services. Every deal is
    /// 1 Authority, every hired Snatchling that comes home 1 more.
    /// </summary>
    public partial class CrittersGameEngine
    {
        public const int FenceSize = 3, WeakPointSupply = 4, HireTurns = 2;
        public static readonly string[] SnatchlingIds = { "thug", "bodyguard", "sapper" };
        public static bool IsSnatchling(UnitInstance u) => u != null && (u.Definition.Id == "thug" || u.Definition.Id == "bodyguard" || u.Definition.Id == "sapper");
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
        static string SnatchName(string id) => id == "thug" ? "Thug" : id == "bodyguard" ? "Bodyguard" : "Sapper";

        /// <summary>An abducted unit up for sale until the Negotiators' next turn: any other player may buy it (1 resource).</summary>
        [Serializable]
        public class StolenUnit { public UnitDef Def; public int FromSeat; }
        public List<StolenUnit> StolenUnits = new List<StolenUnit>();
        /// <summary>Special units that died with a Bounty on them: each player may buy one copy per game (1 Gold) at the Ledger.</summary>
        public List<UnitDef> BountyStock = new List<UnitDef>();
        readonly Dictionary<string, UnitDef> _bountyLive = new Dictionary<string, UnitDef>();
        readonly HashSet<string> _bountyCopiesLive = new HashSet<string>();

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
                Faction = def.Faction,
                Definition = def,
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

        /// <summary>Damage order: Bodyguards first, then the side's own units, hired Snatchlings last.</summary>
        static int DamagePriority(UnitInstance u) => u.Definition.Id == "bodyguard" ? 0 : IsHired(u) ? 2 : 1;

        // ---------------- turn hooks ----------------
        void NegotiatorStartOfTurn(PlayerState p)
        {
            // Fine Print: hired Snatchlings serve 2 of the buyer's turns
            foreach (var u in AllUnits.Where(x => IsHired(x) && x.OwnerPlayerIndex == p.PlayerIndex).ToList())
            {
                u.HireTurnsLeft--;
                if (u.HireTurnsLeft <= 0) ReturnHired(u, true);
            }
            if (IsNegotiator(p) && StolenUnits.Count > 0)
            {
                Log($"Nobody bought the stolen {string.Join(", ", StolenUnits.Select(x => x.Def.Name))}: it goes back to its owner's supply.");
                StolenUnits.Clear();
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
            AddOption(c, "Keep the Mole (Abduction and hiring)");
            AddOption(c, "Keep the Shrew (Dumpster Diving and the Ledger)");
            c.CanSkip = false;
        }

        void SplitFlee(PlayerState owner, HexCoord from, string keep)
        {
            var spots = from.GetNeighbors().Where(n => Board.ContainsKey(n) && CanAddUnitToTile(Board[n], owner.PlayerIndex)).ToList();
            if (spots.Count == 0) { FinishSplit(owner, from, keep); return; }
            if (spots.Count == 1) { FinishSplit(owner, spots[0], keep); return; }
            var c = NewChoice("split_flee", owner.PlayerIndex, "The Split", $"Click a tile next to {from} for the {(keep == "mole" ? "Mole" : "Shrew")} to flee to. 2 Snatchlings join it there.");
            c.Tiles = spots; c.Coord = from; c.UnitIds.Add(keep); c.CanSkip = false;
        }

        void FinishSplit(PlayerState owner, HexCoord at, string keep)
        {
            SpawnUnit(at, keep, owner, 1, true);
            Log($"The Split: the {(keep == "mole" ? "Mole" : "Shrew")} fled to {at}.");
            var combos = SnatchCombos(owner, 2);
            if (combos.Count > 0)
            {
                var c = NewChoice("split_snatch", owner.PlayerIndex, "The Split", $"Choose 2 Snatchlings to place at {at}.");
                c.Coord = at; c.CanSkip = false;
                foreach (var k in combos) { AddOption(c, string.Join(" and ", k.Select(SnatchName))); c.UnitIds.Add(string.Join(",", k)); }
            }
            RecallHired(owner, at);
        }

        /// <summary>Every hired Snatchling within 2 tiles breaks its contract and comes back to this tile.</summary>
        void RecallHired(PlayerState owner, HexCoord at)
        {
            int n = 0;
            foreach (var u in AllUnits.Where(x => x.HiredFromSeat == owner.PlayerIndex).ToList())
            {
                var t = FindUnitTile(u);
                if (t == null || HexCoord.Distance(t.Coord, at) > 2 || !CanAddUnitToTile(Board[at], owner.PlayerIndex)) continue;
                t.Units.Remove(u);
                u.OwnerPlayerIndex = owner.PlayerIndex; u.HiredFromSeat = -1; u.HireTurnsLeft = 0;
                Board[at].Units.Add(u);
                n++;
            }
            if (n > 0) Log($"The Split: {n} hired Snatchling(s) broke their contracts and ran back to {at}.");
            Reaction(owner, "The Split", $"The Mole and Shrew split up. One fled to {at} with 2 new Snatchlings" + (n > 0 ? $", and {n} hired Snatchling(s) broke their contracts to join it." : "."));
        }

        /// <summary>The Snatchling pairs (or singles) the supply can still pay for.</summary>
        List<List<string>> SnatchCombos(PlayerState p, int n)
        {
            var res = new List<List<string>>();
            for (int a = 0; a < 3; a++)
            {
                if (n == 1) { if (UnitSupplyLeft(p, SnatchlingIds[a]) > 0) res.Add(new List<string> { SnatchlingIds[a] }); continue; }
                for (int b = a; b < 3; b++)
                {
                    int need = a == b ? 2 : 1;
                    if (UnitSupplyLeft(p, SnatchlingIds[a]) >= need && UnitSupplyLeft(p, SnatchlingIds[b]) >= 1)
                        res.Add(new List<string> { SnatchlingIds[a], SnatchlingIds[b] });
                }
            }
            if (n == 2 && res.Count == 0) return SnatchCombos(p, 1);
            return res;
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
            if (bms.Count == 0) return Nope("Recruit places a Snatchling at a Black Market, and none of yours has room.");
            if (!SnatchlingIds.Any(id => UnitSupplyLeft(p, id) > 0)) return Nope("All your Snatchlings are on the board.");
            MainPhaseActionsRemaining--;
            MarkUsed("snatch_recruit");
            var c = NewChoice("snatch_recruit", p.PlayerIndex, "Recruit a Snatchling", "Choose the Snatchling and the Black Market it joins.");
            foreach (var t in bms)
                foreach (var id in SnatchlingIds)
                {
                    AddOption(c, $"{SnatchName(id)} at {t.Coord} ({UnitSupplyLeft(p, id)} left)", UnitSupplyLeft(p, id) > 0);
                    c.UnitIds.Add($"{id}@{t.Coord.q},{t.Coord.r}");
                }
            c.CanSkip = true;   // cancelling gives the action back
            c.SkipLabel = "Cancel the Recruit";
            OnStateChanged?.Invoke();
            return true;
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
                       t.Units.Any(u => u.OwnerPlayerIndex != me && !u.Definition.IsSpecialUnit && !IsHired(u) && !u.Contracted && !AbductionRested(p, u.OwnerPlayerIndex));
            };
            L.Add(new AbilitySpec
            {
                Id = "abduction", Name = "Abduction", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Main action, once per turn (the Mole): place a Tunnel Token on the Mole's tile and on a non-stream tile up to 3 tiles away and steal 1 enemy basic unit there. " +
                          "Until your next turn, every other player can buy it (1 resource, paid to you, +1 Authority); it comes out at one of the buyer's buildings as a Contracted unit in a black hat. " +
                          "The faction you abduct from can't be abducted from again on your next turn" + (p.AbductLastSeat >= 0 && AbductionRested(p, p.AbductLastSeat) ? $" ({Players[p.AbductLastSeat].DisplayName} is safe this turn)." : "."),
                Prompt1 = "Click a tile up to 3 tiles from the Mole with an enemy basic unit.",
                Check = pl => Uses("abduction") > 0 ? "Already abducted this turn." : MainPhaseActionsRemaining <= 0 ? "No Main phase actions left." :
                              moleTile() == null ? "The Mole isn't on the board." : Board.Values.Any(abductable) ? null : "No enemy basic unit within 3 tiles of the Mole (off the streams) that you didn't abduct from last turn.",
                Legal1 = (pl, t) => abductable(t),
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a]; var mt = moleTile();
                    var victim = t.Units.Where(u => u.OwnerPlayerIndex != me && !u.Definition.IsSpecialUnit && !IsHired(u) && !u.Contracted && !AbductionRested(pl, u.OwnerPlayerIndex)).OrderByDescending(u => u.EffectiveAttack).FirstOrDefault();
                    if (victim == null || mt == null) return false;
                    MarkUsed("abduction");
                    pl.AbductLastSeat = victim.OwnerPlayerIndex; pl.AbductLastTurn = TurnNumber;
                    MainPhaseActionsRemaining--;
                    PlaceTunnel(mt.Coord, pl); PlaceTunnel(a, pl);
                    string vname = $"{Players[victim.OwnerPlayerIndex].DisplayName}'s {victim.Definition.Name}";
                    BeginRemovalEvent();
                    RemoveUnitFromBoard(t, victim, me);
                    Log($"Abduction! The Mole tunnelled to {a} and snatched {vname}.");
                    StolenUnits.Add(new StolenUnit { Def = victim.Definition, FromSeat = victim.OwnerPlayerIndex });
                    Announce("Stolen goods", $"The Mole stole {vname}. Until the Negotiators' next turn, every other player can buy it for 1 resource: it comes out at one of their buildings as a Contracted unit.");
                    return true;
                }
            });

            // Dumpster Diving (Shrew)
            L.Add(new AbilitySpec
            {
                Id = "dumpster_diving", Name = "Dumpster Diving", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = $"Main action, once per turn (the Shrew): take 1 card from the Discarded Relics pile into your Fence ({p.Fence.Count}/{FenceSize}). Other players buy them as Fenced Goods.",
                Check = pl => Uses("dumpster_diving") > 0 ? "Already dived this turn." : MainPhaseActionsRemaining <= 0 ? "No Main phase actions left." :
                              shrewTile() == null ? "The Shrew isn't on the board." : pl.Fence.Count >= FenceSize ? "The Fence is full (3 cards)." :
                              RelicDiscardPile.Count == 0 ? "The Discarded Relics pile is empty." : null,
                Choices = (pl, a, b) => Enumerable.Range(0, Mathf.Min(6, RelicDiscardPile.Count)).Select(i => $"Take {RelicDiscardPile[RelicDiscardPile.Count - 1 - i].Name} (cost {RelicDiscardPile[RelicDiscardPile.Count - 1 - i].Cost})").ToList(),
                Run = (pl, a, b, o) =>
                {
                    if (RelicDiscardPile.Count == 0 || pl.Fence.Count >= FenceSize) return false;
                    int i = RelicDiscardPile.Count - 1 - Mathf.Clamp(o, 0, Mathf.Min(6, RelicDiscardPile.Count) - 1);
                    var card = RelicDiscardPile[i];
                    RelicDiscardPile.RemoveAt(i);
                    pl.Fence.Add(card);
                    MarkUsed("dumpster_diving");
                    MainPhaseActionsRemaining--;
                    Log($"Dumpster Diving: the Shrew fished {card.Name} out of the discards and into the Fence.");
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
                Check = pl => MainPhaseActionsRemaining <= 0 && FreeMoveActions <= 0 ? "No Main phase actions left." :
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
                    foreach (var u in go) { from.Units.Remove(u); to.Units.Add(u); u.HasMovedThisTurn = true; }
                    Log($"Tunnel Network: {go.Count} unit(s) went underground at {a} and came up at {b}.");
                    return true;
                }
            });

            // Bounty (the Shrew, free, once per Main phase): mark an enemy special unit
            Func<UnitInstance, bool> bountyable = u => u.OwnerPlayerIndex != me && u.Definition.IsSpecialUnit && !u.Bounty && !u.BountyCopy;
            L.Add(new AbilitySpec
            {
                Id = "bounty", Name = "Bounty", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Free (no action), once per Main phase (the Shrew): put a Bounty on 1 enemy special unit. When it dies, by anyone's hand, you can sell copies of it at the Ledger: " +
                          "each player may buy one Bounty unit per game for 1 Gold (you gain 2 Authority, and 1 more when that copy dies). Bought copies are Contracted.",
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
                    _bountyLive[u.InstanceId] = u.Definition;
                    MarkUsed("bounty");
                    Log($"Bounty: the Shrew put a price on {Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name}.");
                    Reaction(Players[u.OwnerPlayerIndex], "Bounty", $"The Shrew put a Bounty on your {u.Definition.Name}. If it dies, the Negotiators sell copies of it.");
                    return true;
                }
            });
        }

        /// <summary>Sappers: the player who controls one may, once per turn in their Main phase, look at another player's hand.</summary>
        void AddSappers(List<AbilitySpec> L, PlayerState p, int me)
        {
            if (!AllUnits.Any(u => u.OwnerPlayerIndex == me && u.Definition.Id == "sapper")) return;
            var others = Players.Where(x => x != p).ToList();
            L.Add(new AbilitySpec
            {
                Id = "sapper", Name = "Sapper: snoop", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None, General = !IsNegotiator(p),
                Summary = "Free (no action), once per turn while you control a Sapper: look at another player's hand of your choice.",
                Check = pl => Uses("sapper") > 0 ? "Already snooped this turn." : null,
                Choices = (pl, a, b) => others.Select(x => $"Look at {x.DisplayName}'s hand ({x.RelicHand.Count} cards)").ToList(),
                Run = (pl, a, b, o) =>
                {
                    var who = others[Mathf.Clamp(o, 0, others.Count - 1)];
                    MarkUsed("sapper");
                    string what = who.RelicHand.Count == 0 ? "no cards" : string.Join(", ", who.RelicHand.Select(x => x.Name));
                    var show = NewChoice("deal_whisper_show", me, "Sapper", $"Your Sapper snooped: {who.DisplayName} has {what}.");
                    AddOption(show, "Got it");
                    Log($"{pl.DisplayName}'s Sapper looked at {who.DisplayName}'s hand.");
                    return true;
                }
            });
        }

        /// <summary>A Sapper blew up a building on a Tunnel tile: the blast caves the tunnel in, and every Negotiators unit on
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
            var c = NewChoice("sapper_tunnel", neg.PlayerIndex, "Cave-in!", $"A Sapper blew up a building on your Tunnel at {t.Coord}. Your units there have to escape underground: click the Tunnel tile they come out at.");
            c.Tiles = exits; c.Coord = t.Coord; c.CanSkip = false;
        }

        void TunnelEscape(PlayerState neg, HexCoord from, HexCoord to)
        {
            var a = Board[from]; var b = Board[to];
            var go = a.Units.Where(u => u.OwnerPlayerIndex == neg.PlayerIndex).Take(Mathf.Max(0, RoomOnTile(b, neg.PlayerIndex))).ToList();
            foreach (var u in go) { a.Units.Remove(u); b.Units.Add(u); }
            Log($"Cave-in: {go.Count} Shrewd Negotiators unit(s) fled through the tunnels from {from} to {to}.");
            Reaction(neg, "Cave-in", $"A Sapper's blast at {from} forced {go.Count} of your units through the tunnels to {to}.");
        }

        /// <summary>(Unused since 0.8.13: the Fence starts empty.) Puts 3 random relic cards in the Shrew's Fence.</summary>
        void StockStartingFence(PlayerState neg)
        {
            for (int i = 0; i < FenceSize && RelicDeck.Count > 0; i++)
            {
                var card = RelicDeck[_rng.Next(RelicDeck.Count)];
                RelicDeck.Remove(card);
                neg.Fence.Add(card);
            }
            Log($"The Shrew's Fence opens with {string.Join(", ", neg.Fence.Select(c => c.Name))}.");
        }

        // ---------------- deals: other players hire and buy ----------------
        public static readonly string[] DealNames = { "Hire a Sapper or Bodyguard", "Hire a Bodyguard and a Sapper", "Whispers", "Weak Point", "Switcheroo", "Knockoff Blade" };
        static readonly string[] MercIds = { "sapper", "bodyguard" };

        public string DealProblem(PlayerState buyer, int o)
        {
            var neg = NegotiatorPlayer;
            int me = buyer.PlayerIndex;
            bool mole = MoleOf(neg.PlayerIndex) != null, shrew = ShrewOf(neg.PlayerIndex) != null;
            int spend = buyer.SpendableCount;
            switch (o)
            {
                case 0: case 1:
                {
                    int n = o + 1;
                    if (!mole) return "Hiring needs the Mole on the board.";
                    var stock = SnatchlingStock(neg.PlayerIndex);
                    if (o == 0 && !stock.Any(u => MercIds.Contains(u.Definition.Id))) return "The Black Markets have no Sapper or Bodyguard for hire.";
                    if (o == 1 && (!stock.Any(u => u.Definition.Id == "sapper") || !stock.Any(u => u.Definition.Id == "bodyguard"))) return "The Black Markets need a Sapper and a Bodyguard for hire.";
                    if (spend < n) return $"Hiring {n} costs {n} resource(s).";
                    if (!Board.Values.Any(t => (t.Units.Any(u => u.OwnerPlayerIndex == me) || (t.Building != null && t.Building.OwnerPlayerIndex == me)) && RoomOnTile(t, me) >= n))
                        return "None of your tiles has room for them.";
                    return null;
                }
            }
            if (!shrew) return "The Ledger needs the Shrew on the board.";
            switch (o)
            {
                case 2: return spend < 1 ? "Whispers costs 1 resource." : null;
                case 3: return spend < 2 ? "A Weak Point costs 2 resources." : WeakPointsOut >= WeakPointSupply ? "All 4 Weak Point markers are in use." :
                               AllUnits.Any(u => u.OwnerPlayerIndex != me && !u.WeakPoint) ? null : "No enemy unit to mark.";
                case 4: return spend < 1 ? "Switcheroo costs 1 resource." : buyer.RelicHand.Count == 0 ? "You need a relic card in your hand to give." :
                               Players.Any(x => x != buyer && x.RelicHand.Count > 0) ? null : "Nobody else has a card in hand.";
                case 5: return spend < 1 ? "A Knockoff Blade costs 1 resource." : AllUnits.Any(u => u.OwnerPlayerIndex == me && !u.KnockoffBlade) ? null : "You have no unit to arm.";
            }
            int fi = o - DealNames.Length;
            if (fi >= 0 && fi < BountyStock.Count)
                return buyer.BountyBought ? "You already bought a Bounty unit this game." : !buyer.ResourcePile.Contains(ResourceType.Gold) ? "A Bounty unit costs 1 Gold." :
                       PurchaseDropTiles(buyer).Count == 0 ? "None of your buildings has room for it." : null;
            fi -= BountyStock.Count;
            if (fi < 0 || fi >= neg.Fence.Count) return "That card isn't in the Fence.";
            var card = neg.Fence[fi];
            var cost = card.Cost ?? new ResourceCost();
            var plus = new ResourceCost(cost.Wood, cost.Stone, cost.Gold, cost.AnyResource + 1, cost.Charcoal);
            return CanAfford(buyer, plus) ? null : $"{card.Name} costs {cost} plus 1 resource.";
        }

        void AddShrewdDeals(List<AbilitySpec> L, PlayerState p, int me)
        {
            var neg = NegotiatorPlayer;
            if (neg == null || neg == p || BlackMarketsOf(neg.PlayerIndex).Count == 0) return;
            if (MoleOf(neg.PlayerIndex) == null && ShrewOf(neg.PlayerIndex) == null) return;
            Func<PlayerState, List<string>> labels = pl =>
            {
                var o = new List<string>
                {
                    "Hire 1 Sapper or 1 Bodyguard (1 resource)", "Hire 1 Bodyguard and 1 Sapper (2 resources)", "Whispers: look at a player's hand or resources (1 resource)",
                    "Weak Point: mark an enemy unit (2 resources)", "Switcheroo: look at a player's hand and trade 1 card with them (1 resource)",
                    "Knockoff Blade: equip one of your units; when it attacks, +0 to +3 Attack, and a 0 breaks it (1 resource)"
                };
                foreach (var d in BountyStock) o.Add($"Bounty: buy a {d.Name} (1 Gold, once per game)");
                foreach (var c in neg.Fence) o.Add($"Fenced Goods: {c.Name} (cost {c.Cost} + 1 resource)");
                return o;
            };
            L.Add(new AbilitySpec
            {
                Id = "shrewd_deal", Name = "Deal with the Shrewd Negotiators", Phase = TurnPhase.ExcavationPhase, Target = AbilityTarget.None, General = true,
                Summary = "Free, once per turn in your Excavation phase: hire a Sapper or a Bodyguard through the Mole's tunnels (1 resource; 2 for one of each; they fight for you for 2 of your turns) or buy from the Shrew's Ledger. The Negotiators gain 1 Authority per deal, and your payment goes to them.",
                Check = pl => Uses("shrewd_deal") > 0 ? "You already made a deal this turn." :
                              Enumerable.Range(0, DealNames.Length + BountyStock.Count + neg.Fence.Count).Any(i => DealProblem(pl, i) == null) ? null : "No deal you can afford right now.",
                Choices = (pl, a, b) => labels(pl),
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

        /// <summary>Stolen goods: an abducted unit any other player can buy until the Negotiators' next turn (1 resource).</summary>
        void AddStolenGoods(List<AbilitySpec> L, PlayerState p, int me)
        {
            var neg = NegotiatorPlayer;
            if (neg == null || neg == p || StolenUnits.Count == 0) return;
            L.Add(new AbilitySpec
            {
                Id = "buy_stolen", Name = "Buy a stolen unit", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None, General = true,
                Summary = "Free (no action): buy the unit the Mole stole for 1 resource (paid to the Negotiators, +1 Authority to them). It keeps its stats and abilities, " +
                          "comes out at one of your buildings and is Contracted: if it deals damage to the Negotiators' units, it runs back to the Mole or the Shrew after the battle.",
                Check = pl => StolenUnits.Count == 0 ? "Nothing is for sale." : pl.SpendableCount < 1 ? "It costs 1 resource." :
                              PurchaseDropTiles(pl).Count == 0 ? "None of your buildings has room for it." : null,
                Choices = (pl, a, b) => StolenUnits.Select(x => $"Buy {Players[x.FromSeat].DisplayName}'s stolen {x.Def.Name} (1 resource)").ToList(),
                Run = (pl, a, b, o) =>
                {
                    if (StolenUnits.Count == 0) return false;
                    var item = StolenUnits[Mathf.Clamp(o, 0, StolenUnits.Count - 1)];
                    var tiles = PurchaseDropTiles(pl);
                    if (tiles.Count == 0 || pl.SpendableCount < 1) return false;
                    StolenUnits.Remove(item);
                    AwardAuthority(neg.PlayerIndex, 1, $"Sold a stolen unit to {pl.DisplayName}");
                    var c = NewChoice("stolen_place", me, "Stolen goods", $"Click one of your buildings: the {item.Def.Name} comes out there.");
                    c.Tiles = tiles; c.CanSkip = false; c.UnitIds.Add(item.Def.Id); c.Number = item.FromSeat;
                    AskDealPay(pl, neg, 1);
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
                        if (!BountyStock.Any(d => d.Id == kv.Value.Id)) BountyStock.Add(kv.Value);
                        Announce("Bounty collected", $"The {kv.Value.Name} with a Bounty on it is gone. The Shrew now sells copies of it at the Ledger (1 Gold; each player may buy one Bounty unit per game).");
                    }
            }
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
            if (dest != null && dest != from) { from.Units.Remove(u); dest.Units.Add(u); }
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
                    var stock = SnatchlingStock(neg.PlayerIndex);
                    var c = NewChoice("deal_hire_pick", me, "Hire mercenaries", n > 1 ? "Hire a Bodyguard and a Sapper from the Black Markets." : "Choose a Sapper or a Bodyguard to hire from the Black Markets.");
                    c.Number = n; c.OtherPlayer = neg.PlayerIndex; c.CanSkip = false;
                    var combos = new List<string[]>();
                    if (n == 1) foreach (var id in MercIds) combos.Add(new[] { id });
                    else combos.Add(new[] { "bodyguard", "sapper" });
                    foreach (var ids in combos)
                    {
                        if (!ids.GroupBy(i => i).All(g => stock.Count(u => u.Definition.Id == g.Key) >= g.Count())) continue;
                        AddOption(c, string.Join(" and ", ids.Select(SnatchName)));
                        c.UnitIds.Add(string.Join(",", ids));
                    }
                    break;
                }
                case 2:
                {
                    var c = NewChoice("deal_whisper", me, "Whispers", "Whose secrets do you buy?");
                    c.OtherPlayer = neg.PlayerIndex; c.CanSkip = false;
                    foreach (var x in Players.Where(x => x != buyer))
                    {
                        AddOption(c, $"{x.DisplayName}'s hand"); c.UnitIds.Add($"h{x.PlayerIndex}");
                        AddOption(c, $"{x.DisplayName}'s Resource Pile"); c.UnitIds.Add($"r{x.PlayerIndex}");
                    }
                    AskDealPay(buyer, neg, 1);
                    break;
                }
                case 3:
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
                case 4:
                {
                    var c = NewChoice("deal_switch", me, "Switcheroo", "Whose hand do you look at? You take 1 of their cards and give them 1 of yours.");
                    c.CanSkip = false;
                    foreach (var x in Players.Where(x => x != buyer && x.RelicHand.Count > 0)) { AddOption(c, $"{x.DisplayName} ({x.RelicHand.Count} cards)"); c.UnitIds.Add(x.PlayerIndex.ToString()); }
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
                default:
                {
                    int fi = o - DealNames.Length;
                    if (fi < BountyStock.Count)
                    {
                        var def = BountyStock[fi];
                        MoveResource(buyer, neg, ResourceType.Gold);
                        buyer.BountyBought = true;
                        AwardAuthority(neg.PlayerIndex, 1, $"Sold a Bounty {def.Name}");   // 2 in all with the deal
                        var bc = NewChoice("bounty_place", me, "Bounty", $"Click one of your buildings: the {def.Name} comes out there.");
                        bc.Tiles = PurchaseDropTiles(buyer); bc.CanSkip = false; bc.UnitIds.Add(def.Id); bc.Number = fi;
                        Reaction(neg, "Bounty", $"{buyer.DisplayName} bought a Bounty {def.Name} (+2 Authority).");
                        break;
                    }
                    fi -= BountyStock.Count;
                    var card = neg.Fence[fi];
                    neg.Fence.RemoveAt(fi);
                    var cost = card.Cost ?? new ResourceCost();
                    for (int i = 0; i < cost.Wood; i++) MoveResource(buyer, neg, ResourceType.Wood);
                    for (int i = 0; i < cost.Stone; i++) MoveResource(buyer, neg, ResourceType.Stone);
                    for (int i = 0; i < cost.Gold; i++) MoveResource(buyer, neg, ResourceType.Gold);
                    for (int i = 0; i < cost.Charcoal; i++) MoveResource(buyer, neg, ResourceType.Charcoal);
                    buyer.RelicHand.Add(card);
                    Log($"Fenced Goods: {buyer.DisplayName} bought {card.Name} from the Shrew.");
                    AskDealPay(buyer, neg, cost.AnyResource + 1);
                    Reaction(neg, "Fenced Goods", $"{buyer.DisplayName} bought {card.Name} from the Fence (+1 Authority).");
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
                var u = stock.FirstOrDefault(x => x.Definition.Id == id && !hired.Contains(x));
                if (u == null) continue;
                FindUnitTile(u).Units.Remove(u);
                Board[dest].Units.Add(u);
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
                    SpawnUnit(at, parts[0], p, 1);
                    Log($"{p.DisplayName} recruited a {SnatchName(parts[0])} at {at}.");
                    return true;
                }
                case "split_keep":
                    SplitFlee(p, c.Coord, option == 1 ? "shrew" : "mole");
                    return true;
                case "split_flee":
                {
                    var at = c.Tiles.Contains(tile) ? tile : c.Tiles[0];
                    FinishSplit(p, at, c.UnitIds[0]);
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
                case "deal_whisper":
                {
                    int i = Mathf.Clamp(option, 0, c.UnitIds.Count - 1);
                    var who = Players[int.Parse(c.UnitIds[i].Substring(1))];
                    string what = c.UnitIds[i][0] == 'h'
                        ? (who.RelicHand.Count == 0 ? "no cards" : string.Join(", ", who.RelicHand.Select(x => x.Name)))
                        : (who.ResourcePile.Count == 0 ? "no resources" : string.Join(", ", who.ResourcePile.GroupBy(x => x).Select(g => $"{g.Count()} {g.Key}")));
                    var show = NewChoice("deal_whisper_show", p.PlayerIndex, "Whispers", $"The Shrew leans in: {who.DisplayName} has {what}.");
                    AddOption(show, "Got it");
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
                case "deal_switch":
                {
                    int i = Mathf.Clamp(option, 0, c.UnitIds.Count - 1);
                    var other = Players[int.Parse(c.UnitIds[i])];
                    if (other.RelicHand.Count == 0 || p.RelicHand.Count == 0) return true;
                    var take = NewChoice("deal_switch_take", p.PlayerIndex, "Switcheroo", $"{other.DisplayName}'s hand: choose the card you take.");
                    take.OtherPlayer = other.PlayerIndex; take.CanSkip = false;
                    foreach (var card in other.RelicHand) AddOption(take, card.Name);
                    return true;
                }
                case "deal_switch_take":
                {
                    var other = Players[c.OtherPlayer];
                    if (other.RelicHand.Count == 0 || p.RelicHand.Count == 0) return true;
                    int ti = Mathf.Clamp(option, 0, other.RelicHand.Count - 1);
                    var give = NewChoice("deal_switch_give", p.PlayerIndex, "Switcheroo", $"You take {other.RelicHand[ti].Name}. Choose the card you give {other.DisplayName}.");
                    give.OtherPlayer = other.PlayerIndex; give.Number = ti; give.CanSkip = false;
                    foreach (var card in p.RelicHand) AddOption(give, card.Name);
                    return true;
                }
                case "deal_switch_give":
                {
                    var other = Players[c.OtherPlayer];
                    if (other.RelicHand.Count == 0 || p.RelicHand.Count == 0) return true;
                    int ti = Mathf.Clamp(c.Number, 0, other.RelicHand.Count - 1), gi = Mathf.Clamp(option, 0, p.RelicHand.Count - 1);
                    var got = other.RelicHand[ti]; var gave = p.RelicHand[gi];
                    other.RelicHand[ti] = gave; p.RelicHand[gi] = got;
                    Log($"Switcheroo: {p.DisplayName} traded a card with {other.DisplayName}.");
                    Reaction(other, "Switcheroo", $"{p.DisplayName} paid the Shrew, looked at your hand and swapped your {got.Name} for their {gave.Name}.");
                    return true;
                }
                case "stolen_place":
                {
                    var def = c.Number >= 0 && c.Number < Players.Count ? Players[c.Number].Faction.Units.FirstOrDefault(d => d.Id == c.UnitIds[0]) : null;
                    if (def == null) return true;
                    var at = c.Tiles.Contains(tile) ? tile : c.Tiles[0];
                    SpawnContracted(at, def, p, c.Number, false);
                    Log($"{p.DisplayName} bought the stolen {def.Name}; it came out at {at} wearing a black hat (Contracted).");
                    return true;
                }
                case "bounty_place":
                {
                    int bi = Mathf.Clamp(c.Number, 0, BountyStock.Count - 1);
                    if (BountyStock.Count == 0) return true;
                    var def = BountyStock[bi];
                    var at = c.Tiles.Contains(tile) ? tile : c.Tiles[0];
                    SpawnContracted(at, def, p, -1, true);
                    Log($"{p.DisplayName} bought a Bounty {def.Name}; it came out at {at} wearing a black hat (Contracted).");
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
