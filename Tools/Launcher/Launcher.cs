// Critters of Calamity Launcher
// A small Windows app (.NET Framework 4.8, built into Windows 10/11) that keeps the game up to date:
//   1. reads latest.json from the public releases repo (ebenlyon/critters-of-calamity-releases),
//   2. downloads the game zip when there is a newer version, checks its SHA-256, and installs it,
//   3. launches the game.
// It also updates itself when latest.json lists a newer launcher.
// Build: see Tools/Launcher/build.sh (compiles with mono's C# compiler; no Visual Studio needed).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("Critters of Calamity Launcher")]
[assembly: AssemblyProduct("Critters of Calamity")]
[assembly: AssemblyVersion("1.4.2.0")]
[assembly: AssemblyFileVersion("1.4.2.0")]

namespace CrittersOfCalamity.Launcher
{
    static class Config
    {
        // The public repository that holds the game builds and latest.json.
        public const string RawBase = "https://raw.githubusercontent.com/ebenlyon/critters-of-calamity-releases/main/";
        public const string Manifest = RawBase + "latest.json";
        public const string GameExe = "Critters of Calamity.exe";
        public static readonly Version LauncherVersion = new Version(1, 4, 2);
        public const string PatchNotesUrl = RawBase + "patchnotes.txt";

        public static string InstallRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrittersOfCalamity");
        public static string GameDir => Path.Combine(InstallRoot, "Game");
        public static string VersionFile => Path.Combine(GameDir, "version.txt");
        /// <summary>Screen settings shared with the game: "width height mode" (mode = borderless, exclusive or windowed).</summary>
        public static string DisplayFile => Path.Combine(InstallRoot, "display.txt");
        /// <summary>"off" when the player has muted the launcher's music.</summary>
        public static string MusicFile => Path.Combine(InstallRoot, "launcher-music.txt");
        /// <summary>The last patch notes downloaded, so they open without an internet connection.</summary>
        public static string PatchNotesCache => Path.Combine(InstallRoot, "patchnotes.txt");
    }

    class ReleaseInfo
    {
        public string Tag;            // e.g. v0.2.0
        public string Notes;
        public string GameUrl;
        public long GameSize;
        public string GameSha256;
        public string LauncherUrl;
        public Version LauncherVersion;
    }

    class LauncherForm : Form
    {
        // The in-game HUD's overgrown-ruins theme: deep moss panels, sandstone trim, relic gold for the main action
        static readonly Color Bg = Theme.Moss950;
        static readonly Color Panel = Theme.Moss800;
        static readonly Color Parchment = Theme.Text;
        static readonly Color Gold = Theme.Gold200;
        static readonly Color Muted = Theme.Muted;
        static readonly Color Orange = Theme.Gold500;

        readonly Label _status = new Label();
        readonly Label _versions = new Label();
        readonly ProgressBar _progress = new ProgressBar();
        readonly Button _play = new Button();
        readonly Button _check = new Button();
        readonly Button _settings = new Button();
        readonly Button _notes = new Button();
        readonly PictureBox _banner = new PictureBox();
        readonly Button _music = new Button();
        System.Media.SoundPlayer _player;
        bool _musicOn = true;
        ReleaseInfo _latest;
        bool _busy;

        public LauncherForm()
        {
            Text = "Critters of Calamity";
            ClientSize = new Size(720, 480);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Bg;
            ForeColor = Parchment;
            Font = Theme.Body(10f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Paint += (s, e) =>
            {
                // a sandstone rule under the picture, like the carved bands on the HUD's windows
                using (var pen = new Pen(Theme.Sand500, 3f)) e.Graphics.DrawLine(pen, 0, 331, 720, 331);
            };

            // The title picture: Curly Tail, the Squirrels, the Necromouser and the Briar brawling (rendered from the game)
            _banner.SetBounds(0, 0, 720, 330);
            _banner.SizeMode = PictureBoxSizeMode.StretchImage;
            _banner.BackColor = Bg;
            _banner.Image = BuildBanner();

            _versions.SetBounds(20, 338, 680, 22);
            _versions.ForeColor = Muted;
            _versions.TextAlign = ContentAlignment.MiddleCenter;

            _status.SetBounds(20, 362, 680, 24);
            _status.ForeColor = Parchment;
            _progress.SetBounds(20, 388, 680, 16);

            _check.SetBounds(20, 414, 140, 52);
            StyleButton(_check, Panel, 11f);
            _check.Text = "Check for updates";
            _check.Click += async (s, e) => await CheckForUpdates();

            _notes.SetBounds(168, 414, 115, 52);
            StyleButton(_notes, Panel, 11f);
            _notes.Text = "Patch Notes";
            _notes.Click += async (s, e) => await OpenPatchNotes();

            _settings.SetBounds(291, 414, 90, 52);
            StyleButton(_settings, Panel, 11f);
            _settings.Text = "Settings";
            _settings.Click += (s, e) => { using (var f = new SettingsForm()) f.ShowDialog(this); };

            _music.SetBounds(389, 414, 100, 52);
            StyleButton(_music, Panel, 11f);
            _music.Click += (s, e) => ToggleMusic();

            _play.SetBounds(497, 414, 203, 52);
            StyleButton(_play, Orange, 14f);
            _play.ForeColor = Theme.TextOnGold;
            _play.Font = Theme.Heading(15f);
            _play.Click += async (s, e) => await PlayOrUpdate();

            Controls.AddRange(new Control[] { _banner, _versions, _status, _progress, _play, _check, _notes, _settings, _music });
            Shown += async (s, e) => { StartMusic(); await CheckForUpdates(); };
            FormClosing += (s, e) => StopMusic();
        }

        /// <summary>Downloads the latest patch notes (falling back to the cached copy offline) and shows them in a reader window.</summary>
        async Task OpenPatchNotes()
        {
            string text = null;
            _notes.Enabled = false;
            _status.Text = "Opening the patch notes...";
            try
            {
                using (var wc = new WebClient())
                {
                    wc.Encoding = Encoding.UTF8;
                    text = await wc.DownloadStringTaskAsync(Config.PatchNotesUrl + "?t=" + DateTime.UtcNow.Ticks);
                }
                try { Directory.CreateDirectory(Config.InstallRoot); File.WriteAllText(Config.PatchNotesCache, text, Encoding.UTF8); } catch { }
            }
            catch
            {
                if (File.Exists(Config.PatchNotesCache)) text = File.ReadAllText(Config.PatchNotesCache, Encoding.UTF8);
            }
            _notes.Enabled = true;
            _status.Text = "";
            if (string.IsNullOrEmpty(text) && _latest != null && !string.IsNullOrEmpty(_latest.Notes))
                text = "Version " + Clean(_latest.Tag) + "\n" + _latest.Notes;
            if (string.IsNullOrEmpty(text))
            {
                MessageBox.Show(this, "The patch notes couldn't be downloaded. Check your internet connection and try again.", "Patch Notes");
                return;
            }
            try
            {
                var f = new PatchNotesForm(text);
                f.Show(this);
            }
            catch (Exception ex)
            {
                // Never lose the notes to a display problem: fall back to a plain text window
                try
                {
                    var f = new Form { Text = "Critters of Calamity: Patch Notes", ClientSize = new Size(820, 720), StartPosition = FormStartPosition.CenterParent };
                    f.Controls.Add(new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Text = text.Replace("\r\n", "\n").Replace("\n", "\r\n") });
                    f.Show(this);
                }
                catch { MessageBox.Show(this, "The patch notes couldn't be shown: " + ex.Message, "Patch Notes"); }
            }
        }

        /// <summary>The title picture with the game's name drawn across a dark band at the top.</summary>
        static Image BuildBanner()
        {
            var bmp = new Bitmap(720, 330);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(Bg);
                try
                {
                    var art = Assembly.GetExecutingAssembly().GetManifestResourceStream("banner.jpg");
                    if (art != null) using (var img = Image.FromStream(art)) g.DrawImage(img, 0, 0, 720, 330);
                }
                catch { }
                // a moss-dark scrim fading down from the top, then the title in the HUD's heavy display face, relic gold
                // with a dark carved outline (as the game's main menu draws it)
                using (var band = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, 720, 96), Color.FromArgb(215, 14, 24, 16), Color.FromArgb(0, 14, 24, 16), 90f))
                    g.FillRectangle(band, 0, 0, 720, 96);
                using (var path = new System.Drawing.Drawing2D.GraphicsPath())
                {
                    var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    var fam = Theme.HeadingFamily;
                    path.AddString("Critters of Calamity", fam, (int)FontStyle.Regular, 44f, new RectangleF(0, 4, 720, 66), fmt);
                    using (var m = new System.Drawing.Drawing2D.Matrix()) { m.Translate(3, 5);
                        using (var sh = (System.Drawing.Drawing2D.GraphicsPath)path.Clone()) { sh.Transform(m); using (var b = new SolidBrush(Color.FromArgb(170, 0, 0, 0))) g.FillPath(b, sh); } }
                    using (var pen = new Pen(Theme.Ink, 5f) { LineJoin = System.Drawing.Drawing2D.LineJoin.Round }) g.DrawPath(pen, path);
                    using (var fill = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 10, 720, 56), Theme.Gold200, Theme.Gold500, 90f)) g.FillPath(fill, path);
                }
            }
            return bmp;
        }

        // ---------------- music ----------------
        void StartMusic()
        {
            try { _musicOn = !File.Exists(Config.MusicFile) || File.ReadAllText(Config.MusicFile).Trim() != "off"; } catch { }
            _music.Text = _musicOn ? "Music: On" : "Music: Off";
            if (!_musicOn) return;
            try
            {
                var wav = Assembly.GetExecutingAssembly().GetManifestResourceStream("music.wav");
                if (wav == null) return;
                _player = new System.Media.SoundPlayer(wav);
                _player.PlayLooping();
            }
            catch { /* no sound device: play silently */ }
        }

        void StopMusic()
        {
            try { if (_player != null) { _player.Stop(); _player.Dispose(); _player = null; } } catch { }
        }

        void ToggleMusic()
        {
            _musicOn = !_musicOn;
            try { Directory.CreateDirectory(Config.InstallRoot); File.WriteAllText(Config.MusicFile, _musicOn ? "on" : "off"); } catch { }
            StopMusic();
            if (_musicOn) StartMusic(); else _music.Text = "Music: Off";
        }

        internal static void StyleButton(Button b, Color bg, float size)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 2;
            b.FlatAppearance.BorderColor = bg == Theme.Gold500 ? Theme.Gold700 : Theme.Sand700;   // sandstone trim, gold on the main action
            b.FlatAppearance.MouseOverBackColor = ControlPaint.Light(bg, 0.25f);
            b.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(bg, 0.1f);
            b.BackColor = bg;
            b.ForeColor = Theme.Text;
            b.Font = Theme.Bold(size);
            b.UseCompatibleTextRendering = true;   // GDI+ text, so the embedded fonts draw
            b.Cursor = Cursors.Hand;
        }

        static string InstalledVersion() => File.Exists(Config.VersionFile) ? File.ReadAllText(Config.VersionFile).Trim() : null;
        static bool Installed() => File.Exists(Path.Combine(Config.GameDir, Config.GameExe));
        static string Clean(string tag) => (tag ?? "").Trim().TrimStart('v', 'V');

        bool UpdateAvailable => _latest != null && _latest.GameUrl != null && Clean(_latest.Tag) != Clean(InstalledVersion());

        void RefreshButtons()
        {
            string installed = InstalledVersion();
            _versions.Text = $"Installed: {(Installed() ? "v" + Clean(installed) : "not installed")}     " +
                             $"Latest: {(_latest != null ? _latest.Tag : "unknown")}     Launcher v{Config.LauncherVersion}";
            if (!Installed()) _play.Text = _latest?.GameUrl != null ? "Install" : "Not available";
            else _play.Text = UpdateAvailable ? $"Update to {_latest.Tag}" : "Play";
            _play.Enabled = !_busy && (Installed() || _latest?.GameUrl != null);
            _check.Enabled = !_busy;
        }

        async Task CheckForUpdates()
        {
            _busy = true;
            _status.Text = "Checking for updates...";
            RefreshButtons();
            try
            {
                _latest = await Task.Run(() => FetchLatest());
                _status.Text = UpdateAvailable ? $"Version {_latest.Tag} is ready to {(Installed() ? "update to" : "install")}." : "You have the latest version.";
                if (_latest.LauncherUrl != null && _latest.LauncherVersion != null && _latest.LauncherVersion > Config.LauncherVersion)
                {
                    _busy = false;
                    await UpdateLauncher();
                    return;
                }
            }
            catch (Exception ex)
            {
                _status.Text = Installed() ? "Couldn't reach the update server. You can still play the installed version." : "Couldn't reach the update server: " + ex.Message;
            }
            _busy = false;
            RefreshButtons();
        }

        static WebClient NewClient()
        {
            var wc = new WebClient();
            wc.Headers[HttpRequestHeader.UserAgent] = "CrittersOfCalamity-Launcher";
            return wc;
        }

        static ReleaseInfo FetchLatest()
        {
            string json;
            using (var wc = NewClient())
            {
                wc.Headers[HttpRequestHeader.CacheControl] = "no-cache";
                json = wc.DownloadString(Config.Manifest + "?t=" + DateTime.UtcNow.Ticks);
            }
            var d = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(json);
            Func<string, string> str = k => d.ContainsKey(k) && d[k] != null ? d[k].ToString() : null;
            var info = new ReleaseInfo
            {
                Tag = "v" + Clean(str("version")),
                Notes = str("notes") ?? "",
                GameUrl = str("game") != null ? Config.RawBase + str("game") : null,
                GameSize = str("gameSize") != null ? long.Parse(str("gameSize")) : 0,
                GameSha256 = str("gameSha256"),
                LauncherUrl = str("launcher") != null ? Config.RawBase + str("launcher") : null,
            };
            if (str("launcherVersion") != null && Version.TryParse(str("launcherVersion"), out var lv)) info.LauncherVersion = lv;
            return info;
        }

        static string Sha256Of(string path)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            using (var fs = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
        }

        async Task PlayOrUpdate()
        {
            if (_busy) return;
            if (!Installed() || UpdateAvailable)
            {
                if (!await InstallLatest()) return;
            }
            Launch();
        }

        async Task<bool> InstallLatest()
        {
            _busy = true;
            RefreshButtons();
            string tmpZip = Path.Combine(Path.GetTempPath(), "CrittersOfCalamity-update.zip");
            string staging = Config.GameDir + ".new";
            try
            {
                Directory.CreateDirectory(Config.InstallRoot);
                _status.Text = $"Downloading {_latest.Tag}...";
                using (var wc = NewClient())
                {
                    wc.DownloadProgressChanged += (s, e) =>
                    {
                        _progress.Value = Math.Max(0, Math.Min(100, e.ProgressPercentage));
                        _status.Text = $"Downloading {_latest.Tag}: {e.BytesReceived / (1024 * 1024)} of {Math.Max(1, (_latest.GameSize > 0 ? _latest.GameSize : e.TotalBytesToReceive) / (1024 * 1024))} MB";
                    };
                    await wc.DownloadFileTaskAsync(new Uri(_latest.GameUrl + "?t=" + DateTime.UtcNow.Ticks), tmpZip);
                }
                _status.Text = "Checking the download...";
                if (!string.IsNullOrEmpty(_latest.GameSha256))
                {
                    string got = await Task.Run(() => Sha256Of(tmpZip));
                    if (!string.Equals(got, _latest.GameSha256, StringComparison.OrdinalIgnoreCase))
                        throw new Exception("the download was damaged (checksum mismatch). Please try again.");
                }
                _status.Text = "Installing...";
                await Task.Run(() =>
                {
                    if (Directory.Exists(staging)) Directory.Delete(staging, true);
                    ZipFile.ExtractToDirectory(tmpZip, staging);
                    File.WriteAllText(Path.Combine(staging, "version.txt"), Clean(_latest.Tag));
                    if (Directory.Exists(Config.GameDir)) Directory.Delete(Config.GameDir, true);
                    Directory.Move(staging, Config.GameDir);
                    File.Delete(tmpZip);
                });
                _progress.Value = 100;
                _status.Text = $"Installed {_latest.Tag}.";
                return true;
            }
            catch (Exception ex)
            {
                _status.Text = "Update failed: " + ex.Message + (Installed() ? " (The installed version still works.)" : "");
                return false;
            }
            finally
            {
                _busy = false;
                RefreshButtons();
            }
        }

        void Launch()
        {
            string exe = Path.Combine(Config.GameDir, Config.GameExe);
            if (!File.Exists(exe)) { _status.Text = "The game isn't installed yet."; return; }
            string args = "";
            try { args = DisplaySettings.Load().ToArgs(); } catch { }   // a settings problem never stops the game from starting
            Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Config.GameDir, UseShellExecute = true, Arguments = args });
            Close();
        }

        /// <summary>Downloads the newer launcher next to this one, then swaps it in with a tiny script and restarts.</summary>
        async Task UpdateLauncher()
        {
            _busy = true;
            RefreshButtons();
            try
            {
                string me = Application.ExecutablePath;
                string fresh = me + ".new";
                _status.Text = "Updating the launcher...";
                using (var wc = NewClient()) await wc.DownloadFileTaskAsync(new Uri(_latest.LauncherUrl + "?t=" + DateTime.UtcNow.Ticks), fresh);
                // Only swap in a launcher that really is newer (a stale cached copy would otherwise be installed)
                Version got;
                if (!Version.TryParse(FileVersionInfo.GetVersionInfo(fresh).FileVersion ?? "", out got) || got <= new Version(Config.LauncherVersion.Major, Config.LauncherVersion.Minor, Config.LauncherVersion.Build, 0))
                {
                    try { File.Delete(fresh); } catch { }
                    _status.Text = "A launcher update is on its way; try again in a few minutes.";
                    _busy = false;
                    RefreshButtons();
                    return;
                }
                string script = Path.Combine(Path.GetTempPath(), "coc-launcher-update.cmd");
                File.WriteAllText(script,
                    "@echo off\r\n" +
                    "ping 127.0.0.1 -n 3 > nul\r\n" +
                    $"move /y \"{fresh}\" \"{me}\" > nul\r\n" +
                    $"start \"\" \"{me}\"\r\n");
                Process.Start(new ProcessStartInfo(script) { WindowStyle = ProcessWindowStyle.Hidden, CreateNoWindow = true, UseShellExecute = true });
                Application.Exit();
            }
            catch (Exception ex)
            {
                _status.Text = "Launcher update failed (" + ex.Message + "). Continuing with this version.";
                _busy = false;
                RefreshButtons();
            }
        }
    }

    /// <summary>The screen size and display mode the game starts with. Shared with the game's own Settings window.</summary>
    class DisplaySettings
    {
        public int Width, Height;
        public string Mode = "borderless";   // borderless (fullscreen window), exclusive (fullscreen), windowed

        public static readonly string[] Modes = { "borderless", "exclusive", "windowed" };
        public static readonly string[] ModeNames = { "Fullscreen", "Exclusive fullscreen", "Windowed" };

        /// <summary>Saved settings, or the desktop's own resolution in fullscreen if none were saved.</summary>
        public static DisplaySettings Load()
        {
            var d = new DisplaySettings();
            var native = Screens.Native();
            d.Width = native.Width; d.Height = native.Height;
            try
            {
                if (File.Exists(Config.DisplayFile))
                {
                    var p = File.ReadAllText(Config.DisplayFile).Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length >= 3 && int.TryParse(p[0], out var w) && int.TryParse(p[1], out var h) && w >= 640 && h >= 480 && Modes.Contains(p[2]))
                    { d.Width = w; d.Height = h; d.Mode = p[2]; }
                }
            }
            catch { }
            // Never start bigger than the screen
            if (d.Width > native.Width || d.Height > native.Height) { d.Width = native.Width; d.Height = native.Height; }
            return d;
        }

        public void Save()
        {
            Directory.CreateDirectory(Config.InstallRoot);
            File.WriteAllText(Config.DisplayFile, $"{Width} {Height} {Mode}");
        }

        /// <summary>Unity's standard command-line options for the player window.</summary>
        public string ToArgs() =>
            $"-screen-width {Width} -screen-height {Height} -screen-fullscreen {(Mode == "windowed" ? 0 : 1)} -window-mode {Mode}";
    }

    /// <summary>Reads the real (not DPI-scaled) display modes of the main screen.</summary>
    static class Screens
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref DEVMODE devMode);
        const int ENUM_CURRENT_SETTINGS = -1;

        public static Size Native()
        {
            try
            {
                var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)) };
                if (EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref dm) && dm.dmPelsWidth > 0) return new Size(dm.dmPelsWidth, dm.dmPelsHeight);
            }
            catch { }
            return Screen.PrimaryScreen.Bounds.Size;
        }

        public static List<Size> All()
        {
            var native = Native();
            var list = new List<Size>();
            try
            {
                var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)) };
                for (int i = 0; EnumDisplaySettings(null, i, ref dm); i++)
                {
                    var sz = new Size(dm.dmPelsWidth, dm.dmPelsHeight);
                    if (sz.Width >= 800 && sz.Height >= 600 && sz.Width <= native.Width && sz.Height <= native.Height && !list.Contains(sz)) list.Add(sz);
                }
            }
            catch { }
            if (!list.Contains(native)) list.Add(native);
            return list.OrderByDescending(z => z.Width * z.Height).ThenByDescending(z => z.Width).ToList();
        }
    }

    /// <summary>Lets the player pick the game's screen size and display mode before playing.</summary>
    class SettingsForm : Form
    {
        static readonly Color Bg = Theme.Moss950;
        static readonly Color Panel = Theme.Moss800;
        static readonly Color Parchment = Theme.Text;
        static readonly Color Gold = Theme.Gold200;
        static readonly Color Muted = Theme.Muted;
        static readonly Color Green = Theme.Moss600;

        readonly ComboBox _res = new ComboBox();
        readonly ComboBox _mode = new ComboBox();
        readonly List<Size> _sizes = Screens.All();

        public SettingsForm()
        {
            Text = "Settings";
            ClientSize = new Size(420, 280);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Bg; ForeColor = Parchment;
            Font = Theme.Body(10f);

            var title = new Label { Text = "Screen settings", ForeColor = Gold, Font = Theme.Heading(17f), Bounds = new Rectangle(20, 10, 380, 36) };
            var native = Screens.Native();
            var cur = DisplaySettings.Load();

            var resLabel = new Label { Text = "Resolution", Bounds = new Rectangle(20, 60, 120, 24) };
            _res.SetBounds(150, 58, 250, 28);
            _res.DropDownStyle = ComboBoxStyle.DropDownList;
            foreach (var z in _sizes) _res.Items.Add($"{z.Width} x {z.Height}" + (z == native ? "  (your screen)" : ""));
            int idx = _sizes.FindIndex(z => z.Width == cur.Width && z.Height == cur.Height);
            _res.SelectedIndex = idx >= 0 ? idx : _sizes.FindIndex(z => z == native);

            var modeLabel = new Label { Text = "Display mode", Bounds = new Rectangle(20, 102, 120, 24) };
            _mode.SetBounds(150, 100, 250, 28);
            _mode.DropDownStyle = ComboBoxStyle.DropDownList;
            _mode.Items.AddRange(DisplaySettings.ModeNames);
            _mode.SelectedIndex = Math.Max(0, Array.IndexOf(DisplaySettings.Modes, cur.Mode));

            var hint = new Label
            {
                Text = "If the game doesn't fit your screen, click \"Match my screen\" and Save. You can also change this in the game's Settings button.",
                ForeColor = Muted, Bounds = new Rectangle(20, 140, 380, 60)
            };

            var match = new Button { Text = "Match my screen", Bounds = new Rectangle(20, 214, 150, 44) };
            LauncherForm.StyleButton(match, Panel, 10f);
            match.Click += (s, e) => { _res.SelectedIndex = _sizes.FindIndex(z => z == native); _mode.SelectedIndex = 0; };

            var save = new Button { Text = "Save", Bounds = new Rectangle(250, 214, 150, 44) };
            LauncherForm.StyleButton(save, Green, 11f);
            save.Click += (s, e) =>
            {
                var z = _sizes[Math.Max(0, _res.SelectedIndex)];
                var d = new DisplaySettings { Width = z.Width, Height = z.Height, Mode = DisplaySettings.Modes[Math.Max(0, _mode.SelectedIndex)] };
                try { d.Save(); } catch (Exception ex) { MessageBox.Show(this, "Couldn't save: " + ex.Message, "Settings"); return; }
                Close();
            };

            Controls.AddRange(new Control[] { title, resLabel, _res, modeLabel, _mode, hint, match, save });
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; // GitHub requires TLS 1.2
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(true);   // GDI+ text everywhere, so the embedded HUD fonts draw
            Application.Run(new LauncherForm());
        }
    }

    /// <summary>A resizable reader for the patch notes: each "Version x.y.z" heading in gold, the notes in cream on moss.</summary>
    class PatchNotesForm : Form
    {
        public PatchNotesForm(string text)
        {
            Text = "Critters of Calamity: Patch Notes";
            ClientSize = new Size(820, 720);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Moss950;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            var box = new RichTextBox
            {
                Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None, DetectUrls = false,
                BackColor = Theme.Moss850, ForeColor = Theme.Text,
                Font = SafeFont("Segoe UI", 11f, FontStyle.Regular)
            };
            // A RichTextBox draws with GDI, which can't see the fonts embedded in the exe, so the reader uses installed fonts
            var heading = SafeFont("Georgia", 16f, FontStyle.Bold);
            foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.TrimEnd();
                bool version = line.StartsWith("Version ") && line.Length < 40;
                box.SelectionStart = box.TextLength;
                box.SelectionFont = version ? heading : box.Font;
                box.SelectionColor = version ? Theme.Gold200 : Theme.Text;
                box.AppendText(line + "\n");
                if (version) { box.SelectionStart = box.TextLength; }
            }
            box.SelectionStart = 0;
            box.ScrollToCaret();
            var pad = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16), BackColor = Theme.Moss850 };
            pad.Controls.Add(box);
            Controls.Add(pad);
        }

        static Font SafeFont(string family, float size, FontStyle style)
        {
            try { return new Font(family, size, style); }
            catch { return new Font(FontFamily.GenericSansSerif, size, style); }
        }
    }

    /// <summary>The in-game HUD's colors and fonts (Fraunces for headings, Bricolage Grotesque for text), embedded in the exe.</summary>
    static class Theme
    {
        public static readonly Color Moss950 = ColorTranslator.FromHtml("#0E1810");
        public static readonly Color Moss850 = ColorTranslator.FromHtml("#1A2B1E");
        public static readonly Color Moss800 = ColorTranslator.FromHtml("#213626");
        public static readonly Color Moss600 = ColorTranslator.FromHtml("#3E663D");
        public static readonly Color Gold700 = ColorTranslator.FromHtml("#7A5716");
        public static readonly Color Gold500 = ColorTranslator.FromHtml("#D4A842");
        public static readonly Color Gold200 = ColorTranslator.FromHtml("#F4DFA2");
        public static readonly Color Sand700 = ColorTranslator.FromHtml("#6F604A");
        public static readonly Color Sand500 = ColorTranslator.FromHtml("#A8946F");
        public static readonly Color Text = ColorTranslator.FromHtml("#E2D8BF");
        public static readonly Color Muted = ColorTranslator.FromHtml("#A99E84");
        public static readonly Color TextOnGold = ColorTranslator.FromHtml("#2A1D08");
        public static readonly Color Ink = ColorTranslator.FromHtml("#1A140C");

        static System.Drawing.Text.PrivateFontCollection _fonts;
        static FontFamily _heading, _body, _bold;
        static readonly List<IntPtr> _keep = new List<IntPtr>();

        static FontFamily Load(string resource, string fallback)
        {
            try
            {
                if (_fonts == null) _fonts = new System.Drawing.Text.PrivateFontCollection();
                using (var st = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
                {
                    if (st == null) return new FontFamily(fallback);
                    var bytes = new byte[st.Length];
                    st.Read(bytes, 0, bytes.Length);
                    var ptr = Marshal.AllocCoTaskMem(bytes.Length);
                    Marshal.Copy(bytes, 0, ptr, bytes.Length);
                    _keep.Add(ptr);   // GDI+ reads the font from this memory for as long as it is used
                    int before = _fonts.Families.Length;
                    _fonts.AddMemoryFont(ptr, bytes.Length);
                    var fams = _fonts.Families;
                    return fams.Length > before ? fams[fams.Length - 1] : fams.LastOrDefault() ?? new FontFamily(fallback);
                }
            }
            catch { return new FontFamily(fallback); }
        }

        public static FontFamily HeadingFamily => _heading ?? (_heading = Load("Fraunces-SoftBlack.ttf", "Georgia"));
        static FontFamily BodyFamily => _body ?? (_body = Load("BricolageGrotesque-Regular.ttf", "Segoe UI"));
        static FontFamily BoldFamily => _bold ?? (_bold = Load("BricolageGrotesque-ExtraBold.ttf", "Segoe UI"));

        static Font Make(FontFamily f, float size, FontStyle style)
        {
            foreach (var st in new[] { style, FontStyle.Regular, FontStyle.Bold })
                if (f.IsStyleAvailable(st)) return new Font(f, size, st);
            return new Font("Segoe UI", size, style);
        }
        public static Font Heading(float size) => Make(HeadingFamily, size, FontStyle.Regular);
        public static Font Body(float size) => Make(BodyFamily, size, FontStyle.Regular);
        public static Font Bold(float size) => Make(BoldFamily, size, FontStyle.Regular);
    }
}
