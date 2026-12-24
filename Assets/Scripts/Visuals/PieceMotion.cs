using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CrittersOfCalamity.Visuals
{
    /// <summary>
    /// How fast the board animations play (Settings: Off, Fast, Normal, Slow) and the clock they share.
    /// The animations are only for show: the game state has already changed, so nothing ever waits on them.
    /// </summary>
    public static class BoardAnim
    {
        public static readonly string[] SpeedNames = { "Off", "Fast", "Normal", "Slow" };
        private static readonly float[] Speeds = { 0f, 1.7f, 1f, 0.65f };
        private const string PrefKey = "anim_speed";
        private static int _level = -1;

        /// <summary>0 = Off, 1 = Fast, 2 = Normal, 3 = Slow.</summary>
        public static int Level
        {
            get { if (_level < 0) _level = Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 2), 0, 3); return _level; }
            set { _level = Mathf.Clamp(value, 0, 3); PlayerPrefs.SetInt(PrefKey, _level); PlayerPrefs.Save(); }
        }
        public static float Speed => Speeds[Level];
        public static bool Enabled => Level != 0;
        /// <summary>Board animation time: runs at the chosen speed (advanced by the board renderer).</summary>
        public static float Clock;
        public static float Dt => Time.deltaTime * Mathf.Max(0.0001f, Speed);
    }

    /// <summary>
    /// Moves one unit miniature on the board: walking from tile to tile, stepping out of a building, popping in,
    /// fighting, working a loot spot and falling over when it's removed. Plays the rigged model's clips
    /// (Idle, Walk, Attack, Work, Hit, Cheer, see Tools/Blender/rig_units.py) when it has them.
    /// Positions are local to the board's piece root.
    /// </summary>
    public class PieceMotion : MonoBehaviour
    {
        public string UnitId;
        public Vector3 Home;            // where the piece rests (local)
        public Vector3 BaseScale;
        /// <summary>True while walking; Remaining holds the points still ahead (the last one is Home).</summary>
        public bool Walking { get; private set; }
        public readonly List<Vector3> Remaining = new List<Vector3>();

        private Animation _anim;
        private IdleCritterAnimator _idle;
        private Coroutine _move, _act;

        void Awake()
        {
            _idle = GetComponent<IdleCritterAnimator>();
        }

        void Start()
        {
            _anim = GetComponentInChildren<Animation>();
            if (_anim == null) return;
            _anim.playAutomatically = false;
            _anim.cullingType = AnimationCullingType.BasedOnRenderers;
            string idle = Clip("Idle");
            if (idle == null) return;
            var st = _anim[idle];
            st.wrapMode = WrapMode.Loop;
            // the same phase across board rebuilds, so the idle doesn't jump when the pieces are redrawn
            st.time = (Time.time + Mathf.Abs((UnitId ?? name).GetHashCode() % 997) * 0.013f) % Mathf.Max(0.1f, st.length);
            if (!Walking && _act == null && _move == null) _anim.Play(idle);
        }

        // ------------------------------------------------------------------ clips
        private string Clip(string n)
        {
            if (_anim == null) return null;
            foreach (AnimationState s in _anim)
                if (s.name == n || s.name.EndsWith("|" + n)) return s.name;
            return null;
        }

        public void PlayClip(string n, bool loop, float fade = 0.12f)
        {
            if (_anim == null) _anim = GetComponentInChildren<Animation>();
            string c = Clip(n);
            if (c == null) return;
            var st = _anim[c];
            st.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
            st.speed = BoardAnim.Enabled ? BoardAnim.Speed : 1f;
            st.time = 0f;
            _anim.CrossFade(c, fade);
            if (!loop) BackToIdle(true);
        }

        private void BackToIdle(bool queued)
        {
            string idle = Clip("Idle");
            if (idle == null) return;
            _anim[idle].wrapMode = WrapMode.Loop;
            _anim[idle].speed = 1f;
            if (queued) _anim.CrossFadeQueued(idle, 0.15f);
            else _anim.CrossFade(idle, 0.2f);
        }

        private void HoldStill(bool still)
        {
            if (_idle != null) { _idle.enabled = !still; if (!still) _idle.BaseY = Home.y; }
        }

        private static Quaternion Facing(Vector3 dir)
        {
            dir.y = 0f;
            // the miniatures face -Z when unturned (toward the default camera)
            return dir.sqrMagnitude < 1e-6f ? Quaternion.identity : Quaternion.LookRotation(-dir.normalized);
        }

        private IEnumerator TurnTo(Quaternion q, float time)
        {
            var from = transform.localRotation;
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / time)
            {
                transform.localRotation = Quaternion.Slerp(from, q, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            transform.localRotation = q;
        }

        // ------------------------------------------------------------------ walking
        /// <summary>Hops along the points (local positions; the last is where it ends up), one hop per tile.</summary>
        public void Walk(List<Vector3> points, float delay, float tileStep, bool fromBuilding = false)
        {
            if (_move != null) StopCoroutine(_move);
            _move = StartCoroutine(WalkRoutine(points, delay, tileStep, fromBuilding));
        }

        private IEnumerator WalkRoutine(List<Vector3> pts, float delay, float tileStep, bool fromBuilding)
        {
            Walking = true;
            HoldStill(true);
            Remaining.Clear();
            for (int i = 1; i < pts.Count; i++) Remaining.Add(pts[i]);
            transform.localPosition = pts[0];
            if (fromBuilding) transform.localScale = BaseScale * 0.25f;
            for (float w = 0f; w < delay; w += BoardAnim.Dt) yield return null;
            PlayClip("Walk", true);
            Vector3 start = pts[0];
            for (int i = 1; i < pts.Count; i++)
            {
                Vector3 a = transform.localPosition, b = pts[i];
                float dist = Vector3.Distance(new Vector3(a.x, 0f, a.z), new Vector3(b.x, 0f, b.z));
                float rel = Mathf.Clamp(dist / Mathf.Max(0.01f, tileStep), 0.25f, 1.3f);
                float dur = 0.42f * Mathf.Sqrt(rel);
                float hop = 0.30f * tileStep * 0.35f * rel;
                var face = Facing(b - a);
                for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
                {
                    var p = Vector3.Lerp(a, b, t);
                    p.y += Mathf.Sin(t * Mathf.PI) * hop;
                    transform.localPosition = p;
                    transform.localRotation = Quaternion.Slerp(transform.localRotation, face, Mathf.Clamp01(BoardAnim.Dt * 14f));
                    if (fromBuilding) transform.localScale = BaseScale * Mathf.Lerp(0.25f, 1f, Mathf.Clamp01((i - 1 + t) / Mathf.Max(1, pts.Count - 1) * 1.6f));
                    yield return null;
                }
                transform.localPosition = b;
                if (Remaining.Count > 0) Remaining.RemoveAt(0);
            }
            transform.localScale = BaseScale;
            transform.localPosition = Home;
            Walking = false;
            BackToIdle(false);
            yield return TurnTo(Quaternion.identity, 0.18f);
            HoldStill(false);
            _move = null;
        }

        /// <summary>A leap (a Frog's bounce, a catapult launch, a flight): one high arc from where it was to Home, with a
        /// little squash on landing.</summary>
        public void Leap(Vector3 from, float delay, float height)
        {
            if (_move != null) StopCoroutine(_move);
            _move = StartCoroutine(LeapRoutine(from, delay, height));
        }

        private IEnumerator LeapRoutine(Vector3 from, float delay, float height)
        {
            Walking = true; HoldStill(true);
            Remaining.Clear(); Remaining.Add(Home);
            transform.localPosition = from;
            for (float w = 0f; w < delay; w += BoardAnim.Dt) yield return null;
            var face = Facing(Home - from);
            float dist = Vector3.Distance(new Vector3(from.x, 0f, from.z), new Vector3(Home.x, 0f, Home.z));
            float dur = Mathf.Clamp(0.45f + dist * 0.06f, 0.5f, 1.1f);
            PlayClip("Walk", true);
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                var p = Vector3.Lerp(from, Home, t);
                p.y += 4f * t * (1f - t) * height;
                transform.localPosition = p;
                transform.localRotation = Quaternion.Slerp(transform.localRotation, face, Mathf.Clamp01(BoardAnim.Dt * 12f));
                yield return null;
            }
            transform.localPosition = Home;
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / 0.18f)
            {
                float sq = Mathf.Sin(t * Mathf.PI) * 0.18f;
                transform.localScale = new Vector3(BaseScale.x * (1f + sq), BaseScale.y * (1f - sq), BaseScale.z * (1f + sq));
                yield return null;
            }
            transform.localScale = BaseScale;
            Walking = false; Remaining.Clear();
            BackToIdle(false);
            yield return TurnTo(Quaternion.identity, 0.18f);
            HoldStill(false);
            _move = null;
        }

        /// <summary>Through the tunnels: sinks into the ground where it was (a puff of earth), then pushes up out of the
        /// ground at Home.</summary>
        public void Burrow(Vector3 from, float delay, Func<Vector3, float, GameObject> puff)
        {
            if (_move != null) StopCoroutine(_move);
            _move = StartCoroutine(BurrowRoutine(from, delay, puff));
        }

        private IEnumerator BurrowRoutine(Vector3 from, float delay, Func<Vector3, float, GameObject> puff)
        {
            Walking = true; HoldStill(true);
            Remaining.Clear(); Remaining.Add(Home);
            transform.localPosition = from;
            for (float w = 0f; w < delay; w += BoardAnim.Dt) yield return null;
            float depth = 0.6f * Mathf.Max(0.2f, BaseScale.y);
            puff?.Invoke(from, 0.5f);
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / 0.4f)
            {
                transform.localPosition = from + Vector3.down * depth * t * t;
                transform.localRotation = Quaternion.Euler(0f, t * 220f, 0f);
                transform.localScale = BaseScale * Mathf.Lerp(1f, 0.6f, t);
                yield return null;
            }
            transform.localScale = Vector3.zero;
            for (float w = 0f; w < 0.25f; w += BoardAnim.Dt) yield return null;
            transform.localPosition = Home + Vector3.down * depth;
            puff?.Invoke(Home, 0.5f);
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / 0.45f)
            {
                float e = Mathf.SmoothStep(0f, 1f, t);
                transform.localPosition = Home + Vector3.down * depth * (1f - e) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.06f;
                transform.localScale = BaseScale * Mathf.Lerp(0.6f, 1f, e);
                transform.localRotation = Quaternion.Euler(0f, (1f - e) * 200f, 0f);
                yield return null;
            }
            transform.localPosition = Home; transform.localScale = BaseScale; transform.localRotation = Quaternion.identity;
            Walking = false; Remaining.Clear();
            PlayClip("Cheer", false);
            HoldStill(false);
            _move = null;
        }

        /// <summary>A drumbeat or a quake: the piece jolts up and settles (only while it is standing still).</summary>
        public void Bump(float delay, float amp)
        {
            if (Dying || Walking || _move != null || _act != null) return;
            _move = StartCoroutine(BumpRoutine(delay, amp));
        }

        private IEnumerator BumpRoutine(float delay, float amp)
        {
            for (float w = 0f; w < delay; w += BoardAnim.Dt) yield return null;
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / 0.22f)
            {
                transform.localPosition = Home + Vector3.up * Mathf.Sin(t * Mathf.PI) * amp;
                float sq = Mathf.Sin(t * Mathf.PI * 2f) * 0.06f;
                transform.localScale = new Vector3(BaseScale.x * (1f - sq), BaseScale.y * (1f + sq), BaseScale.z * (1f - sq));
                yield return null;
            }
            transform.localPosition = Home; transform.localScale = BaseScale;
            _move = null;
        }

        /// <summary>Slides to Home from where it was drawn last (the pieces on a tile shuffled).</summary>
        public void Slide(Vector3 from)
        {
            if (_move != null) StopCoroutine(_move);
            _move = StartCoroutine(SlideRoutine(from));
        }

        private IEnumerator SlideRoutine(Vector3 from)
        {
            HoldStill(true);
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / 0.25f)
            {
                transform.localPosition = Vector3.Lerp(from, Home, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            transform.localPosition = Home;
            HoldStill(false);
            _move = null;
        }

        /// <summary>A summoned or placed piece: springs up from nothing.</summary>
        public void PopIn(float delay)
        {
            if (_move != null) StopCoroutine(_move);
            _move = StartCoroutine(PopRoutine(delay));
        }

        private IEnumerator PopRoutine(float delay)
        {
            HoldStill(true);
            transform.localScale = Vector3.zero;
            for (float w = 0f; w < delay; w += BoardAnim.Dt) yield return null;
            PlayClip("Cheer", false);
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / 0.4f)
            {
                float s = t < 0.7f ? Mathf.SmoothStep(0f, 1.18f, t / 0.7f) : Mathf.Lerp(1.18f, 1f, (t - 0.7f) / 0.3f);
                transform.localScale = BaseScale * s;
                yield return null;
            }
            transform.localScale = BaseScale;
            HoldStill(false);
            _move = null;
        }

        /// <summary>A summoned special unit: rises out of the ground with a spin, after its summoning effect has begun.</summary>
        public void SummonIn(float delay)
        {
            if (_move != null) StopCoroutine(_move);
            _move = StartCoroutine(SummonRoutine(delay));
        }

        private IEnumerator SummonRoutine(float delay)
        {
            HoldStill(true);
            transform.localScale = Vector3.zero;
            for (float w = 0f; w < delay; w += BoardAnim.Dt) yield return null;
            var rot0 = transform.localRotation;
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / 0.75f)
            {
                float e = Mathf.SmoothStep(0f, 1f, t);
                transform.localScale = BaseScale * (t < 0.8f ? Mathf.Lerp(0.2f, 1.15f, t / 0.8f) : Mathf.Lerp(1.15f, 1f, (t - 0.8f) / 0.2f));
                transform.localPosition = Home + Vector3.down * 0.25f * (1f - e) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.12f;
                transform.localRotation = rot0 * Quaternion.Euler(0f, 360f * (1f - e), 0f);
                yield return null;
            }
            transform.localScale = BaseScale;
            transform.localPosition = Home;
            transform.localRotation = rot0;
            PlayClip("Cheer", false);
            HoldStill(false);
            _move = null;
        }

        /// <summary>Uses an ability: turns toward the target (a local direction; zero = straight ahead), winds up and casts.</summary>
        public void Cast(Vector3 toward, float delay)
        {
            if (Dying) return;
            if (_act != null) StopCoroutine(_act);
            _act = StartCoroutine(CastRoutine(toward, delay));
        }

        private IEnumerator CastRoutine(Vector3 toward, float delay)
        {
            while (Walking) yield return null;
            for (float w = 0f; w < delay; w += BoardAnim.Dt) yield return null;
            HoldStill(true);
            var face = Facing(toward);
            if (_anim == null) _anim = GetComponentInChildren<Animation>();
            if (Clip("Cast") != null) PlayClip("Cast", false, 0.08f);
            else PlayClip("Attack", false, 0.08f);
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / 0.8f)
            {
                transform.localRotation = Quaternion.Slerp(transform.localRotation, face, Mathf.Clamp01(BoardAnim.Dt * 10f));
                // a little hop as the power leaves it (static models have no clip, so this is all they do)
                transform.localPosition = Home + Vector3.up * (t > 0.35f && t < 0.75f ? Mathf.Sin((t - 0.35f) / 0.4f * Mathf.PI) * 0.06f : 0f);
                yield return null;
            }
            transform.localPosition = Home;
            yield return TurnTo(Quaternion.identity, 0.25f);
            HoldStill(false);
            _act = null;
        }

        // ------------------------------------------------------------------ battle and loot (timed on BoardAnim.Clock so
        // they carry on smoothly when the board is redrawn in the middle)
        /// <summary>Lunges toward 'toward' (a local direction) and back, again and again until the clock reaches 'end'.</summary>
        public void Fight(Vector3 toward, float start, float end, float phase, float reach)
        {
            if (_act != null) StopCoroutine(_act);
            _act = StartCoroutine(FightRoutine(toward, start, end, phase, reach));
        }

        private IEnumerator FightRoutine(Vector3 toward, float start, float end, float phase, float reach)
        {
            while (Walking) yield return null;
            HoldStill(true);
            var face = Facing(toward);
            const float cycle = 0.85f, strike = 0.38f;
            int lastSwing = -1;
            while (BoardAnim.Clock < end)
            {
                float e = BoardAnim.Clock - start - phase;
                float off = 0f;
                if (e >= 0f)
                {
                    int swing = Mathf.FloorToInt(e / cycle);
                    float c = e - swing * cycle;
                    if (swing != lastSwing && c < strike) { lastSwing = swing; PlayClip("Attack", false, 0.06f); }
                    if (c < strike) off = Mathf.Sin(c / strike * Mathf.PI) * reach;
                }
                transform.localPosition = Home + toward.normalized * off;
                transform.localRotation = Quaternion.Slerp(transform.localRotation, face, Mathf.Clamp01(BoardAnim.Dt * 10f));
                yield return null;
            }
            transform.localPosition = Home;
            if (Dying) { _act = null; yield break; }   // knocked out: it falls over from here
            yield return TurnTo(Quaternion.identity, 0.2f);
            HoldStill(false);
            _act = null;
        }

        /// <summary>Title art only: stops everything and holds a clip frozen part-way through (t01 of its length), turned
        /// 'turn' degrees about Y and leaning toward its foe, so the picture shows the units mid-strike.</summary>
        public void FreezePose(string clip, float t01, float turn, Vector3 lunge)
        {
            StopAllCoroutines();
            _act = null; _move = null;
            HoldStill(true);
            transform.localRotation = Quaternion.Euler(0f, turn, 0f);
            transform.localPosition = Home + lunge;
            if (_anim == null) _anim = GetComponentInChildren<Animation>();
            string c = Clip(clip) ?? Clip("Attack");
            if (_anim == null || c == null) return;
            _anim.Stop();
            var st = _anim[c];
            st.enabled = true; st.weight = 1f; st.speed = 0f;
            st.time = Mathf.Clamp01(t01) * st.length;
            _anim.Play(c);
            st.speed = 0f;
            _anim.Sample();
        }

        /// <summary>Retribution: dragged down into the water, held under, then bobs back up (if it survived).</summary>
        public void Sink(float delay = 0f)
        {
            if (Dying) return;
            if (_act != null) StopCoroutine(_act);
            _act = StartCoroutine(SinkRoutine(delay));
        }
        private IEnumerator SinkRoutine(float delay)
        {
            for (float w = 0f; w < delay; w += BoardAnim.Dt) yield return null;
            HoldStill(true);
            var start = transform.localPosition;
            float depth = 0.55f * transform.lossyScale.y;
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / 0.7f)
            {
                float k = t * t;
                transform.localPosition = start + Vector3.down * depth * k + new Vector3(Mathf.Sin(t * 30f) * 0.02f, 0f, 0f);
                transform.localRotation = Quaternion.Euler(Mathf.Sin(t * 20f) * 12f, 0f, Mathf.Cos(t * 17f) * 10f);
                yield return null;
            }
            for (float w = 0f; w < 0.5f; w += BoardAnim.Dt) yield return null;
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / 0.6f)
            {
                transform.localPosition = start + Vector3.down * depth * (1f - t) * (1f - t);
                transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 12f) * 6f * (1f - t));
                yield return null;
            }
            transform.localPosition = start;
            transform.localRotation = Quaternion.identity;
            HoldStill(false);
            _act = null;
        }

        /// <summary>Winners cheer, losers flinch (after the battle dice).</summary>
        public void React(bool won) => PlayClip(won ? "Cheer" : "Hit", false);

        /// <summary>Faces the loot spot and works it (chop, dig, reel) until the clock reaches 'end', then cheers.</summary>
        public void Work(Vector3 toward, float end)
        {
            if (_act != null) StopCoroutine(_act);
            _act = StartCoroutine(WorkRoutine(toward, end));
        }

        private IEnumerator WorkRoutine(Vector3 toward, float end)
        {
            while (Walking) yield return null;
            HoldStill(true);
            var face = Facing(toward);
            PlayClip("Work", true);
            while (BoardAnim.Clock < end)
            {
                transform.localRotation = Quaternion.Slerp(transform.localRotation, face, Mathf.Clamp01(BoardAnim.Dt * 8f));
                yield return null;
            }
            PlayClip("Cheer", false);
            yield return TurnTo(Quaternion.identity, 0.25f);
            HoldStill(false);
            _act = null;
        }

        // ------------------------------------------------------------------ removal
        /// <summary>This piece has left the board: flinch, tip over, sink and vanish in a puff. Waits while 'hold' is true
        /// (the battle result on screen, its own side still fighting).</summary>
        public bool Dying { get; private set; }

        public void Die(Func<bool> hold, Func<Vector3, float, GameObject> puff)
        {
            Dying = true;
            foreach (var c in GetComponentsInChildren<Collider>()) Destroy(c);
            var tag = GetComponent<PieceRef>();
            if (tag != null) Destroy(tag);
            if (_move != null) StopCoroutine(_move);
            if (_act != null) StopCoroutine(_act);
            StartCoroutine(DieRoutine(hold, puff));
        }

        private IEnumerator DieRoutine(Func<bool> hold, Func<Vector3, float, GameObject> puff)
        {
            HoldStill(true);
            float waited = 0f;
            while (hold != null && hold() && waited < 40f) { waited += Time.unscaledDeltaTime; yield return null; }
            PlayClip("Hit", false, 0.05f);
            for (float w = 0f; w < 0.22f; w += BoardAnim.Dt) yield return null;
            var from = transform.localRotation;
            var to = from * Quaternion.Euler(-82f, 0f, 0f);   // falls over backwards
            var p0 = transform.localPosition;
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / 0.35f)
            {
                float k = t * t;
                transform.localRotation = Quaternion.Slerp(from, to, k);
                transform.localPosition = p0 + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.06f;
                yield return null;
            }
            transform.localRotation = to;
            for (float w = 0f; w < 0.25f; w += BoardAnim.Dt) yield return null;
            puff?.Invoke(transform.localPosition, BaseScale.x);
            var s0 = transform.localScale;
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / 0.35f)
            {
                transform.localScale = s0 * (1f - t);
                transform.localPosition = p0 + Vector3.down * 0.15f * t;
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
