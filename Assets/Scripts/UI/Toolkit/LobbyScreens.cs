using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Multiplayer;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>
    /// The lobby: create a game (on this computer or online), enter a join code, then the seats, the code and Start.
    /// The faction grid shows the eleven factions with a difficulty rating and a one-line playstyle; factions are
    /// picked once the game starts (the rulebook's draft order), on the faction pick screen.
    /// </summary>
    internal class LobbyScreen
    {
        readonly ToolkitUI _ui;
        readonly VisualElement _root, _create, _room, _seats, _grid;
        readonly TextField _name, _code;
        readonly Label _roomTitle, _roomCode, _roomHint, _status;
        readonly Button _start, _ready;
        bool _gridBuilt;

        public bool IsOpen { get; private set; }

        public LobbyScreen(ToolkitUI ui, VisualElement root)
        {
            _ui = ui;
            _root = root.Q("lobby-screen");
            _create = root.Q("lobby-create");
            _room = root.Q("lobby-room");
            _seats = root.Q("room-seats");
            _grid = root.Q("lobby-grid");
            _name = root.Q<TextField>("lobby-name");
            _code = root.Q<TextField>("join-code");
            _roomTitle = root.Q<Label>("room-title");
            _roomCode = root.Q<Label>("room-code");
            _roomHint = root.Q<Label>("room-hint");
            _status = root.Q<Label>("lobby-status");
            _start = root.Q<Button>("room-start");
            _ready = root.Q<Button>("room-ready");
            _ready.clicked += () => _ui.Session.SetLocalReady(!_ui.Session.LocalReady);

            for (int n = 2; n <= 4; n++)
            {
                int count = n;
                root.Q<Button>("local-" + n).clicked += () => { ApplyName(); _ui.Session.StartLocalLobby(count); };
                root.Q<Button>("host-" + n).clicked += () => { ApplyName(); _ = _ui.Session.HostOnlineAsync(count); };
            }
            root.Q<Button>("join-btn").clicked += () => { ApplyName(); _ = _ui.Session.JoinOnlineAsync(_code.value ?? ""); };
            _start.clicked += () => _ui.Session.StartMatch();
            root.Q<Button>("room-leave").clicked += () => { _ = _ui.Session.LeaveAsync(); };
            root.Q<Button>("link-load").clicked += () => { _ui.CloseLobby(); _ui.Hud.ToolkitShowMenuPanel("load"); };
            root.Q<Button>("link-tutorial").clicked += () => { _ui.CloseLobby(); _ui.Hud.ToolkitShowMenuPanel("tutorial"); };
            root.Q<Button>("link-rules").clicked += () => _ui.Hud.ToolkitOpenFactions();
            root.Q<Button>("link-back").clicked += () => { _ui.CloseLobby(); _ui.Hud.ToolkitShowTitle(); };
            Ui.Hide(_root, true);
        }

        void ApplyName()
        {
            string n = string.IsNullOrWhiteSpace(_name.value) ? "Player" : _name.value.Trim();
            _ui.Hud.ToolkitPlayerName = n;
            _ui.Session.SetLocalName(n);
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            if (string.IsNullOrEmpty(_name.value)) _name.value = _ui.Hud.ToolkitPlayerName;
            Ui.Hide(_root, false);
            _root.AddToClassList("is-prep");
            _root.schedule.Execute(() => _root.RemoveFromClassList("is-prep")).StartingIn(20);
            BuildGrid();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Ui.Hide(_root, true);
        }

        void BuildGrid()
        {
            if (_gridBuilt) return;
            _gridBuilt = true;
            foreach (var f in RulebookDatabase.GetAllFactions())
            {
                var tile = new FactionTile();
                tile.Bind(f, FactionDifficulty.For(f.Id), FactionGuides.For(f.Id)?.Description);
                tile.SetState(null, false, false);
                _grid.Add(tile);
            }
        }

        public void Refresh()
        {
            var s = _ui.Session;
            bool inRoom = s.Mode != SessionMode.Menu;
            Ui.Hide(_create, inRoom);
            Ui.Hide(_room, !inRoom);
            _status.text = s.IsBusy ? s.StatusMessage + " ..." : s.StatusMessage;
            if (!inRoom) return;

            var lobby = s.Lobby;
            bool online = s.IsOnline;
            _root.EnableInClassList("lobby--room", online);
            _roomTitle.text = !online ? $"Game on this computer ({lobby.MaxSeats} players)"
                                      : $"Waiting room: {lobby.Seats.Count} of {lobby.MaxSeats} players here";
            _roomCode.text = online && !string.IsNullOrEmpty(lobby.Code) ? $"Code  {lobby.Code}" : "";
            Ui.Hide(_roomCode, string.IsNullOrEmpty(_roomCode.text));

            _seats.Clear();
            for (int i = 0; i < lobby.MaxSeats; i++)
            {
                var seat = lobby.Seats.FirstOrDefault(x => x.Seat == i);
                bool ready = online && seat != null && seat.Ready;
                var row = Ui.El("seat-row", seat == null ? "is-empty" : "");
                row.EnableInClassList("is-ready", ready);
                row.Add(Ui.Text((i + 1).ToString(), "seat-row__num", "t-number"));
                row.Add(Ui.Text(seat != null ? seat.Name : (online ? "Waiting for a player to join..." : "Waiting for a player"),
                    "seat-row__name", seat != null ? "t-strong" : ""));
                if (online && seat != null && seat.Seat == s.LocalSeat) row.Add(Ui.Text("you", "seat-row__you"));
                if (!online) row.Add(Ui.Text(seat == null ? "" : "here", "seat-row__state"));
                else if (seat != null)
                    row.Add(Ui.Text(!seat.Connected ? "Reconnecting" : ready ? "Ready" : "Not ready", "seat-row__badge"));
                _seats.Add(row);
            }

            Ui.Hide(_ready, !online || lobby.Started);
            _ready.text = s.LocalReady ? "Not ready yet" : "I'm ready";
            _ready.EnableInClassList("btn--moss", !s.LocalReady);
            _ready.EnableInClassList("btn--stone", s.LocalReady);
            bool canStart = s.CanStartMatch(out var reason);
            Ui.Hide(_start, s.Mode == SessionMode.Client);
            _start.SetEnabled(canStart);
            if (!online)
                _roomHint.text = "Everyone's here. When the game starts, turn order is rolled and the last player picks a faction first.";
            else if (s.Mode == SessionMode.Host)
                _roomHint.text = (canStart ? "Everyone is ready. Start the game." : reason) +
                                 " Once it starts, turn order is rolled and everyone picks a faction, last player first.";
            else
                _roomHint.text = (s.LocalReady ? "You're ready. Waiting for the host to start." : "Press I'm ready when you're set.") +
                                 " Once it starts, turn order is rolled and everyone picks a faction, last player first.";
        }
    }

    /// <summary>
    /// Faction pick (the rulebook's draft, in reverse turn order), shown during the pre-game: the same faction grid,
    /// where the player whose pick it is clicks a faction. Taken factions say who took them.
    /// </summary>
    internal class FactionPickScreen
    {
        readonly ToolkitUI _ui;
        readonly VisualElement _root, _grid;
        readonly Label _title, _sub, _selectedLabel;
        readonly Button _lock;
        readonly Dictionary<FactionId, FactionTile> _tiles = new Dictionary<FactionId, FactionTile>();
        FactionId? _selected;
        int _selectedFor = -1;

        public bool IsVisible { get; private set; }

        public FactionPickScreen(ToolkitUI ui, VisualElement root)
        {
            _ui = ui;
            _root = root.Q("pick-screen");
            _grid = root.Q("pick-grid");
            _title = root.Q<Label>("pick-title");
            _sub = root.Q<Label>("pick-sub");
            _selectedLabel = root.Q<Label>("pick-selected");
            _lock = root.Q<Button>("pick-lock");
            if (_lock != null) _lock.clicked += LockIn;
            foreach (var f in RulebookDatabase.GetAllFactions())
            {
                var tile = new FactionTile();
                tile.Bind(f, FactionDifficulty.For(f.Id), FactionGuides.For(f.Id)?.Description);
                tile.Clicked += OnPick;
                _tiles[f.Id] = tile;
                _grid.Add(tile);
            }
            Ui.Hide(_root, true);
        }

        public void SetVisible(bool v)
        {
            IsVisible = v;
            Ui.Hide(_root, !v);
        }

        int Picker(CrittersGameEngine e) =>
            e.FactionPickCursor >= 0 && e.FactionPickCursor < e.FactionPickOrder.Count ? e.FactionPickOrder[e.FactionPickCursor] : -1;

        bool Controls(int seat) => seat >= 0 && (!_ui.Session.IsOnline || _ui.Session.LocalSeat == seat);

        public void Refresh(CrittersGameEngine e)
        {
            int picker = Picker(e);
            if (picker < 0) return;
            var who = e.Players[picker];
            bool mine = Controls(picker);
            _title.text = mine ? $"{who.DisplayName}, pick your faction" : $"{who.DisplayName} is picking a faction";
            var order = e.FactionPickOrder.Select(s => e.Players[s].DisplayName);
            _sub.text = $"Pick order (reverse turn order): {string.Join(", ", order)}. Each faction can be picked once.";
            if (picker != _selectedFor) { _selected = null; _selectedFor = picker; }   // a new player is picking
            if (_selected.HasValue && !e.CanPickFaction(picker, _selected.Value)) _selected = null;
            foreach (var kv in _tiles)
            {
                var owner = e.Players.FirstOrDefault(pl => pl.Faction != null && pl.Faction.Id == kv.Key);
                bool can = mine && e.CanPickFaction(picker, kv.Key);
                bool sel = _selected.HasValue && _selected.Value == kv.Key;
                kv.Value.SetState(owner != null ? $"Taken by {owner.DisplayName}" : (sel ? "Selected" : can ? "Click to select" : null), can, owner != null);
                kv.Value.EnableInClassList("is-selected", sel);
            }
            if (_selectedLabel != null)
                _selectedLabel.text = !mine ? $"Waiting for {who.DisplayName} to lock in a faction." :
                                      _selected.HasValue ? $"Selected: {RulebookDatabase.GetAllFactions().First(f => f.Id == _selected.Value).Name}. Lock it in to confirm." :
                                      "Click a faction to select it, then lock it in.";
            if (_lock != null)
            {
                Ui.Hide(_lock, !mine);
                _lock.SetEnabled(mine && _selected.HasValue);
            }
        }

        void OnPick(FactionTile tile)
        {
            var e = _ui.Engine;
            if (e == null || tile.Faction == null) return;
            int picker = Picker(e);
            if (!Controls(picker) || !e.CanPickFaction(picker, tile.Faction.Id)) return;
            _selected = tile.Faction.Id;   // selecting only: Lock in confirms
            _selectedFor = picker;
            Refresh(e);
        }

        void LockIn()
        {
            var e = _ui.Engine;
            if (e == null || !_selected.HasValue) return;
            int picker = Picker(e);
            if (!Controls(picker) || !e.CanPickFaction(picker, _selected.Value)) return;
            var f = _selected.Value;
            _selected = null;
            _ui.Session.Submit(GameCommand.PickFaction(f), picker);
        }
    }
}
