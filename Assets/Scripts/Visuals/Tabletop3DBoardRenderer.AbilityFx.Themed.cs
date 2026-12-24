using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Engine;

namespace CrittersOfCalamity.Visuals
{
    /// <summary>
    /// The shaped pieces the themed ability animations are made of: things that are thrown (gems, coins, posters),
    /// silk that wraps a target, a chrysalis that forms and cracks, claw marks, horn blasts, whipping vines, fishing lines,
    /// holes and mounds of earth, a hand of dirt, petals that unfurl, a predator's shadow, a shop awning, a water arch, a
    /// banner, grinding stones, ground cracks, a nest and a clay tablet. Same chunky primitive style as the rest.
    /// </summary>
    public partial class Tabletop3DBoardRenderer
    {
        /// <summary>Editor checks: plays an ability's animation as if the seat had just used it.</summary>
        public void DebugAbilityFx(int seat, string id, HexCoord a, HexCoord b) => OnAbilityAnim(seat, id, a, b);

        private static float Ease(float t) => 1f - (1f - t) * (1f - t);
        private static float Fade01(float t, float from = 0.65f) => 1f - Mathf.Clamp01((t - from) / (1f - from));

        // ------------------------------------------------------------------ things in the air
        /// <summary>A made object (a gem, a coin, a poster, a crate) thrown along an arc, tumbling, then gone.</summary>
        private IEnumerator Throw(Vector3 from, Vector3 to, float arc, float dur, Func<Transform, Transform> make, float spin = 540f, float hold = 0.15f)
        {
            var root = FxNode("Throw", from);
            var obj = make(root);
            var s0 = obj.localScale;
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                obj.localPosition = Vector3.Lerp(Vector3.zero, to - from, t) + Vector3.up * arc * K * 4f * t * (1f - t);
                obj.localRotation = Quaternion.Euler(t * spin, t * spin * 0.6f, 0f);
                yield return null;
            }
            obj.localPosition = to - from;
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / Mathf.Max(0.05f, hold)) { obj.localScale = s0 * (1f - t); yield return null; }
            Destroy(root.gameObject);
        }

        private Transform MakeGem(Transform root, Color c, float size)
        {
            var g = Prop(root, PrimitiveType.Cube, Vector3.zero, Vector3.one * size * K, new Vector3(45f, 0f, 45f), c, 0.95f);
            Prop(g, PrimitiveType.Cube, new Vector3(0.25f, 0.25f, -0.25f), Vector3.one * 0.35f, Vector3.zero, Color.Lerp(c, Color.white, 0.7f), 0.95f);
            return g;
        }

        private Transform MakeCoin(Transform root, float size) =>
            Prop(root, PrimitiveType.Cylinder, Vector3.zero, new Vector3(size, size * 0.15f, size) * K, new Vector3(90f, 0f, 0f), Palette.AuthorityGold, 0.85f);

        private Transform MakeCrate(Transform root, float size)
        {
            var c = Prop(root, PrimitiveType.Cube, Vector3.zero, Vector3.one * size * K, Vector3.zero, Palette.WoodPlank, 0.3f);
            Prop(c, PrimitiveType.Cube, Vector3.zero, new Vector3(1.04f, 0.18f, 1.04f), Vector3.zero, Palette.TableOak, 0.3f);
            return c;
        }

        /// <summary>A four-point star that flares and turns (a shiny catching the light, a coin's gleam).</summary>
        private IEnumerator Glint(Vector3 at, Color c, float size, float dur)
        {
            var root = FxNode("Glint", at);
            var a = Prop(root, PrimitiveType.Cube, Vector3.zero, Vector3.zero, Vector3.zero, Color.Lerp(c, Color.white, 0.6f), 0.95f);
            var b = Prop(root, PrimitiveType.Cube, Vector3.zero, Vector3.zero, Vector3.zero, Color.Lerp(c, Color.white, 0.6f), 0.95f);
            var core = Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.zero, Vector3.zero, Color.white, 0.95f);
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float s = Mathf.Sin(t * Mathf.PI) * size * K;
                a.localScale = new Vector3(s, s * 0.08f, s * 0.08f);
                b.localScale = new Vector3(s * 0.08f, s, s * 0.08f);
                core.localScale = Vector3.one * s * 0.22f;
                root.localRotation = Quaternion.Euler(0f, 0f, t * 90f);
                yield return null;
            }
            Destroy(root.gameObject);
        }

        // ------------------------------------------------------------------ on the ground
        /// <summary>A drumbeat or quake: a wide ring of dust thumps out across the ground and the pieces on the tile jolt.</summary>
        private IEnumerator Shockwave(HexCoord tile, Color c, float radius, float dur, float bump = 0.06f)
        {
            var at = TileTop(tile);
            foreach (var m in UnitMotionsOn(tile)) m.Bump(0f, bump * K);
            Fx(Ring(at, c, radius, dur, 24));
            Fx(Burst(at, Color.Lerp(c, Palette.CharredGround, 0.5f), 10, radius * 0.7f, 0.15f, dur * 0.8f, 0.04f, cube: true));
            yield break;
        }

        /// <summary>Thin dark cracks that split out across the ground from a point, then close.</summary>
        private IEnumerator Crack(Vector3 at, Color c, int n, float length, float dur)
        {
            var root = FxNode("Crack", at + Vector3.up * 0.02f * K);
            var bits = new List<(Transform t, float len, float ang)>();
            for (int i = 0; i < n; i++)
            {
                float ang = i * 360f / n + (i * 47) % 30;
                var b = Prop(root, PrimitiveType.Cube, Vector3.zero, Vector3.zero, new Vector3(0f, ang, 0f), c, 0.1f);
                bits.Add((b, length * (0.6f + 0.4f * ((i * 3) % 5) / 5f), ang));
            }
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float g = Ease(Mathf.Clamp01(t / 0.35f)) * Fade01(t);
                foreach (var b in bits)
                {
                    float l = b.len * g * K;
                    b.t.localScale = new Vector3(0.035f * K, 0.012f * K, l);
                    b.t.localPosition = Quaternion.Euler(0f, b.ang, 0f) * Vector3.forward * l * 0.5f;
                }
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>A dark hole opens in the ground (dirt spraying round its lip) and closes again.</summary>
        private IEnumerator Cave(Vector3 at, float size, float dur)
        {
            var root = FxNode("Cave", at + Vector3.up * 0.015f * K);
            var hole = Prop(root, PrimitiveType.Cylinder, Vector3.zero, Vector3.zero, Vector3.zero, new Color(0.08f, 0.06f, 0.05f), 0.05f);
            var lip = Prop(root, PrimitiveType.Cylinder, Vector3.down * 0.002f, Vector3.zero, Vector3.zero, Palette.CharredGround, 0.1f);
            Fx(Burst(at, Palette.CharredGround, 12, size * 1.4f, 0.4f, dur * 0.6f, 0.05f, cube: true));
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float o = Mathf.Sin(Mathf.Clamp01(t * 1.2f) * Mathf.PI) * size * K;
                hole.localScale = new Vector3(o, 0.01f * K, o);
                lip.localScale = new Vector3(o * 1.35f, 0.008f * K, o * 1.35f);
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>A mound of earth heaves up and crumbles away (something burrowing just under it).</summary>
        private IEnumerator Mound(Vector3 at, Color c, float size, float dur)
        {
            var root = FxNode("Mound", at);
            var m = Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.zero, Vector3.zero, c, 0.1f);
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float g = t < 0.6f ? Ease(t / 0.6f) : 1f;
                float crumble = Mathf.Clamp01((t - 0.6f) / 0.4f);
                m.localScale = new Vector3(size, size * 0.55f * g * (1f - crumble), size) * K * (0.5f + 0.5f * g);
                m.localPosition = new Vector3(Mathf.Sin(t * 50f) * 0.01f * K, 0f, 0f);
                yield return null;
            }
            Fx(Burst(at, c, 10, size * 1.2f, 0.4f, 0.5f, 0.05f, cube: true));
            Destroy(root.gameObject);
        }

        /// <summary>A hand of earth (or bone) reaches up out of the ground, grabs and pulls back down.</summary>
        private IEnumerator Hand(Vector3 at, Color c, float size, float dur)
        {
            var root = FxNode("Hand", at);
            var palm = Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.zero, Vector3.zero, c, 0.2f);
            var fingers = new List<Transform>();
            for (int i = 0; i < 4; i++) fingers.Add(Prop(root, PrimitiveType.Capsule, Vector3.zero, Vector3.zero, Vector3.zero, c, 0.2f));
            Fx(Burst(at, Palette.CharredGround, 8, 0.4f, 0.3f, 0.5f, 0.05f, cube: true));
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float up = t < 0.35f ? Ease(t / 0.35f) : t < 0.7f ? 1f : 1f - Ease((t - 0.7f) / 0.3f);
                float grip = Mathf.Clamp01((t - 0.35f) / 0.2f);
                float s = size * K;
                palm.localPosition = Vector3.up * (up * 0.35f - 0.15f) * s;
                palm.localScale = new Vector3(0.5f, 0.35f, 0.3f) * s * Mathf.Clamp01(up * 3f);
                for (int i = 0; i < 4; i++)
                {
                    float ang = (i - 1.5f) * 22f;
                    var basePos = palm.localPosition + new Vector3((i - 1.5f) * 0.12f * s, 0.2f * s, 0f);
                    fingers[i].localPosition = basePos + Quaternion.Euler(-grip * 70f, 0f, ang) * Vector3.up * 0.18f * s;
                    fingers[i].localRotation = Quaternion.Euler(-grip * 70f, 0f, ang);
                    fingers[i].localScale = new Vector3(0.09f, 0.18f, 0.09f) * s * Mathf.Clamp01(up * 3f);
                }
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>Claw marks: three slashes rake across the tile and fade.</summary>
        private IEnumerator Slash(Vector3 at, Color c, float size, float dur)
        {
            var root = FxNode("Slash", at + Vector3.up * 0.3f * K);
            root.localRotation = Quaternion.Euler(0f, 0f, 35f);
            var marks = new List<Transform>();
            for (int i = 0; i < 3; i++) marks.Add(Prop(root, PrimitiveType.Cube, Vector3.zero, Vector3.zero, Vector3.zero, c, 0.6f));
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                for (int i = 0; i < 3; i++)
                {
                    float u = Mathf.Clamp01((t - i * 0.08f) / 0.25f);
                    float l = Ease(u) * size * K, f = Fade01(t, 0.5f);
                    marks[i].localScale = new Vector3(0.035f * K * f, l, 0.02f * K);
                    marks[i].localPosition = new Vector3((i - 1) * 0.1f * K, size * K * 0.5f - l * 0.5f, -0.25f * K);
                }
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>A horn blast or drum call: arcs of sound pulse out in one direction (a cone of beads).</summary>
        private IEnumerator Cone(Vector3 from, Vector3 toward, Color c, int waves, float reach, float dur)
        {
            var dir = toward - from; dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.back;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            for (int w = 0; w < waves; w++) Fx(ConeWave(from, yaw, c, reach, dur), w * dur * 0.3f);
            yield break;
        }

        private IEnumerator ConeWave(Vector3 from, float yaw, Color c, float reach, float dur)
        {
            var root = FxNode("Cone", from);
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            const int n = 9;
            var beads = new List<Transform>();
            for (int i = 0; i < n; i++) beads.Add(Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.zero, Vector3.zero, c, 0.6f));
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float r = Ease(t) * reach * K, half = 30f + 15f * t;
                for (int i = 0; i < n; i++)
                {
                    float a = Mathf.Lerp(-half, half, i / (float)(n - 1)) * Mathf.Deg2Rad;
                    beads[i].localPosition = new Vector3(Mathf.Sin(a) * r, Mathf.Sin(i / (float)(n - 1) * Mathf.PI) * 0.08f * K, Mathf.Cos(a) * r);
                    beads[i].localScale = Vector3.one * 0.07f * K * Fade01(t, 0.4f);
                }
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>A vine (or a lash, a tentacle) whips out from one point to another in a wave, cracks and pulls back.</summary>
        private IEnumerator Whip(Vector3 from, Vector3 to, Color c, float dur, Color? tip = null)
        {
            var root = FxNode("Whip", from);
            const int n = 14;
            var segs = new List<Transform>();
            for (int i = 0; i < n; i++)
                segs.Add(Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.zero, Vector3.zero, i == n - 1 && tip.HasValue ? tip.Value : c, 0.4f));
            var span = to + Vector3.up * 0.2f * K - from;
            var side = Vector3.Cross(span.normalized, Vector3.up);
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float reach = t < 0.45f ? Ease(t / 0.45f) : 1f - Ease((t - 0.55f) / 0.45f) * (t > 0.55f ? 1f : 0f);
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)(n - 1) * reach;
                    var p = span * u + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.35f * K + side * Mathf.Sin(u * 9f - t * 18f) * 0.08f * K * (1f - u);
                    segs[i].localPosition = p;
                    segs[i].localScale = Vector3.one * Mathf.Lerp(0.09f, 0.04f, i / (float)n) * K * (reach > 0.02f ? 1f : 0f);
                }
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>A line is cast out to a point (a bead string in an arc), a splash, and something is reeled back in on it.</summary>
        private IEnumerator Line(Vector3 from, Vector3 to, Color line, Func<Transform, Transform> catchMake, float dur)
        {
            var root = FxNode("Line", from);
            const int n = 16;
            var beads = new List<Transform>();
            for (int i = 0; i < n; i++) beads.Add(Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.zero, Vector3.zero, line, 0.5f));
            var span = to - from;
            Func<float, float, Vector3> pt = (u, sag) => span * u + Vector3.up * (4f * u * (1f - u) * sag) * K;
            // cast
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / (dur * 0.35f))
            {
                for (int i = 0; i < n; i++) { float u = i / (float)(n - 1) * t; beads[i].localPosition = pt(u, 0.6f); beads[i].localScale = Vector3.one * 0.025f * K; }
                yield return null;
            }
            Fx(Ring(to, Palette.SnowWhite, 0.5f, 0.5f));
            Fx(Drop(to, Palette.RiverTile, 6, 0.4f, 0.04f, false));
            var fish = catchMake(root);
            // reel in
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / (dur * 0.65f))
            {
                float u = 1f - Ease(t);
                fish.localPosition = pt(u, 0.6f + 0.3f * t);
                fish.localRotation = Quaternion.Euler(Mathf.Sin(t * 30f) * 30f, t * 200f, 0f);
                for (int i = 0; i < n; i++) beads[i].localPosition = pt(i / (float)(n - 1) * u, 0.6f + 0.3f * t);
                yield return null;
            }
            Destroy(root.gameObject);
        }

        private Transform MakeFish(Transform root)
        {
            var f = Prop(root, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.10f, 0.06f, 0.22f) * K, Vector3.zero, new Color(0.55f, 0.70f, 0.78f), 0.8f);
            Prop(f, PrimitiveType.Cube, new Vector3(0f, 0f, -0.6f), new Vector3(0.1f, 0.9f, 0.3f), new Vector3(0f, 0f, 45f), new Color(0.40f, 0.55f, 0.65f), 0.6f);
            return f;
        }

        /// <summary>Petals unfurl out of the ground in a turning spiral and drift.</summary>
        private IEnumerator Unfurl(Vector3 at, Color c, int n, float radius, float dur)
        {
            var root = FxNode("Unfurl", at + Vector3.up * 0.05f * K);
            var petals = new List<Transform>();
            for (int i = 0; i < n; i++) petals.Add(Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.zero, Vector3.zero, Color.Lerp(c, Color.white, (i % 3) * 0.15f), 0.4f));
            var heart = Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.zero, Vector3.zero, Palette.EmberYellow, 0.5f);
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float open = Ease(Mathf.Clamp01(t / 0.55f));
                for (int i = 0; i < n; i++)
                {
                    float ang = i * 360f / n + t * 60f;
                    var dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                    petals[i].localPosition = dir * radius * K * 0.5f * open + Vector3.up * (0.12f + t * 0.25f) * K;
                    petals[i].localRotation = Quaternion.LookRotation(dir) * Quaternion.Euler(Mathf.Lerp(80f, 15f, open), 0f, 0f);
                    petals[i].localScale = new Vector3(0.12f, 0.03f, 0.22f) * K * Fade01(t);
                }
                heart.localPosition = Vector3.up * (0.14f + t * 0.25f) * K;
                heart.localScale = Vector3.one * 0.1f * K * open * Fade01(t);
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>A predator's shadow glides across the ground from one side to the other.</summary>
        private IEnumerator Shadow(Vector3 from, Vector3 to, float size, float dur)
        {
            var root = FxNode("Shadow", from + Vector3.up * 0.02f * K);
            var body = Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.zero, Vector3.zero, new Color(0.05f, 0.06f, 0.04f), 0.05f);
            var wingL = Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.zero, Vector3.zero, new Color(0.05f, 0.06f, 0.04f), 0.05f);
            var wingR = Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.zero, Vector3.zero, new Color(0.05f, 0.06f, 0.04f), 0.05f);
            var dir = to - from; dir.y = 0f;
            root.localRotation = Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir : Vector3.forward);
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float s = size * K * Mathf.Sin(t * Mathf.PI);
                root.localPosition = Vector3.Lerp(from, to, t) + Vector3.up * 0.02f * K;
                body.localScale = new Vector3(0.35f, 0.01f, 1f) * s;
                float flap = 0.8f + 0.2f * Mathf.Sin(t * 14f);
                wingL.localScale = wingR.localScale = new Vector3(0.9f * flap, 0.01f, 0.4f) * s;
                wingL.localPosition = new Vector3(-0.45f, 0f, 0f) * s; wingR.localPosition = new Vector3(0.45f, 0f, 0f) * s;
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>Silk strands spiral in on the target and bind it into a cocoon, which then shrinks away.</summary>
        private IEnumerator Wrap(Vector3 at, Color c, float height, float dur)
        {
            var root = FxNode("Wrap", at);
            const int n = 18;
            var strands = new List<Transform>();
            for (int i = 0; i < n; i++) strands.Add(Prop(root, PrimitiveType.Capsule, Vector3.zero, Vector3.zero, Vector3.zero, c, 0.7f));
            var cocoon = Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.zero, Vector3.zero, Color.Lerp(c, Palette.ParchmentMap, 0.25f), 0.6f);
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float wind = Mathf.Clamp01(t / 0.6f), shut = Mathf.Clamp01((t - 0.45f) / 0.25f), gone = Mathf.Clamp01((t - 0.8f) / 0.2f);
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    float ang = u * 720f + wind * 540f;
                    float r = Mathf.Lerp(0.6f, 0.16f, wind) * K;
                    var p = Quaternion.Euler(0f, ang, 0f) * Vector3.forward * r + Vector3.up * u * height * K;
                    strands[i].localPosition = p;
                    strands[i].localRotation = Quaternion.Euler(0f, ang, 75f);
                    strands[i].localScale = new Vector3(0.03f, 0.10f, 0.03f) * K * (1f - shut);
                }
                cocoon.localPosition = Vector3.up * height * 0.5f * K;
                cocoon.localScale = new Vector3(0.36f, height, 0.36f) * K * Ease(shut) * (1f - gone);
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>A chrysalis shell closes round a unit, glows, then cracks open and sheds its shards.</summary>
        private IEnumerator Shell(Vector3 at, Color shell, Color glow, float height, float dur)
        {
            var root = FxNode("Shell", at);
            var halfA = Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.zero, Vector3.zero, shell, 0.7f);
            var halfB = Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.zero, Vector3.zero, Color.Lerp(shell, Color.black, 0.15f), 0.7f);
            var core = Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.zero, Vector3.zero, glow, 0.9f);
            bool cracked = false;
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float close = Ease(Mathf.Clamp01(t / 0.3f)), open = Mathf.Clamp01((t - 0.65f) / 0.35f);
                float h = height * K;
                var s = new Vector3(0.22f, h * 0.5f / K, 0.4f) * K * close;
                halfA.localScale = halfB.localScale = s;
                float pulse = t > 0.3f && t < 0.65f ? Mathf.Sin((t - 0.3f) * 40f) * 0.01f * K : 0f;
                halfA.localPosition = new Vector3(-0.1f * K - open * 0.25f * K + pulse, h * 0.5f - open * 0.2f * K, 0f);
                halfB.localPosition = new Vector3(0.1f * K + open * 0.25f * K - pulse, h * 0.5f - open * 0.2f * K, 0f);
                halfA.localRotation = Quaternion.Euler(0f, 0f, open * 50f);
                halfB.localRotation = Quaternion.Euler(0f, 0f, -open * 50f);
                core.localPosition = Vector3.up * h * 0.5f;
                core.localScale = Vector3.one * 0.3f * K * Mathf.Clamp01((t - 0.3f) / 0.3f) * (1f - open);
                if (open > 0f && !cracked) { cracked = true; Fx(Burst(at + Vector3.up * h * 0.3f, shell, 10, 0.6f, 0.5f, 0.6f, 0.05f, cube: true)); Fx(Flash(at, glow, 0.7f, 0.4f)); }
                if (open > 0f) { halfA.localScale = halfB.localScale = s * (1f - open); }
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>Three stones grind round each other in a tight orbit, knocking sparks.</summary>
        private IEnumerator Grind(Vector3 at, Color[] cs, float dur)
        {
            var root = FxNode("Grind", at + Vector3.up * 0.45f * K);
            var stones = cs.Select(c => Prop(root, PrimitiveType.Cube, Vector3.zero, Vector3.one * 0.09f * K, new Vector3(20f, 30f, 10f), c, 0.85f)).ToList();
            float nextSpark = 0f;
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float r = Mathf.Lerp(0.25f, 0.07f, Ease(t)) * K;
                for (int i = 0; i < stones.Count; i++)
                {
                    float ang = t * 1080f + i * 360f / stones.Count;
                    stones[i].localPosition = Quaternion.Euler(0f, ang, 0f) * Vector3.forward * r + Vector3.up * Mathf.Sin(t * 30f + i) * 0.03f * K;
                    stones[i].localRotation = Quaternion.Euler(t * 700f + i * 40f, t * 400f, 0f);
                    stones[i].localScale = Vector3.one * 0.09f * K * (1f - Mathf.Clamp01((t - 0.85f) / 0.15f));
                }
                if (t >= nextSpark) { nextSpark += 0.22f; Fx(Burst(at + Vector3.up * 0.35f * K, Palette.EmberYellow, 4, 0.25f, 0.2f, 0.3f, 0.02f)); }
                yield return null;
            }
            Destroy(root.gameObject);
        }

        // ------------------------------------------------------------------ made things
        /// <summary>A wanted poster on a little post pops up out of the ground, wobbles and folds away.</summary>
        private IEnumerator Poster(Vector3 at, Color mark, float dur)
        {
            var root = FxNode("Poster", at + new Vector3(0f, 0f, 0.3f * K));
            var post = Prop(root, PrimitiveType.Cube, Vector3.zero, Vector3.zero, Vector3.zero, Palette.WoodPlank, 0.3f);
            var sheet = Prop(root, PrimitiveType.Cube, Vector3.zero, Vector3.zero, Vector3.zero, Palette.ParchmentMap, 0.3f);
            var face = Prop(sheet, PrimitiveType.Sphere, new Vector3(0f, 0.12f, -0.6f), new Vector3(0.45f, 0.4f, 0.2f), Vector3.zero, mark, 0.3f);
            Prop(sheet, PrimitiveType.Cube, new Vector3(0f, -0.3f, -0.6f), new Vector3(0.7f, 0.08f, 0.2f), Vector3.zero, Palette.InkAccent, 0.3f);
            Prop(sheet, PrimitiveType.Cube, new Vector3(0f, 0.42f, -0.6f), new Vector3(0.6f, 0.06f, 0.2f), Vector3.zero, Palette.InkAccent, 0.3f);
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float up = t < 0.25f ? Ease(t / 0.25f) : 1f, fold = Mathf.Clamp01((t - 0.8f) / 0.2f);
                post.localScale = new Vector3(0.04f, 0.5f * up, 0.04f) * K;
                post.localPosition = Vector3.up * 0.25f * up * K;
                sheet.localScale = new Vector3(0.32f, 0.38f * (1f - fold), 0.02f) * K * up;
                sheet.localPosition = Vector3.up * 0.55f * up * K + Vector3.back * 0.03f * K;
                sheet.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 20f) * 6f * (1f - t));
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>A striped shop awning springs open over the tile, then folds.</summary>
        private IEnumerator Awning(Vector3 at, Color a, Color b, float dur)
        {
            var root = FxNode("Awning", at + Vector3.up * 0.6f * K);
            var strips = new List<Transform>();
            for (int i = 0; i < 5; i++) strips.Add(Prop(root, PrimitiveType.Cube, Vector3.zero, Vector3.zero, Vector3.zero, i % 2 == 0 ? a : b, 0.3f));
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float open = t < 0.3f ? Ease(t / 0.3f) : t > 0.8f ? 1f - (t - 0.8f) / 0.2f : 1f;
                for (int i = 0; i < 5; i++)
                {
                    strips[i].localScale = new Vector3(0.1f, 0.015f, 0.4f * open) * K;
                    strips[i].localPosition = new Vector3((i - 2) * 0.1f * K, -0.08f * open * K, -0.2f * open * K);
                    strips[i].localRotation = Quaternion.Euler(-25f * open, 0f, 0f);
                }
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>A banner on a pole is raised and its flag waves.</summary>
        private IEnumerator Banner(Vector3 at, Color flag, float dur)
        {
            var root = FxNode("Banner", at + new Vector3(0.25f * K, 0f, 0.15f * K));
            var pole = Prop(root, PrimitiveType.Cylinder, Vector3.zero, Vector3.zero, Vector3.zero, Palette.TableOak, 0.3f);
            var cloth = new List<Transform>();
            for (int i = 0; i < 4; i++) cloth.Add(Prop(root, PrimitiveType.Cube, Vector3.zero, Vector3.zero, Vector3.zero, i == 3 ? Palette.AuthorityGold : flag, 0.3f));
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float up = Ease(Mathf.Clamp01(t / 0.3f)) * Fade01(t, 0.8f);
                pole.localScale = new Vector3(0.03f, 0.45f, 0.03f) * K * up;
                pole.localPosition = Vector3.up * 0.45f * K * up;
                for (int i = 0; i < 4; i++)
                {
                    float wave = Mathf.Sin(t * 14f - i * 0.9f) * 0.03f * K * i;
                    cloth[i].localScale = new Vector3(0.08f, i == 3 ? 0.03f : 0.2f, 0.01f) * K * up;
                    cloth[i].localPosition = new Vector3((0.05f + 0.08f * Mathf.Min(i, 2)) * K * up, (0.78f - (i == 3 ? 0.12f : 0f)) * K * up, wave);
                }
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>A welcoming arch of water rises over the tile with lily pads drifting at its feet.</summary>
        private IEnumerator WaterArch(Vector3 at, Color c, float dur)
        {
            var root = FxNode("Arch", at);
            const int n = 16;
            var beads = new List<Transform>();
            for (int i = 0; i < n; i++) beads.Add(Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.zero, Vector3.zero, Color.Lerp(c, Palette.SnowWhite, (i % 3) * 0.2f), 0.9f));
            var pads = new List<Transform>();
            for (int i = 0; i < 3; i++) pads.Add(Prop(root, PrimitiveType.Cylinder, new Vector3((i - 1) * 0.25f, 0.02f, 0.25f) * K, Vector3.zero, Vector3.zero, Palette.LilyPad, 0.4f));
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float g = Ease(Mathf.Clamp01(t / 0.5f)), f = Fade01(t, 0.7f);
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)(n - 1);
                    if (u > g) { beads[i].localScale = Vector3.zero; continue; }
                    float a = u * Mathf.PI;
                    beads[i].localPosition = new Vector3(-Mathf.Cos(a) * 0.45f, Mathf.Sin(a) * 0.55f + 0.05f, Mathf.Sin(t * 10f + i) * 0.02f) * K;
                    beads[i].localScale = Vector3.one * 0.08f * K * f;
                }
                foreach (var p in pads) p.localScale = new Vector3(0.14f, 0.005f, 0.14f) * K * g * f;
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>A ring of twigs settles into a nest on the tile.</summary>
        private IEnumerator Nest(Vector3 at, float dur)
        {
            var root = FxNode("Nest", at + Vector3.up * 0.04f * K);
            const int n = 14;
            var twigs = new List<Transform>();
            for (int i = 0; i < n; i++) twigs.Add(Prop(root, PrimitiveType.Capsule, Vector3.zero, Vector3.zero, Vector3.zero, i % 2 == 0 ? Palette.WoodPlank : Palette.TableOak, 0.2f));
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                for (int i = 0; i < n; i++)
                {
                    float u = Ease(Mathf.Clamp01((t - i * 0.025f) / 0.35f));
                    float ang = i * 360f / n;
                    var dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                    twigs[i].localPosition = dir * 0.28f * K + Vector3.up * (1f - u) * 0.6f * K + Vector3.up * (i % 2) * 0.03f * K;
                    twigs[i].localRotation = Quaternion.Euler(0f, ang + 90f + (i % 3 - 1) * 20f, 90f);
                    twigs[i].localScale = new Vector3(0.035f, 0.14f, 0.035f) * K * Fade01(t, 0.8f);
                }
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>A clay tablet drops onto the tile with a thud and a seal is stamped into it.</summary>
        private IEnumerator Tablet(Vector3 at, Color seal, float dur)
        {
            var root = FxNode("Tablet", at);
            var slab = Prop(root, PrimitiveType.Cube, Vector3.zero, new Vector3(0.32f, 0.05f, 0.42f) * K, Vector3.zero, new Color(0.70f, 0.45f, 0.30f), 0.2f);
            var mark = Prop(slab, PrimitiveType.Cylinder, new Vector3(0f, 0.6f, 0f), Vector3.zero, Vector3.zero, seal, 0.5f);
            for (int i = 0; i < 3; i++) Prop(slab, PrimitiveType.Cube, new Vector3(0f, 0.55f, -0.3f + i * 0.14f - (i == 2 ? 0.6f : 0f)), new Vector3(0.7f, 0.2f, 0.04f), Vector3.zero, new Color(0.45f, 0.28f, 0.18f), 0.2f);
            bool landed = false;
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float fall = Mathf.Clamp01(t / 0.25f);
                slab.localPosition = Vector3.up * (0.04f + (1f - fall * fall) * 0.9f) * K;
                if (fall >= 1f && !landed) { landed = true; Fx(Burst(at, new Color(0.70f, 0.45f, 0.30f), 8, 0.4f, 0.2f, 0.4f, 0.03f, cube: true)); }
                float stamp = Mathf.Clamp01((t - 0.4f) / 0.15f);
                mark.localScale = new Vector3(0.45f, 0.4f, 0.35f) * Ease(stamp);
                slab.localScale = new Vector3(0.32f, 0.05f, 0.42f) * K * Fade01(t, 0.85f);
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>Dust kicked up at each tile a charging unit runs through (an Oh Shiny! charge, a rampage, a shove).</summary>
        private void RouteDust(List<Vector3> pts, float delay, float tileStep)
        {
            float tAt = delay;
            for (int i = 1; i < pts.Count; i++)
            {
                float dist = Vector3.Distance(new Vector3(pts[i - 1].x, 0f, pts[i - 1].z), new Vector3(pts[i].x, 0f, pts[i].z));
                float rel = Mathf.Clamp(dist / Mathf.Max(0.01f, tileStep), 0.25f, 1.3f);
                tAt += 0.42f * Mathf.Sqrt(rel);
                Fx(Burst(pts[i], Palette.CharredGround, 6, 0.35f, 0.15f, 0.4f, 0.035f, cube: true), tAt);
            }
        }
    }
}
