using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Engine;

namespace CrittersOfCalamity.Visuals
{
    /// <summary>
    /// Board animations, so everyone can follow what the other players are doing:
    ///  - units walk tile to tile when they move (by any means: a Move action, a push, a pull),
    ///  - recruited units step out of their building, summoned or placed units pop in,
    ///  - battles: both sides lunge at each other while the dice roll, then the fallen tip over and vanish,
    ///  - looting: a tree is chopped down (forest), a chest is dug up (ruin) or a resource is fished out (stream),
    ///    and what was found floats up over the looters.
    /// The board is redrawn from the game state after every change; this file compares each redraw with the one
    /// before (by unit id) to see what moved, arrived or left, and keeps timed effects running across redraws.
    /// </summary>
    public partial class Tabletop3DBoardRenderer
    {
        /// <summary>The HUD sets this: true while the battle or effect dice are on screen (removed units wait for it).</summary>
        public Func<bool> HoldRemovals = () => false;

        private Transform _fxRoot;
        private bool _animSkipNext = true;   // no animations for the first drawing of a game (or after a take-back)

        private struct UnitSnap { public Vector3 Pos; public HexCoord Tile; public int Owner; public List<Vector3> Ahead; }
        private Dictionary<string, UnitSnap> _lastUnits = new Dictionary<string, UnitSnap>();

        private class TileAction
        {
            public bool Battle;
            public HexCoord Tile;
            public int SeatA, SeatB;      // battle: attacker, defender; loot: the looter (SeatB unused)
            public int Winner = -1;
            public float Start, End;
            public Vector3 Spot;          // loot: where the prop stands
            public bool Started;
        }
        private readonly List<TileAction> _actions = new List<TileAction>();
        /// <summary>Units already gone from the game state but still on screen (falling over): where they stood and whose they were.</summary>
        private readonly Dictionary<PieceMotion, (HexCoord tile, int owner)> _ghosts = new Dictionary<PieceMotion, (HexCoord, int)>();
        private float TileStep => HexRadius * Mathf.Sqrt(3f);

        private Transform FxRoot
        {
            get
            {
                if (_fxRoot == null)
                {
                    _fxRoot = new GameObject("BoardFx").transform;
                    _fxRoot.SetParent(transform, false);
                }
                return _fxRoot;
            }
        }

        private void HookAnimEvents(CrittersGameEngine old, CrittersGameEngine engine)
        {
            if (old != null) { old.OnDiceRolled -= AnimBattle; old.OnLooted -= AnimLoot; old.OnBattleResolved -= AnimBattleOver; old.OnAbilityUsed -= OnAbilityAnim; }
            engine.OnAbilityUsed += OnAbilityAnim;
            HookFeedbackEvents(old, engine);
            GameAudio.Bind(engine);
            engine.OnDiceRolled += AnimBattle;
            engine.OnLooted += AnimLoot;
            engine.OnBattleResolved += AnimBattleOver;
            _animSkipNext = true;
            _actions.Clear();
            _ghosts.Clear();
            if (_fxRoot != null) { Destroy(_fxRoot.gameObject); _fxRoot = null; }
        }

        private void TickAnimClock()
        {
            BoardAnim.Clock += BoardAnim.Enabled ? BoardAnim.Dt : Time.deltaTime;
            _actions.RemoveAll(a => a.Started && BoardAnim.Clock > a.End + 3f);
            foreach (var dead in _ghosts.Keys.Where(k => k == null).ToList()) _ghosts.Remove(dead);
        }

        /// <summary>Units knocked out are still on screen, falling over.</summary>
        public bool RemovalsPlaying => _ghosts.Keys.Any(k => k != null);

        /// <summary>Any unit is still walking to where the last action put it.</summary>
        public bool UnitsWalking => BoardAnim.Enabled && _piecesRoot != null && _piecesRoot.GetComponentsInChildren<PieceMotion>().Any(m => m.Walking);

        /// <summary>Before a battle's first prompt: the two sides on the tile square off and trade a quick blow.
        /// Returns how long it lasts (seconds of real time).</summary>
        public float PreBattleClash(HexCoord tile, int attacker, int defender)
        {
            if (!BoardAnim.Enabled) return 0f;
            var ms = UnitMotionsOn(tile).ToList();
            var att = ms.Where(m => OwnerOf(m) == attacker).ToList();
            var def = ms.Where(m => OwnerOf(m) == defender).ToList();
            if (att.Count == 0 || def.Count == 0) return 0f;
            Vector3 ca = att.Aggregate(Vector3.zero, (v, m) => v + m.Home) / att.Count, cd = def.Aggregate(Vector3.zero, (v, m) => v + m.Home) / def.Count;
            float start = BoardAnim.Clock, end = start + 0.9f;
            foreach (var m in att) m.Fight(cd - m.Home, start, end, 0f, 0.10f * K);
            foreach (var m in def) m.Fight(ca - m.Home, start, end, 0.2f, 0.06f * K);
            return 0.9f / Mathf.Max(0.25f, BoardAnim.Speed);
        }

        /// <summary>A battle's lunges are still playing (or waiting for the dice to land).</summary>
        public bool FightRunning => BoardAnim.Enabled && _actions.Any(a => a.Battle && (!a.Started || BoardAnim.Clock < a.End));

        /// <summary>The HUD calls this when the battle dice have landed: the units fight while the dice stay on screen.</summary>
        public void StartPendingFights()
        {
            foreach (var a in _actions)
                if (a.Battle && !a.Started)
                {
                    a.Started = true;
                    a.Start = BoardAnim.Clock;
                    a.End = BoardAnim.Clock + 1.7f;
                    ApplyAction(a);
                }
        }

        /// <summary>The HP has been dealt: survivors on the winning side cheer, the losing side flinches.</summary>
        private void AnimBattleOver(BattleReport rep)
        {
            if (!BoardAnim.Enabled || rep == null) return;
            StartCoroutine(ReactNextFrame(rep));
        }

        private IEnumerator ReactNextFrame(BattleReport rep)
        {
            yield return null;   // after the board has been redrawn
            foreach (var m in UnitMotionsOn(rep.TileCoord))
            {
                int owner = OwnerOf(m);
                if (owner == rep.AttackerPlayerIndex || owner == rep.DefenderPlayerIndex)
                    m.React(!rep.IsTie && owner == rep.WinnerPlayerIndex);
            }
        }

        private int OwnerOf(PieceMotion m)
        {
            var tag = m.GetComponent<PieceRef>();
            return tag != null && tag.Unit != null ? tag.Unit.OwnerPlayerIndex : -1;
        }

        private string UnitIdOf(PieceMotion m)
        {
            var tag = m.GetComponent<PieceRef>();
            return tag != null && tag.Unit != null && tag.Unit.Definition != null ? tag.Unit.Definition.Id : null;
        }

        private IEnumerable<PieceMotion> UnitMotionsOn(HexCoord c)
        {
            if (_piecesRoot == null) yield break;
            foreach (var m in _piecesRoot.GetComponentsInChildren<PieceMotion>())
            {
                var tag = m.GetComponent<PieceRef>();
                if (tag != null && tag.Coord.Equals(c)) yield return m;
            }
        }

        private Vector3 TileTop(HexCoord c) => c.ToWorldPosition(HexRadius) + new Vector3(0f, TileThickness, 0f);

        // ------------------------------------------------------------------ before / after a redraw
        /// <summary>Called before the old pieces are destroyed: remembers where every unit stood and lifts out the
        /// ones that are leaving the board so they can fall over.</summary>
        private void AnimBeforeRebuild()
        {
            var still = new HashSet<string>();
            foreach (var t in _engine.Board.Values) foreach (var u in t.Units) still.Add(u.InstanceId);
            var snaps = new Dictionary<string, UnitSnap>();
            if (_piecesRoot != null && !_animSkipNext && BoardAnim.Enabled)
            {
                var hold = HoldRemovals;
                foreach (var m in _piecesRoot.GetComponentsInChildren<PieceMotion>())
                {
                    var tag = m.GetComponent<PieceRef>();
                    if (tag == null || tag.Unit == null) continue;
                    var snap = new UnitSnap { Pos = m.transform.localPosition, Tile = tag.Coord, Owner = tag.Unit.OwnerPlayerIndex };
                    if (m.Walking) snap.Ahead = new List<Vector3>(m.Remaining);
                    snaps[m.UnitId] = snap;
                    if (!still.Contains(m.UnitId))
                    {
                        // a unit knocked out in a battle fights on until the result has been shown, then falls
                        var at = tag.Coord;
                        m.transform.SetParent(FxRoot, false);
                        m.transform.localPosition = snap.Pos;
                        _ghosts[m] = (at, tag.Unit.OwnerPlayerIndex);
                        m.Die(() => hold() || _actions.Any(a => a.Battle && a.Tile.Equals(at) && BoardAnim.Clock < a.End), Puff);
                    }
                }
            }
            _lastUnits = snaps;
        }

        /// <summary>Called after the new pieces are built: starts the walks, arrivals and running tile effects.</summary>
        private void AnimAfterRebuild()
        {
            bool skip = _animSkipNext || !BoardAnim.Enabled;
            _animSkipNext = false;
            if (skip) { _lastUnits.Clear(); _engine.ClearTrails(); return; }

            var motions = _piecesRoot.GetComponentsInChildren<PieceMotion>();
            int arrivals = motions.Count(m => !_lastUnits.ContainsKey(m.UnitId));
            bool bulk = arrivals > 14;   // a whole army appearing at once (setup): pop them in quickly, in a wave
            var groupDelay = new Dictionary<HexCoord, int>();
            bool anyWalk = false, anyArrival = false;
            foreach (var m in motions)
            {
                var tag = m.GetComponent<PieceRef>();
                if (tag == null || tag.Unit == null) continue;
                HexCoord now = tag.Coord;
                if (_lastUnits.TryGetValue(m.UnitId, out var was))
                {
                    if (!was.Tile.Equals(now) || (was.Ahead != null && was.Ahead.Count > 0))
                    {
                        if (!was.Tile.Equals(now)) anyWalk = true;
                        groupDelay.TryGetValue(now, out int k); groupDelay[now] = k + 1;
                        // the route the game says it took (an Oh Shiny! charge, a rampage, a push), else the straight line
                        _engine.UnitTravel.TryGetValue(m.UnitId, out var how);
                        if (!was.Tile.Equals(now) && how == TravelKind.Leap) { m.Leap(was.Pos, k * 0.07f, Mathf.Clamp(HexCoord.Distance(was.Tile, now), 1, 4) * 0.55f * K); continue; }
                        if (!was.Tile.Equals(now) && how == TravelKind.Burrow) { m.Burrow(was.Pos, k * 0.07f, Puff); continue; }
                        var pts = new List<Vector3> { was.Pos };
                        if (!was.Tile.Equals(now))
                        {
                            List<HexCoord> route = null;
                            if (_engine.UnitTrails.TryGetValue(m.UnitId, out var trail) && trail.Count >= 2 && trail[trail.Count - 1].Equals(now))
                            {
                                int start = trail.LastIndexOf(was.Tile);
                                if (start >= 0) route = trail.GetRange(start, trail.Count - start);
                            }
                            if (route == null) route = HexLine(was.Tile, now);
                            for (int i = 1; i < route.Count - 1; i++) pts.Add(TileTop(route[i]) + new Vector3(0f, 0f, -0.15f * K));
                        }
                        else if (was.Ahead != null) pts.AddRange(was.Ahead.Take(Mathf.Max(0, was.Ahead.Count - 1)));
                        pts.Add(m.Home);
                        m.Walk(pts, k * 0.07f, TileStep);
                        if (pts.Count >= 3 && k == 0 && _engine.UnitTrails.ContainsKey(m.UnitId)) RouteDust(pts, 0f, TileStep);
                    }
                    else if ((was.Pos - m.Home).sqrMagnitude > 0.0004f) m.Slide(was.Pos);
                }
                else
                {
                    if (!bulk) anyArrival = true;
                    groupDelay.TryGetValue(now, out int k); groupDelay[now] = k + 1;
                    var tile = _engine.Board[now];
                    // a summoned special unit (every faction but the Capybaras) gets its own summoning effect
                    if (!bulk && tag.Unit.Definition.IsSpecialUnit)
                    {
                        SummonFx(m, tag.Unit, now);
                        continue;
                    }
                    bool recruited = !bulk && tile.Building != null && tile.Building.OwnerPlayerIndex == tag.Unit.OwnerPlayerIndex &&
                                     tile.Building.Type != BuildingType.Chrysalis;
                    if (recruited)
                    {
                        var door = TileTop(now) + BuildingSpot + new Vector3(0f, 0.02f, -0.18f * K);
                        m.Walk(new List<Vector3> { door, m.Home }, k * 0.12f, TileStep, fromBuilding: true);
                    }
                    else m.PopIn(bulk ? Mathf.Min(1.2f, 0.03f * k + 0.002f * (now.q * 7 + now.r * 3 & 63)) : k * 0.08f);
                }
            }
            _lastUnits.Clear();
            _engine.ClearTrails();
            if (anyWalk) GameAudio.Play(GameSfx.Move);
            if (anyArrival) GameAudio.Play(GameSfx.Recruit);

            // effects still running on a tile keep going with the redrawn pieces
            foreach (var a in _actions) if (BoardAnim.Clock >= a.Start && BoardAnim.Clock < a.End) ApplyAction(a);
        }

        private static List<HexCoord> HexLine(HexCoord a, HexCoord b)
        {
            int n = HexCoord.Distance(a, b);
            var res = new List<HexCoord>();
            for (int i = 0; i <= n; i++)
            {
                float t = n == 0 ? 0f : i / (float)n;
                float q = Mathf.Lerp(a.q + 1e-6f, b.q + 1e-6f, t), r = Mathf.Lerp(a.r + 2e-6f, b.r + 2e-6f, t), s = -q - r;
                int rq = Mathf.RoundToInt(q), rr = Mathf.RoundToInt(r), rs = Mathf.RoundToInt(s);
                float dq = Mathf.Abs(rq - q), dr = Mathf.Abs(rr - r), ds = Mathf.Abs(rs - s);
                if (dq > dr && dq > ds) rq = -rr - rs; else if (dr > ds) rr = -rq - rs;
                res.Add(new HexCoord(rq, rr));
            }
            return res;
        }

        // ------------------------------------------------------------------ battle
        private void AnimBattle(BattleReport rep)
        {
            if (!BoardAnim.Enabled || rep == null) return;
            foreach (var dead in _ghosts.Keys.Where(k => k == null).ToList()) _ghosts.Remove(dead);
            var a = new TileAction
            {
                Battle = true, Tile = rep.TileCoord, SeatA = rep.AttackerPlayerIndex, SeatB = rep.DefenderPlayerIndex,
                Winner = rep.IsTie ? -1 : rep.WinnerPlayerIndex, Start = float.MaxValue, End = float.MaxValue
            };
            _actions.Add(a);
            StartCoroutine(BattleSequence(a));
        }

        /// <summary>If no dice are shown (no HUD), the fight starts by itself after a moment.</summary>
        private IEnumerator BattleSequence(TileAction a)
        {
            float waited = 0f;
            while (!a.Started && waited < 6f) { waited += Time.unscaledDeltaTime; yield return null; }
            if (!a.Started) { a.Started = true; a.Start = BoardAnim.Clock; a.End = BoardAnim.Clock + 1.7f; ApplyAction(a); }
        }

        private void AnimLoot(int seat, HexCoord coord, List<ResourceType> gained, int relics)
        {
            if (!BoardAnim.Enabled || !_engine.Board.TryGetValue(coord, out var tile)) return;
            int kind = tile.EffectiveTerrain == TileTerrainType.Stream ? 2 : tile.EffectiveTerrain == TileTerrainType.Ruin ? 1 : 0;
            if (tile.Overlay == FactionOverlayTileType.Fire || tile.Overlay.ToString().StartsWith("FallenLeaf")) kind = 0;
            StartCoroutine(LootSequence(seat, coord, kind, gained ?? new List<ResourceType>(), relics));
        }

        /// <summary>Starts once any dice on screen have finished.</summary>
        private IEnumerator LootSequence(int seat, HexCoord coord, int kind, List<ResourceType> gained, int relics)
        {
            yield return null;
            float waited = 0f;
            while (HoldRemovals() && waited < 8f) { waited += Time.deltaTime; yield return null; }
            var a = new TileAction
            {
                Tile = coord, SeatA = seat, Start = BoardAnim.Clock, End = BoardAnim.Clock + 1.7f, Started = true,
                Spot = TileTop(coord) + new Vector3(0.80f * K, 0f, -0.30f * K)
            };
            _actions.Add(a);
            ApplyAction(a);
            yield return LootProp(a, kind, gained, relics);
        }

        private void ApplyAction(TileAction a)
        {
            var mine = new List<PieceMotion>(); var theirs = new List<PieceMotion>();
            foreach (var m in UnitMotionsOn(a.Tile))
            {
                int o = OwnerOf(m);
                if (o == a.SeatA) mine.Add(m); else if (a.Battle && o == a.SeatB) theirs.Add(m);
            }
            if (a.Battle)
                foreach (var g in _ghosts)
                    if (g.Key != null && g.Value.tile.Equals(a.Tile))
                    {
                        if (g.Value.owner == a.SeatA) mine.Add(g.Key); else if (g.Value.owner == a.SeatB) theirs.Add(g.Key);
                    }
            if (!a.Battle)
            {
                foreach (var m in mine) m.Work(a.Spot - m.Home, a.End);
                return;
            }
            if (mine.Count == 0 || theirs.Count == 0) return;
            Vector3 ca = Center(mine), cb = Center(theirs);
            float reach = Mathf.Min(0.32f * K, Vector3.Distance(ca, cb) * 0.4f);
            for (int i = 0; i < mine.Count; i++) mine[i].Fight(cb - mine[i].Home, a.Start, a.End, 0.05f * i, reach);
            for (int i = 0; i < theirs.Count; i++) theirs[i].Fight(ca - theirs[i].Home, a.Start, a.End, 0.42f + 0.05f * i, reach);
        }

        private static Vector3 Center(List<PieceMotion> ms)
        {
            var c = Vector3.zero;
            foreach (var m in ms) c += m.Home;
            return c / Mathf.Max(1, ms.Count);
        }

        // ------------------------------------------------------------------ loot props
        private float Wait(TileAction a, float at) => a.Start + at;

        private IEnumerator LootProp(TileAction a, int kind, List<ResourceType> gained, int relics)
        {
            var root = new GameObject(kind == 0 ? "Fx_Tree" : kind == 1 ? "Fx_Chest" : "Fx_Fishing").transform;
            root.SetParent(FxRoot, false);
            root.localPosition = a.Spot;
            float s = K;
            Transform moving = null, lid = null, bobber = null, line = null;
            if (kind == 0)
            {
                moving = new GameObject("Tree").transform; moving.SetParent(root, false);
                Prop(moving, PrimitiveType.Cylinder, new Vector3(0f, 0.16f * s, 0f), new Vector3(0.09f, 0.16f, 0.09f) * s, Vector3.zero, Palette.TableOak);
                Prop(moving, PrimitiveType.Sphere, new Vector3(0f, 0.42f * s, 0f), new Vector3(0.30f, 0.26f, 0.30f) * s, Vector3.zero, Palette.CanopyGreen);
                Prop(moving, PrimitiveType.Sphere, new Vector3(0f, 0.58f * s, 0f), new Vector3(0.20f, 0.18f, 0.20f) * s, Vector3.zero, Palette.CanopyLight);
                Prop(root, PrimitiveType.Cylinder, new Vector3(0f, 0.02f * s, 0f), new Vector3(0.11f, 0.02f, 0.11f) * s, Vector3.zero, Palette.WoodPlank);   // the stump
            }
            else if (kind == 1)
            {
                moving = new GameObject("Chest").transform; moving.SetParent(root, false);
                Prop(moving, PrimitiveType.Cube, new Vector3(0f, 0.08f * s, 0f), new Vector3(0.30f, 0.16f, 0.20f) * s, Vector3.zero, Palette.WoodPlank);
                Prop(moving, PrimitiveType.Cube, new Vector3(0f, 0.08f * s, 0f), new Vector3(0.31f, 0.04f, 0.21f) * s, Vector3.zero, Palette.AuthorityGold);
                lid = new GameObject("LidHinge").transform; lid.SetParent(moving, false);
                lid.localPosition = new Vector3(0f, 0.16f * s, 0.10f * s);
                Prop(lid, PrimitiveType.Cube, new Vector3(0f, 0.035f * s, -0.10f * s), new Vector3(0.31f, 0.07f, 0.21f) * s, Vector3.zero, Palette.TableOak);
                Prop(root, PrimitiveType.Cylinder, new Vector3(0f, 0.01f * s, 0f), new Vector3(0.42f, 0.01f, 0.34f) * s, Vector3.zero, Palette.CharredGround);   // the hole
            }
            else
            {
                Prop(root, PrimitiveType.Cylinder, new Vector3(0f, 0.01f * s, 0f), new Vector3(0.36f, 0.006f, 0.36f) * s, Vector3.zero, Palette.RiverTile, 0.8f);
                bobber = new GameObject("Bobber").transform; bobber.SetParent(root, false);
                Prop(bobber, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.07f, 0.05f, 0.07f) * s, Vector3.zero, Palette.TrapLeafRed);
                Prop(bobber, PrimitiveType.Sphere, new Vector3(0f, 0.025f * s, 0f), new Vector3(0.05f, 0.03f, 0.05f) * s, Vector3.zero, Palette.BoneWhite);
                line = Prop(root, PrimitiveType.Cylinder, Vector3.zero, Vector3.one * 0.01f, Vector3.zero, Palette.ParchmentMap);
            }
            // the looters' middle (for the fishing line and where the prize flies to)
            Vector3 crew = a.Spot + new Vector3(-0.8f * K, 0f, 0.3f * K);
            var looters = UnitMotionsOn(a.Tile).Where(m => OwnerOf(m) == a.SeatA).ToList();
            if (looters.Count > 0) crew = Center(looters);

            // grow in
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / 0.2f) { root.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, t); yield return null; }
            root.localScale = Vector3.one;
            Vector3 away = (a.Spot - crew); away.y = 0f; away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.right;
            float reveal = 1.15f;
            while (BoardAnim.Clock < a.Start + 1.55f)
            {
                float e = BoardAnim.Clock - a.Start;
                if (kind == 0)
                {
                    // shakes on each chop (the Work clip strikes about 0.4 s into each 0.8 s swing), then falls away from the crew
                    float shake = 0f;
                    for (int h = 0; h < 2; h++) { float d = e - (0.4f + 0.8f * h) * 0.65f; if (d > 0f && d < 0.2f) shake = Mathf.Sin(d * 60f) * (1f - d / 0.2f) * 6f; }
                    float fall = Mathf.Clamp01((e - 1.05f) / 0.35f);
                    var axis = Vector3.Cross(Vector3.up, away);
                    moving.localRotation = Quaternion.AngleAxis(fall * fall * 85f + shake, axis);
                }
                else if (kind == 1)
                {
                    moving.localPosition = new Vector3(0f, Mathf.Lerp(-0.18f * s, 0f, Mathf.SmoothStep(0f, 1f, e / 0.9f)), 0f);
                    float open = Mathf.Clamp01((e - 0.95f) / 0.2f);
                    lid.localRotation = Quaternion.Euler(-110f * open, 0f, 0f);
                }
                else
                {
                    float dip = e > 0.7f && e < 1.05f ? Mathf.Sin((e - 0.7f) / 0.35f * Mathf.PI * 3f) * 0.04f * s - 0.03f * s : Mathf.Sin(e * 6f) * 0.008f * s;
                    bobber.localPosition = new Vector3(0f, 0.03f * s + dip, 0f);
                    if (e > reveal) bobber.localPosition += Vector3.up * (e - reveal) * 0.9f * s;
                    Vector3 tip = crew + Vector3.up * 0.75f * K - root.localPosition, end = bobber.localPosition;
                    line.localPosition = (tip + end) * 0.5f;
                    line.localScale = new Vector3(0.012f, Vector3.Distance(tip, end) * 0.5f, 0.012f);
                    line.localRotation = Quaternion.FromToRotation(Vector3.up, tip - end);
                }
                if (e >= reveal && gained != null)
                {
                    StartCoroutine(Prize(a.Spot + Vector3.up * 0.25f * K, crew, gained, relics));
                    gained = null;
                }
                yield return null;
            }
            if (gained != null) StartCoroutine(Prize(a.Spot + Vector3.up * 0.25f * K, crew, gained, relics));
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / 0.3f) { root.localScale = Vector3.one * (1f - t); yield return null; }
            Destroy(root.gameObject);
        }

        private static Color ResourceColor(ResourceType r) =>
            r == ResourceType.Wood ? Palette.WoodPlank : r == ResourceType.Stone ? Palette.RuinStoneLight
            : r == ResourceType.Gold ? Palette.AuthorityGold : Palette.CharredGround;

        /// <summary>What was found pops up from the loot spot, spins, and floats over to the looters.</summary>
        private IEnumerator Prize(Vector3 from, Vector3 crew, List<ResourceType> gained, int relics)
        {
            var items = new List<Transform>();
            int n = gained.Count + relics, idx = 0;
            foreach (var r in gained)
            {
                var t = new GameObject("Fx_" + r).transform; t.SetParent(FxRoot, false);
                if (r == ResourceType.Wood) Prop(t, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.10f, 0.16f, 0.10f) * K, new Vector3(0f, 0f, 90f), ResourceColor(r));
                else if (r == ResourceType.Gold) Prop(t, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.18f, 0.025f, 0.18f) * K, new Vector3(90f, 0f, 0f), ResourceColor(r), 0.8f);
                else Prop(t, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.17f, 0.14f, 0.16f) * K, new Vector3(0f, 30f, 20f), ResourceColor(r));
                items.Add(t); idx++;
            }
            for (int i = 0; i < relics; i++)
            {
                var t = new GameObject("Fx_Relic").transform; t.SetParent(FxRoot, false);
                Prop(t, PrimitiveType.Cube, Vector3.zero, new Vector3(0.20f, 0.28f, 0.02f) * K, Vector3.zero, Palette.ParchmentMap);
                Prop(t, PrimitiveType.Cube, new Vector3(0f, 0f, -0.012f * K), new Vector3(0.14f, 0.20f, 0.005f) * K, Vector3.zero, Palette.AuthorityGold);
                items.Add(t);
            }
            float total = 1.1f;
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / total)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    float u = Mathf.Clamp01(t * 1.25f - i * 0.12f);
                    Vector3 spread = new Vector3((i - (n - 1) * 0.5f) * 0.22f * K, 0f, 0f);
                    Vector3 up = from + spread + Vector3.up * 0.55f * K;
                    Vector3 p = u < 0.45f ? Vector3.Lerp(from + spread, up, Mathf.SmoothStep(0f, 1f, u / 0.45f))
                                          : Vector3.Lerp(up, crew + Vector3.up * 0.9f * K, Mathf.SmoothStep(0f, 1f, (u - 0.45f) / 0.55f));
                    items[i].localPosition = p;
                    items[i].localRotation = Quaternion.Euler(0f, u * 540f, 0f);
                    items[i].localScale = Vector3.one * (u < 0.15f ? u / 0.15f * 1.2f : u > 0.85f ? Mathf.Lerp(1.2f, 0f, (u - 0.85f) / 0.15f) : 1.2f);
                }
                yield return null;
            }
            foreach (var it in items) Destroy(it.gameObject);
        }

        /// <summary>A little dust cloud where a removed unit vanished.</summary>
        private GameObject Puff(Vector3 at, float size)
        {
            GameAudio.Play(GameSfx.Poof);
            var root = new GameObject("Fx_Puff");
            root.transform.SetParent(FxRoot, false);
            root.transform.localPosition = at;
            StartCoroutine(PuffRoutine(root.transform, size));
            return root;
        }

        private IEnumerator PuffRoutine(Transform root, float size)
        {
            var bits = new List<Transform>();
            for (int i = 0; i < 6; i++)
            {
                float ang = i * 60f * Mathf.Deg2Rad;
                bits.Add(Prop(root, PrimitiveType.Sphere, new Vector3(Mathf.Cos(ang), 0.2f, Mathf.Sin(ang)) * 0.1f * K, Vector3.zero, Vector3.zero,
                    i % 2 == 0 ? Palette.BoneWhite : Palette.RuinStoneLight));
            }
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / 0.55f)
            {
                for (int i = 0; i < bits.Count; i++)
                {
                    float ang = i * 60f * Mathf.Deg2Rad;
                    bits[i].localPosition = new Vector3(Mathf.Cos(ang), 0.5f + t, Mathf.Sin(ang)) * (0.1f + 0.25f * t) * K;
                    bits[i].localScale = Vector3.one * Mathf.Sin(t * Mathf.PI) * 0.11f * K * Mathf.Clamp(size, 0.6f, 1.3f);
                }
                yield return null;
            }
            Destroy(root.gameObject);
        }
    }
}
