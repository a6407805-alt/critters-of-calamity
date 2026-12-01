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

        private GameObject _tooltipRoot;
        private Text _tooltipText;
        private PieceRef _lastHovered;

        private GameObject _pieceModal;
        private Text _pieceModalText;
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
        private Text _setupBannerText;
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

            CreateButton(modal, "TabRulebook", "Rulebook", new Vector2(0.01f, 0.935f), new Vector2(0.13f, 0.99f),
                Palette.FromHex("#8C5328"), () => { _infoShowingRulebook = true; RefreshInfoModal(); });
            CreateButton(modal, "TabFactions", "Factions in this game", new Vector2(0.14f, 0.935f), new Vector2(0.30f, 0.99f),
                Palette.FromHex("#2E7D5B"), () => { _infoShowingRulebook = false; RefreshInfoModal(); });
            CreateButton(modal, "BtnClose", "Close", new Vector2(0.87f, 0.935f), new Vector2(0.99f, 0.99f),
                Palette.FromHex("#3E4A59"), () => _infoModal.SetActive(false));

            // Player tabs for the factions view
            var tabsGo = new GameObject("PlayerTabs");
            tabsGo.transform.SetParent(modal, false);
            var tabsRt = tabsGo.AddComponent<RectTransform>();
            tabsRt.anchorMin = new Vector2(0.31f, 0.935f);
            tabsRt.anchorMax = new Vector2(0.86f, 0.99f);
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
            viewGo.AddComponent<Image>().color = new Color(0.10f, 0.12f, 0.16f, 1f);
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
            _infoBodyText.color = new Color(0.92f, 0.90f, 0.85f);
            _infoBodyText.supportRichText = true;
            _infoBodyText.alignment = TextAnchor.UpperLeft;
            _infoBodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _infoBodyText.verticalOverflow = VerticalWrapMode.Overflow;
            bodyGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _infoBodyScroll.content = bodyRt;
            _infoBodyScroll.viewport = viewRt;
            _infoModal.SetActive(false);

            // Hover tooltip (bottom-left corner of the board, out of the way)
            var tip = CreatePanel(canvasParent, "PieceTooltip", new Vector2(0.18f, 0.195f), new Vector2(0.575f, 0.30f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.05f, 0.06f, 0.08f, 0.88f));
            _tooltipRoot = tip.gameObject;
            _tooltipText = CreateText(tip, "Text", "", 14, TextAnchor.UpperLeft, Vector2.zero, Vector2.one,
                new Vector2(10f, 6f), new Vector2(-10f, -6f), Color.white);
            _tooltipText.raycastTarget = false;
            tip.GetComponent<Image>().raycastTarget = false;
            _tooltipRoot.SetActive(false);

            // Click-for-details popup
            var pm = CreatePanel(canvasParent, "PieceDetails", new Vector2(0.22f, 0.12f), new Vector2(0.78f, 0.90f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.08f, 0.10f, 0.14f, 0.98f));
            _pieceModal = pm.gameObject;
            // A picture of the clicked piece, rendered by a small camera into a texture (see ShowPiecePortrait)
            var frame = CreatePanel(pm, "PortraitFrame", new Vector2(0.02f, 0.55f), new Vector2(0.30f, 0.97f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.16f, 0.20f, 0.26f, 1f));
            var pimg = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage));
            pimg.transform.SetParent(frame, false);
            var prt = pimg.GetComponent<RectTransform>();
            prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = new Vector2(4f, 4f); prt.offsetMax = new Vector2(-4f, -4f);
            _portraitImage = pimg.GetComponent<RawImage>();
            _portraitImage.raycastTarget = false;
            _pieceModalText = CreateText(pm, "Text", "", 18, TextAnchor.UpperLeft, new Vector2(0.32f, 0.10f), new Vector2(0.97f, 0.97f),
                Vector2.zero, Vector2.zero, Color.white);
            _pieceModalText.resizeTextMinSize = 12;   // long meter boards shrink to fit
            CreateButton(pm, "BtnClose", "Close", new Vector2(0.35f, 0.02f), new Vector2(0.65f, 0.08f),
                Palette.FromHex("#3E4A59"), () => { _pieceModal.SetActive(false); ClearPiecePortrait(); });
            _pieceModal.SetActive(false);

            // Setup banner (top of the board, so the board stays clickable)
            var banner = CreatePanel(canvasParent, "SetupBanner", new Vector2(0.20f, 0.78f), new Vector2(0.80f, 0.915f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.08f, 0.10f, 0.14f, 0.95f));
            _setupBanner = banner.gameObject;
            _setupBannerText = CreateText(banner, "Text", "", 16, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one,
                new Vector2(12f, 4f), new Vector2(-12f, -4f), Color.white);
            _setupBanner.SetActive(false);
        }

        private void ToggleInfoModal()
        {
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

        private void RefreshInfoModal()
        {
            if (_infoModal == null || !_infoModal.activeSelf) return;
            foreach (Transform c in _infoListRoot) Destroy(c.gameObject);
            foreach (Transform c in _infoTabsRoot) Destroy(c.gameObject);

            if (_infoShowingRulebook)
            {
                var sections = LoadRulebook();
                _infoSelectedSection = Mathf.Clamp(_infoSelectedSection, 0, Mathf.Max(0, sections.Count - 1));
                for (int i = 0; i < sections.Count; i++)
                {
                    int idx = i;
                    bool faction = sections[i].Title.StartsWith("Faction");
                    var btn = CreateLayoutButton(_infoListRoot, $"Sec_{i}", (faction ? "    " : "") + sections[i].Title,
                        i == _infoSelectedSection ? Palette.FromHex("#8C5328") : new Color(0.16f, 0.19f, 0.25f, 1f),
                        () => { _infoSelectedSection = idx; RefreshInfoModal(); _infoBodyScroll.verticalNormalizedPosition = 1f; });
                    btn.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
                    SetFontSize(btn.GetComponentInChildren<Text>(), 14);
                }
                _infoBodyText.text = sections.Count > 0 ? FormatRulebookSection(sections[_infoSelectedSection]) : "The rulebook couldn't be loaded.";
                return;
            }

            // Factions in this game: one tab per player
            if (_engine == null || _engine.Players.Count == 0)
            {
                _infoBodyText.text = "Start a game to see the factions being played. The full faction rules are in the Rulebook tab (Part 15).";
                return;
            }
            _infoSelectedPlayer = Mathf.Clamp(_infoSelectedPlayer, 0, _engine.Players.Count - 1);
            for (int i = 0; i < _engine.Players.Count; i++)
            {
                int idx = i;
                var pl = _engine.Players[i];
                string label = pl.Faction != null ? $"{pl.DisplayName}: {pl.Faction.Name}" : pl.DisplayName;
                Color col = pl.Faction != null ? pl.Faction.UiColor * 0.7f + new Color(0.05f, 0.05f, 0.05f, 1f) : new Color(0.2f, 0.2f, 0.25f, 1f);
                if (i == _infoSelectedPlayer) col += new Color(0.15f, 0.15f, 0.15f, 0f);
                var tab = CreateLayoutButton(_infoTabsRoot, $"PTab_{i}", label, col, () => { _infoSelectedPlayer = idx; RefreshInfoModal(); });
                SetFontSize(tab.GetComponentInChildren<Text>(), 13);
                tab.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleCenter;
            }
            var p = _engine.Players[_infoSelectedPlayer];
            _infoBodyText.text = p.Faction == null ? $"{p.DisplayName} hasn't picked a faction yet." : FactionOverview(p);

            // Left list: quick jump to each faction's full rules in the rulebook
            foreach (var pl in _engine.Players.Where(x => x.Faction != null))
            {
                var fac = pl.Faction;
                var btn = CreateLayoutButton(_infoListRoot, $"Rules_{fac.Id}", $"Full rules: {fac.Name}", new Color(0.16f, 0.19f, 0.25f, 1f), () =>
                {
                    var sections = LoadRulebook();
                    int idx = sections.FindIndex(sx => sx.Title.Contains(fac.Name.Replace("The ", "").Split(' ')[0]));
                    _infoShowingRulebook = true;
                    if (idx >= 0) _infoSelectedSection = idx;
                    RefreshInfoModal();
                });
                btn.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
                SetFontSize(btn.GetComponentInChildren<Text>(), 13);
            }
        }

        private string FactionOverview(PlayerState p)
        {
            var f = p.Faction;
            var sb = new StringBuilder();
            sb.AppendLine($"<size=26><b>{f.Name}</b></size>   played by <b>{p.DisplayName}</b>   (difficulty {f.DifficultyRatingOutOf10}/10)");
            sb.AppendLine($"<b>Authority:</b> {p.Authority} of 30");
            sb.AppendLine($"<b>Crafted cards on their Table:</b> {CraftedCardCount(p)}   <b>Relic cards in Hand:</b> {p.RelicHand.Count}   <b>Traded Goods:</b> {p.PurchasedTradedGoods.Count}");
            sb.AppendLine();
            sb.AppendLine("<b><color=#9BE07A>HOW TO PLAY THIS FACTION</color></b>");
            sb.AppendLine(FactionGuides.Describe(f, includeTitle: false));
            sb.AppendLine("<b><color=#F2B83B>STRATEGY</color></b>");
            sb.AppendLine(f.ShortSummary);
            sb.AppendLine($"<i>{f.LoreDescription}</i>");
            sb.AppendLine();
            sb.AppendLine("<b><color=#F2B83B>HOW THEY SCORE AUTHORITY</color></b>");
            sb.AppendLine(f.HowToScoreAuthority);
            sb.AppendLine();
            int num = (int)f.Id + 1;
            var section = LoadRulebook().FirstOrDefault(sx => FactionNumber(sx.Title) == num);
            if (section == null)   // the full rules below cover units, traits, buildings and equipment; this is the fallback
            {
                sb.AppendLine("<b><color=#F2B83B>UNITS</color></b>  (Attack / Defense / HP)");
                foreach (var u in f.Units)
                {
                    sb.AppendLine($"<b>{u.Name}</b> {(u.IsSpecialUnit ? "(special unit)" : "(basic unit)")}  {u.BaseAttack}/{u.BaseDefense}/{u.BaseMaxHP}");
                    if (!string.IsNullOrEmpty(u.SummoningCondition)) sb.AppendLine($"   How it enters play: {u.SummoningCondition}");
                    if (!string.IsNullOrEmpty(u.AbilitiesText)) sb.AppendLine($"   {u.AbilitiesText}");
                }
                sb.AppendLine();
                sb.AppendLine("<b><color=#F2B83B>SPECIES TRAITS</color></b>");
                foreach (var t in f.SpeciesTraits)
                {
                    int cut = t.IndexOf(':');
                    sb.AppendLine(cut > 0 && cut < 50 ? $"   •  <b><color=#F2A33B>{t.Substring(0, cut + 1)}</color></b>{t.Substring(cut + 1)}" : $"   •  {t}");
                }
                sb.AppendLine();
                sb.AppendLine($"<b><color=#F2B83B>BUILDING</color></b>\n<color=#F2A33B><b>{f.PrimaryBuilding}</b></color>: {f.BuildingRules}");
                if (f.Equipment.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("<b><color=#F2B83B>EQUIPMENT</color></b>");
                    foreach (var e in f.Equipment) sb.AppendLine($"   •  <b>{e.Name}</b> (cost {e.Cost}): {e.EffectText}");
                }
                sb.AppendLine();
                sb.AppendLine("<b><color=#F2B83B>PIECES</color></b>");
                sb.AppendLine(string.Join(" · ", f.MaterialsManifest));
                sb.AppendLine();
            }
            else
            {
                sb.AppendLine("<b><color=#F2B83B>UNITS</color></b>  (Attack / Defense / HP)");
                foreach (var u in f.Units)
                    sb.AppendLine($"<b>{u.Name}</b> {(u.IsSpecialUnit ? "(special unit)" : "(basic unit)")}  {u.BaseAttack}/{u.BaseDefense}/{u.BaseMaxHP}");
                sb.AppendLine();
            }
            sb.AppendLine("<b><color=#F2B83B>HOW OPPONENTS SCORE AUTHORITY FROM THEM</color></b>");
            foreach (var w in f.EnemyAuthorityScoring) sb.AppendLine($"   •  {w}");
            sb.AppendLine();
            sb.AppendLine("<b><color=#F2B83B>THEIR SUPPLY RIGHT NOW</color></b>");
            sb.AppendLine(SupplySummary(p));

            // The full faction rules from the rulebook (every trait, meter, Crusade, ability and card), so the tab is complete.
            string top = AddBreathingRoom(sb.ToString());
            if (section != null)
                top += "\n<b><color=#F2B83B>FULL FACTION RULES</color></b>\n" + FormatRulebookSection(section);
            return top;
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
        private List<RulebookSection> LoadRulebook()
        {
            if (_rulebook != null) return _rulebook;
            _rulebook = new List<RulebookSection>();
            var asset = Resources.Load<TextAsset>("Rulebook/CoreRulebook");
            if (asset == null) return _rulebook;

            var current = new RulebookSection { Title = "Introduction" };
            var body = new StringBuilder();
            bool skipping = false;
            var header = new Regex(@"^(Part \d+:.*|Faction \d+:.*|Appendix [A-Z]:.*)$");
            foreach (var raw in asset.text.Replace("\r", "").Split('\n'))
            {
                string line = raw.TrimEnd();
                if (header.IsMatch(line))
                {
                    if (!skipping) { current.Body = body.ToString(); _rulebook.Add(current); }
                    body.Clear();
                    // Appendix content is kept for a later edition, and Part 9 (empty decks) is handled by the game itself,
                    // so neither is shown in the game (both stay in the Word rulebook).
                    skipping = line.StartsWith("Appendix") || line.StartsWith("Part 9:");
                    string title = line;
                    if (title.StartsWith("Faction") && title.Contains(":")) title = title.Split(':')[0] + ": " + title.Substring(title.IndexOf(':') + 1).Trim().Split(':')[0];
                    current = new RulebookSection { Title = title.Length > 60 ? title.Substring(0, 60) : title };
                    continue;
                }
                if (skipping) continue;
                // Drop the note that points at the appendix.
                if (line.Contains("(see Appendix A)")) line = Regex.Replace(line, @"\s*Three factions not included.*?\(see Appendix A\)\.", "");
                body.AppendLine(line);
            }
            if (!skipping) { current.Body = body.ToString(); _rulebook.Add(current); }

            // Keep factions in faction order (the file lists Faction 5 after Faction 4's appendix note).
            var parts = _rulebook.Where(s => !s.Title.StartsWith("Faction")).ToList();
            var factions = _rulebook.Where(s => s.Title.StartsWith("Faction")).OrderBy(s => FactionNumber(s.Title)).ToList();
            int part17 = parts.FindIndex(s => s.Title.StartsWith("Part 15"));
            if (part17 >= 0) parts.InsertRange(part17 + 1, factions); else parts.AddRange(factions);
            _rulebook = parts;
            return _rulebook;
        }

        private static int FactionNumber(string title)
        {
            var m = Regex.Match(title, @"Faction (\d+)");
            return m.Success ? int.Parse(m.Groups[1].Value) : 99;
        }

        private static string FormatRulebookSection(RulebookSection s)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"<size=24><b>{s.Title}</b></size>");
            sb.AppendLine();
            string section = "";   // the sub-heading we're under (to colour trait and building names)
            foreach (var raw in s.Body.Split('\n'))
            {
                string line = raw.TrimEnd();
                if (line.Length == 0) { sb.AppendLine(); continue; }
                // Short lines without a full stop are sub-headings in the rulebook.
                bool heading = line.Length < 48 && !line.EndsWith(".") && !line.StartsWith("•") && !char.IsDigit(line[0]) &&
                               !line.StartsWith("Cost:") && !line.StartsWith("Stats:");   // these belong with the line above
                if (heading) { section = line; sb.AppendLine($"\n<b><color=#F2B83B>{line}</color></b>"); continue; }
                // Species traits and building rules: their names are highlighted in orange
                bool traitOrBuilding = line.StartsWith("Species Trait") || section.StartsWith("Species Trait") || section.StartsWith("Building");
                if (traitOrBuilding)
                {
                    var name = Regex.Match(line, @"^((?:Species Trait - )?[A-Z][^.:<>]{1,45})([.:])\s");
                    if (name.Success)
                    {
                        sb.AppendLine($"<b><color=#F2A33B>{name.Groups[1].Value}{name.Groups[2].Value}</color></b>{line.Substring(name.Length - 1)}".Replace("\t", "    "));
                        continue;
                    }
                }
                // Unity's text can't draw tabs, so "•\tText" and "1.\tText" ran together: indent them with spaces instead.
                var bullet = Regex.Match(line, @"^(•|\d+\.|[a-z]\.)\t(.*)$");
                if (bullet.Success)
                    line = bullet.Groups[1].Value == "•" ? $"   •  {bullet.Groups[2].Value}" : $"   <b>{bullet.Groups[1].Value}</b>  {bullet.Groups[2].Value}";
                else
                {
                    // Bold the short label that starts a rule ("Pilgrim Ability: Martyrdom." / "Recruit: ...") so each rule is easy to find
                    var label = Regex.Match(line, @"^([A-Z][^:.<>]{1,45}):\s");
                    if (label.Success) line = $"<b>{label.Groups[1].Value}:</b>{line.Substring(label.Length - 1)}";
                }
                sb.AppendLine(line.Replace("\t", "    "));
            }
            return AddBreathingRoom(sb.ToString());
        }

        // ------------------------------------------------------------------
        // HOVER TOOLTIP AND CLICK-FOR-DETAILS
        // ------------------------------------------------------------------

        void Update()
        {
            UpdateMusic();
#if UNITY_EDITOR
            PollTitleArtRequest();
#endif
#if UNITY_EDITOR || DEBUG
            DebugHotkeys();
#endif
            if (_boardRenderer == null || _tooltipRoot == null) return;
            var hovered = _boardRenderer.HoveredPiece;
            bool inGame = _engine != null && _engine.Players.Count > 0;
            var tableObj = _boardRenderer.HoveredTableObject;
            if (inGame && hovered == null && tableObj != null && !_engine.IsPreGame)
            {
                _tooltipText.text = TableObjectTooltip(tableObj);
                _lastHovered = null;
                if (!_tooltipRoot.activeSelf) { _tooltipRoot.SetActive(true); _tooltipRoot.transform.SetAsLastSibling(); }
                return;
            }
            if (!inGame || hovered == null)
            {
                if (_tooltipRoot.activeSelf) _tooltipRoot.SetActive(false);
                _lastHovered = null;
                return;
            }
            if (hovered != _lastHovered || Time.frameCount % 15 == 0)
            {
                _tooltipText.text = DescribePiece(hovered, full: false);
                _lastHovered = hovered;
            }
            if (!_tooltipRoot.activeSelf)
            {
                _tooltipRoot.SetActive(true);
                _tooltipRoot.transform.SetAsLastSibling();
            }
        }

        private void HandlePieceClicked(PieceRef piece)
        {
            bool usedByAction = _clickUsedByAction;
            _clickUsedByAction = false;
            if (usedByAction || piece == null || _engine == null || _engine.Players.Count == 0) return;
            _pieceModalText.text = DescribePiece(piece, full: true);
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
                    var tags = new List<string>();
                    if (u.IsGuest) tags.Add("<color=#68B5D6><b>Guest</b></color>");
                    if (u.TrapLeafTurnsRemaining > 0 || u.CannotMoveThisTurn) tags.Add("can't move this turn");
                    if (u.EquippedItems.Count > 0) tags.Add("equipped: " + string.Join(", ", u.EquippedItems.Select(e => e.Name)));
                    if (tags.Count > 0) sb.AppendLine(string.Join(" · ", tags));
                    string meters = UnitMeterSummary(u);
                    if (!string.IsNullOrEmpty(meters)) sb.AppendLine(meters);
                    if (full)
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
                    sb.AppendLine($"<b>{SplitWords(b.Type.ToString())}</b> (building, {OwnerLabel(b.OwnerPlayerIndex)})");
                    sb.AppendLine(ProtectionText(piece.Coord, b.OwnerPlayerIndex, SplitWords(b.Type.ToString()), "building"));
                    if (full && owner.Faction != null) sb.AppendLine($"\n{owner.Faction.BuildingRules}");
                    break;
                }
                case PieceKind.Token:
                {
                    var t = piece.Token;
                    if (t == null) break;
                    sb.AppendLine($"<b>{SplitWords(t.Type.ToString())} Token</b> ({OwnerLabel(t.OwnerPlayerIndex)})");
                    if (t.Type == TokenType.Catapult) sb.AppendLine($"Uses left: {t.RemainingUses}");
                    if (t.Type == TokenType.Coin) sb.AppendLine("Coin Tokens can never be removed or destroyed. Tanukis pick them up and carry them to a Shrine for 3 Authority each.");
                    sb.AppendLine(TokenRulesText(t.Type));
                    if (t.Type != TokenType.Coin && t.OwnerPlayerIndex >= 0)
                        sb.AppendLine(ProtectionText(piece.Coord, t.OwnerPlayerIndex, SplitWords(t.Type.ToString()) + " Token", "token"));
                    break;
                }
                case PieceKind.FactionTile:
                {
                    var tile = _engine.Board[piece.Coord];
                    sb.AppendLine($"<b>{OverlayName(tile)}</b> (faction tile, {OwnerLabel(tile.OverlayOwnerPlayerIndex)})");
                    if (tile.Overlay == FactionOverlayTileType.FallenLeaf_Unflipped)
                    {
                        bool mine = ControlsSeat(tile.OverlayOwnerPlayerIndex) && _mpManager.IsOnline || (!_mpManager.IsOnline && _engine.CurrentTurnPlayerIndex == tile.OverlayOwnerPlayerIndex);
                        sb.AppendLine(mine ? $"Facedown. Only you know: it's a <b>{(tile.LeafIsTrap ? "Trap Leaf" : "Prank Leaf")}</b>."
                                           : "Facedown: a Prank Leaf or a Trap Leaf. It flips when an enemy group ends a move here.");
                    }
                    if (tile.Overlay == FactionOverlayTileType.Glacier)
                        sb.AppendLine("Glacier Tile: only the Glacier Kingdom can loot it, with Ice Fishing (a Penguin on it rolls a die: 1 to 3 gives 1 Stone, 4 to 6 gives 1 Gold). " +
                                      "Penguins Slip and Slide across Glacier Tiles. Iceberg Walls stand on its edges. When a new Glacier Tile is placed, other factions' units and tokens on it are pushed off (Cold Shoulder gives the Penguins 1 Authority).");
                    else if (tile.Overlay == FactionOverlayTileType.Fire)
                        sb.AppendLine("Fire Tile: entering it costs 1 HP. In the Squirrels' End phase it burns a building or token, drives units out (forest and ruin tiles they land on burn them), " +
                                      "spreads to a random adjacent tile, and burns the top resource card. Another faction with a unit here can discard 2 Stone to put it out (1 Authority); the tile then goes back to what it was.");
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
        private string ProtectionText(HexCoord coord, int ownerSeat, string pieceName, string kind)
        {
            if (ownerSeat < 0 || ownerSeat >= _engine.Players.Count) return "";
            var owner = _engine.Players[ownerSeat];
            int guards = _engine.Board[coord].Units.Count(x => x.OwnerPlayerIndex == ownerSeat);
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
                    int st = Mathf.Clamp(p.QueenStage, 1, 4);
                    lines.Add($"Stage {st}, {CrittersGameEngine.QueenStageNames[st]}: it is the Queen's current form.");
                    lines.Add($"Ensnare: 1 Main action and {CrittersGameEngine.EnsnareCost} Voracity. Remove 1 basic enemy unit on her tile and leave an Ensnared there. +{CrittersGameEngine.EnsnareAuthority} Authority, +1 Feeding.");
                    lines.Add($"Verdant Voracity: once per turn, {CrittersGameEngine.VerdantCost} Voracity. Move her to a tile with your Chrysalis or a Larvae, free.");
                    lines.Add($"Law of Nature: once per turn, {CrittersGameEngine.LawCost} Voracity. Consume your Chrysalis or Larvae on her tile to heal 1 HP, gain +1 Attack, or gain {CrittersGameEngine.LawAuthority} Authority.");
                    if (st < 4) lines.Add($"Survival of the Fittest: Draw phase, at {CrittersGameEngine.QueenEvolveAt[st + 1]} Feeding. Evolve, draft a Mutation, gain 5 Voracity and 2 Authority.");
                    else lines.Add("Apex Predator: she cannot evolve any further.");
                    break;
                }
                case "platy_pope":
                {
                    int lv = p.PlatyPopeLevel;
                    lines.Add("Unyielding: cannot move or be moved.");
                    lines.Add("Crusade (2 turns after each level-up): Crusaders +1 Attack, +1 extra Authority on removing an enemy building, token or special unit, and +1 Faith on a battle win.");
                    if (lv >= 4) lines.Add("Crucifixion: once per turn, remove 1 Pilgrim to gain 1 Faith.");
                    if (lv >= 5) lines.Add("Faith Authority: spend 5 Faith to gain 1 Authority.");
                    break;
                }
                case "curly_tail":
                {
                    lines.Add("Pillager: free Pillage after winning a battle he took part in (draw 1 resource" + (p.CurlyTailMomentum >= 1 ? " and 1 relic card" : "") + ").");
                    if (p.CurlyTailThirstForGlory >= 3) lines.Add("Taunt: pull an enemy within 2 tiles 1 tile closer; if it lands on his tile, start a free battle.");
                    break;
                }
                case "blooming_briar":
                {
                    if (p.BriaredFlowerThorns > 0)
                    {
                        lines.Add("Thistle Barrage: up to twice per Main phase, range 3 (4 from a Prickly Thicket). 1 Thorn and 1 resource per unit hit for 1 HP and spawns a Seed. +1 Authority per 2 HP dealt. Or spend 1 Thorn to remove isolated enemy buildings and tokens within 3 tiles.");
                        lines.Add("Thorn Armor: spend 1 Thorn to block 1 HP of damage.");
                        lines.Add("Sun Eater: 2 Seeds and 3 resources for +2 Thorns.");
                    }
                    else
                    {
                        lines.Add("Frenzied Bloom: +3 Attack and 2 HP of damage bypass.");
                        lines.Add("Furious Lashing: 1 HP to an enemy unit within 2 tiles; +1 Authority if it is removed.");
                        lines.Add("Propagation.");
                    }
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
            var parts = Regex.Split(text.Trim(), @"(?<=[.)])\s+(?=[A-Z][A-Za-z'\- ]{1,40}(?:\([^)]*\))?\s?:)|(?<=\)\.)\s+(?=[A-Z])");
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
                    return $"<color=#F2B83B>Thorns {p.BriaredFlowerThorns}/6" + (p.BriaredFlowerThorns == 0 ? " · FRENZIED BLOOM" : "") + "</color>";
                case "necromouser":
                    return $"<color=#F2B83B>Cauldron: {p.NecromouserCauldronDeadCount} Dead</color>";
                case "carnivorous_queen":
                {
                    int st = Mathf.Clamp(p.QueenStage, 1, 4);
                    string next = st < 4 ? $" (evolves at {CrittersGameEngine.QueenEvolveAt[st + 1]})" : " (fully evolved)";
                    return $"<color=#F2B83B>Voracity {p.QueenVoracity}/15 · Feeding {p.QueenFeeding}{next} · Stage {st}</color>";
                }
                case "ensnared":
                {
                    if (u.EnsnaredFromSeat < 0 || u.EnsnaredFromSeat >= _engine.Players.Count) return null;
                    var was = _engine.Players[u.EnsnaredFromSeat];
                    var wdef = was.Faction?.Units.FirstOrDefault(x => x.Id == u.EnsnaredFromUnitId);
                    return $"<color=#F2B83B>Was {was.DisplayName}'s {wdef?.Name ?? "unit"}</color>";
                }
                case "faust": return "<color=#D2462F>Binding: 2 Purged on Purgatory in your End phase · Unbound: lose 3 Gold</color>";
                case "the_midian": return "<color=#D2462F>Binding: lose 2 Authority each End phase · Unbound: roll a die</color>";
                case "serpentine_sovereign":
                    return "<color=#D2462F>Binding: lose 2 Authority each turn · Unbound: lose 2 Gold or 3 resources" +
                           (p.RoyalDecreeArmed ? $" · Royal Decree on {p.RoyalDecreeTile}" : "") + "</color>";
                case "lord_of_war": return "<color=#D2462F>Binding: no enemy pieces on its tile in your End phase · Unbound: 1 HP to two of your units</color>";
                case "horned_beast": return "<color=#D2462F>Binding: 2 Gold, 1 Hand card, 1 Authority, 1 Purged each End phase, and 3 Summoning Circles · Unbound: lose 1 Main action</color>";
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
                    Meter("Thirst for Glory", p.CurlyTailThirstForGlory, new[] {
                        "no bonus", "Curly Tail +1 Attack", "he and Warband moving with him may move 1 extra tile",
                        "Curly Tail +1 Defense and Taunt", "once per turn, one more battle with Curly Tail for free" });
                    Meter("Hunger (paid at the end of your Main phase)", p.CurlyTailHunger, new[] {
                        "draw 1 resource card", "discard 1 resource", "discard 2 resources", "discard 2 resources", "discard 2 resources and 1 Hand card" });
                    Meter("Momentum", p.CurlyTailMomentum, new[] {
                        "End phase: draw 1 resource card", "Pillage also draws 1 relic card", "+1 Attack; +1 Authority every time you win a battle",
                        "+1 maximum HP", "+1 Attack" });
                    if (ControlsSeat(u.OwnerPlayerIndex))
                    {
                        string[] pay = { "nothing (you draw 1 resource card)", "1 resource", "2 resources", "2 resources", "2 resources and 1 Hand card" };
                        int lvl = Mathf.Clamp(p.CurlyTailHunger, 0, 4);
                        int res = p.ResourcePile.Count;
                        sb.AppendLine($"\n<b>Hunger to pay this turn:</b> {pay[lvl]}. You have {res} resource card(s) and {p.RelicHand.Count} Hand card(s)." +
                                      (lvl >= 1 && res < (lvl == 1 ? 1 : 2) ? " <color=#E06060>You can't pay it all: you'll lose 1 Momentum and 1 Thirst for Glory.</color>" : ""));
                    }
                    break;
                }
                case "platy_pope":
                {
                    Meter("Platy-Pope Level", p.PlatyPopeLevel, new[] {
                        "Recruit places 1 Pilgrim", "Recruit also places 1 Crusader; gain Crusade",
                        "Crusaders +1 Attack", "Recruit places 2 more Crusaders; 2 Faith removes an enemy basic unit; Crusader moves go 2 tiles",
                        "Crucifixion (remove 1 Pilgrim for 1 Faith); Crusade removals score Authority", "once per turn, 5 Faith gives 1 Authority" });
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
                case TokenType.Gluttony: return "While a Millions unit is here, enemy units can't use a Move action to leave this tile.";
                case TokenType.Catapult: return "Its owner can launch up to 3 Millions (or the King) up to 3 tiles in a straight line, twice in total.";
                case TokenType.HolyRelic: return "During the Papacy's End phase, each Holy Relic Token gives 1 Faith.";
                case TokenType.SupplyLine: return "Linked War Parties and Supply Line Tokens let Curly Tail's units travel between them in one Move.";
                case TokenType.Coin: return "Tanukis on this tile hold the coin and carry it when they move.";
                case TokenType.Oil: return "Any tile with an Oil Token can take a Fire Tile (stream and ruin tiles too), so an Acorn Firestarter or the fire can light it. Fire Tiles here deal 1 extra HP. Enemies need two Main phase actions to leave this tile. Placed by a Squirrel (1 Charcoal) or by the Pyromaniac's Oil Spill (1 Charcoal, any tile, even with other factions' units).";
                case TokenType.InitiationRite: return "Canto Inferno removes it to summon a demon here.";
                case TokenType.Effigy: return "In the Goat player's Draw phase: Purge 1 Goat on this tile to gain 1 Gold or 1 Authority.";
                case TokenType.Snowfall1: return "Snowfall Level 1 (the smallest drift). Buildup raises it to Level 2; a Cascade sends it down the slope as an Avalanche.";
                case TokenType.Snowfall2: return "Snowfall Level 2 (a two-tier drift). Buildup raises it to Level 3.";
                case TokenType.Snowfall3: return "Snowfall Level 3 (the tallest, three-tier drift): ready to Cascade.";
            }
            return "";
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
            var units = _engine.Board.Values.SelectMany(t => t.Units).Where(u => u.OwnerPlayerIndex == p.PlayerIndex).ToList();
            foreach (var def in p.Faction.Units)
            {
                int onBoard = units.Count(u => u.Definition.Id == def.Id);
                sb.AppendLine($"{def.Name}: {Mathf.Max(0, def.SupplyCount - onBoard)} of {def.SupplyCount} in supply");
            }
            int bCap = RulebookDatabase.BuildingSupply(p.Faction.PrimaryBuilding);
            int bOn = _engine.Board.Values.Count(t => t.Building != null && t.Building.OwnerPlayerIndex == p.PlayerIndex);
            if (bCap > 0) sb.AppendLine($"{SplitWords(p.Faction.PrimaryBuilding.ToString())}: {Mathf.Max(0, bCap - bOn)} of {bCap} in supply");
            foreach (var kv in RulebookDatabase.TokenSupply(p.Faction.Id))
            {
                int on = _engine.Board.Values.Sum(t => t.Tokens.Count(x => x.Type == kv.Key && x.OwnerPlayerIndex == p.PlayerIndex));
                sb.AppendLine($"{SplitWords(kv.Key.ToString())} Tokens: {Mathf.Max(0, kv.Value - on)} of {kv.Value} in supply");
            }
            foreach (var kv in RulebookDatabase.FactionTileSupply(p.Faction.Id))
            {
                if (kv.Key == "Fallen Leaves")
                {
                    int left = p.FallenLeavesStack.Count;
                    bool owner = _mpManager.IsOnline ? p.PlayerIndex == _mpManager.LocalSeat : p.PlayerIndex == _engine.CurrentTurnPlayerIndex;
                    sb.AppendLine(owner
                        ? $"Fallen Leaves tiles: {left} of {kv.Value} in supply ({p.FallenLeavesStack.Count(x => !x)} Prank, {p.FallenLeavesStack.Count(x => x)} Trap)"
                        : $"Fallen Leaves tiles: {left} of {kv.Value} in supply");
                    continue;
                }
                FactionOverlayTileType[] kinds = kv.Key == "Miasma" ? new[] { FactionOverlayTileType.Miasma_Hidden, FactionOverlayTileType.Miasma_Revealed }
                    : kv.Key == "Fire" ? new[] { FactionOverlayTileType.Fire } : new[] { FactionOverlayTileType.CapybaraStream };
                int onBoard = _engine.Board.Values.Count(t => kinds.Contains(t.Overlay) && t.OverlayOwnerPlayerIndex == p.PlayerIndex);
                sb.AppendLine($"{kv.Key} tiles: {Mathf.Max(0, kv.Value - onBoard)} of {kv.Value} in supply");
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

            if (ControlsSeat(seat))
            {
                _setupBannerText.text =
                    $"<size=20><b>{p.DisplayName}, place your {what}</b></size>\n" +
                    $"{_engine.CurrentSetupInstructions}\n" +
                    $"Placed: <b>{_engine.SetupPicks.Count} of {need}</b>. {pickNote}\n" +
                    $"<size=14>Setup order: {order}</size>";
                _boardRenderer.SetHighlights(_engine.LegalSetupTiles(), new Color(0.30f, 0.85f, 0.35f, 1f), _engine.SetupPicks, Palette.AuthorityGold);
            }
            else
            {
                _setupBannerText.text =
                    $"<size=20><b>{p.DisplayName} is placing their {what}</b></size>\n" +
                    $"{_engine.CurrentSetupInstructions}\n<size=14>Setup order (reverse turn order): {order}</size>";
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
