using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Visuals
{
    public enum GameSfx
    {
        Move, LootChop, LootDig, LootSplash, Ability, BattleStart, Hit, Dice, Recruit, Build, Card, Authority, Poof, YourGo, Crumble
    }

    /// <summary>
    /// Sound (since 0.9.0): short effects for moving, looting, abilities, battles, dice, recruiting, building, cards and
    /// Authority, plus a quiet looping jungle ambience (no music). The sounds are made by Tools/Audio/make_sfx.py and
    /// make_amb.py and live in Resources/Audio. Volumes are kept in PlayerPrefs and set in Settings.
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        static GameAudio _inst;
        static readonly Dictionary<GameSfx, AudioClip> _clips = new Dictionary<GameSfx, AudioClip>();
        static readonly Dictionary<GameSfx, float> _lastPlayed = new Dictionary<GameSfx, float>();
        AudioSource[] _voices;
        int _nextVoice;
        AudioSource _ambience;

        const string SfxKey = "coc_sfx_volume", AmbKey = "coc_ambience_volume";
        public static float SfxVolume
        {
            get => PlayerPrefs.GetFloat(SfxKey, 0.8f);
            set { PlayerPrefs.SetFloat(SfxKey, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }
        public static float AmbienceVolume
        {
            get => PlayerPrefs.GetFloat(AmbKey, 0.45f);
            set { PlayerPrefs.SetFloat(AmbKey, Mathf.Clamp01(value)); PlayerPrefs.Save(); if (_inst != null && _inst._ambience != null) _inst._ambience.volume = AmbienceLevel; }
        }
        static float AmbienceLevel => AmbienceVolume * 0.35f;   // ambience sits well under the effects

        static readonly Dictionary<GameSfx, (string file, float vol, float minGap)> Table = new Dictionary<GameSfx, (string, float, float)>
        {
            { GameSfx.Move, ("move", 0.55f, 0.15f) },
            { GameSfx.LootChop, ("loot_chop", 0.6f, 0.2f) },
            { GameSfx.LootDig, ("loot_dig", 0.6f, 0.2f) },
            { GameSfx.LootSplash, ("loot_splash", 0.6f, 0.2f) },
            { GameSfx.Ability, ("ability", 0.5f, 0.2f) },
            { GameSfx.BattleStart, ("battle_start", 0.7f, 0.5f) },
            { GameSfx.Hit, ("hit", 0.75f, 0.12f) },
            { GameSfx.Dice, ("dice", 0.55f, 0.3f) },
            { GameSfx.Recruit, ("recruit", 0.5f, 0.12f) },
            { GameSfx.Build, ("build", 0.6f, 0.2f) },
            { GameSfx.Card, ("card", 0.55f, 0.08f) },
            { GameSfx.Authority, ("authority", 0.4f, 0.25f) },
            { GameSfx.Poof, ("poof", 0.5f, 0.1f) },
            { GameSfx.YourGo, ("your_go", 0.45f, 0.3f) },
            { GameSfx.Crumble, ("crumble", 0.6f, 0.3f) },
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => Ensure();

        static GameAudio Ensure()
        {
            if (_inst != null) return _inst;
            var go = new GameObject("GameAudio");
            DontDestroyOnLoad(go);
            _inst = go.AddComponent<GameAudio>();
            return _inst;
        }

        void Awake()
        {
            _voices = new AudioSource[10];
            for (int i = 0; i < _voices.Length; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                _voices[i] = s;
            }
            var clip = Resources.Load<AudioClip>("Audio/jungle_ambience");
            if (clip != null)
            {
                _ambience = gameObject.AddComponent<AudioSource>();
                _ambience.clip = clip;
                _ambience.loop = true;
                _ambience.playOnAwake = false;
                _ambience.spatialBlend = 0f;
                _ambience.volume = 0f;
                _ambience.Play();
            }
        }

        void Update()
        {
            // the ambience fades in at start-up and follows the volume setting
            if (_ambience != null) _ambience.volume = Mathf.MoveTowards(_ambience.volume, AmbienceLevel, Time.unscaledDeltaTime * 0.08f);
        }

        /// <summary>Plays an effect. The same effect fired several times at once (a whole army moving) plays only once.</summary>
        public static void Play(GameSfx sfx, float volumeScale = 1f)
        {
            if (!Application.isPlaying || SfxVolume <= 0.001f) return;
            var a = Ensure();
            if (!Table.TryGetValue(sfx, out var row)) return;
            if (_lastPlayed.TryGetValue(sfx, out var last) && Time.unscaledTime - last < row.minGap) return;
            _lastPlayed[sfx] = Time.unscaledTime;
            if (!_clips.TryGetValue(sfx, out var clip) || clip == null)
            {
                clip = Resources.Load<AudioClip>("Audio/" + row.file);
                _clips[sfx] = clip;
            }
            if (clip == null) return;
            var v = a._voices[a._nextVoice];
            a._nextVoice = (a._nextVoice + 1) % a._voices.Length;
            v.pitch = Random.Range(0.95f, 1.05f);   // a little variety so repeats don't sound mechanical
            v.PlayOneShot(clip, row.vol * volumeScale * SfxVolume);
        }

        // ------------------------------------------------------------------ game events
        static CrittersGameEngine _engine;
        static int _lastSeat = -1, _lastBuildings = -1, _lastCards = -1, _lastAuth = -1;
        /// <summary>The HUD sets this: whether the player looking at this screen acts for a seat (for the "your go" chime).</summary>
        public static System.Func<int, bool> IsLocalSeat = seat => true;

        /// <summary>Listens to a game for the sounds that come from changes in the game state.</summary>
        /// <summary>All At Once: a lane clash struck (a hit if anything got through, a dull clash if not).</summary>
        static void OnClash(PendingBattleState pb)
        {
            if (pb == null || pb.Lanes == null) return;
            Play(pb.Lanes.LastStrikes.Any(s => s.Damage > 0) ? GameSfx.Hit : GameSfx.BattleStart);
        }

        public static void Bind(CrittersGameEngine engine)
        {
            if (_engine != null) { _engine.OnStateChanged -= OnState; _engine.OnLooted -= OnLoot; _engine.OnAbilityUsed -= OnAbility; _engine.OnDiceRolled -= OnDice; _engine.OnLaneClash -= OnClash; }
            _engine = engine;
            _lastSeat = _lastBuildings = _lastCards = _lastAuth = -1;
            if (engine == null) return;
            engine.OnStateChanged += OnState;
            engine.OnLooted += OnLoot;
            engine.OnAbilityUsed += OnAbility;
            engine.OnDiceRolled += OnDice;
            engine.OnLaneClash += OnClash;
            Snapshot(out _lastSeat, out _lastBuildings, out _lastCards, out _lastAuth);
        }

        static void Snapshot(out int seat, out int buildings, out int cards, out int auth)
        {
            var e = _engine;
            seat = e.Players.Count > 0 ? e.CurrentTurnPlayerIndex : -1;
            buildings = e.Board.Values.Count(t => t.Building != null) + e.Board.Values.Sum(t => t.Tokens.Count);
            cards = e.Players.Sum(p => p.RelicHand.Count + p.TableRelics.Count);
            auth = e.Players.Sum(p => p.Authority);
        }

        static void OnState()
        {
            if (_engine == null || _engine.Players.Count == 0 || _engine.IsPreGame) return;
            Snapshot(out int seat, out int b, out int c, out int auth);
            if (_lastBuildings >= 0 && b > _lastBuildings) Play(GameSfx.Build);
            else if (_lastBuildings >= 0 && b < _lastBuildings) Play(GameSfx.Crumble);
            if (_lastCards >= 0 && c != _lastCards) Play(GameSfx.Card);
            if (_lastAuth >= 0 && auth > _lastAuth) Play(GameSfx.Authority);
            if (_lastSeat >= 0 && seat != _lastSeat && IsLocalSeat(seat)) Play(GameSfx.YourGo);
            _lastSeat = seat; _lastBuildings = b; _lastCards = c; _lastAuth = auth;
        }

        static void OnLoot(int seat, HexCoord at, List<ResourceType> gained, int relics)
        {
            if (_engine == null || !_engine.Board.TryGetValue(at, out var tile)) { Play(GameSfx.LootChop); return; }
            var terrain = tile.EffectiveTerrain;
            Play(terrain == TileTerrainType.Stream ? GameSfx.LootSplash : terrain == TileTerrainType.Ruin ? GameSfx.LootDig : GameSfx.LootChop);
        }

        static void OnAbility(int seat, string id, HexCoord a, HexCoord b) => Play(GameSfx.Ability);
        static void OnDice(BattleReport r) => Play(GameSfx.Dice);
    }
}
