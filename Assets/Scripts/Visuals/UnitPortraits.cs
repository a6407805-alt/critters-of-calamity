using System.Collections.Generic;
using UnityEngine;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Visuals
{
    /// <summary>
    /// Pictures of the miniatures for the faction book (since 0.9.1): a small still of any unit for the unit strips and
    /// cards, and one live, turnable preview. Both use the real board models in faction colors, rendered off to the side
    /// of the table on a layer only their own camera sees.
    /// </summary>
    public static class UnitPortraits
    {
        const int Layer = 31;
        static readonly Vector3 StillSpot = new Vector3(0f, -500f, 0f);
        static readonly Vector3 LiveSpot = new Vector3(40f, -500f, 0f);
        static readonly Dictionary<string, Texture2D> _stills = new Dictionary<string, Texture2D>();
        static Camera _cam;
        static Light _key, _fill;

        /// <summary>The board sets this so the models get the board's materials.</summary>
        /// In the menus no game board has been built yet, so the book borrows the board renderer's materials itself (and
        /// with domain reload off a delegate left over from the last Play session may point at a destroyed board).
        public static bool Ready
        {
            get
            {
                Object owner = CritterModels.Mat != null ? CritterModels.Mat.Target as Object : null;
                if (CritterModels.Mat == null || owner == null)
                {
                    var board = Object.FindAnyObjectByType<Tabletop3DBoardRenderer>();
                    if (board != null) CritterModels.Mat = board.GetMaterial;
                    owner = board;
                }
                return CritterModels.Mat != null && owner != null;
            }
        }

        static void EnsureRig()
        {
            if (_cam != null) return;
            var rig = new GameObject("UnitPortraitRig");
            Object.DontDestroyOnLoad(rig);
            _cam = new GameObject("PortraitCam").AddComponent<Camera>();
            _cam.transform.SetParent(rig.transform, false);
            _cam.enabled = false;
            _cam.cullingMask = 1 << Layer;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _cam.fieldOfView = 24f;
            _cam.nearClipPlane = 0.01f;
            _cam.farClipPlane = 60f;
            _key = new GameObject("PortraitKey").AddComponent<Light>();
            _key.transform.SetParent(rig.transform, false);
            _key.type = LightType.Directional;
            _key.intensity = 1.25f;
            _key.cullingMask = 1 << Layer;
            _key.transform.rotation = Quaternion.Euler(35f, 25f, 0f);
            _fill = new GameObject("PortraitFill").AddComponent<Light>();
            _fill.transform.SetParent(rig.transform, false);
            _fill.type = LightType.Directional;
            _fill.intensity = 0.55f;
            _fill.color = new Color(0.85f, 0.95f, 1f);
            _fill.cullingMask = 1 << Layer;
            _fill.transform.rotation = Quaternion.Euler(20f, -140f, 0f);
        }

        /// <summary>Builds a unit's miniature under a new root at a spot (null if the board's materials aren't ready).</summary>
        static Transform BuildModel(UnitDef def, FactionDef faction, Vector3 at)
        {
            if (!Ready || def == null || faction == null) return null;
            var root = new GameObject("Portrait_" + def.Id).transform;
            root.position = at;
            var owner = new PlayerState { Faction = faction, DisplayName = faction.Name };
            var u = new UnitInstance
            {
                InstanceId = "portrait_" + def.Id, Definition = def, Faction = faction.Id,
                CurrentHP = def.BaseMaxHP, MaxHP = def.BaseMaxHP, Thorns = 3
            };
            try { CritterModels.Build(root, u, owner); }
            catch (System.Exception ex) { Debug.LogWarning("[UnitPortraits] " + def.Id + ": " + ex.Message); }
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            foreach (var c in root.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            return root;
        }

        static Bounds BoundsOf(Transform root)
        {
            var rs = root.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(root.position + Vector3.up * 0.3f, Vector3.one * 0.6f);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Points the camera at the whole miniature from the front and a little above (yaw turns the view).</summary>
        static void Frame(Bounds b, float yaw, float zoom)
        {
            float size = Mathf.Max(b.size.y, Mathf.Max(b.size.x, b.size.z) * 0.85f);
            var dir = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.30f, 0.32f, -1f).normalized;
            float dist = size * 0.62f / Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(0.4f, zoom);
            var target = b.center + Vector3.up * (b.size.y * 0.02f);
            _cam.transform.position = target + dir * dist;
            _cam.transform.LookAt(target);
        }

        /// <summary>Editor check: what a still of this unit would see.</summary>
        public static string Diagnose(UnitDef def, FactionDef faction)
        {
            if (!Ready) return "not ready (no board materials)";
            EnsureRig();
            var root = BuildModel(def, faction, StillSpot);
            if (root == null) return "no model";
            var b = BoundsOf(root);
            int rs = root.GetComponentsInChildren<Renderer>().Length;
            Object.Destroy(root.gameObject);
            var tex = Still(def, faction);
            float alpha = 0f;
            if (tex != null) { var px = tex.GetPixels32(); foreach (var c in px) alpha += c.a; alpha /= px.Length * 255f; }
            return $"renderers {rs}, bounds {b.center} size {b.size}, still {(tex != null ? "ok" : "null")}, coverage {alpha:0.00}, cam {_cam.transform.position}";
        }

        /// <summary>A still picture of a unit (cached). Null until the board has made its materials.</summary>
        public static Texture2D Still(UnitDef def, FactionDef faction, int width = 220, int height = 180)
        {
            if (def == null || faction == null) return null;
            string key = faction.Id + "/" + def.Id + "/" + width;
            if (_stills.TryGetValue(key, out var have) && have != null) return have;
            if (!Ready) return null;
            EnsureRig();
            var root = BuildModel(def, faction, StillSpot);
            if (root == null) return null;
            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            Texture2D tex = null;
            try
            {
                Frame(BoundsOf(root), 0f, 1f);
                _cam.aspect = width / (float)height;
                _cam.targetTexture = rt;
                _cam.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                _stills[key] = tex;
            }
            finally
            {
                _cam.targetTexture = null;
                RenderTexture.ReleaseTemporary(rt);
                root.gameObject.SetActive(false);
                Object.Destroy(root.gameObject);
            }
            return tex;
        }

        // ------------------------------------------------------------------ the live preview
        static Transform _live;
        static string _liveKey;
        static RenderTexture _liveRt;
        static Bounds _liveBounds;
        public static float LiveYaw, LiveZoom = 1f;

        /// <summary>The live preview's picture (rendered every frame while it is shown).</summary>
        public static RenderTexture LiveTexture
        {
            get
            {
                if (_liveRt == null)
                {
                    _liveRt = new RenderTexture(1024, 768, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "UnitPreview" };
                    _liveRt.Create();
                }
                return _liveRt;
            }
        }

        /// <summary>Shows a unit in the live preview (keeps the angle when it's the same unit).</summary>
        public static void ShowLive(UnitDef def, FactionDef faction)
        {
            if (def == null || faction == null) { HideLive(); return; }
            string key = faction.Id + "/" + def.Id;
            if (key == _liveKey && _live != null) return;
            HideLive();
            if (!Ready) return;
            EnsureRig();
            _live = BuildModel(def, faction, LiveSpot);
            if (_live == null) return;
            _liveKey = key;
            _liveBounds = BoundsOf(_live);
            LiveYaw = -20f;
            LiveZoom = 1f;
        }

        public static void HideLive()
        {
            if (_live != null) Object.Destroy(_live.gameObject);
            _live = null;
            _liveKey = null;
        }

        /// <summary>Call every frame while the preview is on screen: turns the piece slowly and renders it.</summary>
        public static void TickLive(bool dragging)
        {
            if (_live == null || _cam == null) return;
            if (!dragging) LiveYaw += Time.unscaledDeltaTime * 12f;   // a slow turn on its own
            Frame(_liveBounds, LiveYaw, LiveZoom);
            _cam.aspect = 1024f / 768f;
            _cam.targetTexture = LiveTexture;
            _cam.Render();
            _cam.targetTexture = null;
        }
    }
}
