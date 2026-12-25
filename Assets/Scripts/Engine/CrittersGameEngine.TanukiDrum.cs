using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    /// <summary>
    /// Trouble Making Tanukis, 0.8.21: the Taiko Drum (a Main phase action for the Band: a Tanuki runs in, the Band
    /// battles, then the Band and its Tanukis slip away to an adjacent tile and may drop a Fallen Leaves tile there)
    /// and Switcheroo (swap two of your Fallen Leaves tiles).
    /// </summary>
    public partial class CrittersGameEngine
    {
        // The Taiko Drum battle in progress: who drums and where (-1 when none). Engine state, so it replays the same.
        int _taikoSeat = -1;

        /// <summary>The Tanukis' Fallen Leaves supply: 18 tiles, 8 of them Traps.</summary>
        public const int FallenLeavesTraps = 8, FallenLeavesPrank = 10;
        HexCoord _taikoTile;

        /// <summary>Neighbouring forest or Fallen Leaves tiles a drummed-up Tanuki can come from.</summary>
        List<HexCoord> TaikoSources(HexTileState tile) =>
            tile.Coord.GetNeighbors().Where(n => Board.TryGetValue(n, out var t) &&
                (IsFallenLeaves(t) || t.EffectiveTerrain == TileTerrainType.Forest)).ToList();

        void AddTanukiDrum(List<AbilitySpec> L, PlayerState p, int me)
        {
            Func<HexTileState> bandTile = () => TileOf(p, "band_of_troublemakers");
            Func<HexTileState, List<PlayerState>> foes = t => t == null ? new List<PlayerState>()
                : Players.Where(x => x.PlayerIndex != me && HasDefenderOn(t, x.PlayerIndex)).ToList();

            L.Add(new AbilitySpec
            {
                Id = "taiko_drum", Name = "Taiko Drum", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = "1 Main phase action, with the Band on a tile with an enemy unit: a Tanuki from your supply runs in free from an adjacent forest or Fallen Leaves tile, " +
                          "then the Band declares a battle there. After the HP damage, the Band and the basic Tanukis on its tile move to an adjacent tile of your choice, and you may place 1 random Fallen Leaves tile there.",
                Check = pl =>
                {
                    var t = bandTile();
                    if (t == null) return "The Band isn't on the board.";
                    if (Uses("taiko_drum") > 0) return "Already drummed this Main phase.";
                    if (MainPhaseActionsRemaining <= 0) return "You have no Main phase actions left.";
                    return foes(t).Count > 0 ? null : "The Band needs to be on a tile with an enemy unit.";
                },
                Choices = (pl, a, b) => foes(bandTile()).Select(x => $"Battle {x.DisplayName}").ToList(),
                Run = (pl, a, b, o) =>
                {
                    var t = bandTile();
                    var list = foes(t);
                    if (t == null || list.Count == 0) return false;
                    MarkUsed("taiko_drum");
                    MainPhaseActionsRemaining--;
                    var src = TaikoSources(t);
                    if (src.Count > 0 && UnitSupplyLeft(pl, "tanuki") > 0 && CanAddUnitToTile(t, me))
                    {
                        SpawnUnit(t.Coord, "tanuki", pl, 1);
                        Log($"Taiko Drum: the Band beat the drum and a Tanuki ran in from {src[0]} to {t.Coord}.");
                    }
                    else Log("Taiko Drum: the Band beat the drum, but no Tanuki could run in.");
                    OnAbilityUsed?.Invoke(me, "taiko_drum", t.Coord, t.Coord);
                    _taikoSeat = me; _taikoTile = t.Coord;
                    TryBattleOnTile(t.Coord, list[Mathf.Clamp(o, 0, list.Count - 1)].PlayerIndex, consumesMainPhaseAction: false);
                    // no real battle happened (Fragile Frogs, or only enemy tiles to clear): the Band still slips away
                    if (PendingBattle == null && _taikoSeat >= 0) TaikoRetreat();
                    return true;
                }
            });

            // Switcheroo: swap two of your Fallen Leaves tiles (flipped ones too)
            Func<HexTileState, bool> myLeaf = t => IsFallenLeaves(t) && t.OverlayOwnerPlayerIndex == me;
            L.Add(new AbilitySpec
            {
                Id = "switcheroo", Name = "Switcheroo", Phase = TurnPhase.MainPhase, Target = AbilityTarget.TwoTiles,
                Summary = "Free, once per Main phase, with the Band or a basic Tanuki on the board: two of your Fallen Leaves tiles (flipped ones too) swap places. Units stay where they are.",
                Prompt1 = "Click one of your Fallen Leaves tiles.", Prompt2 = "Click another of your Fallen Leaves tiles to swap it with.",
                Check = pl => Uses("switcheroo") > 0 ? "Already used Switcheroo this Main phase." :
                              !OnBoard(pl, "band_of_troublemakers") && !OnBoard(pl, "tanuki") ? "Needs the Band or a basic Tanuki on the board." :
                              Board.Values.Count(myLeaf) < 2 ? "Needs 2 of your Fallen Leaves tiles on the board." : null,
                Legal1 = (pl, t) => myLeaf(t),
                Legal2 = (pl, t1, t2) => myLeaf(t2) && t2 != t1,
                Run = (pl, a, b, o) =>
                {
                    if (!Board.TryGetValue(a, out var x) || !Board.TryGetValue(b, out var y) || x == y || !myLeaf(x) || !myLeaf(y)) return false;
                    MarkUsed("switcheroo");
                    var ov = x.Overlay; var trap = x.LeafIsTrap; var starter = x.LeafIsStarter;
                    x.Overlay = y.Overlay; x.LeafIsTrap = y.LeafIsTrap; x.LeafIsStarter = y.LeafIsStarter;
                    y.Overlay = ov; y.LeafIsTrap = trap; y.LeafIsStarter = starter;
                    Log($"{pl.DisplayName} pulled a Switcheroo: the Fallen Leaves tiles at {a} and {b} swapped places.");
                    return true;
                }
            });
        }

        /// <summary>After a Taiko Drum battle's HP damage: the Band and the basic Tanukis on its tile pick an adjacent tile to move to.</summary>
        void TaikoAfterBattle(PendingBattleState pb)
        {
            if (_taikoSeat < 0 || pb == null || pb.Attacker == null || pb.Attacker.PlayerIndex != _taikoSeat || pb.Tile == null || !pb.Tile.Coord.Equals(_taikoTile)) return;
            TaikoRetreat();
        }

        /// <summary>Whether this battle is the Tanukis' own Taiko Drum battle.</summary>
        bool IsTaikoBattle(PendingBattleState pb, PlayerState tanuki) =>
            _taikoSeat >= 0 && tanuki != null && tanuki.PlayerIndex == _taikoSeat && pb != null && pb.Tile != null && pb.Tile.Coord.Equals(_taikoTile);

        /// <summary>Quick Feet in a Taiko Drum battle: 1 random Fallen Leaves tile on the battle tile, or else on an adjacent forest tile.</summary>
        void TaikoQuickFeetLeaf(HexTileState tile, PlayerState p)
        {
            if (p.FallenLeavesStack.Count == 0) { Log($"Quick Feet: {p.DisplayName} has no Fallen Leaves tiles left."); return; }
            var spot = CanTakeForestOverlay(tile) ? tile
                : tile.Coord.GetNeighbors().Where(n => Board.ContainsKey(n)).Select(n => Board[n]).FirstOrDefault(CanTakeForestOverlay);
            if (spot == null) { Log("Quick Feet: no forest tile there could take a Fallen Leaves tile."); return; }
            PlaceOverlayTile(spot.Coord, FactionOverlayTileType.FallenLeaf_Unflipped, p.PlayerIndex);
            Log($"Quick Feet! {p.DisplayName} placed a Fallen Leaves tile at {spot.Coord} (Taiko Drum battle: no scatter).");
        }

        List<UnitInstance> TaikoMovers(HexTileState t, int seat) =>
            t.Units.Where(u => u.OwnerPlayerIndex == seat && u.CurrentHP > 0 && (u.Definition.Id == "band_of_troublemakers" || u.Definition.Id == "tanuki") && CanBeMovedByEnemyEffect(u)).ToList();

        void TaikoRetreat()
        {
            int seat = _taikoSeat;
            _taikoSeat = -1;
            if (seat < 0 || !Board.TryGetValue(_taikoTile, out var t)) return;
            var movers = TaikoMovers(t, seat);
            if (movers.Count == 0) return;
            var dests = t.Coord.GetNeighbors().Where(n => Board.TryGetValue(n, out var d) && RoomOnTile(d, seat) >= movers.Count).ToList();
            if (dests.Count == 0) { Log("Taiko Drum: there was no room on any adjacent tile, so the Band stayed put."); return; }
            var c = NewChoice("taiko_move", seat, "Taiko Drum",
                $"Click an adjacent tile: the Band and the basic Tanukis at {t.Coord} move there, and you may place a Fallen Leaves tile on it.");
            c.Coord = t.Coord;
            c.Tiles = dests;
            c.CanSkip = false;
        }

        /// <summary>Choices the Taiko Drum opens. Returns true when handled.</summary>
        bool ResolveTanukiDrumChoice(PendingChoiceState c, PlayerState p, int option, HexCoord tile, bool skip)
        {
            if (c.Kind == "taiko_move")
            {
                if (!Board.TryGetValue(c.Coord, out var from)) return true;
                var at = c.Tiles.Contains(tile) ? tile : c.Tiles[0];
                var to = Board[at];
                var movers = TaikoMovers(from, p.PlayerIndex).Take(RoomOnTile(to, p.PlayerIndex)).ToList();
                if (movers.Count > 0)
                {
                    RelocateUnits(from, to, movers);
                    Log($"Taiko Drum: the Band and {movers.Count - (movers.Any(u => u.Definition.Id == "band_of_troublemakers") ? 1 : 0)} Tanuki(s) slipped away from {from.Coord} to {to.Coord}.");
                }
                if (CanTakeForestOverlay(to) && p.FallenLeavesStack.Count > 0)
                {
                    var q = NewChoice("taiko_leaves", p.PlayerIndex, "Taiko Drum", $"Place a random Fallen Leaves tile at {to.Coord}?");
                    q.Coord = to.Coord;
                    AddOption(q, "Place a Fallen Leaves tile");
                    q.CanSkip = true;
                }
                return true;
            }
            if (c.Kind == "taiko_leaves")
            {
                if (skip || option < 0) return true;
                if (Board.TryGetValue(c.Coord, out var t) && CanTakeForestOverlay(t) && p.FallenLeavesStack.Count > 0)
                {
                    PlaceOverlayTile(c.Coord, FactionOverlayTileType.FallenLeaf_Unflipped, p.PlayerIndex);
                    Log($"Taiko Drum: {p.DisplayName} placed a Fallen Leaves tile at {c.Coord}.");
                }
                return true;
            }
            return false;
        }
    }
}
