using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using CrittersOfCalamity.Visuals;

namespace CrittersOfCalamity.UI
{
    /// <summary>
    /// Settings window (main menu and top bar): screen resolution, display mode, board animation speed and the frame rate cap.
    /// The choice is also written to %LOCALAPPDATA%\CrittersOfCalamity\display.txt, which the launcher reads,
    /// so the launcher and the game always agree on how the game starts.
    /// </summary>
    public partial class CrittersTabletopHUD
    {
        private GameObject _settingsRoot;
        private Text _settingsResText;
        private Text _settingsInfoText;
        private readonly Button[] _settingsModeButtons = new Button[3];
        private readonly Button[] _settingsAnimButtons = new Button[4];
        private readonly Button[] _settingsFpsButtons = new Button[4];
        private List<Vector2Int> _settingsResolutions = new List<Vector2Int>();
        private int _settingsResIndex;
        private int _settingsMode;           // 0 = Fullscreen (borderless), 1 = Exclusive fullscreen, 2 = Windowed
        private Coroutine _settingsRevert;
        private GameObject _settingsPlayersPanel;
        private Button _settingsSaveButton;
        private Text _settingsPlayersText;
        private RectTransform _settingsWindow, _settingsDisplayArea, _settingsAnimArea, _settingsFpsArea;

        /// <summary>A transparent strip of the settings window: 'top' pixels down from its top edge, 'height' tall.</summary>
        private static RectTransform Area(Transform parent, string name, float top, float height)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -top); rt.sizeDelta = new Vector2(0f, height);
            return rt;
        }

        private static readonly string[] DisplayModeNames = { "Fullscreen", "Exclusive fullscreen", "Windowed" };
        private static readonly string[] DisplayModeKeys = { "borderless", "exclusive", "windowed" };

        /// <summary>The settings file shared with the launcher: "width height mode".</summary>
        public static string DisplaySettingsPath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrittersOfCalamity", "display.txt");

        private static FullScreenMode ToUnityMode(int mode) =>
            mode == 1 ? FullScreenMode.ExclusiveFullScreen : mode == 2 ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;

        private static int FromUnityMode(FullScreenMode m) =>
            m == FullScreenMode.ExclusiveFullScreen ? 1 : (m == FullScreenMode.Windowed || m == FullScreenMode.MaximizedWindow) ? 2 : 0;

        private void BuildSettingsWindow()
        {
            if (_settingsRoot != null) return;

            // Its own canvas on top of everything, so it works from the main menu and during a game.
            var canvasGo = new GameObject("Settings_Canvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            _settingsRoot = canvasGo;

            // Dim the screen behind the window and block clicks
            var shade = CreatePanel(canvasGo.transform, "Shade", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.75f));

            // One window: the header, then (in a game) who is playing and the Save / Leave buttons, then the display settings.
            var win = CreatePanel(shade, "SettingsWindow", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(800f, 1050f), RuinTheme.Panel);
            _settingsWindow = win;

            var head = Area(win, "Header", 26f, 64f);
            CreateText(head, "Title", "SETTINGS", 28, TextAnchor.MiddleLeft,
                new Vector2(0.05f, 0f), new Vector2(0.70f, 1f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            CreateButton(head, "BtnCloseSettings", "Close", new Vector2(0.76f, 0.08f), new Vector2(0.95f, 0.92f),
                RuinTheme.Ember, () => _settingsRoot.SetActive(false));

            // In a game: who is playing which faction, with Save Game and Leave Game
            var players = Area(win, "PlayersSection", 100f, 210f);
            _settingsPlayersPanel = players.gameObject;
            var plBox = CreatePanel(players, "PlayersBox", new Vector2(0.05f, 0f), new Vector2(0.95f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, RuinTheme.PanelRaised);
            _settingsPlayersText = CreateText(plBox, "Players", "", 17, TextAnchor.UpperLeft, new Vector2(0.04f, 0.06f), new Vector2(0.70f, 0.94f),
                Vector2.zero, Vector2.zero, RuinTheme.Cream);
            _settingsSaveButton = CreateButton(plBox, "BtnSaveGame", "Save Game", new Vector2(0.73f, 0.55f), new Vector2(0.96f, 0.90f), RuinTheme.DeepForest,
                () =>
                {
                    string msg = _mpManager.SaveCurrentGame();
                    _settingsRoot.SetActive(false);
                    OnEngineAnnouncement("Save game", msg);
                });
            CreateButton(plBox, "BtnLeaveGame", "Leave Game", new Vector2(0.73f, 0.10f), new Vector2(0.96f, 0.45f), RuinTheme.Ember,
                () =>
                {
                    _settingsRoot.SetActive(false);   // the confirm box lives on the game's canvas, under this window
                    ShowConfirm("Leave the game?",
                        _mpManager.IsOnline ? "You'll drop out of this online match." : "This game will end and you'll go back to the main menu.",
                        async () => await _mpManager.LeaveAsync());
                });

            var disp = Area(win, "DisplaySection", 330f, 500f);
            _settingsDisplayArea = disp;

            // Display mode
            CreateText(disp, "ModeLabel", "Display mode", 19, TextAnchor.MiddleLeft,
                new Vector2(0.05f, 0.90f), new Vector2(0.95f, 1.0f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            for (int i = 0; i < 3; i++)
            {
                int m = i;
                float x = 0.05f + i * 0.305f;
                _settingsModeButtons[i] = CreateButton(disp, $"BtnMode{i}", DisplayModeNames[i], new Vector2(x, 0.76f), new Vector2(x + 0.29f, 0.88f),
                    Palette.UIPanelMid, () => { _settingsMode = m; RefreshSettingsWindow(); });
            }

            // Resolution: arrows cycle through the sizes this screen supports
            CreateText(disp, "ResLabel", "Resolution", 19, TextAnchor.MiddleLeft,
                new Vector2(0.05f, 0.63f), new Vector2(0.95f, 0.73f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            CreateButton(disp, "BtnResPrev", "<", new Vector2(0.05f, 0.50f), new Vector2(0.17f, 0.62f), Palette.UIButtonBlue,
                () => { _settingsResIndex = Mathf.Max(0, _settingsResIndex - 1); RefreshSettingsWindow(); });
            var resBg = CreatePanel(disp, "ResBox", new Vector2(0.19f, 0.50f), new Vector2(0.81f, 0.62f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, RuinTheme.PanelRaised);
            _settingsResText = CreateText(resBg, "ResValue", "", 20, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, RuinTheme.Cream);
            CreateButton(disp, "BtnResNext", ">", new Vector2(0.83f, 0.50f), new Vector2(0.95f, 0.62f), Palette.UIButtonBlue,
                () => { _settingsResIndex = Mathf.Min(_settingsResolutions.Count - 1, _settingsResIndex + 1); RefreshSettingsWindow(); });

            _settingsInfoText = CreateText(disp, "Info", "", 15, TextAnchor.UpperLeft,
                new Vector2(0.05f, 0.33f), new Vector2(0.95f, 0.48f), Vector2.zero, Vector2.zero, RuinTheme.Muted);

            CreateButton(disp, "BtnMatchScreen", "Match my screen", new Vector2(0.05f, 0.19f), new Vector2(0.45f, 0.31f),
                Palette.UIPanelMid, () =>
                {
                    var native = NativeResolution();
                    _settingsResIndex = Mathf.Max(0, _settingsResolutions.FindIndex(r => r == native));
                    _settingsMode = 0;
                    RefreshSettingsWindow();
                });
            CreateButton(disp, "BtnApplySettings", "Apply", new Vector2(0.55f, 0.19f), new Vector2(0.95f, 0.31f),
                Palette.FromHex("#2F7A3E"), ApplySettings);

            // Board animations: units walking, fighting, looting and stepping out of buildings
            var animArea = Area(win, "AnimSection", 850f, 90f);
            _settingsAnimArea = animArea;
            CreateText(animArea, "AnimLabel", "Board animations", 19, TextAnchor.MiddleLeft,
                new Vector2(0.05f, 0.55f), new Vector2(0.95f, 1.0f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            for (int i = 0; i < 4; i++)
            {
                int lvl = i;
                float x = 0.05f + i * 0.23f;
                _settingsAnimButtons[i] = CreateButton(animArea, $"BtnAnim{i}", BoardAnim.SpeedNames[i], new Vector2(x, 0.0f), new Vector2(x + 0.21f, 0.50f),
                    Palette.UIPanelMid, () => { BoardAnim.Level = lvl; RefreshSettingsWindow(); });
            }

            // Frame rate cap: fewer frames keeps the computer cooler and quieter
            var fpsArea = Area(win, "FpsSection", 945f, 90f);
            _settingsFpsArea = fpsArea;
            CreateText(fpsArea, "FpsLabel", "Frame rate (lower runs cooler)", 19, TextAnchor.MiddleLeft,
                new Vector2(0.05f, 0.55f), new Vector2(0.95f, 1.0f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            for (int i = 0; i < 4; i++)
            {
                int lvl = i;
                float x = 0.05f + i * 0.23f;
                _settingsFpsButtons[i] = CreateButton(fpsArea, $"BtnFps{i}", FrameRateLimiter.CapNames[i], new Vector2(x, 0.0f), new Vector2(x + 0.21f, 0.50f),
                    Palette.UIPanelMid, () => { FrameRateLimiter.Level = lvl; RefreshSettingsWindow(); });
            }

            _settingsRoot.SetActive(false);
        }

        /// <summary>The desktop's own resolution (what "Match my screen" picks).</summary>
        private static Vector2Int NativeResolution()
        {
            var r = Screen.currentResolution;
            return new Vector2Int(r.width, r.height);
        }

        private void OpenSettings()
        {
            BuildSettingsWindow();
            var native = NativeResolution();
            _settingsResolutions = Screen.resolutions
                .Select(r => new Vector2Int(r.width, r.height))
                .Where(r => r.x >= 800 && r.y >= 600 && r.x <= native.x && r.y <= native.y)
                .Distinct()
                .OrderBy(r => r.x * r.y).ThenBy(r => r.x)
                .ToList();
            if (!_settingsResolutions.Contains(native)) _settingsResolutions.Add(native);
            var current = new Vector2Int(Screen.width, Screen.height);
            if (!_settingsResolutions.Contains(current)) _settingsResolutions.Add(current);
            _settingsResolutions = _settingsResolutions.OrderBy(r => r.x * r.y).ThenBy(r => r.x).ToList();
            _settingsResIndex = _settingsResolutions.IndexOf(current);
            _settingsMode = FromUnityMode(Screen.fullScreenMode);
            bool inGame = _engine != null && _engine.Players.Count > 0;
            _settingsPlayersPanel.SetActive(inGame);
            // without the players section the window is shorter and the display settings move up under the header
            _settingsWindow.sizeDelta = new Vector2(800f, inGame ? 1050f : 830f);
            _settingsDisplayArea.anchoredPosition = new Vector2(0f, inGame ? -330f : -110f);
            _settingsAnimArea.anchoredPosition = new Vector2(0f, inGame ? -850f : -630f);
            _settingsFpsArea.anchoredPosition = new Vector2(0f, inGame ? -945f : -725f);
            if (_settingsSaveButton != null) _settingsSaveButton.gameObject.SetActive(inGame && _mpManager.CanSave(out _));
            if (inGame)
            {
                var sb = new System.Text.StringBuilder("<b><color=#F2B83B>PLAYERS IN THIS GAME</color></b>\n");
                for (int i = 0; i < _engine.Players.Count; i++)
                {
                    var pl = _engine.Players[i];
                    string you = _mpManager.IsOnline && i == _mpManager.LocalSeat ? " (you)" : "";
                    string fac = pl.Faction != null ? $"<color=#{ColorUtility.ToHtmlStringRGB(pl.Faction.AccentColor * 0.6f + Color.white * 0.4f)}>{pl.Faction.Name}</color>" : "no faction yet";
                    string auth = pl.Faction != null && !_engine.IsPreGame ? $"  ·  {pl.Authority}/30 Authority" : "";
                    sb.AppendLine($"<b>{pl.DisplayName}</b>{you}: {fac}{auth}");
                }
                _settingsPlayersText.text = sb.ToString();
            }
            _settingsRoot.SetActive(true);
            RefreshSettingsWindow();
        }

        private void RefreshSettingsWindow()
        {
            if (_settingsRoot == null) return;
            for (int i = 0; i < 3; i++)
                _settingsModeButtons[i].GetComponent<Image>().color = i == _settingsMode ? Palette.UIButtonWarm : Palette.UIPanelMid;
            for (int i = 0; i < 4; i++)
                if (_settingsAnimButtons[i] != null)
                    _settingsAnimButtons[i].GetComponent<Image>().color = i == BoardAnim.Level ? Palette.UIButtonWarm : Palette.UIPanelMid;
            for (int i = 0; i < 4; i++)
                if (_settingsFpsButtons[i] != null)
                    _settingsFpsButtons[i].GetComponent<Image>().color = i == FrameRateLimiter.Level ? Palette.UIButtonWarm : Palette.UIPanelMid;
            var r = _settingsResolutions.Count > 0 ? _settingsResolutions[Mathf.Clamp(_settingsResIndex, 0, _settingsResolutions.Count - 1)] : NativeResolution();
            var native = NativeResolution();
            _settingsResText.text = $"{r.x} x {r.y}" + (r == native ? "  (your screen)" : "");
            if (_settingsRevert == null)
                _settingsInfoText.text = $"Now: {Screen.width} x {Screen.height}, {DisplayModeNames[FromUnityMode(Screen.fullScreenMode)]}.\n" +
                    "If the game doesn't fit your screen, click \"Match my screen\" and then Apply. " +
                    "";
        }

        private void ApplySettings()
        {
            if (_settingsResolutions.Count == 0) return;
            var oldW = Screen.width; var oldH = Screen.height; var oldMode = Screen.fullScreenMode;
            var r = _settingsResolutions[Mathf.Clamp(_settingsResIndex, 0, _settingsResolutions.Count - 1)];
            Screen.SetResolution(r.x, r.y, ToUnityMode(_settingsMode));
            if (_settingsRevert != null) StopCoroutine(_settingsRevert);
            _settingsRevert = StartCoroutine(ConfirmOrRevert(oldW, oldH, oldMode, r, _settingsMode));
        }

        /// <summary>After a change, keep it only if the player clicks Keep within 15 seconds (a bad size can hide the window).</summary>
        private IEnumerator ConfirmOrRevert(int oldW, int oldH, FullScreenMode oldMode, Vector2Int r, int mode)
        {
            bool kept = false;
            var keep = CreateButton(_settingsInfoText.transform.parent, "BtnKeepSettings", "Keep these settings",
                new Vector2(0.55f, 0.33f), new Vector2(0.95f, 0.45f), Palette.UIButtonWarm, () => kept = true);
            for (float t = 15f; t > 0f && !kept; t -= Time.unscaledDeltaTime)
            {
                _settingsInfoText.text = $"Keep {r.x} x {r.y}, {DisplayModeNames[mode]}?\nGoing back in {Mathf.CeilToInt(t)} s.";
                yield return null;
            }
            Destroy(keep.gameObject);
            _settingsRevert = null;
            if (kept)
            {
                SaveDisplaySettings(r.x, r.y, mode);
            }
            else
            {
                Screen.SetResolution(oldW, oldH, oldMode);
                yield return null;
            }
            RefreshSettingsWindow();
        }

        private static void SaveDisplaySettings(int w, int h, int mode)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(DisplaySettingsPath));
                File.WriteAllText(DisplaySettingsPath, $"{w} {h} {DisplayModeKeys[mode]}");
            }
            catch (Exception e) { Debug.LogWarning("[Settings] Couldn't save display settings: " + e.Message); }
        }
    }
}
