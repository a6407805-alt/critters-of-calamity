#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.UI.Toolkit;

namespace CrittersOfCalamity.Visuals
{
    /// <summary>
    /// Editor-only tool: renders each faction's main special unit (the real 3D miniature, in faction colors) to a
    /// transparent PNG for the UI crests, and writes Portraits.uss pointing each faction's crest at its picture.
    /// Runs in Play mode when Builds/portrait-request.txt exists (the board must be built so materials exist).
    /// Output: Assets/Resources/UIToolkit/Portraits/&lt;faction slug&gt;.png and Assets/Resources/UIToolkit/Portraits.uss.
    /// </summary>
    public static class PortraitRenderer
    {
        const string RequestFile = "Builds/portrait-request.txt";
        const string OutDir = "Assets/Resources/UIToolkit/Portraits";
        const int Size = 256;
        const int Layer = 31;
        static float _nextPoll;

        /// <summary>The unit pictured for each faction, and its model. Goat Cabal shows Faust.</summary>
        static readonly Dictionary<FactionId, (string unit, string model)> Picks = new Dictionary<FactionId, (string, string)>
        {
            { FactionId.CurlyTail, ("curly_tail", "CurlyTail") },
            { FactionId.HordeOfTheMillions, ("king_of_the_millions", "KingOfTheMillions") },
            { FactionId.PlatypusPapacy, ("platy_pope", "PlatyPope") },
            { FactionId.TroubleMakingTanukis, ("band_of_troublemakers", "BandOfTroublemakers") },
            { FactionId.Necromouser, ("necromouser", "Necromouser") },
            { FactionId.FirestartingSquirrels, ("pyromaniac", "Pyromaniac") },
            { FactionId.CapybaraCaravan, ("capybara_trader", "CapybaraTrader") },
            { FactionId.BriaredFlower, ("blooming_briar", "BloomingBriar") },
            { FactionId.GoatCabal, ("faust", "Faust") },
            { FactionId.CarnivorousQueen, ("carnivorous_queen", "CarnivorousQueen") },
            { FactionId.GlacierKingdom, ("emperor_penguin", "EmperorPenguin") },
            { FactionId.Kaiser, ("kaiser_rolls", "KaiserRolls") },
            { FactionId.Cockatrice, ("cockatrice", "Cockatrice") },
            { FactionId.ToadstoolApothecaries, ("toad_alchemist", "ToadAlchemist") },
            { FactionId.ShrewdNegotiators, ("mole_and_shrew", "MoleAndShrew") },
        };

        /// <summary>Call every frame; does nothing unless the request file is there.</summary>
        public static void Poll()
        {
            if (_nextPoll - Time.unscaledTime > 5f) _nextPoll = 0f;   // a new Play session restarts the clock (statics survive with domain reload off)
            if (Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + 2f;
            if (!File.Exists(RequestFile)) return;
            if (CritterModels.Mat == null)
            {
                var board = Object.FindFirstObjectByType<Tabletop3DBoardRenderer>();
                if (board == null) return;
                CritterModels.Mat = board.GetMaterial;
            }
            File.Delete(RequestFile);
            string result;
            try { result = RenderAll(); }
            catch (System.Exception ex) { result = "FAILED " + ex; }
            File.WriteAllText("Builds/portrait-result.txt", result);
            Debug.Log("[Portraits] " + result);
        }

        static float Lum(Color c)
        {
            float L(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * L(c.r) + 0.7152f * L(c.g) + 0.0722f * L(c.b);
        }

        static float Contrast(float a, float b) => (Mathf.Max(a, b) + 0.05f) / (Mathf.Min(a, b) + 0.05f);

        /// <summary>
        /// The crest background behind a portrait: a deep shade or a light tint of the faction's main color, the smallest
        /// shift from it that makes the character's outline stand out (25th-percentile contrast of the silhouette's edge
        /// pixels at least 2.6:1). It stays recognisably the faction's color unless the character is too close to it.
        /// </summary>
        static Color Backdrop(Texture2D tex, Color primary)
        {
            var px = tex.GetPixels32();
            int w = tex.width, h = tex.height;
            var edge = new List<float>();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (px[y * w + x].a <= 200) continue;
                    bool nearClear = false;
                    for (int dy = -4; dy <= 4 && !nearClear; dy++)
                        for (int dx = -4; dx <= 4 && !nearClear; dx++)
                        {
                            int yy = (y + dy + h) % h, xx = (x + dx + w) % w;
                            if (px[yy * w + xx].a <= 200) nearClear = true;
                        }
                    if (nearClear) { var c = px[y * w + x]; edge.Add(Lum(new Color(c.r / 255f, c.g / 255f, c.b / 255f))); }
                }
            if (edge.Count == 0) return primary;
            float Score(Color bg)
            {
                float lb = Lum(bg);
                var cs = edge.Select(le => Contrast(lb, le)).OrderBy(v => v).ToList();
                return cs[Mathf.Clamp((int)(cs.Count * 0.25f), 0, cs.Count - 1)];
            }
            Color Pick(float darkCap, float lightCap)
            {
                Color best = primary; float bestS = -1f;
                for (int k = 0; k <= 20; k++)
                {
                    float t = k / 20f;
                    foreach (var cand in new[] { Color.Lerp(primary, Color.black, darkCap * t), Color.Lerp(primary, Color.white, lightCap * t) })
                    {
                        float sc = Score(cand);
                        if (sc >= 2.6f) return cand;
                        if (sc > bestS) { bestS = sc; best = cand; }
                    }
                }
                return best;
            }
            var pick = Pick(0.62f, 0.55f);
            return Score(pick) >= 2.2f ? pick : Pick(0.85f, 0.75f);
        }

        static string RenderAll()
        {
            Directory.CreateDirectory(OutDir);
            var factions = RulebookDatabase.GetAllFactions();
            var uss = new StringBuilder("/* Generated by PortraitRenderer: each faction's crest shows its main special unit. */\n");
            int done = 0;
            var stage = new GameObject("PortraitStage");
            stage.transform.position = new Vector3(0f, -500f, 0f);
            var light = new GameObject("PortraitKey").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.25f;
            light.cullingMask = 1 << Layer;
            light.transform.rotation = Quaternion.Euler(35f, 25f, 0f);
            var fill = new GameObject("PortraitFill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.55f;
            fill.color = new Color(0.85f, 0.95f, 1f);
            fill.cullingMask = 1 << Layer;
            fill.transform.rotation = Quaternion.Euler(20f, -140f, 0f);

            var cam = new GameObject("PortraitCam").AddComponent<Camera>();
            cam.enabled = false;
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.fieldOfView = 22f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 50f;
            var rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            try
            {
                foreach (var kv in Picks)
                {
                    var f = factions.FirstOrDefault(x => x.Id == kv.Key);
                    if (f == null) continue;
                    var root = new GameObject("Portrait_" + kv.Value.model).transform;
                    root.SetParent(stage.transform, false);
                    Color a = f.PrimaryColor, b = f.SecondaryColor;
                    if (f.Id == FactionId.CapybaraCaravan) a = Palette.FromHex("#9C6B3B");   // as on the board
                    if (!CritterModels.SculptedModel(root, "Models/" + kv.Value.model, a, b, 1f, null, 6))
                    {
                        Object.DestroyImmediate(root.gameObject);
                        continue;
                    }
                    foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                    var rs = root.GetComponentsInChildren<Renderer>();
                    if (rs.Length == 0) { Object.DestroyImmediate(root.gameObject); continue; }
                    var bounds = rs[0].bounds;
                    foreach (var r in rs) bounds.Encapsulate(r.bounds);

                    // head-and-shoulders: aim at the upper part of the piece, from the front and a little above.
                    // Close up for everyone but the Capybara Trader and the Band of Troublemakers, whose whole float of three tanukis
                    // has to show: those two are framed on their whole width, filling the crest edge to edge.
                    float h = bounds.size.y, w = bounds.size.x;   // width across the camera only (long bodies run away from it)
                    bool wide = f.Id == FactionId.CapybaraCaravan || f.Id == FactionId.TroubleMakingTanukis;
                    // tall hats, wings and a shrew on top push the face down: these aim lower and frame by height only
                    float aim = f.Id == FactionId.Cockatrice ? 0.44f : f.Id == FactionId.ToadstoolApothecaries ? 0.40f : f.Id == FactionId.ShrewdNegotiators ? 0.50f
                              : f.Id == FactionId.PlatypusPapacy ? 0.62f : f.Id == FactionId.CarnivorousQueen ? 0.78f : -1f;   // the Pope's crozier and the Queen's antennae stand above their faces
                    // the Emperor Penguin holds his scepter out to one side: centre on him (the model's origin), not on the scepter too
                    bool onRoot = f.Id == FactionId.GlacierKingdom;
                    float cx = onRoot ? root.position.x : bounds.center.x;
                    var target = new Vector3(cx, bounds.min.y + h * (wide ? 0.58f : onRoot ? 0.715f : aim > 0f ? aim : 0.72f), bounds.center.z);
                    float frame = wide ? Mathf.Max(h * 0.60f, w * 0.72f) :   // filling the crest: about a quarter closer than before
                                  onRoot ? h * 0.58f :
                                  f.Id == FactionId.Cockatrice ? h * 0.46f :   // its head sits low between the wings: centred and close
                                  f.Id == FactionId.PlatypusPapacy ? h * 0.50f :
                                  f.Id == FactionId.CarnivorousQueen ? h * 0.58f :
                                  aim > 0f ? h * 0.72f : Mathf.Max(h * 0.52f, w * 0.62f);
                    var dir = new Vector3(0f, 0.22f, -1f).normalized;
                    if (f.Id == FactionId.CapybaraCaravan)
                    {
                        // the Trader (0.8.20 model) stands on all fours, his head at the front below the pack on his back:
                        // look at his face and shoulders, a little from the side
                        target = new Vector3(bounds.center.x, bounds.min.y + h * 0.60f, bounds.min.z + bounds.size.z * 0.20f);
                        frame = h * 0.58f;
                        dir = new Vector3(0.42f, 0.16f, -1f).normalized;
                    }
                    float dist = frame * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                    cam.transform.position = target + dir * dist;
                    cam.transform.LookAt(target);
                    cam.Render();

                    var prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;
                    string slug = Ui.FactionSlug(f.Id);
                    File.WriteAllBytes(Path.Combine(OutDir, slug + ".png"), tex.EncodeToPNG());
                    // the Capybara Trader keeps the plain faction color (its portrait already reads well on it)
                    var bg = f.Id == FactionId.CapybaraCaravan ? f.PrimaryColor : Backdrop(tex, f.PrimaryColor);
                    uss.AppendLine($".faction--{slug} .crest__portrait {{ background-image: url(\"Portraits/{slug}.png\"); background-color: #{ColorUtility.ToHtmlStringRGB(bg)}; }}");
                    uss.AppendLine($".faction--{slug} .crest__initials {{ display: none; }}");
                    Object.DestroyImmediate(root.gameObject);
                    done++;
                }
            }
            finally
            {
                cam.targetTexture = null;
                rt.Release();
                Object.Destroy(rt);
                Object.Destroy(tex);
                Object.Destroy(cam.gameObject);
                Object.Destroy(light.gameObject);
                Object.Destroy(fill.gameObject);
                Object.Destroy(stage);
            }
            File.WriteAllText("Assets/Resources/UIToolkit/Portraits.uss", uss.ToString());
            return $"OK {done} portraits";
        }
    }
}
#endif
