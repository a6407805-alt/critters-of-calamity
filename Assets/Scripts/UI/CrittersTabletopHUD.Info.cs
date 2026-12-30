using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Multiplayer;
using CrittersOfCalamity.Visuals;

namespace CrittersOfCalamity.UI
{
    /// <summary>
    /// Information screens: the rulebook (split into its Parts and one entry per faction), tabs for the factions
    /// in this game, a hover tooltip for any piece, a click-for-details popup, the supply list, and the setup banner.
    /// Everything here works for every player, whoever owns the piece.
    /// </summary>
    public partial class CrittersTabletopHUD
    {
        private class RulebookSection
        {
            public string Title;
            public string Body;
        }

        private GameObject _infoModal;
        private Transform _infoTabsRoot;
        private Transform _infoListRoot;
        private Text _infoBodyText;
        private ScrollRect _infoBodyScroll;
        private bool _infoShowingRulebook = true;
        private int _infoSelectedSection;
        private int _infoSelectedPlayer;
        private List<RulebookSection> _rulebook;
        private Button _infoBasicsTab;
        private Text _infoTitle;

        private GameObject _tooltipRoot;
        private Text _tooltipText;
        private PieceRef _lastHovered;

        private GameObject _pieceModal;
        private Text _pieceModalText;
        private RectTransform _pieceHeadRoot, _pieceContent;
        private ScrollRect _pieceScroll;
        private RawImage _portraitImage;
        private Camera _portraitCam;
        private RenderTexture _portraitRT;
        private GameObject _portraitClone;
        private static readonly Vector3 PortraitStage = new Vector3(0f, -400f, 0f);   // far below the board, out of the main camera's view

        /// <summary>Copies the clicked piece far below the board and renders it into the details popup.</summary>
        private void ShowPiecePortrait(PieceRef piece)
        {
            ClearPiecePortrait();
            if (piece == null || _portraitImage == null) return;
            if (_portraitRT == null) { _portraitRT = new RenderTexture(512, 512, 24) { antiAliasing = 4 }; }
            if (_portraitCam == null)
            {
                var cgo = new GameObject("PortraitCamera");
                _portraitCam = cgo.AddComponent<Camera>();
                _portraitCam.clearFlags = CameraClearFlags.SolidColor;
                _portraitCam.backgroundColor = new Color(0.16f, 0.20f, 0.26f, 1f);
                _portraitCam.fieldOfView = 30f;
                _portraitCam.nearClipPlane = 0.01f;
                _portraitCam.farClipPlane = 60f;
                _portraitCam.targetTexture = _portraitRT;
                _portraitCam.depth = -10;
            }
            _portraitClone = Instantiate(piece.gameObject);
            foreach (var c in _portraitClone.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var pr in _portraitClone.GetComponentsInChildren<PieceRef>(true)) Destroy(pr);
            foreach (var mb in _portraitClone.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;   // no idle bobbing
            _portraitClone.transform.SetParent(null, true);
            _portraitClone.transform.position = PortraitStage;
            _portraitClone.transform.rotation = Quaternion.identity;
            var rends = _portraitClone.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) { ClearPiecePortrait(); return; }
            var bounds = rends[0].bounds;
            foreach (var rd in rends) bounds.Encapsulate(rd.bounds);
            float size = Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z, 0.05f);
            float dist = size / Mathf.Tan(_portraitCam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.25f;
            var dir = new Vector3(0f, 0.45f, -1f).normalized;   // from the front, a little above
            _portraitCam.transform.position = bounds.center + dir * dist;
            _portraitCam.transform.LookAt(bounds.center);
            _portraitCam.enabled = true;
            _portraitImage.texture = _portraitRT;
            _portraitImage.enabled = true;
        }

        private void ClearPiecePortrait()
        {
            if (_portraitClone != null) Destroy(_portraitClone);
            _portraitClone = null;
            if (_portraitCam != null) _portraitCam.enabled = false;
            if (_portraitImage != null) _portraitImage.enabled = false;
        }
        private bool _clickUsedByAction;

        private GameObject _setupBanner;
        private Text _setupBannerText, _setupBannerTitle, _setupBannerFoot;
        private Image _setupCrest; private Outline _setupCrestEdge; private RawImage _setupPortrait;
        private bool _setupHighlightsShown;

        // ------------------------------------------------------------------
        // BUILD
        // ------------------------------------------------------------------

        private void BuildInfoScreens(Transform canvasParent)
        {
            // Rulebook & Factions window
            var modal = CreatePanel(canvasParent, "InfoModal", new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.92f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.07f, 0.09f, 0.12f, 0.98f));
            _infoModal = modal.gameObject;

            _infoBasicsTab = CreateButton(modal, "TabBasics", "Basics", new Vector2(0.73f, 0.935f), new Vector2(0.86f, 0.99f),
                Palette.UIButtonWarm, () => { _infoShowingRulebook = true; RefreshInfoModal(); });
            CreateButton(modal, "BtnClose", "Close", new Vector2(0.87f, 0.935f), new Vector2(0.99f, 0.99f),
                Palette.UIPanelMid, () => _infoModal.SetActive(false));
            _infoTitle = CreateText(modal, "Title", "Rulebook", 20, TextAnchor.MiddleLeft, new Vector2(0.015f, 0.935f), new Vector2(0.30f, 0.99f),
                Vector2.zero, Vector2.zero, RuinTheme.Bronze);
            _infoTitle.font = RuinTheme.Heading;

            // Player tabs for the factions view
            var tabsGo = new GameObject("PlayerTabs");
            tabsGo.transform.SetParent(modal, false);
            var tabsRt = tabsGo.AddComponent<RectTransform>();
            tabsRt.anchorMin = new Vector2(0.01f, 0.935f);
            tabsRt.anchorMax = new Vector2(0.72f, 0.99f);
            tabsRt.offsetMin = Vector2.zero;
            tabsRt.offsetMax = Vector2.zero;
            var tabsLayout = tabsGo.AddComponent<HorizontalLayoutGroup>();
            tabsLayout.spacing = 6f;
            tabsLayout.childControlWidth = true;
            tabsLayout.childControlHeight = true;
            tabsLayout.childForceExpandWidth = true;
            tabsLayout.childForceExpandHeight = true;
            _infoTabsRoot = tabsGo.transform;

            _infoListRoot = BuildScrollList(modal, new Vector2(0.01f, 0.01f), new Vector2(0.24f, 0.925f));

            // Body: scrollable text
            var viewGo = new GameObject("BodyView");
            viewGo.transform.SetParent(modal, false);
            var viewRt = viewGo.AddComponent<RectTransform>();
            viewRt.anchorMin = new Vector2(0.25f, 0.01f);
            viewRt.anchorMax = new Vector2(0.99f, 0.925f);
            viewRt.offsetMin = Vector2.zero;
            viewRt.offsetMax = Vector2.zero;
            var bodyBack = viewGo.AddComponent<Image>();
            // rules read on a parchment page with a bronze edge, in dark ink
            bodyBack.sprite = RuinTheme.KitSprite("kit_plate", 26f) ?? RuinTheme.PanelSprite; bodyBack.type = Image.Type.Sliced; bodyBack.pixelsPerUnitMultiplier = 1.3f;
            bodyBack.color = bodyBack.sprite == RuinTheme.PanelSprite ? RuinTheme.Plate : Color.white;
            viewGo.AddComponent<RectMask2D>();
            _infoBodyScroll = viewGo.AddComponent<ScrollRect>();
            _infoBodyScroll.horizontal = false;
            _infoBodyScroll.scrollSensitivity = 30f;
            _infoBodyScroll.movementType = ScrollRect.MovementType.Clamped;
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(viewGo.transform, false);
            var bodyRt = bodyGo.AddComponent<RectTransform>();
            bodyRt.anchorMin = new Vector2(0f, 1f);
            bodyRt.anchorMax = new Vector2(1f, 1f);
            bodyRt.pivot = new Vector2(0.5f, 1f);
            bodyRt.offsetMin = new Vector2(16f, 0f);
            bodyRt.offsetMax = new Vector2(-16f, 0f);
            _infoBodyText = bodyGo.AddComponent<Text>();
            _infoBodyText.font = _uiFont;
            SetFontSize(_infoBodyText, 16);
            _infoBodyText.resizeTextForBestFit = false;   // long text scrolls instead of shrinking
            _infoBodyText.lineSpacing = 1.15f;
            _infoBodyText.color = RuinTheme.Ink;
            _infoBodyText.supportRichText = true;
            _infoBodyText.alignment = TextAnchor.UpperLeft;
            _infoBodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _infoBodyText.verticalOverflow = VerticalWrapMode.Overflow;
            bodyGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _infoBodyScroll.content = bodyRt;
            _infoBodyScroll.viewport = viewRt;
            AttachScrollbar(_infoBodyScroll, viewRt, lightBackground: true);
            _infoModal.SetActive(false);

            // Hover tooltip (bottom-left corner of the board, out of the way)
            var tip = CreatePanel(canvasParent, "PieceTooltip", new Vector2(0.215f, 0.27f), new Vector2(0.60f, 0.37f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.05f, 0.06f, 0.08f, 0.88f));
            _tooltipRoot = tip.gameObject;
            _tooltipText = CreateText(tip, "Text", "", 14, TextAnchor.UpperLeft, Vector2.zero, Vector2.one,
                new Vector2(10f, 6f), new Vector2(-10f, -6f), Color.white);
            _tooltipText.raycastTarget = false;
            tip.GetComponent<Image>().raycastTarget = false;
            _tooltipRoot.SetActive(false);

            // Click-for-details popup: the piece's picture, name and stat chips on the left; on the right a scrolling
            // column with its meters drawn (if it has any) and then everything about it in full
            var pm = CreatePanel(canvasParent, "PieceDetails", new Vector2(0.12f, 0.06f), new Vector2(0.88f, 0.94f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, RuinTheme.Panel);
            _pieceModal = pm.gameObject;
            // A picture of the clicked piece, rendered by a small camera into a texture (see ShowPiecePortrait)
            var frame = KitImage(pm, "PortraitFrame", "kit_card", 34f, new Vector2(0.02f, 0.52f), new Vector2(0.29f, 0.97f), Color.white, 1.4f);
            var pimg = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage));
            pimg.transform.SetParent(frame.transform, false);
            var prt = pimg.GetComponent<RectTransform>();
            prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = new Vector2(16f, 16f); prt.offsetMax = new Vector2(-16f, -16f);
            _portraitImage = pimg.GetComponent<RawImage>();
            _portraitImage.raycastTarget = false;
            _pieceHeadRoot = KitRect(pm, "Head", new Vector2(0.02f, 0.10f), new Vector2(0.29f, 0.505f));
            // the right column
            var view = KitImage(pm, "BodyView", "kit_slab", 28f, new Vector2(0.305f, 0.10f), new Vector2(0.98f, 0.97f), Color.white, 1.4f);
            view.raycastTarget = true;
            view.gameObject.AddComponent<RectMask2D>();
            _pieceScroll = view.gameObject.AddComponent<ScrollRect>();
            _pieceScroll.horizontal = false; _pieceScroll.scrollSensitivity = 30f; _pieceScroll.movementType = ScrollRect.MovementType.Clamped;
            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(view.transform, false);
            var crt = content.GetComponent<RectTransform>(); crt.anchorMin = new Vector2(0f, 1f); crt.anchorMax = new Vector2(1f, 1f); crt.pivot = new Vector2(0.5f, 1f);
            crt.offsetMin = new Vector2(14f, 0f); crt.offsetMax = new Vector2(-22f, 0f);
            var cvl = content.GetComponent<VerticalLayoutGroup>(); cvl.padding = new RectOffset(0, 0, 14, 14); cvl.spacing = 10f;
            cvl.childControlWidth = true; cvl.childControlHeight = true; cvl.childForceExpandWidth = true; cvl.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _pieceScroll.content = crt; _pieceScroll.viewport = view.rectTransform;
            _pieceContent = crt;
            AttachScrollbar(_pieceScroll, view.rectTransform, lightBackground: false);
            _pieceModalText = CreateText(content.transform, "Text", "", 16, TextAnchor.UpperLeft, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, RuinTheme.Cream);
            _pieceModalText.resizeTextForBestFit = false;   // long text scrolls instead of shrinking
            _pieceModalText.lineSpacing = 1.12f;
            _pieceModalText.horizontalOverflow = HorizontalWrapMode.Wrap; _pieceModalText.verticalOverflow = VerticalWrapMode.Overflow;
            CreateButton(pm, "BtnClose", "Close", new Vector2(0.40f, 0.02f), new Vector2(0.60f, 0.08f),
                Palette.FromHex("#5A4632"), () => { _pieceModal.SetActive(false); ClearPiecePortrait(); });
            _pieceModal.SetActive(false);

            // Setup banner (top of the board, so the board stays clickable)
            // in the HUD's look: a dark forest panel with a bronze frame and an inner gold line, the faction's crest on
            // the left, a Fraunces headline, cream instructions, a row of placement pips and the setup order in muted text
            var banner = CreatePanel(canvasParent, "SetupBanner", new Vector2(0.21f, 0.775f), new Vector2(0.79f, 0.92f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, RuinTheme.Panel);
            var sb_bol = banner.gameObject.AddComponent<Outline>(); sb_bol.effectColor = RuinTheme.Bronze; sb_bol.effectDistance = new Vector2(3f, -3f);
            var sb_inner = CreatePanel(banner, "GoldLine", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-12f, -12f), new Color(0f, 0f, 0f, 0f));
            var sb_innerImg = sb_inner.GetComponent<Image>(); sb_innerImg.sprite = null; sb_innerImg.color = new Color(0f, 0f, 0f, 0f); sb_innerImg.raycastTarget = false;
            var sb_iol = sb_inner.gameObject.AddComponent<Outline>(); sb_iol.effectColor = new Color(0.788f, 0.659f, 0.361f, 0.7f); sb_iol.effectDistance = new Vector2(1f, -1f);
            _setupBanner = banner.gameObject;
            // the crest
            var sb_crest = new GameObject("Crest", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
            sb_crest.transform.SetParent(banner, false);
            var sb_crt = sb_crest.GetComponent<RectTransform>();
            sb_crt.anchorMin = new Vector2(0f, 0f); sb_crt.anchorMax = new Vector2(0f, 1f); sb_crt.pivot = new Vector2(0f, 0.5f);
            sb_crt.offsetMin = new Vector2(14f, 12f); sb_crt.offsetMax = new Vector2(14f, -12f);
            var sb_cfit = sb_crest.GetComponent<AspectRatioFitter>(); sb_cfit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth; sb_cfit.aspectRatio = 1f;
            _setupCrest = sb_crest.GetComponent<Image>(); _setupCrest.raycastTarget = false;
            _setupCrestEdge = sb_crest.AddComponent<Outline>(); _setupCrestEdge.effectDistance = new Vector2(2f, -2f);
            var sb_pic = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage));
            sb_pic.transform.SetParent(sb_crest.transform, false);
            var sb_prt = sb_pic.GetComponent<RectTransform>(); sb_prt.anchorMin = Vector2.zero; sb_prt.anchorMax = Vector2.one; sb_prt.offsetMin = Vector2.zero; sb_prt.offsetMax = Vector2.zero;
            _setupPortrait = sb_pic.GetComponent<RawImage>(); _setupPortrait.raycastTarget = false;
            // the words, right of the sb_crest
            _setupBannerTitle = CreateText(banner, "Title", "", 22, TextAnchor.UpperLeft, new Vector2(0f, 0.66f), new Vector2(1f, 1f),
                new Vector2(120f, 0f), new Vector2(-16f, -10f), RuinTheme.Cream);
            _setupBannerTitle.font = RuinTheme.Display;
            _setupBannerText = CreateText(banner, "Text", "", 15, TextAnchor.MiddleLeft, new Vector2(0f, 0.20f), new Vector2(1f, 0.68f),
                new Vector2(120f, 0f), new Vector2(-16f, 0f), RuinTheme.Cream);
            _setupBannerText.resizeTextMinSize = 11;
            _setupBannerFoot = CreateText(banner, "Foot", "", 13, TextAnchor.LowerLeft, new Vector2(0f, 0f), new Vector2(1f, 0.22f),
                new Vector2(120f, 8f), new Vector2(-16f, 0f), RuinTheme.Muted);
            _setupBannerFoot.resizeTextMinSize = 10;
            _setupBanner.SetActive(false);
        }

        /// <summary>Escape closes the window on top: a card or confirm box, the Factions window, a piece's details, then a popup.</summary>
        /// <summary>Escape: closes the topmost window. Returns false when there was nothing to close.</summary>
        private bool CloseTopWindow()
        {
            if (_settingsRoot != null && _settingsRoot.activeSelf) { _settingsRoot.SetActive(false); return true; }
            if (_goalIntro != null) { Destroy(_goalIntro); _goalIntro = null; return true; }
            if (_specialWindow != null && _specialKey == null) { CloseSpecialWindow(); ClearTileState(); return true; }
            if (_specialWindow != null && (_specialKey == "sheet_gizzard" || _specialKey == "sheet_queen")) { CloseSpecialWindow(); RefreshChoicePopup(); return true; }
            if (_cardModal != null) { Destroy(_cardModal); _cardModal = null; return true; }
            if (_confirmPopup != null && _confirmPopup.activeSelf) { _confirmPopup.SetActive(false); _confirmYes = null; return true; }
            if (ToolkitOn && _toolkit.Codex != null && _toolkit.Codex.IsOpen) { _toolkit.Codex.Close(); return true; }   // Escape shuts the faction book
            if (_infoModal != null && _infoModal.activeSelf) { _infoModal.SetActive(false); return true; }
            if (_pieceModal != null && _pieceModal.activeSelf) { _pieceModal.SetActive(false); ClearPiecePortrait(); return true; }
            if (_announcePopup != null && _announcePopup.activeSelf) { _announcements.Clear(); NextAnnouncement(); return true; }   // Escape dismisses every queued event card at once
            if (ToolkitOn && _toolkit.Crafting != null && _toolkit.Crafting.IsOpen) { _toolkit.Crafting.Close(); return true; }
            if (ToolkitOn && _toolkit.BoardView != null && _toolkit.BoardView.IsOpen) { _toolkit.BoardView.Close(); return true; }
            if (_tileAction != TileAction.None) { CancelTileAction(); RefreshTurnGuide(); return true; }   // a Move or ability waiting for a tile
            return false;
        }

        /// <summary>Escape with nothing else open: the settings window (a full-screen battle or pick screen keeps Escape to itself).</summary>
        private void ToggleSettingsFromEscape()
        {
            if (ToolkitOn && ((_toolkit.Lanes != null && _toolkit.Lanes.IsOpen) || (_toolkit.RelicPick != null && _toolkit.RelicPick.IsOpen))) return;
            OpenSettings();
        }

        private void ToggleInfoModal()
        {
            if (ToolkitOn && _toolkit.Codex != null) { _toolkit.Codex.Toggle(); return; }   // the faction book replaces this window
            bool show = !_infoModal.activeSelf;
            Debug.Log($"[HUD] Rulebook & Factions window {(show ? "opened" : "closed")}.");
            _infoModal.SetActive(show);
            if (show && _engine != null && _engine.Players.Count > 0 && _engine.Players.Any(pl => pl.Faction != null))
            {
                // In a game, open straight to your own faction's page
                _infoShowingRulebook = false;
                int seat = Mathf.Clamp(_mpManager.ViewingSeat, 0, _engine.Players.Count - 1);
                _infoSelectedPlayer = _engine.Players[seat].Faction != null ? seat : _engine.Players.FindIndex(pl => pl.Faction != null);
            }
            if (show)
            {
                _infoModal.transform.SetAsLastSibling();
                try { RefreshInfoModal(); }
                catch (System.Exception e) { Debug.LogException(e); }
            }
        }

        // ------------------------------------------------------------------
        // RULEBOOK & FACTIONS WINDOW
        // ------------------------------------------------------------------

        /// <summary>
        /// In a game this window is "Factions": a tab for each faction being played (description, objective, a full turn,
        /// its own words) plus a short Basics tab. From the main menu it is the Rulebook: the basics, then every faction.
        /// </summary>
        private void RefreshInfoModal()
        {
            if (_infoModal == null || !_infoModal.activeSelf) return;
            foreach (Transform c in _infoListRoot) Destroy(c.gameObject);
            foreach (Transform c in _infoTabsRoot) Destroy(c.gameObject);
            bool inGame = _engine != null && _engine.Players.Count > 0 && _engine.Players.Any(pl => pl.Faction != null);
            if (!inGame) _infoShowingRulebook = true;
            _infoBasicsTab.gameObject.SetActive(inGame);
            _infoTitle.gameObject.SetActive(!inGame);
            _infoTitle.text = "Rulebook";
            var listView = (RectTransform)_infoListRoot.parent;
            var bodyView = (RectTransform)_infoBodyScroll.transform;
            bool showList = _infoShowingRulebook;
            listView.gameObject.SetActive(showList);
            bodyView.anchorMin = new Vector2(showList ? 0.25f : 0.01f, 0.01f);

            if (_infoShowingRulebook)
            {
                var sections = LoadRulebook();
                if (inGame) sections = sections.Where(sx => !sx.Title.StartsWith("Faction: ")).ToList();   // factions have their own tabs in a game
                _infoSelectedSection = Mathf.Clamp(_infoSelectedSection, 0, Mathf.Max(0, sections.Count - 1));
                bool headerShown = false;
                for (int i = 0; i < sections.Count; i++)
                {
                    int idx = i;
                    bool faction = sections[i].Title.StartsWith("Faction: ");
                    if (faction && !headerShown)
                    {
                        headerShown = true;
                        var h = CreateText(_infoListRoot, "FactionsHeader", "Factions", 15, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(8f, 0f), Vector2.zero, RuinTheme.Bronze);
                        h.font = RuinTheme.Heading;
                        h.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
                    }
                    string label = faction ? sections[i].Title.Substring(9) : sections[i].Title;
                    var btn = CreateLayoutButton(_infoListRoot, $"Sec_{i}", label,
                        i == _infoSelectedSection ? RuinTheme.DeepForest : Palette.UIPanelMid,
                        () => { _infoSelectedSection = idx; RefreshInfoModal(); _infoBodyScroll.verticalNormalizedPosition = 1f; });
                    btn.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;
                    SetFontSize(btn.GetComponentInChildren<Text>(), 14);
                }
                _infoBodyText.text = sections.Count > 0 ? FormatRulebookSection(sections[_infoSelectedSection]) : "";
                if (!inGame) return;
            }

            // Factions in this game: one tab per player, then Basics
            _infoSelectedPlayer = Mathf.Clamp(_infoSelectedPlayer, 0, _engine.Players.Count - 1);
            for (int i = 0; i < _engine.Players.Count; i++)
            {
                int idx = i;
                var pl = _engine.Players[i];
                string label = pl.Faction != null ? $"{pl.Faction.Name}\n<size=12>{pl.DisplayName}</size>" : pl.DisplayName;
                bool selected = !_infoShowingRulebook && i == _infoSelectedPlayer;
                Color col = selected ? RuinTheme.DeepForest : Palette.UIPanelMid;
                var tab = CreateLayoutButton(_infoTabsRoot, $"PTab_{i}", label, col, () => { _infoSelectedPlayer = idx; _infoShowingRulebook = false; RefreshInfoModal(); _infoBodyScroll.verticalNormalizedPosition = 1f; });
                SetFontSize(tab.GetComponentInChildren<Text>(), 13);
                tab.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleCenter;
            }
            _infoBasicsTab.GetComponent<Image>().color = _infoShowingRulebook ? new Color(0.75f, 1.1f, 0.75f, 1f) : Color.white;
            if (_infoShowingRulebook) return;
            var p = _engine.Players[_infoSelectedPlayer];
            _infoBodyText.text = p.Faction == null ? $"{p.DisplayName} hasn't picked a faction yet." : FactionOverview(p);
        }

        private string FactionOverview(PlayerState p) => FactionPage(p.Faction, p);

        /// <summary>
        /// One faction's page: description, objective, how its abilities fit together, a full turn phase by phase, its own
        /// words, its units, and how other players score against it. With a player: their current Authority and supply too.
        /// </summary>
        private string FactionPage(FactionDef f, PlayerState p)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"<size=26><b>{f.Name}</b></size>" + (p != null ? $"   played by <b>{p.DisplayName}</b>, {p.Authority} of 30 Authority" : "") +
                          $"   <size=14>difficulty {f.DifficultyRatingOutOf10} of 10</size>");
            sb.AppendLine();
            sb.Append(FactionGuides.Describe(f, includeTitle: false));
            sb.AppendLine();
            sb.AppendLine("<b><color=#8A6A2E>Units</color></b>  <size=13>(Attack / Defense / HP)</size>");
            foreach (var u in f.Units)
                sb.AppendLine($" • <b>{u.Name}</b> {u.BaseAttack}/{u.BaseDefense}/{u.BaseMaxHP}{(u.IsSpecialUnit ? ", special" : "")}" +
                              (!string.IsNullOrEmpty(u.AbilitiesText) && u.AbilitiesText.Length < 220 ? $"<size=14>: {u.AbilitiesText}</size>" : ""));
            sb.AppendLine();
            sb.AppendLine("<b><color=#8A6A2E>How other players score against them</color></b>");
            foreach (var w in f.EnemyAuthorityScoring) sb.AppendLine($" • {w}");
            if (p != null)
            {
                sb.AppendLine();
                sb.AppendLine("<b><color=#8A6A2E>Their supply right now</color></b>");
                sb.AppendLine(SupplySummary(p));
            }
            return sb.ToString().Replace("#C9A85C", "#8A6A2E").Replace("#C8B89A", "#5E4E3A").Replace("<size=13>", "<size=15>");   // darker inks on parchment
        }

        /// <summary>
        /// Puts a small gap after every line that wraps into a paragraph, so long rules text doesn't read as one block.
        /// Short lines (list items, stats) stay together.
        /// </summary>
        private static string AddBreathingRoom(string text)
        {
            var lines = text.Replace("\r", "").Split('\n');
            var sb = new StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Replace("\t", "    ");
                sb.Append(line);
                if (i == lines.Length - 1) break;
                sb.Append('\n');
                bool nextHasText = lines[i + 1].Trim().Length > 0 && !lines[i + 1].StartsWith("<size=6>");
                if (nextHasText && Regex.Replace(line, "<[^>]+>", "").Trim().Length > 70)
                    sb.Append("<size=6> </size>\n");
            }
            return sb.ToString();
        }

        /// <summary>Splits the bundled rulebook into its Parts, with one entry per faction (Part 15).</summary>
        /// <summary>The Basics pages, then one page per faction.</summary>
        private List<RulebookSection> LoadRulebook()
        {
            if (_rulebook != null) return _rulebook;
            _rulebook = new List<RulebookSection>();
            foreach (var sec in CoreRules.Sections)
                _rulebook.Add(new RulebookSection { Title = sec.Title, Body = sec.Body });
            foreach (var f in RulebookDatabase.GetAllFactions())
                _rulebook.Add(new RulebookSection { Title = "Faction: " + f.Name, Body = FactionPage(f, null) });
            return _rulebook;
        }

        private static int FactionNumber(string title)
        {
            var m = Regex.Match(title, @"Faction (\d+)");
            return m.Success ? int.Parse(m.Groups[1].Value) : 99;
        }

        private static string FormatRulebookSection(RulebookSection s)
        {
            if (s.Title.StartsWith("Faction: ")) return s.Body;   // a faction page carries its own title
            return $"<size=26><b>{s.Title}</b></size>\n\n" + s.Body.Replace("#C9A85C", "#8A6A2E");
        }

        // ------------------------------------------------------------------
        // HOVER TOOLTIP AND CLICK-FOR-DETAILS
        // ------------------------------------------------------------------

        /// <summary>A battle waiting on this player (a Brass Shield, Copper Figurine, Quick Feet... prompt) always has its popup up.
        /// The prompt could get lost if it fired while the dice were tumbling, was closed with Escape, or arrived while this
        /// computer was busy; this puts it back until it is answered.</summary>
        private void KeepBattleDecisionVisible()
        {
            if (_engine == null || _battleDecisionModal == null || InTutorial || _diceRolling) return;
            var d = _engine.PendingBattle != null ? _engine.PendingBattle.CurrentDecision : null;
            if (d == null || _battleDecisionModal.activeSelf) return;
            if (_mpManager.OneSeat && d.PlayerIndex != _mpManager.MySeat) return;
            ShowBattleDecisionModal(d);
        }

        void Update()
        {
            ApplyToolkitTakeover();
            TickBots();   // a game against bots: the computer players take their actions
#if UNITY_EDITOR
            PollTitleArtRequest();
#endif
#if UNITY_EDITOR || DEBUG
            DebugHotkeys();
#endif
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !CloseTopWindow()) ToggleSettingsFromEscape();
            KeepBattleDecisionVisible();
            if (_boardRenderer == null || _tooltipRoot == null) return;
            var hovered = _boardRenderer.HoveredPiece;
            bool inGame = _engine != null && _engine.Players.Count > 0;
            var tableObj = _boardRenderer.HoveredTableObject;
            if (inGame && hovered == null && tableObj != null && !_engine.IsPreGame)
            {
                _tooltipText.text = TableObjectTooltip(tableObj);
                _lastHovered = null;
                FitTooltip();
                if (!_tooltipRoot.activeSelf) { _tooltipRoot.SetActive(true); _tooltipRoot.transform.SetAsLastSibling(); }
                RefreshMeterHover(null);
                return;
            }
            if (!inGame || hovered == null)
            {
                if (_tooltipRoot.activeSelf) _tooltipRoot.SetActive(false);
                _lastHovered = null;
                RefreshMeterHover(null);
                return;
            }
            if (hovered != _lastHovered || Time.frameCount % 15 == 0)
            {
                _tooltipText.text = DescribePiece(hovered, full: false);
                _lastHovered = hovered;
                FitTooltip();
            }
            if (!_tooltipRoot.activeSelf)
            {
                _tooltipRoot.SetActive(true);
                _tooltipRoot.transform.SetAsLastSibling();
            }
            RefreshMeterHover(hovered.Kind == PieceKind.Unit ? hovered.Unit : null);
        }

        /// <summary>The hover box grows upward from its bottom edge to fit its text, so long equipment lists aren't cut off.</summary>
        private void FitTooltip()
        {
            var rt = (RectTransform)_tooltipRoot.transform;
            rt.anchorMin = new Vector2(0.215f, 0.27f);
            rt.anchorMax = new Vector2(0.60f, 0.27f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, Mathf.Max(60f, _tooltipText.preferredHeight + 14f));
        }

        private void HandlePieceClicked(PieceRef piece)
        {
            bool usedByAction = _clickUsedByAction;
            _clickUsedByAction = false;
            if (usedByAction || piece == null || _engine == null || _engine.Players.Count == 0) return;
            _pieceModalText.text = DescribePiece(piece, full: true);
            FillPieceDetails(piece);
            _pieceModal.SetActive(true);
            ShowPiecePortrait(piece);
            _pieceModal.transform.SetAsLastSibling();
        }

        private string OwnerLabel(int ownerIndex)
        {
            if (ownerIndex < 0 || ownerIndex >= _engine.Players.Count) return "";
            var o = _engine.Players[ownerIndex];
            return o.Faction != null ? $"{o.DisplayName}, {o.Faction.Name}" : o.DisplayName;
        }

        private string DescribePiece(PieceRef piece, bool full)
        {
            var sb = new StringBuilder();
            switch (piece.Kind)
            {
                case PieceKind.Unit:
                {
                    var u = piece.Unit;
                    if (u == null) break;
                    var def = u.Definition;
                    int atk = _engine.DisplayAttack(u), dfn = _engine.DisplayDefense(u);
                    sb.AppendLine($"<b>{def.Name}</b> ({OwnerLabel(u.OwnerPlayerIndex)})");
                    sb.AppendLine($"Attack <b>{atk}</b>   Defense <b>{dfn}</b>   HP <b>{u.CurrentHP}/{u.MaxHP}</b>" +
                                  (atk != def.BaseAttack || dfn != def.BaseDefense || u.MaxHP != def.BaseMaxHP ? $"   <size=14>(base {def.BaseAttack}/{def.BaseDefense}/{def.BaseMaxHP})</size>" : ""));
                    if (_engine.AllAtOnce)   // energy: how many times it can still move this round
                        sb.AppendLine($"Energy <b>{_engine.EnergyLeft(u)}/{CrittersGameEngine.EnergyOf(def)}</b>" +
                                      (full ? $" <size=14>({CrittersGameEngine.RoleOf(def)}: it can be moved {CrittersGameEngine.EnergyOf(def)} time{(CrittersGameEngine.EnergyOf(def) == 1 ? "" : "s")} a round. Running into enemy units spends it.)</size>" : ""));
                    var tags = new List<string>();
                    if (u.Definition.Id == "riverkeeper" && u.OwnerPlayerIndex >= 0 && _engine.Players[u.OwnerPlayerIndex].RiverkeeperGear.Count > 0)
                        tags.Add("<color=#68B5D6><b>Gear:</b></color> " + string.Join(", ", _engine.Players[u.OwnerPlayerIndex].RiverkeeperGear.Select(CrittersGameEngine.RiverkeeperGearName)));
                    if (u.IsGuest) tags.Add("<color=#68B5D6><b>Guest</b></color> (+1 Defense)" + (full ? " (the Capybaras score Customary Greeting while it is one; it doesn't stop the Capybaras from looting this tile or building a Wallow here)" : ""));
                    var heldShiny = _engine.Shinies.Count > 0 ? _engine.ShinyOf(u) : null;
                    if (heldShiny != null) tags.Add($"<color=#E9C46A><b>holds a shiny: {CrittersGameEngine.GemName(heldShiny.Gem)}</b></color> ({CrittersGameEngine.GemBonus(heldShiny.Gem)})" +
                                                    (full ? ". The Cockatrice hunts it: if it beats this unit's side in battle it snatches the gem. Pass it on (once per turn, free) to make another unit the target (no Authority)." : ""));
                    if (u.HiredFromSeat >= 0) tags.Add($"<color=#D9B26A><b>Hired mercenary: contract {u.HireTurnsLeft} of {_engine.Players[u.OwnerPlayerIndex].DisplayName}'s turn{(u.HireTurnsLeft == 1 ? "" : "s")} left</b></color> (from {_engine.Players[u.HiredFromSeat].DisplayName})" +
                        (full ? $". The contract counts down at the end of each of the hirer's turns; when it reaches 0 the mercenary goes home to the Shrewd Negotiators (Fine Print) and they score Debt Collected. Extended Contract adds 2 more turns. While hired it fights for its hirer and takes damage after their own units." : ""));
                    if (u.WeakPoint) tags.Add("<color=#D93A3A><b>Status: Weak Point</b></color> (red bullseye)" + (full ? ": takes 1 extra HP in its next battle, 2 if the Negotiators' own Snatchlings are fighting it" : ""));
                    if (def.Id == "cockatrice" && u.OwnerPlayerIndex >= 0 && _engine.Players[u.OwnerPlayerIndex].Gizzard.Count > 0)
                    {
                        var gz = _engine.Players[u.OwnerPlayerIndex].Gizzard.Select(x => (GemType)x).ToList();
                        string bonus(GemType g) => g == GemType.Ruby ? "+1 Attack" : g == GemType.Lapis ? "+1 Defense" : g == GemType.Emerald ? "+1 HP" : "+1 move";
                        tags.Add($"<color=#E9C46A><b>Gizzard:</b></color> {string.Join(", ", gz.Select(g => CrittersGameEngine.GemName(g) + " (" + bonus(g) + ")"))}");
                    }
                    if (u.CockatriceTargeted) tags.Add("<color=#F5B21A><b>Status: Targeted</b></color> (amber eye)" + (full ? ": handed a shiny, so until the end of the Cockatrice's turn Oh Shiny! goes 1 tile further when it charges closer to this unit" : ""));
                    if (u.KnockoffBlade) tags.Add("<b>Knockoff Blade</b>" + (full ? " (when it attacks, it rolls a 4-sided die after the battle dice: +0 to +3 Attack; a 0 breaks the blade)" : ""));
                    if (u.Contracted) tags.Add((u.OwnerPlayerIndex == (_engine.NegotiatorPlayer?.PlayerIndex ?? -2) ? "<color=#A8835E><b>Contracted to the Negotiators</b></color>" : "<color=#A8835E><b>Contracted: no time limit</b></color> (it stays until the Negotiators win it back)") + " (black top hat)" +
                        (full ? ". Bought from the Mole's stall: it gets +1 Attack and +1 Defense and keeps its own abilities, but uses one only when its owner meets every requirement (a stolen Archer can Volley with a friendly unit next to it; a stolen Emperor Penguin can't fish without its own Frozen Harbor). The contract never runs out by itself. It ends only if this unit's side deals HP damage to the Negotiators' units in a battle: then it runs back to the Mole or the Shrew" + (u.BountyCopy ? " (a copy of a Bounty unit can be kept by paying 1 Gold or 2 resources)" : "") + "." : ""));
                    if (u.Bounty) tags.Add("<color=#E9C46A><b>Bounty</b></color>" + (full ? ": when it dies, the Shrewd Negotiators gain 1 Authority, whoever removed it gains 1 Gold, and it joins the Negotiators' stall" : ""));
                    if (u.Veteran) tags.Add("<color=#F2B83B><b>Veteran</b></color> (+1 Attack, +1 Defense, +1 HP)" + (full ? ": a Chicken Consul unit that used its ability twice or fought 2 battles" : ""));
                    if (u.StimTurns > 0) tags.Add(u.StimTurns >= 2 ? "<color=#9CD43A><b>Stimulant</b></color> (+1 movement this turn)" : "<color=#9CD43A><b>Crashing</b></color> (Stimulant: can't move or attack this turn)");
                    if (u.Poison > 0) tags.Add($"<color=#9CD43A><b>{u.Poison} poison counter{(u.Poison == 1 ? "" : "s")}</b></color>" + (full ? " (every 3 deal 1 HP at the start of its owner's Draw phase; a unit removed by poison is worth 2 Authority to the Toadstool Apothecaries)" : ""));
                    if (u.IsDeceiver) tags.Add("<color=#C0392B><b>Deceiver</b></color>" + (full ? " (it broke the Capybaras' hospitality: it can never be a guest again, and the Riverkeeper can drown it with Retribution)" : ""));
                    if (u.TrapLeafTurnsRemaining > 0 || u.CannotMoveThisTurn) tags.Add("can't move this turn");
                    if (u.EquippedItems.Count > 0) tags.Add("equipped: " + string.Join(", ", u.EquippedItems.Select(e => e.Name)));
                    if (tags.Count > 0) sb.AppendLine(string.Join(" · ", tags));
                    // units with meters show them drawn (over the hover box, and at the top of the full details); others keep the text line
                    bool drawnMeters = UnitMeters(u).Count > 0;
                    string meters = drawnMeters ? null : UnitMeterSummary(u);
                    if (!string.IsNullOrEmpty(meters)) sb.AppendLine(meters);
                    if (full && !drawnMeters)
                    {
                        string board = UnitMeterBoard(u);
                        if (!string.IsNullOrEmpty(board)) sb.AppendLine("\n" + board);
                    }

                    if (full)
                    {
                        sb.AppendLine();
                        sb.AppendLine("<size=15><color=#A8B0BC>In a battle, each side adds up its fighting units' points: the attacker adds Attack to their die roll, the defender adds Defense. " +
                                      "The winner deals damage equal to its Attack minus the loser's Defense (at least 1, at most 1 per winning unit). HP is how much damage a unit can take before it is removed.</color></size>");
                        sb.AppendLine($"<b>Type:</b> {(def.IsSpecialUnit ? "Special unit" : "Basic unit")}   <b>Tile:</b> {piece.Coord}");
                        if (!string.IsNullOrEmpty(def.SummoningCondition)) sb.AppendLine($"<b>How it enters play:</b> {def.SummoningCondition}");
                        string current = CurrentAbilitiesText(u);
                        if (!string.IsNullOrEmpty(current)) sb.AppendLine($"\n<b>Abilities right now:</b>\n{current}");
                        // each ability in full, as the engine runs it right now: when, what it costs and does, and whether it can be used now
                        var live = _engine.AbilitiesOfUnit(u);
                        if (live.Count > 0)
                        {
                            sb.AppendLine("\n<b>How its abilities work</b>");
                            foreach (var a in live)
                                sb.AppendLine($" • <b>{a.Name}</b> <size=14><color=#A8B0BC>({PhaseWord(a.Phase)}{(a.Phase2.HasValue ? " or " + PhaseWord(a.Phase2.Value) : "")})</color></size>: {a.Summary}" +
                                              (a.Available ? " <color=#9CD43A>Ready now.</color>" : string.IsNullOrEmpty(a.Blocked) ? "" : $" <color=#E0A060>Not now: {a.Blocked}</color>"));
                        }
                        string guideLines = GuideLinesFor(owner0: u.OwnerPlayerIndex, def.Name);
                        if (!string.IsNullOrEmpty(guideLines)) sb.AppendLine("\n<b>From the faction guide</b>\n" + guideLines);
                        sb.AppendLine($"\n<b>Removing it:</b> " + (def.IsSpecialUnit
                            ? "special units are worth Authority to the player who removes them (see below), and many come back only through their summoning condition."
                            : "a basic unit goes back to its owner's supply and can be recruited again."));
                        foreach (var e in u.EquippedItems) sb.AppendLine($"\n<b>{e.Name}:</b> {e.EffectText}");
                        var owner = _engine.Players[u.OwnerPlayerIndex];
                        if (def.IsSpecialUnit && owner.Faction != null)
                        {
                            var enemy = owner.Faction.EnemyAuthorityScoring.FirstOrDefault(w => w.Contains(def.Name));
                            if (enemy != null) sb.AppendLine($"\n<b>If removed by an enemy:</b> {enemy}");
                        }
                    }
                    break;
                }
                case PieceKind.Building:
                {
                    var b = piece.Building;
                    if (b == null) break;
                    var owner = _engine.Players[b.OwnerPlayerIndex];
                    sb.AppendLine($"<b>{SplitWords(b.Type.ToString())}</b>" + (b.Type == BuildingType.Fortress ? $" <b>tier {b.Tier}</b>" : "") + $" (building, {OwnerLabel(b.OwnerPlayerIndex)})");
                    if (b.Type == BuildingType.Fortress)
                        sb.AppendLine(b.Tier >= 3 ? "Trains any Chicken Consul unit. Worth 3 Authority to whoever removes it."
                                    : b.Tier == 2 ? "Trains Legionaries, Centurions, Archers and Cavalry. Worth 2 Authority to whoever removes it."
                                    : "Trains Legionaries and Centurions. Worth 1 Authority to whoever removes it.");
                    sb.AppendLine(ProtectionText(piece.Coord, b.OwnerPlayerIndex, SplitWords(b.Type.ToString()), "building", full));
                    if (full && owner.Faction != null)
                    {
                        sb.AppendLine($"\n{BuildingDetails(b.Type, owner)}");
                        string gl = GuideLinesFor(b.OwnerPlayerIndex, SplitWords(b.Type.ToString()));
                        if (!string.IsNullOrEmpty(gl)) sb.AppendLine("\n<b>From the faction guide</b>\n" + gl);
                        if (!string.IsNullOrEmpty(owner.Faction.BuildingRules) && BuildingDetails(b.Type, owner) != owner.Faction.BuildingRules)
                            sb.AppendLine($"\n<b>{owner.Faction.Name}'s building rules</b>\n{owner.Faction.BuildingRules}");
                        sb.AppendLine($"\nTile: {piece.Coord}, {_engine.Board[piece.Coord].EffectiveTerrain}");
                    }
                    break;
                }
                case PieceKind.Token:
                {
                    var t = piece.Token;
                    if (t == null) break;
                    sb.AppendLine($"<b>{TokenNames.Of(t.Type)}{(t.Type == TokenType.Snowfall3 ? "" : " Token")}</b> ({OwnerLabel(t.OwnerPlayerIndex)})");
                    if (t.Type == TokenType.Catapult) sb.AppendLine($"Uses left: {t.RemainingUses}");
                    if (t.Type == TokenType.Coin) sb.AppendLine("Coin Tokens can never be removed or destroyed. Tanukis pick them up and carry up to 2 Coins at a time (a tile still holds at most 2 tokens) to a Shrine for 3 Authority each.");
                    sb.AppendLine(TokenRulesText(t.Type));
                    if (t.Type != TokenType.Coin && t.OwnerPlayerIndex >= 0)
                        sb.AppendLine(ProtectionText(piece.Coord, t.OwnerPlayerIndex, TokenNames.Of(t.Type) + (t.Type == TokenType.Snowfall3 ? "" : " Token"), "token", full));
                    break;
                }
                case PieceKind.Wall:
                {
                    var w = piece.Wall;
                    if (w == null) break;
                    sb.AppendLine($"<b>Iceberg Wall</b> ({OwnerLabel(w.OwnerPlayerIndex)})");
                    sb.AppendLine($"HP <b>{w.HP}/2</b>{(w.HP < 2 ? " (cracked)" : "")}   between {w.A} and {w.B}");
                    sb.AppendLine("Nothing moves across it, and no move or slide can pass it.");
                    if (full)
                        sb.AppendLine("\n• Attack it with a Battle action (no dice): each of your units on a tile next to it deals it 1 HP. Breaking it gives 1 Authority, and your units stay where they are.\n" +
                                      "• A unit pushed or bumped into it takes 1 HP instead of moving, and an Avalanche push through it breaks it.");
                    break;
                }
                case PieceKind.FactionTile:
                {
                    var tile = _engine.Board[piece.Coord];
                    var decreeBy = _engine.Players.FirstOrDefault(pl => pl.RoyalDecreeArmed && pl.RoyalDecreeTile.Equals(piece.Coord));
                    if (decreeBy != null)
                    {
                        sb.AppendLine($"<b>Royal Decree</b> (marked by {OwnerLabel(decreeBy.PlayerIndex)}'s Serpentine Sovereign)");
                        sb.AppendLine("At the start of the Goat Cabal's next Draw phase, every unit, token, building and faction tile still on this tile is removed. " +
                                      "Move your pieces off before then. If the Serpentine Sovereign is no longer bound by then, the Decree lapses and nothing happens.");
                        if (tile.Overlay == FactionOverlayTileType.None) { if (full) sb.AppendLine($"\nTile: {piece.Coord}, {tile.EffectiveTerrain}"); break; }
                        sb.AppendLine();
                    }
                    sb.AppendLine($"<b>{OverlayName(tile)}</b> (faction tile, {OwnerLabel(tile.OverlayOwnerPlayerIndex)})");
                    if (tile.Overlay == FactionOverlayTileType.FallenLeaf_Unflipped)
                    {
                        bool mine = ControlsSeat(tile.OverlayOwnerPlayerIndex) && _mpManager.OneSeat || (!_mpManager.OneSeat && _engine.CurrentTurnPlayerIndex == tile.OverlayOwnerPlayerIndex);
                        sb.AppendLine(mine ? (tile.LeafIsTrap
                                               ? "Facedown. Only you know: it's a <b><color=#E0483A>TRAP LEAF</color></b> (red stake). An enemy who ends a move here is stuck for the rest of that turn and their next turn."
                                               : "Facedown. Only you know: it's a <b><color=#F5C838>PRANK LEAF</color></b> (yellow coin). An enemy who ends a move here flips it and drops a Coin Token for you.")
                                           : "Facedown: a Prank Leaf or a Trap Leaf. It flips when an enemy group ends a move here.");
                    }
                    if (tile.Overlay == FactionOverlayTileType.FallenLeaf_Trap)
                        sb.AppendLine(full
                            ? "• <b><color=#E0483A>Trap Leaf</color></b>: when it flipped, every unit of the player who moved here was stuck: it can't move or be moved by effects for the rest of that turn and that player's next turn.\n" +
                              "• It stays as a Fallen Leaves tile: Tanukis move 1 extra tile when they end a move here, and anyone can loot it for 1 Wood.\n" +
                              "• Destroy it: when no Tanuki units are on it (isolated), battle on this tile. The attacker gains 1 Wood and 1 Authority, and the leaf goes back to the Tanukis' supply. While Tanukis stand on it, it can't be destroyed."
                            : "<b><color=#E0483A>Trap Leaf</color></b> (flipped): it stuck the units that moved here. When no Tanukis are on it, an enemy can battle here to destroy it for 1 Wood and 1 Authority.");
                    if (tile.Overlay == FactionOverlayTileType.FallenLeaf_Prank)
                        sb.AppendLine(full
                            ? "• <b><color=#F5C838>Prank Leaf</color></b>: when it flipped, it dropped a Coin Token here for the Tanukis to carry to a Shrine.\n" +
                              "• It stays as a Fallen Leaves tile: Tanukis move 1 extra tile when they end a move here, and anyone can loot it for 1 Wood.\n" +
                              "• Destroy it: when no Tanuki units are on it (isolated), battle on this tile. The attacker gains 1 Wood, and the leaf goes back to the Tanukis' supply. While Tanukis stand on it, it can't be destroyed."
                            : "<b><color=#F5C838>Prank Leaf</color></b> (flipped): it dropped a Coin Token. When no Tanukis are on it, an enemy can battle here to destroy it for 1 Wood.");
                    if (tile.Overlay == FactionOverlayTileType.Fire)
                        sb.AppendLine($"Burned <b>{tile.FireBurns} of 2</b> times{(tile.FireBurns >= 1 ? " (burns out after the next burn)" : "")}.");
                    bool miasma = tile.Overlay == FactionOverlayTileType.Miasma_Revealed || tile.Overlay == FactionOverlayTileType.Miasma_Hidden;
                    if (miasma && !full)
                        sb.AppendLine("Any unit removed on or next to it feeds the Necromouser's Cauldron. Skeletons rise here. Anyone can loot it.");
                    else if (miasma)
                        sb.AppendLine("• It replaces the tile it covers: this is no longer a forest, stream or ruin.\n" +
                                      "• Loot: anyone can loot it for 1 Wood, 1 Stone or 1 Gold at random.\n" +
                                      "• Cauldron: when units are removed on this tile or a tile next to it, 1 removed unit from each faction goes into the Necromouser's Cauldron as Dead.\n" +
                                      "• Arise: the Necromouser spends 1 Dead to summon a Skeleton here (once per turn).\n" +
                                      "• Plague and Spread the Bad News place more Miasma Tiles (9 in all).\n" +
                                      "• Remove it: battle on this tile when no Necromouser units are here. The attacker gains 1 Authority and the Necromouser adds 1 Dead to the Cauldron.");
                    foreach (var sh in _engine.ShinyTokensOn(tile.Coord))
                        sb.AppendLine("• <color=#E9C46A><b>Shiny Token</b></color>" + (full ? ": a hidden gem. Another faction's unit that ends a move here (with no Cockatrice) picks it up for 1 Authority; the Cockatrice eats it (2 Authority)." : ""));
                    foreach (var road in _engine.Roads.Where(r => r.Touches(tile.Coord)))
                        sb.AppendLine($"• Curly Tail's {(road.IsBridge ? "bridge" : "road")} to {road.Other(tile.Coord)}" +
                                      (full ? ": his units travel the roads, bridges and War Parties in one Move (up to 4 steps)." +
                                              (_engine.IsIsolatedRoad(road) ? " It is isolated: an enemy unit here can tear it up for any 1 resource (1 Authority)." : "") : ""));
                    if (tile.Overlay == FactionOverlayTileType.SupplyLine)
                        sb.AppendLine(full ? "• Linked War Parties (within 2 tiles of each other), roads and bridges let Curly Tail's units travel between them in one Move.\n" +
                                             "• It stays a forest tile for everything else (looting, building).\n" +
                                             "• Remove it: battle on this tile when no Curly Tail units are here, for 1 Authority."
                                           : "Linked War Parties let Curly Tail's units travel between them in one Move.");
                    if (tile.Overlay == FactionOverlayTileType.Glacier && !full)
                        sb.AppendLine("Other factions loot it only for 1 Stone. Only the Glacier Kingdom can use it.");
                    else if (tile.Overlay == FactionOverlayTileType.Fire && !full)
                    {
                        sb.AppendLine("Burns in the Squirrels' End phase. Moving onto it costs 1 HP.");
                        // whether it can still spread, in the same colors as the full description
                        sb.AppendLine(tile.FireSpread ? "<color=#E8A27A><b>Spread: used.</b></color> It won't spread again."
                                                      : "<color=#F2B83B><b>Spread: not used yet.</b></color> It spreads the next time it burns.");
                    }
                    else if (tile.Overlay == FactionOverlayTileType.Glacier)
                        sb.AppendLine("• Ice Fishing: a Penguin here loots 1 Stone or 1 Gold, picked at random.\n" +
                                      "• Other factions can loot it, but only for 1 Stone. They can't build or place faction tiles here, and can't remove it.\n" +
                                      "• Slip and Slide: any number of your Penguins slide any number of Glacier Tiles in a straight line for 1 Move action, stopping at enemy units and bumping them 1 tile on.\n" +
                                      "• Iceberg Walls stand on its edges; nothing moves across a wall.\n" +
                                      "• When a new Glacier Tile is placed, other factions' units and tokens on it are pushed to an adjacent tile, and the Penguins gain 1 Authority (Cold Shoulder).");
                    else if (tile.Overlay == FactionOverlayTileType.Fire)
                    {
                        sb.AppendLine("• Moving onto it: 1 of the units that enter takes 1 HP (Squirrels and the Pyromaniac are safe). The entering player may pay 1 Stone instead to put the fire out (no damage); the tile goes back to what it was before.\n" +
                                      "• In the Squirrels' End phase it burns, in this order: Squirrels on it go back to supply for 1 Charcoal each; 1 building or token on it burns (never a Bunker or a Coin); " +
                                      "other factions' units are driven to an adjacent tile and take 1 HP if they end on a Fire, forest or ruin tile; the first time it burns, the fire spreads to a random adjacent tile that can take one, dealing 1 HP there (each Fire Tile spreads only once); " +
                                      "the top card of the resource deck burns.\n" +
                                      "• It burns out and leaves the board after it has burned in 2 of the Squirrels' End phases" +
                                      (tile.FireBurns > 0 ? $" (it has burned {tile.FireBurns} time{(tile.FireBurns == 1 ? "" : "s")}).\n" : ".\n") +
                                      "• Only the Squirrels can loot it, for Charcoal.\n" +
                                      "• Put it out: another faction with a unit here discards 1 Stone in its Main phase (no Authority). The tile goes back to what it was.");
                        sb.AppendLine(tile.FireSpread ? "<color=#E8A27A><b>Spread: used.</b></color> This fire has already spread once and won't spread again."
                                                      : "<color=#F2B83B><b>Spread: not used yet.</b></color> It will spread to an adjacent tile the next time it burns (if one can take a fire).");
                    }
                    if (full) sb.AppendLine($"\nTile: {piece.Coord}, {tile.EffectiveTerrain}");
                    break;
                }
            }
            if (!full) sb.Append("<size=13><color=#8899AA>Click for full details</color></size>");
            return sb.ToString();
        }

        /// <summary>
        /// Why a building or token can or can't be attacked right now, and what removing it is worth, in full sentences.
        /// </summary>
        private string ProtectionText(HexCoord coord, int ownerSeat, string pieceName, string kind, bool full = true)
        {
            if (ownerSeat < 0 || ownerSeat >= _engine.Players.Count) return "";
            var owner = _engine.Players[ownerSeat];
            int guards = _engine.Board[coord].Units.Count(x => x.OwnerPlayerIndex == ownerSeat);
            // the hover box only shows the word; clicking for full details explains it
            if (!full) return guards > 0 ? "<b><color=#7CC0E0>PROTECTED</color></b>" : "<b><color=#E0A060>ISOLATED</color></b>";
            string reward = "1 Authority";
            var line = owner.Faction?.EnemyAuthorityScoring.FirstOrDefault(w => w.IndexOf(pieceName.Replace(" Token", ""), System.StringComparison.OrdinalIgnoreCase) >= 0);
            if (line != null)
            {
                var m = Regex.Match(line, @"(\d+) Authority");
                if (m.Success) reward = $"{m.Groups[1].Value} Authority";
            }
            if (guards > 0)
                return $"<b><color=#7CC0E0>PROTECTED</color></b>: {owner.DisplayName} has {guards} unit{(guards == 1 ? "" : "s")} on this tile. " +
                       $"A {kind} can't be attacked while its owner has units on its tile. If those units leave or are removed, the {kind} becomes " +
                       $"<b>isolated</b>, and then any enemy with units here can spend a Battle action to remove it (no dice roll) and score <b>{reward}</b>.";
            return $"<b><color=#E0A060>ISOLATED</color></b>: none of {owner.DisplayName}'s units are on this tile, so it is open to attack. " +
                   $"An enemy with units on this tile can spend a Battle action to remove it without rolling dice (one piece removed for each unit they have here), " +
                   $"scoring <b>{reward}</b>.";
        }

        /// <summary>Only the abilities this unit has at its current level, stage or Thorn count, each with its effect.</summary>
        private string CurrentAbilitiesText(UnitInstance u)
        {
            var def = u.Definition;
            var p = _engine.Players[u.OwnerPlayerIndex];
            var lines = new List<string>();
            switch (def.Id)
            {
                case "carnivorous_queen":
                {
                    int st = Mathf.Clamp(p.QueenStage, 1, CrittersGameEngine.QueenTopStage);
                    lines.Add($"Stage {st}, {CrittersGameEngine.QueenStageNames[st]}: it is the Queen's current form.");
                    lines.Add($"Ensnare: 1 Main action and {CrittersGameEngine.EnsnareCost} Voracity. Remove 1 basic enemy unit on her tile and leave an Ensnared there. +1 Feeding.");
                    lines.Add($"Verdant Voracity: once per turn, {CrittersGameEngine.VerdantCost} Voracity. Move her to a tile with one of your Larvae, free. That Larvae is removed.");
                    lines.Add("Law of Nature: once per turn, consume a Larvae on her tile to heal 1 HP and gain 1 Feeding and 2 Voracity.");
                    if (st < CrittersGameEngine.QueenTopStage) lines.Add($"Survival of the Fittest: Draw phase, at {CrittersGameEngine.QueenEvolveAt[st + 1]} Feeding. Evolve (+5% size), draft a Mutation, gain 5 Voracity and {CrittersGameEngine.EvolveAuthority} Authority.");
                    else lines.Add("Pinnacle: she cannot evolve any further.");
                    break;
                }
                case "platy_pope":
                {
                    int lv = p.PlatyPopeLevel;
                    lines.Add("Unyielding: cannot move or be moved.");
                    lines.Add("Crusade (2 turns after each level-up): Crusaders +1 Attack, +1 extra Authority on removing an enemy building, token or special unit, and +1 Faith on a battle win.");
                    if (lv >= 3) lines.Add("Crucifixion: once per turn, remove 1 Pilgrim to gain 1 Faith.");
                    if (lv >= 4) lines.Add("Conversion: spend 2 Faith to turn an enemy basic unit on a Crusader's tile into a Pilgrim.");
                    if (lv >= 5) lines.Add("Faith Authority: spend 5 Faith to gain 1 Authority.");
                    break;
                }
                case "curly_tail":
                {
                    if (p.CurlyTailThirstForGlory >= 3) lines.Add("Taunt: pull an enemy basic unit within 2 tiles 1 tile closer; if it lands on his tile, start a free battle.");
                    break;
                }
                case "blooming_briar":
                {
                    if (u.Thorns > 0)
                    {
                        lines.Add("Thistle Barrage: up to twice per Main phase, range 3 (4 from a Prickly Thicket). 1 Thorn and 1 resource per unit hit for 1 HP and spawns a Sapling. +1 Authority per 2 HP dealt. Or spend 1 Thorn to remove isolated enemy buildings and tokens within 3 tiles.");
                        lines.Add("Thorn Armor: spend 1 Thorn to block 1 HP of damage.");
                        lines.Add("Sun Eater: 2 Saplings and 2 resources for +2 Thorns.");
                    }
                    else
                    {
                        lines.Add("Frenzied Bloom: +3 Attack and 2 HP of damage bypass.");
                        lines.Add("Furious Lashing: 1 HP to an enemy unit within 2 tiles; +1 Authority if it is removed.");
                        lines.Add("Last Gasp: when removed, 1 HP to an enemy on its tile and a Thorned Sapling on an adjacent forest tile.");
                    }
                    lines.Add("Propagation: 1 Main action to place a Thorn Seed Token on a forest tile up to 3 tiles away.");
                    lines.Add("Wither (once per Main phase): remove this Briar, gain 1 Wood and plant 2 Thorn Seed Tokens on a forest tile up to 3 tiles away.");
                    break;
                }
                case "ensnared":
                {
                    if (u.EnsnaredFromSeat >= 0 && u.EnsnaredFromSeat < _engine.Players.Count)
                    {
                        var was = _engine.Players[u.EnsnaredFromSeat];
                        var wdef = was.Faction?.Units.FirstOrDefault(x => x.Id == u.EnsnaredFromUnitId);
                        lines.Add($"Caught prey: this was {was.DisplayName}'s {wdef?.Name ?? "unit"} until the Queen ensnared it.");
                        lines.Add($"Rescue: if {was.DisplayName} attacks it with a Battle action, it turns back into their {wdef?.Name ?? "unit"}.");
                    }
                    lines.Add("Hatching: at the start of the Queen player's next Draw phase, it turns into a Larvae.");
                    lines.Add("Helpless: it can't move, attack or use abilities. It can be attacked, moved by effects, and it defends in battles.");
                    break;
                }
                default:
                    return FormatAbilityList(def.AbilitiesText);
            }
            return string.Join("\n", lines.Select(BoldAbilityName));
        }

        private static string PhaseWord(TurnPhase ph)
        {
            switch (ph)
            {
                case TurnPhase.DrawPhase: return "Draw phase";
                case TurnPhase.ExcavationPhase: return "Excavation phase";
                case TurnPhase.MainPhase: return "Main phase";
                case TurnPhase.EndPhase: return "End phase";
            }
            return SplitWords(ph.ToString());
        }

        /// <summary>Every step of the owner's faction guide that names this piece (its own ability and rule entries), in full.</summary>
        private string GuideLinesFor(int owner0, string pieceName)
        {
            if (owner0 < 0 || owner0 >= _engine.Players.Count || _engine.Players[owner0].Faction == null) return null;
            var g = FactionGuides.For(_engine.Players[owner0].Faction.Id);
            if (g == null || string.IsNullOrEmpty(pieceName)) return null;
            string key = pieceName.ToLowerInvariant();
            string singular = key.EndsWith("s") ? key.Substring(0, key.Length - 1) : key;
            var all = new List<FactionGuides.Step>();
            foreach (var arr in new[] { g.Draw, g.Excavation, g.Main, g.End, g.Mechanics, g.OffTurn }) if (arr != null) all.AddRange(arr);
            var hits = all.Where(st => st != null && ((st.Name ?? "").ToLowerInvariant().Contains(singular) || (st.When ?? "").ToLowerInvariant().Contains(singular)))
                          .Select(st => $" • <b>{st.Name}:</b> {st.When}").Distinct().Take(8).ToList();
            return hits.Count == 0 ? null : string.Join("\n", hits);
        }

        /// <summary>" • <b>Name:</b> effect" for a line that starts with an ability name and a colon.</summary>
        private static string BoldAbilityName(string line)
        {
            line = line.Trim();
            int c = line.IndexOf(':'), par = line.IndexOf('(');
            if (par > 0 && par <= 40 && (c < 0 || par < c)) return $" • <b>{line.Substring(0, par).TrimEnd()}</b> {line.Substring(par)}";
            if (c > 0 && c <= 48 && !line.Substring(0, c).Contains(".")) return $" • <b>{line.Substring(0, c)}:</b>{line.Substring(c + 1)}";
            return " • " + line;
        }

        /// <summary>Splits a run-on abilities paragraph into one bulleted line per ability.</summary>
        private static string FormatAbilityList(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var parts = Regex.Split(text.Trim(), @"(?<=[.)!?])\s+(?=[A-Z][A-Za-z'\- ]{1,40}(?:\([^)]*\))?\s?:)|(?<=\)\.)\s+(?=[A-Z])");
            return string.Join("\n", parts.Where(x => !string.IsNullOrWhiteSpace(x)).Select(BoldAbilityName));
        }

        /// <summary>Short meter readout for special units that have meters (shown on hover).</summary>
        private string UnitMeterSummary(UnitInstance u)
        {
            var p = _engine.Players[u.OwnerPlayerIndex];
            switch (u.Definition.Id)
            {
                case "curly_tail":
                    return $"<color=#F2B83B>Thirst for Glory Lv {p.CurlyTailThirstForGlory} · Hunger Lv {p.CurlyTailHunger} · Momentum Lv {p.CurlyTailMomentum}</color>";
                case "platy_pope":
                    return $"<color=#F2B83B>Platy-Pope Lv {p.PlatyPopeLevel} · Faith {p.PlatypusFaith}/5" + (p.CrusadeTurnsRemaining > 0 ? $" · Crusade: {p.CrusadeTurnsRemaining} turns left" : "") + "</color>";
                case "blooming_briar":
                    return $"<color=#F2B83B>Thorns {u.Thorns}/6" + (u.Thorns == 0 ? " · FRENZIED BLOOM" : "") + "</color>";
                case "necromouser":
                    return $"<color=#F2B83B>Cauldron: {p.NecromouserCauldronDeadCount} Dead</color>";
                case "carnivorous_queen":
                {
                    int st = Mathf.Clamp(p.QueenStage, 1, CrittersGameEngine.QueenTopStage);
                    string next = st < CrittersGameEngine.QueenTopStage ? $" (evolves at {CrittersGameEngine.QueenEvolveAt[st + 1]})" : " (fully evolved)";
                    return $"<color=#F2B83B>Voracity {p.QueenVoracity}/15 · Feeding {p.QueenFeeding}{next} · Stage {st}</color>";
                }
                case "ensnared":
                {
                    if (u.EnsnaredFromSeat < 0 || u.EnsnaredFromSeat >= _engine.Players.Count) return null;
                    var was = _engine.Players[u.EnsnaredFromSeat];
                    var wdef = was.Faction?.Units.FirstOrDefault(x => x.Id == u.EnsnaredFromUnitId);
                    return $"<color=#F2B83B>Was {was.DisplayName}'s {wdef?.Name ?? "unit"}</color>";
                }
                case "faust": return "<color=#D2462F>Binding: lose 1 Gold in your End phase · Unbound: lose 1 Authority</color>";
                case "the_midian": return "<color=#D2462F>Binding: purge 1 Goat on his tile each End phase · Unbound: roll a die (1-3 lose 1 Gold, 4-6 lose 1 Authority)</color>";
                case "serpentine_sovereign":
                    return "<color=#D2462F>Binding: lose 1 Gold in your End phase · Unbound: lose 1 Authority" +
                           (p.RoyalDecreeArmed ? $" · Royal Decree on {p.RoyalDecreeTile}" : "") + "</color>";
                case "lord_of_war": return "<color=#D2462F>Binding: lose 1 Gold in your End phase · Unbound: lose 1 Authority</color>";
                case "horned_beast": return "<color=#D2462F>Binding: lose 2 Gold in your End phase · Unbound: lose 1 Authority</color>";
            }
            return null;
        }

        /// <summary>The full meter board for units with meters (Curly Tail, the Platy-Pope), with the current level marked.</summary>
        private string UnitMeterBoard(UnitInstance u)
        {
            var p = _engine.Players[u.OwnerPlayerIndex];
            var sb = new StringBuilder();
            void Meter(string name, int level, string[] rows)
            {
                sb.AppendLine($"<b><color=#F2B83B>{name}</color></b> (now Level {level})");
                for (int i = 0; i < rows.Length; i++)
                    sb.AppendLine(i == level ? $"<color=#7CE07C><b>> Lv {i}: {rows[i]}</b></color>" : $"<color=#B8C2CC>   Lv {i}: {rows[i]}</color>");
            }
            switch (u.Definition.Id)
            {
                case "curly_tail":
                {
                    // At the end of your Main phase: Thirst +1, then Curly Tail eats (Hunger), then Hunger +1
                    Meter("Thirst for Glory (rises at the end of your Main phase)", p.CurlyTailThirstForGlory, new[] {
                        "no effect", "Curly Tail +1 Attack", "Curly Tail +1 Attack and moves 2 tiles (Warbands moving with him too)",
                        "Curly Tail +1 Attack, +1 Defense, moves 2 tiles, and can Taunt (once per Main phase: pull an enemy basic unit within 2 tiles 1 tile closer; a free battle if it lands on him)",
                        "as Level 3" });
                    Meter("Hunger (eaten at the end of your Main phase, then rises)", p.CurlyTailHunger, new[] {
                        "eats nothing", "eats 1 resource", "eats 1 resource", "eats 2 resources", "eats 2 resources" });
                    Meter("Momentum (your attacks: a win +1, a loss drops it and Hunger to 0)", p.CurlyTailMomentum, new[] {
                        "no effect", "Pillage: draw 1 random resource after every battle you win",
                        "Pillage; your units +1 Attack; +1 Authority every time you win a battle",
                        "as Level 2, and Curly Tail +1 maximum HP", "as Level 3, and your units +1 more Attack" });
                    sb.AppendLine("<color=#B8C2CC>Can't feed him: pay what you can, lose 2 Momentum and 2 Thirst for Glory, and Hunger drops to 0. " +
                                  "Spoils of War: your first win each turn gives 1 Wood or Stone. Losing Curly Tail (Strategic Retreat) drops all three meters to 0.</color>");
                    if (ControlsSeat(u.OwnerPlayerIndex))
                    {
                        string[] pay = { "nothing", "1 resource", "1 resource", "2 resources", "2 resources" };
                        int lvl = Mathf.Clamp(p.CurlyTailHunger, 0, 4);
                        int res = p.SpendableCount;
                        sb.AppendLine($"\n<b>Hunger to pay this turn:</b> {pay[lvl]}. You have {res} resource(s)." +
                                      (lvl >= 1 && res < CrittersGameEngine.HungerResources(lvl) ? " <color=#E06060>You can't pay it all: you'll lose 2 Momentum and 2 Thirst for Glory, and Hunger drops to 0.</color>" : ""));
                    }
                    break;
                }
                case "platy_pope":
                {
                    Meter("Platy-Pope Level", p.PlatyPopeLevel, new[] {
                        "Recruit places 1 Pilgrim", "Recruit also places 1 Crusader; gain Crusade",
                        "Crusaders +1 Attack", "Recruit places 2 more Crusaders; Crucifixion (remove 1 Pilgrim for 1 Faith); Crusader moves go 2 tiles",
                        "Conversion (2 Faith turns an enemy basic unit into a Pilgrim); Crusade removals score Authority", "once per turn, 5 Faith gives 1 Authority" });
                    sb.AppendLine($"<b>Faith:</b> {p.PlatypusFaith}/5 (Alms at 5 raises the level and starts a Crusade)");
                    sb.AppendLine(p.CrusadeActive || p.CrusadeTurnsRemaining > 0
                        ? $"<b>Crusade:</b> {(p.CrusadeActive ? "ON this round" : "starts next turn")}, {p.CrusadeTurnsRemaining} more Crusade turn(s) to come."
                        : "<b>Crusade:</b> not active.");
                    break;
                }
            }
            return sb.ToString().TrimEnd();
        }

        private static string TokenRulesText(TokenType type)
        {
            switch (type)
            {
                case TokenType.Gluttony: return "Once per turn in the Horde's End phase, it can lure 1 enemy unit from an adjacent tile onto this tile, and that unit fights the Millions here in a free battle.";
                case TokenType.Catapult: return "Its owner can launch 1 to 3 Millions (or the King), their choice how many, up to 3 tiles in a straight line, twice in total.";
                case TokenType.HolyRelic: return "During the Papacy's End phase, each Holy Relic Token gives 1 Faith.";
                case TokenType.SupplyLine: return "Linked War Parties and Supply Line Tiles let Curly Tail's units travel between them in one Move.";
                case TokenType.Coin: return "Tanukis on this tile hold the coin and carry it when they move (up to 2 Coins at a time).";
                case TokenType.Oil: return "This tile can become a Fire Tile whatever it is (stream, ruin or a faction's unique tile too): Flameweaver, an Acorn Firestarter or a spreading fire can light it. Placed by the Pyromaniac's Oil Spill (1 Charcoal, on a tile next to him).";
                case TokenType.InitiationRite: return "Canto Inferno removes it to summon a demon here.";
                case TokenType.Effigy: return "In the Goat player's Excavation phase: Purge 1 Goat on this tile to gain 1 Gold or 1 Authority (Effigy Offering, once per turn).";
                case TokenType.Tunnel: return "Tunnel (Shrewd Negotiators): dug by Abduction and hiring. Their units move between any two Tunnels in one Move action. Worth 1 Authority to whoever removes it.";
                case TokenType.Seed: return "Seed Token (Toadstool Apothecaries): planted on a Garden. It sprouts into a Mushroom Token in the Apothecaries' next Draw phase. Worth 1 Authority to whoever removes it.";
                case TokenType.Mushroom: return "Mushroom Token (Toadstool Apothecaries): Harvest moves it into their Foraging Bag, for potions and to summon the Toad Herbalist. Worth 1 Authority to whoever removes it.";
                case TokenType.ThornSeed: return "Briared Flower planted this with Propagation. Bloom Forth removes 2 Thorn Seed Tokens on one forest tile in the Briar player's Excavation phase to summon a Blooming Briar there with 3 Thorns.";
                case TokenType.Snowfall1: return "Snowfall Level 1 (the smallest drift). In a Draw phase the Glacier player can use Snowfall to raise it to Level 2, then into a Snowman. Only a Snowman can bring an Avalanche.";
                case TokenType.Snowfall2: return "Snowfall Level 2 (a two-tier drift). One more Snowfall builds it into a Snowman (1 Authority: No, Snow Day!), and a Snowman can bring an Avalanche.";
                case TokenType.Snowfall3: return "Snowman (the snow built all the way up): ready for an Avalanche. In the Glacier player's Draw phase, Avalanche removes this token and every enemy unit within 2 tiles of it (never the Penguins' own) " +
                                                 "is pushed 1 tile onto an adjacent tile the Glacier player picks. Enemies pushed onto a Glacier Tile melt it; a push through an Iceberg Wall breaks the wall and costs 1 unit 1 HP. " +
                                                 "Each enemy group pushed off its tile gives the Penguins 1 Authority (Cold Shoulder).";
            }
            return "";
        }

        /// <summary>The full-details text for one building (only that building, not the faction's other buildings).</summary>
        private static string BuildingDetails(BuildingType type, PlayerState owner)
        {
            switch (type)
            {
                case BuildingType.Igloo:
                    return "Igloo: in your Excavation phase, discard 1 Wood and 1 Stone to place an Igloo on one of your Glacier Tiles with a Penguin. Recruit places 1 Penguin at each Igloo. Emperor Penguin can be summoned on its tile.";
                case BuildingType.FrozenHarbor:
                    return "Frozen Harbor: once in your Excavation phase, discard 1 Wood and 1 Stone to place it on an outer-ring tile (the sea) with your Penguin or Glacier Tile, or on your Glacier Tile next to a stream. " +
                           "While it stands: 1 extra Excavation action each turn, the Emperor Penguin on its tile can go Deep Sea Fishing (once per Main phase, 1 action) for 1 Authority, and Recruit places 1 Penguin here.";
                case BuildingType.BlackMarket:
                    return "Black Market: the Shrewd Negotiators' building (3). Crafted (1 Wood, 1 Stone) on a forest tile with one of their units and no enemy units. Recruit places 1 Snatchling here; Snatchlings on Black Market tiles are for hire. While one stands, each other player may make one deal with the Negotiators per turn. Worth 1 Authority to whoever removes it.";
                case BuildingType.Garden:
                    return "Garden: the Toadstool Apothecaries' building (3). Crafted (1 Wood, 1 Stone) on a forest tile with one of their Frogs and no enemy units. Recruit places 1 Frog here. Seeds planted here sprout into Mushrooms in their Draw phase, which are harvested or worn as hats. Worth 1 Authority to whoever removes it.";
                case BuildingType.CockatriceEgg:
                    return "Egg: the Cockatrice's only building. Laid (1 Wood, 1 Stone) on a forest tile with no enemy units at least 3 tiles from every shiny, only while the Cockatrice is off the board. Recruit hatches it: the Cockatrice returns here at 0/0/3 and grows +1/+1 each Draw phase. Worth 1 Authority to whoever removes it.";
                case BuildingType.Fortress:
                    return "Fortress: built on a ruin with no building and no enemy units: 2 Stone, with or without your units there (2 Authority), once every 3 rounds. Recruit: each Fortress trains 1 unit of its tier or lower " +
                           "(tier 1 Legionary, Centurion; tier 2 also Archer, Cavalry; tier 3 also Bombard, Praetor). It is upgraded (1 Stone, 2 Authority, once per Excavation phase) once units of its tier have dealt HP or removed enemy units equal to its tier, added up over any number of turns, " +
                           "Volley counts for tier 2. Other players can't loot its ruin.";
                case BuildingType.Bunker:
                    return "Bunker: craft for 2 Stone on a tile with a Squirrel. Fire Tiles can never damage or burn the Bunker, and the Squirrel units on the Bunker's tile can't be damaged or moved by a Fire Tile. Recruit places 1 Squirrel at each Bunker.";
            }
            return owner.Faction.BuildingRules;
        }

        private static string OverlayName(HexTileState t)
        {
            switch (t.Overlay)
            {
                case FactionOverlayTileType.FallenLeaf_Unflipped: return "Fallen Leaves";
                case FactionOverlayTileType.FallenLeaf_Trap: return "Fallen Leaves (Trap Leaf, flipped)";
                case FactionOverlayTileType.FallenLeaf_Prank: return "Fallen Leaves (Prank Leaf, flipped)";
                case FactionOverlayTileType.Miasma_Hidden: return "Miasma Tile (facedown)";
                case FactionOverlayTileType.Miasma_Revealed: return "Miasma Tile";
                case FactionOverlayTileType.Fire: return "Fire Tile";
                case FactionOverlayTileType.CapybaraStream: return "Capybara Stream Tile";
                case FactionOverlayTileType.Glacier: return "Glacier Tile";
                case FactionOverlayTileType.SupplyLine: return "Supply Line Tile";
            }
            return t.Overlay.ToString();
        }

        private static string SplitWords(string s) => Regex.Replace(s, "(?<=[a-z])(?=[A-Z])", " ");

        // ------------------------------------------------------------------
        // SUPPLY
        // ------------------------------------------------------------------

        /// <summary>What a player still has in their supply (pieces not on the board).</summary>
        private string SupplySummary(PlayerState p)
        {
            if (p.Faction == null) return "";
            var sb = new StringBuilder();
            // counted by the engine itself, so this always matches what the rules see
            foreach (var def in p.Faction.Units)
                sb.AppendLine($"{def.Name}: {_engine.UnitSupplyLeft(p, def.Id)} of {def.SupplyCount} in supply");
            int bCap = RulebookDatabase.BuildingSupply(p.Faction.PrimaryBuilding);
            if (bCap > 0) sb.AppendLine($"{SplitWords(p.Faction.PrimaryBuilding.ToString())}: {_engine.BuildingSupplyLeft(p, p.Faction.PrimaryBuilding)} of {bCap} in supply");
            foreach (var kv in RulebookDatabase.TokenSupply(p.Faction.Id))
                sb.AppendLine($"{TokenNames.Of(kv.Key)} Tokens: {_engine.TokenSupplyLeft(p, kv.Key)} of {kv.Value} in supply");
            switch (p.Faction.Id)
            {
                case FactionId.TroubleMakingTanukis:
                {
                    int left = p.FallenLeavesStack.Count;
                    bool owner = _mpManager.OneSeat ? p.PlayerIndex == _mpManager.MySeat : p.PlayerIndex == _engine.CurrentTurnPlayerIndex;
                    sb.AppendLine(owner
                        ? $"Fallen Leaves tiles: {left} of 13 in supply ({p.FallenLeavesStack.Count(x => !x)} Prank, {p.FallenLeavesStack.Count(x => x)} Trap)"
                        : $"Fallen Leaves tiles: {left} of 13 in supply");
                    break;
                }
                case FactionId.Necromouser: sb.AppendLine($"Miasma tiles: {_engine.MiasmaTilesLeft(p)} of {CrittersGameEngine.MiasmaSupply} in supply"); break;
                case FactionId.FirestartingSquirrels: sb.AppendLine($"Fire tiles: {_engine.FireTilesLeft(p)} of 6 in supply"); break;
                case FactionId.CapybaraCaravan:
                {
                    int on = _engine.Board.Values.Count(t => t.Overlay == FactionOverlayTileType.CapybaraStream && t.OverlayOwnerPlayerIndex == p.PlayerIndex);
                    sb.AppendLine($"Stream tiles: {Mathf.Max(0, 6 - on)} of 6 in supply");
                    break;
                }
                case FactionId.GlacierKingdom:
                    sb.AppendLine($"Glacier tiles: {_engine.GlacierTilesLeft(p)} of {CrittersGameEngine.GlacierTileSupply} in supply");
                    sb.AppendLine($"Iceberg Walls: {_engine.WallsLeft(p)} of {CrittersGameEngine.IcebergWallSupply} in supply");
                    break;
            }
            if (p.Faction.Id == FactionId.Necromouser)
                sb.AppendLine($"Cauldron: {p.NecromouserCauldronDeadCount} Dead");
            return sb.ToString();
        }

        // ------------------------------------------------------------------
        // SETUP: placing starting pieces
        // ------------------------------------------------------------------

        private void RefreshSetupBanner()
        {
            if (_setupBanner == null) return;
            bool setup = _engine != null && _engine.Players.Count > 0 && _engine.CurrentPhase == TurnPhase.PreGame_ReverseFactionSetup;
            _setupBanner.SetActive(setup);
            if (!setup)
            {
                if (_setupHighlightsShown) { _boardRenderer.SetHighlights(null, Color.clear, null, Color.clear); _setupHighlightsShown = false; }
                return;
            }

            int seat = _engine.CurrentSetupPlayer;
            if (seat < 0) return;
            var p = _engine.Players[seat];
            int need = _engine.CurrentSetupTilesNeeded;
            var kind = _engine.CurrentSetupKind;
            string what = kind == SetupStepKind.CapybaraStreams ? "Capybara streams (special setup)"
                        : kind == SetupStepKind.TanukiCoins ? "Tanuki Coin Tokens" : $"{p.Faction.Name} starting pieces";
            string pickNote = kind == SetupStepKind.Faction
                ? "Green tiles are legal; click a picked (gold) tile again to un-pick it."
                : "Green tiles are legal; each click places one right away.";
            string order = string.Join("  >  ", _engine.SetupOrder.Select((s, i) =>
                i < _engine.SetupCursor ? $"{_engine.Players[s].DisplayName} (done)" : i == _engine.SetupCursor ? $"<b>{_engine.Players[s].DisplayName}</b>" : _engine.Players[s].DisplayName));

            // the crest of whoever is setting up, and the text column pushed right of it
            var fc = p.Faction.AccentColor;
            _setupCrest.color = Color.Lerp(fc, Color.black, 0.45f);
            _setupCrestEdge.effectColor = fc;
            _setupPortrait.texture = Resources.Load<Texture2D>("UIToolkit/Portraits/" + CrittersOfCalamity.UI.Toolkit.Ui.FactionSlug(p.Faction.Id));
            _setupPortrait.enabled = _setupPortrait.texture != null;
            var bannerRt = (RectTransform)_setupBanner.transform;
            float crestW = Mathf.Max(60f, bannerRt.rect.height - 24f) + 30f;
            foreach (var tx in new[] { _setupBannerTitle, _setupBannerText, _setupBannerFoot })
                tx.rectTransform.offsetMin = new Vector2(crestW, tx.rectTransform.offsetMin.y);
            string fcHex = ColorUtility.ToHtmlStringRGB(Color.Lerp(fc, Color.white, 0.45f));
            string pips = "";
            for (int i = 0; i < need; i++) pips += i < _engine.SetupPicks.Count ? "<color=#F2B83B>\u25C6</color> " : "<color=#6B6250>\u25C7</color> ";
            if (ControlsSeat(seat))
            {
                _setupBannerTitle.text = $"{p.DisplayName}, place your <color=#{fcHex}>{what}</color>";
                _setupBannerText.text =
                    $"{_engine.CurrentSetupInstructions}\n" +
                    $"{pips} <b>{_engine.SetupPicks.Count} of {need}</b> placed.  <color=#B9AE92>{pickNote}</color>";
                _setupBannerFoot.text = $"Setup order: {order}";
                _boardRenderer.SetHighlights(_engine.LegalSetupTiles(), new Color(0.30f, 0.85f, 0.35f, 1f), _engine.SetupPicks, Palette.AuthorityGold);
            }
            else
            {
                _setupBannerTitle.text = $"{p.DisplayName} is placing their <color=#{fcHex}>{what}</color>";
                _setupBannerText.text = $"{_engine.CurrentSetupInstructions}\n{pips} <b>{_engine.SetupPicks.Count} of {need}</b> placed.";
                _setupBannerFoot.text = $"Setup order (reverse turn order): {order}";
                _boardRenderer.SetHighlights(null, Color.clear, _engine.SetupPicks, Palette.AuthorityGold);
            }
            _setupHighlightsShown = true;
            _setupBanner.transform.SetAsLastSibling();
        }

        /// <summary>Board clicks during setup pick tiles for the player who's setting up.</summary>
        private bool HandleSetupTileClick(HexCoord coord)
        {
            if (_engine == null || _engine.CurrentPhase != TurnPhase.PreGame_ReverseFactionSetup) return false;
            int seat = _engine.CurrentSetupPlayer;
            if (seat < 0 || !ControlsSeat(seat)) return true; // not your setup: ignore the click
            _mpManager.Submit(GameCommand.SetupPlace(coord), seat);
            return true;
        }
    }
}
