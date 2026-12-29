using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Multiplayer
{
    /// <summary>A saved game: how it started (seed and names) plus every action taken since, replayed on load.</summary>
    [Serializable]
    public class SavedGame
    {
        public int Version = 1;
        public string SavedAtUtc;
        public string Summary;                       // e.g. "Round 4: Ana (Horde 12), Ben (Tanukis 9)"
        public bool Online;
        public int Seed;
        public bool Draft;                           // started in draft mode (the ban vote and draft replay from the commands)
        public bool AllAtOnce;                       // the experimental All At Once mode
        public List<int> Bots = new List<int>();     // since 0.9.3: per seat, -1 a person or a bot's level
        public int HumanFaction = -1;
        public List<string> Names = new List<string>();
        public List<string> Lines = new List<string>();   // "sequence;checksum;command"
    }

    public class SavedGameEntry
    {
        public string Path;
        public SavedGame Data;
        public DateTime SavedAt;
    }

    public partial class CrittersMultiplayerSessionManager
    {
        SavedGame _resume;   // the host is reopening this saved online game

        public static string SaveFolder => System.IO.Path.Combine(Application.persistentDataPath, "Saves");

        /// <summary>Only the host (or a game on one computer) can save, and not during the tutorial.</summary>
        public bool CanSave(out string reason)
        {
            reason = null;
            if (!InMatch || Engine == null) { reason = "There's no game to save."; return false; }
            if (IsTutorial) { reason = "The tutorial can't be saved."; return false; }
            if (Mode == SessionMode.Client) { reason = "Only the host can save an online game."; return false; }
            if (Engine.IsPreGame) { reason = "Finish picking factions and placing starting pieces first."; return false; }
            if (Engine.CurrentPhase == TurnPhase.GameOver) { reason = "The game is over."; return false; }
            return true;
        }

        /// <summary>Writes the game to the Saves folder. Returns a message for the player.</summary>
        public string SaveCurrentGame()
        {
            if (!CanSave(out var why)) return why;
            try
            {
                var g = new SavedGame
                {
                    SavedAtUtc = DateTime.UtcNow.ToString("o"),
                    Online = Mode == SessionMode.Host,
                    Seed = _matchInfo != null ? _matchInfo.Seed : 0,
                    Draft = _matchInfo != null && _matchInfo.Draft,
                    AllAtOnce = _matchInfo != null && _matchInfo.AllAtOnce,
                    Bots = _matchInfo != null && _matchInfo.Bots != null ? _matchInfo.Bots.ToList() : new List<int>(),
                    HumanFaction = _matchInfo != null ? _matchInfo.HumanFaction : -1,
                    Names = _matchInfo != null && _matchInfo.Names.Count == Engine.Players.Count ? _matchInfo.Names.ToList() : Engine.Players.Select(p => p.DisplayName).ToList(),   // (a game started from the editor's debug keys has no lobby names)
                    Lines = _commandLog.ToList(),
                    Summary = $"Round {Engine.RoundNumber}: " + string.Join(", ", Engine.Players.Select(p => $"{p.DisplayName} ({(p.Faction != null ? p.Faction.Name : "?")}, {p.Authority})"))
                };
                Directory.CreateDirectory(SaveFolder);
                string file = System.IO.Path.Combine(SaveFolder, $"critters-{DateTime.Now:yyyy-MM-dd-HHmmss}.json");
                File.WriteAllText(file, JsonUtility.ToJson(g));
                return $"Game saved ({(g.Online ? "online" : "this computer")}, round {Engine.RoundNumber}). Load it from the main menu with Load Game.";
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Saves] {ex}");
                return "Couldn't save the game: " + ex.Message;
            }
        }

        /// <summary>Every save on this computer, newest first.</summary>
        public static List<SavedGameEntry> ListSaves()
        {
            var list = new List<SavedGameEntry>();
            try
            {
                if (!Directory.Exists(SaveFolder)) return list;
                foreach (var f in Directory.GetFiles(SaveFolder, "*.json"))
                {
                    try
                    {
                        var g = JsonUtility.FromJson<SavedGame>(File.ReadAllText(f));
                        if (g == null || g.Names == null || g.Names.Count < 2) continue;
                        DateTime.TryParse(g.SavedAtUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var at);
                        list.Add(new SavedGameEntry { Path = f, Data = g, SavedAt = at == default ? File.GetLastWriteTimeUtc(f) : at });
                    }
                    catch { /* skip damaged files */ }
                }
            }
            catch (Exception ex) { Debug.LogWarning($"[Saves] {ex.Message}"); }
            return list.OrderByDescending(e => e.SavedAt).ToList();
        }

        public static bool DeleteSave(string path)
        {
            try { File.Delete(path); return true; } catch { return false; }
        }

        /// <summary>Reopens a save on this computer (everyone plays here).</summary>
        public void LoadLocalGame(SavedGame g)
        {
            Mode = SessionMode.Local;
            Lobby = new LobbySnapshot { Code = "", MaxSeats = g.Names.Count, Started = true };
            for (int i = 0; i < g.Names.Count; i++) Lobby.Seats.Add(new LobbySeat { Seat = i, Name = g.Names[i] });
            LocalSeat = -1;
            var info = new MatchStartInfo { Seed = g.Seed, Draft = g.Draft, AllAtOnce = g.AllAtOnce, HumanFaction = g.HumanFaction };
            info.Names.AddRange(g.Names);
            if (g.Bots != null && g.Bots.Count == g.Names.Count) info.Bots.AddRange(g.Bots);   // a game against bots carries on against them
            BeginMatch(info, g.Lines);
        }

        /// <summary>
        /// Opens an online room for a saved game. Players join with the code; anyone who uses their old name gets their old
        /// seat back, and the rest fill the open seats in order. The host starts it when every seat is filled.
        /// </summary>
        public async Task HostSavedGameAsync(SavedGame g)
        {
            await HostOnlineAsync(g.Names.Count);
            if (Mode != SessionMode.Host) return;
            _resume = g;
            var me = Lobby.Seats.FirstOrDefault(s => s.Seat == 0);
            if (me != null) me.Name = g.Names[0];
            SetStatus($"Saved game open. Share the join code: {ActiveJoinCode}. Players get their old seat back by joining with the same name.");
            BroadcastLobby();
        }

        /// <summary>Which seat a joining player takes in a saved game: their old one if the name matches, otherwise the next open one.</summary>
        void ResumeSeatFor(ref int seat, ref string name)
        {
            string wanted = name;
            int old = _resume.Names.FindIndex(n => string.Equals(n, wanted, StringComparison.OrdinalIgnoreCase));
            if (old >= 0 && Lobby.Seats.All(s => s.Seat != old)) seat = old;
            name = _resume.Names[seat];   // the seat keeps its saved name, so the log and prompts still match
        }

        /// <summary>What a seat was in the saved game (for the lobby screen).</summary>
        public string ResumeSeatLabel(int seat) => _resume != null && seat < _resume.Names.Count ? _resume.Names[seat] : null;
        public bool IsResumingSave => _resume != null;

        void StartResumedMatch()
        {
            var g = _resume;
            _resume = null;
            if (g.Names == null || g.Names.Count < 2) { SetStatus("That save has no players in it, so it can't be loaded."); return; }
            var info = new MatchStartInfo { Seed = g.Seed, Draft = g.Draft, AllAtOnce = g.AllAtOnce };
            info.Names.AddRange(g.Names);
            Lobby.Started = true;
            BroadcastLobby();
            BroadcastToClients("REJOIN", JsonUtility.ToJson(info) + "\n" + string.Join("\n", g.Lines));
            BeginMatch(info, g.Lines);
        }
    }
}
