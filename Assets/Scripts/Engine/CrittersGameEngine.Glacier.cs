using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    /// <summary>
    /// Part 15 Faction 11: Glacier Kingdom. Glacier Tiles spread from the Penguins' first iceberg and push enemy
    /// pieces off them; Iceberg Walls stand on tile edges and stop all movement across them; Snowfall Tokens build up
    /// into Avalanches.
    /// </summary>
    public partial class CrittersGameEngine
    {
        public const int GlacierTileSupply = 14;
        public const int IcebergWallSupply = 16;

        /// <summary>Iceberg Walls on the board (each stands on the edge between two adjacent tiles).</summary>
        public List<IcebergWall> IcebergWalls = new List<IcebergWall>();

        /// <summary>Free Move actions (Serrated Claws) that don't use a Main phase action.</summary>
        public int FreeMoveActions;

        // Frozen Harbor Effect 1: one extra Excavation action each turn
        bool _harborExtraUsed;

        PlayerState GlacierPlayer => Players.FirstOrDefault(x => x.Faction != null && x.Faction.Id == FactionId.GlacierKingdom);

        static bool IsGlacier(HexTileState t) => t != null && t.Overlay == FactionOverlayTileType.Glacier;

        public IcebergWall WallBetween(HexCoord a, HexCoord b) => IcebergWalls.FirstOrDefault(w => w.Joins(a, b));

        public int GlacierTilesLeft(PlayerState p) => Mathf.Max(0, GlacierTileSupply - Board.Values.Count(t => (IsGlacier(t) && t.OverlayOwnerPlayerIndex == p.PlayerIndex) ||
                                                                                                 (t.Overlay == FactionOverlayTileType.Fire && t.UnderFireOverlay == FactionOverlayTileType.Glacier && t.UnderFireOwner == p.PlayerIndex)));
        public int WallsLeft(PlayerState p) => Mathf.Max(0, IcebergWallSupply - IcebergWalls.Count(w => w.OwnerPlayerIndex == p.PlayerIndex));

        bool HarborOnBoard(PlayerState p) =>
            Board.Values.Any(t => t.Building != null && t.Building.Type == BuildingType.FrozenHarbor && t.Building.OwnerPlayerIndex == p.PlayerIndex);

        /// <summary>Frozen Harbor Effect 1: may this Excavation action be taken again this turn?</summary>
        public bool HarborExtraFree(PlayerState p) => p.Faction.Id == FactionId.GlacierKingdom && !_harborExtraUsed && HarborOnBoard(p);

        /// <summary>Marks an Excavation action as taken; the second use of one comes from the Frozen Harbor.</summary>
        void TakeExcavationSlot(ref bool used)
        {
            if (used) _harborExtraUsed = true;
            used = true;
        }

        /// <summary>Is there a way from a to b in exactly HexCoord.Distance(a, b) steps (up to 3) that crosses no Iceberg Wall?</summary>
        bool PathFreeOfWalls(HexCoord a, HexCoord b, int maxSteps)
        {
            int d = HexCoord.Distance(a, b);
            if (d == 0) return true;
            if (IcebergWalls.Count == 0 || d > maxSteps) return d <= maxSteps;
            var frontier = new List<HexCoord> { a };
            for (int step = 0; step < d; step++)
            {
                var next = new List<HexCoord>();
                foreach (var c in frontier)
                    foreach (var n in c.GetNeighbors())
                        if (Board.ContainsKey(n) && HexCoord.Distance(n, b) == d - step - 1 && WallBetween(c, n) == null && !next.Contains(n))
                            next.Add(n);
                frontier = next;
                if (frontier.Count == 0) return false;
            }
            return frontier.Contains(b);
        }

        /// <summary>The Iceberg Wall a push from a to b (1 or 2 tiles) would smash through, or null if a clear path exists.</summary>
        IcebergWall WallInTheWay(HexCoord a, HexCoord b)
        {
            int d = HexCoord.Distance(a, b);
            if (d == 0 || PathFreeOfWalls(a, b, 2)) return null;
            if (d == 1) return WallBetween(a, b);
            foreach (var m in a.GetNeighbors())
            {
                if (!Board.ContainsKey(m) || HexCoord.Distance(m, b) != 1) continue;
                var w = WallBetween(a, m) ?? WallBetween(m, b);
                if (w != null) return w;
            }
            return null;
        }

        /// <summary>Turns a tile into a Glacier Tile; enemy units and tokens on it are pushed to an adjacent tile the Glacier player picks.</summary>
        void PlaceGlacierTile(PlayerState g, HexCoord at)
        {
            var t = Board[at];
            PlaceOverlayTile(at, FactionOverlayTileType.Glacier, g.PlayerIndex);
            if (!IsGlacier(t)) return;
            Log($"{g.DisplayName} froze {at} into a Glacier Tile.");
            var seats = t.Units.Where(u => u.OwnerPlayerIndex != g.PlayerIndex && CanBeMovedByEnemyEffect(u)).Select(u => u.OwnerPlayerIndex)
                                       .Concat(t.Tokens.Where(k => k.OwnerPlayerIndex != g.PlayerIndex).Select(k => k.OwnerPlayerIndex))
                                       .Distinct().OrderBy(x => x).ToList();
            foreach (var seat in seats) OfferGlacierShove(g, t, seat);
            // Shiny Tokens with no one else's pieces to ride along with slide to a free tile next to the ice
            if (seats.Count == 0 && ShinyTokensOn(at).Any())
            {
                var spots = Neighbors(t).Where(n => !IsGlacier(n) && WallBetween(t.Coord, n.Coord) == null).ToList();
                if (spots.Count > 0) PushShinyTokens(t, spots[_rng.Next(spots.Count)]);
            }
        }

        /// <summary>The Cockatrice's Shiny Tokens slide off the ice with everything else (they belong to no one).</summary>
        void PushShinyTokens(HexTileState from, HexTileState to)
        {
            foreach (var sh in ShinyTokensOn(from.Coord).ToList())
            {
                sh.At = to.Coord;
                Log($"A Shiny Token slid from {from.Coord} to {to.Coord}.");
            }
        }

        void OfferGlacierShove(PlayerState g, HexTileState t, int seat)
        {
            var dest = Neighbors(t).Where(n => !IsGlacier(n) && WallBetween(t.Coord, n.Coord) == null &&
                                               (CanAddUnitToTile(n, seat) || !t.Units.Any(u => u.OwnerPlayerIndex == seat)))
                                   .Select(n => n.Coord).ToList();
            if (dest.Count == 0) { Log($"{Players[seat].DisplayName}'s pieces at {t.Coord} have nowhere to go and stay put."); return; }
            var who = t.Units.Where(u => u.OwnerPlayerIndex == seat).GroupBy(u => u.Definition.Name)
                             .Select(gr => gr.Count() == 1 ? gr.Key : $"{gr.Count()} {gr.Key}")
                             .Concat(t.Tokens.Where(k => k.OwnerPlayerIndex == seat).GroupBy(k => k.Type)
                                            .Select(gr => $"{gr.Count()} {TokenNames.Of(gr.Key)} Token{(gr.Count() == 1 ? "" : "s")}")).ToList();
            string whoText = who.Count == 0 ? "pieces" : string.Join(", ", who);
            var faction = Players[seat].Faction != null ? $" ({Players[seat].Faction.Name})" : "";
            var c = NewChoice("glacier_shove", g.PlayerIndex, $"Push {Players[seat].DisplayName}'s pieces off the ice",
                $"Moving {Players[seat].DisplayName}{faction}: {whoText} at {t.Coord}. Your new Glacier Tile pushes them onto an adjacent tile. Click a green tile.");
            c.Tiles = dest;
            c.Coord = t.Coord;
            c.Number = seat;
        }

        /// <summary>Moves a player's movable units (and, for a Glacier shove, their tokens) between tiles, as many as fit.</summary>
        List<UnitInstance> ShoveUnits(HexTileState from, HexTileState to, int seat, IEnumerable<UnitInstance> only = null, bool tokensToo = false)
        {
            // the Platy-Pope is Unyielding (never moved), and Trap Leaves and the War Axe hold their units in place too
            var movers = (only ?? from.Units.Where(u => u.OwnerPlayerIndex == seat)).Where(u => u.OwnerPlayerIndex == seat && !u.IsTrapped && u.Definition.Id != "chrysalis" && CanBeMovedByEnemyEffect(u)).ToList();
            int room = RoomOnTile(to, seat);
            if (movers.Count > room) movers = movers.Take(Mathf.Max(0, room)).ToList();
            if (movers.Count > 0) RelocateUnits(from, to, movers);
            int tokensMoved = 0;
            if (tokensToo)
                foreach (var k in from.Tokens.Where(x => x.OwnerPlayerIndex == seat).ToList())
                {
                    if (k.Type == TokenType.ThornSeed && !IsBriarGround(to)) continue;   // Thorn Seeds only sit on forest or Fallen Leaves
                    if (to.Tokens.Count < 2) { from.Tokens.Remove(k); to.Tokens.Add(k); tokensMoved++; }
                }
            if (tokensToo) PushShinyTokens(from, to);
            var g = GlacierPlayer;
            if (g != null && seat != g.PlayerIndex && movers.Count + tokensMoved > 0) ColdShoulder(g, seat, movers.Count, from.Coord, tokensMoved);
            return movers;
        }

        /// <summary>Cold Shoulder: each time a Glacier Kingdom effect moves another faction's units or tokens off a tile (never buildings), gain 1 Authority.</summary>
        void ColdShoulder(PlayerState g, int seat, int count, HexCoord from, int tokens = 0)
        {
            string what = count > 0 && tokens > 0 ? $"{count} unit(s) and {tokens} token(s)" : count > 0 ? $"{count} unit(s)" : $"{tokens} token(s)";
            AwardAuthority(g.PlayerIndex, 1, $"Cold Shoulder: the Glacier Kingdom moved {what} of {Players[seat].DisplayName}'s off {from}");
            Announce("Cold Shoulder", $"{g.DisplayName} gained 1 Authority: their Glacier Kingdom moved {what} of {Players[seat].DisplayName}'s off the tile at {from}.");
        }

        /// <summary>The Glacier player's Draw phase: the cold of the last round lifts.</summary>
        void GlacierStartOfTurn(PlayerState p)
        {
            if (p.Faction.Id != FactionId.GlacierKingdom) return;
            foreach (var u in Board.Values.SelectMany(t => t.Units)) u.Frozen = false;
            p.BlizzardActive = false;
        }

        void GlacierEndPhase(PlayerState p)
        {
            p.GlacierMovedEnemy = false;   // Cold Shoulder now pays out each time units are moved
        }

        /// <summary>Where the Frozen Harbor can go: the outer ring (the sea) with your Penguin or your Glacier Tile, or your Glacier Tile next to a stream.</summary>
        bool HarborSpot(HexTileState t, PlayerState pl)
        {
            if (t.Building != null || HasEnemyUnits(t, pl.PlayerIndex)) return false;
            bool myIce = IsGlacier(t) && t.OverlayOwnerPlayerIndex == pl.PlayerIndex;
            if (t.IsBoardEdge && (myIce || Has(t, pl, "penguin")) && t.Units.All(u => u.OwnerPlayerIndex == pl.PlayerIndex)) return true;
            return myIce && Neighbors(t).Any(n => n.EffectiveTerrain == TileTerrainType.Stream);
        }

        /// <summary>Penguins on a Glacier Tile that can slide.</summary>
        List<UnitInstance> Sliders(HexTileState t, int me) =>
            t.Units.Where(u => u.OwnerPlayerIndex == me && u.Definition.Id == "penguin" && !u.Frozen && !u.CannotMoveThisTurn && !u.IsTrapped).ToList();

        /// <summary>Slip and Slide: any distance in a straight line over Glacier Tiles, no walls; the slide stops at the first tile with enemy units.</summary>
        bool SlideLegal(PlayerState p, HexTileState from, HexTileState to)
        {
            int d = HexCoord.Distance(from.Coord, to.Coord);
            if (d < 1) return false;
            int dir = -1;
            for (int i = 0; i < 6; i++)
            {
                var c = from.Coord;
                for (int k = 0; k < d; k++) c = c.Neighbor(i);
                if (c.Equals(to.Coord)) { dir = i; break; }
            }
            if (dir < 0) return false;
            int nonGlacier = IsGlacier(from) ? 0 : 1;
            var cur = from.Coord;
            for (int k = 0; k < d; k++)
            {
                var nx = cur.Neighbor(dir);
                if (!Board.TryGetValue(nx, out var nt) || WallBetween(cur, nx) != null) return false;
                if (!IsGlacier(nt)) nonGlacier++;
                // enemy units stop the slide: the Penguins can't slide past them
                if (k < d - 1 && nt.Units.Any(u => u.OwnerPlayerIndex != p.PlayerIndex)) return false;
                cur = nx;
            }
            int allowance = p.BlizzardActive ? 2 : 0;
            return nonGlacier <= allowance && CanAddUnitToTile(to, p.PlayerIndex);
        }

        /// <summary>Slip and Slide: the Penguins crashed into a faction's units at 'at'; they're bumped 1 tile on in the slide direction.</summary>
        /// <summary>Slip and Slide: move this many Penguins from a to b (1 Move action) and bump enemies there.</summary>
        internal bool DoSlide(PlayerState pl, HexCoord a, HexCoord b, int count)
        {
            int me = pl.PlayerIndex;
            var from = Board[a]; var to = Board[b];
            var movers = Sliders(from, me);
            int room = RoomOnTile(to, me);
            movers = movers.Take(Mathf.Min(count, room)).ToList();
            if (movers.Count == 0) return false;
            RelocateUnits(from, to, movers);
            foreach (var u in movers) u.HasMovedThisTurn = true;
            if (FreeMoveActions > 0) FreeMoveActions--; else MainPhaseActionsRemaining--;
            Log($"{pl.DisplayName}'s {movers.Count} Penguin(s) slid from {a} to {b}.");
            int dir = SlideDirection(a, b);
            foreach (var seat in to.Units.Where(u => u.OwnerPlayerIndex != me).Select(u => u.OwnerPlayerIndex).Distinct().OrderBy(x => x).ToList())
                SlideBump(pl, b, seat, dir);
            return true;
        }

        void SlideBump(PlayerState p, HexCoord atCoord, int seat, int dir)
        {
            var at = Board[atCoord];
            var next = atCoord.Neighbor(dir);
            var victims = at.Units.Where(u => u.OwnerPlayerIndex == seat && !u.IsTrapped && u.Definition.Id != "chrysalis").ToList();
            if (victims.Count == 0) return;
            if (WallBetween(atCoord, next) != null)
            {
                var hurt = victims[0];
                hurt.CurrentHP -= 1;
                Log($"{Players[seat].DisplayName}'s units slammed into an Iceberg Wall: {hurt.Definition.Name} takes 1 HP.");
                if (hurt.CurrentHP <= 0) RemoveUnitFromBoard(at, hurt, p.PlayerIndex);
                return;
            }
            if (!Board.TryGetValue(next, out var nt) || RoomOnTile(nt, seat) <= 0)
            {
                Log($"There was nowhere to bump {Players[seat].DisplayName}'s units.");
                return;
            }
            var moved = ShoveUnits(at, nt, seat, victims);
            Log($"The sliding Penguins bumped {moved.Count} of {Players[seat].DisplayName}'s units to {next}.");
        }

        int SlideDirection(HexCoord from, HexCoord to)
        {
            int d = HexCoord.Distance(from, to);
            for (int i = 0; i < 6; i++)
            {
                var c = from;
                for (int k = 0; k < d; k++) c = c.Neighbor(i);
                if (c.Equals(to)) return i;
            }
            return 0;
        }

        /// <summary>Glacier Kingdom's abilities.</summary>
        private void AddGlacier(List<AbilitySpec> L, PlayerState p, int me)
        {
            bool emperor = Board.Values.SelectMany(t => t.Units).Any(u => u.OwnerPlayerIndex == me && u.Definition.Id == "emperor_penguin" && !u.Frozen);

            // ---- Draw phase ----
            L.Add(new AbilitySpec
            {
                Id = "ice_age", Name = "Ice Age", Phase = TurnPhase.DrawPhase, Target = AbilityTarget.Tile,
                Summary = emperor ? "Twice in your Draw phase (Frozen World): place a Glacier Tile next to one of your Glacier Tiles. Enemy units and tokens on it are pushed off."
                                  : "Once in your Draw phase: place a Glacier Tile next to one of your Glacier Tiles. Enemy units and tokens on it are pushed off.",
                Prompt1 = "Click a tile next to one of your Glacier Tiles.",
                Check = pl => Uses("ice_age") >= (emperor ? 2 : 1) ? "Already used this Draw phase." : GlacierTilesLeft(pl) <= 0 ? $"All {GlacierTileSupply} Glacier Tiles are on the board." : null,
                Legal1 = (pl, t) => t.Overlay == FactionOverlayTileType.None && Neighbors(t).Any(n => IsGlacier(n) && n.OverlayOwnerPlayerIndex == me),
                Run = (pl, a, b, o) =>
                {
                    MarkUsed("ice_age");
                    PlaceGlacierTile(pl, a);
                    return true;
                }
            });

            // Snowfall: one Snowfall Token of each level. Each Draw phase, pick one: Snowfall (place a Level 1 token, or raise
            // one of yours a level; Level 2 builds into a Snowman) or Avalanche (bring a Snowman down).
            Func<HexTileState, TokenInstance> raisable = t => t.Tokens.FirstOrDefault(x => x.OwnerPlayerIndex == me &&
                                     ((x.Type == TokenType.Snowfall1 && TokenSupplyLeft(p, TokenType.Snowfall2) > 0) ||
                                      (x.Type == TokenType.Snowfall2 && TokenSupplyLeft(p, TokenType.Snowfall3) > 0)));
            L.Add(new AbilitySpec
            {
                Id = "snowfall", Name = "Snowfall", Phase = TurnPhase.DrawPhase, Target = AbilityTarget.Tile,
                Summary = "Once per Draw phase, instead of an Avalanche: place your Level 1 Snowfall Token on one of your Glacier Tiles, or raise your Snowfall one level (1 to 2, or 2 into a Snowman). No, Snow Day!: building a Snowman gives 1 Authority. You have 1 Snowfall Token of each level.",
                Prompt1 = "Click one of your Glacier Tiles to start the snow, or a tile with your Level 1 or Level 2 Snowfall Token to raise it.",
                Check = pl => Uses("avalanche") > 0 ? "You already used Snowfall or Avalanche this Draw phase." :
                              TokenSupplyLeft(pl, TokenType.Snowfall1) <= 0 && !Board.Values.Any(t => raisable(t) != null) ? "Your Snowfall can't go any higher until the Snowman comes down." : null,
                Legal1 = (pl, t) => raisable(t) != null ||
                                    (IsGlacier(t) && t.OverlayOwnerPlayerIndex == me && TokenSupplyLeft(pl, TokenType.Snowfall1) > 0 && CanPlaceTokenOn(t, TokenType.Snowfall1)),
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    var k = raisable(t);
                    MarkUsed("avalanche");
                    if (k == null)
                    {
                        PlaceToken(a, TokenType.Snowfall1, pl);
                        Log($"Snow began to fall at {a} (Snowfall Level 1).");
                        return true;
                    }
                    k.Type = k.Type == TokenType.Snowfall1 ? TokenType.Snowfall2 : TokenType.Snowfall3;
                    if (k.Type == TokenType.Snowfall2) Log($"The snow at {a} built up to Level 2.");
                    else
                    {
                        Log($"The snow at {a} built up into a Snowman!");
                        AwardAuthority(pl.PlayerIndex, 1, "Snowfall: No, Snow Day! (built a Snowman)");
                    }
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "cascade", Name = "Avalanche", Phase = TurnPhase.DrawPhase, Target = AbilityTarget.Tile,
                Summary = "Once per Draw phase, instead of Snowfall: remove your Snowman. Every enemy unit and token within 2 tiles of it is pushed 1 tile (your Penguins never are): for each faction on each tile you pick an adjacent tile. Enemies pushed onto a Glacier Tile melt it and are frozen; a push through an Iceberg Wall breaks it and deals 1 HP.",
                Prompt1 = "Click a tile with your Snowman.",
                Check = pl => Uses("avalanche") > 0 ? "You already used Snowfall or Avalanche this Draw phase." :
                              !Board.Values.Any(t => t.Tokens.Any(k => k.OwnerPlayerIndex == me && k.Type == TokenType.Snowfall3)) ? "Needs your Snowman on the board (raise your Snowfall to build it)." : null,
                Legal1 = (pl, t) => t.Tokens.Any(k => k.OwnerPlayerIndex == me && k.Type == TokenType.Snowfall3),
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    t.Tokens.Remove(t.Tokens.First(k => k.OwnerPlayerIndex == me && k.Type == TokenType.Snowfall3));
                    MarkUsed("avalanche");
                    _avalanchePushed.Clear();
                    Log($"AVALANCHE at {a}!");
                    Announce("Avalanche!", $"{pl.DisplayName}'s Snowfall at {a} came down. Every enemy unit and token within 2 tiles is pushed 1 tile.");
                    foreach (var src in Board.Values.Where(x => HexCoord.Distance(x.Coord, a) <= 2).OrderBy(x => HexCoord.Distance(x.Coord, a)).ThenBy(x => x.Coord.q).ThenBy(x => x.Coord.r).ToList())
                        foreach (var seat in src.Units.Where(u => u.OwnerPlayerIndex != me).Select(u => u.OwnerPlayerIndex)
                                              .Concat(src.Tokens.Where(k => k.OwnerPlayerIndex >= 0 && k.OwnerPlayerIndex != me).Select(k => k.OwnerPlayerIndex))
                                              .Distinct().OrderBy(x => x).ToList())
                        {
                            var c = NewChoice("avalanche_push", me, "Avalanche",
                                $"Push {Players[seat].DisplayName}'s units and tokens at {src.Coord}: click a green adjacent tile (their own tile leaves them where they are).");
                            c.Coord = src.Coord;
                            c.Number = seat;
                            c.Tiles = Board.Values.Where(x => HexCoord.Distance(x.Coord, src.Coord) <= 1 && (x == src || CanAddUnitToTile(x, seat)))
                                                  .Select(x => x.Coord).ToList();
                        }
                    return true;
                }
            });

            // ---- Excavation phase ----
            L.Add(new AbilitySpec
            {
                Id = "iceberg_wall", Name = "Iceberg Wall", Phase = TurnPhase.ExcavationPhase, Target = AbilityTarget.TwoTiles,
                Summary = "Twice per Excavation phase: discard 1 Stone to build an Iceberg Wall (0/0/2) on an edge of a Glacier Tile with a Penguin. No unit can move across it.",
                Prompt1 = "Click one of your Glacier Tiles with a Penguin.",
                Prompt2 = "Click the neighbouring tile: the wall goes on the edge between the two.",
                Check = pl => Uses("iceberg_wall") >= 2 ? "Already built 2 walls this Excavation phase." : Count(pl, ResourceType.Stone) < 1 ? "Needs 1 Stone." :
                              WallsLeft(pl) <= 0 ? "All 16 Iceberg Walls are on the board." : null,
                Legal1 = (pl, t) => IsGlacier(t) && t.OverlayOwnerPlayerIndex == me && Has(t, pl, "penguin") && Neighbors(t).Any(n => WallBetween(t.Coord, n.Coord) == null),
                Legal2 = (pl, t1, t2) => HexCoord.Distance(t1.Coord, t2.Coord) == 1 && WallBetween(t1.Coord, t2.Coord) == null,
                Run = (pl, a, b, o) =>
                {
                    RemoveResources(pl, ResourceType.Stone, 1);
                    IcebergWalls.Add(new IcebergWall { A = a, B = b, HP = 2, OwnerPlayerIndex = me });
                    MarkUsed("iceberg_wall");
                    Log($"{pl.DisplayName} raised an Iceberg Wall between {a} and {b}.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "frozen_harbor", Name = "Craft the Frozen Harbor", Phase = TurnPhase.ExcavationPhase, Target = AbilityTarget.Tile,
                Summary = "Once per Excavation phase: discard 1 Wood and 1 Stone to place the Frozen Harbor on a tile on the outer ring of the map (the sea) that has your Penguin on it or is one of your Glacier Tiles, " +
                          "or on one of your Glacier Tiles next to a stream. While it stands: 1 extra Excavation action each turn, a Penguin on its tile can go Deep Sea Fishing, and Recruit places a Penguin there.",
                Prompt1 = "Click an outer-ring tile with your Penguin (or one of your Glacier Tiles), or a Glacier Tile next to a stream.",
                Check = pl => Uses("frozen_harbor") > 0 ? "Already used this Excavation phase." : BuildingSupplyLeft(pl, BuildingType.FrozenHarbor) <= 0 ? "The Frozen Harbor is already on the board." :
                              Count(pl, ResourceType.Wood) < 1 || Count(pl, ResourceType.Stone) < 1 ? "Needs 1 Wood and 1 Stone." : null,
                Legal1 = (pl, t) => HarborSpot(t, pl),
                Run = (pl, a, b, o) =>
                {
                    RemoveResources(pl, ResourceType.Wood, 1);
                    RemoveResources(pl, ResourceType.Stone, 1);
                    PlaceBuilding(a, BuildingType.FrozenHarbor, pl);
                    MarkUsed("frozen_harbor");
                    Log($"{pl.DisplayName} built the Frozen Harbor at {a}.");
                    return true;
                }
            });

            // ---- Main phase ----
            L.Add(new AbilitySpec
            {
                Id = "deep_sea_fishing", Name = "Deep Sea Fishing", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Once per Main phase, uses 1 Main phase action: the Emperor Penguin standing on the Frozen Harbor's tile fishes the open sea and brings back 1 Authority.",
                Prompt1 = "Click the Frozen Harbor tile with the Emperor Penguin.",
                Check = pl => Uses("deep_sea_fishing") > 0 ? "Already used this Main phase." : MainPhaseActionsRemaining <= 0 ? "You have no Main phase actions left." :
                              !HarborOnBoard(pl) ? "The Frozen Harbor isn't on the board." :
                              !Board.Values.Any(t => t.Building != null && t.Building.Type == BuildingType.FrozenHarbor && t.Building.OwnerPlayerIndex == me && Has(t, pl, "emperor_penguin"))
                                  ? "The Emperor Penguin has to stand on the Frozen Harbor's tile." : null,
                Legal1 = (pl, t) => t.Building != null && t.Building.Type == BuildingType.FrozenHarbor && t.Building.OwnerPlayerIndex == me && Has(t, pl, "emperor_penguin"),
                Run = (pl, a, b, o) =>
                {
                    MarkUsed("deep_sea_fishing");
                    MainPhaseActionsRemaining--;
                    int gain = 1;
                    AwardAuthority(me, gain, $"Deep Sea Fishing: the Emperor Penguin fished from the Frozen Harbor at {a}");
                    Announce("Deep Sea Fishing", $"{pl.DisplayName}'s Emperor Penguin fished the deep sea from the Frozen Harbor and brought back {gain} Authority.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "slide", Name = "Slip and Slide", Phase = TurnPhase.MainPhase, Target = AbilityTarget.TwoTiles,
                Summary = "1 Move action. First click a Glacier Tile with your Penguins, then click a tile any distance away in a straight line (no turns). " +
                          "Every tile they slide over and land on must be one of your Glacier Tiles, with no Iceberg Wall in the way. You choose how many of your Penguins on the first tile slide; they all land on the same tile. " +
                          "If enemy units are in the way, the Penguins stop on their tile and bump those units 1 tile on in the same direction; bumped into an Iceberg Wall, 1 of them takes 1 HP instead.",
                Prompt1 = "Click a Glacier Tile with your Penguins.",
                Prompt2 = "Click a Glacier Tile in a straight line.",
                Check = pl => MainPhaseActionsRemaining <= 0 && FreeMoveActions <= 0 ? "You have no Main phase actions left." :
                              !Board.Values.Any(t => Sliders(t, me).Count > 0 && Board.Values.Any(t2 => SlideLegal(pl, t, t2)))
                                  ? "Your Penguins need to stand on a Glacier Tile with another Glacier Tile in a straight line (no Iceberg Wall between, and room for them there)." : null,
                Legal1 = (pl, t) => Sliders(t, me).Count > 0 && Board.Values.Any(t2 => SlideLegal(pl, t, t2)),
                Legal2 = (pl, t1, t2) => SlideLegal(pl, t1, t2),
                Run = (pl, a, b, o) =>
                {
                    var from = Board[a]; var to = Board[b];
                    int max = Mathf.Min(Sliders(from, me).Count, RoomOnTile(to, me));
                    if (max <= 0) return false;
                    if (max == 1) return DoSlide(pl, a, b, 1);
                    // choose how many Penguins slide (they all go to the same tile)
                    var c = NewChoice("slide_count", me, "Slip and Slide", $"How many Penguins slide from {a} to {b}?");
                    c.Coord = a; c.Coord2 = b;
                    for (int n = 1; n <= max; n++) { c.Options.Add(n == max ? $"All {n} Penguins" : $"{n} Penguin{(n > 1 ? "s" : "")}"); c.OptionEnabled.Add(true); }
                    c.CanSkip = true; c.SkipLabel = "Cancel";
                    return true;
                }
            });

            if (!AllUnits.Any(u => u.OwnerPlayerIndex == me && u.Definition.Id == "emperor_penguin"))   // one at a time, as often as you like
                L.Add(new AbilitySpec
                {
                    Id = "summon_emperor", Name = "Summon Emperor Penguin", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                    Summary = "In your Main phase, while he isn't on the board: discard 2 Gold to place Emperor Penguin (0/2/3) on a tile with your Igloo or the Frozen Harbor.",
                    Prompt1 = "Click a tile with your Igloo or the Frozen Harbor.",
                    Check = pl => Count(pl, ResourceType.Gold) < 2 ? "Needs 2 Gold." : null,
                    Legal1 = (pl, t) => t.Building != null && t.Building.OwnerPlayerIndex == me &&
                                        (t.Building.Type == BuildingType.Igloo || t.Building.Type == BuildingType.FrozenHarbor) && CanAddUnitToTile(t, me),
                    Run = (pl, a, b, o) =>
                    {
                        RemoveResources(pl, ResourceType.Gold, 2);
                        SpawnUnit(a, "emperor_penguin", pl, 1);
                        pl.EmperorSummonedOnce = true;
                        Log($"{pl.DisplayName} crowned Emperor Penguin at {a}.");
                        return true;
                    }
                });

        }

        /// <summary>Any faction (but the Glacier Kingdom) can attack an Iceberg Wall: a Battle action, 1 damage per attacking unit, no dice.</summary>
        private void AddWallAttack(List<AbilitySpec> L, PlayerState p, int me)
        {
            if (IcebergWalls.Count == 0 || p.Faction.Id == FactionId.GlacierKingdom) return;
            Func<HexTileState, List<UnitInstance>> attackers = t => t.Units.Where(u => u.OwnerPlayerIndex == me && !IsRooted(u)).ToList();
            L.Add(new AbilitySpec
            {
                Id = "attack_wall", Name = "Attack an Iceberg Wall", Phase = TurnPhase.MainPhase, Target = AbilityTarget.TwoTiles, General = true,
                Summary = "Battle action, no dice: each of your units on a tile next to an Iceberg Wall deals it 1 HP (walls have 2). Breaking it gives 1 Authority. Your units stay where they are.",
                Prompt1 = "Click a tile with your units beside an Iceberg Wall.",
                Prompt2 = "Click the tile on the other side of the wall.",
                Check = pl => MainPhaseActionsRemaining <= 0 && ExtraBattleActions <= 0 ? "You have no Main phase actions left." : null,
                Legal1 = (pl, t) => attackers(t).Count > 0 && IcebergWalls.Any(w => w.A.Equals(t.Coord) || w.B.Equals(t.Coord)),
                Legal2 = (pl, t1, t2) => WallBetween(t1.Coord, t2.Coord) != null,
                Run = (pl, a, b, o) =>
                {
                    var w = WallBetween(a, b);
                    var from = Board[a];
                    var atk = attackers(from);
                    if (w == null || atk.Count == 0) return false;
                    w.HP -= atk.Count;
                    SpendBattleAction();
                    if (w.HP > 0) { Log($"{pl.DisplayName} hacked at the Iceberg Wall between {a} and {b} ({w.HP} HP left)."); return true; }
                    IcebergWalls.Remove(w);
                    Log($"{pl.DisplayName} smashed the Iceberg Wall between {a} and {b}.");
                    AwardAuthority(me, 1, "Removed an Iceberg Wall");
                    return true;
                }
            });
        }

        // Units already pushed by the current Avalanche (each unit moves once)
        readonly HashSet<string> _avalanchePushed = new HashSet<string>();

        /// <summary>Choices the Glacier Kingdom opens. Returns true when handled.</summary>
        bool ResolveGlacierChoice(PendingChoiceState c, PlayerState p, int option, HexCoord tile, bool skip)
        {
            switch (c.Kind)
            {
                case "glacier_shove":
                {
                    var from = Board[c.Coord];
                    var moved = ShoveUnits(from, Board[tile], c.Number, null, tokensToo: true);
                    Log($"{Players[c.Number].DisplayName}'s pieces were pushed off the ice from {c.Coord} to {tile}.");
                    return true;
                }
                case "avalanche_push":
                {
                    var from = Board[c.Coord];
                    var movers = from.Units.Where(u => u.OwnerPlayerIndex == c.Number && !_avalanchePushed.Contains(u.InstanceId)).ToList();
                    foreach (var u in movers) _avalanchePushed.Add(u.InstanceId);
                    bool hasTokens = from.Tokens.Any(k => k.OwnerPlayerIndex == c.Number);
                    if (tile.Equals(c.Coord) || (movers.Count == 0 && !hasTokens)) return true;
                    var to = Board[tile];
                    var wall = WallInTheWay(c.Coord, tile);
                    int tokensBefore = from.Tokens.Count(k => k.OwnerPlayerIndex == c.Number);
                    var moved = ShoveUnits(from, to, c.Number, movers, tokensToo: true);
                    int tokensMoved = tokensBefore - from.Tokens.Count(k => k.OwnerPlayerIndex == c.Number);
                    if (moved.Count == 0 && tokensMoved == 0) return true;
                    Log($"The Avalanche swept {moved.Count} unit(s) and {tokensMoved} token(s) of {Players[c.Number].DisplayName}'s from {c.Coord} to {tile}.");
                    if (wall != null && moved.Count > 0)
                    {
                        IcebergWalls.Remove(wall);
                        var hurt = moved[0];
                        hurt.CurrentHP -= 1;
                        Log($"They smashed through an Iceberg Wall: {hurt.Definition.Name} takes 1 HP.");
                        if (hurt.CurrentHP <= 0) RemoveUnitFromBoard(to, hurt, p.PlayerIndex);
                    }
                    if (c.Number != p.PlayerIndex && IsGlacier(to) && moved.Count > 0)
                    {
                        to.Overlay = FactionOverlayTileType.None;
                        to.OverlayOwnerPlayerIndex = -1;
                        Log($"The Glacier Tile at {tile} broke apart under them.");
                    }
                    return true;
                }
                case "slide_push":
                {
                    if (skip) return true;
                    int seat = c.Number / 8, dir = c.Number % 8;
                    var at = Board[c.Coord];
                    var next = c.Coord.Neighbor(dir);
                    var victims = at.Units.Where(u => u.OwnerPlayerIndex == seat && !u.IsTrapped && u.Definition.Id != "chrysalis").ToList();
                    if (victims.Count == 0) return true;
                    if (WallBetween(c.Coord, next) != null)
                    {
                        var hurt = victims[0];
                        hurt.CurrentHP -= 1;
                        Log($"{Players[seat].DisplayName}'s units slammed into an Iceberg Wall: {hurt.Definition.Name} takes 1 HP.");
                        if (hurt.CurrentHP <= 0) RemoveUnitFromBoard(at, hurt, p.PlayerIndex);
                        return true;
                    }
                    if (!Board.TryGetValue(next, out var nt) || RoomOnTile(nt, seat) <= 0)
                    {
                        Log($"There was nowhere to shove {Players[seat].DisplayName}'s units.");
                        return true;
                    }
                    var moved = ShoveUnits(at, nt, seat, victims);
                    Log($"The Penguins shoved {moved.Count} of {Players[seat].DisplayName}'s units to {next}.");
                    return true;
                }
                case "wall_shove":
                {
                    var from = Board[c.Coord];
                    var units = from.Units.Where(u => c.UnitIds.Contains(u.InstanceId)).ToList();
                    var moved = ShoveUnits(from, Board[tile], c.Number, units);
                    Log($"{p.DisplayName} moved {moved.Count} of {Players[c.Number].DisplayName}'s units to {tile}.");
                    return true;
                }
            }
            return false;
        }
    }
}
