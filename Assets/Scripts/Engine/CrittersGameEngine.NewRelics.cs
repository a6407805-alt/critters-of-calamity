using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    /// <summary>The Forbidden Jar and the Windmill: relics that place or remove unique faction tiles.</summary>
    public partial class CrittersGameEngine
    {
        /// <summary>The factions that have unique faction tiles: Fire, Miasma, Fallen Leaves, Capybara Stream and Glacier Tiles.</summary>
        public static bool HasUniqueFactionTiles(FactionId f) =>
            f == FactionId.FirestartingSquirrels || f == FactionId.Necromouser || f == FactionId.TroubleMakingTanukis ||
            f == FactionId.CapybaraCaravan || f == FactionId.GlacierKingdom;

        public static string UniqueTileName(FactionId f)
        {
            switch (f)
            {
                case FactionId.FirestartingSquirrels: return "Fire Tile";
                case FactionId.Necromouser: return "Miasma Tile";
                case FactionId.TroubleMakingTanukis: return "Fallen Leaves tile";
                case FactionId.CapybaraCaravan: return "Capybara Stream Tile";
                case FactionId.GlacierKingdom: return "Glacier Tile";
                default: return null;
            }
        }

        /// <summary>Forbidden Jar: where this player could place one of their unique faction tiles, by that tile's own rules.</summary>
        public List<HexCoord> ForbiddenJarTiles(PlayerState p)
        {
            var list = new List<HexCoord>();
            if (p == null || p.Faction == null) return list;
            int me = p.PlayerIndex;
            foreach (var t in Board.Values)
            {
                bool ok;
                switch (p.Faction.Id)
                {
                    case FactionId.FirestartingSquirrels:
                        ok = FireTilesLeft(p) > 0 && CanTakeFireTile(t); break;
                    case FactionId.Necromouser:
                        ok = MiasmaTilesLeft(p) > 0 && t.Overlay == FactionOverlayTileType.None && !IsOuterRing(t.Coord); break;
                    case FactionId.TroubleMakingTanukis:
                        ok = p.FallenLeavesStack.Count > 0 && CanTakeForestOverlay(t); break;
                    case FactionId.CapybaraCaravan:
                        ok = t.Overlay == FactionOverlayTileType.None && t.BaseTerrain == TileTerrainType.Forest && !IsOuterRing(t.Coord) &&
                             (t.Building == null || t.Building.OwnerPlayerIndex == me) &&
                             Neighbors(t).Any(n => n.BaseTerrain == TileTerrainType.Stream || n.Overlay == FactionOverlayTileType.CapybaraStream);
                        break;
                    case FactionId.GlacierKingdom:
                        ok = t.Overlay == FactionOverlayTileType.None && Neighbors(t).Any(n => IsGlacier(n) && n.OverlayOwnerPlayerIndex == me); break;
                    default: ok = false; break;
                }
                if (ok) list.Add(t.Coord);
            }
            return list;
        }

        /// <summary>Windmill: other factions' unique tiles within 2 tiles of one of this player's units. Glacier Tiles can't be
        /// removed by enemies, so they never count.</summary>
        public List<HexCoord> WindmillTiles(PlayerState p)
        {
            var mine = Board.Values.Where(t => t.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex)).Select(t => t.Coord).ToList();
            return Board.Values.Where(t => t.Overlay != FactionOverlayTileType.None && t.Overlay != FactionOverlayTileType.Glacier &&
                                           t.OverlayOwnerPlayerIndex >= 0 && t.OverlayOwnerPlayerIndex != p.PlayerIndex &&
                                           mine.Any(c => HexCoord.Distance(c, t.Coord) <= 2))
                               .Select(t => t.Coord).ToList();
        }

        void OfferForbiddenJar(PlayerState p)
        {
            var tiles = ForbiddenJarTiles(p);
            if (tiles.Count == 0) { Log($"Forbidden Jar: {p.DisplayName} has no legal tile for a {UniqueTileName(p.Faction.Id)}."); return; }
            var c = NewChoice("forbidden_jar", p.PlayerIndex, "Forbidden Jar", $"Click a legal tile to place one of your {UniqueTileName(p.Faction.Id)}s.");
            c.Tiles = tiles;
            c.CanSkip = false;
        }

        void OfferWindmill(PlayerState p)
        {
            var tiles = WindmillTiles(p);
            if (tiles.Count == 0) { Log($"Windmill: no other faction's unique tile is within 2 tiles of {p.DisplayName}'s units."); return; }
            var c = NewChoice("windmill", p.PlayerIndex, "Windmill", "Click another faction's unique tile within 2 tiles of one of your units to remove it (or skip).");
            c.Tiles = tiles;
            c.CanSkip = true;
        }

        void ResolveForbiddenJar(PlayerState p, HexCoord at)
        {
            var t = Board[at];
            switch (p.Faction.Id)
            {
                case FactionId.FirestartingSquirrels: PlaceFireTile(t, p.PlayerIndex); break;
                case FactionId.Necromouser: PlaceOverlayTile(at, FactionOverlayTileType.Miasma_Revealed, p.PlayerIndex); break;
                case FactionId.TroubleMakingTanukis: PlaceOverlayTile(at, FactionOverlayTileType.FallenLeaf_Unflipped, p.PlayerIndex); break;
                case FactionId.CapybaraCaravan: PlaceOverlayTile(at, FactionOverlayTileType.CapybaraStream, p.PlayerIndex); break;
                case FactionId.GlacierKingdom: PlaceGlacierTile(p, at); break;
            }
            Log($"Forbidden Jar: {p.DisplayName} placed a {UniqueTileName(p.Faction.Id)} at {at}.");
        }

        void ResolveWindmill(PlayerState p, HexCoord at)
        {
            var t = Board[at];
            int owner = t.OverlayOwnerPlayerIndex;
            string what = OverlayLabel(t);
            if (t.Overlay == FactionOverlayTileType.Fire)
            {
                // whatever the fire was covering comes back
                t.Overlay = t.UnderFireOverlay; t.OverlayOwnerPlayerIndex = t.UnderFireOwner;
                t.UnderFireOverlay = FactionOverlayTileType.None; t.UnderFireOwner = -1;
                t.FireBurns = 0; t.FireSpread = false;
            }
            else
            {
                if (IsLeaves(t) && owner >= 0)
                    Players[owner].FallenLeavesStack.Add(t.Overlay == FactionOverlayTileType.FallenLeaf_Unflipped ? t.LeafIsTrap : t.Overlay == FactionOverlayTileType.FallenLeaf_Trap);
                t.Overlay = FactionOverlayTileType.None;
                t.OverlayOwnerPlayerIndex = -1;
            }
            Log($"Windmill: {p.DisplayName} blew away {(owner >= 0 ? Players[owner].DisplayName + "'s " : "")}{what} at {at}.");
            if (owner >= 0) Announce("Windmill", $"{p.DisplayName}'s Windmill removed {Players[owner].DisplayName}'s {what} at {at}.");
        }

        static string OverlayLabel(HexTileState t)
        {
            switch (t.Overlay)
            {
                case FactionOverlayTileType.Fire: return "Fire Tile";
                case FactionOverlayTileType.Miasma_Hidden:
                case FactionOverlayTileType.Miasma_Revealed: return "Miasma Tile";
                case FactionOverlayTileType.CapybaraStream: return "Capybara Stream Tile";
                case FactionOverlayTileType.Glacier: return "Glacier Tile";
                default: return IsLeaves(t) ? "Fallen Leaves tile" : "faction tile";
            }
        }
    }
}
