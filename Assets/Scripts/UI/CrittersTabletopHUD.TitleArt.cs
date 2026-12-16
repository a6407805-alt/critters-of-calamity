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
    /// Editor only: renders the title picture (Curly Tail, the Squirrels, the Necromouser and the Briar fighting) with the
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
            if (File.Exists(ShotRequest)) { var sp = File.ReadAllText(ShotRequest).Trim().Split(' '); File.Delete(ShotRequest); StartCoroutine(RenderShot(sp)); return; }
            if (!File.Exists(RenderRequest)) return;
            // optional "yaw pitch distance fov lift" in the request file frames the shot (fov 0 = the board camera's own;
            // lift raises the point the camera looks at, in tile radii)
            var parts = File.ReadAllText(RenderRequest).Trim().Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            File.Delete(RenderRequest);
            float[] v = { 0f, 22f, 7.5f, 26f, 0.25f };
            for (int i = 0; i < parts.Length && i < v.Length; i++) float.TryParse(parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v[i]);
            StartCoroutine(RenderTitleArt(v[0], v[1], v[2], v[3], v[4]));
        }

        private const string ShotRequest = "Builds/shot-request.txt";
        /// <summary>Editor only: "x z distance yaw pitch" (x and z in tile radii) photographs the current game at that spot
        /// into Builds/Shot.png (1920x1080), then puts the camera back. For checking the table and pieces up close.</summary>
        private IEnumerator RenderShot(string[] p)
        {
            float[] v = { 0f, 0f, 6f, 0f, 45f };
            for (int i = 0; i < p.Length && i < v.Length; i++) float.TryParse(p[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v[i]);
            float r = _boardRenderer.HexRadius;
            bool kaiserLine = p.Length > 5 && p[5] == "kaiser";
            bool toadLine = p.Length > 5 && p[5] == "toads", shrewLine = p.Length > 5 && p[5] == "shrews";
            bool lineup = p.Length > 5 && p[5] == "capy" || kaiserLine || toadLine || shrewLine;
            if (shrewLine)
            {
                var e = new CrittersGameEngine(7);
                e.StartNewMatch(new System.Collections.Generic.List<FactionId> { FactionId.ShrewdNegotiators, FactionId.CurlyTail, FactionId.ToadstoolApothecaries, FactionId.Cockatrice },
                                new System.Collections.Generic.List<string> { "Negotiators", "Curly Tail", "Apothecaries", "Cockatrice" });
                foreach (var t in e.Board.Values) { t.Units.Clear(); t.Tokens.Clear(); t.Building = null; t.Overlay = FactionOverlayTileType.None; t.OverlayOwnerPlayerIndex = -1; t.BaseTerrain = TileTerrainType.Forest; }
                var S = e.Players[0];
                e.SpawnUnit(new HexCoord(-2, 0), "mole_and_shrew", S, 1, true); e.SpawnUnit(new HexCoord(-2, 0), "thug", S, 1, true);
                e.SpawnUnit(new HexCoord(-1, 0), "mole", S, 1, true); e.SpawnUnit(new HexCoord(-1, 0), "shrew", S, 1, true);
                e.PlaceBuilding(new HexCoord(0, 0), BuildingType.BlackMarket, S);
                e.SpawnUnit(new HexCoord(0, 0), "bodyguard", S, 1, true); e.SpawnUnit(new HexCoord(0, 0), "sapper", S, 1, true);
                e.Board[new HexCoord(0, 0)].Tokens.Add(new TokenInstance { Type = TokenType.Tunnel, OwnerPlayerIndex = 0, Faction = S.Faction.Id });
                var w = e.SpawnUnit(new HexCoord(1, 0), "warband", e.Players[1], 1, true); w[0].WeakPoint = true; w[0].CockatriceTargeted = true;
                // sizes side by side: the Mole next to Frogs and the Herbalist, the Cockatrice by a Shiny Token
                e.SpawnUnit(new HexCoord(-1, 0), "frog", e.Players[2], 2, true);
                e.SpawnUnit(new HexCoord(-1, 1), "toad_alchemist", e.Players[2], 1, true);
                e.SpawnUnit(new HexCoord(2, 0), "cockatrice", e.Players[3], 1, true);
                e.Shinies.Clear();
                e.Shinies.Add(new Shiny { Gem = GemType.Ruby, At = new HexCoord(2, 0), Revealed = true });
                e.Shinies.Add(new Shiny { Gem = GemType.Emerald, At = new HexCoord(2, -1), Revealed = true });
                var h = e.SpawnUnit(new HexCoord(1, 0), "thug", S, 1, true)[0]; e.Board[new HexCoord(1, 0)].Units.Remove(h); h.OwnerPlayerIndex = 1; h.HiredFromSeat = 0; h.HireTurnsLeft = 2; e.Board[new HexCoord(1, 0)].Units.Add(h);
                BindToEngine(e);
                for (int i = 0; i < 20; i++) yield return null;
            }
            else
            if (toadLine)
            {
                var e = new CrittersGameEngine(7);
                e.StartNewMatch(new System.Collections.Generic.List<FactionId> { FactionId.ToadstoolApothecaries, FactionId.CurlyTail, FactionId.CarnivorousQueen, FactionId.Necromouser },
                                new System.Collections.Generic.List<string> { "Apothecaries", "Curly Tail", "Queen", "Necromouser" });
                foreach (var t in e.Board.Values) { t.Units.Clear(); t.Tokens.Clear(); t.Building = null; t.Overlay = FactionOverlayTileType.None; t.OverlayOwnerPlayerIndex = -1; t.BaseTerrain = TileTerrainType.Forest; }
                var A = e.Players[0];
                e.SpawnUnit(new HexCoord(-2, 0), "toad_alchemist", A, 1, true); e.SpawnUnit(new HexCoord(-2, 0), "frog", A, 2, true);
                var hatted = e.SpawnUnit(new HexCoord(-1, 0), "frog", A, 3, true); 
                e.PlaceBuilding(new HexCoord(0, 0), BuildingType.Garden, A);
                e.Board[new HexCoord(0, 0)].Tokens.Add(new TokenInstance { Type = TokenType.Seed, OwnerPlayerIndex = 0, Faction = A.Faction.Id });
                e.Board[new HexCoord(0, 0)].Tokens.Add(new TokenInstance { Type = TokenType.Mushroom, OwnerPlayerIndex = 0, Faction = A.Faction.Id });
                var w = e.SpawnUnit(new HexCoord(1, 0), "warband", e.Players[1], 2, true); w[0].Poison = 2; w[1].Poison = 3;
                BindToEngine(e);
                for (int i = 0; i < 20; i++) yield return null;
            }
            else
            if (kaiserLine)
            {
                var e = new CrittersGameEngine(7);
                e.StartNewMatch(new System.Collections.Generic.List<FactionId> { FactionId.Kaiser, FactionId.CurlyTail, FactionId.CarnivorousQueen, FactionId.Necromouser },
                                new System.Collections.Generic.List<string> { "Consul", "Curly Tail", "Queen", "Necromouser" });
                foreach (var t in e.Board.Values) { t.Units.Clear(); t.Tokens.Clear(); t.Building = null; t.Overlay = FactionOverlayTileType.None; t.OverlayOwnerPlayerIndex = -1; t.BaseTerrain = TileTerrainType.Ruin; }
                var K = e.Players[0];
                e.SpawnUnit(new HexCoord(-2, 0), "kaiser_rolls", K, 1, true); e.SpawnUnit(new HexCoord(-2, 0), "legionary", K, 2, true);
                e.SpawnUnit(new HexCoord(-1, 0), "centurion", K, 1, true); e.SpawnUnit(new HexCoord(-1, 0), "archer", K, 2, true);
                e.SpawnUnit(new HexCoord(0, 0), "cavalry", K, 1, true); e.SpawnUnit(new HexCoord(0, 0), "bombard", K, 1, true);
                e.SpawnUnit(new HexCoord(1, 0), "consul", K, 1, true); e.SpawnUnit(new HexCoord(1, 0), "warband", e.Players[1], 1, true);
                for (int i = 0; i < 3; i++) { e.PlaceBuilding(new HexCoord(-1 + i, 1), BuildingType.Fortress, K); e.Board[new HexCoord(-1 + i, 1)].Building.Tier = i + 1; }
                BindToEngine(e);
                for (int i = 0; i < 20; i++) yield return null;
            }
            else
            if (lineup)
            {
                // a line-up of the Capybara Caravan next to other factions' units, to compare sizes and heights
                var e = new CrittersGameEngine(7);
                e.StartNewMatch(new System.Collections.Generic.List<FactionId> { FactionId.CapybaraCaravan, FactionId.CurlyTail, FactionId.CarnivorousQueen, FactionId.BriaredFlower },
                                new System.Collections.Generic.List<string> { "Capybaras", "Curly Tail", "Queen", "Briared Flower" });
                foreach (var t in e.Board.Values) { t.Units.Clear(); t.Tokens.Clear(); t.Building = null; t.Overlay = FactionOverlayTileType.None; t.OverlayOwnerPlayerIndex = -1; t.BaseTerrain = TileTerrainType.Ruin; }
                e.SpawnUnit(new HexCoord(-1, 0), "capybara_trader", e.Players[0], 1, true);
                e.SpawnUnit(new HexCoord(-1, 0), "capybara", e.Players[0], 1, true);
                e.SpawnUnit(new HexCoord(0, 0), "riverkeeper", e.Players[0], 1, true);
                e.SpawnUnit(new HexCoord(0, 0), "capybara", e.Players[0], 2, true);
                e.SpawnUnit(new HexCoord(1, 0), "warband", e.Players[1], 2, true);
                e.SpawnUnit(new HexCoord(1, 0), "curly_tail", e.Players[1], 1, true);
                e.SpawnUnit(new HexCoord(-2, 0), "blooming_briar", e.Players[3], 1, true);
                e.Board[new HexCoord(2, 0)].BaseTerrain = TileTerrainType.Stream;
                e.Roads.Add(new RoadPiece { A = new HexCoord(1, 0), B = new HexCoord(2, 0), IsBridge = true, OwnerPlayerIndex = 1 });
                e.Roads.Add(new RoadPiece { A = new HexCoord(1, 0), B = new HexCoord(1, -1), OwnerPlayerIndex = 1 });
                e.Roads.Add(new RoadPiece { A = new HexCoord(1, -1), B = new HexCoord(0, -1), OwnerPlayerIndex = 1 });
                BindToEngine(e);
                for (int i = 0; i < 20; i++) yield return null;
            }
            _boardRenderer.SetCameraView(new Vector3(v[0] * r, 0f, v[1] * r), v[2], v[3], v[4]);
            for (int i = 0; i < 10; i++) yield return null;
            if (p.Length > 5 && p[5] == "hold") yield break;   // leave the camera there to look at it live
            var canvases = GetComponentsInChildren<Canvas>(true).Where(c => c.gameObject.activeSelf).ToList();
            foreach (var c in canvases) c.gameObject.SetActive(false);
            const int W = 1920, H = 1080;
            var cam = Camera.main;
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 8 };
            var prev = cam.targetTexture;
            cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            cam.targetTexture = prev; RenderTexture.active = null;
            Directory.CreateDirectory("Builds");
            File.WriteAllBytes("Builds/Shot.png", tex.EncodeToPNG());
            Destroy(rt); Destroy(tex);
            foreach (var c in canvases) c.gameObject.SetActive(true);
            _boardRenderer.ResetCameraToOverview();
            if (lineup) ShowMainMenu();
        }

        private IEnumerator RenderTitleArt(float yaw, float pitch, float distance, float fov, float lift)
        {
            // Curly Tail's Warband, the Firestarting Squirrels, the Necromouser and the Briared Flower brawling across four
            // tiles in a row, each on its own ground (War Party, Fire Tiles, Miasma, the Briar's forest), all facing the camera.
            var e = new CrittersGameEngine(20261212);
            e.StartNewMatch(new System.Collections.Generic.List<FactionId> { FactionId.CurlyTail, FactionId.FirestartingSquirrels, FactionId.Necromouser, FactionId.BriaredFlower },
                            new System.Collections.Generic.List<string> { "Curly Tail", "Squirrels", "Necromouser", "Briar" });
            foreach (var t in e.Board.Values) { t.Units.Clear(); t.Tokens.Clear(); t.Building = null; t.Overlay = FactionOverlayTileType.None; t.OverlayOwnerPlayerIndex = -1; }
            var ct = e.Players[0]; var sq = e.Players[1]; var nm = e.Players[2]; var br = e.Players[3];
            System.Action<HexCoord, TileTerrainType, FactionOverlayTileType, int> ground = (c, terr, ov, owner) =>
            {
                if (!e.Board.TryGetValue(c, out var t)) return;
                t.BaseTerrain = terr; t.Overlay = ov; t.OverlayOwnerPlayerIndex = ov == FactionOverlayTileType.None ? -1 : owner;
            };
            // front row (r = 0), left to right
            var curly = new HexCoord(-2, 0); var fire = new HexCoord(-1, 0); var miasma = new HexCoord(0, 0); var thorns = new HexCoord(1, 0);
            ground(curly, TileTerrainType.Ruin, FactionOverlayTileType.None, -1);
            ground(fire, TileTerrainType.Forest, FactionOverlayTileType.Fire, sq.PlayerIndex);
            ground(miasma, TileTerrainType.Forest, FactionOverlayTileType.Miasma_Revealed, nm.PlayerIndex);
            ground(thorns, TileTerrainType.Forest, FactionOverlayTileType.None, -1);
            // the back row (r = 1) carries each faction's ground and buildings behind the fight
            ground(new HexCoord(-3, 1), TileTerrainType.Ruin, FactionOverlayTileType.None, -1);
            ground(new HexCoord(-2, 1), TileTerrainType.Forest, FactionOverlayTileType.Fire, sq.PlayerIndex);
            ground(new HexCoord(-1, 1), TileTerrainType.Forest, FactionOverlayTileType.Miasma_Revealed, nm.PlayerIndex);
            ground(new HexCoord(0, 1), TileTerrainType.Forest, FactionOverlayTileType.Miasma_Revealed, nm.PlayerIndex);
            ground(new HexCoord(1, 1), TileTerrainType.Forest, FactionOverlayTileType.None, -1);
            // the row in front of the fight is open ruin ground, so no trees stand between the camera and the brawl
            for (int q = -3; q <= 3; q++) ground(new HexCoord(q, -1), TileTerrainType.Ruin, FactionOverlayTileType.None, -1);
            e.PlaceBuilding(new HexCoord(-3, 1), BuildingType.WarParty, ct);
            e.PlaceBuilding(new HexCoord(-2, 1), BuildingType.Bunker, sq);
            e.PlaceBuilding(new HexCoord(1, 1), BuildingType.PricklyThicket, br);

            var cu = e.SpawnUnit(curly, "curly_tail", ct, 1, true);
            foreach (var u in cu)
                foreach (var eq in ct.Faction.Equipment.Where(x => x.Id == "golden_sword" || x.Id == "golden_chest_plate" || x.Id == "tyrants_crown"))
                    u.EquippedItems.Add(eq);
            e.SpawnUnit(curly, "warband", ct, 3, true);
            e.SpawnUnit(fire, "pyromaniac", sq, 1, true);
            e.SpawnUnit(fire, "squirrel", sq, 3, true);
            e.SpawnUnit(miasma, "necromouser", nm, 1, true);
            e.SpawnUnit(miasma, "the_brute", nm, 1, true);
            e.SpawnUnit(miasma, "skeleton", nm, 2, true);
            e.SpawnUnit(thorns, "blooming_briar", br, 1, true);
            e.SpawnUnit(thorns, "thorned_seed", br, 2, true);

            BindToEngine(e);
            var canvases = GetComponentsInChildren<Canvas>(true).Where(c => c.gameObject.activeSelf).ToList();
            foreach (var c in canvases) c.gameObject.SetActive(false);
            // centred between the middle two tiles; yaw 0 looks the way the miniatures face, so they all face the camera
            var mid = (new HexCoord(-1, 0).ToWorldPosition(_boardRenderer.HexRadius) + new HexCoord(0, 0).ToWorldPosition(_boardRenderer.HexRadius)) * 0.5f
                      + new Vector3(0f, lift * _boardRenderer.HexRadius, 0.05f * _boardRenderer.HexRadius);
            _boardRenderer.SetCameraView(mid, distance, yaw, pitch);
            for (int i = 0; i < 20; i++) yield return null;
            // mid-battle: every unit frozen part-way through an attack or a cast, their powers in the air between them
            _boardRenderer.TitleBattlePose(new[] { curly, fire, miasma, thorns });
            for (float w = 0f; w < 0.45f; w += Time.deltaTime) yield return null;

            // rendered at twice the size (downscaled afterwards) so it stays sharp
            const int W = 3840, H = 2160;
            var cam = Camera.main;
            float fov0 = cam.fieldOfView;
            if (fov > 1f) cam.fieldOfView = fov;   // a long lens: less distortion, more like a close-up photo of the table
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 8 };
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            cam.targetTexture = prev;
            cam.fieldOfView = fov0;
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
