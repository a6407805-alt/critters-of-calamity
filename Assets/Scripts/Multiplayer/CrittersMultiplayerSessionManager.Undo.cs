using System;
using System.Collections.Generic;
using System.Linq;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Multiplayer
{
    /// <summary>
    /// Take back: a player can undo their own last actions this turn, one at a time, as long as nothing hidden came out
    /// (no dice, no shuffles, no card drawn or revealed, no private notice) and the action didn't end a phase or start
    /// a battle. The game is rebuilt from its seed and history without that action, so every computer ends up with the
    /// same game: online the host decides, then tells every client to do the same.
    /// </summary>
    public partial class CrittersMultiplayerSessionManager
    {
        /// <summary>One flag per line of the history: could that action be taken back?</summary>
        readonly List<bool> _lineUndoable = new List<bool>();
        bool _lastApplySafe;

        /// <summary>Fired after Undo swapped in a rebuilt engine (the screens rebind to it).</summary>
        public event Action OnEngineReplaced;

        static readonly HashSet<GameCommandType> UndoableTypes = new HashSet<GameCommandType>
        {
            GameCommandType.Move, GameCommandType.Recruit, GameCommandType.CraftBuilding, GameCommandType.Assemble,
            GameCommandType.Disassemble, GameCommandType.FactionAction, GameCommandType.CraftEquipment,
            GameCommandType.ResolveChoice, GameCommandType.UseTableRelic, GameCommandType.BuyTradedGood,
        };

        /// <summary>Records whether the action just applied revealed nothing (called around every Apply).</summary>
        void NoteApply(GameCommand cmd, long hiddenBefore, bool ok)
        {
            _lastApplySafe = ok && UndoableTypes.Contains(cmd.Type) && Engine != null
                             && Engine.HiddenInfoSignature == hiddenBefore && !Engine.IsBattlePending;
        }

        /// <summary>Adds a line to the history together with its take-back flag.</summary>
        void AppendHistory(string line, bool undoable)
        {
            _commandLog.Add(line);
            _lineUndoable.Add(undoable);
        }

        /// <summary>The seat whose action would be taken back (on one computer: whoever acted last).</summary>
        public int UndoSeat
        {
            get
            {
                if (IsOnline) return LocalSeat;
                if (HasBots) return HumanSeat;
                return _commandLog.Count > 0 && TryLastCommand(out var c) ? c.Seat : -1;
            }
        }

        bool TryLastCommand(out GameCommand cmd)
        {
            cmd = default;
            if (_commandLog.Count == 0) return false;
            var parts = _commandLog[_commandLog.Count - 1].Split(new[] { ';' }, 3);
            return parts.Length == 3 && GameCommand.TryDecode(parts[2], out cmd);
        }

        /// <summary>Can this seat take back its last action right now?</summary>
        public bool CanUndo(int seat, out string reason)
        {
            reason = null;
            if (!InMatch || Engine == null || IsTutorial || _matchInfo == null) { reason = "Nothing to take back."; return false; }
            if (Engine.IsPreGame || Engine.CurrentPhase == TurnPhase.GameOver) { reason = "Nothing to take back."; return false; }
            if (_commandLog.Count == 0 || _lineUndoable.Count != _commandLog.Count || !TryLastCommand(out var last))
            { reason = "Nothing to take back."; return false; }
            if (last.Seat != seat || seat != Engine.CurrentTurnPlayerIndex) { reason = "You can only take back your own last action this turn."; return false; }
            if (!_lineUndoable[_lineUndoable.Count - 1]) { reason = "That action can't be taken back: it revealed something, rolled dice or ended a phase."; return false; }
            if (Engine.IsBattlePending || Engine.IsChoicePending) { reason = "Finish the battle or choice first."; return false; }
            return true;
        }

        /// <summary>Asks to take back this screen's last action.</summary>
        public void RequestUndo()
        {
            int seat = UndoSeat;
            if (!CanUndo(seat, out var why)) { OnLocalNotice?.Invoke(why); return; }
            switch (Mode)
            {
                case SessionMode.Local:
                    PerformUndo();
                    break;
                case SessionMode.Host:
                    HostUndo(seat);
                    break;
                case SessionMode.Client:
                    SendToHost("UNDOREQ", "");
                    break;
            }
        }

        /// <summary>Host: checks the seat may take it back, does it, and tells every client which action went.</summary>
        void HostUndo(int seat)
        {
            if (!CanUndo(seat, out var why))
            {
                var sender = Lobby.Seats.FirstOrDefault(s => s.Seat == seat);
                if (sender != null && Unity.Netcode.NetworkManager.Singleton != null && sender.ClientId != Unity.Netcode.NetworkManager.Singleton.LocalClientId)
                    SendToClient(sender.ClientId, "NOTICE", why);
                else OnLocalNotice?.Invoke(why);
                return;
            }
            int removed = _commandSequence;
            if (!PerformUndo()) return;
            BroadcastToClients("UNDO", removed.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>Client: the host took back action number seq.</summary>
        void ClientUndo(string body)
        {
            if (!int.TryParse(body, out int seq)) return;
            if (seq != _commandSequence && !OutOfSync)
            {
                OutOfSync = true;
                OnLocalNotice?.Invoke("Warning: a game update was missed. Your game may be out of sync with the host's.");
            }
            PerformUndo();
        }

        /// <summary>Rebuilds the game from its seed and history without the last action.</summary>
        bool PerformUndo()
        {
            if (_matchInfo == null || _commandLog.Count == 0) return false;
            var lines = _commandLog.Take(_commandLog.Count - 1).ToList();
            var flags = _lineUndoable.Take(Math.Max(0, Math.Min(_lineUndoable.Count, lines.Count))).ToList();
            var rebuilt = new CrittersGameEngine(_matchInfo.Seed);
            rebuilt.DraftMode = _matchInfo.Draft;
            rebuilt.AllAtOnce = _matchInfo.AllAtOnce;
            rebuilt.StartPreGame(_matchInfo.Names.ToList());
            if (!GameCommandExecutor.Replay(rebuilt, lines, out int last, out var problem))
            {
                OnLocalNotice?.Invoke("Couldn't take that back: " + problem);
                return false;
            }
            _commandLog.Clear(); _commandLog.AddRange(lines);
            _lineUndoable.Clear(); _lineUndoable.AddRange(flags);
            while (_lineUndoable.Count < _commandLog.Count) _lineUndoable.Add(false);
            _commandSequence = last;
            Engine = rebuilt;
            OnEngineReplaced?.Invoke();
            OnLocalNotice?.Invoke("Took back the last action.");
            return true;
        }
    }
}
