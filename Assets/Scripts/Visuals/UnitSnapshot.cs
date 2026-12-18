using System.Collections.Generic;
using UnityEngine;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Visuals
{
    /// <summary>
    /// Takes a picture of one unit's miniature (the real 3D piece, in its faction's colors) for the UI, such as the
    /// Shrewd Negotiators' stall buttons. Renders once per unit and faction, off the board, and keeps the picture.
    /// </summary>
    public static class UnitSnapshot
    {
        const int Size = 192;
        const int Layer = 30;
        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        /// <summary>The picture of a unit as its own faction (owner) fields it; null if the board's materials aren't ready.</summary>
        public static Texture2D Get(UnitDef def, PlayerState owner)
        {
            if (def == null || owner == null || owner.Faction == null) return null;
            string key = def.ModelId + "|" + owner.Faction.Id;
            if (Cache.TryGetValue(key, out var hit) && hit != null) return hit;
            if (CritterModels.Mat == null) return null;

            var stage = new GameObject("SnapshotStage");
            stage.transform.position = new Vector3(0f, -800f, 0f);
            Camera cam = null; Light key1 = null, fill = null; RenderTexture rt = null;
            Texture2D tex = null;
            try
            {
                var unit = new UnitInstance { Definition = def, Faction = owner.Faction.Id, OwnerPlayerIndex = owner.PlayerIndex, CurrentHP = def.BaseMaxHP, MaxHP = def.BaseMaxHP };
                var root = new GameObject("Piece").transform;
                root.SetParent(stage.transform, false);
                CritterModels.Build(root, unit, owner);
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                var rs = root.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) return null;
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);

                key1 = new GameObject("SnapKey").AddComponent<Light>();
                key1.type = LightType.Directional; key1.intensity = 1.25f; key1.cullingMask = 1 << Layer;
                key1.transform.rotation = Quaternion.Euler(35f, 25f, 0f);
                fill = new GameObject("SnapFill").AddComponent<Light>();
                fill.type = LightType.Directional; fill.intensity = 0.55f; fill.color = new Color(0.85f, 0.95f, 1f); fill.cullingMask = 1 << Layer;
                fill.transform.rotation = Quaternion.Euler(20f, -140f, 0f);

                cam = new GameObject("SnapCam").AddComponent<Camera>();
                cam.enabled = false;
                cam.cullingMask = 1 << Layer;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.fieldOfView = 24f; cam.nearClipPlane = 0.01f; cam.farClipPlane = 50f;
                rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                cam.targetTexture = rt;

                // the whole piece, from the front and a little above (the base disc doesn't count for the width)
                float frame = Mathf.Max(b.size.y * 1.05f, b.size.x * 0.85f);
                var dir = new Vector3(0f, 0.30f, -1f).normalized;
                float dist = frame * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) + b.extents.z;
                cam.transform.position = b.center + dir * dist;
                cam.transform.LookAt(b.center);
                cam.Render();

                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "Snapshot_" + def.ModelId };
                tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                Cache[key] = tex;
                return tex;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[UnitSnapshot] " + ex.Message);
                return null;
            }
            finally
            {
                if (cam != null) { cam.targetTexture = null; Object.Destroy(cam.gameObject); }
                if (rt != null) { rt.Release(); Object.Destroy(rt); }
                if (key1 != null) Object.Destroy(key1.gameObject);
                if (fill != null) Object.Destroy(fill.gameObject);
                // DestroyImmediate: the piece must not show up in the main camera for a frame
                Object.DestroyImmediate(stage);
            }
        }
    }
}
