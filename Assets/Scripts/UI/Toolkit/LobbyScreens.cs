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
    /// The faction grid shows every faction with a difficulty rating and a one-line playstyle; factions are
    /// picked once the game starts (the rulebook's draft order), on the faction pick screen.
    /// </summary>
    internal class LobbyScreen
    {
        readonly ToolkitUI _ui;
        readonly VisualElement _root, _create, _room, _seats, _grid;
        readonly TextField _name, _code;
        readonly Label _roomTitle, _roomCode, _roomHint, _status;
        readonly Button _start, _ready, _draft, _aao;
        int _editingSeat = -1;      // the seat whose name is being typed (click your name to change it)
        // All At Once against bots (since 0.9.3): your faction (null: pick it in the game) and each bot's level (null: no bot)
        readonly VisualElement _bots;
        FactionId? _myFaction;
        readonly BotLevel?[] _botLevels = { BotLevel.Medium, BotLevel.Medium, BotLevel.Medium };
        readonly List<FactionTile> _tiles = new List<FactionTile>();
        string _editText = "";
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
            // 4 players only: draft mode (6 random factions, everyone votes to ban one, then a reverse draft)
            _draft = new Button(() => _ui.Session.SetDraftMode(!_ui.Session.Lobby.Draft)) { name = "room-draft" };
            _draft.AddToClassList("btn");
            _draft.AddToClassList("btn--stone");
            _start.parent.Insert(_start.parent.IndexOf(_start), _draft);
            // Experimental: All At Once (develop together, then everyone takes 1 Main phase action at a time)
            _aao = new Button(() => _ui.Session.SetAllAtOnce(!_ui.Session.Lobby.AllAtOnce)) { name = "room-aao" };
            _aao.AddToClassList("btn");
            _aao.AddToClassList("btn--stone");
            _start.parent.Insert(_start.parent.IndexOf(_start), _aao);

            for (int n = 2; n <= 4; n++)
            {
                int count = n;
                root.Q<Button>("local-" + n).clicked += () => { ApplyName(); _ui.Session.StartLocalLobby(count); };
                root.Q<Button>("host-" + n).clicked += () => { ApplyName(); _ = _ui.Session.HostOnlineAsync(count); };
            }
            _bots = Ui.El("lobby-bots");
            _create.Insert(2, _bots);   // right under the name: in All At Once this is the main way to playtest
            // the create card got taller with the bots section: let the left column scroll instead of squashing it
            var left = root.Q("lobby-left");
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("lobby__scroll");
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            left.Insert(0, scroll);
            scroll.Add(_create);
            scroll.Add(_room);
            root.Q<Button>("join-btn").clicked += () => { ApplyName(); _ = _ui.Session.JoinOnlineAsync(_code.value ?? ""); };
            _start.clicked += () => _ui.Session.StartMatch();
            root.Q<Button>("room-leave").clicked += () => { _ = _ui.Session.LeaveAsync(); };
            root.Q<Button>("link-load").clicked += () => { _ui.CloseLobby(); _ui.Hud.ToolkitShowMenuPanel("load"); };
            root.Q<Button>("link-rules").clicked += () => _ui.Hud.ToolkitOpenFactions();
            var notes = root.Q<Button>("link-notes");
            if (notes != null) notes.clicked += () => { _ui.CloseLobby(); _ui.Hud.ToolkitShowMenuPanel("notes"); };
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
            BuildGrid();   // the tiles first: the bot section marks them clickable
            BuildBots();
            _root.AddToClassList("is-prep");
            _root.schedule.Execute(() => _root.RemoveFromClassList("is-prep")).StartingIn(20);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Ui.Hide(_root, true);
        }

        static string NumberWord(int n)
        {
            string[] w = { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen", "twenty" };
            return n >= 0 && n < w.Length ? w[n] : n.ToString();
        }

        void BuildGrid()
        {
            if (_gridBuilt) return;
            _gridBuilt = true;
            // the heading counts the factions, so it stays right as factions are added
            var title = _root.Q<Label>("factions-title");
            if (title != null) title.text = $"The {NumberWord(RulebookDatabase.GetAllFactions().Count)} factions";
            // easiest first, hardest last (top to bottom)
            foreach (var f in RulebookDatabase.GetAllFactions().OrderBy(x => FactionDifficulty.For(x.Id)))
            {
                var tile = new FactionTile();
                tile.Bind(f, FactionDifficulty.For(f.Id), FactionGuides.For(f.Id)?.Description);
                tile.SetState(null, false, false);
                // against bots: click a faction to play it (click again to pick in the game instead)
                tile.Clicked += t =>
                {
                    if (!BotsOn) return;
                    _myFaction = _myFaction == t.Faction.Id ? (FactionId?)null : t.Faction.Id;
                    BuildBots();
                };
                _tiles.Add(tile);
                _grid.Add(tile);
            }
        }

        /// <summary>The bot section shows in the All At Once menu (the title screen's All At Once button), before a game is set up.</summary>
        bool BotsOn => _ui.Session.PendingAllAtOnce && _ui.Session.Mode == SessionMode.Menu;

        void BuildBots()
        {
            _bots.Clear();
            bool on = BotsOn;
            Ui.Hide(_bots, !on);
            foreach (var t in _tiles)
            {
                bool mine = on && _myFaction == t.Faction.Id;
                t.SetState(mine ? "Your faction" : null, on, false);
                t.EnableInClassList("is-mine", mine);
            }
            if (!on) return;
            _bots.Add(Ui.Text("Play against bots", "section-title", "t-strong"));
            _bots.Add(Ui.Text("All At Once on this computer, against 1 to 3 bots. Click a faction on the right to play it, or leave it to pick in the game. The bots take other factions at random.", "section-sub"));
            var mineRow = Ui.El("button-row");
            mineRow.Add(Ui.Text(_myFaction.HasValue ? $"Your faction: {RulebookDatabase.GetAllFactions().First(f => f.Id == _myFaction.Value).Name}" : "Your faction: you pick it in the game", "lobby-bots__mine"));
            if (_myFaction.HasValue) mineRow.Add(Ui.Btn("Pick in the game", () => { _myFaction = null; BuildBots(); }, "btn--small", "btn--stone"));
            _bots.Add(mineRow);
            for (int i = 0; i < _botLevels.Length; i++)
            {
                int ix = i;
                var row = Ui.El("lobby-bots__row");
                row.Add(Ui.Text($"Bot {i + 1}", "lobby-bots__label"));
                void Opt(string label, BotLevel? lv)
                {
                    bool sel = _botLevels[ix] == lv;
                    var b = Ui.Btn(label, () => { _botLevels[ix] = lv; if (ix == 0 && lv == null) _botLevels[0] = BotLevel.Medium; BuildBots(); }, "btn--small", sel ? "btn--moss" : "btn--stone");
                    b.EnableInClassList("is-on", sel);
                    row.Add(b);
                }
                if (i > 0) Opt("Off", null);
                Opt("Easy", BotLevel.Easy);
                Opt("Medium", BotLevel.Medium);
                Opt("Very difficult", BotLevel.VeryDifficult);
                _bots.Add(row);
            }
            var levels = _botLevels.Where(l => l.HasValue).Select(l => l.Value).ToList();
            var go = Ui.Btn($"Play against {levels.Count} bot{(levels.Count == 1 ? "" : "s")}", () =>
            {
                ApplyName();
                _ui.Session.StartBotGame(_myFaction, levels);
            }, "btn--gold", "lobby-bots__go");
            _bots.Add(go);
        }

        void CommitRename(int seat)
        {
            if (_editingSeat != seat) return;
            _editingSeat = -1;
            var s = _ui.Session;
            if (s.IsOnline) s.RenameMySeat(_editText); else s.RenameLocalSeat(seat, _editText);
            Refresh();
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
                bool canRename = seat != null && !lobby.Started && (!online || seat.Seat == s.LocalSeat);
                if (canRename && _editingSeat == i)
                {
                    // typing a new name: Enter or clicking away keeps it, Escape cancels
                    int seatIx = i;
                    var tf = new TextField { value = _editText, maxLength = 20 };
                    tf.AddToClassList("seat-row__name");
                    tf.AddToClassList("seat-row__rename");   // dark box, light text: readable while typing
                    tf.RegisterValueChangedCallback(e => _editText = e.newValue);
                    tf.RegisterCallback<KeyDownEvent>(e =>
                    {
                        if (e.keyCode == UnityEngine.KeyCode.Return || e.keyCode == UnityEngine.KeyCode.KeypadEnter) CommitRename(seatIx);
                        else if (e.keyCode == UnityEngine.KeyCode.Escape) { _editingSeat = -1; Refresh(); }
                    });
                    tf.RegisterCallback<FocusOutEvent>(_ => CommitRename(seatIx));
                    row.Add(tf);
                    tf.schedule.Execute(() => { tf.Focus(); tf.SelectAll(); });
                }
                else
                {
                    var nameLabel = Ui.Text(seat != null ? seat.Name : (online ? "Waiting for a player to join..." : "Waiting for a player"),
                        "seat-row__name", seat != null ? "t-strong" : "");
                    if (canRename)
                    {
                        int seatIx = i;
                        nameLabel.tooltip = "Click to change the name";
                        nameLabel.RegisterCallback<ClickEvent>(_ => { _editingSeat = seatIx; _editText = seat.Name; Refresh(); });
                    }
                    row.Add(nameLabel);
                    if (canRename && online) row.Add(Ui.Text("click your name to rename", "seat-row__state"));
                }
                if (online && seat != null && seat.Seat == s.LocalSeat) row.Add(Ui.Text("you", "seat-row__you"));
                if (!online) row.Add(Ui.Text(seat == null ? "" : "here", "seat-row__state"));
                else if (seat != null)
                    row.Add(Ui.Text(!seat.Connected ? "Reconnecting" : ready ? "Ready" : "Not ready", "seat-row__badge"));
                _seats.Add(row);
            }

            Ui.Hide(_draft, lobby.MaxSeats != 4 || s.Mode == SessionMode.Client || lobby.Started);
            _draft.text = lobby.Draft ? "Draft mode: on" : "Draft mode: off";
            _draft.EnableInClassList("btn--moss", lobby.Draft);
            _draft.EnableInClassList("btn--stone", !lobby.Draft);
            string draftNote = lobby.Draft && lobby.MaxSeats == 4
                ? " Draft mode: 6 random factions are drawn, everyone votes to ban one, then factions are drafted last player first."
                : "";
            Ui.Hide(_aao, (s.Mode == SessionMode.Client && !lobby.AllAtOnce) || lobby.Started);
            _aao.SetEnabled(s.Mode != SessionMode.Client);
            _aao.text = lobby.AllAtOnce ? "All At Once: on" : "All At Once: off";
            _aao.EnableInClassList("btn--moss", lobby.AllAtOnce);
            _aao.EnableInClassList("btn--stone", !lobby.AllAtOnce);
            if (lobby.AllAtOnce)
                draftNote += " All At Once (experimental): each round everyone excavates and prepares, then takes one go at a time moving (Strategy), then every shared tile is settled (Battle), then all End phases run.";
            Ui.Hide(_ready, !online || lobby.Started);
            _ready.text = s.LocalReady ? "Not ready yet" : "I'm ready";
            _ready.EnableInClassList("btn--moss", !s.LocalReady);
            _ready.EnableInClassList("btn--stone", s.LocalReady);
            bool canStart = s.CanStartMatch(out var reason);
            Ui.Hide(_start, s.Mode == SessionMode.Client);
            _start.SetEnabled(canStart);
            if (!online)
                _roomHint.text = "Everyone's here. When the game starts, turn order is rolled and the last player picks a faction first." + draftNote;
            else if (s.Mode == SessionMode.Host)
                _roomHint.text = (canStart ? "Everyone is ready. Start the game." : reason) +
                                 " Once it starts, turn order is rolled and everyone picks a faction, last player first." + draftNote;
            else
                _roomHint.text = (s.LocalReady ? "You're ready. Waiting for the host to start." : "Press I'm ready when you're set.") +
                                 " Once it starts, turn order is rolled and everyone picks a faction, last player first." + draftNote;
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
            // easiest first, hardest last (top to bottom)
            foreach (var f in RulebookDatabase.GetAllFactions().OrderBy(x => FactionDifficulty.For(x.Id)))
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
            e.IsBanVoting ? BanVoter(e) :
            e.FactionPickCursor >= 0 && e.FactionPickCursor < e.FactionPickOrder.Count ? e.FactionPickOrder[e.FactionPickCursor] : -1;

        /// <summary>During the ban vote: the seat this screen votes for (online: yours, until you've voted; one computer:
        /// the next player who hasn't voted). -1 when this screen has nobody left to vote for.</summary>
        int BanVoter(CrittersGameEngine e)
        {
            var left = e.SeatsToBanVote;
            if (_ui.Session.OneSeat) return left.Contains(_ui.Session.MySeat) ? _ui.Session.MySeat : -1;
            return left.Count > 0 ? left[0] : -1;
        }

        void RefreshBanVote(CrittersGameEngine e)
        {
            int voter = BanVoter(e);
            int voted = e.Players.Count - e.SeatsToBanVote.Count;
            bool mine = voter >= 0;
            string round = e.BanRound > 0 ? " (revote: only the tied factions are left, and another tie bans one of them at random)" : "";
            _title.text = mine ? $"{e.Players[voter].DisplayName}, vote to ban a faction" : "Waiting for the ban vote";
            _sub.text = $"Draft: these 6 factions were drawn. Everyone has 1 secret ban vote; the most votes is banned{round}. " +
                        $"Then the reverse draft: {string.Join(", ", e.FactionPickOrder.Select(x => e.Players[x].DisplayName))}. {voted} of {e.Players.Count} have voted.";
            if (voter != _selectedFor) { _selected = null; _selectedFor = voter; }
            if (_selected.HasValue && !e.CanBanVote(voter, _selected.Value)) _selected = null;
            foreach (var kv in _tiles)
            {
                bool inDraft = e.DraftPool.Contains(kv.Key);
                Ui.Hide(kv.Value, !inDraft);
                bool can = mine && e.CanBanVote(voter, kv.Key);
                bool sel = _selected.HasValue && _selected.Value == kv.Key;
                bool out_ = inDraft && !e.BanCandidates.Contains(kv.Key);
                kv.Value.SetState(out_ ? "Out of the vote" : sel ? "Your ban vote" : can ? "Click to vote to ban" : null, can, out_);
                kv.Value.EnableInClassList("is-selected", sel);
            }
            if (_selectedLabel != null)
                _selectedLabel.text = !mine ? "Your vote is in. Waiting for the others." :
                                      _selected.HasValue ? $"Ban vote: {RulebookDatabase.GetAllFactions().First(f => f.Id == _selected.Value).Name}. Lock it in to cast it." :
                                      "Click the faction you want banned, then lock in your vote.";
            if (_lock != null)
            {
                Ui.Hide(_lock, !mine);
                _lock.SetEnabled(mine && _selected.HasValue);
                _lock.text = "Cast ban vote";
            }
        }

        bool Controls(int seat) => seat >= 0 && (!_ui.Session.OneSeat || _ui.Session.MySeat == seat);

        public void Refresh(CrittersGameEngine e)
        {
            if (e.IsBanVoting) { RefreshBanVote(e); return; }
            if (_lock != null) _lock.text = "Lock in";
            int picker = Picker(e);
            if (picker < 0) return;
            var who = e.Players[picker];
            bool mine = Controls(picker);
            _title.text = mine ? $"{who.DisplayName}, pick your faction" : $"{who.DisplayName} is picking a faction";
            var order = e.FactionPickOrder.Select(s => e.Players[s].DisplayName);
            _sub.text = $"Pick order (reverse turn order): {string.Join(", ", order)}. Each faction can be picked once.";
            if (picker != _selectedFor) { _selected = null; _selectedFor = picker; }   // a new player is picking
            if (_selected.HasValue && !e.CanPickFaction(picker, _selected.Value)) _selected = null;
            if (e.DraftMode && e.DraftPool.Count > 0)
                _sub.text = $"Reverse draft from the factions left ({(e.BannedFaction.HasValue ? RulebookDatabase.GetAllFactions().First(f => f.Id == e.BannedFaction.Value).Name + " was banned" : "")}). Pick order: {string.Join(", ", order)}.";
            foreach (var kv in _tiles)
            {
                Ui.Hide(kv.Value, e.DraftMode && e.DraftPool.Count > 0 && !e.DraftPool.Contains(kv.Key));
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
            if (e.IsBanVoting)
            {
                if (picker < 0 || !e.CanBanVote(picker, tile.Faction.Id)) return;
                _selected = tile.Faction.Id; _selectedFor = picker;
                Refresh(e);
                return;
            }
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
            if (e.IsBanVoting)
            {
                if (picker < 0 || !e.CanBanVote(picker, _selected.Value)) return;
                var b = _selected.Value;
                _selected = null;
                _ui.Session.Submit(GameCommand.BanVote(b), picker);
                return;
            }
            if (!Controls(picker) || !e.CanPickFaction(picker, _selected.Value)) return;
            var f = _selected.Value;
            _selected = null;
            _ui.Session.Submit(GameCommand.PickFaction(f), picker);
        }
    }
}
