using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.UI;

namespace CrittersOfCalamity.Visuals
{
    /// <summary>
    /// Procedural 3D Tabletop Hexagonal Board Renderer using URP Lit materials from Palette.cs.
    /// Renders the canonical 108-Tile Continent Map (90 Forest, 14 Stream, 4 Ruin - Part 2 Line 43)
    /// with water surrounding the island and a wooden rim around the edge,
    /// Forest pine groves, Anankian ruin pillars, light-blue Stream channels, Unique Faction Overlay Tiles
    /// (Fallen Leaves, Fire, Miasma, Capybara Stream), Buildings, Tokens, and stylized 3D Critter Miniatures.
    /// </summary>
    public partial class Tabletop3DBoardRenderer : MonoBehaviour
    {
        public float HexRadius = 2.6f;    // roomy: 12 units, 2 tokens, a building and the jungle props on one tile, and space round the big Capybara Trader
        public float TileThickness = 0.25f;

        public HexCoord? SelectedCoord = null;
        public event Action<HexCoord> OnHexClicked;
        /// <summary>Raised after OnHexClicked when the click landed on a piece (unit, building, token or faction tile).</summary>
        public event Action<PieceRef> OnPieceClicked;
        /// <summary>The piece under the mouse right now (null if none or the mouse is over the HUD).</summary>
        public PieceRef HoveredPiece { get; private set; }
        /// <summary>The tile under the mouse (from a piece or the tile itself), or null.</summary>
        public HexCoord? HoveredHex { get; private set; }
        /// <summary>The Excavation card, Relic Deck or Burned Area under the mouse, if any.</summary>
        public TableObjectRef HoveredTableObject { get; private set; }
        public event Action<TableObjectRef> OnTableObjectClicked;
        private TableZones3D _tableZones;

        private Transform _highlightRoot;

        private CrittersGameEngine _engine;
        private Transform _boardRoot;
        private Transform _piecesRoot;
        private Mesh _hexCylinderMesh;
        private Material _baseUrpMat;
        private Dictionary<Color, Material> _matCache = new Dictionary<Color, Material>();
        private Dictionary<HexCoord, GameObject> _tileObjects = new Dictionary<HexCoord, GameObject>();
        private Dictionary<HexCoord, GameObject> _tileDecos = new Dictionary<HexCoord, GameObject>();
        /// <summary>Tiles whose trees and props are hidden (the title picture clears the coast in front of the camera).</summary>
        private readonly HashSet<HexCoord> _hiddenDecos = new HashSet<HexCoord>();
        public void SetHiddenDecos(IEnumerable<HexCoord> tiles)
        {
            _hiddenDecos.Clear();
            if (tiles != null) foreach (var c in tiles) _hiddenDecos.Add(c);
            foreach (var kv in _tileDecos) if (kv.Value != null && _hiddenDecos.Contains(kv.Key)) kv.Value.SetActive(false);
        }
        private Dictionary<HexCoord, TileTerrainType> _tileDecoTerrain = new Dictionary<HexCoord, TileTerrainType>();
        private GameObject _selectionRing;

        // Camera orbit / pan state sized for the 108-tile Continent board
        private float _camYaw = 0f;
        private float _camPitch = 52f;
        private float _camDistance = 34f;
        private Vector3 _camPivot = new Vector3(6f, 0f, 0f);
        /// <summary>The overview looks a little right of center so the board sits in the space left of the Turn Guide column.</summary>
        private Vector3 OverviewPivot => new Vector3(1.5f * K, 0f, 4.6f * K);   // nudged toward the far side so the Excavation Area shows below the turn tracker

        /// <summary>Whether whoever is looking at this screen may see a seat's hidden information (the HUD sets this).</summary>
        public Func<int, bool> ViewerSeesHiddenOf = seat => false;

        public void BindEngine(CrittersGameEngine engine, bool keepCamera = false)
        {
            if (_engine != null)
                _engine.OnStateChanged -= RebuildPieces;
            HookAnimEvents(_engine, engine);

            _engine = engine;
            _engine.OnStateChanged += RebuildPieces;

            EnsureHexMeshAndBaseMaterial();
            BuildStaticTableAndHexGrid();
            RebuildPieces();
            if (!keepCamera) ResetCameraToOverview();   // taking back a move keeps the view where the player had it
        }

        public void FocusCameraOnCoord(HexCoord coord, float targetDistance = 13f)
        {
            _camPivot = coord.ToWorldPosition(HexRadius);
            _camDistance = Mathf.Clamp(targetDistance * K, 6f * K, 38f * K);
        }

        /// <summary>Points the camera at a tile from a chosen angle (used for the title picture).</summary>
        public void SetCameraView(HexCoord coord, float distance, float yaw, float pitch)
        {
            _camPivot = coord.ToWorldPosition(HexRadius);
            _camDistance = distance * K;
            _camYaw = yaw;
            _camPitch = pitch;
        }

        /// <summary>Frames the camera on any point of the table (the title art uses it to centre on a group of tiles).</summary>
        public void SetCameraView(Vector3 pivot, float distance, float yaw, float pitch)
        {
            _camPivot = pivot;
            _camDistance = distance * K;
            _camYaw = yaw;
            _camPitch = pitch;
        }

        public void ResetCameraToOverview()
        {
            _camPivot = OverviewPivot;
            _camPitch = 55f;
            _camDistance = 24f * K;   // sized for the 77-tile board plus the table zones
        }

        void Update()
        {
            TickAnimClock();
            TickCameraGlide();
            HandleCameraControls();
            UpdateHover();
            HandleMouseHexSelection();
        }

        private void UpdateHover()
        {
            HoveredPiece = null;
            HoveredTableObject = null;
            HoveredHex = null;
            var mouse = Mouse.current;
            var cam = Camera.main;
            if (mouse == null || cam == null) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (Physics.Raycast(ray, out RaycastHit hit, 150f))
            {
                HoveredPiece = hit.collider.GetComponentInParent<PieceRef>();
                HoveredTableObject = hit.collider.GetComponentInParent<TableObjectRef>();
                if (HoveredPiece != null) HoveredHex = HoveredPiece.Coord;
                else
                {
                    var relay = hit.collider.GetComponentInParent<HexTileClickRelay>();
                    if (relay != null) HoveredHex = relay.Coord;
                }
            }
        }

        /// <summary>Marks tiles on the board (for example, legal setup tiles). Pass null to clear.</summary>
        public void SetHighlights(IEnumerable<HexCoord> legal, Color legalColor, IEnumerable<HexCoord> picked, Color pickedColor) =>
            SetHighlights(legal, legalColor, picked, pickedColor, null, Color.clear);

        /// <summary>Like SetHighlights, plus a "range" set (for example a Bloat's blast area) drawn on the tiles that aren't already marked.</summary>
        public void SetHighlights(IEnumerable<HexCoord> legal, Color legalColor, IEnumerable<HexCoord> picked, Color pickedColor,
                                  IEnumerable<HexCoord> range, Color rangeColor)
        {
            if (_highlightRoot != null) Destroy(_highlightRoot.gameObject);
            _highlightRoot = null;
            if (_engine == null || (legal == null && picked == null)) return;

            _highlightRoot = new GameObject("TileHighlights").transform;
            _highlightRoot.SetParent(transform, false);
            var mesh = CreateHexPrismMesh(HexRadius * 0.86f, 0.05f);
            var frame = CreateHexFrameMesh(HexRadius * 0.985f, HexRadius * 0.84f, -0.03f, 0.008f);
            void Mark(HexCoord c, Color col, bool flush)
            {
                if (!_engine.Board.ContainsKey(c)) return;
                var go = new GameObject($"Highlight_{c}");
                go.transform.SetParent(_highlightRoot, false);
                // Legal tiles: raised above faction tiles and props, and glowing, so they read green everywhere.
                // Picked tiles: a gold frame flush on the tile's rim, like the selection frame.
                go.transform.localPosition = c.ToWorldPosition(HexRadius) + new Vector3(0f, TileThickness + (flush ? 0f : 0.14f), 0f);
                go.AddComponent<MeshFilter>().sharedMesh = flush ? frame : mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = GetHighlightMaterial(col);
            }
            var marked = new HashSet<HexCoord>();
            var pickedSet = picked != null ? new HashSet<HexCoord>(picked) : new HashSet<HexCoord>();
            if (legal != null) foreach (var c in legal) if (!pickedSet.Contains(c)) { Mark(c, legalColor, false); marked.Add(c); }
            foreach (var c in pickedSet) { Mark(c, pickedColor, true); marked.Add(c); }
            if (range != null) foreach (var c in range) if (marked.Add(c)) Mark(c, rangeColor, false);
        }

        private static void TagPiece(GameObject go, PieceKind kind, HexCoord coord, Vector3 colliderCenter, Vector3 colliderSize,
            UnitInstance unit = null, BuildingInstance building = null, TokenInstance token = null)
        {
            var box = go.AddComponent<BoxCollider>();
            box.center = colliderCenter;
            box.size = colliderSize;
            var tag = go.AddComponent<PieceRef>();
            tag.Kind = kind;
            tag.Coord = coord;
            tag.Unit = unit;
            tag.Building = building;
            tag.Token = token;
        }

        private void HandleCameraControls()
        {
            var cam = Camera.main;
            if (cam == null) return;

            var kb = Keyboard.current;
            var mouse = Mouse.current;

            float dt = Time.deltaTime;
            if (kb != null)
            {
                Vector3 forward = Quaternion.Euler(0f, _camYaw, 0f) * Vector3.forward;
                Vector3 right = Quaternion.Euler(0f, _camYaw, 0f) * Vector3.right;
                float panSpeed = Mathf.Lerp(9f, 20f, (_camDistance / K - 6f) / 32f) * K;

                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) _camPivot += forward * (panSpeed * dt);
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) _camPivot -= forward * (panSpeed * dt);
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) _camPivot += right * (panSpeed * dt);
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) _camPivot -= right * (panSpeed * dt);
                if (kb.qKey.isPressed) _camYaw -= 68f * dt;
                if (kb.eKey.isPressed) _camYaw += 68f * dt;
                if (kb.spaceKey.wasPressedThisFrame) ResetCameraToOverview();
            }

            if (mouse != null)
            {
                if (mouse.rightButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    _camYaw += delta.x * 0.25f;
                    _camPitch = Mathf.Clamp(_camPitch - delta.y * 0.2f, 22f, 82f);
                }
                else if (mouse.middleButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    Vector3 forward = Quaternion.Euler(0f, _camYaw, 0f) * Vector3.forward;
                    Vector3 right = Quaternion.Euler(0f, _camYaw, 0f) * Vector3.right;
                    _camPivot -= (right * delta.x + forward * delta.y) * 0.03f * K;
                }

                bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!pointerOverUi)
                {
                    float scroll = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scroll) > 0.01f)
                    {
                        _camDistance = Mathf.Clamp(_camDistance - Mathf.Sign(scroll) * 1.6f * K, 6f * K, 38f * K);
                    }
                }
            }

            _camPivot.x = Mathf.Clamp(_camPivot.x, -18f * K, 18f * K);
            _camPivot.z = Mathf.Clamp(_camPivot.z, -18f * K, 18f * K);

            Quaternion rot = Quaternion.Euler(_camPitch, _camYaw, 0f);
            cam.transform.position = _camPivot - (rot * Vector3.forward * _camDistance);
            cam.transform.rotation = rot;
        }

        private void HandleMouseHexSelection()
        {
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            var cam = Camera.main;
            if (cam == null) return;

            Vector2 mPos = mouse.position.ReadValue();
            Ray ray = cam.ScreenPointToRay(mPos);
            if (Physics.Raycast(ray, out RaycastHit hit, 150f))
            {
                var tableObj = hit.collider.GetComponentInParent<TableObjectRef>();
                if (tableObj != null) { OnTableObjectClicked?.Invoke(tableObj); return; }
                // A click on a piece counts as a click on its tile, then reports the piece.
                var piece = hit.collider.GetComponentInParent<PieceRef>();
                if (piece != null)
                {
                    SelectHex(piece.Coord);
                    OnPieceClicked?.Invoke(piece);
                    return;
                }
                var relay = hit.collider.GetComponentInParent<HexTileClickRelay>();
                if (relay != null)
                {
                    SelectHex(relay.Coord);
                }
            }
        }

        public void SelectHex(HexCoord coord)
        {
            SelectedCoord = coord;
            if (_selectionRing != null && _engine != null && _engine.Board.ContainsKey(coord))
            {
                _selectionRing.SetActive(true);
                _selectionRing.transform.localPosition = coord.ToWorldPosition(HexRadius) + new Vector3(0f, TileThickness, 0f);
            }
            OnHexClicked?.Invoke(coord);
        }

        private void EnsureHexMeshAndBaseMaterial()
        {
            if (_hexCylinderMesh == null)
            {
                _hexCylinderMesh = CreateHexTileMesh(HexRadius * 0.985f, TileThickness, 0.045f * HexRadius, 0.03f);
            }
            if (_baseUrpMat == null)
            {
                var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
                Shader shader = rp != null && rp.defaultMaterial != null
                    ? rp.defaultMaterial.shader
                    : Shader.Find("Universal Render Pipeline/Lit");
                _baseUrpMat = new Material(shader);
                _baseUrpMat.SetFloat("_Smoothness", 0.35f);
            }
        }

        private readonly Dictionary<Color, Material> _highlightMats = new Dictionary<Color, Material>();
        private Material GetHighlightMaterial(Color color)
        {
            EnsureHexMeshAndBaseMaterial();
            if (!_highlightMats.TryGetValue(color, out var mat))
            {
                mat = new Material(_baseUrpMat);
                mat.color = color;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.1f);
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", color * 0.9f);
                }
                _highlightMats[color] = mat;
            }
            return mat;
        }

        public Material GetMaterial(Color color, float smoothness = 0.35f)
        {
            EnsureHexMeshAndBaseMaterial();
            if (!_matCache.TryGetValue(color, out var mat))
            {
                mat = new Material(_baseUrpMat);
                mat.color = color;
                if (mat.HasProperty("_BaseColor"))
                    mat.SetColor("_BaseColor", color);
                if (mat.HasProperty("_Smoothness"))
                    mat.SetFloat("_Smoothness", smoothness);
                _matCache[color] = mat;
            }
            return mat;
        }

        /// <summary>How much bigger tiles are than the original 1.15 board (environment and camera scale with it).</summary>
        private float K => HexRadius / 1.15f;
        /// <summary>The pieces' scale: fixed at the old tile size, so bigger tiles give the pieces and props more room
        /// instead of growing them too.</summary>
        private float PK => 1.9f / 1.15f;

        readonly Dictionary<string, Material> _texMats = new Dictionary<string, Material>();
        /// <summary>A lit material tinted <paramref name="tint"/> with a HUD texture tiled over it (the rings match the HUD).</summary>
        private Material TexturedMaterial(Color tint, string tex, float tiling, float smooth)
        {
            string key = tex + ColorUtility.ToHtmlStringRGB(tint) + tiling;
            if (_texMats.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(GetMaterial(tint, smooth));
            var t = Resources.Load<Texture2D>(tex);
            if (t != null)
            {
                t.wrapMode = TextureWrapMode.Repeat;
                m.mainTexture = t;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
                m.mainTextureScale = new Vector2(tiling, tiling);
                if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            }
            _texMats[key] = m;
            return m;
        }

        /// <summary>A round slab with a smooth edge: its top at <paramref name="yTop"/>, <paramref name="h"/> deep, the top
        /// mapped flat (one texture repeat every <paramref name="uvSize"/> units), so textures never stretch round the ring.</summary>
        private GameObject Disc(string name, float radius, float yTop, float h, Material mat, float uvSize, Transform parent = null, int seg = 128)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent ?? _boardRoot, false);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
            v.Add(new Vector3(0f, yTop, 0f)); uv.Add(Vector2.zero);
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                var p = new Vector3(Mathf.Cos(a) * radius, yTop, Mathf.Sin(a) * radius);
                v.Add(p); uv.Add(new Vector2(p.x / uvSize, p.z / uvSize));
            }
            for (int i = 0; i < seg; i++) { int n = (i + 1) % seg; tr.Add(0); tr.Add(1 + n); tr.Add(1 + i); }
            int side = v.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg, c = Mathf.Cos(a), sn = Mathf.Sin(a);
                v.Add(new Vector3(c * radius, yTop, sn * radius)); v.Add(new Vector3(c * radius, yTop - h, sn * radius));
                float u = i * (2f * Mathf.PI * radius / seg) / uvSize;
                uv.Add(new Vector2(u, h / uvSize)); uv.Add(new Vector2(u, 0f));
                if (i == seg) break;
                int b = side + i * 2;
                tr.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tr, 0); mesh.RecalculateNormals();
            if (mesh.normals[0].y < 0f) { for (int k = 0; k < tr.Count; k += 3) { int x = tr[k + 1]; tr[k + 1] = tr[k + 2]; tr[k + 2] = x; } mesh.SetTriangles(tr, 0); mesh.RecalculateNormals(); }
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>A flat ring (an annulus with a little height) lying on the table.</summary>
        private GameObject Annulus(string name, float rIn, float rOut, float y, float h, Material mat, int seg = 160)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_boardRoot, false);
            go.transform.localPosition = new Vector3(0f, y, 0f);
            var v = new List<Vector3>(); var tr = new List<int>(); var uv = new List<Vector2>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg, c = Mathf.Cos(a), sn = Mathf.Sin(a);
                v.Add(new Vector3(c * rIn, h, sn * rIn)); v.Add(new Vector3(c * rOut, h, sn * rOut));     // top
                v.Add(new Vector3(c * rOut, 0f, sn * rOut)); v.Add(new Vector3(c * rIn, 0f, sn * rIn));   // outer and inner bottom edges
                float u = i / (float)seg * 8f;
                uv.Add(new Vector2(u, 0f)); uv.Add(new Vector2(u, 1f)); uv.Add(new Vector2(u, 1.1f)); uv.Add(new Vector2(u, -0.1f));
                if (i == seg) break;
                int b = i * 4, n = b + 4;
                tr.AddRange(new[] { b, n, b + 1, b + 1, n, n + 1 });          // top
                tr.AddRange(new[] { b + 1, n + 1, b + 2, b + 2, n + 1, n + 2 });  // outer wall
                tr.AddRange(new[] { b + 3, n + 3, b, b, n + 3, n });          // inner wall
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v); mesh.SetTriangles(tr, 0); mesh.SetUVs(0, uv); mesh.RecalculateNormals();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>How wide the stone terrace (the table) is, in board units before scaling.</summary>
        private const float TableDiameter = 42f;

        readonly Dictionary<string, Material> _tiledMats = new Dictionary<string, Material>();
        /// <summary>A board texture repeated <paramref name="tiling"/> times across a big surface (the rings, the ground).</summary>
        private Material BoardTexTiled(string tex, Color tint, float smooth, Color fallback, float tiling)
        {
            string key = tex + ColorUtility.ToHtmlStringRGBA(tint) + smooth + "x" + tiling;
            if (_tiledMats.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(BoardTex(tex, tint, smooth, fallback));
            m.mainTextureScale = new Vector2(tiling, tiling);
            if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            _tiledMats[key] = m;
            return m;
        }

        /// <summary>Where the sea meets the sandstone border: a lighter band of shallows on the water, then a carved stone
        /// coping with a lip of moss that sits over the edge, so the water runs right up under the stone with no seam.</summary>
        private void BuildWaterEdge(float rWater)
        {
            float wy = -0.04f + 0.05f;   // the water's surface
            Annulus("Shallows", rWater - 0.95f * K, rWater - 0.40f * K, wy + 0.001f, 0.002f, GetMaterial(Color.Lerp(Palette.OceanDeep, Palette.RiverTile, 0.45f), 0.85f));
            Annulus("ShallowsEdge", rWater - 0.40f * K, rWater - 0.08f * K, wy + 0.002f, 0.002f, GetMaterial(Color.Lerp(Palette.RiverTile, new Color(0.86f, 0.93f, 0.92f), 0.35f), 0.85f));
            var coping = GetMaterial(Color.Lerp(Palette.RuinStoneLight, RuinTheme.Sandstone, 0.45f), 0.2f);
            var moss = GetMaterial(Color.Lerp(Palette.CanopyGreen, Palette.ForestTile, 0.4f), 0.15f);
            Annulus("Coping", rWater - 0.14f * K, rWater + 0.38f * K, -0.045f, wy + 0.038f + 0.045f, coping);
            Annulus("CopingMoss", rWater - 0.17f * K, rWater - 0.02f * K, -0.045f, wy + 0.044f + 0.045f, moss);
            Annulus("CopingShadow", rWater - 0.30f * K, rWater - 0.14f * K, wy + 0.003f, 0.002f, GetMaterial(Color.Lerp(Palette.OceanDeep, Color.black, 0.45f), 0.6f));
        }

        Transform _surroundings;
        /// <summary>The world past the table: the stone terrace stands on an old plinth in a jungle clearing, ringed by
        /// giant trees, broken arches, columns and boulders, under a green-hazed sky (the far jungle fades into the haze).</summary>
        private void BuildJungleSurroundings()
        {
            if (_surroundings != null) Destroy(_surroundings.gameObject);
            _surroundings = new GameObject("JungleSurroundings").transform;
            _surroundings.SetParent(_boardRoot, false);
            float tableR = TableDiameter * K / 2f;
            float groundY = -2.2f;
            // the plinth under the terrace, stepping down to the forest floor
            var stone = BoardTexTiled("terrace_stone", new Color(0.66f, 0.64f, 0.58f), 0.15f, Palette.RuinStoneDark, 1f);
            for (int step = 0; step < 3; step++)
                Disc("Plinth" + step, tableR * (0.99f + step * 0.05f), -0.505f - step * 0.56f, 0.58f, stone, 6f, _surroundings);
            // the forest floor
            Disc("ForestFloor", tableR * 3.3f, groundY, 0.1f, BoardTexTiled("ground_floor", Color.white, 0.1f, Palette.ForestTile, 1f), 30f, _surroundings, 96);
            // a river winding through the outer jungle, so the board reads as a small island of the same world
            var rivers = new List<List<Vector3>>
            {
                RiverPath(tableR, groundY, new[] { new Vector2(-3.6f, 1.2f), new Vector2(-2.3f, 1.95f), new Vector2(-1.1f, 1.45f), new Vector2(0.1f, 1.85f),
                                                   new Vector2(1.2f, 1.4f), new Vector2(2.2f, 1.9f), new Vector2(3.6f, 1.5f) }),
                RiverPath(tableR, groundY, new[] { new Vector2(-2.3f, 1.95f), new Vector2(-1.85f, 0.7f), new Vector2(-1.8f, -0.4f), new Vector2(-2.4f, -1.5f), new Vector2(-3.4f, -2.4f) }),
            };
            float riverW = tableR * 0.30f;
            foreach (var path in rivers) BuildRiver(path, riverW);
            bool InRiver(Vector3 p, float pad)
            {
                foreach (var path in rivers)
                    for (int k = 1; k < path.Count; k++)
                        if (DistToSegmentXZ(p, path[k - 1], path[k]) < riverW * 0.5f + pad) return true;
                return false;
            }
            // the jungle and its ruins: placed on a jittered grid so there are no empty stretches; big pieces behind and to
            // the sides, only low ones on the camera's side; nothing stands in the river
            var rng = new System.Random(4242);
            string[] tall = { "EnvGiantTree", "EnvGiantTree", "EnvJungleTree", "EnvJungleTree2", "EnvPalm", "EnvJungleTree", "EnvArch", "EnvColumn", "EnvBoulder" };
            string[] low = { "EnvFern", "EnvBoulder", "EnvBlock", "EnvFern", "EnvColumn", "EnvFern" };
            float cellSize = tableR * 0.30f, reach = tableR * 2.6f;
            for (float gx = -reach; gx <= reach; gx += cellSize)
                for (float gz = -reach; gz <= reach; gz += cellSize)
                {
                    var pos = new Vector3(gx + (float)(rng.NextDouble() - 0.5) * cellSize, groundY, gz + (float)(rng.NextDouble() - 0.5) * cellSize);
                    float d = new Vector2(pos.x, pos.z).magnitude;
                    if (d < tableR * 1.14f || d > reach) continue;
                    if (InRiver(pos, tableR * 0.06f)) continue;
                    bool front = pos.z < -tableR * 0.35f && Mathf.Abs(pos.x) < tableR * 2.2f;   // between the camera and the table
                    string model = front ? low[rng.Next(low.Length)] : tall[rng.Next(tall.Length)];
                    float size = model == "EnvGiantTree" ? 11f + (float)rng.NextDouble() * 8f
                               : model == "EnvArch" ? 6f + (float)rng.NextDouble() * 4f
                               : model.StartsWith("EnvJungle") || model == "EnvPalm" ? 7f + (float)rng.NextDouble() * 5f
                               : model == "EnvColumn" ? 3.5f + (float)rng.NextDouble() * 3f
                               : model == "EnvBoulder" ? 2.4f + (float)rng.NextDouble() * 2.6f
                               : 2.6f + (float)rng.NextDouble() * 2.4f;
                    if (front) size *= 0.75f;
                    SurroundProp(model, pos, (float)rng.NextDouble() * 360f, size);
                    // undergrowth round each piece
                    if (!front && rng.NextDouble() < 0.7)
                    {
                        var fp = pos + new Vector3((float)(rng.NextDouble() - 0.5) * cellSize * 0.6f, 0f, (float)(rng.NextDouble() - 0.5) * cellSize * 0.6f);
                        if (!InRiver(fp, 0f)) SurroundProp("EnvFern", fp, (float)rng.NextDouble() * 360f, 2.4f + (float)rng.NextDouble() * 2f);
                    }
                }
            // the wall of the jungle: giant trees shoulder to shoulder, and a dark canopy behind them, so the eye stops here
            // (nothing is built past it, which keeps the scene light to draw)
            for (int i = 0; i < 46; i++)
            {
                float a = i * Mathf.PI * 2f / 46f + (float)(rng.NextDouble() - 0.5) * 0.08f;
                float d = tableR * (2.75f + (float)rng.NextDouble() * 0.25f);
                SurroundProp(i % 3 == 0 ? "EnvJungleTree2" : "EnvGiantTree", new Vector3(Mathf.Cos(a) * d, groundY, Mathf.Sin(a) * d), (float)rng.NextDouble() * 360f, 14f + (float)rng.NextDouble() * 8f);
            }
            CanopyWall(tableR * 3.15f, groundY, tableR * 1.1f);
            // reeds and lilies along the river banks
            foreach (var path in rivers)
                for (int k = 2; k < path.Count; k += 3)
                {
                    var a = path[k - 1]; var b = path[k];
                    var dir = (b - a); dir.y = 0f; if (dir.sqrMagnitude < 0.001f) continue; dir.Normalize();
                    var side = new Vector3(-dir.z, 0f, dir.x);
                    float sgn = (k / 3) % 2 == 0 ? 1f : -1f;
                    SurroundProp("EnvReeds", b + side * sgn * (riverW * 0.52f), (float)rng.NextDouble() * 360f, 2.2f + (float)rng.NextDouble());
                    if (k % 2 == 0) SurroundProp("EnvLily", b + side * sgn * (riverW * 0.25f) + Vector3.up * 0.06f, (float)rng.NextDouble() * 360f, 2.6f);
                }
            // undergrowth hugging the plinth's foot
            for (int i = 0; i < 90; i++)
            {
                float a = (float)(rng.NextDouble() * Mathf.PI * 2f);
                float d = tableR * (1.08f + (float)rng.NextDouble() * 0.12f);
                var pos = new Vector3(Mathf.Cos(a) * d, groundY, Mathf.Sin(a) * d);
                string model = i % 5 == 0 ? "EnvBoulder" : i % 7 == 0 ? "EnvBlock" : "EnvFern";
                SurroundProp(model, pos, (float)rng.NextDouble() * 360f, model == "EnvFern" ? 2.6f + (float)rng.NextDouble() * 2f : 1.8f + (float)rng.NextDouble() * 1.5f);
            }
            // the sky and the haze
            ApplyJungleAtmosphere(tableR);
        }

        /// <summary>A smooth river line (Catmull-Rom through the points, given in terrace radii) on the forest floor.</summary>
        static List<Vector3> RiverPath(float tableR, float y, Vector2[] pts)
        {
            var outPts = new List<Vector3>();
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 p0 = pts[Mathf.Max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(pts.Length - 1, i + 2)];
                for (int s = 0; s < 10; s++)
                {
                    float t = s / 10f, t2 = t * t, t3 = t2 * t;
                    var q = 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
                    outPts.Add(new Vector3(q.x * tableR, y, q.y * tableR));
                }
            }
            var last = pts[pts.Length - 1];
            outPts.Add(new Vector3(last.x * tableR, y, last.y * tableR));
            return outPts;
        }

        static float DistToSegmentXZ(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = new Vector2(b.x - a.x, b.z - a.z); var ap = new Vector2(p.x - a.x, p.z - a.z);
            float t = Mathf.Clamp01(Vector2.Dot(ap, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            return (ap - ab * t).magnitude;
        }

        /// <summary>A river ribbon: muddy banks, then the water, a little above the forest floor, its ripples running along it.</summary>
        void BuildRiver(List<Vector3> path, float width)
        {
            Ribbon("RiverBank", path, width * 1.22f, 0.03f, GetMaterial(new Color(0.40f, 0.33f, 0.22f), 0.15f), 0f);
            Ribbon("River", path, width, 0.06f, BoardTexTiled("water_deep", new Color(0.92f, 1f, 1f), 0.92f, Palette.OceanDeep, 1f), width * 2.2f);
        }

        void Ribbon(string name, List<Vector3> path, float width, float lift, Material mat, float uvLen)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
            float run = 0f;
            for (int i = 0; i < path.Count; i++)
            {
                var a = path[Mathf.Max(0, i - 1)]; var b = path[Mathf.Min(path.Count - 1, i + 1)];
                var dir = b - a; dir.y = 0f; dir.Normalize();
                var side = new Vector3(-dir.z, 0f, dir.x) * (width * 0.5f);
                if (i > 0) run += Vector3.Distance(path[i], path[i - 1]);
                v.Add(path[i] - side + Vector3.up * lift); v.Add(path[i] + side + Vector3.up * lift);
                float vv = uvLen > 0f ? run / uvLen : 0f;
                uv.Add(new Vector2(0f, vv)); uv.Add(new Vector2(1f, vv));
                if (i > 0) { int k = v.Count - 4; tr.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 }); }
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tr, 0); mesh.RecalculateNormals();
            if (mesh.normals.Length > 0 && mesh.normals[0].y < 0f) { for (int k = 0; k < tr.Count; k += 3) { int x = tr[k + 1]; tr[k + 1] = tr[k + 2]; tr[k + 2] = x; } mesh.SetTriangles(tr, 0); mesh.RecalculateNormals(); }
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(_surroundings, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// <summary>A ring of deep canopy (an inward-facing wall of foliage) round the clearing: the far jungle, never drawn.</summary>
        void CanopyWall(float radius, float y, float height, int seg = 96)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg, c = Mathf.Cos(a), sn = Mathf.Sin(a);
                float bump = 1f + 0.12f * Mathf.Sin(a * 13f) + 0.07f * Mathf.Sin(a * 29f + 1.3f);   // a ragged treeline
                v.Add(new Vector3(c * radius, y - 0.2f, sn * radius)); v.Add(new Vector3(c * radius * 0.98f, y + height * bump, sn * radius * 0.98f));
                uv.Add(new Vector2(i / 6f, 0f)); uv.Add(new Vector2(i / 6f, 1f));
                if (i == seg) break;
                int b = i * 2;
                tr.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
            }
            var mesh = new Mesh { name = "CanopyWall" };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tr, 0); mesh.RecalculateNormals();
            // face inward, toward the board
            var n0 = mesh.normals[0];
            if (n0.x * v[0].x + n0.z * v[0].z > 0f) { for (int k = 0; k < tr.Count; k += 3) { int x = tr[k + 1]; tr[k + 1] = tr[k + 2]; tr[k + 2] = x; } mesh.SetTriangles(tr, 0); mesh.RecalculateNormals(); }
            mesh.RecalculateBounds();
            var go = new GameObject("CanopyWall");
            go.transform.SetParent(_surroundings, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = BoardTexTiled("ground_floor", new Color(0.55f, 0.75f, 0.50f), 0.05f, Palette.CanopyGreen, 1f);
        }

        void SurroundProp(string model, Vector3 pos, float yaw, float size)
        {
            var holder = new GameObject("Far_" + model).transform;
            holder.SetParent(_surroundings, false);
            holder.localPosition = pos;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (!CritterModels.SculptedModel(holder, "Models/" + model, Palette.InkAccent, Palette.InkAccent, size)) Destroy(holder.gameObject);
        }

        static Material _jungleSky;
        /// <summary>A green-hazed jungle sky (the built-in procedural sky, tinted) and a matching haze that swallows the far
        /// trees. The board itself stays clear: the haze only starts past the terrace.</summary>
        private void ApplyJungleAtmosphere(float tableR)
        {
            var haze = new Color(0.56f, 0.66f, 0.58f);
            if (_jungleSky == null)
            {
                var sh = Shader.Find("Skybox/Procedural");
                if (sh != null)
                {
                    _jungleSky = new Material(sh) { name = "JungleSky" };
                    if (_jungleSky.HasProperty("_SkyTint")) _jungleSky.SetColor("_SkyTint", new Color(0.42f, 0.62f, 0.52f));
                    if (_jungleSky.HasProperty("_GroundColor")) _jungleSky.SetColor("_GroundColor", new Color(0.20f, 0.28f, 0.18f));
                    if (_jungleSky.HasProperty("_AtmosphereThickness")) _jungleSky.SetFloat("_AtmosphereThickness", 1.35f);
                    if (_jungleSky.HasProperty("_Exposure")) _jungleSky.SetFloat("_Exposure", 1.05f);
                    if (_jungleSky.HasProperty("_SunSize")) _jungleSky.SetFloat("_SunSize", 0.03f);
                }
            }
            if (_jungleSky != null) RenderSettings.skybox = _jungleSky;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = haze;
            RenderSettings.fogStartDistance = tableR * 1.9f;
            RenderSettings.fogEndDistance = tableR * 4.2f;
        }

        /// <summary>The trim on the two rings: bronze inlay lines, a dark carved band with bronze studs on the sandstone
        /// border, and a bronze edge round the walnut table, like the frames of the HUD panels and the relic cards.</summary>
        private void BuildTableTrim(float border, float table)
        {
            var bronze = GetMaterial(RuinTheme.Bronze, 0.75f);
            var gold = GetMaterial(Palette.FromHex("#C9A85C"), 0.7f);
            var band = TexturedMaterial(RuinTheme.Panel, "UI/ui_stone", 10f, 0.3f);
            float top = -0.10f + 0.06f;   // the border cylinder's top surface
            // sandstone border: a dark carved band between two bronze lines, studded at every 15 degrees
            float r0 = 13.1f * K;   // the water's edge
            Annulus("BorderInnerLine", r0 + 0.40f * K, r0 + 0.47f * K, top, 0.012f, bronze);
            Annulus("BorderBand", border - 0.95f * K, border - 0.45f * K, top, 0.008f, band);
            Annulus("BorderBandLineIn", border - 1.0f * K, border - 0.92f * K, top, 0.014f, gold);
            Annulus("BorderBandLineOut", border - 0.48f * K, border - 0.40f * K, top, 0.014f, gold);
            Annulus("BorderOuterLip", border - 0.08f * K, border + 0.04f * K, top - 0.02f, 0.03f, bronze);
            float mid = border - 0.70f * K;
            for (int i = 0; i < 24; i++)
            {
                float a = i * 15f * Mathf.Deg2Rad;
                var stud = GameObject.CreatePrimitive(i % 6 == 0 ? PrimitiveType.Cube : PrimitiveType.Cylinder);
                Destroy(stud.GetComponent<Collider>());
                stud.name = "BorderStud";
                stud.transform.SetParent(_boardRoot, false);
                stud.transform.localPosition = new Vector3(Mathf.Cos(a) * mid, top + 0.012f, Mathf.Sin(a) * mid);
                if (i % 6 == 0)
                {
                    // a bronze diamond at the four compass points
                    stud.transform.localRotation = Quaternion.Euler(0f, 45f - i * 15f, 0f);
                    stud.transform.localScale = new Vector3(0.34f * K, 0.02f, 0.34f * K);
                }
                else stud.transform.localScale = new Vector3(0.16f * K, 0.01f, 0.16f * K);
                stud.GetComponent<Renderer>().sharedMaterial = bronze;
            }
            // walnut table: a bronze edge and an inlay line just inside it
            float ttop = -0.38f + 0.25f;
            Annulus("TableEdge", table - 0.12f * K, table + 0.02f * K, ttop - 0.01f, 0.03f, bronze);
            Annulus("TableInlay", table - 0.55f * K, table - 0.47f * K, ttop, 0.006f, gold);
        }

        private void BuildStaticTableAndHexGrid()
        {
            if (_boardRoot != null)
                Destroy(_boardRoot.gameObject);

            _boardRoot = new GameObject("TabletopBoard3D").transform;
            _boardRoot.SetParent(transform, false);
            _tileObjects.Clear();
            _tileDecos.Clear();
            CritterModels.Mat = GetMaterial;

            // 1. The stone terrace (the table), the sandstone border and the sea round the Continent: round slabs mapped
            // flat so their flagstones and ripples keep their size all the way round
            Disc("AnankianTerrace", TableDiameter * K / 2f, -0.13f, 0.375f, BoardTexTiled("terrace_stone", new Color(0.78f, 0.76f, 0.70f), 0.18f, Palette.FromHex("#4A3320"), 1f), 6f);
            Disc("BoardBorder", 28.5f * K / 2f, -0.04f, 0.12f, BoardTexTiled("terrace_stone", new Color(1f, 0.94f, 0.80f), 0.2f, RuinTheme.Sandstone, 1f), 4.5f);
            BuildTableTrim(28.5f * K / 2f, TableDiameter * K / 2f);
            Disc("SurroundingWater", 26.2f * K / 2f, 0.01f, 0.10f, BoardTexTiled("water_deep", Color.white, 0.92f, Palette.OceanDeep, 1f), 9f);
            BuildWaterEdge(26.2f * K / 2f);
            BuildJungleSurroundings();

            // 1b. The Excavation Area, Relic Deck and Burned Area on the wooden ring (rebuilt with the pieces)
            var zonesRoot = new GameObject("TableZonesRoot").transform;
            zonesRoot.SetParent(_boardRoot, false);
            zonesRoot.localPosition = new Vector3(0f, -0.13f, 0f);   // the oak tabletop's surface
            _tableZones = new TableZones3D(zonesRoot, GetMaterial, K);

            // 2. Selection ring
            _selectionRing = new GameObject("HexSelectionRing");
            _selectionRing.transform.SetParent(_boardRoot, false);
            // a thin gold frame that sits right on the tile's rim (flush, so it never floats among the pieces on the tile)
            _selectionRing.AddComponent<MeshFilter>().sharedMesh = CreateHexFrameMesh(HexRadius * 0.985f, HexRadius * 0.86f, -0.03f, 0.008f);
            _selectionRing.AddComponent<MeshRenderer>().sharedMaterial = GetMaterial(Palette.AuthorityGold, 0.8f);
            _selectionRing.SetActive(false);

            // 3. The 108 tiles. Terrain props sit in a "Deco" child so a faction tile can replace the whole look.
            foreach (var kvp in _engine.Board)
            {
                var coord = kvp.Key;
                var tileState = kvp.Value;

                var hexGo = new GameObject($"Hex_{coord.q}_{coord.r}");
                hexGo.transform.SetParent(_boardRoot, false);
                hexGo.transform.localPosition = coord.ToWorldPosition(HexRadius);

                var relay = hexGo.AddComponent<HexTileClickRelay>();
                relay.Coord = coord;
                relay.BoardRenderer = this;
                hexGo.AddComponent<MeshFilter>().sharedMesh = _hexCylinderMesh;
                hexGo.AddComponent<MeshRenderer>();
                SetTileLook(hexGo, coord, GetTerrainMaterial(tileState.BaseTerrain));
                hexGo.AddComponent<MeshCollider>().sharedMesh = _hexCylinderMesh;

                var deco = new GameObject("Deco").transform;
                deco.SetParent(hexGo.transform, false);
                CreateTerrainDecorations(deco, tileState.BaseTerrain, coord.q * 31 + coord.r * 17);
                _tileObjects[coord] = hexGo;
                _tileDecos[coord] = deco.gameObject;
                _tileDecoTerrain[coord] = tileState.BaseTerrain;
            }
            BuildShoreline();
        }

        /// <summary>A sandy skirt under every tile at the start (forests, ruins and the streams):
        /// it fills the gaps between neighbouring tiles with sand, and on the edge it slopes from the tiles' top edge down
        /// into the sea, so the board meets the water in a shoreline instead of a cliff of tile sides and gaps.</summary>
        private void BuildShoreline()
        {
            var centers = new List<Vector3>();
            var sandy = new HashSet<Vector3>();
            var streamTiles = new List<Vector3>();
            foreach (var kv in _engine.Board)
            {
                var wp = kv.Key.ToWorldPosition(HexRadius);
                centers.Add(wp);
                if (kv.Value.BaseTerrain == TileTerrainType.Stream) streamTiles.Add(wp);
                // every tile at the start: forests, ruins and the streams through the middle too
                sandy.Add(wp);
            }
            // corners shared by neighbouring sides use one vertex, so the slope shades smoothly (no line at each corner)
            var weld = new Dictionary<Vector3Int, int>();
            float step = Mathf.Sqrt(3f) * HexRadius;
            var verts = new List<Vector3>(); var tris = new List<int>(); var uvs = new List<Vector2>();
            float rIn = HexRadius * 0.93f, rOut = HexRadius + 0.85f * K, yIn = TileThickness - 0.05f, yOut = -0.07f;
            foreach (var c in centers)
            {
                bool edge = false;
                for (int i = 0; i < 6 && !edge; i++)
                {
                    float ang = Mathf.Deg2Rad * (60f * i);
                    var n = c + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * step;
                    if (!centers.Exists(o => (o - n).sqrMagnitude < 0.25f)) edge = true;
                }
                if (!edge && !sandy.Contains(c)) continue;
                // a full six-sided frustum: the sides that face inland stay hidden under the neighbours and fill the
                // gaps between them, the sides that face the sea become the beach
                for (int i = 0; i < 6; i++)
                {
                    float a0 = Mathf.Deg2Rad * (60f * i - 30f), a1 = Mathf.Deg2Rad * (60f * (i + 1) - 30f);
                    var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)); var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    var quad = new[] { c + d0 * rIn + Vector3.up * yIn, c + d1 * rIn + Vector3.up * yIn,
                                       c + d0 * rOut + Vector3.up * yOut, c + d1 * rOut + Vector3.up * yOut };
                    var ix = new int[4];
                    for (int k = 0; k < 4; k++)
                    {
                        var key = new Vector3Int(Mathf.RoundToInt(quad[k].x * 500f), Mathf.RoundToInt(quad[k].y * 500f), Mathf.RoundToInt(quad[k].z * 500f));
                        if (!weld.TryGetValue(key, out ix[k]))
                        {
                            ix[k] = verts.Count; weld[key] = ix[k];
                            verts.Add(quad[k]); uvs.Add(new Vector2(quad[k].x, quad[k].z));   // world x/z: remapped to the board map below
                        }
                    }
                    tris.AddRange(new[] { ix[0], ix[1], ix[2], ix[1], ix[3], ix[2] });
                }
            }
            if (verts.Count == 0) return;
            // one map over the whole board (so overlapping slopes under neighbouring tiles agree on their colour): sand round
            // the outer ring and under the streams through the middle, mossy green everywhere else
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (var v in verts) { minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x); minZ = Mathf.Min(minZ, v.z); maxZ = Mathf.Max(maxZ, v.z); }
            float span = Mathf.Max(maxX - minX, maxZ - minZ) + 0.01f;
            for (int i = 0; i < uvs.Count; i++) uvs[i] = new Vector2((uvs[i].x - minX) / span, (uvs[i].y - minZ) / span);
            var edgeTiles = centers.Where(c =>
            {
                for (int i = 0; i < 6; i++)
                {
                    float ang = Mathf.Deg2Rad * (60f * i);
                    var n = c + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * step;
                    if (!centers.Exists(o => (o - n).sqrMagnitude < 0.25f)) return true;
                }
                return false;
            }).ToList();
            var boardMap = ShoreMapTexture(minX, minZ, span, step, edgeTiles, streamTiles, centers);
            var mesh = new Mesh { name = "Shoreline", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.SetUVs(0, uvs);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            // which way the triangles face depends on the winding: make sure the beach faces up
            if (mesh.normals.Length > 0 && mesh.normals[0].y < 0f)
            {
                for (int t = 0; t < tris.Count; t += 3) { int x = tris[t + 1]; tris[t + 1] = tris[t + 2]; tris[t + 2] = x; }
                mesh.SetTriangles(tris, 0); mesh.RecalculateNormals();
            }
            var go = new GameObject("Shoreline");
            go.transform.SetParent(_boardRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            // the colours (and a fine grain) are in the board map, so the material itself is white
            var sandMat = new Material(GetMaterial(Color.white, 0.15f));
            sandMat.mainTexture = boardMap;
            if (sandMat.HasProperty("_BaseMap")) sandMat.SetTexture("_BaseMap", boardMap);
            go.AddComponent<MeshRenderer>().sharedMaterial = sandMat;
        }

        /// <summary>The board map under the tiles: sand round the outer ring of tiles, a dark blue riverbed gradient under the stream tiles,
        /// mossy green under every other tile, with a fine grain. Sampled in board space so every slope that overlaps a gap
        /// shows the same colour.</summary>
        private static Texture2D ShoreMapTexture(float minX, float minZ, float span, float step, List<Vector3> edgeTiles, List<Vector3> streamTiles, List<Vector3> allTiles)
        {
            const int N = 1024, C = 96;
            Color sand = Color.Lerp(Color.Lerp(Palette.ParchmentMap, Palette.FallenLeafTile, 0.25f), new Color(0.62f, 0.56f, 0.42f), 0.35f);
            Color moss = Color.Lerp(Palette.ForestTile, Color.black, 0.30f);
            // a coarse field of "tiles from the edge", sampled smoothly
            var field = new float[C + 1, C + 1];
            var wet = new float[C + 1, C + 1];
            var deepField = new float[C + 1, C + 1];   // under and beside the streams: a dark blue riverbed instead of sand
            Color shallow = Color.Lerp(Palette.RiverTile, Palette.OceanDeep, 0.55f), deep = Color.Lerp(Palette.OceanDeep, Color.black, 0.35f);
            for (int j = 0; j <= C; j++)
                for (int i = 0; i <= C; i++)
                {
                    float wx = minX + span * i / C, wz = minZ + span * j / C, bestE = float.MaxValue, bestS = float.MaxValue, bestA = float.MaxValue;
                    foreach (var e in edgeTiles) { float dx = wx - e.x, dz = wz - e.z; float d = dx * dx + dz * dz; if (d < bestE) bestE = d; }
                    foreach (var e in allTiles) { float dx = wx - e.x, dz = wz - e.z; float d = dx * dx + dz * dz; if (d < bestA) bestA = d; }
                    // the beach: everything past the outer ring, down to the water, is plain sand (no green creeping in)
                    if (bestE <= bestA + 0.0001f) { field[i, j] = 1f; wet[i, j] = 0f; deepField[i, j] = 0f; continue; }
                    foreach (var e in streamTiles) { float dx = wx - e.x, dz = wz - e.z; float d = dx * dx + dz * dz; if (d < bestS) bestS = d; }
                    float sandE = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.8f, Mathf.Sqrt(bestE) / step));   // the outer ring only
                    float sandS = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.75f, Mathf.Sqrt(bestS) / step));  // under the streams
                    field[i, j] = sandE;
                    wet[i, j] = sandS;
                    // how deep: 1 right under a stream tile's middle, fading out toward its banks
                    float core = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.75f, Mathf.Sqrt(bestS) / step));
                    deepField[i, j] = core;
                }
            var rng = new System.Random(7031);
            const int G = 128;
            var lattice = new float[G, G];
            for (int y = 0; y < G; y++) for (int x = 0; x < G; x++) lattice[x, y] = (float)rng.NextDouble();
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
            {
                float fy = y * C / (float)N; int y0 = Mathf.Min((int)fy, C - 1); float ty = fy - y0;
                for (int x = 0; x < N; x++)
                {
                    float fx = x * C / (float)N; int x0 = Mathf.Min((int)fx, C - 1); float tx = fx - x0;
                    float d = Mathf.Lerp(Mathf.Lerp(field[x0, y0], field[x0 + 1, y0], tx), Mathf.Lerp(field[x0, y0 + 1], field[x0 + 1, y0 + 1], tx), ty);
                    var col = Color.Lerp(moss, sand, d);   // d: how sandy (1 by the outer ring, 0 elsewhere)
                    float w = Mathf.Lerp(Mathf.Lerp(wet[x0, y0], wet[x0 + 1, y0], tx), Mathf.Lerp(wet[x0, y0 + 1], wet[x0 + 1, y0 + 1], tx), ty);
                    float k = Mathf.Lerp(Mathf.Lerp(deepField[x0, y0], deepField[x0 + 1, y0], tx), Mathf.Lerp(deepField[x0, y0 + 1], deepField[x0 + 1, y0 + 1], tx), ty);
                    // the riverbed: a blue gradient, darkest under the middle of each stream tile (the beach stays sand)
                    col = Color.Lerp(col, Color.Lerp(shallow, deep, k), Mathf.Clamp01(w - d * 0.6f));
                    // grain: value noise and a few specks (the same look as the old tiled sand)
                    float gx = x * G / (float)N * 0.9f, gy = y * G / (float)N * 0.9f;
                    int lx = (int)gx % G, ly = (int)gy % G, lx1 = (lx + 1) % G, ly1 = (ly + 1) % G;
                    float ux = gx - (int)gx, uy = gy - (int)gy; ux = ux * ux * (3f - 2f * ux); uy = uy * uy * (3f - 2f * uy);
                    float v = Mathf.Lerp(Mathf.Lerp(lattice[lx, ly], lattice[lx1, ly], ux), Mathf.Lerp(lattice[lx, ly1], lattice[lx1, ly1], ux), uy);
                    float speck = (float)rng.NextDouble();
                    float g = 0.92f + 0.08f * v + (speck > 0.97f ? -0.08f : speck < 0.03f ? 0.05f : 0f);
                    col *= g;
                    px[y * N + x] = new Color32((byte)Mathf.Clamp(col.r * 255f, 0, 255), (byte)Mathf.Clamp(col.g * 255f, 0, 255), (byte)Mathf.Clamp(col.b * 255f, 0, 255), 255);
                }
            }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "ShoreMap", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
            tex.SetPixels32(px); tex.Apply(true);
            return tex;
        }

        /// <summary>A small tileable sand grain: soft value noise around white, so the material's colour shows through.</summary>
        private static Texture2D SandGrainTexture()
        {
            const int N = 128, G = 16;
            var rng = new System.Random(7031);
            var lattice = new float[G, G];
            for (int y = 0; y < G; y++) for (int x = 0; x < G; x++) lattice[x, y] = (float)rng.NextDouble();
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float fx = x * G / (float)N, fy = y * G / (float)N;
                    int x0 = (int)fx, y0 = (int)fy, x1 = (x0 + 1) % G, y1 = (y0 + 1) % G;
                    float tx = fx - x0, ty = fy - y0;
                    tx = tx * tx * (3f - 2f * tx); ty = ty * ty * (3f - 2f * ty);
                    float v = Mathf.Lerp(Mathf.Lerp(lattice[x0, y0], lattice[x1, y0], tx), Mathf.Lerp(lattice[x0, y1], lattice[x1, y1], tx), ty);
                    float speck = (float)rng.NextDouble();
                    float g = 0.90f + 0.08f * v + (speck > 0.97f ? -0.08f : speck < 0.03f ? 0.05f : 0f);
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255);
                    px[y * N + x] = new Color32(b, b, b, 255);
                }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "SandGrain", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        // Tile layout (pointy-top hex, tips toward +Z/back and -Z/front, camera looks from the front):
        // building at the back tip, two token spots either side of it, units in faction blocks across the front,
        // terrain props in the left/right back corners. Room for 12 units (two full factions), 2 tokens and a building.
        private Vector3 BuildingSpot => new Vector3(0f, 0f, 0.52f * K);
        private Vector3 TokenSpot(int i) => new Vector3((i == 0 ? -0.52f : 0.52f) * K, 0f, 0.42f * K);
        private Vector3[] PropSpots => new[] { new Vector3(-0.45f * K, 0f, 0.70f * K), new Vector3(0.45f * K, 0f, 0.70f * K) };
        // unit grid: 4 columns x 3 rows across the front of the tile (12 spots)
        private static readonly float[] UnitCols = { -0.57f, -0.19f, 0.19f, 0.57f };
        private static readonly float[] UnitRows = { 0.08f, -0.26f, -0.58f };
        private const float UnitScaleK = 0.85f;

        private Transform Prop(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Vector3 euler, Color c, float smooth = 0.35f)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.GetComponent<Renderer>().sharedMaterial = GetMaterial(c, smooth);
            return go.transform;
        }

        /// <summary>Curly Tail's road (packed dirt with cobbles and log edging) or bridge (a plank deck with rails over the
        /// water), running from one tile's center toward its neighbour's.</summary>
        private void DrawRoad(RoadPiece r)
        {
            Vector3 a = r.A.ToWorldPosition(HexRadius) + Vector3.up * TileThickness;
            Vector3 b = r.B.ToWorldPosition(HexRadius) + Vector3.up * TileThickness;
            var root = new GameObject(r.IsBridge ? "Bridge" : "Road").transform;
            root.SetParent(_piecesRoot, false);
            Vector3 dir = (b - a).normalized;
            float len = Vector3.Distance(a, b) - 0.5f * HexRadius;   // stops short of both centers, where the units stand
            root.localPosition = (a + b) * 0.5f;
            root.localRotation = Quaternion.LookRotation(dir, Vector3.up);
            Color wood = Palette.WoodPlank, dark = Color.Lerp(Palette.WoodPlank, Palette.InkAccent, 0.45f);
            float w = 0.30f * HexRadius;
            if (!r.IsBridge)
            {
                Prop(root, PrimitiveType.Cube, new Vector3(0f, 0.012f, 0f), new Vector3(w, 0.02f, len), Vector3.zero, Color.Lerp(Palette.TableOak, Palette.ParchmentMap, 0.35f), 0.1f);
                foreach (var sx in new[] { -1f, 1f })
                    Prop(root, PrimitiveType.Cylinder, new Vector3(sx * w * 0.55f, 0.03f, 0f), new Vector3(0.05f * HexRadius, len / 2f, 0.05f * HexRadius), new Vector3(90f, 0f, 0f), dark, 0.2f);
                int n = Mathf.Max(3, Mathf.RoundToInt(len / (0.12f * HexRadius)));
                for (int i = 0; i < n; i++)
                {
                    float z = -len / 2f + (i + 0.5f) * len / n;
                    float x = ((i * 37) % 5 - 2) * 0.03f * HexRadius;
                    Prop(root, PrimitiveType.Sphere, new Vector3(x, 0.025f, z), new Vector3(0.09f, 0.03f, 0.08f) * HexRadius, new Vector3(0f, i * 40f, 0f), Palette.RuinStoneLight, 0.2f);
                }
            }
            else
            {
                // a gentle arch of planks with a rail on each side and posts at the ends
                int n = Mathf.Max(5, Mathf.RoundToInt(len / (0.09f * HexRadius)));
                for (int i = 0; i < n; i++)
                {
                    float t = (i + 0.5f) / n, z = -len / 2f + t * len;
                    float y = 0.04f + Mathf.Sin(t * Mathf.PI) * 0.12f * HexRadius;
                    float slope = Mathf.Cos(t * Mathf.PI) * 0.12f * HexRadius * Mathf.PI / len;
                    Prop(root, PrimitiveType.Cube, new Vector3(0f, y, z), new Vector3(w * 1.05f, 0.025f, len / n * 0.85f), new Vector3(-Mathf.Atan(slope) * Mathf.Rad2Deg, 0f, (i % 2) * 2f - 1f), i % 3 == 0 ? dark : wood, 0.25f);
                }
                foreach (var sx in new[] { -1f, 1f })
                {
                    for (int i = 0; i <= 4; i++)
                    {
                        float t = i / 4f, z = -len / 2f + t * len;
                        float y = 0.04f + Mathf.Sin(t * Mathf.PI) * 0.12f * HexRadius;
                        Prop(root, PrimitiveType.Cube, new Vector3(sx * w * 0.55f, y + 0.06f * HexRadius, z), new Vector3(0.03f, 0.12f, 0.03f) * HexRadius, Vector3.zero, dark, 0.2f);
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        float t0 = i / 4f, t1 = (i + 1) / 4f;
                        Vector3 p0 = new Vector3(sx * w * 0.55f, 0.04f + Mathf.Sin(t0 * Mathf.PI) * 0.12f * HexRadius + 0.12f * HexRadius, -len / 2f + t0 * len);
                        Vector3 p1 = new Vector3(sx * w * 0.55f, 0.04f + Mathf.Sin(t1 * Mathf.PI) * 0.12f * HexRadius + 0.12f * HexRadius, -len / 2f + t1 * len);
                        var rail = Prop(root, PrimitiveType.Cube, (p0 + p1) / 2f, new Vector3(0.025f * HexRadius, 0.025f * HexRadius, Vector3.Distance(p0, p1)), Vector3.zero, wood, 0.25f);
                        rail.localRotation = Quaternion.LookRotation(p1 - p0, Vector3.up);
                    }
                }
            }
            // a gold Curly Tail marker stake at the middle so ownership reads at a glance
            Prop(root, PrimitiveType.Cylinder, new Vector3(w * 0.75f, 0.06f, 0f), new Vector3(0.04f, 0.06f, 0.04f) * HexRadius, Vector3.zero, _engine.Players[r.OwnerPlayerIndex].Faction.SecondaryColor, 0.6f);
        }

        /// <summary>A sculpted environment prop (Tools/Blender/environment.py) standing in a holder, turned by the seed;
        /// false if the model isn't in the project (the primitive fallback is used then).</summary>
        private bool EnvProp(Transform holder, string model, float size, int seed, Color? tint = null)
        {
            var spin = new GameObject(model).transform;
            spin.SetParent(holder, false);
            spin.localRotation = Quaternion.Euler(0f, (seed * 47) % 360, 0f);
            var c = tint ?? Palette.InkAccent;
            if (CritterModels.SculptedModel(spin, "Models/" + model, c, c, size)) return true;
            Destroy(spin.gameObject);
            return false;
        }

        private static readonly string[] JungleTrees = { "EnvJungleTree", "EnvJungleTree2", "EnvPalm" };

        private void CreateTerrainDecorations(Transform parent, TileTerrainType terrain, int seed = 0)
        {
            float top = TileThickness;
            int i = 0;
            uint h = (uint)(seed * 2654435761u);
            foreach (var spot in PropSpots)
            {
                var holder = new GameObject("Props").transform;
                holder.SetParent(parent, false);
                holder.localPosition = spot + new Vector3(0f, top, 0f);
                holder.localScale = Vector3.one * PK * 0.9f;
                var at = Vector3.zero;
                int pick = (int)((h >> (i * 5)) & 31);
                if (terrain == TileTerrainType.Forest)
                {
                    // a jungle tree (broadleaf or palm) with ferns at its feet, kept low so it doesn't hide the pieces behind it
                    if (EnvProp(holder, JungleTrees[pick % JungleTrees.Length], 0.54f + (pick % 4) * 0.04f, seed + i))
                    {
                        var fern = new GameObject("Fern").transform; fern.SetParent(holder, false); fern.localPosition = new Vector3(i == 0 ? 0.18f : -0.18f, 0f, -0.12f);
                        EnvProp(fern, "EnvFern", 0.40f, seed + 7 + i);
                        i++; continue;
                    }
                    // small pine: trunk + two tapered canopy tiers, tilted a few degrees
                    float tilt = i == 0 ? 4f : -5f;
                    Prop(holder, PrimitiveType.Cylinder, at + new Vector3(0f, 0.08f, 0f), new Vector3(0.07f, 0.08f, 0.07f), new Vector3(0f, 0f, tilt), Palette.TableOak);
                    Prop(holder, PrimitiveType.Sphere, at + new Vector3(0f, 0.24f, 0f), new Vector3(0.26f, 0.22f, 0.26f), new Vector3(0f, 0f, tilt), Palette.CanopyGreen);
                    Prop(holder, PrimitiveType.Sphere, at + new Vector3(0f, 0.38f, 0f), new Vector3(0.17f, 0.18f, 0.17f), new Vector3(0f, 0f, tilt), Palette.CanopyLight);
                }
                else if (terrain == TileTerrainType.Ruin)
                {
                    // a broken column on one side, a tumbled carved block on the other
                    if (EnvProp(holder, i == 0 ? "EnvColumn" : "EnvBlock", i == 0 ? 0.60f : 0.52f, seed + i)) { i++; continue; }
                    if (i == 0)
                        Prop(holder, PrimitiveType.Cylinder, at + new Vector3(0f, 0.16f, 0f), new Vector3(0.14f, 0.16f, 0.14f), new Vector3(6f, 15f, -5f), Palette.RuinStoneLight);
                    else
                        Prop(holder, PrimitiveType.Cube, at + new Vector3(0f, 0.07f, 0f), new Vector3(0.24f, 0.12f, 0.12f), new Vector3(0f, 25f, 8f), Palette.RuinStoneDark);
                }
                else if (terrain == TileTerrainType.Stream)
                {
                    // lily pads with a flower, and a stand of reeds
                    if (EnvProp(holder, i == 0 ? "EnvLily" : "EnvReeds", i == 0 ? 0.54f : 0.46f, seed + i)) { i++; continue; }
                    Prop(holder, PrimitiveType.Cylinder, at + new Vector3(0f, 0.01f, 0f), new Vector3(0.18f, 0.008f, 0.18f), Vector3.zero, Palette.LilyPad, 0.6f);
                    Prop(holder, PrimitiveType.Cube, at + new Vector3(0.12f, 0.09f, 0.05f), new Vector3(0.02f, 0.18f, 0.02f), new Vector3(0f, 0f, 8f), Palette.LilyPad);
                }
                i++;
            }
        }

        /// <summary>A faction tile replaces the tile it covers (Part 4): new top color, the old props hidden, its own props shown.</summary>
        private void ApplyOverlayLook(HexTileState tile)
        {
            if (!_tileObjects.TryGetValue(tile.Coord, out var hexGo)) return;
            // a tile whose ground changed (Deluge, the Capybaras' Forbidden Jar) gets new props for its new terrain
            if (_tileDecoTerrain.TryGetValue(tile.Coord, out var builtFor) && builtFor != tile.BaseTerrain && _tileDecos.TryGetValue(tile.Coord, out var oldDeco))
            {
                Destroy(oldDeco);
                var nd = new GameObject("Deco").transform;
                nd.SetParent(hexGo.transform, false);
                CreateTerrainDecorations(nd, tile.BaseTerrain, tile.Coord.q * 31 + tile.Coord.r * 17);
                _tileDecos[tile.Coord] = nd.gameObject;
                _tileDecoTerrain[tile.Coord] = tile.BaseTerrain;
            }
            bool overlay = tile.Overlay != FactionOverlayTileType.None;
            SetTileLook(hexGo, tile.Coord, overlay ? GetOverlayMaterial(tile.Overlay) : GetTerrainMaterial(tile.BaseTerrain));
            if (_tileDecos.TryGetValue(tile.Coord, out var deco))
                deco.SetActive((!overlay || tile.Overlay == FactionOverlayTileType.Miasma_Hidden) && !_hiddenDecos.Contains(tile.Coord));
            // Royal Decree: the marked tile turns black until it explodes
            bool decree = _engine.Players.Any(pl => pl.RoyalDecreeArmed && pl.RoyalDecreeTile.Equals(tile.Coord));
            if (decree)
                SetTileLook(hexGo, tile.Coord, GetMaterial(new Color(0.04f, 0.04f, 0.05f), 0.15f));
            if (!overlay)
            {
                if (decree)
                {
                    // the black tile can be hovered and clicked to read what the Royal Decree will do
                    var mark = new GameObject("RoyalDecreeMark").transform;
                    mark.SetParent(_piecesRoot, false);
                    mark.localPosition = tile.Coord.ToWorldPosition(HexRadius) + new Vector3(0f, TileThickness, 0f);
                    TagPiece(mark.gameObject, PieceKind.FactionTile, tile.Coord, new Vector3(0f, 0.03f, 0f), new Vector3(1.6f * K, 0.06f, 1.6f * K));
                }
                if (_engine.IsQuarried(tile.Coord)) QuarryMarker(tile.Coord);
                return;
            }

            var root = new GameObject($"FactionTile_{tile.Overlay}").transform;
            root.SetParent(_piecesRoot, false);
            root.localPosition = tile.Coord.ToWorldPosition(HexRadius) + new Vector3(0f, TileThickness, 0f);
            float top = 0f;
            int n = 0;
            foreach (var spot in PropSpots)
            {
                var holder = new GameObject("Props").transform;
                holder.SetParent(root, false);
                holder.localPosition = spot + new Vector3(0f, top, 0f);
                holder.localScale = Vector3.one * PK * 0.9f;
                var at = Vector3.zero;
                switch (tile.Overlay)
                {
                    case FactionOverlayTileType.Fire:
                        if (EnvProp(holder, "EnvFire", 0.42f, n)) break;
                        Prop(holder, PrimitiveType.Sphere, at + new Vector3(0f, 0.10f, 0f), new Vector3(0.20f, 0.22f, 0.20f), Vector3.zero, Palette.FireTile, 0.6f);
                        Prop(holder, PrimitiveType.Sphere, at + new Vector3(0f, 0.24f, 0f), new Vector3(0.13f, 0.20f, 0.13f), Vector3.zero, Palette.CarrotOrange, 0.6f);
                        Prop(holder, PrimitiveType.Sphere, at + new Vector3(0f, 0.36f, 0f), new Vector3(0.07f, 0.14f, 0.07f), Vector3.zero, Palette.EmberYellow, 0.7f);
                        Prop(holder, PrimitiveType.Cylinder, at + new Vector3(0.1f, 0.04f, 0.1f), new Vector3(0.05f, 0.08f, 0.05f), new Vector3(70f, 30f, 0f), Palette.InkAccent);
                        break;
                    case FactionOverlayTileType.FallenLeaf_Unflipped:
                    case FactionOverlayTileType.FallenLeaf_Prank:
                    case FactionOverlayTileType.FallenLeaf_Trap:
                        bool heap = EnvProp(holder, "EnvLeaves", 0.40f, n + 5);
                        for (int l = 0; l < 3 && !heap; l++)
                            Prop(holder, PrimitiveType.Cube, at + new Vector3((l - 1) * 0.12f, 0.02f + l * 0.01f, (l % 2) * 0.09f),
                                 new Vector3(0.14f, 0.01f, 0.08f), new Vector3(0f, n * 70f + l * 47f, l * 6f), l == 1 ? Palette.LeafRust : Palette.FallenLeafTile);
                        // only the Tanuki player sees which kind a facedown leaf is: a red stake for a Trap, a yellow coin for a Prank
                        if (tile.Overlay == FactionOverlayTileType.FallenLeaf_Unflipped && n == 0 && ViewerSeesHiddenOf(tile.OverlayOwnerPlayerIndex))
                        {
                            if (tile.LeafIsTrap)
                            {
                                Prop(holder, PrimitiveType.Cylinder, at + new Vector3(0f, 0.10f, 0f), new Vector3(0.035f, 0.10f, 0.035f), Vector3.zero, new Color(0.85f, 0.18f, 0.14f), 0.4f);
                                Prop(holder, PrimitiveType.Cube, at + new Vector3(0.05f, 0.18f, 0f), new Vector3(0.09f, 0.06f, 0.01f), Vector3.zero, new Color(0.85f, 0.18f, 0.14f), 0.4f);
                            }
                            else
                                Prop(holder, PrimitiveType.Cylinder, at + new Vector3(0f, 0.09f, 0f), new Vector3(0.11f, 0.012f, 0.11f), new Vector3(70f, 0f, 0f), new Color(0.98f, 0.80f, 0.20f), 0.7f);
                        }
                        if (tile.Overlay == FactionOverlayTileType.FallenLeaf_Trap && n == 0)
                            for (int j = 0; j < 4; j++) // snapped trap jaws
                                Prop(holder, PrimitiveType.Cube, at + new Vector3((j - 1.5f) * 0.07f, 0.06f, -0.12f), new Vector3(0.03f, 0.09f, 0.03f), new Vector3(20f, 0f, 0f), Palette.InkAccent);
                        break;
                    case FactionOverlayTileType.Miasma_Revealed:
                        if (EnvProp(holder, "EnvMiasma", 0.46f, n)) break;
                        Prop(holder, PrimitiveType.Sphere, at + new Vector3(0f, 0.14f, 0f), new Vector3(0.22f, 0.12f, 0.22f), Vector3.zero, Palette.MiasmaMist, 0.2f);
                        Prop(holder, PrimitiveType.Sphere, at + new Vector3(0.08f, 0.26f, 0.05f), new Vector3(0.13f, 0.08f, 0.13f), Vector3.zero, Palette.MiasmaMist, 0.2f);
                        Prop(holder, PrimitiveType.Cube, at + new Vector3(-0.05f, 0.05f, -0.08f), new Vector3(0.06f, 0.10f, 0.03f), new Vector3(0f, 20f, 6f), Palette.BoneWhite); // grave marker
                        break;
                    case FactionOverlayTileType.CapybaraStream:
                        if (EnvProp(holder, n == 0 ? "EnvLily" : "EnvReeds", n == 0 ? 0.42f : 0.36f, n)) break;
                        Prop(holder, PrimitiveType.Cylinder, at + new Vector3(0f, 0.01f, 0f), new Vector3(0.18f, 0.008f, 0.18f), Vector3.zero, Palette.LilyPad, 0.6f);
                        Prop(holder, PrimitiveType.Cube, at + new Vector3(0.12f, 0.09f, 0.05f), new Vector3(0.02f, 0.18f, 0.02f), new Vector3(0f, 0f, 8f), Palette.LilyPad);
                        break;
                    case FactionOverlayTileType.SupplyLine:   // supply crates and a sack in the owner's color
                        if (n == 0 && EnvProp(holder, "EnvSupply", 0.50f, 1, tile.OverlayOwnerPlayerIndex >= 0 && tile.OverlayOwnerPlayerIndex < _engine.Players.Count ? _engine.Players[tile.OverlayOwnerPlayerIndex].Faction.PrimaryColor : Palette.WoodPlank)) break;
                        if (n == 0)
                        {
                            var own = tile.OverlayOwnerPlayerIndex >= 0 && tile.OverlayOwnerPlayerIndex < _engine.Players.Count ? _engine.Players[tile.OverlayOwnerPlayerIndex].Faction.PrimaryColor : Palette.WoodPlank;
                            Prop(holder, PrimitiveType.Cube, at + new Vector3(-0.05f, 0.06f, 0f), new Vector3(0.14f, 0.12f, 0.12f), new Vector3(0f, 15f, 0f), Color.Lerp(Palette.WoodPlank, Color.white, 0.12f));
                            Prop(holder, PrimitiveType.Cube, at + new Vector3(0.10f, 0.05f, 0.05f), new Vector3(0.10f, 0.10f, 0.10f), new Vector3(0f, -20f, 0f), Color.Lerp(Palette.WoodPlank, Color.white, 0.12f));
                            Prop(holder, PrimitiveType.Sphere, at + new Vector3(0.02f, 0.05f, -0.12f), new Vector3(0.10f, 0.09f, 0.10f), Vector3.zero, Palette.ParchmentMap);
                            Prop(holder, PrimitiveType.Cube, at + new Vector3(-0.14f, 0.20f, -0.06f), new Vector3(0.012f, 0.40f, 0.012f), Vector3.zero, Palette.WoodPlank);
                            Prop(holder, PrimitiveType.Cube, at + new Vector3(-0.09f, 0.35f, -0.06f), new Vector3(0.10f, 0.06f, 0.005f), Vector3.zero, own);
                        }
                        else
                        {
                            Prop(holder, PrimitiveType.Cube, at + new Vector3(-0.03f, 0.012f, 0f), new Vector3(0.12f, 0.02f, 0.03f), new Vector3(0f, 45f, 0f), Palette.InkAccent, 0.3f);   // a cart track chevron
                            Prop(holder, PrimitiveType.Cube, at + new Vector3(0.03f, 0.012f, 0f), new Vector3(0.12f, 0.02f, 0.03f), new Vector3(0f, -45f, 0f), Palette.InkAccent, 0.3f);
                        }
                        break;
                    case FactionOverlayTileType.Glacier:   // ice shards and a snow drift
                        if (EnvProp(holder, "EnvIce", 0.44f, n + 3)) break;
                        Prop(holder, PrimitiveType.Cube, at + new Vector3(0f, 0.08f, 0f), new Vector3(0.07f, 0.16f, 0.07f), new Vector3(8f, n * 37f, 12f), Palette.IceBlue, 0.85f);
                        Prop(holder, PrimitiveType.Cube, at + new Vector3(0.07f, 0.05f, 0.04f), new Vector3(0.05f, 0.10f, 0.05f), new Vector3(-10f, n * 51f, -8f), Palette.IceBlue, 0.85f);
                        Prop(holder, PrimitiveType.Sphere, at + new Vector3(-0.06f, 0.01f, -0.04f), new Vector3(0.18f, 0.03f, 0.12f), Vector3.zero, Palette.SnowWhite, 0.4f);
                        break;
                }
                n++;
            }
            // the whole tile is clickable, so clicking anywhere on a faction tile shows what it does
            TagPiece(root.gameObject, PieceKind.FactionTile, tile.Coord, new Vector3(0f, 0.03f, 0f), new Vector3(1.6f * K, 0.06f, 1.6f * K));
        }

        public void RebuildPieces()
        {
            if (_engine == null) return;
            AnimBeforeRebuild();
            if (_piecesRoot != null)
                Destroy(_piecesRoot.gameObject);

            _piecesRoot = new GameObject("TabletopPieces3D").transform;
            _piecesRoot.SetParent(transform, false);
            CritterModels.Mat = GetMaterial;
            _tableZones?.Rebuild(_engine);
            foreach (var road in _engine.Roads) DrawRoad(road);

            foreach (var kvp in _engine.Board)
            {
                var coord = kvp.Key;
                var tile = kvp.Value;
                Vector3 tileCenter = coord.ToWorldPosition(HexRadius) + new Vector3(0f, TileThickness, 0f);

                // 1. Faction tile: replaces the tile's look (Part 4)
                ApplyOverlayLook(tile);

                // 2. Building (max 1 per tile)
                if (tile.Building != null && tile.Building.Type != BuildingType.Chrysalis)   // the Chrysalis shows as its unit model only
                {
                    var owner = _engine.Players[tile.Building.OwnerPlayerIndex];
                    var bGo = CreateBuildingMiniature(tileCenter + BuildingSpot, tile.Building, owner);
                    TagPiece(bGo, PieceKind.Building, coord, new Vector3(0f, 0.25f, 0f), new Vector3(0.6f, 0.6f, 0.6f), building: tile.Building);
                }

                // 3. Tokens (max 2 per tile)
                for (int tIdx = 0; tIdx < tile.Tokens.Count && tIdx < 2; tIdx++)
                {
                    var tk = tile.Tokens[tIdx];
                    var tGo = CreateTokenMiniature(tileCenter + TokenSpot(tIdx) + new Vector3(0f, 0.02f, 0f), tk);
                    TagPiece(tGo, PieceKind.Token, coord, new Vector3(0f, 0.1f, 0f), new Vector3(0.5f, 0.3f, 0.5f), token: tk);
                }

                // 4. Units: each faction gets its own columns of the 4x3 grid (two full factions = 12 units)
                var owners = tile.Units.Select(x => x.OwnerPlayerIndex).Distinct().OrderBy(x => x).ToList();
                int nf = Mathf.Max(1, owners.Count);
                for (int bi = 0; bi < owners.Count; bi++)
                {
                    var mine = tile.Units.Where(x => x.OwnerPlayerIndex == owners[bi])
                                         .OrderByDescending(x => x.Definition.IsSpecialUnit).ToList();
                    // which grid columns this faction uses
                    float[] cols;
                    if (nf == 1) cols = new[] { -0.38f, 0f, 0.38f };
                    else if (nf == 2) cols = bi == 0 ? new[] { UnitCols[0], UnitCols[1] } : new[] { UnitCols[2], UnitCols[3] };
                    else if (nf == 3) cols = new[] { -0.78f + bi * 0.62f, -0.47f + bi * 0.62f };   // 3 factions: two columns each, spread wide
                    else cols = new[] { -0.80f + Mathf.Min(bi, 3) * 0.46f, -0.57f + Mathf.Min(bi, 3) * 0.46f };   // 4 factions: two narrow columns each
                    int perRow = cols.Length;
                    int rowsNeeded = Mathf.CeilToInt(mine.Count / (float)perRow);
                    float shrink = rowsNeeded > 3 ? 3f / rowsNeeded : 1f;
                    float unitScale = UnitScaleK * PK * shrink * (nf == 3 ? 0.85f : nf >= 4 ? 0.7f : 1f);
                    for (int ui = 0; ui < mine.Count; ui++)
                    {
                        int col = ui % perRow, row = ui / perRow;
                        float rz = rowsNeeded > 3 ? (UnitRows[0] - row * (0.66f / (rowsNeeded - 1))) : UnitRows[Mathf.Min(row, 2)];
                        float cx = cols[col];
                        if (nf == 1 && mine.Count == 1) cx = 0f;
                        var pos = tileCenter + new Vector3(cx * K, 0f, rz * K);
                        var u = mine[ui];
                        // a hired Snatchling keeps the Negotiators' colors (a contract scroll over its head shows who hired it)
                        var uGo = CreateCritterMiniature(pos, u, _engine.Players[u.HiredFromSeat >= 0 ? u.HiredFromSeat : u.OwnerPlayerIndex], ui, unitScale);
                        TagPiece(uGo, PieceKind.Unit, coord, new Vector3(0f, 0.25f, 0f), new Vector3(0.4f, 0.55f, 0.4f), unit: u);
                        var held = _engine.Shinies.Count > 0 ? _engine.ShinyOf(u) : null;
                        if (held != null) GemMarker(uGo.transform, held.Gem, true);
                        if (u.Poison > 0) PoisonMarker(uGo.transform, u.Poison, held != null);
                        if (u.Veteran) VeteranMarker(uGo.transform);
                        if (u.HiredFromSeat >= 0 || u.WeakPoint || u.KnockoffBlade || u.CockatriceTargeted || u.Bounty) DealMarker(uGo.transform, u, _engine.Players[u.OwnerPlayerIndex]);
                        if (u.Contracted && !u.Definition.IsSpecialUnit) BlackHat(uGo.transform);   // contracted special units go without the top hat (0.8.22)
                    }
                }
            }

            // 4b. Shiny Tokens: a cut gemstone on a little heap, its color showing which gem it is
            foreach (var sh in _engine.Shinies.Where(x => x.HolderId == null))
            {
                var root = new GameObject("ShinyToken").transform;
                root.SetParent(_piecesRoot, false);
                root.localPosition = sh.At.ToWorldPosition(HexRadius) + new Vector3(0.42f * K, TileThickness, -0.34f * K);
                root.localScale = Vector3.one * PK;
                if (!EnvProp(root, "EnvShinyHeap", 0.34f, sh.At.q + sh.At.r))
                    Prop(root, PrimitiveType.Sphere, new Vector3(0f, 0.02f, 0f), new Vector3(0.28f, 0.06f, 0.28f), Vector3.zero, Palette.RuinStoneLight, 0.2f);
                GemMarker(root, sh.Gem, false);   // every gem is face up: the Cockatrice can pick its targets
            }

            // 5. Iceberg Walls stand on the edge between two tiles (Glacier Kingdom)
            foreach (var w in _engine.IcebergWalls) CreateIcebergWall(w);
            AnimAfterRebuild();
        }

        /// <summary>A cut gem in its gem's color: floating over a holder's head, or standing on a Shiny Token.</summary>
        private void GemMarker(Transform parent, GemType? gem, bool overHead)
        {
            Color c = !gem.HasValue ? new Color(0.95f, 0.97f, 1f)
                    : gem.Value == GemType.Ruby ? new Color(0.86f, 0.10f, 0.20f)
                    : gem.Value == GemType.Emerald ? new Color(0.10f, 0.72f, 0.38f)
                    : gem.Value == GemType.Lapis ? new Color(0.14f, 0.30f, 0.86f) : new Color(1f, 0.74f, 0.12f);
            var g = new GameObject("Gem").transform;
            g.SetParent(parent, false);
            g.localPosition = overHead ? new Vector3(0f, 0.90f, 0f) : new Vector3(0f, 0.24f, 0f);
            const float k = 0.13f;
            // a cut crystal standing on end, flat-shaded so its facets catch the light
            var go = new GameObject("Stone");
            go.transform.SetParent(g, false);
            go.transform.localScale = new Vector3(k, k * 1.15f, k);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, 14f);   // stood slightly askew, like a gem set down
            go.AddComponent<MeshFilter>().sharedMesh = GemMesh();
            go.AddComponent<MeshRenderer>().sharedMaterial = GetMaterial(c, 0.97f);
            g.gameObject.AddComponent<GemSpin>();
        }

        private static Mesh _gemMesh;
        /// <summary>A cut gem crystal standing on end: a six-sided bipyramid with a short girdle, flat facets that catch
        /// the light, taller than it is wide so it never reads as a cap or a coin.</summary>
        private static Mesh GemMesh()
        {
            if (_gemMesh != null) return _gemMesh;
            const int n = 6;
            float topY = 1.15f, ringHi = 0.38f, ringLo = -0.12f, botY = -0.95f, r = 0.55f, tableR = 0.22f, tableY = 0.98f;
            var verts = new List<Vector3>(); var tris = new List<int>();
            // each facet is added with both windings so it shows whichever way it faces (flat normals per facet)
            System.Action<Vector3, Vector3, Vector3> tri = (a, b, cc) =>
            {
                int i = verts.Count; verts.Add(a); verts.Add(b); verts.Add(cc); tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                i = verts.Count; verts.Add(a); verts.Add(cc); verts.Add(b); tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            };
            System.Func<float, float, float, Vector3> ring = (rad, y, ang) => new Vector3(rad * Mathf.Cos(ang), y, rad * Mathf.Sin(ang));
            var top = new Vector3(0f, tableY, 0f); var bot = new Vector3(0f, botY, 0f);
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                Vector3 t0 = ring(tableR, tableY, a0), t1 = ring(tableR, tableY, a1);
                Vector3 h0 = ring(r, ringHi, a0), h1 = ring(r, ringHi, a1), l0 = ring(r, ringLo, a0), l1 = ring(r, ringLo, a1);
                tri(top, t1, t0);                            // small flat table at the tip
                tri(t0, t1, h1); tri(t0, h1, h0);            // crown facets
                tri(h0, h1, l1); tri(h0, l1, l0);            // girdle
                tri(l0, l1, bot);                            // pavilion down to the point
            }
            _gemMesh = new Mesh { name = "Gem" };
            _gemMesh.SetVertices(verts);
            _gemMesh.SetTriangles(tris, 0);
            _gemMesh.RecalculateNormals();
            _gemMesh.RecalculateBounds();
            return _gemMesh;
        }

        /// <summary>Toadstool Apothecaries poison counters: up to 3 sickly green drops over the unit (3 hurt in its Draw phase).</summary>
        /// <summary>Quarry: a pickaxe leaning on a little heap of cut stone at the edge of the ruin being quarried.</summary>
        private void QuarryMarker(HexCoord at)
        {
            var g = new GameObject("QuarryMark").transform;
            g.SetParent(_piecesRoot, false);
            g.localPosition = at.ToWorldPosition(HexRadius) + new Vector3(0.95f * K, TileThickness, -0.55f * K);
            g.localScale = Vector3.one * PK;
            var stone = Palette.RuinStoneLight;
            Prop(g, PrimitiveType.Cube, new Vector3(0f, 0.06f, 0f), new Vector3(0.16f, 0.12f, 0.12f), new Vector3(0f, 20f, 0f), stone, 0.85f);
            Prop(g, PrimitiveType.Cube, new Vector3(0.13f, 0.05f, 0.05f), new Vector3(0.12f, 0.10f, 0.10f), new Vector3(0f, -15f, 0f), Palette.RuinStoneDark, 0.85f);
            Prop(g, PrimitiveType.Cube, new Vector3(0.05f, 0.16f, 0.02f), new Vector3(0.11f, 0.09f, 0.09f), new Vector3(0f, 40f, 8f), stone, 0.85f);
            Prop(g, PrimitiveType.Cylinder, new Vector3(-0.12f, 0.18f, 0f), new Vector3(0.025f, 0.18f, 0.025f), new Vector3(0f, 0f, -28f), Palette.WoodPlank, 0.6f);   // the haft
            Prop(g, PrimitiveType.Cube, new Vector3(-0.04f, 0.34f, 0f), new Vector3(0.26f, 0.035f, 0.035f), new Vector3(0f, 0f, -28f), new Color(0.55f, 0.58f, 0.62f), 0.9f);   // the head
        }

        /// <summary>A Chicken Consul Veteran: two gold chevrons beside the unit's head.</summary>
        private void VeteranMarker(Transform parent)
        {
            var g = new GameObject("Veteran").transform;
            g.SetParent(parent, false);
            g.localPosition = new Vector3(-0.32f, 0.72f, 0f);
            for (int k = 0; k < 2; k++)
                for (int sd = -1; sd <= 1; sd += 2)
                    Prop(g, PrimitiveType.Cube, new Vector3(sd * 0.045f, k * 0.09f, 0f), new Vector3(0.11f, 0.03f, 0.03f), new Vector3(0f, 0f, sd * 35f), Palette.AuthorityGold, 0.9f);
        }

        private void PoisonMarker(Transform parent, int n, bool gemToo)
        {
            var g = new GameObject("Poison").transform;
            g.SetParent(parent, false);
            g.localPosition = new Vector3(0f, gemToo ? 1.05f : 0.85f, 0f);
            int shown = Mathf.Min(3, n);
            var c = n >= 3 ? new Color(0.62f, 0.95f, 0.20f) : new Color(0.42f, 0.70f, 0.18f);
            for (int i = 0; i < shown; i++)
                Prop(g, PrimitiveType.Sphere, new Vector3((i - (shown - 1) * 0.5f) * 0.13f, 0f, 0f), new Vector3(0.09f, 0.12f, 0.09f), Vector3.zero, c, 0.9f);
            if (n > 3) Prop(g, PrimitiveType.Sphere, new Vector3(0f, 0.13f, 0f), new Vector3(0.07f, 0.07f, 0.07f), Vector3.zero, c, 0.9f);
        }

        /// <summary>Shrewd Negotiators markers: a contract scroll in the hirer's color, a red Weak Point target, a Knockoff Blade.</summary>
        private void DealMarker(Transform parent, UnitInstance u, PlayerState owner)
        {
            var g = new GameObject("Deal").transform;
            g.SetParent(parent, false);
            g.localPosition = new Vector3(0f, u.Poison > 0 ? 1.05f : 0.85f, 0f);
            float x = 0f;
            if (u.HiredFromSeat >= 0)
            {
                Prop(g, PrimitiveType.Cylinder, new Vector3(x, 0f, 0f), new Vector3(0.07f, 0.11f, 0.07f), new Vector3(0f, 0f, 90f), Palette.ParchmentMap, 0.3f);
                Prop(g, PrimitiveType.Cube, new Vector3(x, 0f, 0f), new Vector3(0.05f, 0.08f, 0.08f), Vector3.zero, owner.Faction.BannerColor ?? owner.Faction.PrimaryColor, 0.3f);
                x += 0.22f;
            }
            if (u.WeakPoint)
            {
                // the Weak Point status icon: a big red bullseye with crosshair ticks and a crack through it
                var red = new Color(0.86f, 0.13f, 0.13f);
                Prop(g, PrimitiveType.Cylinder, new Vector3(x, 0.04f, 0f), new Vector3(0.30f, 0.01f, 0.30f), new Vector3(90f, 0f, 0f), red, 0.6f);
                Prop(g, PrimitiveType.Cylinder, new Vector3(x, 0.04f, -0.012f), new Vector3(0.20f, 0.01f, 0.20f), new Vector3(90f, 0f, 0f), Color.white, 0.6f);
                Prop(g, PrimitiveType.Cylinder, new Vector3(x, 0.04f, -0.024f), new Vector3(0.09f, 0.01f, 0.09f), new Vector3(90f, 0f, 0f), red, 0.6f);
                for (int k = 0; k < 4; k++)
                {
                    float a = k * Mathf.PI / 2f;
                    Prop(g, PrimitiveType.Cube, new Vector3(x + Mathf.Cos(a) * 0.19f, 0.04f + Mathf.Sin(a) * 0.19f, -0.03f),
                         k % 2 == 0 ? new Vector3(0.10f, 0.025f, 0.01f) : new Vector3(0.025f, 0.10f, 0.01f), Vector3.zero, Palette.InkAccent, 0.4f);
                }
                Prop(g, PrimitiveType.Cube, new Vector3(x + 0.02f, 0.06f, -0.036f), new Vector3(0.015f, 0.16f, 0.005f), new Vector3(0f, 0f, -24f), Palette.InkAccent, 0.4f);   // the crack
                x += 0.36f;
            }
            if (u.CockatriceTargeted)
            {
                // Targeted by the Cockatrice: an amber eye with a slit pupil
                var amber = new Color(0.98f, 0.70f, 0.10f);
                Prop(g, PrimitiveType.Sphere, new Vector3(x, 0.04f, 0f), new Vector3(0.28f, 0.16f, 0.04f), Vector3.zero, amber, 0.7f);
                Prop(g, PrimitiveType.Cube, new Vector3(x, 0.04f, -0.025f), new Vector3(0.035f, 0.14f, 0.01f), Vector3.zero, Palette.InkAccent, 0.4f);
                x += 0.34f;
            }
            if (u.KnockoffBlade)
            {
                Prop(g, PrimitiveType.Cube, new Vector3(x, 0f, 0f), new Vector3(0.03f, 0.2f, 0.02f), new Vector3(0f, 0f, 25f), Palette.RuinStoneLight, 0.9f);
                x += 0.16f;
            }
            if (u.Bounty)
            {
                // a Bounty: a gold coin with an ink cross on it
                Prop(g, PrimitiveType.Cylinder, new Vector3(x, 0.04f, 0f), new Vector3(0.22f, 0.012f, 0.22f), new Vector3(90f, 0f, 0f), Palette.AuthorityGold, 0.8f);
                Prop(g, PrimitiveType.Cube, new Vector3(x, 0.04f, -0.016f), new Vector3(0.16f, 0.025f, 0.01f), new Vector3(0f, 0f, 45f), Palette.InkAccent, 0.3f);
                Prop(g, PrimitiveType.Cube, new Vector3(x, 0.04f, -0.016f), new Vector3(0.16f, 0.025f, 0.01f), new Vector3(0f, 0f, -45f), Palette.InkAccent, 0.3f);
            }
        }

        /// <summary>A Contracted basic unit (bought from the Shrewd Negotiators) wears a black top hat on its head; special units don't.</summary>
        /// <summary>The Contracted status color: the Black Market model's dirt base (its "Earth" material).</summary>
        public static Color ContractedColor => Color.Lerp(Palette.TableOak, Palette.CharredGround, 0.3f);

        private void BlackHat(Transform unit)
        {
            var rends = unit.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) return;
            var b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            float topLocal = unit.InverseTransformPoint(new Vector3(b.center.x, b.max.y, b.center.z)).y;
            var centre = unit.InverseTransformPoint(b.center);
            var hat = new GameObject("BlackHat").transform;
            hat.SetParent(unit, false);
            hat.localPosition = new Vector3(centre.x, topLocal - 0.02f, centre.z);
            // the Contracted color: the dirt brown of the Black Market's base
            var black = ContractedColor;
            Prop(hat, PrimitiveType.Cylinder, new Vector3(0f, 0.008f, 0f), new Vector3(0.26f, 0.008f, 0.26f), Vector3.zero, black, 0.35f);   // brim
            Prop(hat, PrimitiveType.Cylinder, new Vector3(0f, 0.09f, 0f), new Vector3(0.16f, 0.08f, 0.16f), Vector3.zero, black, 0.35f);     // crown
            Prop(hat, PrimitiveType.Cylinder, new Vector3(0f, 0.035f, 0f), new Vector3(0.165f, 0.018f, 0.165f), Vector3.zero, new Color(0.55f, 0.08f, 0.10f), 0.4f);   // band
        }

        private void CreateIcebergWall(IcebergWall w)
        {
            Vector3 a = w.A.ToWorldPosition(HexRadius), b = w.B.ToWorldPosition(HexRadius);
            var dir = b - a; dir.y = 0f;
            var root = new GameObject("IcebergWall").transform;
            root.SetParent(_piecesRoot, false);
            root.localPosition = (a + b) * 0.5f + new Vector3(0f, TileThickness, 0f);
            root.localRotation = Quaternion.LookRotation(dir.normalized);   // the model runs along local X, so it lies on the shared edge
            var model = new GameObject("Model").transform;
            model.SetParent(root, false);
            var owner = _engine.Players[w.OwnerPlayerIndex];
            float len = HexRadius * 0.95f;
            if (!CritterModels.SculptedModel(model, "Models/IcebergWall", owner.Faction.PrimaryColor, owner.Faction.SecondaryColor, len))
                Prop(root, PrimitiveType.Cube, new Vector3(0f, 0.25f, 0f), new Vector3(len, 0.5f, 0.2f), Vector3.zero, Palette.IceBlue, 0.85f);
            if (w.HP < 2)   // cracked: a dark seam down the middle
                Prop(root, PrimitiveType.Cube, new Vector3(0f, 0.3f, 0f), new Vector3(0.04f, 0.6f, 0.26f), new Vector3(0f, 0f, 12f), Palette.ShadowSlate);
            // hovering the wall shows its HP and what it does
            TagPiece(root.gameObject, PieceKind.Wall, w.A, new Vector3(0f, 0.25f, 0f), new Vector3(len, 0.5f, 0.3f));
            root.GetComponent<PieceRef>().Wall = w;
        }

        private GameObject CreateBuildingMiniature(Vector3 pos, BuildingInstance b, PlayerState owner)
        {
            var root = new GameObject($"Building_{b.Type}");
            root.transform.SetParent(_piecesRoot, false);
            root.transform.localPosition = pos;
            root.transform.localScale = Vector3.one * PK * 1.15f;
            var t = root.transform;
            Color a = owner.Faction.PrimaryColor, s = owner.Faction.SecondaryColor;
            Prop(t, PrimitiveType.Cylinder, new Vector3(0f, 0.02f, 0f), new Vector3(0.46f, 0.02f, 0.46f), Vector3.zero, a, 0.5f); // owner base

            // Sculpted building (Tools/Blender/buildings.py) standing on the owner base; primitives below are the fallback
            var model = new GameObject("Model").transform;
            model.SetParent(t, false);
            model.localPosition = new Vector3(0f, 0.04f, 0f);
            if (CritterModels.SculptedModel(model, "Models/" + b.Type, a, s, b.Type == BuildingType.TheCitadel ? 0.56f : 0.52f, null, b.Type == BuildingType.Fortress ? b.Tier : 0))
                return root;
            UnityEngine.Object.Destroy(model.gameObject);

            switch (b.Type)
            {
                case BuildingType.WarParty: // war tent with banner
                    Prop(t, PrimitiveType.Cube, new Vector3(0f, 0.14f, 0f), new Vector3(0.26f, 0.26f, 0.26f), new Vector3(45f, 0f, 0f), s);
                    Prop(t, PrimitiveType.Cube, new Vector3(0.14f, 0.30f, 0.05f), new Vector3(0.015f, 0.34f, 0.015f), Vector3.zero, Palette.WoodPlank);
                    Prop(t, PrimitiveType.Cube, new Vector3(0.20f, 0.40f, 0.05f), new Vector3(0.12f, 0.08f, 0.01f), Vector3.zero, a);
                    break;
                case BuildingType.Burrow: // earth mound with a dark hole
                    Prop(t, PrimitiveType.Sphere, new Vector3(0f, 0.08f, 0f), new Vector3(0.40f, 0.20f, 0.36f), Vector3.zero, Palette.TableOak);
                    Prop(t, PrimitiveType.Sphere, new Vector3(0f, 0.09f, -0.15f), new Vector3(0.16f, 0.12f, 0.06f), Vector3.zero, Palette.InkAccent);
                    break;
                case BuildingType.TheCitadel: // white tower with gold dome
                    Prop(t, PrimitiveType.Cylinder, new Vector3(0f, 0.22f, 0f), new Vector3(0.22f, 0.22f, 0.22f), Vector3.zero, Palette.HolyWhite);
                    Prop(t, PrimitiveType.Sphere, new Vector3(0f, 0.46f, 0f), new Vector3(0.24f, 0.18f, 0.24f), Vector3.zero, Palette.AuthorityGold, 0.8f);
                    Prop(t, PrimitiveType.Cube, new Vector3(0f, 0.60f, 0f), new Vector3(0.02f, 0.12f, 0.02f), Vector3.zero, Palette.AuthorityGold);
                    break;
                case BuildingType.Shrine: // little torii gate
                    Prop(t, PrimitiveType.Cube, new Vector3(-0.12f, 0.17f, 0f), new Vector3(0.035f, 0.32f, 0.035f), Vector3.zero, a);
                    Prop(t, PrimitiveType.Cube, new Vector3(0.12f, 0.17f, 0f), new Vector3(0.035f, 0.32f, 0.035f), Vector3.zero, a);
                    Prop(t, PrimitiveType.Cube, new Vector3(0f, 0.34f, 0f), new Vector3(0.36f, 0.035f, 0.05f), Vector3.zero, a);
                    Prop(t, PrimitiveType.Cube, new Vector3(0f, 0.28f, 0f), new Vector3(0.28f, 0.025f, 0.04f), Vector3.zero, Palette.InkAccent);
                    break;
                case BuildingType.Bunker: // stone pillbox (fallback when the sculpted model is missing)
                    Prop(t, PrimitiveType.Cylinder, new Vector3(0f, 0.08f, 0f), new Vector3(0.34f, 0.08f, 0.34f), Vector3.zero, Palette.RuinStoneLight);
                    Prop(t, PrimitiveType.Sphere, new Vector3(0f, 0.16f, 0f), new Vector3(0.32f, 0.14f, 0.32f), Vector3.zero, Palette.RuinStoneLight);
                    Prop(t, PrimitiveType.Cube, new Vector3(0f, 0.09f, -0.06f), new Vector3(0.10f, 0.06f, 0.02f), Vector3.zero, Palette.InkAccent);
                    break;
                case BuildingType.Wallow: // muddy pool with a reed
                    Prop(t, PrimitiveType.Cylinder, new Vector3(0f, 0.035f, 0f), new Vector3(0.38f, 0.02f, 0.30f), Vector3.zero, Palette.RiverTile, 0.85f);
                    Prop(t, PrimitiveType.Cylinder, new Vector3(0f, 0.03f, 0f), new Vector3(0.42f, 0.015f, 0.34f), Vector3.zero, Palette.TableOak);
                    Prop(t, PrimitiveType.Cube, new Vector3(0.16f, 0.14f, 0.06f), new Vector3(0.02f, 0.22f, 0.02f), new Vector3(0f, 0f, 8f), Palette.LilyPad);
                    break;
                case BuildingType.PricklyThicket: // bramble of thorny stalks
                    for (int i = 0; i < 5; i++)
                    {
                        float ang = i * 72f;
                        var dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward * 0.09f;
                        Prop(t, PrimitiveType.Capsule, new Vector3(dir.x, 0.13f, dir.z), new Vector3(0.035f, 0.12f, 0.035f), new Vector3(dir.z * 160f, ang, -dir.x * 160f), s);
                    }
                    Prop(t, PrimitiveType.Sphere, new Vector3(0f, 0.22f, 0f), Vector3.one * 0.08f, Vector3.zero, a);
                    break;
                default:
                    Prop(t, PrimitiveType.Cube, new Vector3(0f, 0.18f, 0f), new Vector3(0.25f, 0.25f, 0.25f), new Vector3(0f, 45f, 0f), a);
                    break;
            }
            return root;
        }

        /// <summary>Tokens are discs with a raised emblem so each kind reads at a glance.</summary>
        private GameObject CreateTokenMiniature(Vector3 pos, TokenInstance tk)
        {
            var root = new GameObject($"Token_{tk.Type}");
            root.transform.SetParent(_piecesRoot, false);
            root.transform.localPosition = pos;
            root.transform.localScale = Vector3.one * PK * 1.0f;
            var t = root.transform;
            var owner = _engine.Players[tk.OwnerPlayerIndex];
            Color own = owner.Faction.PrimaryColor;

            Color disc = tk.Type == TokenType.Coin ? Palette.AuthorityGold
                       : tk.Type == TokenType.Oil ? Palette.TarBlack
                       : tk.Type == TokenType.HolyRelic ? Palette.HolyWhite
                       : owner.Faction.SecondaryColor;
            Prop(t, PrimitiveType.Cylinder, Vector3.zero + new Vector3(0f, 0.02f, 0f), new Vector3(0.30f, 0.02f, 0.30f), Vector3.zero, disc, 0.65f);
            Prop(t, PrimitiveType.Cylinder, new Vector3(0f, 0.01f, 0f), new Vector3(0.33f, 0.012f, 0.33f), Vector3.zero, own, 0.5f); // owner ring

            // Sculpted topper (Tools/Blender/tokens.py) on the disc; the primitive emblems below are the fallback
            var model = new GameObject("Model").transform;
            model.SetParent(t, false);
            model.localPosition = new Vector3(0f, 0.035f, 0f);
            if (tk.Type == TokenType.Catapult) model.localRotation = Quaternion.Euler(0f, 60f, 0f);   // arm side-on to the camera
            float tokenSize = tk.Type == TokenType.Snowfall2 ? 0.31f : tk.Type == TokenType.Snowfall3 ? 0.36f : 0.27f;   // higher Snowfall levels stand taller
            if (tk.Type == TokenType.Snowfall3)
            {
                // Snowman: the tallest drift. Three snowballs, coal eyes and buttons, a carrot nose, twig arms and a scarf in the owner's color.
                UnityEngine.Object.Destroy(model.gameObject);
                Color snow = new Color(0.96f, 0.97f, 1f);
                Prop(t, PrimitiveType.Sphere, new Vector3(0f, 0.10f, 0f), Vector3.one * 0.17f, Vector3.zero, snow, 0.35f);
                Prop(t, PrimitiveType.Sphere, new Vector3(0f, 0.22f, 0f), Vector3.one * 0.125f, Vector3.zero, snow, 0.35f);
                Prop(t, PrimitiveType.Sphere, new Vector3(0f, 0.315f, 0f), Vector3.one * 0.09f, Vector3.zero, snow, 0.35f);
                Prop(t, PrimitiveType.Cylinder, new Vector3(0f, 0.27f, 0f), new Vector3(0.105f, 0.012f, 0.105f), Vector3.zero, own, 0.4f);          // scarf
                Prop(t, PrimitiveType.Cube, new Vector3(0.035f, 0.245f, -0.045f), new Vector3(0.025f, 0.05f, 0.012f), new Vector3(10f, 0f, -15f), own, 0.4f); // scarf tail
                Prop(t, PrimitiveType.Sphere, new Vector3(-0.018f, 0.33f, -0.04f), Vector3.one * 0.014f, Vector3.zero, Palette.InkAccent);          // eyes
                Prop(t, PrimitiveType.Sphere, new Vector3(0.018f, 0.33f, -0.04f), Vector3.one * 0.014f, Vector3.zero, Palette.InkAccent);
                Prop(t, PrimitiveType.Capsule, new Vector3(0f, 0.315f, -0.06f), new Vector3(0.016f, 0.03f, 0.016f), new Vector3(90f, 0f, 0f), Palette.CarrotOrange); // nose
                for (int i = 0; i < 3; i++)
                    Prop(t, PrimitiveType.Sphere, new Vector3(0f, 0.25f - i * 0.045f, -0.06f + i * 0.008f), Vector3.one * 0.016f, Vector3.zero, Palette.InkAccent); // buttons
                Prop(t, PrimitiveType.Cube, new Vector3(-0.1f, 0.24f, 0f), new Vector3(0.1f, 0.01f, 0.01f), new Vector3(0f, 0f, -25f), Palette.WoodPlank);   // arms
                Prop(t, PrimitiveType.Cube, new Vector3(0.1f, 0.24f, 0f), new Vector3(0.1f, 0.01f, 0.01f), new Vector3(0f, 0f, 25f), Palette.WoodPlank);
                return root;
            }
            if (CritterModels.SculptedModel(model, "Models/" + tk.Type, own, owner.Faction.SecondaryColor, tokenSize,
                    count: tk.Type == TokenType.Catapult ? tk.RemainingUses : 0))   // catapult: one stone per use left
                return root;
            UnityEngine.Object.Destroy(model.gameObject);

            switch (tk.Type)
            {
                case TokenType.SupplyLine: // forward chevron
                    Prop(t, PrimitiveType.Cube, new Vector3(-0.04f, 0.05f, 0f), new Vector3(0.14f, 0.03f, 0.035f), new Vector3(0f, 45f, 0f), own);
                    Prop(t, PrimitiveType.Cube, new Vector3(0.04f, 0.05f, 0f), new Vector3(0.14f, 0.03f, 0.035f), new Vector3(0f, -45f, 0f), own);
                    break;
                case TokenType.Gluttony: // carrot
                    Prop(t, PrimitiveType.Capsule, new Vector3(0f, 0.06f, 0f), new Vector3(0.05f, 0.08f, 0.05f), new Vector3(90f, 30f, 0f), Palette.CarrotOrange);
                    Prop(t, PrimitiveType.Cube, new Vector3(0.05f, 0.07f, 0.08f), new Vector3(0.02f, 0.02f, 0.06f), new Vector3(0f, 40f, 0f), Palette.LilyPad);
                    break;
                case TokenType.Catapult: // frame, arm and cup; pips show uses left
                    Prop(t, PrimitiveType.Cube, new Vector3(0f, 0.05f, 0f), new Vector3(0.16f, 0.04f, 0.10f), Vector3.zero, Palette.WoodPlank);
                    Prop(t, PrimitiveType.Cube, new Vector3(0f, 0.11f, 0.02f), new Vector3(0.025f, 0.025f, 0.18f), new Vector3(-30f, 0f, 0f), Palette.WoodPlank);
                    Prop(t, PrimitiveType.Sphere, new Vector3(0f, 0.16f, 0.09f), Vector3.one * 0.05f, Vector3.zero, Palette.InkAccent);
                    for (int i = 0; i < tk.RemainingUses; i++)
                        Prop(t, PrimitiveType.Sphere, new Vector3(-0.09f + i * 0.05f, 0.05f, -0.10f), Vector3.one * 0.035f, Vector3.zero, Palette.AuthorityGold);
                    break;
                case TokenType.HolyRelic: // gold cross
                    Prop(t, PrimitiveType.Cube, new Vector3(0f, 0.09f, 0f), new Vector3(0.03f, 0.13f, 0.03f), Vector3.zero, Palette.AuthorityGold, 0.85f);
                    Prop(t, PrimitiveType.Cube, new Vector3(0f, 0.11f, 0f), new Vector3(0.09f, 0.03f, 0.03f), Vector3.zero, Palette.AuthorityGold, 0.85f);
                    break;
                case TokenType.Coin: // gold coin with a square hole
                    Prop(t, PrimitiveType.Cube, new Vector3(0f, 0.035f, 0f), new Vector3(0.07f, 0.01f, 0.07f), new Vector3(0f, 45f, 0f), Palette.InkAccent);
                    break;
                case TokenType.ThornSeed: // a spiky seed with a green sprout
                    Prop(t, PrimitiveType.Sphere, new Vector3(0f, 0.06f, 0f), new Vector3(0.10f, 0.07f, 0.08f), new Vector3(0f, 30f, 0f), Palette.WoodPlank, 0.4f);
                    for (int i = 0; i < 6; i++)
                        Prop(t, PrimitiveType.Cube, new Vector3(Mathf.Cos(i * 1.047f) * 0.05f, 0.06f, Mathf.Sin(i * 1.047f) * 0.04f), new Vector3(0.012f, 0.012f, 0.04f), new Vector3(0f, -i * 60f, 0f), Palette.InkAccent);
                    Prop(t, PrimitiveType.Capsule, new Vector3(0f, 0.12f, 0f), new Vector3(0.015f, 0.035f, 0.015f), Vector3.zero, own);
                    Prop(t, PrimitiveType.Sphere, new Vector3(0.02f, 0.155f, 0f), new Vector3(0.04f, 0.012f, 0.025f), new Vector3(0f, 0f, 20f), Palette.LilyPad);
                    break;
                case TokenType.Oil: // glossy bubbles
                    Prop(t, PrimitiveType.Sphere, new Vector3(-0.04f, 0.04f, 0.02f), new Vector3(0.09f, 0.05f, 0.09f), Vector3.zero, Palette.TarBlack, 0.95f);
                    Prop(t, PrimitiveType.Sphere, new Vector3(0.05f, 0.04f, -0.03f), new Vector3(0.06f, 0.04f, 0.06f), Vector3.zero, Palette.TarBlack, 0.95f);
                    break;
            }
            return root;
        }

        private GameObject CreateCritterMiniature(Vector3 pos, UnitInstance u, PlayerState owner, int idxOnTile, float scale)
        {
            var root = new GameObject($"Unit_{u.Definition.Name}");
            root.transform.SetParent(_piecesRoot, false);
            root.transform.localPosition = pos;
            root.transform.localScale = Vector3.one * scale * (u.Definition.IsSpecialUnit ? 1.35f : 1f);

            var anim = root.AddComponent<IdleCritterAnimator>();
            anim.BaseY = pos.y;
            anim.PhaseOffset = idxOnTile * 1.3f + pos.x;
            anim.BobAmplitude = 0.012f * scale;  // gentle breathing bob (~2% of height)
            anim.BobFrequency = 3.8f;            // ~0.6 Hz

            CritterModels.Build(root.transform, u, owner);
            var motion = root.AddComponent<PieceMotion>();   // walks, fights and works (Tabletop3DBoardRenderer.Anim.cs)
            motion.UnitId = u.InstanceId;
            motion.Home = pos;
            motion.BaseScale = root.transform.localScale;
            return root;
        }

        readonly Dictionary<string, Material> _boardMats = new Dictionary<string, Material>();
        /// <summary>A lit material with one of the board textures (Resources/Board, made by Tools/UiKit/board_textures.py),
        /// tinted; the fire also glows through its own texture. Falls back to the flat colour if the texture is missing.</summary>
        private Material BoardTex(string tex, Color tint, float smooth, Color fallback, Color? glow = null)
        {
            string key = tex + ColorUtility.ToHtmlStringRGBA(tint) + smooth + (glow.HasValue ? "g" : "");
            if (_boardMats.TryGetValue(key, out var m) && m != null) return m;
            var t = Resources.Load<Texture2D>("Board/" + tex);
            if (t == null) return GetMaterial(fallback, smooth);
            t.wrapMode = TextureWrapMode.Repeat; t.anisoLevel = 4;
            m = new Material(_baseUrpMat) { name = "Board_" + tex };
            m.color = tint;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            m.mainTexture = t;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
            if (glow.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", t);
                m.SetColor("_EmissionColor", glow.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            _boardMats[key] = m;
            return m;
        }

        private Material TileSideMaterial => BoardTex("tile_side", Color.white, 0.08f, Palette.TableOak);

        private Material GetTerrainMaterial(TileTerrainType terrain)
        {
            switch (terrain)
            {
                case TileTerrainType.Forest: return BoardTex("tile_jungle", Color.white, 0.18f, Palette.ForestTile);
                case TileTerrainType.Ruin:   return BoardTex("tile_ruin", new Color(0.98f, 0.95f, 0.88f), 0.22f, Palette.RuinTile);
                case TileTerrainType.Stream: return BoardTex("tile_stream", Color.white, 0.86f, Palette.RiverTile);
                default:                     return BoardTex("tile_jungle", Color.white, 0.18f, Palette.ForestTile);
            }
        }

        private Material GetOverlayMaterial(FactionOverlayTileType overlay)
        {
            switch (overlay)
            {
                case FactionOverlayTileType.Miasma_Hidden:        return BoardTex("tile_jungle", new Color(0.86f, 0.84f, 0.92f), 0.2f, Palette.MiasmaHidden);
                case FactionOverlayTileType.Miasma_Revealed:      return BoardTex("tile_miasma", Color.white, 0.55f, Palette.MiasmaTile);
                case FactionOverlayTileType.Fire:                 return BoardTex("tile_fire", Color.white, 0.25f, Palette.FireGround, new Color(0.75f, 0.42f, 0.18f));
                case FactionOverlayTileType.FallenLeaf_Unflipped: return BoardTex("tile_leaves", Color.white, 0.25f, Palette.FallenLeafTile);
                case FactionOverlayTileType.FallenLeaf_Trap:      return BoardTex("tile_leaves", new Color(1f, 0.55f, 0.50f), 0.3f, Palette.TrapLeafRed);
                case FactionOverlayTileType.FallenLeaf_Prank:     return BoardTex("tile_leaves", new Color(1f, 0.93f, 0.55f), 0.4f, Palette.AuthorityGold);
                case FactionOverlayTileType.CapybaraStream:       return BoardTex("tile_stream", new Color(0.92f, 1f, 0.96f), 0.88f, Palette.RiverTile);
                case FactionOverlayTileType.Glacier:              return BoardTex("tile_glacier", Color.white, 0.75f, Palette.GlacierTile);
                case FactionOverlayTileType.SupplyLine:           return BoardTex("tile_path", Color.white, 0.2f, Palette.WoodPlank);
                default:                                          return GetMaterial(Palette.ParchmentMap);
            }
        }

        static MaterialPropertyBlock _tileBlock;
        /// <summary>Puts a top material on a tile (the sides keep the earth), with the texture shifted by the tile's own
        /// amount so neighbouring tiles never show the same patch.</summary>
        private void SetTileLook(GameObject hexGo, HexCoord coord, Material topMat)
        {
            var mr = hexGo.GetComponent<MeshRenderer>();
            if (mr == null) return;
            mr.sharedMaterials = new[] { topMat, TileSideMaterial };
            if (_tileBlock == null) _tileBlock = new MaterialPropertyBlock();
            uint h = (uint)(coord.q * 73856093) ^ (uint)(coord.r * 19349663);
            float ox = (h % 997) / 997f, oy = ((h / 997) % 991) / 991f;
            _tileBlock.Clear();
            _tileBlock.SetVector("_BaseMap_ST", new Vector4(1f, 1f, ox, oy));
            mr.SetPropertyBlock(_tileBlock);
        }

        /// <summary>A flat hexagonal frame (top, outer and inner sides) between radii rIn and rOut, from y0 to y1.</summary>
        private static Mesh CreateHexFrameMesh(float rOut, float rIn, float y0, float y1)
        {
            var verts = new List<Vector3>(); var tris = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                tris.AddRange(new[] { i, i + 1, i + 2, i + 1, i + 3, i + 2 });
            }
            for (int k = 0; k < 6; k++)
            {
                float a0 = Mathf.Deg2Rad * (60f * k - 30f), a1 = Mathf.Deg2Rad * (60f * (k + 1) - 30f);
                var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)); var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 up = Vector3.up * y1, dn = Vector3.up * y0;
                Quad(d0 * rIn + up, d1 * rIn + up, d0 * rOut + up, d1 * rOut + up);   // top
                Quad(d0 * rOut + up, d1 * rOut + up, d0 * rOut + dn, d1 * rOut + dn); // outer side
                Quad(d0 * rIn + dn, d1 * rIn + dn, d0 * rIn + up, d1 * rIn + up);     // inner side
            }
            var mesh = new Mesh { name = "HexFrame" };
            mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals();
            if (mesh.normals[0].y < 0f)
            {
                for (int t = 0; t < tris.Count; t += 3) { int x = tris[t + 1]; tris[t + 1] = tris[t + 2]; tris[t + 2] = x; }
                mesh.SetTriangles(tris, 0); mesh.RecalculateNormals();
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A tile: a flat top with planar UVs, a narrow bevel round its rim (so light catches the edge), and its
        /// six sides as a second submesh with their own UVs (the earth of the side texture).</summary>
        private static Mesh CreateHexTileMesh(float radius, float height, float bevelIn, float bevelDrop)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var top = new List<int>(); var side = new List<int>();
            Vector2 Planar(Vector3 p) => new Vector2(p.x / (2f * radius) + 0.5f, p.z / (2f * radius) + 0.5f);
            Vector3 Corner(int i, float r, float y) { float a = Mathf.Deg2Rad * (60f * i - 30f); return new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a)); }
            float rIn = radius - bevelIn, yTop = height, yEdge = height - bevelDrop;
            // top fan
            v.Add(new Vector3(0f, yTop, 0f)); uv.Add(Planar(v[0]));
            for (int i = 0; i < 6; i++) { var p = Corner(i, rIn, yTop); v.Add(p); uv.Add(Planar(p)); }
            for (int i = 0; i < 6; i++) { int n = (i + 1) % 6; top.Add(0); top.Add(1 + n); top.Add(1 + i); }
            // bevel: its own vertices, so the edge reads as a crisp chamfer
            for (int i = 0; i < 6; i++)
            {
                int n = (i + 1) % 6, b = v.Count;
                var a0 = Corner(i, rIn, yTop); var a1 = Corner(n, rIn, yTop); var b0 = Corner(i, radius, yEdge); var b1 = Corner(n, radius, yEdge);
                v.Add(a0); v.Add(a1); v.Add(b0); v.Add(b1);
                uv.Add(Planar(a0)); uv.Add(Planar(a1)); uv.Add(Planar(b0)); uv.Add(Planar(b1));
                top.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
            }
            // sides
            float sideLen = radius;
            for (int i = 0; i < 6; i++)
            {
                int n = (i + 1) % 6, b = v.Count;
                var t0 = Corner(i, radius, yEdge); var t1 = Corner(n, radius, yEdge); var d0 = Corner(i, radius, 0f); var d1 = Corner(n, radius, 0f);
                v.Add(t0); v.Add(t1); v.Add(d0); v.Add(d1);
                float vt = 1f, vb = 1f - yEdge / (sideLen * 0.5f);
                uv.Add(new Vector2(i, vt)); uv.Add(new Vector2(i + 1, vt)); uv.Add(new Vector2(i, vb)); uv.Add(new Vector2(i + 1, vb));
                side.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
            }
            var mesh = new Mesh { name = "HexTile" };
            mesh.SetVertices(v); mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2; mesh.SetTriangles(top, 0); mesh.SetTriangles(side, 1);
            mesh.RecalculateNormals();
            // the winding faces outward/up: flip both submeshes if the top came out facing down
            if (mesh.normals[0].y < 0f)
            {
                for (int sm = 0; sm < 2; sm++)
                {
                    var t = sm == 0 ? top : side;
                    for (int k = 0; k < t.Count; k += 3) { int x = t[k + 1]; t[k + 1] = t[k + 2]; t[k + 2] = x; }
                    mesh.SetTriangles(t, sm);
                }
                mesh.RecalculateNormals();
            }
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateHexPrismMesh(float radius, float height)
        {
            var mesh = new Mesh { name = "PointyHexPrism" };
            var verts = new List<Vector3>();
            var tris = new List<int>();

            verts.Add(new Vector3(0f, height, 0f));
            verts.Add(new Vector3(0f, 0f, 0f));

            for (int i = 0; i < 6; i++)
            {
                float angleRad = Mathf.Deg2Rad * (60f * i - 30f);
                float x = radius * Mathf.Cos(angleRad);
                float z = radius * Mathf.Sin(angleRad);
                verts.Add(new Vector3(x, height, z));
            }
            for (int i = 0; i < 6; i++)
            {
                float angleRad = Mathf.Deg2Rad * (60f * i - 30f);
                float x = radius * Mathf.Cos(angleRad);
                float z = radius * Mathf.Sin(angleRad);
                verts.Add(new Vector3(x, 0f, z));
            }

            for (int i = 0; i < 6; i++)
            {
                int next = (i + 1) % 6;
                tris.Add(0);
                tris.Add(2 + next);
                tris.Add(2 + i);

                tris.Add(1);
                tris.Add(8 + i);
                tris.Add(8 + next);

                int t1 = 2 + i;
                int t2 = 2 + next;
                int b1 = 8 + i;
                int b2 = 8 + next;

                tris.Add(t1);
                tris.Add(t2);
                tris.Add(b1);

                tris.Add(t2);
                tris.Add(b2);
                tris.Add(b1);
            }

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>Turns a shiny gem slowly and bobs it, so it catches the eye.</summary>
    public class GemSpin : MonoBehaviour
    {
        Vector3 _home; float _t;
        void Start() { _home = transform.localPosition; _t = transform.position.x * 3f; }
        void Update()
        {
            _t += Time.deltaTime;
            transform.localRotation = Quaternion.Euler(0f, _t * 60f, 0f);
            transform.localPosition = _home + Vector3.up * Mathf.Sin(_t * 2f) * 0.03f;
        }
    }
}
