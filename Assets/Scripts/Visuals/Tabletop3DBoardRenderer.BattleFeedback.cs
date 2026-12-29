using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Visuals
{
    /// <summary>
    /// Battle feedback (since 0.9.0):
    ///  - the camera glides to a battle as soon as one starts, on every player's screen,
    ///  - when the battle resolves, each unit that lost HP shows a red "-1 HP" (or more) rising over it.
    /// HP is read from the game state when the dice are rolled and again once the battle is over.
    /// </summary>
    public partial class Tabletop3DBoardRenderer
    {
        private struct HpSnap { public int Hp; public Vector3 Pos; public HexCoord Tile; }
        private readonly Dictionary<string, HpSnap> _hpBeforeBattle = new Dictionary<string, HpSnap>();
        private object _focusedBattle;

        // camera glide
        private bool _gliding;
        private float _glideT, _glideDur;
        private Vector3 _glideFromPivot, _glideToPivot;
        private float _glideFromDist, _glideToDist;

        /// <summary>Settings can turn the battle camera off.</summary>
        public static bool AutoFocusBattles = true;

        private void HookFeedbackEvents(CrittersGameEngine old, CrittersGameEngine engine)
        {
            if (old != null) { old.OnDiceRolled -= SnapHpForBattle; old.OnBattleResolved -= ShowBattleDamage; old.OnStateChanged -= WatchForBattle; }
            engine.OnDiceRolled += SnapHpForBattle;
            engine.OnBattleResolved += ShowBattleDamage;
            engine.OnStateChanged += WatchForBattle;
            _hpBeforeBattle.Clear();
            _focusedBattle = null;
            _gliding = false;
        }

        /// <summary>Smoothly moves the camera to look at a tile.</summary>
        public void GlideCameraTo(HexCoord coord, float distance, float seconds = 0.7f)
        {
            _glideFromPivot = _camPivot;
            _glideToPivot = coord.ToWorldPosition(HexRadius);
            _glideFromDist = _camDistance;
            _glideToDist = Mathf.Clamp(distance * K, 6f * K, 38f * K);
            _glideT = 0f;
            _glideDur = Mathf.Max(0.05f, seconds);
            _gliding = true;
        }

        private void TickCameraGlide()
        {
            if (!_gliding) return;
            _glideT += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_glideT / _glideDur));
            _camPivot = Vector3.Lerp(_glideFromPivot, _glideToPivot, t);
            _camDistance = Mathf.Lerp(_glideFromDist, _glideToDist, t);
            if (_glideT >= _glideDur) _gliding = false;
        }

        /// <summary>A new battle has started: glide to it (keeping a closer zoom if the player already has one).</summary>
        private void WatchForBattle()
        {
            if (_engine == null) return;
            var pb = _engine.PendingBattle;
            if (pb == null || pb == _focusedBattle || pb.Tile == null) return;
            _focusedBattle = pb;
            GameAudio.Play(GameSfx.BattleStart);
            if (pb.Lanes != null) SnapHpForBattle(pb.Report);   // a lane battle has no dice: take the HP now, before the first clash
            if (!AutoFocusBattles) return;
            float dist = Mathf.Min(_camDistance / K, 14f);
            GlideCameraTo(pb.Tile.Coord, Mathf.Max(9f, dist));
        }

        private void SnapHpForBattle(BattleReport rep)
        {
            if (rep == null || _engine == null) return;
            if (_focusedBattle == null && AutoFocusBattles) GlideCameraTo(rep.TileCoord, Mathf.Max(9f, Mathf.Min(_camDistance / K, 14f)));
            _hpBeforeBattle.Clear();
            if (!_engine.Board.TryGetValue(rep.TileCoord, out var tile)) return;
            var homes = UnitMotionsOn(rep.TileCoord).Where(m => m.UnitId != null).GroupBy(m => m.UnitId).ToDictionary(g => g.Key, g => { var m = g.First(); return m.transform.parent != null ? m.transform.parent.TransformPoint(m.Home) : m.Home; });
            foreach (var u in tile.Units)
            {
                var pos = homes.TryGetValue(u.InstanceId, out var h) ? h : TileTop(rep.TileCoord);
                _hpBeforeBattle[u.InstanceId] = new HpSnap { Hp = u.CurrentHP, Pos = pos, Tile = rep.TileCoord };
            }
        }

        private void ShowBattleDamage(BattleReport rep)
        {
            if (rep == null || _engine == null || _hpBeforeBattle.Count == 0) return;
            var before = new Dictionary<string, HpSnap>(_hpBeforeBattle);
            _hpBeforeBattle.Clear();
            // where every unit is now
            var now = new Dictionary<string, (UnitInstance u, HexCoord at)>();
            foreach (var t in _engine.Board.Values)
                foreach (var u in t.Units) now[u.InstanceId] = (u, t.Coord);
            var hits = new List<(Vector3 pos, int dmg, bool fell)>();
            foreach (var kv in before)
            {
                if (now.TryGetValue(kv.Key, out var cur))
                {
                    int lost = kv.Value.Hp - cur.u.CurrentHP;
                    if (lost > 0) hits.Add((kv.Value.Pos, lost, false));
                }
                else if (kv.Value.Hp > 0) hits.Add((kv.Value.Pos, kv.Value.Hp, true));   // knocked out: it lost what it had left
            }
            if (hits.Count > 0) StartCoroutine(DamagePopups(hits));
        }

        private IEnumerator DamagePopups(List<(Vector3 pos, int dmg, bool fell)> hits)
        {
            // the HP is dealt now: wait only for battle dice still on screen, then the numbers rise as the units take the blows
            yield return null;
            float waited = 0f;
            while (HoldRemovals() && waited < 4f) { waited += Time.unscaledDeltaTime; yield return null; }
            for (float t = 0f; t < 0.2f; t += Time.unscaledDeltaTime) yield return null;
            GameAudio.Play(GameSfx.Hit);
            var used = new List<Vector3>();
            foreach (var h in hits)
            {
                var p = h.pos + Vector3.up * (1.25f * K);
                // two units standing close: lift the second number so they don't overlap
                while (used.Any(u => (u - p).sqrMagnitude < (0.35f * K) * (0.35f * K))) p += Vector3.up * (0.38f * K);
                used.Add(p);
                SpawnFloatingText(p, $"-{h.dmg} HP", new Color(1f, 0.22f, 0.18f), h.fell ? 1.15f : 1f);
            }
        }

        private static Font _popupFont;

        /// <summary>A short line of text that rises and fades over the board, always facing the camera.</summary>
        public void SpawnFloatingText(Vector3 worldPos, string text, Color color, float scale = 1f)
        {
            if (_popupFont == null) _popupFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var root = new GameObject("FloatingText");
            root.transform.SetParent(FxRoot, false);
            root.transform.position = worldPos;
            TextMesh Make(string name, Color c, Vector3 offset, int order)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = offset;
                var tm = go.AddComponent<TextMesh>();
                tm.font = _popupFont;
                tm.text = text;
                tm.fontSize = 96;
                tm.characterSize = 0.045f * K * scale;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.fontStyle = FontStyle.Bold;
                tm.color = c;
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = _popupFont.material;   // GUI text shader: drawn over the board and the pieces
                mr.sortingOrder = order;
                return tm;
            }
            var shadow = Make("Shadow", new Color(0.08f, 0.02f, 0.02f, 0.9f), new Vector3(0.025f * K, -0.025f * K, 0.01f), 30000);
            var main = Make("Text", color, Vector3.zero, 30001);
            StartCoroutine(FloatUp(root.transform, main, shadow));
        }

        private IEnumerator FloatUp(Transform root, TextMesh main, TextMesh shadow)
        {
            float dur = 1.6f;
            Vector3 start = root.position;
            Color mc = main.color, sc = shadow.color;
            for (float t = 0f; t < dur && root != null; t += Time.unscaledDeltaTime)
            {
                float k = t / dur;
                var cam = Camera.main;
                if (cam != null) root.rotation = Quaternion.LookRotation(root.position - cam.transform.position, cam.transform.up);
                float pop = k < 0.12f ? Mathf.Lerp(0.6f, 1.15f, k / 0.12f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((k - 0.12f) / 0.1f));
                root.localScale = Vector3.one * pop;
                root.position = start + Vector3.up * (0.9f * K * Mathf.Sqrt(k));
                float a = k < 0.65f ? 1f : 1f - (k - 0.65f) / 0.35f;
                main.color = new Color(mc.r, mc.g, mc.b, mc.a * a);
                shadow.color = new Color(sc.r, sc.g, sc.b, sc.a * a);
                yield return null;
            }
            if (root != null) Destroy(root.gameObject);
        }
    }
}
