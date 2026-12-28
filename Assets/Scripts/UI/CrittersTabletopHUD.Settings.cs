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

            // One framed window: a title line, then (in a game) the players with Save and Leave on the left, and the
            // display and performance settings on the right. Out of a game the window narrows to the right column.
            var win = CreatePanel(shade, "SettingsWindow", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1320f, 940f), RuinTheme.Panel);
            _settingsWindow = win;

            var title = CreateText(win, "Title", "Settings", 32, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0.7f, 1f), new Vector2(36f, -86f), new Vector2(0f, -24f), RuinTheme.Cream);
            title.font = RuinTheme.Display;
            var close = CreateButton(win, "BtnCloseSettings", "Close", new Vector2(1f, 1f), new Vector2(1f, 1f), RuinTheme.Ember, () => _settingsRoot.SetActive(false));
            var crt = (RectTransform)close.transform; crt.offsetMin = new Vector2(-196f, -82f); crt.offsetMax = new Vector2(-36f, -30f);

            // In a game: who is playing which faction, with Save Game and Leave Game
            var players = KitSection(win, "PlayersSection", "Players in this game", new Vector2(0.025f, 0.05f), new Vector2(0.385f, 0.86f));
            _settingsPlayersPanel = players.parent.gameObject;
            _settingsPlayersText = CreateText(players, "Players", "", 17, TextAnchor.UpperLeft, new Vector2(0f, 0.30f), new Vector2(1f, 1f), new Vector2(6f, 0f), new Vector2(-6f, -6f), RuinTheme.Cream);
            _settingsPlayersText.lineSpacing = 1.25f;
            _settingsSaveButton = CreateButton(players, "BtnSaveGame", "Save game", new Vector2(0f, 0.15f), new Vector2(1f, 0.27f), RuinTheme.DeepForest,
                () =>
                {
                    string msg = _mpManager.SaveCurrentGame();
                    _settingsRoot.SetActive(false);
                    OnEngineAnnouncement("Save game", msg);
                });
            CreateButton(players, "BtnLeaveGame", "Leave game", new Vector2(0f, 0.0f), new Vector2(1f, 0.12f), RuinTheme.Ember,
                () =>
                {
                    _settingsRoot.SetActive(false);   // the confirm box lives on the game's canvas, under this window
                    ShowConfirm("Leave the game?",
                        _mpManager.IsOnline ? "You'll drop out of this online match." : "This game will end and you'll go back to the main menu.",
                        async () => await _mpManager.LeaveAsync());
                });

            // the right column: display, then performance
            var right = KitRect(win, "RightColumn", new Vector2(0.40f, 0.05f), new Vector2(0.975f, 0.86f));
            _settingsDisplayArea = right;
            var disp = KitSection(right, "DisplaySection", "Display", new Vector2(0f, 0.50f), new Vector2(1f, 1f));
            CreateText(disp, "ModeLabel", "Window", 15, TextAnchor.MiddleLeft, new Vector2(0f, 0.86f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, RuinTheme.Muted);
            for (int i = 0; i < 3; i++)
            {
                int m = i;
                float x = i / 3f;
                _settingsModeButtons[i] = CreateButton(disp, $"BtnMode{i}", DisplayModeNames[i], new Vector2(x, 0.68f), new Vector2(x + 1f / 3f, 0.85f),
                    Palette.UIPanelMid, () => { _settingsMode = m; RefreshSettingsWindow(); });
                var brt = (RectTransform)_settingsModeButtons[i].transform; brt.offsetMin = new Vector2(i == 0 ? 0f : 4f, 0f); brt.offsetMax = new Vector2(i == 2 ? 0f : -4f, 0f);
            }
            // Resolution: arrows cycle through the sizes this screen supports
            CreateText(disp, "ResLabel", "Resolution", 15, TextAnchor.MiddleLeft, new Vector2(0f, 0.53f), new Vector2(1f, 0.66f), Vector2.zero, Vector2.zero, RuinTheme.Muted);
            CreateButton(disp, "BtnResPrev", "<", new Vector2(0f, 0.36f), new Vector2(0.12f, 0.53f), Palette.UIButtonBlue,
                () => { _settingsResIndex = Mathf.Max(0, _settingsResIndex - 1); RefreshSettingsWindow(); });
            var resPlate = KitImage(disp, "ResBox", "kit_plate", 26f, new Vector2(0.14f, 0.36f), new Vector2(0.86f, 0.53f), Color.white, 1.6f);
            _settingsResText = CreateText(resPlate.rectTransform, "ResValue", "", 20, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, InkText);
            _settingsResText.font = RuinTheme.Bold;
            CreateButton(disp, "BtnResNext", ">", new Vector2(0.88f, 0.36f), new Vector2(1f, 0.53f), Palette.UIButtonBlue,
                () => { _settingsResIndex = Mathf.Min(_settingsResolutions.Count - 1, _settingsResIndex + 1); RefreshSettingsWindow(); });
            _settingsInfoText = CreateText(disp, "Info", "", 14, TextAnchor.UpperLeft, new Vector2(0f, 0.17f), new Vector2(1f, 0.34f), Vector2.zero, Vector2.zero, RuinTheme.Muted);
            CreateButton(disp, "BtnMatchScreen", "Match my screen", new Vector2(0f, 0f), new Vector2(0.48f, 0.16f),
                Palette.UIPanelMid, () =>
                {
                    var native = NativeResolution();
                    _settingsResIndex = Mathf.Max(0, _settingsResolutions.FindIndex(r => r == native));
                    _settingsMode = 0;
                    RefreshSettingsWindow();
                });
            CreateButton(disp, "BtnApplySettings", "Apply", new Vector2(0.52f, 0f), new Vector2(1f, 0.16f), Palette.FromHex("#2F7A3E"), ApplySettings);

            // Performance: board animation speed, and the frame rate cap (fewer frames run cooler and quieter)
            var perf = KitSection(right, "PerfSection", "Performance", new Vector2(0f, 0.245f), new Vector2(1f, 0.475f));
            _settingsAnimArea = perf; _settingsFpsArea = perf;
            CreateText(perf, "AnimLabel", "Board animations", 15, TextAnchor.MiddleLeft, new Vector2(0f, 0.78f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, RuinTheme.Muted);
            for (int i = 0; i < 4; i++)
            {
                int lvl = i;
                _settingsAnimButtons[i] = CreateButton(perf, $"BtnAnim{i}", BoardAnim.SpeedNames[i], new Vector2(i / 4f, 0.50f), new Vector2((i + 1) / 4f, 0.77f),
                    Palette.UIPanelMid, () => { BoardAnim.Level = lvl; RefreshSettingsWindow(); });
                var brt = (RectTransform)_settingsAnimButtons[i].transform; brt.offsetMin = new Vector2(i == 0 ? 0f : 4f, 0f); brt.offsetMax = new Vector2(i == 3 ? 0f : -4f, 0f);
            }
            CreateText(perf, "FpsLabel", "Frame rate (lower runs cooler)", 15, TextAnchor.MiddleLeft, new Vector2(0f, 0.28f), new Vector2(1f, 0.48f), Vector2.zero, Vector2.zero, RuinTheme.Muted);
            for (int i = 0; i < 4; i++)
            {
                int lvl = i;
                _settingsFpsButtons[i] = CreateButton(perf, $"BtnFps{i}", FrameRateLimiter.CapNames[i], new Vector2(i / 4f, 0f), new Vector2((i + 1) / 4f, 0.27f),
                    Palette.UIPanelMid, () => { FrameRateLimiter.Level = lvl; RefreshSettingsWindow(); });
                var brt = (RectTransform)_settingsFpsButtons[i].transform; brt.offsetMin = new Vector2(i == 0 ? 0f : 4f, 0f); brt.offsetMax = new Vector2(i == 3 ? 0f : -4f, 0f);
            }

            // Sound: effects and the jungle ambience (no music)
            var snd = KitSection(right, "SoundSection", "Sound", new Vector2(0f, 0f), new Vector2(1f, 0.225f));
            CreateText(snd, "SfxLabel", "Sound effects", 15, TextAnchor.MiddleLeft, new Vector2(0f, 0.78f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, RuinTheme.Muted);
            CreateText(snd, "AmbLabel", "Jungle ambience", 15, TextAnchor.MiddleLeft, new Vector2(0f, 0.28f), new Vector2(1f, 0.48f), Vector2.zero, Vector2.zero, RuinTheme.Muted);
            for (int i = 0; i < 4; i++)
            {
                int lvl = i;
                _settingsSfxButtons[i] = CreateButton(snd, $"BtnSfx{i}", SoundLevelNames[i], new Vector2(i / 4f, 0.50f), new Vector2((i + 1) / 4f, 0.77f),
                    Palette.UIPanelMid, () => { GameAudio.SfxVolume = SoundLevels[lvl]; GameAudio.Play(GameSfx.Recruit); RefreshSettingsWindow(); });
                var brt = (RectTransform)_settingsSfxButtons[i].transform; brt.offsetMin = new Vector2(i == 0 ? 0f : 4f, 0f); brt.offsetMax = new Vector2(i == 3 ? 0f : -4f, 0f);
                _settingsAmbButtons[i] = CreateButton(snd, $"BtnAmb{i}", SoundLevelNames[i], new Vector2(i / 4f, 0f), new Vector2((i + 1) / 4f, 0.27f),
                    Palette.UIPanelMid, () => { GameAudio.AmbienceVolume = SoundLevels[lvl]; RefreshSettingsWindow(); });
                brt = (RectTransform)_settingsAmbButtons[i].transform; brt.offsetMin = new Vector2(i == 0 ? 0f : 4f, 0f); brt.offsetMax = new Vector2(i == 3 ? 0f : -4f, 0f);
            }

            _settingsRoot.SetActive(false);
        }

        private readonly Button[] _settingsSfxButtons = new Button[4], _settingsAmbButtons = new Button[4];
        private static readonly string[] SoundLevelNames = { "Off", "Low", "Medium", "High" };
        private static readonly float[] SoundLevels = { 0f, 0.3f, 0.6f, 1f };
        /// <summary>The sound level button nearest to a volume.</summary>
        private static int SoundLevelOf(float v)
        {
            int best = 0;
            for (int i = 1; i < SoundLevels.Length; i++) if (Mathf.Abs(SoundLevels[i] - v) < Mathf.Abs(SoundLevels[best] - v)) best = i;
            return best;
        }

        /// <summary>A choice button that is picked (gold face, dark label) or not (stone face, cream label).</summary>
        private static void SetPicked(Button b, bool picked)
        {
            if (b == null) return;
            RuinTheme.SetButtonFace(b, picked ? RuinTheme.ButtonGoldSprite : RuinTheme.ButtonSprite);
            var t = b.GetComponentInChildren<Text>();
            if (t != null) t.color = picked ? new Color(0.17f, 0.12f, 0.07f, 1f) : RuinTheme.Parchment;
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
            // without the players section the window narrows to the display and performance column
            _settingsWindow.sizeDelta = new Vector2(inGame ? 1320f : 800f, 940f);
            _settingsDisplayArea.anchorMin = new Vector2(inGame ? 0.40f : 0.04f, 0.05f);
            _settingsDisplayArea.anchorMax = new Vector2(inGame ? 0.975f : 0.96f, 0.86f);
            if (_settingsSaveButton != null) _settingsSaveButton.gameObject.SetActive(inGame && _mpManager.CanSave(out _));
            if (inGame)
            {
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < _engine.Players.Count; i++)
                {
                    var pl = _engine.Players[i];
                    string you = _mpManager.IsOnline && i == _mpManager.LocalSeat ? " (you)" : "";
                    string fac = pl.Faction != null ? $"<color=#{ColorUtility.ToHtmlStringRGB(pl.Faction.AccentColor * 0.6f + Color.white * 0.4f)}>{pl.Faction.Name}</color>" : "no faction yet";
                    string auth = pl.Faction != null && !_engine.IsPreGame ? $"   <color=#E2C27E>{pl.Authority}/30 Authority</color>" : "";
                    sb.AppendLine($"<b>{pl.DisplayName}</b>{you}\n   {fac}{auth}");
                }
                _settingsPlayersText.text = sb.ToString();
            }
            _settingsRoot.SetActive(true);
            RefreshSettingsWindow();
        }

        private void RefreshSettingsWindow()
        {
            if (_settingsRoot == null) return;
            for (int i = 0; i < 3; i++) SetPicked(_settingsModeButtons[i], i == _settingsMode);
            for (int i = 0; i < 4; i++) SetPicked(_settingsAnimButtons[i], i == BoardAnim.Level);
            for (int i = 0; i < 4; i++) SetPicked(_settingsFpsButtons[i], i == FrameRateLimiter.Level);
            for (int i = 0; i < 4; i++) SetPicked(_settingsSfxButtons[i], i == SoundLevelOf(GameAudio.SfxVolume));
            for (int i = 0; i < 4; i++) SetPicked(_settingsAmbButtons[i], i == SoundLevelOf(GameAudio.AmbienceVolume));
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
                new Vector2(0.55f, 0.17f), new Vector2(1f, 0.33f), Palette.UIButtonWarm, () => kept = true);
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
