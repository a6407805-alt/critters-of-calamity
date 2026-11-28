#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.UI
{
    /// <summary>
    /// Editor only: renders the title picture (Curly Tail's Warband charging the Horde of the Millions) with the
    /// game's own board and models. In Play mode, drop a file at Builds/render-request.txt; the picture is written
    /// to Builds/TitleArt.png (1920x1080) and the game goes back to the menu.
    /// </summary>
    public partial class CrittersTabletopHUD
    {
        private float _nextRenderPoll;
        private const string RenderRequest = "Builds/render-request.txt";

        private void PollTitleArtRequest()
        {
            if (Time.unscaledTime < _nextRenderPoll) return;
            _nextRenderPoll = Time.unscaledTime + 2f;
            if (!File.Exists(RenderRequest)) return;
            // optional "yaw pitch distance q r" in the request file frames the shot
            var parts = File.ReadAllText(RenderRequest).Trim().Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            File.Delete(RenderRequest);
            float[] v = { 150f, 24f, 5f, -1f, -1f };
            for (int i = 0; i < parts.Length && i < v.Length; i++) float.TryParse(parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v[i]);
            StartCoroutine(RenderTitleArt(v[0], v[1], v[2], new HexCoord((int)v[3], (int)v[4])));
        }

        private IEnumerator RenderTitleArt(float yaw, float pitch, float distance, HexCoord pivot)
        {
            var e = TutorialScript.CreateGame();
            var you = e.Players[TutorialScript.You]; var horde = e.Players[TutorialScript.Horde];
            var front = new HexCoord(-1, -1);    // the clash
            var behind = new HexCoord(-2, -1 + 1);
            var swarm1 = new HexCoord(0, -2);
            var swarm2 = new HexCoord(-1, -2);
            var swarm3 = new HexCoord(0, -1);
            e.PlaceBuilding(new HexCoord(-3, 1), BuildingType.WarParty, you);
            var ct = e.SpawnUnit(front, "curly_tail", you, 1, true);
            foreach (var u in ct)
                foreach (var eq in you.Faction.Equipment.Where(x => x.Id == "golden_sword" || x.Id == "golden_chest_plate" || x.Id == "tyrants_crown"))
                    u.EquippedItems.Add(eq);
            e.SpawnUnit(front, "warband", you, 3, true);
            e.SpawnUnit(behind, "warband", you, 5, true);
            e.SpawnUnit(swarm1, "millions", horde, 6, true);
            e.SpawnUnit(swarm2, "king_of_the_millions", horde, 1, true);
            e.SpawnUnit(swarm2, "millions", horde, 5, true);
            e.SpawnUnit(swarm3, "millions", horde, 6, true);
            e.PlaceBuilding(new HexCoord(2, -3), BuildingType.Burrow, horde);
            e.SpawnUnit(new HexCoord(2, -3), "millions", horde, 4, true);

            BindToEngine(e);
            var canvases = GetComponentsInChildren<Canvas>(true).Where(c => c.gameObject.activeSelf).ToList();
            foreach (var c in canvases) c.gameObject.SetActive(false);
            _boardRenderer.SetCameraView(pivot, distance, yaw, pitch);
            for (int i = 0; i < 20; i++) yield return null;

            var cam = Camera.main;
            var rt = new RenderTexture(1920, 1080, 24) { antiAliasing = 8 };
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            tex.Apply();
            cam.targetTexture = prev;
            RenderTexture.active = null;
            Directory.CreateDirectory("Builds");
            File.WriteAllBytes("Builds/TitleArt.png", tex.EncodeToPNG());
            Destroy(rt); Destroy(tex);
            Debug.Log("[TitleArt] Wrote Builds/TitleArt.png");

            foreach (var c in canvases) c.gameObject.SetActive(true);
            _boardRenderer.ResetCameraToOverview();
            ShowMainMenu();
        }
    }
}
#endif
