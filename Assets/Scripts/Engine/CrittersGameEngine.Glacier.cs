using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    /// <summary>
    /// Part 17 Faction 11: The Glacier Kingdom. Glacier Tiles spread from the Penguins' first iceberg and push enemy
    /// pieces off them; Iceberg Walls stand on tile edges and stop all movement across them; Snowfall Tokens build up
    /// into Avalanches; the Emperor Penguin's Blizzard freezes every unit caught out in the open.
    /// </summary>
    public partial class CrittersGameEngine
    {
        public const int GlacierTileSupply = 20;
        public const int IcebergWallSupply = 20;

        /// <summary>Iceberg Walls on the board (each stands on the edge between two adjacent tiles).</summary>
        public List<IcebergWall> IcebergWalls = new List<IcebergWall>();

        /// <summary>Free Move actions (Serrated Claws) that don't use a Main phase action.</summary>
        public int FreeMoveActions;

        // Frozen Harbor Effect 1: one extra Excavation action each turn
        bool _harborExtraUsed;

        PlayerState GlacierPlayer => Players.FirstOrDefault(x => x.Faction != null && x.Faction.Id == FactionId.GlacierKingdom);

        static bool IsGlacier(HexTileState t) => t != null && t.Overlay == FactionOverlayTileType.Glacier;

        public IcebergWall WallBetween(HexCoord a, HexCoord b) => IcebergWalls.FirstOrDefault(w => w.Joins(a, b));

        int GlacierTilesLeft(PlayerState p) => Mathf.Max(0, GlacierTileSupply - Board.Values.Count(t => IsGlacier(t) && t.OverlayOwnerPlayerIndex == p.PlayerIndex));
        int WallsLeft(PlayerState p) => Mathf.Max(0, IcebergWallSupply - IcebergWalls.Count(w => w.OwnerPlayerIndex == p.PlayerIndex));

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
            foreach (var seat in t.Units.Where(u => u.OwnerPlayerIndex != g.PlayerIndex).Select(u => u.OwnerPlayerIndex)
                                       .Concat(t.Tokens.Where(k => k.OwnerPlayerIndex != g.PlayerIndex).Select(k => k.OwnerPlayerIndex))
                                       .Distinct().OrderBy(x => x).ToList())
                OfferGlacierShove(g, t, seat);
        }

        void OfferGlacierShove(PlayerState g, HexTileState t, int seat)
        {
            var dest = Neighbors(t).Where(n => !IsGlacier(n) && WallBetween(t.Coord, n.Coord) == null &&
                                               (CanAddUnitToTile(n, seat) || !t.Units.Any(u => u.OwnerPlayerIndex == seat)))
                                   .Select(n => n.Coord).ToList();
            if (dest.Count == 0) { Log($"{Players[seat].DisplayName}'s pieces at {t.Coord} have nowhere to go and stay put."); return; }
            var c = NewChoice("glacier_shove", g.PlayerIndex, "Push them off the ice",
                $"Your new Glacier Tile pushes {Players[seat].DisplayName}'s units and tokens at {t.Coord} onto an adjacent tile. Click a green tile.");
            c.Tiles = dest;
            c.Coord = t.Coord;
            c.Number = seat;
        }

        /// <summary>Moves a player's movable units (and, for a Glacier shove, their tokens) between tiles, as many as fit.</summary>
        List<UnitInstance> ShoveUnits(HexTileState from, HexTileState to, int seat, IEnumerable<UnitInstance> only = null, bool tokensToo = false)
        {
            var movers = (only ?? from.Units.Where(u => u.OwnerPlayerIndex == seat)).Where(u => u.OwnerPlayerIndex == seat && !u.IsTrapped && u.Definition.Id != "chrysalis").ToList();
            int room = RoomOnTile(to, seat);
            if (movers.Count > room) movers = movers.Take(Mathf.Max(0, room)).ToList();
            if (movers.Count > 0) RelocateUnits(from, to, movers);
            if (tokensToo)
                foreach (var k in from.Tokens.Where(x => x.OwnerPlayerIndex == seat).ToList())
                    if (to.Tokens.Count < 2) { from.Tokens.Remove(k); to.Tokens.Add(k); }
            var g = GlacierPlayer;
            if (g != null && seat != g.PlayerIndex && movers.Count > 0) g.GlacierMovedEnemy = true;
            UpdateQueenHidden();
            return movers;
        }

        void Freeze(IEnumerable<UnitInstance> units, string why)
        {
            var list = units.Where(u => !u.Frozen).ToList();
            foreach (var u in list) u.Frozen = true;
            if (list.Count > 0) Log($"{list.Count} unit(s) frozen ({why}).");
        }

        /// <summary>Blizzard: every unit not on a tile with its faction's building or with 3+ units of its faction is frozen.</summary>
        void ApplyBlizzard()
        {
            foreach (var t in Board.Values)
                foreach (var grp in t.Units.GroupBy(u => u.OwnerPlayerIndex).ToList())
                {
                    bool home = t.Building != null && t.Building.OwnerPlayerIndex == grp.Key;
                    if (!home && grp.Count() < 3) Freeze(grp, "Blizzard");
                }
        }

        /// <summary>The Glacier player's Draw phase: the cold of the last round lifts.</summary>
        void GlacierStartOfTurn(PlayerState p)
        {
            if (p.Faction.Id != FactionId.GlacierKingdom) return;
            foreach (var u in Board.Values.SelectMany(t => t.Units)) u.Frozen = false;
            if (p.BlizzardActive) Log("The Blizzard ends.");
            p.BlizzardActive = false;
        }

        void GlacierEndPhase(PlayerState p)
        {
            bool frozenEnemy = Board.Values.SelectMany(t => t.Units).Any(u => u.OwnerPlayerIndex != p.PlayerIndex && u.Frozen);
            if (p.GlacierMovedEnemy || frozenEnemy) AwardAuthority(p.PlayerIndex, 1, "Cold Shoulder");
            p.GlacierMovedEnemy = false;
        }

        /// <summary>Penguins on a Glacier Tile that can slide.</summary>
        List<UnitInstance> Sliders(HexTileState t, int me) =>
            t.Units.Where(u => u.OwnerPlayerIndex == me && u.Definition.Id == "penguin" && !u.Frozen && !u.CannotMoveThisTurn && !u.IsTrapped).ToList();

        /// <summary>Slip and Slide: straight line, 1 or 2 tiles, over Glacier Tiles (up to 2 others during a Blizzard), no walls.</summary>
        bool SlideLegal(PlayerState p, HexTileState from, HexTileState to)
        {
            int d = HexCoord.Distance(from.Coord, to.Coord);
            if (d < 1 || d > 2) return false;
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
                cur = nx;
            }
            int allowance = p.BlizzardActive ? 2 : 0;
            return nonGlacier <= allowance && CanAddUnitToTile(to, p.PlayerIndex);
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

        /// <summary>The Glacier Kingdom's abilities.</summary>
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
                Check = pl => Uses("ice_age") >= (emperor ? 2 : 1) ? "Already used this Draw phase." : GlacierTilesLeft(pl) <= 0 ? "All 20 Glacier Tiles are on the board." : null,
                Legal1 = (pl, t) => t.Overlay == FactionOverlayTileType.None && Neighbors(t).Any(n => IsGlacier(n) && n.OverlayOwnerPlayerIndex == me),
                Run = (pl, a, b, o) =>
                {
                    MarkUsed("ice_age");
                    PlaceGlacierTile(pl, a);
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "snowfall", Name = "Avalanche: Snowfall", Phase = TurnPhase.DrawPhase, Target = AbilityTarget.Tile,
                Summary = "Avalanche (once per Draw phase, pick one): place a Level 1 Snowfall Token on one of your Glacier Tiles.",
                Prompt1 = "Click one of your Glacier Tiles.",
                Check = pl => Uses("avalanche") > 0 ? "You already used Avalanche this Draw phase." : TokenSupplyLeft(pl, TokenType.Snowfall1) <= 0 ? "All 3 Level 1 Snowfall Tokens are on the board." : null,
                Legal1 = (pl, t) => IsGlacier(t) && t.OverlayOwnerPlayerIndex == me && CanPlaceTokenOn(t, TokenType.Snowfall1),
                Run = (pl, a, b, o) =>
                {
                    MarkUsed("avalanche");
                    PlaceToken(a, TokenType.Snowfall1, pl);
                    Log($"Snow began to fall at {a} (Snowfall Level 1).");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "buildup", Name = "Avalanche: Buildup", Phase = TurnPhase.DrawPhase, Target = AbilityTarget.Tile,
                Summary = "Avalanche (once per Draw phase, pick one): raise one of your Snowfall Tokens one level (1 to 2, or 2 to 3).",
                Prompt1 = "Click a tile with your Level 1 or Level 2 Snowfall Token.",
                Check = pl => Uses("avalanche") > 0 ? "You already used Avalanche this Draw phase." : null,
                Legal1 = (pl, t) => t.Tokens.Any(k => k.OwnerPlayerIndex == me &&
                                     ((k.Type == TokenType.Snowfall1 && TokenSupplyLeft(pl, TokenType.Snowfall2) > 0) ||
                                      (k.Type == TokenType.Snowfall2 && TokenSupplyLeft(pl, TokenType.Snowfall3) > 0))),
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    var k = t.Tokens.First(x => x.OwnerPlayerIndex == me &&
                                     ((x.Type == TokenType.Snowfall1 && TokenSupplyLeft(pl, TokenType.Snowfall2) > 0) ||
                                      (x.Type == TokenType.Snowfall2 && TokenSupplyLeft(pl, TokenType.Snowfall3) > 0)));
                    k.Type = k.Type == TokenType.Snowfall1 ? TokenType.Snowfall2 : TokenType.Snowfall3;
                    MarkUsed("avalanche");
                    Log($"The snow at {a} built up to Level {(k.Type == TokenType.Snowfall2 ? 2 : 3)}.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "cascade", Name = "Avalanche: Cascade", Phase = TurnPhase.DrawPhase, Target = AbilityTarget.Tile,
                Summary = "Avalanche (once per Draw phase, pick one): remove a Level 3 Snowfall Token. Every unit within 2 tiles of it, yours too, is pushed: for each faction on each tile you pick a tile within 2 tiles. Enemies pushed onto a Glacier Tile melt it and are frozen; a push through an Iceberg Wall breaks it and deals 1 HP.",
                Prompt1 = "Click a tile with your Level 3 Snowfall Token.",
                Check = pl => Uses("avalanche") > 0 ? "You already used Avalanche this Draw phase." : null,
                Legal1 = (pl, t) => t.Tokens.Any(k => k.OwnerPlayerIndex == me && k.Type == TokenType.Snowfall3),
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    t.Tokens.Remove(t.Tokens.First(k => k.OwnerPlayerIndex == me && k.Type == TokenType.Snowfall3));
                    MarkUsed("avalanche");
                    _avalanchePushed.Clear();
                    Log($"AVALANCHE at {a}!");
                    Announce("Avalanche!", $"{pl.DisplayName}'s Snowfall at {a} came down. Every unit within 2 tiles is pushed.");
                    foreach (var src in Board.Values.Where(x => HexCoord.Distance(x.Coord, a) <= 2).OrderBy(x => HexCoord.Distance(x.Coord, a)).ThenBy(x => x.Coord.q).ThenBy(x => x.Coord.r).ToList())
                        foreach (var seat in src.Units.Select(u => u.OwnerPlayerIndex).Distinct().OrderBy(x => x).ToList())
                        {
                            var c = NewChoice("avalanche_push", me, "Avalanche",
                                $"Push {Players[seat].DisplayName}'s units at {src.Coord}: click a green tile within 2 tiles (their own tile leaves them where they are).");
                            c.Coord = src.Coord;
                            c.Number = seat;
                            c.Tiles = Board.Values.Where(x => HexCoord.Distance(x.Coord, src.Coord) <= 2 && (x == src || CanAddUnitToTile(x, seat)))
                                                  .Select(x => x.Coord).ToList();
                        }
                    return true;
                }
            });

            // ---- Excavation phase ----
            L.Add(new AbilitySpec
            {
                Id = "iceberg_wall", Name = "Iceberg Wall", Phase = TurnPhase.ExcavationPhase, Target = AbilityTarget.TwoTiles,
                Summary = "Free, twice per Excavation phase: discard 2 Stone to build an Iceberg Wall (0/0/2) on an edge of a Glacier Tile with a Penguin. No unit can move across it.",
                Prompt1 = "Click one of your Glacier Tiles with a Penguin.",
                Prompt2 = "Click the neighbouring tile: the wall goes on the edge between the two.",
                Check = pl => Uses("iceberg_wall") >= 2 ? "Already built 2 walls this Excavation phase." : Count(pl, ResourceType.Stone) < 2 ? "Needs 2 Stone." :
                              WallsLeft(pl) <= 0 ? "All 20 Iceberg Walls are on the board." : null,
                Legal1 = (pl, t) => IsGlacier(t) && t.OverlayOwnerPlayerIndex == me && Has(t, pl, "penguin") && Neighbors(t).Any(n => WallBetween(t.Coord, n.Coord) == null),
                Legal2 = (pl, t1, t2) => HexCoord.Distance(t1.Coord, t2.Coord) == 1 && WallBetween(t1.Coord, t2.Coord) == null,
                Run = (pl, a, b, o) =>
                {
                    RemoveResources(pl, ResourceType.Stone, 2);
                    IcebergWalls.Add(new IcebergWall { A = a, B = b, HP = 2, OwnerPlayerIndex = me });
                    MarkUsed("iceberg_wall");
                    RageOnEnemyPlacement(me, "an Iceberg Wall");
                    Log($"{pl.DisplayName} raised an Iceberg Wall between {a} and {b}.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "frozen_harbor", Name = "Craft the Frozen Harbor", Phase = TurnPhase.ExcavationPhase, Target = AbilityTarget.Tile,
                Summary = "Once per Excavation phase: discard 2 Wood to place the Frozen Harbor on a Glacier Tile on the edge of the board or next to a stream tile. While it stands: 1 extra Excavation action each turn, Penguins looting its tile gain 1 Gold, and Recruit places a Penguin there.",
                Prompt1 = "Click one of your Glacier Tiles on the board's edge or next to a stream.",
                Check = pl => Uses("frozen_harbor") > 0 ? "Already used this Excavation phase." : BuildingSupplyLeft(pl, BuildingType.FrozenHarbor) <= 0 ? "The Frozen Harbor is already on the board." :
                              Count(pl, ResourceType.Wood) < 2 ? "Needs 2 Wood." : null,
                Legal1 = (pl, t) => IsGlacier(t) && t.OverlayOwnerPlayerIndex == me && t.Building == null &&
                                    (t.IsBoardEdge || Neighbors(t).Any(n => n.EffectiveTerrain == TileTerrainType.Stream)),
                Run = (pl, a, b, o) =>
                {
                    RemoveResources(pl, ResourceType.Wood, 2);
                    PlaceBuilding(a, BuildingType.FrozenHarbor, pl);
                    MarkUsed("frozen_harbor");
                    Log($"{pl.DisplayName} built the Frozen Harbor at {a}.");
                    return true;
                }
            });

            // ---- Main phase ----
            L.Add(new AbilitySpec
            {
                Id = "slide", Name = "Slip and Slide", Phase = TurnPhase.MainPhase, Target = AbilityTarget.TwoTiles,
                Summary = "1 Move action: your Penguins on a tile slide up to 2 Glacier Tiles in a straight line (during a Blizzard, up to 2 other tiles count as Glacier). Ending on enemy units, you may shove them 1 tile further; into an Iceberg Wall they are frozen and 1 takes 1 HP.",
                Prompt1 = "Click a tile with your Penguins.",
                Prompt2 = "Click where they slide to (1 or 2 tiles in a straight line).",
                Check = pl => MainPhaseActionsRemaining <= 0 && FreeMoveActions <= 0 ? "You have no Main phase actions left." : null,
                Legal1 = (pl, t) => Sliders(t, me).Count > 0 && Board.Values.Any(t2 => SlideLegal(pl, t, t2)),
                Legal2 = (pl, t1, t2) => SlideLegal(pl, t1, t2),
                Run = (pl, a, b, o) =>
                {
                    var from = Board[a]; var to = Board[b];
                    var movers = Sliders(from, me);
                    int room = RoomOnTile(to, me);
                    if (movers.Count > room) movers = movers.Take(room).ToList();
                    if (movers.Count == 0) return false;
                    RelocateUnits(from, to, movers);
                    foreach (var u in movers) u.HasMovedThisTurn = true;
                    if (FreeMoveActions > 0) FreeMoveActions--; else MainPhaseActionsRemaining--;
                    Log($"{pl.DisplayName}'s {movers.Count} Penguin(s) slid from {a} to {b}.");
                    int dir = SlideDirection(a, b);
                    foreach (var seat in to.Units.Where(u => u.OwnerPlayerIndex != me && !IsHiddenQueen(u)).Select(u => u.OwnerPlayerIndex).Distinct().OrderBy(x => x).ToList())
                    {
                        var c = NewChoice("slide_push", me, "Slip and Slide",
                            $"Your Penguins crashed into {Players[seat].DisplayName}'s units at {b}. Shove them 1 tile on in the direction of the slide?");
                        AddOption(c, "Shove them");
                        c.CanSkip = true;
                        c.SkipLabel = "Leave them";
                        c.Coord = b;
                        c.Number = seat * 8 + dir;
                    }
                    UpdateQueenHidden();
                    return true;
                }
            });

            if (!p.EmperorSummonedOnce)
                L.Add(new AbilitySpec
                {
                    Id = "summon_emperor", Name = "Summon The Emperor Penguin", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                    Summary = "Once per game, in your Main phase: discard 2 Gold to place The Emperor Penguin (1/3/2) on a Glacier Tile with your Igloo or the Frozen Harbor.",
                    Prompt1 = "Click a Glacier Tile with your Igloo or the Frozen Harbor.",
                    Check = pl => Count(pl, ResourceType.Gold) < 2 ? "Needs 2 Gold." : null,
                    Legal1 = (pl, t) => IsGlacier(t) && t.Building != null && t.Building.OwnerPlayerIndex == me &&
                                        (t.Building.Type == BuildingType.Igloo || t.Building.Type == BuildingType.FrozenHarbor) && CanAddUnitToTile(t, me),
                    Run = (pl, a, b, o) =>
                    {
                        RemoveResources(pl, ResourceType.Gold, 2);
                        SpawnUnit(a, "emperor_penguin", pl, 1);
                        pl.EmperorSummonedOnce = true;
                        Log($"{pl.DisplayName} crowned The Emperor Penguin at {a}.");
                        return true;
                    }
                });

            if (emperor)
                L.Add(new AbilitySpec
                {
                    Id = "blizzard", Name = "Blizzard", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                    Summary = "Once per Main phase: discard 1 Gold to gain 1 Authority and start a Blizzard until your next Draw phase. Every unit not on a tile with its faction's building or with 3+ of its faction's units is frozen.",
                    Check = pl => Uses("blizzard") > 0 ? "Already used this Main phase." : pl.BlizzardActive ? "The Blizzard is already blowing." :
                                  Count(pl, ResourceType.Gold) < 1 ? "Needs 1 Gold." : null,
                    Run = (pl, a, b, o) =>
                    {
                        RemoveResources(pl, ResourceType.Gold, 1);
                        MarkUsed("blizzard");
                        pl.BlizzardActive = true;
                        AwardAuthority(me, 1, "Blizzard");
                        ApplyBlizzard();
                        Announce("Blizzard!", $"{pl.DisplayName}'s Emperor Penguin called down a Blizzard until their next Draw phase. Units away from their buildings and in groups smaller than 3 are frozen.");
                        return true;
                    }
                });
        }

        /// <summary>Any faction (but the Glacier Kingdom) can attack an Iceberg Wall: a Battle action, 1 damage per attacking unit, no dice.</summary>
        private void AddWallAttack(List<AbilitySpec> L, PlayerState p, int me)
        {
            if (IcebergWalls.Count == 0 || p.Faction.Id == FactionId.GlacierKingdom) return;
            Func<HexTileState, List<UnitInstance>> attackers = t => t.Units.Where(u => u.OwnerPlayerIndex == me && !IsRooted(u) && !IsHiddenQueen(u)).ToList();
            L.Add(new AbilitySpec
            {
                Id = "attack_wall", Name = "Attack an Iceberg Wall", Phase = TurnPhase.MainPhase, Target = AbilityTarget.TwoTiles, General = true,
                Summary = "Battle action, no dice: each of your units on a tile next to an Iceberg Wall deals it 1 HP (walls have 2). Breaking it gives 1 Authority, then the Glacier player moves your attacking units to an adjacent tile.",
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
                    var g = Players[w.OwnerPlayerIndex];
                    var dest = Neighbors(from).Where(n => WallBetween(a, n.Coord) == null && CanAddUnitToTile(n, me)).Select(n => n.Coord).ToList();
                    if (dest.Count > 0)
                    {
                        var c = NewChoice("wall_shove", g.PlayerIndex, "The wall comes down",
                            $"{pl.DisplayName}'s units broke your Iceberg Wall. Move the units that attacked it to an adjacent tile of your choice.");
                        c.Tiles = dest;
                        c.Coord = a;
                        c.Number = me;
                        c.UnitIds = atk.Select(u => u.InstanceId).ToList();
                    }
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
                    if (tile.Equals(c.Coord) || movers.Count == 0) return true;
                    var to = Board[tile];
                    var wall = WallInTheWay(c.Coord, tile);
                    var moved = ShoveUnits(from, to, c.Number, movers);
                    if (moved.Count == 0) return true;
                    Log($"The Avalanche swept {moved.Count} of {Players[c.Number].DisplayName}'s units from {c.Coord} to {tile}.");
                    if (wall != null)
                    {
                        IcebergWalls.Remove(wall);
                        var hurt = moved[0];
                        hurt.CurrentHP -= 1;
                        Log($"They smashed through an Iceberg Wall: {hurt.Definition.Name} takes 1 HP.");
                        if (hurt.CurrentHP <= 0) RemoveUnitFromBoard(to, hurt, p.PlayerIndex);
                    }
                    if (c.Number != p.PlayerIndex && IsGlacier(to))
                    {
                        to.Overlay = FactionOverlayTileType.None;
                        to.OverlayOwnerPlayerIndex = -1;
                        Freeze(moved.Where(u => to.Units.Contains(u)), "buried on a Glacier Tile by the Avalanche");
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
                    var victims = at.Units.Where(u => u.OwnerPlayerIndex == seat && !u.IsTrapped && u.Definition.Id != "chrysalis" && !IsHiddenQueen(u)).ToList();
                    if (victims.Count == 0) return true;
                    if (WallBetween(c.Coord, next) != null)
                    {
                        Freeze(victims, "slammed into an Iceberg Wall");
                        var hurt = victims[0];
                        hurt.CurrentHP -= 1;
                        Log($"{Players[seat].DisplayName}'s units slammed into an Iceberg Wall: {hurt.Definition.Name} takes 1 HP.");
                        if (hurt.CurrentHP <= 0) RemoveUnitFromBoard(at, hurt, p.PlayerIndex);
                        p.GlacierMovedEnemy = true;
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
