using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    /// <summary>
    /// Round 1 protection: a faction whose building is destroyed in the first round places another one (its own building
    /// type) on a legal tile, with 1 basic unit.
    /// </summary>
    public partial class CrittersGameEngine
    {
        /// <summary>Seats still owed a round 1 rebuild (one entry per destroyed building).</summary>
        public List<int> RoundOneRebuildOwed = new List<int>();

        void NoteBuildingDestroyed(HexTileState t)
        {
            if (t?.Building == null || RoundNumber != 1 || IsPreGame) return;
            int seat = t.Building.OwnerPlayerIndex;
            if (seat < 0 || seat >= Players.Count) return;
            var p = Players[seat];
            if (p.Faction.PrimaryBuilding == BuildingType.None || t.Building.Type != p.Faction.PrimaryBuilding) return;
            RoundOneRebuildOwed.Add(seat);
        }

        /// <summary>Where a round 1 rebuild may go: no building, no enemy units, room for a unit, and the right terrain.</summary>
        public List<HexCoord> RoundOneRebuildTiles(PlayerState p)
        {
            var type = p.Faction.PrimaryBuilding;
            return Board.Values.Where(t =>
            {
                if (t.Building != null || t.Overlay == FactionOverlayTileType.Fire) return false;
                if (IsGlacier(t) && t.OverlayOwnerPlayerIndex != p.PlayerIndex) return false;
                if (t.Units.Any(u => u.OwnerPlayerIndex != p.PlayerIndex)) return false;
                if (!CanAddUnitToTile(t, p.PlayerIndex)) return false;
                var terr = t.EffectiveTerrain;
                switch (type)
                {
                    case BuildingType.Fortress: return terr == TileTerrainType.Ruin;
                    case BuildingType.Wallow: case BuildingType.TheCitadel: return terr == TileTerrainType.Forest || terr == TileTerrainType.Stream;
                    case BuildingType.Igloo: return terr == TileTerrainType.Forest || IsGlacier(t);
                    default: return terr == TileTerrainType.Forest;
                }
            }).Select(t => t.Coord).ToList();
        }

        /// <summary>After every command: offer the next owed round 1 rebuild.</summary>
        public void SweepRoundOneRebuilds()
        {
            if (RoundOneRebuildOwed.Count == 0 || PendingChoice != null || PendingBattle != null || WinnerPlayerIndex >= 0) return;
            int seat = RoundOneRebuildOwed[0];
            RoundOneRebuildOwed.RemoveAt(0);
            var p = Players[seat];
            if (BuildingSupplyLeft(p, p.Faction.PrimaryBuilding) <= 0) return;
            var tiles = RoundOneRebuildTiles(p);
            if (tiles.Count == 0) { Log($"Round 1 rebuild: {p.DisplayName} has no legal tile for a new {BuildingNames.Of(p.Faction.PrimaryBuilding)}."); return; }
            var c = NewChoice("round1_rebuild", seat, "Rebuild (round 1)",
                $"Your {BuildingNames.Of(p.Faction.PrimaryBuilding)} was destroyed in the first round. Click a legal tile to place a new one there with 1 basic unit.");
            c.Tiles = tiles;
            c.CanSkip = false;
            OnStateChanged?.Invoke();
        }

        void ResolveRoundOneRebuild(PlayerState p, HexCoord at)
        {
            PlaceBuilding(at, p.Faction.PrimaryBuilding, p);
            var basic = p.Faction.Id == FactionId.CarnivorousQueen ? p.Faction.Units.FirstOrDefault(u => u.Id == "larvae")
                      : p.Faction.Units.FirstOrDefault(u => !u.IsSpecialUnit);
            if (basic != null) SpawnUnit(at, basic.Id, p, 1);
            Log($"Round 1 rebuild: {p.DisplayName} placed a new {BuildingNames.Of(p.Faction.PrimaryBuilding)}" + (basic != null ? $" and 1 {basic.Name}" : "") + $" at {at}.");
        }
    }
}
