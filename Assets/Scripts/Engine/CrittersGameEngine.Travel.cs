using System.Collections.Generic;
using System.Linq;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    /// <summary>How a unit got from one tile to another, for the board's animations.</summary>
    public enum TravelKind { Walk, Burrow, Leap }

    /// <summary>
    /// The tiles each unit actually went through since the board last drew it, so the walking animation follows the real
    /// route (an Oh Shiny! charge, a Bird Brain rampage, a push) instead of guessing a straight line; and whether it went
    /// underground (Tunnels) or leapt (a Frog's bounce, a flight). Not part of the game state: nothing reads it but the board.
    /// </summary>
    public partial class CrittersGameEngine
    {
        public readonly Dictionary<string, List<HexCoord>> UnitTrails = new Dictionary<string, List<HexCoord>>();
        public readonly Dictionary<string, TravelKind> UnitTravel = new Dictionary<string, TravelKind>();

        void NoteTravel(UnitInstance u, HexCoord from, HexCoord to, TravelKind kind = TravelKind.Walk)
        {
            if (u == null || from.Equals(to)) return;
            if (UnitTrails.Count > 300) ClearTrails();   // nothing is drawing them (a server, a simulation)
            if (!UnitTrails.TryGetValue(u.InstanceId, out var trail) || trail.Count == 0 || !trail[trail.Count - 1].Equals(from))
            {
                trail = new List<HexCoord> { from };
                UnitTrails[u.InstanceId] = trail;
                UnitTravel.Remove(u.InstanceId);
            }
            if (kind == TravelKind.Walk && HexCoord.Distance(from, to) > 1)
            {
                // several tiles in one step: the shortest way round the walls (a long jump means a supply line or a flight)
                var path = WalkPath(from, to);
                if (path == null || path.Count - 1 > HexCoord.Distance(from, to) + 2) { trail.Add(to); UnitTravel[u.InstanceId] = TravelKind.Leap; return; }
                trail.AddRange(path.Skip(1));
                return;
            }
            trail.Add(to);
            if (trail.Count > 24) trail.RemoveRange(0, trail.Count - 24);
            if (kind != TravelKind.Walk) UnitTravel[u.InstanceId] = kind;
        }

        /// <summary>A Move action: a step (or two) along the board, or a jump between linked tiles (Supply Lines, Tunnels).</summary>
        void NoteMoveAction(UnitInstance u, HexCoord from, HexCoord to)
        {
            bool tunnels = Board[from].Tokens.Any(t => t.Type == TokenType.Tunnel) && Board[to].Tokens.Any(t => t.Type == TokenType.Tunnel) && HexCoord.Distance(from, to) > 2;
            NoteTravel(u, from, to, tunnels ? TravelKind.Burrow : TravelKind.Walk);
        }

        /// <summary>The shortest route between two tiles over the board that doesn't cross an Iceberg Wall.</summary>
        List<HexCoord> WalkPath(HexCoord from, HexCoord to)
        {
            var prev = new Dictionary<HexCoord, HexCoord> { [from] = from };
            var q = new Queue<HexCoord>(); q.Enqueue(from);
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                if (c.Equals(to)) break;
                foreach (var n in c.GetNeighbors())
                    if (Board.ContainsKey(n) && !prev.ContainsKey(n) && WallBetween(c, n) == null) { prev[n] = c; q.Enqueue(n); }
            }
            if (!prev.ContainsKey(to)) return null;
            var path = new List<HexCoord> { to };
            while (!path[path.Count - 1].Equals(from)) path.Add(prev[path[path.Count - 1]]);
            path.Reverse();
            return path;
        }

        /// <summary>Editor checks only: walks a unit along a bending route of single steps (or one leap or burrow), the
        /// way an Oh Shiny! charge or a tunnel moves it, so the board's route animations can be looked at.</summary>
        public List<HexCoord> DebugRoute(UnitInstance u, int steps, TravelKind kind)
        {
            var from = FindUnitTile(u);
            if (from == null) return null;
            var path = new List<HexCoord> { from.Coord };
            var cur = from.Coord;
            int dir = 0;
            for (int i = 0; i < steps; i++)
            {
                var ns = cur.GetNeighbors();
                HexCoord? next = null;
                for (int k = 0; k < 6 && next == null; k++)
                {
                    var n = ns[(dir + k) % ns.Count];
                    if (Board.ContainsKey(n) && !path.Contains(n) && Board[n].Units.Count == 0) next = n;
                }
                if (next == null) break;
                dir += 2;   // turn each step, so a straight line would be visibly wrong
                cur = next.Value; path.Add(cur);
            }
            if (path.Count < 2) return null;
            if (kind == TravelKind.Walk)
                for (int i = 1; i < path.Count; i++) RelocateUnits(Board[path[i - 1]], Board[path[i]], new List<UnitInstance> { u });
            else RelocateUnits(from, Board[path[path.Count - 1]], new List<UnitInstance> { u }, kind);
            return path;
        }

        /// <summary>The board calls this once it has drawn the moves.</summary>
        public void ClearTrails() { UnitTrails.Clear(); UnitTravel.Clear(); }
    }
}
