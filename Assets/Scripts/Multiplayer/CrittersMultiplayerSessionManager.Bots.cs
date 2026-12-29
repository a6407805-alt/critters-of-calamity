using System.Collections.Generic;
using System.Linq;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Multiplayer
{
    /// <summary>
    /// Games against bots (since 0.9.3, All At Once): one person on this computer plays seat 0 and the computer plays the
    /// others at the level chosen for each. The screen plays only the person's seat, like an online game. The bots
    /// themselves are driven by the HUD (CrittersTabletopHUD.Bots), which sends their commands with their own seat.
    /// </summary>
    public partial class CrittersMultiplayerSessionManager
    {
        List<int> _pendingBots;
        int _pendingHumanFaction = -1;

        /// <summary>This match has computer players.</summary>
        public bool HasBots => InMatch && _matchInfo != null && _matchInfo.Bots != null && _matchInfo.Bots.Any(b => b >= 0);

        public bool IsBotSeat(int seat) => HasBots && seat >= 0 && seat < _matchInfo.Bots.Count && _matchInfo.Bots[seat] >= 0;

        public BotLevel BotLevelOf(int seat) => IsBotSeat(seat) ? (BotLevel)_matchInfo.Bots[seat] : BotLevel.Medium;

        /// <summary>The person's seat in a bot game (-1 otherwise).</summary>
        public int HumanSeat => HasBots ? System.Math.Max(0, _matchInfo.Bots.IndexOf(-1)) : -1;

        /// <summary>The faction the person chose before a bot game, if they did.</summary>
        public FactionId? HumanFaction => _matchInfo != null && _matchInfo.HumanFaction >= 0 ? (FactionId?)_matchInfo.HumanFaction : null;

        /// <summary>This screen plays a single seat (online, or against bots).</summary>
        public bool OneSeat => IsOnline || HasBots;

        /// <summary>The seat this screen plays when it plays one (-1 in a game where everyone shares the screen).</summary>
        public int MySeat => IsOnline ? LocalSeat : HasBots ? HumanSeat : -1;

        /// <summary>Starts an All At Once game on this computer: you in seat 0 and a bot in each other seat.</summary>
        public void StartBotGame(FactionId? myFaction, IList<BotLevel> bots)
        {
            if (bots == null || bots.Count < 1) return;
            int count = System.Math.Min(4, 1 + bots.Count);
            PendingAllAtOnce = true;
            StartLocalLobby(count);
            var me = Lobby.Seats.FirstOrDefault(x => x.Seat == 0);
            if (me != null) me.Name = string.IsNullOrWhiteSpace(_localName) ? "You" : _localName;
            var levels = new List<int> { -1 };
            for (int i = 1; i < count; i++)
            {
                var lv = bots[i - 1];
                levels.Add((int)lv);
                var seat = Lobby.Seats.FirstOrDefault(x => x.Seat == i);
                if (seat != null) seat.Name = $"Bot {i} ({CrittersBot.LevelName(lv)})";
            }
            _pendingBots = levels;
            _pendingHumanFaction = myFaction.HasValue ? (int)myFaction.Value : -1;
            StartMatch();
        }
    }
}
