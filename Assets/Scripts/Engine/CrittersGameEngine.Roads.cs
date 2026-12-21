using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    /// <summary>A Chicken Consul road or bridge: it joins two neighbouring tiles. Bridges are the ones that touch a stream.</summary>
    [Serializable]
    public class RoadPiece
    {
        public HexCoord A, B;
        public bool IsBridge;
        public int OwnerPlayerIndex;
        // what the two tiles looked like when the piece went down: a new faction tile on either end removes the piece
        public FactionOverlayTileType OverlayA, OverlayB;

        public bool Touches(HexCoord c) => A.Equals(c) || B.Equals(c);
        public HexCoord Other(HexCoord c) => A.Equals(c) ? B : A;
        public bool Joins(HexCoord x, HexCoord y) => (A.Equals(x) && B.Equals(y)) || (A.Equals(y) && B.Equals(x));
    }

    /// <summary>
    /// The Chicken Consul (Curly Tail's Warband until 0.8.16): Roads and Bridges. After the Consul ends a Move on an empty tile, once per turn, pay 1 Wood to lay
    /// 2 pieces from his tile (6 roads over land, 2 bridges onto or across streams). the Consul's units travel along the joined
    /// network of roads, bridges and War Parties in one Move action (at most 4 road or bridge steps). A faction tile placed on
    /// either end removes the piece (its placer gains 1 Authority). An enemy unit on an end of an isolated piece can remove it for
    /// any 1 resource, free, for 1 Authority.
    /// </summary>
    public partial class CrittersGameEngine
    {
        public const int RoadSupply = 6, BridgeSupply = 2, RoadStepsPerMove = 4;
        public List<RoadPiece> Roads = new List<RoadPiece>();

        public int RoadsLeft(int seat) => RoadSupply - Roads.Count(r => r.OwnerPlayerIndex == seat && !r.IsBridge);
        public int BridgesLeft(int seat) => BridgeSupply - Roads.Count(r => r.OwnerPlayerIndex == seat && r.IsBridge);

        bool NeedsBridge(HexCoord a, HexCoord b) =>
            Board.TryGetValue(a, out var ta) && Board.TryGetValue(b, out var tb) &&
            (ta.EffectiveTerrain == TileTerrainType.Stream || tb.EffectiveTerrain == TileTerrainType.Stream);

        bool CanLayPiece(int seat, HexCoord a, HexCoord b)
        {
            if (!Board.ContainsKey(a) || !Board.ContainsKey(b) || HexCoord.Distance(a, b) != 1) return false;
            if (Roads.Any(r => r.Joins(a, b))) return false;
            if (WallBetween(a, b) != null) return false;
            return NeedsBridge(a, b) ? BridgesLeft(seat) > 0 : RoadsLeft(seat) > 0;
        }

        void LayPiece(int seat, HexCoord a, HexCoord b)
        {
            bool bridge = NeedsBridge(a, b);
            Roads.Add(new RoadPiece { A = a, B = b, IsBridge = bridge, OwnerPlayerIndex = seat, OverlayA = Board[a].Overlay, OverlayB = Board[b].Overlay });
            Log($"{Players[seat].DisplayName} laid a {(bridge ? "bridge" : "road")} between {a} and {b}.");
        }

        /// <summary>A node of a faction's road network: Curly Tail's War Parties, or the Chicken Consul's Fortresses.</summary>
        bool IsWarPartyNode(HexCoord c, int seat) =>
            Board.TryGetValue(c, out var t) && t.Building != null && (t.Building.Type == BuildingType.WarParty || t.Building.Type == BuildingType.Fortress) && t.Building.OwnerPlayerIndex == seat;

        /// <summary>Whose roads these are, for messages ("the Chicken Consul's").</summary>
        string RoadOwnerName(int seat) => seat >= 0 && seat < Players.Count && Players[seat].Faction != null ? Players[seat].Faction.Name + "'s" : "the";

        /// <summary>A piece with no other road, bridge or War Party on either end.</summary>
        public bool IsIsolatedRoad(RoadPiece r) =>
            !Roads.Any(o => o != r && (o.Touches(r.A) || o.Touches(r.B))) && !IsWarPartyNode(r.A, r.OwnerPlayerIndex) && !IsWarPartyNode(r.B, r.OwnerPlayerIndex);

        /// <summary>
        /// Tiles a faction's units can reach from <paramref name="from"/> in one Move along the network: road and bridge
        /// steps (at most 4) and War Party links (War Parties within 2 tiles of each other, no step cost).
        /// </summary>
        public HashSet<HexCoord> RoadReach(HexCoord from, int seat)
        {
            var best = new Dictionary<HexCoord, int> { [from] = 0 };
            var queue = new Queue<HexCoord>();
            queue.Enqueue(from);
            var parties = Board.Values.Where(t => IsWarPartyNode(t.Coord, seat)).Select(t => t.Coord).ToList();
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                int steps = best[c];
                var next = new List<(HexCoord to, int cost)>();
                foreach (var r in Roads.Where(r => r.OwnerPlayerIndex == seat && r.Touches(c))) next.Add((to: r.Other(c), cost: steps + 1));
                if (IsWarPartyNode(c, seat))
                    foreach (var w in parties) if (!w.Equals(c) && HexCoord.Distance(c, w) <= 2) next.Add((to: w, cost: steps));
                foreach (var n in next)
                {
                    if (n.cost > RoadStepsPerMove) continue;
                    if (best.TryGetValue(n.to, out var had) && had <= n.cost) continue;
                    best[n.to] = n.cost;
                    queue.Enqueue(n.to);
                }
            }
            best.Remove(from);
            return new HashSet<HexCoord>(best.Keys);
        }

        /// <summary>After the Consul ends a Move on an empty tile: offer to lay roads and bridges (once per turn, 1 Wood for 2).</summary>
        void OfferRoadLaying(PlayerState p, HexTileState tile)
        {
            if (Uses("roads_laid") > 0 || CurrentTurnPlayerIndex != p.PlayerIndex) return;
            if (tile.Building != null || tile.Units.Any(u => u.OwnerPlayerIndex != p.PlayerIndex)) return;
            if (!p.ResourcePile.Contains(ResourceType.Wood)) return;
            if (!tile.Coord.GetNeighbors().Any(n => CanLayPiece(p.PlayerIndex, tile.Coord, n))) return;
            var c = NewChoice("road_offer", p.PlayerIndex, "Roads and Bridges",
                $"The Consul ended his move on an empty tile. Pay 1 Wood to lay 2 roads or bridges from {tile.Coord}? (once per turn; you have {RoadsLeft(p.PlayerIndex)} roads and {BridgesLeft(p.PlayerIndex)} bridges left)");
            AddOption(c, "Pay 1 Wood and lay 2 pieces", true);
            c.Coord = tile.Coord;
            c.CanSkip = true;
            c.SkipLabel = "Not now";
        }

        void AskRoadPiece(PlayerState p, HexCoord start, HexCoord end, int left)
        {
            var tiles = new HashSet<HexCoord>();
            foreach (var n in start.GetNeighbors()) if (CanLayPiece(p.PlayerIndex, start, n)) tiles.Add(n);
            if (!end.Equals(start)) foreach (var n in end.GetNeighbors()) if (CanLayPiece(p.PlayerIndex, end, n)) tiles.Add(n);
            if (tiles.Count == 0 || left <= 0) return;
            var c = NewChoice("road_place", p.PlayerIndex, "Lay a road or bridge",
                $"Click a green tile to join it to {(end.Equals(start) ? "the Consul's tile" : "the Consul's tile or your new road")} ({left} piece{(left == 1 ? "" : "s")} left). A piece that touches a stream is a bridge.");
            c.Tiles = tiles.ToList();
            c.Coord = start;
            c.Coord2 = end;
            c.Number = left;
            c.CanSkip = left == 1;
            c.SkipLabel = "Stop here";
        }

        bool ResolveRoadChoice(PendingChoiceState c, PlayerState p, int option, HexCoord tile, bool skip)
        {
            switch (c.Kind)
            {
                case "road_offer":
                    if (skip || option != 0 || !p.ResourcePile.Contains(ResourceType.Wood)) { Log($"{p.DisplayName} didn't lay roads."); return true; }
                    ReturnResourceToDeck(p.ResourcePile, p.ResourcePile.IndexOf(ResourceType.Wood));
                    MarkUsed("roads_laid");
                    Log($"{p.DisplayName} paid 1 Wood to lay roads and bridges.");
                    AskRoadPiece(p, c.Coord, c.Coord, 2);
                    return true;
                case "road_place":
                {
                    if (skip || !c.Tiles.Contains(tile)) return true;
                    // prefer extending the new road; otherwise branch from the Consul's tile
                    HexCoord from = !c.Coord2.Equals(c.Coord) && CanLayPiece(p.PlayerIndex, c.Coord2, tile) ? c.Coord2 : c.Coord;
                    if (!CanLayPiece(p.PlayerIndex, from, tile)) return true;
                    LayPiece(p.PlayerIndex, from, tile);
                    AskRoadPiece(p, c.Coord, tile, c.Number - 1);
                    return true;
                }
                case "road_pay":
                {
                    var r = ResourceForOption(option);
                    int i = p.ResourcePile.IndexOf(r);
                    if (i < 0) i = Mathf.Max(0, p.ResourcePile.FindIndex(x => x != ResourceType.Rotten));
                    if (p.SpendableCount > 0) { var paid = p.ResourcePile[i]; ReturnResourceToDeck(p.ResourcePile, i); Log($"{p.DisplayName} paid 1 {paid} to remove it."); }
                    return true;
                }
            }
            return false;
        }

        /// <summary>A faction tile now covers an end of a road or bridge: the piece is removed and the placer gains 1 Authority.</summary>
        public void SweepCoveredRoads()
        {
            foreach (var r in Roads.ToList())
            {
                if (!Board.TryGetValue(r.A, out var ta) || !Board.TryGetValue(r.B, out var tb)) { Roads.Remove(r); continue; }
                var covered = ta.Overlay != r.OverlayA && ta.Overlay != FactionOverlayTileType.None ? ta
                            : tb.Overlay != r.OverlayB && tb.Overlay != FactionOverlayTileType.None ? tb : null;
                if (covered == null)
                {
                    // a tile that went back to normal is fine; remember it
                    r.OverlayA = ta.Overlay; r.OverlayB = tb.Overlay;
                    continue;
                }
                Roads.Remove(r);
                int placer = covered.OverlayOwnerPlayerIndex;
                Log($"A faction tile at {covered.Coord} covered {RoadOwnerName(r.OwnerPlayerIndex)} {(r.IsBridge ? "bridge" : "road")}; it is removed.");
                if (placer >= 0 && placer < Players.Count && placer != r.OwnerPlayerIndex)
                {
                    AwardAuthority(placer, 1, $"Covered a {(r.IsBridge ? "bridge" : "road")}");
                    Reaction(Players[r.OwnerPlayerIndex], "Road removed", $"{Players[placer].DisplayName} placed a tile over your {(r.IsBridge ? "bridge" : "road")} at {covered.Coord}, removing it.");
                }
            }
        }

        /// <summary>Any other player: remove an isolated road or bridge where they have a unit, for any 1 resource (free, +1 Authority).</summary>
        void AddRoadRemoval(List<AbilitySpec> L, PlayerState p, int me)
        {
            if (!Roads.Any(r => r.OwnerPlayerIndex != me)) return;
            Func<HexTileState, List<RoadPiece>> removable = t =>
                t.Units.Any(u => u.OwnerPlayerIndex == me)
                    ? Roads.Where(r => r.OwnerPlayerIndex != me && r.Touches(t.Coord) && IsIsolatedRoad(r)).ToList()
                    : new List<RoadPiece>();
            L.Add(new AbilitySpec
            {
                Id = "remove_road", Name = "Tear up a road or bridge", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile, General = true,
                Summary = "Free: with a unit on an end of an isolated Chicken Consul road or bridge (no other road, bridge or War Party touching it), pay any 1 resource to remove it and gain 1 Authority.",
                Prompt1 = "Click a tile with your unit at the end of an isolated road or bridge.",
                Check = pl => pl.SpendableCount == 0 ? "Needs 1 resource." : Board.Values.Any(t => removable(t).Count > 0) ? null : "None of your units is at the end of an isolated road or bridge.",
                Legal1 = (pl, t) => removable(t).Count > 0,
                Choices = (pl, a, b) => Board.TryGetValue(a, out var t) && removable(t).Count > 1
                    ? removable(t).Select(r => $"Remove the {(r.IsBridge ? "bridge" : "road")} to {r.Other(a)}").ToList() : null,
                Run = (pl, a, b, o) =>
                {
                    var list = removable(Board[a]);
                    if (list.Count == 0 || pl.SpendableCount == 0) return false;
                    var r = list[Mathf.Clamp(o, 0, list.Count - 1)];
                    Roads.Remove(r);
                    Log($"{pl.DisplayName} tore up {RoadOwnerName(r.OwnerPlayerIndex)} {(r.IsBridge ? "bridge" : "road")} between {r.A} and {r.B}.");
                    AwardAuthority(me, 1, $"Removed a Chicken Consul {(r.IsBridge ? "bridge" : "road")}");
                    Reaction(Players[r.OwnerPlayerIndex], "Road removed", $"{pl.DisplayName} tore up your {(r.IsBridge ? "bridge" : "road")} between {r.A} and {r.B}.");
                    if (pl.ResourcePile.Distinct().Count() > 1)
                    {
                        var c = NewChoice("road_pay", me, "Pay for it", "Choose the resource you pay to tear it up.");
                        AddResourceOptions(c, pl);
                    }
                    else { var paid = pl.ResourcePile[0]; ReturnResourceToDeck(pl.ResourcePile, 0); Log($"{pl.DisplayName} paid 1 {paid} to remove it."); }
                    return true;
                }
            });
        }
    }
}
