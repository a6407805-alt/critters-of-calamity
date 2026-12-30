using System.Collections.Generic;
using UnityEngine;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Multiplayer;

namespace CrittersOfCalamity.UI
{
    /// <summary>
    /// Drives the computer players in a game against bots (since 0.9.3). Whenever the game waits on a bot's seat, that bot
    /// thinks for a few milliseconds a frame (so the screen never stalls) and sends its command with its own seat. It waits
    /// a moment between actions, and for dice, walking units and removals, so the person can follow what it does. A lane
    /// battle's result waits for the person when they fought in it; between bots it closes itself after a few seconds.
    /// </summary>
    public partial class CrittersTabletopHUD
    {
        readonly Dictionary<int, CrittersBot> _bots = new Dictionary<int, CrittersBot>();
        CrittersGameEngine _botEngine;
        float _botNextAt;
        float _laneResultSince = -1f;
        string _botLastKey;
        int _botRepeats;
        int _botSeed = 7919;

        /// <summary>Seconds between a bot's actions.</summary>
        public static float BotPace = 0.8f;

        /// <summary>Editor testing only (debug request "autopilot"): a Medium bot plays the person's seat too.</summary>
        public static bool DebugAutopilot;
        /// <summary>Editor testing only (debug request "autopilot until kind1,kind2"): autopilot turns off when the person's seat gets one of these choices.</summary>
        public static string[] DebugAutopilotUntil;

        void TickBots()
        {
            if (_mpManager == null || !_mpManager.HasBots) { if (_bots.Count > 0) _bots.Clear(); return; }
            var e = _mpManager.Engine;
            if (e == null || e.Players.Count == 0) return;
            if (e != _botEngine) { _bots.Clear(); _botEngine = e; _botLastKey = null; _botSeed = Random.Range(1, 1 << 30); }   // a new game, or a take back rebuilt it

            // a lane battle's result: wait for the person if they fought in it, otherwise close it after a few seconds
            if (ToolkitOn && _toolkit.Lanes != null && _toolkit.Lanes.ShowingResult)
            {
                if (_laneResultSince < 0f) _laneResultSince = Time.unscaledTime;
                if ((DebugAutopilot || !_toolkit.Lanes.ResultInvolves(_mpManager.HumanSeat)) && Time.unscaledTime - _laneResultSince > 3.5f) _toolkit.Lanes.Close();
                return;
            }
            _laneResultSince = -1f;

            if (Time.unscaledTime < _botNextAt) return;
            if (_diceRolling || BoardRemovalsPlaying) return;

            // the person chose their faction before the game: it is picked for them when their pick comes up
            var mine = _mpManager.HumanFaction;
            if (mine.HasValue && e.CurrentFactionPicker == _mpManager.HumanSeat && e.CanPickFaction(_mpManager.HumanSeat, mine.Value))
            {
                _mpManager.Submit(GameCommand.PickFaction(mine.Value), _mpManager.HumanSeat);
                _botNextAt = Time.unscaledTime + 0.3f;
                return;
            }

            int seat = CrittersBot.WaitingSeat(e);
            bool autopilot = DebugAutopilot && seat >= 0 && seat == _mpManager.HumanSeat;
            if (autopilot && DebugAutopilotUntil != null && e.PendingChoice != null && System.Array.IndexOf(DebugAutopilotUntil, e.PendingChoice.Kind) >= 0)
            { DebugAutopilot = false; DebugAutopilotUntil = null; autopilot = false; Debug.Log($"[Bots] autopilot stopped at {e.PendingChoice.Kind}"); }
            if (!_mpManager.IsBotSeat(seat) && !autopilot) return;
            if (_boardRenderer != null && _boardRenderer.UnitsWalking) return;
            if (!_bots.TryGetValue(seat, out var bot))
                _bots[seat] = bot = new CrittersBot(seat, _mpManager.BotLevelOf(seat), _botSeed + seat * 101) { AvoidFaction = mine };
            if (!bot.Think(e, 12, out var cmd)) return;   // still thinking: carry on next frame

            // a command the game keeps refusing (it shouldn't: each one is tried on a copy first): move on instead
            string key = $"{e.LogTotal}|{e.CurrentPhase}|{seat}|{e.MainPhaseActionsRemaining}|{e.PendingChoice?.GetHashCode()}|{e.PendingChoice?.Number}|{e.PendingBattle?.CurrentDecision?.GetHashCode()}";
            _botRepeats = key == _botLastKey ? _botRepeats + 1 : 0;
            _botLastKey = key;
            if (_botRepeats >= 2)
                cmd = e.PendingChoice != null ? GameCommand.Choice(CrittersGameEngine.ChooseSkip, default(HexCoord))
                    : e.PendingBattle != null ? GameCommand.Make(GameCommandType.BattleDecision, 0)
                    : GameCommand.Make(GameCommandType.AdvancePhase);
            _mpManager.Submit(cmd, seat);

            float pace = BotPace;
            if (e.IsPreGame) pace = 0.3f;
            else if (cmd.Type == GameCommandType.BattleDecision) pace = 0.7f;
            else if (cmd.Type == GameCommandType.ResolveChoice) pace = cmd.A >= 99 ? 0.12f : 0.5f;   // a Rapidfire popup setting: quick
            else if (cmd.Type == GameCommandType.AdvancePhase) pace = 0.35f;
            _botNextAt = Time.unscaledTime + pace;
        }
    }
}
