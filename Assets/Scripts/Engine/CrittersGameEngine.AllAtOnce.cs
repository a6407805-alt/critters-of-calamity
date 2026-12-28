using System.Collections.Generic;
using System.Linq;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    /// <summary>
    /// All At Once (experimental mode, since 0.9.0), after the round of Seas of Calamity. Every round has three steps:
    /// 1. Develop: each player in turn does their Draw and Excavation phases, one right after another.
    /// 2. Maneuver: everyone takes 1 Main phase action at a time, in initiative order, going around until every player
    ///    has used their actions or passed. Battles still resolve the moment they are declared.
    /// 3. End: every player's End phase, one after another.
    /// Initiative (who goes first in each step) passes to the next player every round.
    /// Each player keeps their own turn (once-per-turn abilities, actions left, Excavation crafts) for the whole round,
    /// so "your turn" in a card means your share of the round.
    /// </summary>
    public partial class CrittersGameEngine
    {
        public enum AllAtOnceStep { Develop, Maneuver, End }

        /// <summary>Set before StartPreGame (like DraftMode). Saved games and online matches carry it.</summary>
        public bool AllAtOnce;
        public AllAtOnceStep AaoStep = AllAtOnceStep.Develop;
        /// <summary>This round's seats in initiative order.</summary>
        public List<int> AaoOrder = new List<int>();
        /// <summary>Seats that passed in this round's Maneuver step.</summary>
        public HashSet<int> AaoPassed = new HashSet<int>();
        int _aaoPos;
        int _aaoStartActions, _aaoStartExtra, _aaoStartFree;

        class AaoTurnContext
        {
            public int Actions, Extra, Free, Taiko;
            public bool Unearth, FactionCraft, Assemble, Disassemble, HarborExtra;
            public Dictionary<string, int> Uses = new Dictionary<string, int>();
        }
        readonly Dictionary<int, AaoTurnContext> _aaoCtx = new Dictionary<int, AaoTurnContext>();

        /// <summary>Main phase actions this seat still has this round (All At Once), counting free moves and extra battles.</summary>
        public int AaoActionsLeft(int seat)
        {
            if (!AllAtOnce) return seat == CurrentTurnPlayerIndex ? MainPhaseActionsRemaining : 0;
            if (seat == CurrentTurnPlayerIndex && CurrentPhase == TurnPhase.MainPhase) return MainPhaseActionsRemaining;
            return _aaoCtx.TryGetValue(seat, out var c) ? c.Actions : 0;
        }

        /// <summary>A short line for the HUD: the step, the round and whose go it is.</summary>
        public string AaoStatusLine()
        {
            if (!AllAtOnce || Players.Count == 0) return "";
            string who = Players[CurrentTurnPlayerIndex].DisplayName;
            switch (AaoStep)
            {
                case AllAtOnceStep.Develop: return $"All At Once, round {RoundNumber}: Develop. {who} draws and excavates.";
                case AllAtOnceStep.Maneuver:
                    var left = AaoOrder.Where(s => !AaoPassed.Contains(s) && s != CurrentTurnPlayerIndex && AaoActionsLeft(s) > 0)
                                       .Select(s => $"{Players[s].DisplayName} {AaoActionsLeft(s)}");
                    string others = string.Join(", ", left);
                    return $"All At Once, round {RoundNumber}: Maneuver. {who} takes 1 action ({MainPhaseActionsRemaining} left)." +
                           (others.Length > 0 ? $" Still to act: {others}." : "");
                default: return $"All At Once, round {RoundNumber}: End phases. {who}'s End phase.";
            }
        }

        AaoTurnContext SaveTurnContext()
        {
            return new AaoTurnContext
            {
                Actions = MainPhaseActionsRemaining, Extra = ExtraBattleActions, Free = FreeMoveActions, Taiko = _taikoSeat,
                Unearth = UsedUnearthThisTurn, FactionCraft = UsedFactionCraftThisTurn, Assemble = UsedAssembleThisTurn,
                Disassemble = UsedDisassembleThisTurn, HarborExtra = _harborExtraUsed,
                Uses = new Dictionary<string, int>(AbilityUses)
            };
        }

        void RestoreTurnContext(int seat)
        {
            CurrentTurnPlayerIndex = seat;
            if (!_aaoCtx.TryGetValue(seat, out var c)) return;
            MainPhaseActionsRemaining = c.Actions; ExtraBattleActions = c.Extra; FreeMoveActions = c.Free; _taikoSeat = c.Taiko;
            UsedUnearthThisTurn = c.Unearth; UsedFactionCraftThisTurn = c.FactionCraft; UsedAssembleThisTurn = c.Assemble;
            UsedDisassembleThisTurn = c.Disassemble; _harborExtraUsed = c.HarborExtra;
            AbilityUses.Clear();
            foreach (var kv in c.Uses) AbilityUses[kv.Key] = kv.Value;
        }

        /// <summary>Starts a new All At Once round with the Develop step.</summary>
        void AaoBeginRound()
        {
            if (WinnerPlayerIndex >= 0) return;
            int n = Players.Count;
            int lead = ((FirstPlayerIndex + RoundNumber - 1) % n + n) % n;
            AaoOrder = Enumerable.Range(0, n).Select(i => (lead + i) % n).ToList();
            AaoPassed.Clear();
            _aaoCtx.Clear();
            AaoStep = AllAtOnceStep.Develop;
            _aaoPos = 0;
            Log($"All At Once, round {RoundNumber}: everyone develops ({string.Join(", ", AaoOrder.Select(s => Players[s].DisplayName))}).");
            BeginTurn(AaoOrder[0]);
        }

        /// <summary>Develop: a seat has just entered its Main phase. Park it and start the next seat's Draw phase.</summary>
        bool AaoAfterEnteringMain()
        {
            if (!AllAtOnce || AaoStep != AllAtOnceStep.Develop) return false;
            _aaoCtx[CurrentTurnPlayerIndex] = SaveTurnContext();
            _aaoPos++;
            if (_aaoPos < AaoOrder.Count) { BeginTurn(AaoOrder[_aaoPos]); return true; }

            AaoStep = AllAtOnceStep.Maneuver;
            Log($"All At Once, round {RoundNumber}: Maneuver. Everyone takes 1 Main phase action at a time.");
            Announce("Maneuver", "Everyone has drawn and excavated. Now each player takes 1 Main phase action at a time, in turn, " +
                                  "until everyone has used their actions or passed. Battles happen right away.");
            AaoGiveGo(AaoOrder[0], true);
            return true;
        }

        bool AaoHasGo(int seat) => !AaoPassed.Contains(seat) && _aaoCtx.TryGetValue(seat, out var c) && (c.Actions > 0 || c.Extra > 0 || c.Free > 0);

        void AaoGiveGo(int seat, bool first)
        {
            if (!AaoHasGo(seat))
            {
                int next = AaoNextSeatWithGo(seat, first);
                if (next < 0) { AaoBeginEndStep(); return; }
                seat = next;
            }
            RestoreTurnContext(seat);
            CurrentPhase = TurnPhase.MainPhase;
            _aaoStartActions = MainPhaseActionsRemaining; _aaoStartExtra = ExtraBattleActions; _aaoStartFree = FreeMoveActions;
            Log($"{Players[seat].DisplayName} takes their next action ({MainPhaseActionsRemaining} Main phase action(s) left this round).");
            OnStateChanged?.Invoke();
        }

        /// <summary>The next seat after this one (in initiative order) that still has a go, or -1.</summary>
        int AaoNextSeatWithGo(int after, bool includeSelf)
        {
            int n = AaoOrder.Count, i = AaoOrder.IndexOf(after);
            if (i < 0) i = 0;
            for (int k = includeSelf ? 0 : 1; k < n; k++)
            {
                int s = AaoOrder[(i + k) % n];
                if (AaoHasGo(s)) return s;
            }
            return -1;
        }

        /// <summary>
        /// Called after every command (see GameCommandExecutor.Apply). In the Maneuver step, once the player has spent an action
        /// (and any battle or choice it caused is finished), the go passes to the next player.
        /// </summary>
        public void AaoAfterCommand()
        {
            if (!AllAtOnce || AaoStep != AllAtOnceStep.Maneuver || WinnerPlayerIndex >= 0) return;
            if (CurrentPhase != TurnPhase.MainPhase || PendingBattle != null || PendingChoice != null) return;
            bool spent = MainPhaseActionsRemaining < _aaoStartActions || ExtraBattleActions < _aaoStartExtra || FreeMoveActions < _aaoStartFree;
            bool outOfActions = MainPhaseActionsRemaining <= 0 && ExtraBattleActions <= 0 && FreeMoveActions <= 0;
            if (spent || outOfActions) AaoPassGo();
        }

        void AaoPassGo()
        {
            int cur = CurrentTurnPlayerIndex;
            _aaoCtx[cur] = SaveTurnContext();
            int next = AaoNextSeatWithGo(cur, false);
            if (next < 0) next = AaoHasGo(cur) ? cur : -1;
            if (next < 0) { AaoBeginEndStep(); return; }
            AaoGiveGo(next, true);
        }

        /// <summary>End phase pressed during Maneuver: the player passes for the rest of the round.</summary>
        bool AaoPass()
        {
            if (!AllAtOnce || AaoStep != AllAtOnceStep.Maneuver) return false;
            AaoPassed.Add(CurrentTurnPlayerIndex);
            Log($"{Players[CurrentTurnPlayerIndex].DisplayName} passed for the rest of the round.");
            AaoPassGo();
            OnStateChanged?.Invoke();
            return true;
        }

        void AaoBeginEndStep()
        {
            AaoStep = AllAtOnceStep.End;
            _aaoPos = 0;
            Log($"All At Once, round {RoundNumber}: every player's End phase.");
            AaoRunEndPhaseFor(AaoOrder[0]);
        }

        void AaoRunEndPhaseFor(int seat)
        {
            RestoreTurnContext(seat);
            CurrentPhase = TurnPhase.MainPhase;
            var p = Players[seat];
            // Curly Tail's meters resolve at the end of his Main phase, as in a normal turn
            if (p.Faction.Id == FactionId.CurlyTail && !ResolveCurlyTailEndOfMainPhaseMeters(p))
            {
                OnStateChanged?.Invoke();
                return;
            }
            ExecuteEndPhase();
        }

        /// <summary>A seat's End phase finished. Run the next one, or start the next round.</summary>
        void AaoAfterEndPhase()
        {
            TurnNumber++;
            if (WinnerPlayerIndex >= 0) return;
            _aaoPos++;
            if (_aaoPos < AaoOrder.Count) { AaoRunEndPhaseFor(AaoOrder[_aaoPos]); return; }
            RoundNumber++;
            RotAwayExcavation();
            AaoBeginRound();
        }
    }
}
