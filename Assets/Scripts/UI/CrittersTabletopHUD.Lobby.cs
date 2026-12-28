using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Multiplayer;
using CrittersOfCalamity.Visuals;

namespace CrittersOfCalamity.UI
{
    /// <summary>
    /// Main menu and pre-game lobby: play on one computer (2-4 players), host an online game (2-4 players,
    /// friends join with a code), or join a friend's game. Each player picks a different faction, then the
    /// host starts the match.
    /// </summary>
    public partial class CrittersTabletopHUD
    {
        private GameObject _mainMenuRoot;
        private GameObject _menuView;
        private GameObject _titleView;
        private bool _onTitle = true;
        private readonly System.Collections.Generic.Dictionary<string, GameObject> _playPanels = new System.Collections.Generic.Dictionary<string, GameObject>();
        private readonly System.Collections.Generic.Dictionary<string, Button> _playMenuButtons = new System.Collections.Generic.Dictionary<string, Button>();
        private GameObject _lobbyView;
        private InputField _playerNameInput;
        private InputField _menuJoinCodeInput;
        private Text _menuStatusText;
        private Text _lobbyTitleText;
        private Text _lobbyCodeText;
        private Text _lobbyStartHintText;
        private Transform _lobbySeatsRoot;
        private Button _lobbyStartButton;

        private void BuildMainMenu(Transform canvasParent)
        {
            var root = CreatePanel(canvasParent, "MainMenu",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                new Color(0.06f, 0.08f, 0.11f, 0.97f));
            _mainMenuRoot = root.gameObject;

            // the title in the HUD's heavy display face: relic gold, carved with a dark outline and a soft drop shadow
            var titleText = CreateText(root, "Title", "Critters of Calamity", 78, TextAnchor.MiddleCenter,
                new Vector2(0.1f, 0.80f), new Vector2(0.9f, 0.96f), Vector2.zero, Vector2.zero, Palette.FromHex("#F4DFA2"));
            titleText.font = RuinTheme.Heading;
            titleText.fontStyle = FontStyle.Normal;
            var tOut = titleText.gameObject.AddComponent<Outline>();
            tOut.effectColor = RuinTheme.Outline; tOut.effectDistance = new Vector2(2.5f, -2.5f);
            var tSh = titleText.gameObject.AddComponent<Shadow>();
            tSh.effectColor = new Color(0f, 0f, 0f, 0.75f); tSh.effectDistance = new Vector2(4f, -6f);
            var sub = CreateText(root, "Subtitle", "The ruins of Ananke are waking. Gather your warband.", 20, TextAnchor.MiddleCenter,
                new Vector2(0.2f, 0.765f), new Vector2(0.8f, 0.815f), Vector2.zero, Vector2.zero, Palette.FromHex("#E2D8BF"));
            sub.font = RuinTheme.Body;
            var sOut = sub.gameObject.AddComponent<Outline>();
            sOut.effectColor = new Color(0f, 0f, 0f, 0.85f); sOut.effectDistance = new Vector2(1.5f, -1.5f);
            CreateText(root, "Version", $"Version {Application.version}", 13, TextAnchor.LowerRight,
                new Vector2(0.75f, 0.005f), new Vector2(0.995f, 0.04f), Vector2.zero, Vector2.zero, Palette.UITextMuted);

            _menuStatusText = CreateText(root, "Status", "", 16, TextAnchor.MiddleCenter,
                new Vector2(0.1f, 0.03f), new Vector2(0.9f, 0.09f), Vector2.zero, Vector2.zero, Palette.ParchmentMap);

            // ----- TITLE VIEW: the game's art, Play, Settings, Quit -----
            var titleArt = Resources.Load<Texture2D>("TitleArt");
            Debug.Log(titleArt != null ? $"[Menu] Title art {titleArt.width}x{titleArt.height}" : "[Menu] No title art found.");
            if (titleArt != null)
            {
                var artGo = new GameObject("TitleArt");
                artGo.transform.SetParent(root, false);
                artGo.transform.SetAsFirstSibling();
                var artRt = artGo.AddComponent<RectTransform>();
                artRt.anchorMin = Vector2.zero; artRt.anchorMax = Vector2.one;
                artRt.offsetMin = artRt.offsetMax = Vector2.zero;
                var raw = artGo.AddComponent<RawImage>();
                raw.texture = titleArt;
                raw.color = new Color(1f, 1f, 1f, 0.92f);   // the key art is the picture; a vignette keeps the text readable
                raw.raycastTarget = false;
                var fit = artGo.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = (float)titleArt.width / titleArt.height;
            }
            if (titleArt != null)
            {
                // moss-dark vignette top and bottom, as the HUD's scrims do, so the title and buttons sit on shade
                foreach (var (lo, hi, top) in new[] { (0.70f, 1f, true), (0f, 0.30f, false) })
                {
                    var v = new GameObject(top ? "VignetteTop" : "VignetteBottom", typeof(RectTransform), typeof(RawImage));
                    v.transform.SetParent(root, false);
                    v.transform.SetSiblingIndex(1);
                    var vrt = (RectTransform)v.transform;
                    vrt.anchorMin = new Vector2(0f, lo); vrt.anchorMax = new Vector2(1f, hi); vrt.offsetMin = vrt.offsetMax = Vector2.zero;
                    var tex = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                    for (int y = 0; y < 32; y++)
                    {
                        float k = y / 31f; if (!top) k = 1f - k;
                        tex.SetPixel(0, y, new Color(0.055f, 0.094f, 0.063f, 0.85f * k * k));
                    }
                    tex.Apply();
                    var ri = v.GetComponent<RawImage>(); ri.texture = tex; ri.raycastTarget = false;
                }
            }
            var title = CreatePanel(root, "TitleView", new Vector2(0.38f, 0.07f), new Vector2(0.62f, 0.52f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.08f, 0.12f, 0.09f, 0.90f));
            _titleView = title.gameObject;
            RuinTheme.MakeWindow(title, moss: true, draggable: false);   // the carved stone and moss frame of the HUD's windows
            System.Action openPlay = () =>
            {
                if (ToolkitOn) { HideMainMenu(); _toolkit.OpenLobby(); return; }   // the toolkit lobby: create, join, faction grid
                _onTitle = false; ShowPlayPanel("local"); RefreshMainMenu();
            };
            CreateButton(title, "BtnPlay", "PLAY", new Vector2(0.10f, 0.70f), new Vector2(0.90f, 0.92f),
                Palette.UIButtonWarm, () => { _mpManager.PendingAllAtOnce = false; openPlay(); });
            SetFontSize(title.Find("BtnPlay").GetComponentInChildren<Text>(), 30);
            RuinTheme.SetButtonFace(title.Find("BtnPlay").GetComponent<Button>(), RuinTheme.ButtonGoldSprite);
            title.Find("BtnPlay").GetComponentInChildren<Text>().font = RuinTheme.Heading;
            title.Find("BtnPlay").GetComponentInChildren<Text>().color = Palette.FromHex("#2A1D08");
            // Experimental: All At Once (Seas of Calamity's round: develop together, then 1 action each in turn)
            CreateButton(title, "BtnAllAtOnce", "All At Once (experimental)", new Vector2(0.10f, 0.50f), new Vector2(0.90f, 0.66f),
                Palette.FromHex("#2E6B6B"), () => { _mpManager.PendingAllAtOnce = true; openPlay(); });
            SetFontSize(title.Find("BtnAllAtOnce").GetComponentInChildren<Text>(), 19);
            CreateButton(title, "BtnTitleSettings", "Settings", new Vector2(0.10f, 0.29f), new Vector2(0.90f, 0.45f),
                Palette.FromHex("#3A4B63"), () => OpenSettings());
            CreateButton(title, "BtnTitleQuit", "Quit Game", new Vector2(0.10f, 0.08f), new Vector2(0.90f, 0.24f),
                Palette.FromHex("#5A2A2A"), () => Application.Quit());

            // ----- PLAY VIEW: choose how to play (left), details (right) -----
            var menu = CreatePanel(root, "MenuView", new Vector2(0.18f, 0.08f), new Vector2(0.82f, 0.75f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.08f, 0.12f, 0.09f, 0.95f));
            _menuView = menu.gameObject;
            RuinTheme.MakeWindow(menu, moss: true, draggable: false);

            CreateText(menu, "NameLabel", "Your name", 16, TextAnchor.MiddleLeft,
                new Vector2(0.03f, 0.89f), new Vector2(0.14f, 0.97f), Vector2.zero, Vector2.zero, Color.white);
            _playerNameInput = CreateInputField(menu, "NameInput", "Player", "Type your name",
                new Vector2(0.14f, 0.89f), new Vector2(0.34f, 0.97f));
            _playerNameInput.characterLimit = 20;

            string[] keys = { "local", "host", "join", "load", "rules", "notes" };
            string[] labels = { "Play on this computer", "Host an online game", "Join a friend's game", "Load a saved game", "Rulebook", "Patch notes" };
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                float top = 0.86f - i * 0.105f;
                var b = CreateButton(menu, $"BtnPlay_{key}", labels[i], new Vector2(0.03f, top - 0.09f), new Vector2(0.34f, top),
                    Palette.FromHex("#3A4B63"), () => ShowPlayPanel(key));
                SetFontSize(b.GetComponentInChildren<Text>(), 18);
                _playMenuButtons[key] = b;
            }
            CreateButton(menu, "BtnPlayBack", "Back", new Vector2(0.03f, 0.03f), new Vector2(0.34f, 0.12f),
                Palette.FromHex("#5A2A2A"), () => { _onTitle = true; RefreshMainMenu(); });

            // Right side: one panel per option
            RectTransform Panel(string key)
            {
                var pr = CreatePanel(menu, $"Panel_{key}", new Vector2(0.37f, 0.03f), new Vector2(0.97f, 0.97f),
                    new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.13f, 0.16f, 0.21f, 1f));
                _playPanels[key] = pr.gameObject;
                return pr;
            }

            var local = Panel("local");
            var t_LocalTitle = CreateText(local, "LocalTitle", "Play on this computer", 22, TextAnchor.MiddleLeft,
                new Vector2(0.05f, 0.85f), new Vector2(0.95f, 0.95f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            t_LocalTitle.font = RuinTheme.Display; SetFontSize(t_LocalTitle, 28);
            CreateText(local, "LocalBody", "Everyone takes turns at this screen. Pick how many players:", 16, TextAnchor.UpperLeft,
                new Vector2(0.05f, 0.62f), new Vector2(0.95f, 0.83f), Vector2.zero, Vector2.zero, Palette.ParchmentMap);
            for (int n = 2; n <= 4; n++)
            {
                int count = n;
                float x = 0.05f + (n - 2) * 0.31f;
                CreateButton(local, $"BtnLocal{n}", $"{n} Players", new Vector2(x, 0.42f), new Vector2(x + 0.28f, 0.58f),
                    Palette.FromHex("#3A6B8C"), () =>
                    {
                        _mpManager.SetLocalName(_playerNameInput.text);
                        _mpManager.StartLocalLobby(count);
                    });
            }

            var host = Panel("host");
            var t_HostTitle = CreateText(host, "HostTitle", "Host an online game", 22, TextAnchor.MiddleLeft,
                new Vector2(0.05f, 0.85f), new Vector2(0.95f, 0.95f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            t_HostTitle.font = RuinTheme.Display; SetFontSize(t_HostTitle, 28);
            CreateText(host, "HostBody", "You get a join code to send your friends. Pick how many players in total:", 16, TextAnchor.UpperLeft,
                new Vector2(0.05f, 0.62f), new Vector2(0.95f, 0.83f), Vector2.zero, Vector2.zero, Palette.ParchmentMap);
            for (int n = 2; n <= 4; n++)
            {
                int count = n;
                float x = 0.05f + (n - 2) * 0.31f;
                CreateButton(host, $"BtnHost{n}", $"Host for {n}", new Vector2(x, 0.42f), new Vector2(x + 0.28f, 0.58f),
                    Palette.FromHex("#2E7D5B"), async () =>
                    {
                        _mpManager.SetLocalName(_playerNameInput.text);
                        await _mpManager.HostOnlineAsync(count);
                    });
            }

            var join = Panel("join");
            var t_JoinTitle = CreateText(join, "JoinTitle", "Join a friend's game", 22, TextAnchor.MiddleLeft,
                new Vector2(0.05f, 0.85f), new Vector2(0.95f, 0.95f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            t_JoinTitle.font = RuinTheme.Display; SetFontSize(t_JoinTitle, 28);
            CreateText(join, "JoinBody", "Type the join code your friend sent you:", 16, TextAnchor.UpperLeft,
                new Vector2(0.05f, 0.62f), new Vector2(0.95f, 0.83f), Vector2.zero, Vector2.zero, Palette.ParchmentMap);
            _menuJoinCodeInput = CreateInputField(join, "JoinCodeInput", "", "Join code",
                new Vector2(0.05f, 0.42f), new Vector2(0.62f, 0.58f));
            _menuJoinCodeInput.characterLimit = 12;
            CreateButton(join, "BtnJoin", "Join", new Vector2(0.66f, 0.42f), new Vector2(0.95f, 0.58f),
                Palette.FromHex("#3A6B8C"), async () =>
                {
                    _mpManager.SetLocalName(_playerNameInput.text);
                    await _mpManager.JoinOnlineAsync(_menuJoinCodeInput.text);
                });

            var notes = Panel("notes");
            var t_NotesTitle = CreateText(notes, "NotesTitle", "Patch notes", 22, TextAnchor.MiddleLeft,
                new Vector2(0.05f, 0.88f), new Vector2(0.95f, 0.97f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            t_NotesTitle.font = RuinTheme.Display; SetFontSize(t_NotesTitle, 28);
            var notesAsset = Resources.Load<TextAsset>("PatchNotes");
            var notesPage = KitImage(notes, "NotesPage", "kit_plate", 26f, new Vector2(0.02f, 0.02f), new Vector2(0.98f, 0.875f), Color.white, 1.4f);
            CreateScrollingTextBlocks(notesPage.rectTransform, "PatchNotes", new Vector2(0.02f, 0.02f), new Vector2(0.98f, 0.98f), 16, InkText,
                notesAsset == null ? new List<string> { "No patch notes found." } : PatchNoteBlocks(notesAsset.text));

            // Saved games: play one here, or host it online so everyone rejoins their old seat
            var load = Panel("load");
            var t_LoadTitle = CreateText(load, "LoadTitle", "Load a saved game", 22, TextAnchor.MiddleLeft,
                new Vector2(0.05f, 0.88f), new Vector2(0.95f, 0.97f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            t_LoadTitle.font = RuinTheme.Display; SetFontSize(t_LoadTitle, 28);
            CreateText(load, "LoadBody", "The host saves from Settings during a game. Online, players get their old seat back by joining with the same name.", 14, TextAnchor.UpperLeft,
                new Vector2(0.05f, 0.78f), new Vector2(0.95f, 0.87f), Vector2.zero, Vector2.zero, Palette.ParchmentMap);
            _savesListRoot = BuildScrollList(load, new Vector2(0.03f, 0.03f), new Vector2(0.97f, 0.77f));

            // The rulebook: the basics on a few short pages, then a page for every faction
            var rules = Panel("rules");
            var t_RulesTitle = CreateText(rules, "RulesTitle", "Rulebook", 22, TextAnchor.MiddleLeft,
                new Vector2(0.05f, 0.85f), new Vector2(0.95f, 0.95f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            t_RulesTitle.font = RuinTheme.Display; SetFontSize(t_RulesTitle, 28);
            CreateText(rules, "RulesBody",
                "The game sets up the board, deals the turn order and works out every battle for you, so the rulebook is short: " +
                "how to win, what you do on a turn, moving, battles, looting, cards, and removing pieces. Then one page per faction: " +
                "what it's like, how it wins, and a whole turn walked through phase by phase.\n\n" +
                "In a game, the open book button in the top bar shows your faction sheet, the factions at the table, the relics and the rules.", 16, TextAnchor.UpperLeft,
                new Vector2(0.05f, 0.40f), new Vector2(0.95f, 0.83f), Vector2.zero, Vector2.zero, Palette.ParchmentMap);
            CreateButton(rules, "BtnOpenRulebook", "Open the rulebook", new Vector2(0.25f, 0.18f), new Vector2(0.75f, 0.34f),
                Palette.UIButtonWarm, () => { if (!_infoModal.activeSelf) ToggleInfoModal(); });

            ShowPlayPanel("local");

            // ----- LOBBY VIEW -----
            var lobby = CreatePanel(root, "LobbyView", new Vector2(0.20f, 0.12f), new Vector2(0.80f, 0.82f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.10f, 0.13f, 0.18f, 0.95f));
            _lobbyView = lobby.gameObject;

            _lobbyTitleText = CreateText(lobby, "LobbyTitle", "Game lobby", 24, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0.89f), new Vector2(0.60f, 0.97f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);

            _lobbyTitleText.font = RuinTheme.Display;
            _lobbyCodeText = CreateText(lobby, "LobbyCode", "", 22, TextAnchor.MiddleRight,
                new Vector2(0.50f, 0.89f), new Vector2(0.96f, 0.97f), Vector2.zero, Vector2.zero, Color.white);

            var seatsGo = new GameObject("Seats");
            seatsGo.transform.SetParent(lobby, false);
            var seatsRt = seatsGo.AddComponent<RectTransform>();
            seatsRt.anchorMin = new Vector2(0.04f, 0.20f);
            seatsRt.anchorMax = new Vector2(0.96f, 0.87f);
            seatsRt.offsetMin = Vector2.zero;
            seatsRt.offsetMax = Vector2.zero;
            var seatsLayout = seatsGo.AddComponent<VerticalLayoutGroup>();
            seatsLayout.spacing = 8f;
            seatsLayout.childControlHeight = true;
            seatsLayout.childControlWidth = true;
            seatsLayout.childForceExpandHeight = false;
            seatsLayout.childForceExpandWidth = true;
            _lobbySeatsRoot = seatsGo.transform;

            _lobbyStartHintText = CreateText(lobby, "StartHint", "", 15, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0.04f), new Vector2(0.50f, 0.16f), Vector2.zero, Vector2.zero, Palette.ParchmentMap);
            _lobbyStartButton = CreateButton(lobby, "BtnStart", "Start Game", new Vector2(0.52f, 0.04f), new Vector2(0.76f, 0.16f),
                Palette.UIButtonWarm, () => _mpManager.StartMatch());
            CreateButton(lobby, "BtnLeaveLobby", "Back", new Vector2(0.78f, 0.04f), new Vector2(0.96f, 0.16f),
                RuinTheme.Ember, async () => await _mpManager.LeaveAsync());

            _lobbyView.SetActive(false);
        }

        private void ShowMainMenu()
        {
            if (_mainMenuRoot == null) return;
            _mainMenuRoot.SetActive(true);
            _mainMenuRoot.transform.SetAsLastSibling();
            RefreshMainMenu();
        }

        private void HideMainMenu()
        {
            if (_mainMenuRoot != null) _mainMenuRoot.SetActive(false);
        }

        private void RefreshMainMenu()
        {
            if (_mainMenuRoot == null || _mpManager == null) return;
            if (_mpManager.InMatch)
            {
                _mainMenuRoot.SetActive(false);
                return;
            }

            bool inLobby = _mpManager.Mode != SessionMode.Menu;
            if (ToolkitOn && inLobby) { _mainMenuRoot.SetActive(false); return; }   // the toolkit lobby shows the seats
            _titleView.SetActive(!inLobby && _onTitle);
            _menuView.SetActive(!inLobby && !_onTitle);
            _lobbyView.SetActive(inLobby);
            _menuStatusText.text = _mpManager.IsBusy ? _mpManager.StatusMessage + " ..." : _mpManager.StatusMessage;
            if (!inLobby) return;

            var lobby = _mpManager.Lobby;
            _lobbyTitleText.text = _mpManager.Mode == SessionMode.Local
                ? $"LOCAL GAME ({lobby.MaxSeats} PLAYERS)"
                : $"ONLINE GAME ({lobby.Seats.Count}/{lobby.MaxSeats} JOINED)";
            _lobbyCodeText.text = _mpManager.IsOnline && !string.IsNullOrEmpty(lobby.Code)
                ? $"Join code: <b>{lobby.Code}</b>"
                : "";

            foreach (Transform child in _lobbySeatsRoot) Destroy(child.gameObject);

            for (int seatIdx = 0; seatIdx < lobby.MaxSeats; seatIdx++)
            {
                var seat = lobby.Seats.FirstOrDefault(s => s.Seat == seatIdx);
                BuildSeatRow(seatIdx, seat);
            }

            bool canStart = _mpManager.CanStartMatch(out var reason);
            _lobbyStartButton.gameObject.SetActive(_mpManager.Mode != SessionMode.Client);
            _lobbyStartButton.interactable = canStart;
            _lobbyStartHintText.text = (canStart ? "Everyone's here." : reason) +
                "\nOnce the game starts, the game deals a random turn order. The last player picks a faction first.";
        }

        /// <summary>Shows one option of the Play menu on the right and highlights its button.</summary>
        private Transform _savesListRoot;

        private void ShowPlayPanel(string key)
        {
            foreach (var kv in _playPanels) kv.Value.SetActive(kv.Key == key);
            if (key == "load") RefreshSavesList();
            foreach (var kv in _playMenuButtons)
                kv.Value.GetComponent<Image>().color = kv.Key == key ? Palette.UIButtonWarm : Palette.UIPanelMid;
        }

        /// <summary>Lists every save on this computer with Play here, Host online and Delete.</summary>
        private void RefreshSavesList()
        {
            if (_savesListRoot == null) return;
            foreach (Transform c in _savesListRoot) Destroy(c.gameObject);
            var saves = CrittersMultiplayerSessionManager.ListSaves();
            if (saves.Count == 0)
            {
                var t = CreateText(_savesListRoot, "None", "No saved games yet.", 15, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(10f, 0f), Vector2.zero, Palette.ParchmentMap);
                t.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;
                return;
            }
            foreach (var entry in saves)
            {
                var e = entry;
                var row = CreatePanel(_savesListRoot, "Save", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Palette.UIPanelMid);
                row.gameObject.AddComponent<LayoutElement>().preferredHeight = 92f;
                string when = e.SavedAt.ToLocalTime().ToString("ddd d MMM, h:mm tt");
                CreateText(row, "Info", $"<b>{when}</b>  ({(e.Data.Online ? "online" : "this computer")})\n<size=13>{e.Data.Summary}</size>", 14, TextAnchor.UpperLeft,
                    new Vector2(0.02f, 0.05f), new Vector2(0.60f, 0.95f), Vector2.zero, Vector2.zero, Palette.ParchmentMap);
                CreateButton(row, "BtnHere", "Play here", new Vector2(0.62f, 0.52f), new Vector2(0.80f, 0.92f), RuinTheme.DeepForest, () =>
                {
                    _mpManager.SetLocalName(_playerNameInput.text);
                    _mpManager.LoadLocalGame(e.Data);
                });
                CreateButton(row, "BtnHost", "Host online", new Vector2(0.81f, 0.52f), new Vector2(0.98f, 0.92f), Palette.UIButtonWarm, async () =>
                {
                    _mpManager.SetLocalName(_playerNameInput.text);
                    await _mpManager.HostSavedGameAsync(e.Data);
                });
                CreateButton(row, "BtnDelete", "Delete", new Vector2(0.81f, 0.08f), new Vector2(0.98f, 0.46f), RuinTheme.Ember, () =>
                    ShowConfirm("Delete this save?", "It can't be brought back.", () => { CrittersMultiplayerSessionManager.DeleteSave(e.Path); RefreshSavesList(); }, "Delete", "Keep it"));
            }
        }

        /// <summary>The patch notes as one text block per version (one Text can't hold them all).</summary>
        private static List<string> PatchNoteBlocks(string raw)
        {
            var blocks = new List<string>();
            var cur = new System.Text.StringBuilder();
            foreach (var line in raw.Replace("\r", "").Split('\n'))
            {
                if (line.Trim().StartsWith("Version ") && cur.Length > 0) { blocks.Add(FormatPatchNotes(cur.ToString()).TrimEnd()); cur.Clear(); }
                cur.AppendLine(line);
            }
            if (cur.Length > 0) blocks.Add(FormatPatchNotes(cur.ToString()).TrimEnd());
            return blocks;
        }

        /// <summary>"Version x" lines become gold headers and every other line a bullet.</summary>
        private static string FormatPatchNotes(string raw)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var line in raw.Replace("\r", "").Split('\n'))
            {
                var t = line.Trim();
                if (t.Length == 0) { sb.AppendLine(); continue; }
                if (t.StartsWith("Version ")) sb.AppendLine($"<size=22><b><color=#7A2416>{t}</color></b></size>");
                else sb.AppendLine($"   •  {t}");
            }
            return sb.ToString();
        }

        private void BuildSeatRow(int seatIdx, LobbySeat seat)
        {
            var rowGo = new GameObject($"Seat_{seatIdx}");
            rowGo.transform.SetParent(_lobbySeatsRoot, false);
            var rowRt = rowGo.AddComponent<RectTransform>();
            var rowImg = rowGo.AddComponent<Image>();
            var le = rowGo.AddComponent<LayoutElement>();
            le.preferredHeight = 70f;

            if (seat == null)
            {
                rowImg.color = new Color(0.14f, 0.16f, 0.20f, 0.9f);
                CreateText(rowRt, "Empty", $"Seat {seatIdx + 1}: waiting for a player to join...", 16, TextAnchor.MiddleLeft,
                    new Vector2(0.03f, 0f), new Vector2(0.97f, 1f), Vector2.zero, Vector2.zero, new Color(0.7f, 0.7f, 0.7f));
                return;
            }

            rowImg.color = new Color(0.20f, 0.24f, 0.30f, 0.95f);
            string you = _mpManager.IsOnline && seat.Seat == _mpManager.LocalSeat ? " (you)" : "";
            string offline = seat.Connected ? "" : " [disconnected]";

            if (_mpManager.Mode == SessionMode.Local)
            {
                CreateText(rowRt, "SeatLabel", $"Seat {seatIdx + 1}", 16, TextAnchor.MiddleLeft,
                    new Vector2(0.03f, 0f), new Vector2(0.16f, 1f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
                var nameInput = CreateInputField(rowRt, "SeatName", seat.Name, $"Player {seatIdx + 1}",
                    new Vector2(0.17f, 0.18f), new Vector2(0.60f, 0.82f));
                nameInput.characterLimit = 20;
                int captured = seatIdx;
                nameInput.onEndEdit.AddListener(v => _mpManager.RenameLocalSeat(captured, v));
            }
            else
            {
                CreateText(rowRt, "SeatName", $"Seat {seatIdx + 1}: <b>{seat.Name}</b>{you}{offline}", 18, TextAnchor.MiddleLeft,
                    new Vector2(0.03f, 0f), new Vector2(0.97f, 1f), Vector2.zero, Vector2.zero, Color.white);
            }
        }

        private InputField CreateInputField(Transform parent, string name, string value, string placeholder, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = new Color(0.18f, 0.22f, 0.28f, 1f);
            var input = go.AddComponent<InputField>();
            var text = CreateText(go.transform, "Text", "", 16, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one,
                new Vector2(8f, 2f), new Vector2(-8f, -2f), Color.white);
            text.supportRichText = false;
            var ph = CreateText(go.transform, "Placeholder", placeholder, 16, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one,
                new Vector2(8f, 2f), new Vector2(-8f, -2f), new Color(1f, 1f, 1f, 0.35f));
            ph.fontStyle = FontStyle.Italic;
            input.textComponent = text;
            input.placeholder = ph;
            input.targetGraphic = img;
            input.text = value ?? "";
            return input;
        }
    }
}
