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

        /// <summary>Forbidden Jar: any tile on the board, other factions' unique tiles included (they are replaced), as long as
        /// this player still has a unique tile in supply and the tile doesn't already hold one of their own.</summary>
        public List<HexCoord> ForbiddenJarTiles(PlayerState p)
        {
            var list = new List<HexCoord>();
            if (p == null || p.Faction == null) return list;
            int me = p.PlayerIndex;
            bool supply;
            switch (p.Faction.Id)
            {
                case FactionId.FirestartingSquirrels: supply = FireTilesLeft(p) > 0; break;
                case FactionId.Necromouser: supply = MiasmaTilesLeft(p) > 0; break;
                case FactionId.TroubleMakingTanukis: supply = p.FallenLeavesStack.Count > 0; break;
                case FactionId.CapybaraCaravan: supply = true; break;   // a stream needs no supply: the tile turns into a river
                case FactionId.GlacierKingdom: supply = GlacierTilesLeft(p) > 0; break;
                default: supply = false; break;
            }
            if (!supply) return list;
            // within 2 tiles of one of your units
            var mine = Board.Values.Where(t => t.Units.Any(u => u.OwnerPlayerIndex == me)).Select(t => t.Coord).ToList();
            foreach (var t in Board.Values)
                if (!(t.Overlay != FactionOverlayTileType.None && t.OverlayOwnerPlayerIndex == me) &&
                    !(p.Faction.Id == FactionId.CapybaraCaravan && (t.BaseTerrain == TileTerrainType.Stream || t.EffectiveTerrain == TileTerrainType.Stream)) &&   // Stream Tiles never go on a stream
                    mine.Any(c => HexCoord.Distance(c, t.Coord) <= 2))
                    list.Add(t.Coord);
            return list;
        }

        /// <summary>Windmill: other factions' unique tiles (Glacier Tiles included) within 3 tiles of one of this player's units.</summary>
        public List<HexCoord> WindmillTiles(PlayerState p)
        {
            var mine = Board.Values.Where(t => t.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex)).Select(t => t.Coord).ToList();
            return Board.Values.Where(t => t.Overlay != FactionOverlayTileType.None &&
                                           t.OverlayOwnerPlayerIndex >= 0 && t.OverlayOwnerPlayerIndex != p.PlayerIndex &&
                                           mine.Any(c => HexCoord.Distance(c, t.Coord) <= WindmillRange))
                               .Select(t => t.Coord).ToList();
        }
        public const int WindmillRange = 3;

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
            if (tiles.Count == 0) { Log($"Windmill: no other faction's unique tile is within {WindmillRange} tiles of {p.DisplayName}'s units."); return; }
            var c = NewChoice("windmill", p.PlayerIndex, "Windmill", $"Click another faction's unique tile within {WindmillRange} tiles of one of your units to remove it (or skip).");
            c.Tiles = tiles;
            c.CanSkip = true;
        }

        void ResolveForbiddenJar(PlayerState p, HexCoord at)
        {
            var t = Board[at];
            // another faction's unique tile is replaced (a Fire Tile goes over it instead, as fire always does)
            if (p.Faction.Id != FactionId.FirestartingSquirrels)
                for (int guard = 0; guard < 3 && t.Overlay != FactionOverlayTileType.None; guard++)
                {
                    int owner = t.OverlayOwnerPlayerIndex; string what = OverlayLabel(t);
                    ClearUniqueTile(t);
                    if (owner >= 0 && owner != p.PlayerIndex) Announce("Forbidden Jar", $"{p.DisplayName}'s Forbidden Jar replaced {Players[owner].DisplayName}'s {what} at {at}.");
                }
            switch (p.Faction.Id)
            {
                case FactionId.FirestartingSquirrels: PlaceFireTile(t, p.PlayerIndex); break;
                case FactionId.Necromouser: PlaceOverlayTile(at, FactionOverlayTileType.Miasma_Revealed, p.PlayerIndex); break;
                case FactionId.TroubleMakingTanukis: PlaceOverlayTile(at, FactionOverlayTileType.FallenLeaf_Unflipped, p.PlayerIndex); break;
                case FactionId.CapybaraCaravan:
                    if (StreamTilesLeft(p) > 0) PlaceOverlayTile(at, FactionOverlayTileType.CapybaraStream, p.PlayerIndex);
                    else ConvertToRiver(t);   // all 4 Stream Tiles are out: the tile itself becomes a river
                    break;
                case FactionId.GlacierKingdom: PlaceGlacierTile(p, at); break;
            }
            Log($"Forbidden Jar: {p.DisplayName} placed a {UniqueTileName(p.Faction.Id)} at {at}.");
        }

        /// <summary>Turns a tile into a river (stream terrain) for good: any unique faction tiles on it are removed first.
        /// Buildings, tokens and units stay. Used by the Capybaras' Forbidden Jar and the Riverkeeper's Deluge.</summary>
        internal void ConvertToRiver(HexTileState t)
        {
            for (int guard = 0; guard < 3 && t.Overlay != FactionOverlayTileType.None; guard++) ClearUniqueTile(t);
            if (t.Overlay != FactionOverlayTileType.None) { t.Overlay = FactionOverlayTileType.None; t.OverlayOwnerPlayerIndex = -1; }
            t.BaseTerrain = TileTerrainType.Stream;
        }

        void ResolveWindmill(PlayerState p, HexCoord at)
        {
            var t = Board[at];
            int owner = t.OverlayOwnerPlayerIndex;
            string what = OverlayLabel(t);
            int worth = UniqueTileRemovalAuthority(t);
            ClearUniqueTile(t);
            Log($"Windmill: {p.DisplayName} blew away {(owner >= 0 ? Players[owner].DisplayName + "'s " : "")}{what} at {at}.");
            if (owner >= 0) Announce("Windmill", $"{p.DisplayName}'s Windmill removed {Players[owner].DisplayName}'s {what} at {at}." +
                                                  (worth > 0 ? $" It scores the {worth} Authority that removing it is worth." : ""));
            if (worth > 0) AwardAuthority(p.PlayerIndex, worth, $"Windmill removed a {what}");
        }

        /// <summary>The Authority another player scores for removing this unique faction tile: a Miasma Tile, a Fire Tile
        /// or a flipped Trap Fallen Leaves tile is worth 1; the rest are worth nothing.</summary>
        public static int UniqueTileRemovalAuthority(HexTileState t)
        {
            switch (t.Overlay)
            {
                case FactionOverlayTileType.Miasma_Hidden:
                case FactionOverlayTileType.Miasma_Revealed:
                case FactionOverlayTileType.Fire:
                case FactionOverlayTileType.FallenLeaf_Trap:
                    return 1;
                default: return 0;
            }
        }

        /// <summary>Takes a unique faction tile off a tile. Under a Fire Tile, whatever the fire was covering comes back;
        /// Fallen Leaves go back to the Tanuki player's supply.</summary>
        void ClearUniqueTile(HexTileState t)
        {
            int owner = t.OverlayOwnerPlayerIndex;
            if (t.Overlay == FactionOverlayTileType.Fire)
            {
                t.Overlay = t.UnderFireOverlay; t.OverlayOwnerPlayerIndex = t.UnderFireOverlay == FactionOverlayTileType.None ? -1 : t.UnderFireOwner;
                t.UnderFireOverlay = FactionOverlayTileType.None; t.UnderFireOwner = -1;
                t.FireBurns = 0; t.FireSpread = false;
                return;
            }
            if (IsLeaves(t) && owner >= 0 && !t.LeafIsStarter)
                Players[owner].FallenLeavesStack.Add(t.Overlay == FactionOverlayTileType.FallenLeaf_Unflipped ? t.LeafIsTrap : t.Overlay == FactionOverlayTileType.FallenLeaf_Trap);
            t.LeafIsStarter = false;
            t.Overlay = FactionOverlayTileType.None;
            t.OverlayOwnerPlayerIndex = -1;
        }

        static string OverlayLabel(HexTileState t)
        {
            switch (t.Overlay)
            {
                case FactionOverlayTileType.Fire: return "Fire Tile";
                case FactionOverlayTileType.Miasma_Hidden:
                case FactionOverlayTileType.Miasma_Revealed: return "Miasma Tile";
                case FactionOverlayTileType.CapybaraStream: return "Capybara Stream Tile";
                case FactionOverlayTileType.SupplyLine: return "Supply Line Tile";
                case FactionOverlayTileType.Glacier: return "Glacier Tile";
                default: return IsLeaves(t) ? "Fallen Leaves tile" : "faction tile";
            }
        }
    }
}
