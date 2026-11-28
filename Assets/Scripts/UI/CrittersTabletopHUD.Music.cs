using UnityEngine;
using UnityEngine.UI;
using CrittersOfCalamity.Visuals;

namespace CrittersOfCalamity.UI
{
    /// <summary>
    /// Music: the bouncy title theme on the menus, the calmer theme during a game, cross-fading between them.
    /// The volume (0 to 100%) is set in Settings and remembered between sessions.
    /// </summary>
    public partial class CrittersTabletopHUD
    {
        private AudioSource _musicA, _musicB;     // two sources so the tracks can cross-fade
        private AudioClip _titleClip, _gameClip;
        private float _musicVolume = 0.5f;
        private const string MusicVolumeKey = "MusicVolume";
        private Text _musicVolumeText;

        private void SetupMusic()
        {
            _titleClip = Resources.Load<AudioClip>("Music/Title");
            _gameClip = Resources.Load<AudioClip>("Music/Game");
            if (_titleClip == null || _gameClip == null) Debug.LogWarning("[Music] Couldn't load the music clips.");
            else Debug.Log($"[Music] Loaded title ({_titleClip.length:0}s) and game ({_gameClip.length:0}s) music.");
            _musicA = gameObject.AddComponent<AudioSource>();
            _musicB = gameObject.AddComponent<AudioSource>();
            foreach (var s in new[] { _musicA, _musicB }) { s.loop = true; s.playOnAwake = false; s.volume = 0f; s.spatialBlend = 0f; }
            _musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey, 0.5f));
        }

        /// <summary>Called every frame: plays the right track for where the player is and fades the other one out.</summary>
        private void UpdateMusic()
        {
            if (_musicA == null) return;
            bool inGame = _mpManager != null && _mpManager.InMatch;
            var want = inGame ? _gameClip : _titleClip;
            if (want == null) return;
            // _musicA is always the track we want; swap if B is the one holding it
            if (_musicA.clip != want)
            {
                if (_musicB.clip == want) { var t = _musicA; _musicA = _musicB; _musicB = t; }
                else
                {
                    var t = _musicA; _musicA = _musicB; _musicB = t;
                    _musicA.clip = want; _musicA.volume = 0f; _musicA.Play();
                }
            }
            if (!_musicA.isPlaying) _musicA.Play();
            float step = Time.unscaledDeltaTime / 1.5f;   // 1.5 second cross-fade
            _musicA.volume = Mathf.MoveTowards(_musicA.volume, _musicVolume * 0.6f, step);
            _musicB.volume = Mathf.MoveTowards(_musicB.volume, 0f, step);
            if (_musicB.isPlaying && _musicB.volume <= 0f) _musicB.Stop();
        }

        private void ChangeMusicVolume(float delta)
        {
            _musicVolume = Mathf.Clamp01(Mathf.Round((_musicVolume + delta) * 10f) / 10f);
            PlayerPrefs.SetFloat(MusicVolumeKey, _musicVolume);
            PlayerPrefs.Save();
            if (_musicVolumeText != null) _musicVolumeText.text = MusicVolumeLabel();
        }

        private string MusicVolumeLabel() => _musicVolume <= 0f ? "Off" : $"{Mathf.RoundToInt(_musicVolume * 100f)}%";
    }
}
