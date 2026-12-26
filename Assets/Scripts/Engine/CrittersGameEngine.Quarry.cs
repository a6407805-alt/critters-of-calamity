using System.Collections.Generic;
using System.Linq;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    /// <summary>
    /// Quarry (every faction, since 0.8.16): free, once per turn in your End phase, mark a ruin tile where you have a unit
    /// and no enemy unit is standing. If one of your units is still on it at the start of your next Excavation phase,
    /// draw 1 relic card. Since 0.8.22 each ruin can be quarried only twice per game.
    /// </summary>
    public partial class CrittersGameEngine
    {
        bool _quarryAsked;

        /// <summary>Each ruin can be quarried only this many times in a game (by anyone).</summary>
        public const int QuarriesPerRuin = 2;
        /// <summary>How many times each ruin has been quarried so far.</summary>
        public Dictionary<HexCoord, int> QuarryCounts = new Dictionary<HexCoord, int>();
        public int TimesQuarried(HexCoord at) => QuarryCounts.TryGetValue(at, out var n) ? n : 0;

        /// <summary>The ruin tiles this player could quarry right now.</summary>
        public List<HexCoord> QuarryTiles(PlayerState p) =>
            Board.Values.Where(t => t.EffectiveTerrain == TileTerrainType.Ruin
                                    && t.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex)
                                    && !HasBlockingEnemyUnits(t, p)
                                    && TimesQuarried(t.Coord) < QuarriesPerRuin)
                        .Select(t => t.Coord).ToList();

        /// <summary>Start of the End phase: offers Quarry (returns true when it is waiting on the player's answer).</summary>
        bool AskQuarry(PlayerState p)
        {
            if (_quarryAsked) return false;
            _quarryAsked = true;
            var tiles = QuarryTiles(p);
            if (tiles.Count == 0) return false;
            var c = NewChoice("quarry", p.PlayerIndex, "Quarry",
                "Free: mark a ruin tile as quarried. If one of your units is still on it at the start of your next Excavation phase, you draw 1 relic card. Each ruin can be quarried only twice per game.");
            foreach (var t in tiles) { AddOption(c, $"Quarry the ruin at {t} ({QuarriesPerRuin - TimesQuarried(t)} left)"); c.UnitIds.Add($"{t.q},{t.r}"); }
            AddOption(c, "Don't quarry this turn");
            c.CanSkip = false;
            return true;
        }

        bool ResolveQuarryChoice(PendingChoiceState c, PlayerState p, int option)
        {
            if (c.Kind != "quarry") return false;
            if (option >= 0 && option < c.UnitIds.Count)
            {
                var parts = c.UnitIds[option].Split(',');
                var at = new HexCoord(int.Parse(parts[0]), int.Parse(parts[1]));
                p.Quarrying = true; p.QuarryTile = at;
                QuarryCounts[at] = TimesQuarried(at) + 1;
                Log($"{p.DisplayName} is quarrying the ruin at {at}. If one of their units is still there at the start of their next Excavation phase, they draw 1 relic card.");
                _deferredAbilityAnim = new DeferredAnim { Seat = p.PlayerIndex, Id = "quarry", A = at, B = at };   // the units mine the ruin
            }
            else Log($"{p.DisplayName} didn't quarry this turn.");
            ContinueEndPhase();
            return true;
        }

        /// <summary>Start of your Excavation phase: a quarry you still hold pays 1 relic card.</summary>
        void CollectQuarry(PlayerState p)
        {
            if (!p.Quarrying) return;
            p.Quarrying = false;
            if (Board.TryGetValue(p.QuarryTile, out var t) && t.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex))
            {
                var card = DrawRelicCard();
                if (card != null)
                {
                    p.RelicHand.Add(card);
                    Log($"{p.DisplayName}'s quarry at {p.QuarryTile} paid off: they drew 1 relic card.");
                    Reaction(p, "Quarry", $"Your units held the ruin at {p.QuarryTile}: you drew <b>{card.Name}</b>.");
                }
            }
            else Log($"{p.DisplayName}'s quarry at {p.QuarryTile} was abandoned (none of their units are left on it).");
        }

        /// <summary>Whether a tile is being quarried (for the board marker).</summary>
        public bool IsQuarried(HexCoord at) => Players.Any(x => x.Quarrying && x.QuarryTile.Equals(at));
    }
}
