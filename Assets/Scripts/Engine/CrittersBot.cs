using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Multiplayer;

namespace CrittersOfCalamity.Engine
{
    /// <summary>How well a computer player plays.</summary>
    public enum BotLevel { Easy = 0, Medium = 1, VeryDifficult = 2 }

    /// <summary>
    /// A computer player (since 0.9.3). It plays one seat through the same GameCommands a person sends, so it follows every
    /// rule the engine checks. Every move it considers is first tried on a copy of the game (EngineCloner), so it never sends
    /// one the game refuses.
    ///  - Easy: plays loosely. Random moves, few abilities, only lopsided fights, and it sometimes ends a phase early.
    ///  - Medium: greedy. Abilities, fights it looks likely to win, recruiting, and moves toward enemies and ruins.
    ///  - Very difficult: looks ahead. It plays each candidate on a copy (with a fresh random future, so it can't see dice or
    ///    the deck order), scores the position for its seat, and plays the best one, or ends the phase when nothing beats
    ///    standing pat. Its choices are scored the same way.
    /// Thinking is spread over frames: Think() works for a time budget and returns false until it has decided.
    /// </summary>
    public class CrittersBot
    {
        public readonly int Seat;
        public readonly BotLevel Level;
        /// <summary>A faction it never picks (the person's choice, so it is still free on their pick).</summary>
        public FactionId? AvoidFaction;
        readonly Random R;

        public static string LevelName(BotLevel l) => l == BotLevel.Easy ? "Easy" : l == BotLevel.Medium ? "Medium" : "Very difficult";

        public CrittersBot(int seat, BotLevel level, int seed)
        {
            Seat = seat;
            Level = level;
            R = new Random(seed);
        }

        /// <summary>The seat the game is waiting on right now (-1 when nobody: an animation, the game is over).</summary>
        public static int WaitingSeat(CrittersGameEngine e)
        {
            if (e == null || e.Players.Count == 0 || e.WinnerPlayerIndex >= 0 || e.CurrentPhase == TurnPhase.GameOver) return -1;
            var pb = e.PendingBattle;
            if (pb != null) return pb.CurrentDecision != null ? pb.CurrentDecision.PlayerIndex : -1;
            if (e.PendingChoice != null) return e.PendingChoice.PlayerIndex;
            if (e.IsPreGame)
            {
                if (e.IsBanVoting) return e.SeatsToBanVote.Count > 0 ? e.SeatsToBanVote[0] : -1;
                if (e.CurrentFactionPicker >= 0) return e.CurrentFactionPicker;
                if (e.CurrentSetupPlayer >= 0) return e.CurrentSetupPlayer;
                if (e.PreGameSeatsToRoll.Count > 0) return e.PreGameSeatsToRoll[0];
                return -1;
            }
            return e.CurrentTurnPlayerIndex;
        }

        // ------------------------------------------------------------------ thinking
        List<GameCommand> _cands = new List<GameCommand>();
        int _next;
        bool _scoreThem;
        GameCommand? _chosen;
        double _bestV;
        GameCommand _fallback;
        string _planKey;
        int _capKey = int.MinValue, _capCount;

        /// <summary>How many moves it has tried on copies (for tests).</summary>
        public int Tried;

        static string StateKey(CrittersGameEngine e) =>
            $"{e.LogTotal}|{e.TurnNumber}|{e.CurrentPhase}|{e.CurrentTurnPlayerIndex}|{e.MainPhaseActionsRemaining}|" +
            $"{e.PendingChoice?.GetHashCode() ?? 0}|{e.PendingBattle?.CurrentDecision?.GetHashCode() ?? 0}";

        /// <summary>
        /// Works out this seat's next command for up to budgetMs. Returns true with the command once decided (call again for
        /// the next one); false while it is still thinking.
        /// </summary>
        public bool Think(CrittersGameEngine e, double budgetMs, out GameCommand cmd)
        {
            cmd = default(GameCommand);
            string key = StateKey(e);
            if (key != _planKey) { Plan(e); _planKey = key; }
            var sw = Stopwatch.StartNew();
            while (_next < _cands.Count)
            {
                if (_next > 0 && sw.Elapsed.TotalMilliseconds > budgetMs) return false;
                var c = _cands[_next++];
                c.Seat = Seat;
                var x = Copy(e);
                Tried++;
                if (!GameCommandExecutor.IsAllowed(x, c, out _) || !GameCommandExecutor.Apply(x, c)) continue;
                if (!_scoreThem) { Done(e, c, out cmd); return true; }
                Settle(x);
                double v = Value(x, Seat) + R.NextDouble() * 0.01;
                if (v > _bestV) { _bestV = v; _chosen = c; }
            }
            Done(e, _chosen ?? _fallback, out cmd);
            return true;
        }

        void Done(CrittersGameEngine e, GameCommand c, out GameCommand cmd)
        {
            cmd = c;
            cmd.Seat = Seat;
            _planKey = null;
            int capKey = e.TurnNumber * 32 + (int)e.CurrentPhase;
            if (capKey != _capKey) { _capKey = capKey; _capCount = 0; }
            _capCount++;
        }

        /// <summary>A copy to try a move on, with a fresh random future (so trying a battle doesn't reveal its dice).</summary>
        CrittersGameEngine Copy(CrittersGameEngine e)
        {
            var x = EngineCloner.Copy(e);
            x.ReseedForLookahead(R.Next());
            return x;
        }

        /// <summary>Plays out what a move set off (battles, choices) quickly, both sides, so the position can be scored.</summary>
        void Settle(CrittersGameEngine x)
        {
            for (int i = 0; i < 40 && x.WinnerPlayerIndex < 0; i++)
            {
                var pb = x.PendingBattle;
                if (pb != null && pb.CurrentDecision != null)
                {
                    var d = pb.CurrentDecision;
                    int a = d.Codes.Count > 0 ? x.SuggestLaneAnswer(d) : d.Options.Count > 0 ? 2 : 1;
                    if (!Apply(x, d.PlayerIndex, GameCommand.Make(GameCommandType.BattleDecision, a)))
                        Apply(x, d.PlayerIndex, GameCommand.Make(GameCommandType.BattleDecision, 0));
                    continue;
                }
                var ch = x.PendingChoice;
                if (ch == null) return;
                bool ok = false;
                for (int o = 0; o < ch.Options.Count && !ok; o++)
                    if (o >= ch.OptionEnabled.Count || ch.OptionEnabled[o]) ok = Apply(x, ch.PlayerIndex, GameCommand.Choice(o, default(HexCoord)));
                if (!ok && ch.Tiles.Count > 0) ok = Apply(x, ch.PlayerIndex, GameCommand.Choice(CrittersGameEngine.ChooseTile, ch.Tiles[0]));
                if (!ok && ch.CanSkip) ok = Apply(x, ch.PlayerIndex, GameCommand.Choice(CrittersGameEngine.ChooseSkip, default(HexCoord)));
                if (!ok) return;
            }
        }

        static bool Apply(CrittersGameEngine x, int seat, GameCommand c) { c.Seat = seat; return GameCommandExecutor.Apply(x, c); }

        // ------------------------------------------------------------------ what to consider
        void Plan(CrittersGameEngine e)
        {
            _cands = new List<GameCommand>();
            _next = 0;
            _scoreThem = false;
            _chosen = null;
            _bestV = double.MinValue;
            _fallback = e.AaoCanEndGo ? GameCommand.Make(GameCommandType.AaoEndGo) : GameCommand.Make(GameCommandType.AdvancePhase);
            var p = e.Players[Seat];

            // a battle decision
            var pb = e.PendingBattle;
            if (pb != null)
            {
                var d = pb.CurrentDecision;
                if (d == null || d.PlayerIndex != Seat) return;
                _fallback = GameCommand.Make(GameCommandType.BattleDecision, 0);
                if (d.Codes.Count > 0 && Level == BotLevel.VeryDifficult)
                {
                    // look ahead: each option, then the rest of the battle played sensibly by both sides
                    _cands = Enumerable.Range(0, d.Options.Count).OrderBy(_ => R.Next()).Take(18).Select(i => GameCommand.Make(GameCommandType.BattleDecision, 2 + i)).ToList();
                    int sug = e.SuggestLaneAnswer(d);
                    if (!_cands.Any(c => c.A == sug)) _cands.Add(GameCommand.Make(GameCommandType.BattleDecision, sug));
                    _scoreThem = true;
                    return;
                }
                if (d.Codes.Count > 0)
                {
                    bool sloppy = (Level == BotLevel.Easy && R.NextDouble() < 0.5) || (Level == BotLevel.Medium && R.NextDouble() < 0.12);
                    int a = sloppy ? 2 + R.Next(d.Options.Count) : e.SuggestLaneAnswer(d);
                    _cands.Add(GameCommand.Make(GameCommandType.BattleDecision, a));
                    _cands.Add(GameCommand.Make(GameCommandType.BattleDecision, e.SuggestLaneAnswer(d)));
                    return;
                }
                if (d.Options.Count > 0)
                {
                    var opts = Enumerable.Range(0, d.Options.Count).Select(i => GameCommand.Make(GameCommandType.BattleDecision, 2 + i)).ToList();
                    if (Level == BotLevel.VeryDifficult) { _cands = opts; _scoreThem = true; }
                    else _cands = opts.OrderBy(_ => R.Next()).ToList();
                    return;
                }
                bool use = Level == BotLevel.VeryDifficult || (Level == BotLevel.Medium ? R.NextDouble() < 0.8 : R.NextDouble() < 0.5);
                _cands.Add(GameCommand.Make(GameCommandType.BattleDecision, use ? 1 : 0));
                if (Level == BotLevel.VeryDifficult) { _cands.Add(GameCommand.Make(GameCommandType.BattleDecision, 0)); _scoreThem = true; }
                return;
            }

            // a choice
            var ch = e.PendingChoice;
            if (ch != null)
            {
                if (ch.PlayerIndex != Seat) return;
                var opts = new List<GameCommand>();
                for (int i = 0; i < ch.Options.Count; i++)
                    if (i >= ch.OptionEnabled.Count || ch.OptionEnabled[i]) opts.Add(GameCommand.Choice(i, default(HexCoord)));
                foreach (var t in ch.Tiles.OrderBy(_ => R.Next()).Take(14)) opts.Add(GameCommand.Choice(CrittersGameEngine.ChooseTile, t));
                var skip = GameCommand.Choice(CrittersGameEngine.ChooseSkip, default(HexCoord));
                _fallback = ch.CanSkip ? skip : opts.Count > 0 ? opts[0] : skip;
                if (ch.Kind == "aao_loot" || ch.Kind == "aao_recruit" || ch.Kind == "aao_council")
                {
                    _cands = new List<GameCommand> { AaoPopup(e, ch) };
                    _fallback = ch.CanSkip ? skip : GameCommand.Choice(0, default(HexCoord));
                    return;
                }
                if (Level != BotLevel.VeryDifficult && ch.Kind != null && ch.Kind.StartsWith("aao_") && AaoChoice(e, ch, out var pick))
                {
                    _cands = new List<GameCommand> { pick };
                    _cands.AddRange(opts);
                    return;
                }
                if (Level == BotLevel.VeryDifficult && opts.Count + (ch.CanSkip ? 1 : 0) > 1)
                {
                    _cands = opts;
                    if (ch.CanSkip) _cands.Add(skip);
                    _scoreThem = true;
                    return;
                }
                _cands = opts.OrderBy(_ => R.Next()).ToList();
                if (ch.CanSkip)
                {
                    if (Level == BotLevel.Easy && R.NextDouble() < 0.25) _cands.Insert(0, skip);
                    else _cands.Add(skip);
                }
                return;
            }

            // getting the game ready
            if (e.IsPreGame)
            {
                if (e.IsBanVoting)
                {
                    foreach (var f in e.BanCandidates.OrderBy(_ => R.Next())) _cands.Add(GameCommand.BanVote(f));
                    return;
                }
                if (e.CurrentFactionPicker == Seat)
                {
                    foreach (var f in RulebookDatabase.GetAllFactions().Select(x => x.Id).OrderBy(_ => R.Next()))
                        if (f != AvoidFaction && e.CanPickFaction(Seat, f)) _cands.Add(GameCommand.PickFaction(f));
                    if (AvoidFaction.HasValue) _cands.Add(GameCommand.PickFaction(AvoidFaction.Value));   // only if nothing else is left
                    return;
                }
                if (e.CurrentSetupPlayer == Seat)
                {
                    var legal = e.LegalSetupTiles();
                    if (Level == BotLevel.Easy) { _cands = legal.OrderBy(_ => R.Next()).Select(GameCommand.SetupPlace).ToList(); return; }
                    // room to grow: away from everyone else's pieces
                    var theirs = e.Board.Values.Where(t => t.Units.Any(u => u.OwnerPlayerIndex != Seat) || (t.Building != null && t.Building.OwnerPlayerIndex != Seat)).Select(t => t.Coord).ToList();
                    var ordered = legal.OrderByDescending(c => theirs.Count == 0 ? 0 : theirs.Min(x => HexCoord.Distance(x, c)) + R.NextDouble()).ToList();
                    if (Level == BotLevel.VeryDifficult) { _cands = ordered.Take(10).Select(GameCommand.SetupPlace).ToList(); _scoreThem = true; }
                    else _cands = ordered.Select(GameCommand.SetupPlace).ToList();
                    return;
                }
                if (e.PreGameSeatsToRoll.Contains(Seat)) _cands.Add(GameCommand.RollDice());
                return;
            }

            // its turn (or its go, in All At Once)
            if (e.CurrentTurnPlayerIndex != Seat) return;
            int capKey = e.TurnNumber * 32 + (int)e.CurrentPhase;
            int cap = Level == BotLevel.VeryDifficult ? 25 : 40;
            if (capKey == _capKey && _capCount >= cap) return;   // an action that repeats forever: move on
            if (Level == BotLevel.VeryDifficult)
            {
                _cands = HardCandidates(e, p);
                _scoreThem = true;
                // only a move that beats standing pat (tested: accepting slightly worse moves to avoid passing plays worse)
                _bestV = Value(e, Seat) + 0.05;
                return;
            }
            _cands = GreedyCandidates(e, p, Level == BotLevel.Easy);
        }

        // ------------------------------------------------------------------ Easy and Medium
        static int Strength(CrittersGameEngine e, IEnumerable<UnitInstance> us, bool attack) =>
            us.Sum(u => (attack ? e.DisplayAttack(u) : e.DisplayDefense(u)) + u.CurrentHP);

        readonly Dictionary<string, bool> _wants = new Dictionary<string, bool>();
        bool Wants(int turn, string id, double chance)
        {
            string k = turn + ":" + id;
            if (!_wants.TryGetValue(k, out bool w)) { if (_wants.Count > 5000) _wants.Clear(); w = R.NextDouble() < chance; _wants[k] = w; }
            return w;
        }

        List<GameCommand> GreedyCandidates(CrittersGameEngine e, PlayerState p, bool easy)
        {
            var list = new List<GameCommand>();
            var phase = e.CurrentPhase;
            int seat = Seat;
            var mine = e.Board.Values.Where(t => t.Units.Any(u => u.OwnerPlayerIndex == seat)).ToList();

            // Easy sometimes just moves on
            if (easy && phase == TurnPhase.MainPhase && R.NextDouble() < 0.15) return list;

            foreach (var ab in e.GetFactionAbilities(p).Where(a => a.Available && (a.Phase == phase || a.Phase2 == phase)).OrderBy(_ => R.Next()))
            {
                double chance = easy ? 0.35 : ab.IsGeneral ? (ab.Id == "shrewd_deal" ? 0.15 : 0.6) : 1.0;
                if (!Wants(e.TurnNumber, ab.Id, chance)) continue;
                if (ab.Target == AbilityTarget.None) { list.Add(GameCommand.Ability(ab.Id, default(HexCoord), default(HexCoord))); continue; }
                var t1s = e.AbilityTargets(p, ab.Id, null).OrderBy(_ => R.Next()).Take(6).ToList();
                foreach (var t1 in t1s)
                {
                    if (ab.Target == AbilityTarget.Tile) list.Add(GameCommand.Ability(ab.Id, t1, default(HexCoord)));
                    else foreach (var t2 in e.AbilityTargets(p, ab.Id, t1).OrderBy(_ => R.Next()).Take(3)) list.Add(GameCommand.Ability(ab.Id, t1, t2));
                }
            }

            if (phase == TurnPhase.ExcavationPhase && e.AaoCanRecruit && (!easy || R.NextDouble() < 0.6))
                list.Insert(0, GameCommand.Make(GameCommandType.Recruit));   // All At Once: Recruit is in the Preparation phase
            if (phase == TurnPhase.ExcavationPhase)
            {
                var exc = new List<GameCommand>();
                for (int i = 0; i < p.RelicHand.Count; i++) exc.Add(GameCommand.Make(GameCommandType.Assemble, i));
                foreach (var t in e.LegalBuildingTiles(p).OrderBy(_ => R.Next()).Take(6)) exc.Add(GameCommand.CraftBuilding(t));
                foreach (var eq in p.Faction.Equipment) exc.Add(GameCommand.Make(GameCommandType.CraftEquipment, s: eq.Id));
                for (int i = 0; i < e.TradedGoodsStall.Count; i++) if (R.NextDouble() < 0.5) exc.Add(GameCommand.Make(GameCommandType.BuyTradedGood, i));
                for (int i = 0; i < e.ExcavationArea.Count; i++) exc.Add(GameCommand.Make(GameCommandType.Unearth, i));
                if (easy) exc = exc.Where(_ => R.NextDouble() < 0.5).ToList();
                list.AddRange(exc);
            }
            if (phase == TurnPhase.MainPhase || phase == TurnPhase.ExcavationPhase)
                foreach (var r in p.TableRelics.ToList())
                    for (int tp = 0; tp < e.Players.Count; tp++) list.Add(GameCommand.Make(GameCommandType.UseTableRelic, tp, 0, s: r.Id));

            if (phase == TurnPhase.MainPhase && e.AllAtOnce)
            {
                // All At Once Strategy: only moves. Moving onto enemy units starts a standoff in the Battle phase, so Medium only
                // walks in where it looks strong enough, and otherwise heads for ruins and open ground near the enemy.
                if (e.MainPhaseActionsRemaining <= 0 && e.FreeMoveActions <= 0) return list;
                var targets = e.Board.Values.Where(t => t.Units.Any(u => u.OwnerPlayerIndex != seat && !u.IsGuest) || t.BaseTerrain == TileTerrainType.Ruin ||
                                                        (t.Building != null && t.Building.OwnerPlayerIndex != seat)).Select(t => t.Coord).ToList();
                foreach (var t in mine.OrderBy(_ => R.Next()).Take(6))
                {
                    var dests = e.LegalMoveDestinations(t.Coord);
                    if (dests.Count == 0) continue;
                    var ours = t.Units.Where(u => u.OwnerPlayerIndex == seat && !u.IsGuest).ToList();
                    if (!easy)
                        dests = dests.Where(d =>
                        {
                            var foes = e.Board[d].Units.Where(u => u.OwnerPlayerIndex != seat && !u.IsGuest).ToList();
                            return foes.Count == 0 || Strength(e, ours, true) >= Strength(e, foes, false) * 0.9;
                        }).ToList();
                    if (dests.Count == 0) continue;
                    int here = targets.Count > 0 ? targets.Min(x => HexCoord.Distance(x, t.Coord)) : 0;
                    var good = dests.Where(d => targets.Count > 0 && targets.Min(x => HexCoord.Distance(x, d)) < here).ToList();
                    var go = (!easy && good.Count > 0 && R.NextDouble() < 0.8) ? good[R.Next(good.Count)] : dests[R.Next(dests.Count)];
                    list.Add(GameCommand.Move(t.Coord, go));
                }
                return list;
            }
            if (phase == TurnPhase.MainPhase && (e.MainPhaseActionsRemaining > 0 || e.ExtraBattleActions > 0 || e.FreeMoveActions > 0))
            {
                // battles it looks likely to win (Easy only takes lopsided ones)
                foreach (var t in mine.OrderBy(_ => R.Next()))
                {
                    var ours = t.Units.Where(u => u.OwnerPlayerIndex == seat).ToList();
                    var theirs = t.Units.Where(u => u.OwnerPlayerIndex != seat && !u.IsGuest).ToList();
                    if (theirs.Count == 0) continue;
                    double need = easy ? 1.4 : 0.8;
                    if (Strength(e, ours, true) >= Strength(e, theirs, false) * need || (!easy && R.NextDouble() < 0.15)) list.Add(GameCommand.Battle(t.Coord));
                }
                var recruit = GameCommand.Make(GameCommandType.Recruit);
                var loots = mine.OrderBy(_ => R.Next()).Select(t => GameCommand.Loot(t.Coord)).ToList();
                if (R.NextDouble() < 0.5) { list.Add(recruit); list.AddRange(loots); }
                else { list.AddRange(loots); list.Add(recruit); }
                // moves: toward enemies and ruins (Easy wanders)
                var targets = e.Board.Values.Where(t => t.Units.Any(u => u.OwnerPlayerIndex != seat && !u.IsGuest) || t.BaseTerrain == TileTerrainType.Ruin).Select(t => t.Coord).ToList();
                foreach (var t in mine.OrderBy(_ => R.Next()).Take(6))
                {
                    var dests = e.LegalMoveDestinations(t.Coord);
                    if (dests.Count == 0) continue;
                    int here = targets.Count > 0 ? targets.Min(x => HexCoord.Distance(x, t.Coord)) : 0;
                    var good = dests.Where(d => targets.Count > 0 && targets.Min(x => HexCoord.Distance(x, d)) < here).ToList();
                    var pick = (!easy && good.Count > 0 && R.NextDouble() < 0.8) ? good[R.Next(good.Count)] : dests[R.Next(dests.Count)];
                    list.Add(GameCommand.Move(t.Coord, pick));
                }
            }
            return list;
        }

        // ------------------------------------------------------------------ All At Once battle-phase choices (Easy and Medium)
        /// <summary>Strength of a seat's units on a tile.</summary>
        static double SideStrength(CrittersGameEngine e, HexTileState t, int seat, bool attack) =>
            Strength(e, t.Units.Where(u => u.OwnerPlayerIndex == seat && !u.IsGuest), attack);

        /// <summary>Rapidfire's popups (loot, recruit, war table): the next setting to change, or the confirm button once it is all set.</summary>
        GameCommand AaoPopup(CrittersGameEngine e, PendingChoiceState ch)
        {
            var done = GameCommand.Choice(0, default(HexCoord));
            var skip = GameCommand.Choice(CrittersGameEngine.ChooseSkip, default(HexCoord));
            var p = e.Players[Seat];
            switch (ch.Kind)
            {
                case "aao_loot":   // the best tiles are already ticked
                    return ch.OptionEnabled.Count > 0 && ch.OptionEnabled[0] ? done : skip;
                case "aao_recruit":
                {
                    // a mix: the strongest basic unit where it can, the first one otherwise (Easy keeps what is set)
                    if (Level != BotLevel.Easy && ch.UnitIds.Count > 1)
                    {
                        var defs = ch.UnitIds.Select(id => p.Faction.Units.First(u => u.Id == id)).ToList();
                        int best = Enumerable.Range(0, defs.Count).OrderByDescending(i => defs[i].BaseAttack + defs[i].BaseDefense + defs[i].BaseMaxHP).First();
                        foreach (var t in ch.Tiles)
                        {
                            var cur = e.AaoRecruitPickAt(t);
                            if (cur != null && cur != ch.UnitIds[best] && e.UnitSupplyLeft(p, ch.UnitIds[best]) > 0 && Wants(e.TurnNumber, "rec" + t, 0.6))
                                return GameCommand.Choice(100 + best, t);
                        }
                    }
                    return done;
                }
                case "aao_council":
                {
                    for (int i = 0; i < ch.UnitIds.Count; i++)
                    {
                        var q = ch.UnitIds[i].Split(',');
                        var at = new HexCoord(int.Parse(q[0]), int.Parse(q[1]));
                        int foe = int.Parse(q[2]);
                        bool want = WantBattle(e, at, foe);
                        if (want != e.AaoStanceBattle(Seat, at, foe)) return GameCommand.Choice(100 + i, default(HexCoord));
                    }
                    return done;
                }
            }
            return done;
        }

        /// <summary>Whether to choose Battle against an enemy on a tile (decided once a round, so the toggles settle).</summary>
        bool WantBattle(CrittersGameEngine e, HexCoord at, int foe)
        {
            var t = e.Board[at];
            double mine = SideStrength(e, t, Seat, true), theirs = Math.Max(1, SideStrength(e, t, foe, false));
            double ratio = mine / theirs;
            bool theirBuilding = t.Building != null && t.Building.OwnerPlayerIndex == foe;
            bool noUnits = !t.Units.Any(u => u.OwnerPlayerIndex == foe && !u.IsGuest);
            if (noUnits) return true;   // an unguarded building or token: take it
            if (theirBuilding) ratio += 0.2;
            int leader = e.Players.OrderByDescending(x => x.Authority).First().PlayerIndex;
            string k = "war" + at + ":" + foe;
            switch (Level)
            {
                case BotLevel.Easy: return ratio >= 1.3 || Wants(e.TurnNumber, k, 0.2);
                case BotLevel.Medium: return ratio >= 1.0 || (ratio >= 0.8 && Wants(e.TurnNumber, k, 0.3));
                default: return ratio >= (foe == leader && foe != Seat ? 0.8 : 0.95);
            }
        }

        bool AaoChoice(CrittersGameEngine e, PendingChoiceState ch, out GameCommand pick)
        {
            pick = default(GameCommand);
            bool easy = Level == BotLevel.Easy;
            if (!e.Board.TryGetValue(ch.Coord, out var t) && ch.Kind != "aao_tide") return false;
            switch (ch.Kind)
            {
                case "aao_tide":
                    if (ch.Tiles.Count == 0) return false;
                    pick = GameCommand.Choice(CrittersGameEngine.ChooseTile, ch.Tiles[R.Next(ch.Tiles.Count)]);
                    return true;
                case "aao_withdraw":
                {
                    double mine = SideStrength(e, t, Seat, false), theirs = SideStrength(e, t, ch.Number, true);
                    bool go = easy ? R.NextDouble() < 0.3 : mine < theirs * 0.75 && !(t.Building != null && t.Building.OwnerPlayerIndex == Seat);
                    pick = GameCommand.Choice(go ? 1 : 0, default(HexCoord));
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ Very difficult
        List<GameCommand> HardCandidates(CrittersGameEngine e, PlayerState p)
        {
            int seat = Seat;
            var phase = e.CurrentPhase;
            var c = new List<GameCommand>();
            var mine = e.Board.Values.Where(t => t.Units.Any(u => u.OwnerPlayerIndex == seat && !u.IsGuest)).ToList();

            foreach (var ab in e.GetFactionAbilities(p).Where(a => a.Available && (a.Phase == phase || a.Phase2 == phase)))
            {
                if (ab.Target == AbilityTarget.None)
                {
                    var ch = e.AbilityChoices(p, ab.Id, default(HexCoord), default(HexCoord));
                    if (ch.Count > 1) for (int o = 0; o < Math.Min(ch.Count, 5); o++) c.Add(GameCommand.Ability(ab.Id, default(HexCoord), default(HexCoord), o));
                    else c.Add(GameCommand.Ability(ab.Id, default(HexCoord), default(HexCoord)));
                    continue;
                }
                var t1s = e.AbilityTargets(p, ab.Id, null).OrderBy(_ => R.Next()).Take(ab.Target == AbilityTarget.TwoTiles ? 4 : 6).ToList();
                foreach (var t1 in t1s)
                {
                    if (ab.Target == AbilityTarget.Tile)
                    {
                        var ch = e.AbilityChoices(p, ab.Id, t1, default(HexCoord));
                        if (ch.Count > 1) for (int o = 0; o < Math.Min(ch.Count, 3); o++) c.Add(GameCommand.Ability(ab.Id, t1, default(HexCoord), o));
                        else c.Add(GameCommand.Ability(ab.Id, t1, default(HexCoord)));
                    }
                    else foreach (var t2 in e.AbilityTargets(p, ab.Id, t1).OrderBy(_ => R.Next()).Take(3)) c.Add(GameCommand.Ability(ab.Id, t1, t2));
                }
            }
            if (phase == TurnPhase.ExcavationPhase && e.AaoCanRecruit) c.Add(GameCommand.Make(GameCommandType.Recruit));
            if (phase == TurnPhase.ExcavationPhase)
            {
                for (int i = 0; i < p.RelicHand.Count; i++) c.Add(GameCommand.Make(GameCommandType.Assemble, i));
                foreach (var t in e.LegalBuildingTiles(p).OrderBy(_ => R.Next()).Take(4)) c.Add(GameCommand.CraftBuilding(t));
                foreach (var eq in p.Faction.Equipment) c.Add(GameCommand.Make(GameCommandType.CraftEquipment, s: eq.Id));
                for (int i = 0; i < e.TradedGoodsStall.Count; i++) c.Add(GameCommand.Make(GameCommandType.BuyTradedGood, i));
                for (int i = 0; i < e.ExcavationArea.Count; i++) c.Add(GameCommand.Make(GameCommandType.Unearth, i));
            }
            if (phase == TurnPhase.MainPhase || phase == TurnPhase.ExcavationPhase)
                foreach (var r in p.TableRelics.ToList())
                    for (int tp = 0; tp < e.Players.Count; tp++) c.Add(GameCommand.Make(GameCommandType.UseTableRelic, tp, 0, s: r.Id));
            if (phase == TurnPhase.MainPhase && (e.MainPhaseActionsRemaining > 0 || e.ExtraBattleActions > 0 || e.FreeMoveActions > 0))
            {
                if (!e.AllAtOnce)
                {
                    foreach (var t in mine)
                        if (t.Units.Any(u => u.OwnerPlayerIndex != seat && !u.IsGuest) || (t.Building != null && t.Building.OwnerPlayerIndex != seat) || t.Tokens.Any(k => k.OwnerPlayerIndex != seat))
                            c.Add(GameCommand.Battle(t.Coord));
                    foreach (var t in mine) c.Add(GameCommand.Loot(t.Coord));
                    c.Add(GameCommand.Make(GameCommandType.Recruit));
                }
                var targets = e.Board.Values.Where(t => t.Units.Any(u => u.OwnerPlayerIndex != seat && !u.IsGuest) || t.BaseTerrain == TileTerrainType.Ruin ||
                                                        (t.Building != null && t.Building.OwnerPlayerIndex != seat)).Select(t => t.Coord).ToList();
                foreach (var t in mine.OrderBy(_ => R.Next()).Take(5))
                {
                    var dests = e.LegalMoveDestinations(t.Coord);
                    if (dests.Count == 0) continue;
                    var ordered = targets.Count == 0 ? dests.OrderBy(_ => R.Next()) : dests.OrderBy(d => targets.Min(x => HexCoord.Distance(x, d)) + R.NextDouble());
                    foreach (var d in ordered.Take(2)) c.Add(GameCommand.Move(t.Coord, d));
                    if (dests.Count > 2) c.Add(GameCommand.Move(t.Coord, dests[R.Next(dests.Count)]));
                }
            }
            if (c.Count > 30) c = c.Take(12).Concat(c.Skip(12).OrderBy(_ => R.Next()).Take(18)).ToList();   // keep the lookahead affordable
            return c;
        }

        /// <summary>How good the position is for a seat: Authority above all (and the leader's), then what turns into Authority later.</summary>
        public static double Value(CrittersGameEngine e, int me)
        {
            if (e.WinnerPlayerIndex == me) return 100000;
            if (e.WinnerPlayerIndex >= 0) return -100000;
            double mine = Material(e, me), best = 0, sum = 0;
            int maxA = 0;
            foreach (var p in e.Players)
                if (p.PlayerIndex != me)
                {
                    double m = Material(e, p.PlayerIndex);
                    sum += m; best = Math.Max(best, m); maxA = Math.Max(maxA, p.Authority);
                }
            var pm = e.Players[me];
            double score = 12 * pm.Authority + (pm.Authority >= 24 ? 6 * (pm.Authority - 23) : 0);
            score -= 4 * maxA + (maxA >= 24 ? 8 * (maxA - 23) : 0);
            score += mine - 0.15 * sum - 0.15 * best;
            return score;
        }

        static double Material(CrittersGameEngine e, int seat)
        {
            var p = e.Players[seat];
            if (p.Faction == null) return 0;
            var fac = p.Faction.Id;
            double m = 0;
            var targets = new List<HexCoord>();
            foreach (var t in e.Board.Values)
            {
                if (t.Building != null && t.Building.OwnerPlayerIndex == seat) m += 3 + 0.8 * (t.Building.Tier - 1);
                foreach (var k in t.Tokens) if (k.OwnerPlayerIndex == seat) m += 1.5;
                if (t.OverlayOwnerPlayerIndex == seat && t.Overlay != FactionOverlayTileType.None) m += 1.0;
                foreach (var u in t.Units)
                    if (u.OwnerPlayerIndex == seat && !u.IsGuest) m += (u.Definition.IsSpecialUnit ? 2.5 : 1.3) + 0.5 * u.CurrentHP;
                if (t.BaseTerrain == TileTerrainType.Ruin || t.Units.Any(u => u.OwnerPlayerIndex != seat && !u.IsGuest)) targets.Add(t.Coord);
                if (t.Units.Any(u => u.Definition.Id == "capybara_trader" && u.OwnerPlayerIndex != seat)) targets.Add(t.Coord);
                if (fac == FactionId.TroubleMakingTanukis && t.Tokens.Any(k => k.Type == TokenType.Coin)) targets.Add(t.Coord);
            }
            m += FactionTerms(e, p, fac);
            // units near something to do (enemies, ruins) are worth a little more than idle ones
            if (targets.Count > 0)
                foreach (var t in e.Board.Values)
                    foreach (var u in t.Units)
                        if (u.OwnerPlayerIndex == seat && !u.IsGuest) { int d = targets.Min(x => HexCoord.Distance(x, t.Coord)); m -= 0.12 * Math.Min(d, 6); }
            m += 0.55 * p.SpendableCount + 0.6 * p.RelicHand.Count + 1.2 * p.TableRelics.Count;
            m += 1.6 * p.PlatypusFaith + 4 * p.PlatyPopeLevel + 1.5 * p.CrusadeTurnsRemaining;
            m += 2.2 * p.QueenFeeding + 3 * (p.QueenStage - 1) + 0.25 * p.QueenVoracity + 1.5 * p.QueenMutations.Count;
            m += 1.5 * p.Gizzard.Count + 0.8 * p.ForagingBag + 0.7 * p.Potions.Count;
            m += 0.8 * p.NecromouserCauldronDeadCount + 1.0 * p.GoatPurged + 2 * p.DemonsEverSummoned.Count;
            m += 0.9 * (p.CurlyTailThirstForGlory + p.CurlyTailHunger + p.CurlyTailMomentum);
            m += 1.2 * (p.KaiserCreditsTier1 + p.KaiserCreditsTier2) + 0.3 * (p.KaiserProgressTier1 + p.KaiserProgressTier2);
            m += 0.4 * p.Grimoire.Count;
            m += 1.8 * p.PurchasedTradedGoods.Count;
            return m;
        }

        static double FactionTerms(CrittersGameEngine e, PlayerState p, FactionId fac)
        {
            double m = 0;
            int me = p.PlayerIndex;
            switch (fac)
            {
                case FactionId.ToadstoolApothecaries:
                    m += 0.9 * (e.RelicDeck.Count(c => c.Id == "rotten_relic") + e.ResourceDeck.Count(r => r == ResourceType.Rotten));
                    m += 0.4 * p.ForagingBag + 1.8 * p.Potions.Count;
                    break;
                case FactionId.TroubleMakingTanukis:
                {
                    var shrines = e.Board.Values.Where(t => t.Building != null && t.Building.OwnerPlayerIndex == me && t.Building.Type == BuildingType.Shrine).Select(t => t.Coord).ToList();
                    if (shrines.Count > 0)
                        foreach (var t in e.Board.Values)
                            if (t.Tokens.Any(k => k.Type == TokenType.Coin)) m -= 0.3 * Math.Min(6, shrines.Min(x => HexCoord.Distance(x, t.Coord)));
                    break;
                }
                case FactionId.Cockatrice:
                {
                    var bird = e.Board.Values.FirstOrDefault(t => t.Units.Any(u => u.OwnerPlayerIndex == me && u.Definition.Id == "cockatrice"));
                    if (bird != null && e.Shinies.Count > 0) m -= 1.0 * Math.Min(8, e.Shinies.Min(x => HexCoord.Distance(x.At, bird.Coord)));
                    break;
                }
                case FactionId.CapybaraCaravan:
                {
                    var tr = e.Board.Values.FirstOrDefault(t => t.Units.Any(u => u.OwnerPlayerIndex == me && u.Definition.Id == "capybara_trader"));
                    if (tr != null) m += 0.4 * tr.Units.Select(u => u.OwnerPlayerIndex).Where(o => o != me).Distinct().Count();
                    break;
                }
            }
            return m;
        }
    }
}
