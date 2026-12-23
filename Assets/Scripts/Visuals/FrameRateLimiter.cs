using UnityEngine;

namespace CrittersOfCalamity.Visuals
{
    /// <summary>
    /// Caps how many frames the game draws each second so the graphics card isn't running flat out on a board game.
    /// The player picks the cap in Settings (saved between runs). While the window is in the background or minimized
    /// the game drops to a few frames a second, so it still keeps up with an online match without heating the computer.
    /// </summary>
    public class FrameRateLimiter : MonoBehaviour
    {
        public static readonly int[] Caps = { 30, 60, 120, 0 };                 // 0 = no cap
        public static readonly string[] CapNames = { "30 fps", "60 fps", "120 fps", "Unlimited" };
        private const string PrefKey = "FrameRateCap";
        private const int BackgroundFps = 10;

        private static int _level = -1;
        private static bool _focused = true;

        /// <summary>The chosen cap: an index into Caps. 60 fps by default.</summary>
        public static int Level
        {
            get { if (_level < 0) _level = Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 1), 0, Caps.Length - 1); return _level; }
            set { _level = Mathf.Clamp(value, 0, Caps.Length - 1); PlayerPrefs.SetInt(PrefKey, _level); PlayerPrefs.Save(); Apply(); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var go = new GameObject("FrameRateLimiter");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            go.AddComponent<FrameRateLimiter>();
            Apply();
        }

        private static void Apply()
        {
            QualitySettings.vSyncCount = 0;   // the cap below does the pacing
            int cap = Caps[Level];
#if !UNITY_EDITOR
            if (!_focused) cap = BackgroundFps;
#endif
            Application.targetFrameRate = cap > 0 ? cap : -1;
        }

        private void OnApplicationFocus(bool focus) { _focused = focus; Apply(); }
        private void OnApplicationPause(bool paused) { _focused = !paused; Apply(); }
    }
}
