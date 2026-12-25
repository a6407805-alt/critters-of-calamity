using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    public enum GemType { Ruby = 0, Emerald = 1, Lapis = 2, Topaz = 3 }

    /// <summary>A shiny: a gem lying on a tile as a Shiny Token (HolderId null) or carried by a unit.</summary>
    [Serializable]
    public class Shiny
    {
        public GemType Gem;
        public string HolderId;      // the carrying unit, or null for a Shiny Token on tile At
        public HexCoord At;          // the token's tile, or where the holder was last seen
        public int LastGiverSeat = -1;   // Passing: it can't go back to the player who passed it on
        public int HolderSeat = -1;      // the seat of the unit carrying it (kept after the holder leaves the board)
        public bool Revealed;        // a Shiny Token keeps its gem hidden until someone picks it up
    }

    /// <summary>
    /// Faction 13: the Cockatrice. A lone bird that charges after anything that glitters: every shiny it eats is worth
    /// 2 Authority, goes into its Gizzard, and a new shiny jumps to a random enemy unit. Sets of eaten gems are spent for
    /// effects. The Cockatrice is its only unit; if it falls it lays an Egg and hatches again.
    /// </summary>
    /// <summary>A set of eaten gems the Gizzard can spend (kind 1 Gem Fever, 2 Confounding Glare, 4 Bird Brain).</summary>
    public class GizzardSet { public string label; public int[] gems; public int kind; }

    public partial class CrittersGameEngine
    {
        public const int ShinyTokensAtStart = 6, GizzardSize = 4, OhShinyRange = 3, ShinyEatAuthority = 3;
        public List<Shiny> Shinies = new List<Shiny>();
        public List<GemType> GemBag = new List<GemType>();

        /// <summary>The Gizzard's gems feed the Cockatrice: Ruby +1 Attack, Lapis +1 Defense, Emerald +1 HP, Topaz +1 move
        /// (each gem counts). Spending gems on a combination loses their bonuses.</summary>
        public int GizzardCount(PlayerState ck, GemType g) => ck == null ? 0 : ck.Gizzard.Count(x => x == (int)g);
        public int GizzardAttack(UnitInstance u) => u.Definition.Id == "cockatrice" ? GizzardCount(Players[u.OwnerPlayerIndex], GemType.Ruby) : 0;
        int GizzardDefense(UnitInstance u) => u.Definition.Id == "cockatrice" ? GizzardCount(Players[u.OwnerPlayerIndex], GemType.Lapis) : 0;

        /// <summary>Keeps the Cockatrice's HP in step with the Emeralds in its Gizzard.</summary>
        public void SyncGizzardHp(PlayerState ck)
        {
            var bird = CockatriceUnit(ck);
            if (bird == null) return;
            int want = bird.Definition.BaseMaxHP + GizzardCount(ck, GemType.Emerald);
            if (want == bird.MaxHP) return;
            int delta = want - bird.MaxHP;
            bird.MaxHP = want;
            bird.CurrentHP = Mathf.Clamp(bird.CurrentHP + Mathf.Max(0, delta), 1, want);
        }

        /// <summary>The end of the Cockatrice's turn: nobody is Targeted any more.</summary>
        void ClearCockatriceTargets()
        {
            foreach (var u in AllUnits) u.CockatriceTargeted = false;
        }

        public static string GemName(GemType g) => g == GemType.Lapis ? "Lapis Lazuli" : g.ToString();
        public static string GemBonus(GemType g)
        {
            switch (g)
            {
                case GemType.Ruby: return "+1 Attack";
                case GemType.Emerald: return "+1 HP";
                case GemType.Lapis: return "+1 Defense";
                default: return "moves 2 tiles when it moves alone";
            }
        }

        PlayerState CockatricePlayer => Players.FirstOrDefault(p => p.Faction != null && p.Faction.Id == FactionId.Cockatrice);
        bool IsCockatrice(PlayerState p) => p != null && p.Faction != null && p.Faction.Id == FactionId.Cockatrice;
        public UnitInstance CockatriceUnit(PlayerState p) => p == null ? null : AllUnits.FirstOrDefault(u => u.OwnerPlayerIndex == p.PlayerIndex && u.Definition.Id == "cockatrice");

        public Shiny ShinyOf(UnitInstance u) => u == null ? null : Shinies.FirstOrDefault(s => s.HolderId == u.InstanceId);
        public IEnumerable<Shiny> ShinyTokensOn(HexCoord c) => Shinies.Where(s => s.HolderId == null && s.At.Equals(c));

        /// <summary>Where every shiny is right now (token tiles and holders' tiles).</summary>
        IEnumerable<HexCoord> ShinySpots()
        {
            foreach (var s in Shinies)
            {
                if (s.HolderId == null) { yield return s.At; continue; }
                var t = Board.Values.FirstOrDefault(x => x.Units.Any(u => u.InstanceId == s.HolderId));
                if (t != null) yield return t.Coord;
            }
        }

        int NearestShinyDistance(HexCoord c) => ShinySpots().Select(x => HexCoord.Distance(x, c)).DefaultIfEmpty(99).Min();

        GemType DrawGem()
        {
            if (GemBag.Count == 0) for (int g = 0; g < 4; g++) for (int i = 0; i < 3; i++) GemBag.Add((GemType)g);
            int i2 = _rng.Next(GemBag.Count);
            var gem = GemBag[i2];
            GemBag.RemoveAt(i2);
            return gem;
        }

        // ---------------- setup ----------------
        /// <summary>Before any faction sets up: 1 Shiny Token on a random ruin tile and 1 on a random stream tile.</summary>
        void PlaceStartingShinies()
        {
            if (CockatricePlayer == null || Shinies.Count > 0) return;
            GemBag.Clear();
            for (int g = 0; g < 4; g++) for (int i = 0; i < 3; i++) GemBag.Add((GemType)g);
            foreach (var terrain in new[] { TileTerrainType.Ruin, TileTerrainType.Stream })
            {
                var pool = Board.Values.Where(t => t.EffectiveTerrain == terrain && (t.Overlay == FactionOverlayTileType.None || t.Overlay == FactionOverlayTileType.CapybaraStream))
                                       .Select(t => t.Coord).ToList();
                for (int n = 0; n < 1 && pool.Count > 0; n++)
                {
                    int k = _rng.Next(pool.Count);
                    Shinies.Add(new Shiny { Gem = DrawGem(), At = pool[k], Revealed = true });
                    pool.RemoveAt(k);
                }
            }
            Log("Shiny Tokens were placed for the Cockatrice on a ruin and on a stream.");
        }

        /// <summary>After everyone has set up: 1 random unit of each other player gets a shiny.</summary>
        void GiveStartingShinies()
        {
            var ck = CockatricePlayer;
            if (ck == null) return;
            foreach (var p in Players.Where(x => x != ck))
            {
                var mine = AllUnits.Where(x => x.OwnerPlayerIndex == p.PlayerIndex && ShinyOf(x) == null && x.Definition.Id != "chrysalis").ToList();
                if (mine.Count == 0) continue;
                var pick = mine[_rng.Next(mine.Count)];
                GiveShiny(new Shiny { Gem = DrawGem() }, pick, announce: false, target: false);   // nobody starts Targeted
            }
        }

        void GiveShiny(Shiny s, UnitInstance u, bool announce = true, bool target = true)
        {
            s.HolderId = u.InstanceId;
            s.HolderSeat = u.OwnerPlayerIndex;
            s.Revealed = true;
            var t = FindUnitTile(u);
            if (t != null) s.At = t.Coord;
            if (!Shinies.Contains(s)) Shinies.Add(s);
            if (s.Gem == GemType.Emerald) { u.MaxHP += 1; u.CurrentHP += 1; }
            // Targeted: whoever is handed a shiny is the Cockatrice's mark until the end of the Cockatrice's turn
            if (target && CockatricePlayer != null && u.OwnerPlayerIndex != CockatricePlayer.PlayerIndex) u.CockatriceTargeted = true;
            if (announce) Log($"{Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name} now holds a shiny ({GemName(s.Gem)}: {GemBonus(s.Gem)}).");
        }

        /// <summary>A holder loses its gem (eaten, passed, dropped). An Emerald never drops it to 0 HP.</summary>
        void TakeShiny(Shiny s, UnitInstance u)
        {
            if (u != null && s.Gem == GemType.Emerald)
            {
                u.MaxHP = Mathf.Max(1, u.MaxHP - 1);
                u.CurrentHP = Mathf.Max(1, Mathf.Min(u.CurrentHP, u.MaxHP));
            }
            s.HolderId = null;
        }

        // ---------------- eating ----------------
        /// <summary>The Cockatrice eats a shiny: 3 Authority, the gem goes in the Gizzard and back to the bag, and a new shiny
        /// jumps to a random unit (never the Cockatrice, never the faction that held this one).</summary>
        void EatShiny(PlayerState ck, Shiny s, int heldBySeat)
        {
            var holder = s.HolderId != null ? AllUnits.FirstOrDefault(u => u.InstanceId == s.HolderId) : null;
            if (holder != null) TakeShiny(s, holder);
            Shinies.Remove(s);
            Log($"The Cockatrice ate a shiny: {GemName(s.Gem)}!");
            AwardAuthority(ck.PlayerIndex, ShinyEatAuthority, $"Ate a shiny ({GemName(s.Gem)})");
            GemBag.Add(s.Gem);
            AddToGizzard(ck, s.Gem);

            var gem = DrawGem();
            var candidates = AllUnits.Where(u => u.OwnerPlayerIndex != ck.PlayerIndex && u.OwnerPlayerIndex != heldBySeat && ShinyOf(u) == null &&
                                                 u.Definition.Id != "chrysalis").ToList();
            if (candidates.Count > 0)
            {
                var u = candidates[_rng.Next(candidates.Count)];
                GiveShiny(new Shiny { Gem = gem }, u);
                Announce("A new shiny appears", $"The Cockatrice ate a {GemName(s.Gem)}. A new shiny ({GemName(gem)}: {GemBonus(gem)}) jumped to {Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name}. It is the Cockatrice's next target.");
            }
            else
            {
                var streams = Board.Values.Where(t => t.EffectiveTerrain == TileTerrainType.Stream).Select(t => t.Coord).ToList();
                if (streams.Count > 0)
                {
                    var at = streams[_rng.Next(streams.Count)];
                    Shinies.Add(new Shiny { Gem = gem, At = at, Revealed = true });
                    Announce("A new shiny appears", $"The Cockatrice ate a {GemName(s.Gem)}. A new Shiny Token appeared on the stream at {at}.");
                }
                else GemBag.Add(gem);
            }
        }

        void AddToGizzard(PlayerState ck, GemType g)
        {
            ck.Gizzard.Add((int)g);
            SyncGizzardHp(ck);
            if (ck.Gizzard.Count <= GizzardSize) return;
            var c = NewChoice("gizzard_drop", ck.PlayerIndex, "The Gizzard is full", "The Gizzard holds 4 gems. Choose one to drop.");
            foreach (var x in ck.Gizzard) AddOption(c, GemName((GemType)x), true);
            c.CanSkip = false;
        }

        // ---------------- off-turn rules ----------------
        /// <summary>After every command: holders that left the board drop or pass their shiny; another faction's unit standing
        /// on a Shiny Token with no Cockatrice there picks it up (1 Authority).</summary>
        /// <summary>Who removed each unit that left the board through RemoveUnitFromBoard (cleared after each sweep).</summary>
        readonly Dictionary<string, int> _removedBy = new Dictionary<string, int>();

        public void SweepShinies()
        {
            var ck = CockatricePlayer;
            if (ck == null || Shinies.Count == 0) { _removedBy.Clear(); return; }
            try { SweepShiniesInner(ck); } finally { _removedBy.Clear(); }
        }

        void SweepShiniesInner(PlayerState ck)
        {
            foreach (var s in Shinies.ToList())
            {
                if (s.HolderId == null) continue;
                var t = Board.Values.FirstOrDefault(x => x.Units.Any(u => u.InstanceId == s.HolderId));
                if (t != null) { s.At = t.Coord; continue; }
                // the holder removed itself (Wither, a sacrifice...): the shiny jumps to a random unit of another faction
                int removedBy;
                bool known = _removedBy.TryGetValue(s.HolderId, out removedBy);
                bool selfRemoved = s.HolderSeat >= 0 && (known ? removedBy == s.HolderSeat : CurrentTurnPlayerIndex == s.HolderSeat && PendingBattle == null);
                s.HolderId = null;
                if (selfRemoved)
                {
                    var others = AllUnits.Where(u => u.OwnerPlayerIndex != ck.PlayerIndex && u.OwnerPlayerIndex != s.HolderSeat && ShinyOf(u) == null &&
                                                     u.Definition.Id != "chrysalis").ToList();
                    if (others.Count > 0)
                    {
                        var u = others[_rng.Next(others.Count)];
                        GiveShiny(s, u);
                        Announce("The shiny jumps", $"The shiny's holder removed itself, so the {GemName(s.Gem)} jumped to {Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name}.");
                        continue;
                    }
                }
                // the holder was removed by something other than the Cockatrice: the shiny passes on, or drops
                if (Board.TryGetValue(s.At, out var at))
                {
                    var others = at.Units.Where(u => u.OwnerPlayerIndex != ck.PlayerIndex && ShinyOf(u) == null && u.Definition.Id != "chrysalis").ToList();
                    if (others.Count > 0)
                    {
                        var u = others[_rng.Next(others.Count)];
                        GiveShiny(s, u);
                        Log($"The shiny passed to {Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name} at {s.At}.");
                        continue;
                    }
                }
                Log($"A shiny ({GemName(s.Gem)}) dropped as a Shiny Token at {s.At}.");
            }
            // a Shiny Token lying under the Cockatrice with no enemy beside it is eaten at once (for example one dropped
            // when the Cockatrice knocked out its holder in a battle)
            var bird = CockatriceUnit(ck);
            var bt = bird != null ? FindUnitTile(bird) : null;
            if (bt != null && PendingBattle == null && PendingChoice == null && !bt.Units.Any(u => u.OwnerPlayerIndex != ck.PlayerIndex))
                foreach (var tok in ShinyTokensOn(bt.Coord).ToList()) EatShiny(ck, tok, -1);
        }

        /// <summary>Picking up: another faction's unit ends a move on a Shiny Token with no Cockatrice on that tile.</summary>
        void ShinyPickUp(PlayerState p, HexTileState tile, List<UnitInstance> movers)
        {
            if (IsCockatrice(p) || CockatricePlayer == null) return;
            if (tile.Units.Any(u => u.Definition.Id == "cockatrice")) return;
            foreach (var s in ShinyTokensOn(tile.Coord).ToList())
            {
                var u = movers.FirstOrDefault(m => tile.Units.Contains(m) && ShinyOf(m) == null && m.Definition.Id != "chrysalis");
                if (u == null) return;
                GiveShiny(s, u);
                AwardAuthority(p.PlayerIndex, 1, "Picked up a Shiny Token");
                Reaction(CockatricePlayer, "Shiny picked up", $"{p.DisplayName}'s {u.Definition.Name} picked up the Shiny Token at {tile.Coord}: a {GemName(s.Gem)}.");
            }
        }

        // ---------------- Impulsive ----------------
        private bool _impulsiveNext;

        /// <summary>After any Move action of the Cockatrice: eat a lone Shiny Token, or start a free battle for one.</summary>
        void CockatriceImpulsive(PlayerState ck)
        {
            var bird = CockatriceUnit(ck);
            var t = bird != null ? FindUnitTile(bird) : null;
            if (t == null || PendingBattle != null) return;
            var token = ShinyTokensOn(t.Coord).FirstOrDefault();
            bool enemies = t.Units.Any(u => u.OwnerPlayerIndex != ck.PlayerIndex);
            if (token != null && !enemies) { EatShiny(ck, token, -1); return; }
            int target = -1;
            var holder = t.Units.FirstOrDefault(u => u.OwnerPlayerIndex != ck.PlayerIndex && ShinyOf(u) != null);
            if (holder != null) target = holder.OwnerPlayerIndex;
            else if (token != null) target = t.Units.First(u => u.OwnerPlayerIndex != ck.PlayerIndex).OwnerPlayerIndex;
            if (target < 0) return;
            if (PendingChoice != null) return;
            Log($"Impulsive! The Cockatrice attacks {Players[target].DisplayName} for the shiny at {t.Coord}.");
            _impulsiveNext = true;
            TryBattleOnTile(t.Coord, target, consumesMainPhaseAction: false);
            _impulsiveNext = false;
        }

        /// <summary>An Impulsive battle ends: if the Cockatrice won, it eats the token or snatches the holder's shiny.</summary>
        void CockatriceAfterBattle(PendingBattleState pb)
        {
            if (pb.Report.IsTie) return;
            var ck = pb.AttackerWon ? pb.Attacker : pb.Defender;
            if (!IsCockatrice(ck)) return;
            var losers = pb.AttackerWon ? pb.DefenderUnits : pb.AttackerUnits;
            var loserSeat = pb.AttackerWon ? pb.Defender.PlayerIndex : pb.Attacker.PlayerIndex;
            // any battle the Cockatrice wins: it snatches a loser's shiny, or the token on the tile
            var ids = new HashSet<string>(losers.Select(u => u.InstanceId));
            var held = Shinies.FirstOrDefault(s => s.HolderId != null && ids.Contains(s.HolderId));
            if (held != null) { EatShiny(ck, held, loserSeat); return; }
            if (!pb.Impulsive) return;
            var token = ShinyTokensOn(pb.Tile.Coord).FirstOrDefault();
            if (token != null) EatShiny(ck, token, -1);
        }

        // ---------------- pushes ----------------
        /// <summary>Pushes each enemy faction's units on a tile (never shiny holders) to a random adjacent tile they can go to.</summary>
        void PushEnemiesRandomly(HexTileState t, int ckSeat)
        {
            foreach (var seat in t.Units.Where(u => u.OwnerPlayerIndex != ckSeat).Select(u => u.OwnerPlayerIndex).Distinct().ToList())
            {
                var movers = t.Units.Where(u => u.OwnerPlayerIndex == seat && ShinyOf(u) == null && CanBeMovedByEnemyEffect(u) && !IsRooted(u)).ToList();
                if (movers.Count == 0) continue;
                var dests = Neighbors(t).Where(n => WallBetween(t.Coord, n.Coord) == null && RoomOnTile(n, seat) > 0 &&
                                                   (!movers.Any(IsPlant) || IsBriarGround(n))).ToList();
                if (dests.Count == 0) continue;
                var to = dests[_rng.Next(dests.Count)];
                movers = movers.Take(RoomOnTile(to, seat)).ToList();
                RelocateUnits(t, to, movers);
                Log($"{movers.Count} of {Players[seat].DisplayName}'s unit(s) were pushed from {t.Coord} to {to.Coord}.");
            }
        }

        // ---------------- comeback, hatching, growth ----------------
        void CockatriceDrawPhase(PlayerState p)
        {
            if (!IsCockatrice(p)) return;
            var bird = CockatriceUnit(p);
            if (bird == null || (bird.BonusAttack >= 0 && bird.BonusDefense >= 0)) return;
            bird.BonusAttack = Mathf.Min(0, bird.BonusAttack + 1);
            bird.BonusDefense = Mathf.Min(0, bird.BonusDefense + 1);
            Log($"Growing back: the Cockatrice is now {bird.EffectiveAttack}/{bird.EffectiveDefense}/{bird.MaxHP}.");
        }

        bool TryHatch(PlayerState p)
        {
            if (CockatriceUnit(p) != null) return Nope("the Cockatrice is already on the board. It has nothing else to Recruit.");
            var egg = Board.Values.FirstOrDefault(t => t.Building != null && t.Building.Type == BuildingType.CockatriceEgg && t.Building.OwnerPlayerIndex == p.PlayerIndex);
            if (egg == null) return Nope("you have no Egg to hatch. Lay one in your Excavation phase (1 Wood, 1 Stone).");
            egg.Building = null;
            var bird = SpawnUnit(egg.Coord, "cockatrice", p, 1, true).FirstOrDefault();
            if (bird != null) { bird.BonusAttack = -3; bird.BonusDefense = -3; SyncGizzardHp(p); }
            MainPhaseActionsRemaining--;
            Log($"{p.DisplayName}'s Egg hatched at {egg.Coord}: the Cockatrice returns at 0/0/3 and grows back each Draw phase.");
            OnStateChanged?.Invoke();
            return true;
        }

        bool EggTileLegal(PlayerState p, HexTileState t, out string reason)
        {
            reason = null;
            if (CockatriceUnit(p) != null) { reason = "You lay an Egg only while the Cockatrice is not on the board."; return false; }
            if (t.EffectiveTerrain != TileTerrainType.Forest) { reason = "The Egg goes on a forest tile."; return false; }
            if (HasEnemyUnits(t, p.PlayerIndex)) { reason = "The Egg needs a tile with no enemy units."; return false; }
            if (NearestShinyDistance(t.Coord) < 3) { reason = "The Egg goes at least 3 tiles away from every shiny."; return false; }
            return true;
        }

        // ---------------- abilities ----------------
        void AddCockatrice(List<AbilitySpec> L, PlayerState p, int me)
        {
            var bird = CockatriceUnit(p);
            Func<HexTileState> birdTile = () => { var b = CockatriceUnit(p); return b == null ? null : FindUnitTile(b); };

            // Oh Shiny! (Move action, once per turn; Gem Fever gives one more)
            Func<HexTileState, bool> ohShinyLegal = t =>
            {
                var from = birdTile();
                if (from == null || t == from || !CanAddUnitToTile(t, me)) return false;
                var path = ChargePath(from.Coord, t.Coord, OhShinyMaxReach(p));
                if (path == null) return false;
                int d = path.Count + 1;
                if (d <= 2 && NearestShinyDistance(t.Coord) < NearestShinyDistance(from.Coord)) return true;
                // Targeted: charging at a marked unit goes 1 tile further
                return d <= 3 && NearestTargetDistance(me, t.Coord) < NearestTargetDistance(me, from.Coord);
            };
            L.Add(new AbilitySpec
            {
                Id = "oh_shiny", Name = "Oh Shiny!", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Move action, once per turn (Gem Fever: twice): within 3 tiles of a shiny, the Cockatrice moves up to 2 tiles and must end closer to the nearest shiny (3 tiles when it charges closer to a Targeted unit). " +
                          "You choose its route. Every enemy unit without a shiny on the tiles it passes through and where it ends is pushed to a random adjacent tile. Then Impulsive.",
                Prompt1 = "Click a tile up to 2 away that is closer to the nearest shiny (3 toward a Targeted unit).",
                Check = pl =>
                {
                    if (bird == null) return "The Cockatrice isn't on the board.";
                    if (MainPhaseActionsRemaining <= 0 && FreeMoveActions <= 0) return "No Main phase actions left.";
                    if (Uses("oh_shiny") >= 1 + Uses("gem_fever")) return "Already charged this turn.";
                    if (NearestShinyDistance(birdTile().Coord) > OhShinyRange) return "No shiny within 3 tiles.";
                    return Board.Values.Any(ohShinyLegal) ? null : "No tile in reach brings it closer to a shiny.";
                },
                Legal1 = (pl, t) => ohShinyLegal(t),
                Run = (pl, a, b, o) =>
                {
                    var from = birdTile();
                    var to = Board[a];
                    if (from == null || !ohShinyLegal(to)) return false;
                    MarkUsed("oh_shiny");
                    if (FreeMoveActions > 0) FreeMoveActions--; else MainPhaseActionsRemaining--;
                    _osFrom = from.Coord; _osTo = to.Coord;
                    OhShinyStep(pl);   // the player picks the route, one tile at a time, when there is more than one
                    return true;
                }
            });

            // The Gizzard: spend a set, once per Main phase (opens the Gizzard window)
            L.Add(new AbilitySpec
            {
                Id = "gizzard", Name = "The Gizzard", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = $"Free, once per Main phase: open the Gizzard and spend a set of eaten gems (their bonuses are lost). 2 different: Gem Fever (one extra Oh Shiny!). 3 different: Confounding Glare (push every enemy unit within 2 tiles of the Cockatrice, not holders). 2 the same: Bird Brain (the Cockatrice rampages up to 3 tiles on a route you choose, deals 1 HP to one enemy unit on a tile it enters, and pushes every unit without a shiny off each tile it enters, where you choose). " +
                          $"In the Gizzard: {(p.Gizzard.Count == 0 ? "nothing yet" : string.Join(", ", p.Gizzard.Select(x => GemName((GemType)x))))}.",
                Check = pl => Uses("gizzard") > 0 ? "Already used the Gizzard this turn." : GizzardSets(pl).Count == 0 ? "No set in the Gizzard yet (2 different gems, 3 different, or 2 the same)." :
                              bird == null ? "The Cockatrice isn't on the board." : null,
                Run = (pl, a, b, o) =>
                {
                    var all = GizzardSets(pl);
                    if (all.Count == 0) return false;
                    var c = NewChoice("gizzard_combine", me, "The Gizzard", "Choose a combination to spend. The gems you spend lose their bonuses.");
                    foreach (var x in all) { AddOption(c, x.label, CockatriceUnit(pl) != null); c.UnitIds.Add(string.Join(",", x.gems)); }
                    c.CanSkip = true;
                    return true;
                }
            });

            // Digest: free, eat any 1 gem from the Gizzard to heal 1 HP (the gem's bonus goes with it)
            L.Add(new AbilitySpec
            {
                Id = "gizzard_digest", Name = "Digest", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = "Free: consume any 1 gem in the Gizzard (its bonus is lost) to heal the Cockatrice 1 HP.",
                Check = pl => bird == null ? "The Cockatrice isn't on the board." : pl.Gizzard.Count == 0 ? "The Gizzard is empty." :
                              !pl.Gizzard.Any(g => DigestHeals(pl, (GemType)g)) ? "The Cockatrice has no HP to heal." : null,
                Run = (pl, a, b, o) =>
                {
                    if (pl.Gizzard.Count == 0) return false;
                    var c = NewChoice("gizzard_digest", me, "Digest", "Choose a gem to consume. The Cockatrice heals 1 HP and loses that gem's bonus.");
                    foreach (var g in pl.Gizzard) AddOption(c, GemName((GemType)g) + (g == (int)GemType.Emerald ? " (also -1 max HP)" : ""), DigestHeals(pl, (GemType)g));
                    c.CanSkip = true;
                    return true;
                }
            });

            // Lay an Egg is the Craft (Excavation); Hatch is the Recruit action. Both live in the shared Craft and Recruit.
        }

        /// <summary>Passing the shiny: any other player, once per turn, free, in their Main phase: their holder's shiny goes to
        /// another player's unit on the same or an adjacent tile (never the Cockatrice, never back to who passed it). +1 Authority.</summary>
        void AddShinyPassing(List<AbilitySpec> L, PlayerState p, int me)
        {
            if (CockatricePlayer == null || IsCockatrice(p)) return;
            Func<UnitInstance, bool> myHolder = u => u.OwnerPlayerIndex == me && ShinyOf(u) != null;
            Func<UnitInstance, List<UnitInstance>> receivers = h =>
            {
                var s = ShinyOf(h);
                var t = FindUnitTile(h);
                if (s == null || t == null) return new List<UnitInstance>();
                return Board.Values.Where(x => HexCoord.Distance(x.Coord, t.Coord) <= 1).SelectMany(x => x.Units)
                    .Where(u => u.OwnerPlayerIndex != me && u.OwnerPlayerIndex != s.LastGiverSeat && !IsCockatrice(Players[u.OwnerPlayerIndex]) &&
                                ShinyOf(u) == null && u.Definition.Id != "chrysalis").ToList();
            };
            if (!AllUnits.Any(myHolder)) return;
            L.Add(new AbilitySpec
            {
                Id = "pass_shiny", Name = "Pass the shiny", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile, General = true,
                Summary = "Free, once per turn: your unit holding a shiny passes it to another player's unit on the same or an adjacent tile (not the Cockatrice, and not back to whoever passed it to you). It scores nothing: that unit becomes the Cockatrice's target.",
                Prompt1 = "Click the tile of the unit that takes the shiny.",
                Check = pl => Uses("pass_shiny") > 0 ? "Already passed a shiny this turn." : AllUnits.Where(myHolder).Any(h => receivers(h).Count > 0) ? null : "No other player's unit is next to your shiny holder.",
                Legal1 = (pl, t) => AllUnits.Where(myHolder).Any(h => receivers(h).Any(u => t.Units.Contains(u))),
                Choices = (pl, a, b) =>
                {
                    var rs = AllUnits.Where(myHolder).SelectMany(h => receivers(h)).Where(u => Board[a].Units.Contains(u)).Distinct().ToList();
                    return rs.Count > 1 ? rs.Select(u => $"Give it to {Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name}").ToList() : null;
                },
                Run = (pl, a, b, o) =>
                {
                    var pairs = AllUnits.Where(myHolder).SelectMany(h => receivers(h).Where(u => Board[a].Units.Contains(u)).Select(u => (h: h, u: u))).ToList();
                    var rs = pairs.Select(x => x.u).Distinct().ToList();
                    if (rs.Count == 0) return false;
                    var r = rs[Mathf.Clamp(o, 0, rs.Count - 1)];
                    var h0 = pairs.First(x => x.u == r).h;
                    var s = ShinyOf(h0);
                    TakeShiny(s, h0);
                    s.LastGiverSeat = me;
                    GiveShiny(s, r);
                    MarkUsed("pass_shiny");
                    Reaction(Players[r.OwnerPlayerIndex], "Shiny passed", $"{pl.DisplayName} passed their shiny ({GemName(s.Gem)}) to your {r.Definition.Name}. The Cockatrice will come for it.");
                    return true;
                }
            });
        }

        /// <summary>Whether digesting this gem would heal the Cockatrice (an Emerald also takes 1 max HP with it).</summary>
        bool DigestHeals(PlayerState pl, GemType g)
        {
            var bird = CockatriceUnit(pl);
            if (bird == null) return false;
            int max = bird.MaxHP - (g == GemType.Emerald ? 1 : 0);
            return Mathf.Min(bird.CurrentHP, max) < max;
        }

        /// <summary>Every set the Gizzard can spend right now.</summary>
        public List<GizzardSet> GizzardSets(PlayerState pl)
        {
            var l = new List<GizzardSet>();
            var have = pl.Gizzard.Distinct().OrderBy(x => x).ToList();
            foreach (var g in have.Where(g => pl.Gizzard.Count(x => x == g) >= 2))
                l.Add(new GizzardSet { label = $"Bird Brain: 2 {GemName((GemType)g)} to rampage up to 3 tiles, pecking 1 enemy unit and pushing the rest", gems = new[] { g, g }, kind = 4 });
            for (int i = 0; i < have.Count; i++)
                for (int j = i + 1; j < have.Count; j++)
                    for (int k = j + 1; k < have.Count; k++)
                        l.Add(new GizzardSet { label = $"Confounding Glare: {GemName((GemType)have[i])}, {GemName((GemType)have[j])} and {GemName((GemType)have[k])} to push every enemy unit within 2 tiles (not holders)", gems = new[] { have[i], have[j], have[k] }, kind = 2 });
            for (int i = 0; i < have.Count; i++)
                for (int j = i + 1; j < have.Count; j++)
                    l.Add(new GizzardSet { label = $"Gem Fever: {GemName((GemType)have[i])} and {GemName((GemType)have[j])} for one extra Oh Shiny! this turn", gems = new[] { have[i], have[j] }, kind = 1 });
            return l;
        }

        /// <summary>How far Oh Shiny! can reach (3 while anyone is Targeted).</summary>
        int OhShinyMaxReach(PlayerState ck) => AllUnits.Any(u => u.CockatriceTargeted && u.OwnerPlayerIndex != ck.PlayerIndex) ? 3 : 2;

        int NearestTargetDistance(int ckSeat, HexCoord c)
        {
            int best = 99;
            foreach (var u in AllUnits.Where(u => u.CockatriceTargeted && u.OwnerPlayerIndex != ckSeat))
            {
                var t = FindUnitTile(u);
                if (t != null) best = Mathf.Min(best, HexCoord.Distance(t.Coord, c));
            }
            return best;
        }

        /// <summary>The tiles a charge passes through on the way (shortest path, no Iceberg Walls), or null if out of reach.</summary>
        List<HexCoord> ChargePath(HexCoord from, HexCoord to, int maxSteps)
        {
            int d = HexCoord.Distance(from, to);
            if (d == 0 || d > maxSteps) return null;
            var prev = new Dictionary<HexCoord, HexCoord>();
            var frontier = new List<HexCoord> { from };
            var seen = new HashSet<HexCoord> { from };
            for (int step = 0; step < d && frontier.Count > 0; step++)
            {
                var next = new List<HexCoord>();
                foreach (var c in frontier)
                    foreach (var n in c.GetNeighbors())
                    {
                        if (!Board.ContainsKey(n) || seen.Contains(n) || WallBetween(c, n) != null) continue;
                        if (HexCoord.Distance(n, to) != d - step - 1) continue;   // stay on a shortest path
                        seen.Add(n); prev[n] = c; next.Add(n);
                    }
                frontier = next;
            }
            if (!prev.ContainsKey(to)) return null;
            var path = new List<HexCoord>();
            for (var c = prev[to]; !c.Equals(from); c = prev[c]) path.Insert(0, c);
            return path;
        }

        void SpendGizzardSet(PlayerState pl, GizzardSet pick)
        {
            foreach (var g in pick.gems) pl.Gizzard.Remove(g);
            SyncGizzardHp(pl);
            MarkUsed("gizzard");
            if (pick.kind == 1) { MarkUsed("gem_fever"); Log("Gem Fever: the Cockatrice can charge once more this turn."); }
            else if (pick.kind == 4) { Log("Bird Brain! The Cockatrice goes on a rampage."); _bbSteps = 0; _bbPecked = false; AskBirdBrainStep(pl); }
            else
            {
                var c0 = FindUnitTile(CockatriceUnit(pl));
                Log("Confounding Glare!");
                if (c0 != null)
                    foreach (var t in Board.Values.Where(t => HexCoord.Distance(t.Coord, c0.Coord) <= 2).OrderByDescending(t => HexCoord.Distance(t.Coord, c0.Coord)).ToList())
                        PushEnemiesRandomly(t, pl.PlayerIndex);
            }
        }

        // ---------------- Oh Shiny! route ----------------
        HexCoord _osFrom, _osTo;

        /// <summary>The tiles the charge can step into next on a shortest route to its landing tile.</summary>
        List<HexCoord> OhShinyNextSteps(HexCoord at)
        {
            int left = HexCoord.Distance(at, _osTo);
            return at.GetNeighbors().Where(n => Board.ContainsKey(n) && WallBetween(at, n) == null && HexCoord.Distance(n, _osTo) == left - 1 &&
                                                (n.Equals(_osTo) || ChargePath(n, _osTo, left - 1) != null || left - 1 == 0)).ToList();
        }

        /// <summary>Oh Shiny!: move one tile along the charge. Where the route can go two ways, the Cockatrice player picks the
        /// tile; every enemy unit without a shiny on each tile it enters is pushed to a random adjacent tile.</summary>
        void OhShinyStep(PlayerState ck)
        {
            var bird = CockatriceUnit(ck);
            var at = bird == null ? null : FindUnitTile(bird);
            if (at == null) return;
            while (!at.Coord.Equals(_osTo))
            {
                var next = OhShinyNextSteps(at.Coord);
                if (next.Count == 0) break;
                if (next.Count > 1)
                {
                    var c = NewChoice("shiny_route", ck.PlayerIndex, "Oh Shiny!", $"Choose the Cockatrice's route: click the next tile it charges through on its way to {_osTo}. Enemy units without a shiny there are pushed aside.");
                    c.Tiles = next; c.Coord = at.Coord; c.CanSkip = false;
                    return;
                }
                at = OhShinyEnter(ck, bird, at, Board[next[0]]);
            }
            FinishOhShiny(ck, bird, at);
        }

        HexTileState OhShinyEnter(PlayerState ck, UnitInstance bird, HexTileState at, HexTileState to)
        {
            PushEnemiesRandomly(to, ck.PlayerIndex);   // everyone without a shiny scatters
            RelocateUnits(at, to, new List<UnitInstance> { bird });
            return to;
        }

        void FinishOhShiny(PlayerState ck, UnitInstance bird, HexTileState at)
        {
            bird.HasMovedThisTurn = true;
            Log($"Oh Shiny! The Cockatrice charged from {_osFrom} to {at.Coord}.");
            ApplyFireEntryDamage(at, new List<UnitInstance> { bird }, ck.PlayerIndex);
            CockatriceImpulsive(ck);
        }

        // ---------------- Bird Brain ----------------
        int _bbSteps; bool _bbPecked;

        /// <summary>Bird Brain: the next step of the rampage (up to 3), or the end of it.</summary>
        void AskBirdBrainStep(PlayerState ck)
        {
            var bird = CockatriceUnit(ck);
            var at = bird == null ? null : FindUnitTile(bird);
            if (at == null || _bbSteps >= 3) { FinishBirdBrain(ck); return; }
            var next = Neighbors(at).Where(n => WallBetween(at.Coord, n.Coord) == null && CanAddUnitToTile(n, ck.PlayerIndex)).Select(n => n.Coord).ToList();
            if (next.Count == 0) { FinishBirdBrain(ck); return; }
            var c = NewChoice("bird_brain_step", ck.PlayerIndex, "Bird Brain", $"Step {_bbSteps + 1} of 3: click the next tile for the Cockatrice to charge into.");
            c.Tiles = next; c.Coord = at.Coord; c.CanSkip = _bbSteps > 0; c.SkipLabel = "Stop the rampage here";
        }

        void FinishBirdBrain(PlayerState ck)
        {
            var bird = CockatriceUnit(ck);
            var at = bird == null ? null : FindUnitTile(bird);
            if (bird != null) bird.HasMovedThisTurn = true;
            if (at != null) ApplyFireEntryDamage(at, new List<UnitInstance> { bird }, ck.PlayerIndex);
            Log($"Bird Brain: the rampage ends after {_bbSteps} tile(s).");
        }

        /// <summary>Bird Brain on a tile it just entered: peck (if it hasn't yet), then push.</summary>
        void BirdBrainOnTile(PlayerState ck, HexTileState t)
        {
            var foes = t.Units.Where(u => u.OwnerPlayerIndex != ck.PlayerIndex).ToList();
            if (!_bbPecked && foes.Count > 0)
            {
                var c = NewChoice("bird_brain_peck", ck.PlayerIndex, "Bird Brain", $"Peck 1 enemy unit at {t.Coord} for 1 HP? (once per rampage)");
                c.Coord = t.Coord; c.CanSkip = false;
                foreach (var u in foes) { AddOption(c, $"Peck {Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name} ({u.CurrentHP}/{u.MaxHP} HP){(ShinyOf(u) != null ? ", holding a shiny" : "")}"); c.UnitIds.Add(u.InstanceId); }
                AddOption(c, "Don't peck here"); c.UnitIds.Add("");
                return;
            }
            BirdBrainPush(ck, t);
        }

        void BirdBrainPush(PlayerState ck, HexTileState t)
        {
            var movers = t.Units.Where(u => u.OwnerPlayerIndex != ck.PlayerIndex && ShinyOf(u) == null && CanBeMovedByEnemyEffect(u) && !IsRooted(u)).ToList();
            var dests = movers.Count == 0 ? new List<HexCoord>() :
                Neighbors(t).Where(n => WallBetween(t.Coord, n.Coord) == null && movers.Any(u => RoomOnTile(n, u.OwnerPlayerIndex) > 0) &&
                                        (!movers.Any(IsPlant) || IsBriarGround(n))).Select(n => n.Coord).ToList();
            if (dests.Count == 0) { AskBirdBrainStep(ck); return; }
            var c = NewChoice("bird_brain_push", ck.PlayerIndex, "Bird Brain", $"Click the tile next to {t.Coord} where the {movers.Count} unit(s) without a shiny are pushed.");
            c.Tiles = dests; c.Coord = t.Coord; c.CanSkip = false;
        }

        bool ResolveCockatriceChoice(PendingChoiceState c, PlayerState p, int option, HexCoord tile, bool skip)
        {
            if (c.Kind == "shiny_route")
            {
                var bird = CockatriceUnit(p);
                var at = bird == null ? null : FindUnitTile(bird);
                if (at == null) return true;
                var to = c.Tiles.Contains(tile) ? tile : c.Tiles[0];
                OhShinyEnter(p, bird, at, Board[to]);
                OhShinyStep(p);
                return true;
            }
            if (c.Kind == "bird_brain_step")
            {
                if (skip || !c.Tiles.Contains(tile)) { FinishBirdBrain(p); return true; }
                var bird = CockatriceUnit(p);
                var from = bird == null ? null : FindUnitTile(bird);
                if (from == null) { FinishBirdBrain(p); return true; }
                RelocateUnits(from, Board[tile], new List<UnitInstance> { bird });
                _bbSteps++;
                Log($"Bird Brain: the Cockatrice charged into {tile}.");
                BirdBrainOnTile(p, Board[tile]);
                return true;
            }
            if (c.Kind == "bird_brain_peck")
            {
                var t = Board[c.Coord];
                string id = option >= 0 && option < c.UnitIds.Count ? c.UnitIds[option] : "";
                var v = id == "" ? null : t.Units.FirstOrDefault(u => u.InstanceId == id);
                if (v != null)
                {
                    _bbPecked = true;
                    BeginRemovalEvent();
                    v.CurrentHP -= 1;
                    Log($"Bird Brain: the Cockatrice pecked {Players[v.OwnerPlayerIndex].DisplayName}'s {v.Definition.Name} for 1 HP.");
                    if (v.CurrentHP <= 0)
                    {
                        var held = ShinyOf(v);
                        if (held != null) EatShiny(p, held, v.OwnerPlayerIndex);   // it gulps down the shiny the holder dropped
                        RemoveUnitFromBoard(t, v, p.PlayerIndex);
                    }
                }
                BirdBrainPush(p, t);
                return true;
            }
            if (c.Kind == "bird_brain_push")
            {
                var t = Board[c.Coord];
                var to = c.Tiles.Contains(tile) ? Board[tile] : Board[c.Tiles[0]];
                foreach (var seat in t.Units.Where(u => u.OwnerPlayerIndex != p.PlayerIndex).Select(u => u.OwnerPlayerIndex).Distinct().ToList())
                {
                    var movers = t.Units.Where(u => u.OwnerPlayerIndex == seat && ShinyOf(u) == null && CanBeMovedByEnemyEffect(u) && !IsRooted(u)).Take(RoomOnTile(to, seat)).ToList();
                    if (movers.Count == 0) continue;
                    RelocateUnits(t, to, movers);
                    Log($"Bird Brain: {movers.Count} of {Players[seat].DisplayName}'s unit(s) were pushed from {t.Coord} to {to.Coord}.");
                }
                AskBirdBrainStep(p);
                return true;
            }
            if (c.Kind == "gizzard_combine")
            {
                if (skip || option < 0 || option >= c.UnitIds.Count) return true;
                var gems = c.UnitIds[option].Split(',').Select(int.Parse).ToArray();
                var pick = GizzardSets(p).FirstOrDefault(x => x.gems.SequenceEqual(gems));
                if (pick != null) SpendGizzardSet(p, pick);
                return true;
            }
            if (c.Kind == "gizzard_digest")
            {
                if (skip || option < 0 || option >= p.Gizzard.Count || !DigestHeals(p, (GemType)p.Gizzard[option])) return true;
                var g = p.Gizzard[option];
                p.Gizzard.RemoveAt(option);
                SyncGizzardHp(p);
                var bird = CockatriceUnit(p);
                if (bird != null) bird.CurrentHP = Mathf.Min(bird.MaxHP, bird.CurrentHP + 1);
                Log($"{p.DisplayName}'s Cockatrice digested a {GemName((GemType)g)} and healed 1 HP" + (bird != null ? $" ({bird.CurrentHP}/{bird.MaxHP})." : "."));
                return true;
            }
            if (c.Kind != "gizzard_drop") return false;
            if (option >= 0 && option < p.Gizzard.Count) { var g = p.Gizzard[option]; p.Gizzard.RemoveAt(option); Log($"The Gizzard dropped a {GemName((GemType)g)}."); }
            else if (p.Gizzard.Count > GizzardSize) p.Gizzard.RemoveAt(0);
            SyncGizzardHp(p);
            return true;
        }
    }
}
