using System.Collections;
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
    /// The screen layout around the board:
    ///   left column  - the Turn Guide (what you can do right now)
    ///   right column - your Objective (how your faction wins) above the Activity panel (everything that has happened,
    ///                  plus the selected tile), and the red End Turn button in the bottom-right corner
    ///   bottom       - resources, with the hand (crafted cards included) standing above them
    ///   above the bottom-left - short red warnings when an action isn't allowed, with the reason
    /// </summary>
    public partial class CrittersTabletopHUD
    {
        private RectTransform _objectivePanel, _activityPanelRt;
        private Text _objectiveTitle, _objectiveText, _activityTitle, _selectedHexHeader;
        private Button _objectiveDetailsBtn, _objectiveMinBtn, _activityMinBtn, _endTurnButton;
        private bool _objectiveMinimized, _objectiveDetails, _activityMin = true;   // the Activity panel starts minimized
        private Text _toastText;
        private RectTransform _metersRoot;
        private bool _viewerHasMeters;
        private readonly List<MeterRow> _meterRows = new List<MeterRow>();

        private struct MeterInfo
        {
            public string Name, Note; public int Value, Max;
            public MeterInfo(string name, int value, int max, string note = null) { Name = name; Value = value; Max = max; Note = note; }
        }

        private class MeterRow { public RectTransform Root, Fill; public Text Label, Value, Note; }

        /// <summary>The faction's meters (values that rise and fall between a floor and a cap). Empty if it has none.</summary>
        private List<MeterInfo> FactionMeters(PlayerState p)
        {
            var m = new List<MeterInfo>();
            if (p == null || p.Faction == null) return m;
            switch (p.Faction.Id)
            {
                case FactionId.CurlyTail:
                    m.Add(new MeterInfo("Thirst for Glory", p.CurlyTailThirstForGlory, 4));
                    m.Add(new MeterInfo("Hunger", p.CurlyTailHunger, 4, "At the end of your Main phase Curly Tail eats 1 resource at Levels 1 and 2, and 2 at Levels 3 and 4. If he can't be fed, Hunger drops to 0."));
                    m.Add(new MeterInfo("Momentum", p.CurlyTailMomentum, 4));
                    break;
                case FactionId.PlatypusPapacy:
                    m.Add(new MeterInfo("Faith", p.PlatypusFaith, 5, "Anything above 5 is lost, so spend it."));
                    m.Add(new MeterInfo("Platy-Pope Level", p.PlatyPopeLevel, 5,
                        p.CrusadeTurnsRemaining > 0 ? $"Crusade: {p.CrusadeTurnsRemaining} turn{(p.CrusadeTurnsRemaining == 1 ? "" : "s")} left." : null));
                    break;
                case FactionId.BriaredFlower:
                {
                    var briars = _engine.BriarsOf(p);
                    if (briars.Count == 0) m.Add(new MeterInfo("Thorns", 0, 6, "The Blooming Briar isn't on the board."));
                    for (int bi = 0; bi < briars.Count; bi++)
                        m.Add(new MeterInfo(briars.Count > 1 ? $"Briar {bi + 1} Thorns" : "Thorns", briars[bi].Thorns, 6,
                            briars[bi].Thorns == 0 ? "Frenzied Bloom is active." : "Thorned Body."));
                    m.Add(new MeterInfo("Thorn Seeds in supply", _engine.TokenSupplyLeft(p, TokenType.ThornSeed), 6));
                }
                    break;
                case FactionId.CarnivorousQueen:
                    m.Add(new MeterInfo("Stage", p.QueenStage, CrittersGameEngine.QueenTopStage, CrittersGameEngine.QueenStageNames[p.QueenStage]));
                    m.Add(new MeterInfo("Feeding", p.QueenFeeding, CrittersGameEngine.QueenFeedingMax,
                        p.QueenStage < CrittersGameEngine.QueenTopStage ? $"Evolves at {CrittersGameEngine.QueenEvolveAt[p.QueenStage + 1]}." : "Fully evolved."));
                    m.Add(new MeterInfo("Voracity", p.QueenVoracity, CrittersGameEngine.QueenVoracityMax));
                    break;
            }
            return m;
        }

        /// <summary>Fills one bar per meter; bars are made once and then only resized.</summary>
        private void RefreshMeterBars(PlayerState p)
        {
            var meters = FactionMeters(p);
            const float rowH = 78f;
            while (_meterRows.Count < meters.Count)
            {
                int i = _meterRows.Count;
                var row = new MeterRow();
                row.Root = new GameObject("Meter" + i, typeof(RectTransform)).GetComponent<RectTransform>();
                row.Root.SetParent(_metersRoot, false);
                row.Root.anchorMin = new Vector2(0f, 1f); row.Root.anchorMax = new Vector2(1f, 1f); row.Root.pivot = new Vector2(0.5f, 1f);
                row.Root.anchoredPosition = new Vector2(0f, -i * rowH); row.Root.sizeDelta = new Vector2(0f, rowH);
                row.Label = CreateText(row.Root, "Name", "", 15, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0.7f, 1f), new Vector2(0f, -24f), Vector2.zero, RuinTheme.Parchment);
                row.Label.font = RuinTheme.Bold;
                row.Value = CreateText(row.Root, "Value", "", 15, TextAnchor.MiddleRight, new Vector2(0.7f, 1f), new Vector2(1f, 1f), new Vector2(0f, -24f), Vector2.zero, RuinTheme.Bronze);
                row.Value.font = RuinTheme.Bold;
                var bar = new GameObject("Bar", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                bar.SetParent(row.Root, false);
                bar.anchorMin = new Vector2(0f, 1f); bar.anchorMax = new Vector2(1f, 1f); bar.pivot = new Vector2(0.5f, 1f);
                bar.anchoredPosition = new Vector2(0f, -28f); bar.sizeDelta = new Vector2(0f, 14f);
                var bimg = bar.GetComponent<Image>(); bimg.color = Palette.FromHex("#0E1A0F"); bimg.raycastTarget = false;
                row.Fill = new GameObject("Fill", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                row.Fill.SetParent(bar, false);
                row.Fill.anchorMin = Vector2.zero; row.Fill.anchorMax = new Vector2(0f, 1f);
                row.Fill.offsetMin = new Vector2(2f, 2f); row.Fill.offsetMax = new Vector2(-2f, -2f);
                var fimg = row.Fill.GetComponent<Image>(); fimg.color = Palette.FromHex("#E2B44A"); fimg.raycastTarget = false;
                row.Note = CreateText(row.Root, "Note", "", 12, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -rowH + 4f), new Vector2(0f, -46f), RuinTheme.Muted);
                _meterRows.Add(row);
            }
            for (int i = 0; i < _meterRows.Count; i++)
            {
                var row = _meterRows[i];
                bool on = i < meters.Count;
                row.Root.gameObject.SetActive(on);
                if (!on) continue;
                var mi = meters[i];
                row.Label.text = mi.Name;
                row.Value.text = $"{mi.Value} / {mi.Max}";
                row.Fill.anchorMax = new Vector2(mi.Max > 0 ? Mathf.Clamp01((float)mi.Value / mi.Max) : 0f, 1f);
                row.Note.text = mi.Note ?? "";
            }
        }
        private Coroutine _toastRoutine;
        private int _shownLogTotal = -1;

        private const float RightColLeft = 0.795f, RightColRight = 0.995f, RightColTop = 0.905f;   // below the UI Toolkit top bar (88px of 1080), which takes clicks over it

        private void BuildRightColumn(Transform canvas)
        {
            // OBJECTIVE
            _objectivePanel = CreatePanel(canvas, "ObjectivePanel", new Vector2(RightColLeft, 0.60f), new Vector2(RightColRight, RightColTop),
                new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero, Palette.UIPanelDark);
            RuinTheme.MakeWindow(_objectivePanel, moss: false, draggable: false);
            _objectiveTitle = CreateText(_objectivePanel, "Title", "Objective", 15, TextAnchor.MiddleLeft,
                new Vector2(0.05f, 1f), new Vector2(0.60f, 1f), new Vector2(0f, -48f), new Vector2(0f, -18f), RuinTheme.Bronze);
            _objectiveTitle.font = RuinTheme.Heading;
            _objectiveDetailsBtn = CreateButton(_objectivePanel, "BtnDetails", "Meters", new Vector2(0.60f, 1f), new Vector2(0.80f, 1f),
                Palette.UIPanelMid, () => { _objectiveDetails = !_objectiveDetails; RefreshRightColumn(); });
            Pin(_objectiveDetailsBtn, -46f, -20f);
            _objectiveMinBtn = CreateButton(_objectivePanel, "BtnMin", "Hide", new Vector2(0.81f, 1f), new Vector2(0.96f, 1f),
                Palette.UIPanelMid, () => { _objectiveMinimized = !_objectiveMinimized; ApplyRightColumnLayout(); RefreshRightColumn(); });
            Pin(_objectiveMinBtn, -46f, -20f);
            _objectiveText = CreateScrollingText(_objectivePanel, "ObjectiveText", new Vector2(0.04f, 0.03f), new Vector2(0.96f, 1f), 15, RuinTheme.Parchment);
            ((RectTransform)_objectiveText.transform.parent).offsetMax = new Vector2(0f, -52f);
            ((RectTransform)_objectiveText.transform.parent).offsetMin = new Vector2(0f, 10f);   // clear of the carved frame
            _metersRoot = new GameObject("MetersView", typeof(RectTransform)).GetComponent<RectTransform>();
            _metersRoot.SetParent(_objectivePanel, false);
            _metersRoot.anchorMin = new Vector2(0.06f, 0.03f); _metersRoot.anchorMax = new Vector2(0.94f, 1f);
            _metersRoot.offsetMin = Vector2.zero; _metersRoot.offsetMax = new Vector2(0f, -56f);

            // ACTIVITY (the log, battles included, and the selected tile)
            _activityPanelRt = CreatePanel(canvas, "ActivityPanel", new Vector2(RightColLeft, 0.125f), new Vector2(RightColRight, 0.592f),
                new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero, Palette.UIPanelDark);
            RuinTheme.MakeWindow(_activityPanelRt, moss: false, draggable: false);
            _activityPanel = _activityPanelRt.gameObject;
            _activityTitle = CreateText(_activityPanelRt, "Title", "Activity", 15, TextAnchor.MiddleLeft,
                new Vector2(0.05f, 1f), new Vector2(0.78f, 1f), new Vector2(0f, -48f), new Vector2(0f, -18f), RuinTheme.Bronze);
            _activityTitle.font = RuinTheme.Heading;
            _activityMinBtn = CreateButton(_activityPanelRt, "BtnMin", "Hide", new Vector2(0.81f, 1f), new Vector2(0.96f, 1f),
                Palette.UIPanelMid, () => { _activityMin = !_activityMin; ApplyRightColumnLayout(); FitObjectiveToText(); });
            Pin(_activityMinBtn, -46f, -20f);
            _selectedHexHeader = CreateText(_activityPanelRt, "TileHeader", "", 13, TextAnchor.MiddleLeft,
                new Vector2(0.05f, 1f), new Vector2(0.95f, 1f), new Vector2(0f, -72f), new Vector2(0f, -50f), RuinTheme.Bronze);
            _selectedHexText = CreateText(_activityPanelRt, "SelectedTile", "", 13, TextAnchor.UpperLeft,
                new Vector2(0.05f, 0.55f), new Vector2(0.95f, 1f), new Vector2(0f, 0f), new Vector2(0f, -72f), RuinTheme.Parchment);
            _selectedHexText.resizeTextMinSize = 10;
            _gameLogText = CreateScrollingText(_activityPanelRt, "Log", new Vector2(0.03f, 0.03f), new Vector2(0.97f, 0.55f), 13, RuinTheme.Parchment);
            _gameLogText.lineSpacing = 1.05f;

            // END TURN: ember red, bottom-right corner
            _endTurnButton = CreateButton(canvas, "BtnEndTurn", "End Turn", new Vector2(0.835f, 0.014f), new Vector2(0.995f, 0.113f),
                Palette.UIEmber, OnEndTurnClicked);
            var etl = _endTurnButton.GetComponentInChildren<Text>();
            etl.font = RuinTheme.Heading;
            SetFontSize(etl, 22);

            ApplyRightColumnLayout();
            _objectivePanel.gameObject.SetActive(false);
            _activityPanel.SetActive(false);
            _endTurnButton.gameObject.SetActive(false);
        }

        /// <summary>Pins a button to its parent's top edge at a fixed height (anchors already set across the width).</summary>
        private static void Pin(Button b, float bottom, float top)
        {
            var rt = (RectTransform)b.transform;
            rt.offsetMin = new Vector2(rt.offsetMin.x, bottom);
            rt.offsetMax = new Vector2(rt.offsetMax.x, top);
        }

        /// <summary>Splits a paragraph into its sentences (for the Objective's bullet points).</summary>
        private static System.Collections.Generic.IEnumerable<string> Sentences(string text) =>
            System.Text.RegularExpressions.Regex.Split(text ?? "", @"(?<=[.!?])\s+(?=[A-Z(])").Where(x => x.Trim().Length > 0).Select(x => x.Trim());

        private void ApplyRightColumnLayout()
        {
            if (_objectivePanel == null) return;
            const float header = 0.06f;   // tall enough that the title sits clear of the carved frame
            // the Objective grows to fit its text (so nothing is cut off), down to a floor that keeps room for the
            // Activity panel (or, with Activity hidden, the faction counters above End Turn)
            float floor = _activityMin ? 0.40f : 0.48f;
            float objBottom = _objectiveMinimized ? RightColTop - header : Mathf.Clamp(_objectiveWantBottom, floor, 0.60f);
            _objectivePanel.anchorMin = new Vector2(RightColLeft, objBottom);
            _objectivePanel.anchorMax = new Vector2(RightColRight, RightColTop);
            _objectiveText.transform.parent.gameObject.SetActive(!_objectiveMinimized && !_objectiveDetails);
            _metersRoot.gameObject.SetActive(!_objectiveMinimized && _objectiveDetails);
            _objectiveDetailsBtn.gameObject.SetActive(!_objectiveMinimized && _viewerHasMeters);
            _objectiveMinBtn.GetComponentInChildren<Text>().text = _objectiveMinimized ? "Show" : "Hide";

            float actTop = objBottom - 0.008f;
            // opened from the menu button it stops above the faction counters and the phase buttons, which sit under it
            float actBottom = _activityMin ? actTop - header : (ToolkitOn ? 0.325f : 0.125f);
            _activityPanelRt.anchorMin = new Vector2(RightColLeft, actBottom);
            _activityPanelRt.anchorMax = new Vector2(RightColRight, actTop);
            _selectedHexHeader.gameObject.SetActive(!_activityMin);
            _selectedHexText.gameObject.SetActive(!_activityMin);
            _gameLogText.transform.parent.gameObject.SetActive(!_activityMin);
            _activityMinBtn.GetComponentInChildren<Text>().text = _activityMin ? "Show" : "Hide";
            if (_activityPanel != null && _engine != null && _engine.Players.Count > 0 && !_engine.IsPreGame) _activityPanel.SetActive(!_activityMin);
            foreach (var rt in new[] { _objectivePanel, _activityPanelRt }) { rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }
        }

        private float _objectiveWantBottom = 0.60f;

        /// <summary>Works out how tall the Objective panel has to be to show all of its text, then relays the column.</summary>
        private void FitObjectiveToText()
        {
            var cv = _objectivePanel.GetComponentInParent<Canvas>();
            var canvasRt = cv != null ? cv.rootCanvas.transform as RectTransform : null;
            float canvasH = canvasRt != null ? canvasRt.rect.height : 0f;
            float want = 0.60f;
            if (canvasH > 1f && !_objectiveDetails)
            {
                var viewRt = (RectTransform)_objectiveText.transform.parent;
                float width = viewRt.rect.width - 16f;   // the text's side insets
                if (width > 10f)
                {
                    // shrink the type a step at a time until all of it fits above the floor
                    float floor = _activityMin ? 0.40f : 0.48f;
                    int full = 15 + FontBump, smallest = 12 + FontBump;
                    for (int size = full; size >= smallest; size--)
                    {
                        _objectiveText.fontSize = size;
                        var settings = _objectiveText.GetGenerationSettings(new Vector2(width, 0f));
                        float textH = _objectiveText.cachedTextGeneratorForLayout.GetPreferredHeight(_objectiveText.text, settings) / _objectiveText.pixelsPerUnit;
                        float panelH = textH * 1.04f + 52f + 34f;   // header above, carved frame below, a little slack
                        want = RightColTop - panelH / canvasH;
                        if (want >= floor) break;
                    }
                }
            }
            if (Mathf.Abs(want - _objectiveWantBottom) > 0.002f) { _objectiveWantBottom = want; ApplyRightColumnLayout(); }
        }

        /// <summary>Objective (or meters), the selected tile, and the log.</summary>
        private void RefreshRightColumn()
        {
            if (_objectivePanel == null || _engine == null || _engine.Players.Count == 0) return;
            bool inGame = !_engine.IsPreGame;
            _objectivePanel.gameObject.SetActive(inGame);
            _activityPanel.SetActive(inGame && !_activityMin);   // opened from the top bar's menu button
            if (!inGame) { _endTurnButton.gameObject.SetActive(false); return; }

            int viewSeat = Mathf.Clamp(_mpManager.ViewingSeat, 0, _engine.Players.Count - 1);
            var viewer = _engine.Players[viewSeat];
            if (viewer.Faction == null) return;

            // Meters: only factions with a meter get the tab
            bool hasMeters = FactionMeters(viewer).Count > 0;
            if (hasMeters != _viewerHasMeters || (!hasMeters && _objectiveDetails))
            {
                _viewerHasMeters = hasMeters;
                if (!hasMeters) _objectiveDetails = false;
                ApplyRightColumnLayout();
            }
            if (_objectiveDetails) RefreshMeterBars(viewer);

            // Objective
            _objectiveTitle.text = _objectiveDetails ? "Meters" : "Objective";
            _objectiveDetailsBtn.GetComponentInChildren<Text>().text = _objectiveDetails ? "Objective" : "Meters";
            var guide = FactionGuides.For(viewer.Faction.Id);
            var sb = new StringBuilder();
            sb.AppendLine($"<b>{viewer.Faction.Name}</b>  <color=#C9A85C>{viewer.Authority} of 30 Authority</color>");
            sb.AppendLine();
            if (guide != null)
            {
                // bullet points, one per sentence, so each way to score stands on its own
                sb.AppendLine("<b>How you win</b>");
                foreach (var line in Sentences(guide.Objective)) sb.AppendLine($"• {line}");
                sb.AppendLine();
                sb.AppendLine("<b>How it fits together</b>");
                foreach (var line in Sentences(guide.Engine)) sb.AppendLine($"• {line}");
            }
            _objectiveText.text = sb.ToString().TrimEnd();
            FitObjectiveToText();

            // End Turn: only for the player whose turn it is (on this screen)
            bool myTurn = !_mpManager.OneSeat || _mpManager.MySeat == _engine.CurrentTurnPlayerIndex;
            _endTurnButton.gameObject.SetActive(myTurn && _engine.CurrentPhase != TurnPhase.GameOver);
            _endTurnButton.interactable = !_engine.IsChoicePending && !_engine.IsBattlePending;

            // Log: newest at the bottom, scrolled down when something new happens
            if (_engine.GameLog.Count > 0)
            {
                var lines = _engine.GameLog.Skip(Mathf.Max(0, _engine.GameLog.Count - 80)).Select(FormatLogLine);
                _gameLogText.text = string.Join("\n", lines);
                int total = _engine.GameLog.Count + _engine.TurnNumber * 1000;
                if (total != _shownLogTotal)
                {
                    _shownLogTotal = total;
                    var scroll = _gameLogText.GetComponentInParent<ScrollRect>();
                    if (scroll != null) StartCoroutine(ScrollToBottom(scroll));
                }
            }

            // Selected tile sits above the log; without one, the log gets the whole panel
            bool hasTile = _boardRenderer.SelectedCoord.HasValue && _engine.Board.ContainsKey(_boardRenderer.SelectedCoord.Value);
            _selectedHexHeader.text = hasTile ? $"Selected tile {_boardRenderer.SelectedCoord.Value}" : "";
            var logView = (RectTransform)_gameLogText.transform.parent;
            logView.anchorMax = new Vector2(0.97f, hasTile ? 0.55f : 1f);
            logView.offsetMax = new Vector2(0f, hasTile ? 0f : -42f);
            logView.offsetMin = new Vector2(0f, 12f);   // keep the last line clear of the carved frame
            _selectedHexText.gameObject.SetActive(hasTile && !_activityMin);
            _selectedHexHeader.gameObject.SetActive(hasTile && !_activityMin);
        }

        private IEnumerator ScrollToBottom(ScrollRect scroll)
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 0f;
        }

        /// <summary>One log line for the Activity panel: turn number in grey, refusals in ember, wins and Authority picked out.</summary>
        private static string FormatLogLine(string raw)
        {
            var m = Regex.Match(raw, @"^\[T(\d+)\] (.*)$");
            string turn = m.Success ? m.Groups[1].Value : "";
            string text = m.Success ? m.Groups[2].Value : raw;
            if (text.StartsWith("Not allowed: "))
                text = $"<color=#E0806A>Not allowed: {text.Substring(13)}</color>";
            else if (text.StartsWith("[You] "))
                text = $"<color=#E0806A>{text.Substring(6)}</color>";
            else if (text.StartsWith("VICTORY"))
                text = $"<color=#F2B83B><b>{text}</b></color>";
            else
            {
                var a = Regex.Match(text, @"^(.+?) gained \+(\d+) Authority \((.+)\) -> Total: (\d+)/(\d+)\.?$");
                if (a.Success)
                    text = $"{a.Groups[1].Value} <color=#C9A85C><b>+{a.Groups[2].Value} Authority</b></color> ({a.Groups[3].Value}), now {a.Groups[4].Value}.";
            }
            return turn.Length > 0 ? $"<size=11><color=#8C7C62>T{turn}</color></size>  {text}" : text;
        }

        // ------------------------------------------------------------------
        // END TURN
        // ------------------------------------------------------------------

        private void OnEndTurnClicked()
        {
            if (_engine == null || _engine.Players.Count == 0) return;
            string left = WhatsLeftThisTurn();
            System.Action go = () =>
            {
                CancelTileAction();
                _guideExpanded = null;
                _mpManager.Submit(GameCommand.Make(GameCommandType.EndTurn));
            };
            if (_engine.AllAtOnce)
            {
                // All At Once: in Excavation and Preparation this finishes both; in Strategy it passes for the round
                var e = _engine;
                bool maneuver = e.AaoStep == CrittersGameEngine.AllAtOnceStep.Maneuver;
                if (e.AaoStep == CrittersGameEngine.AllAtOnceStep.Battle) return;   // the Battle phase runs on its own choices
                int exc = (e.UsedFactionCraftThisTurn ? 0 : 1) + (e.UsedAssembleThisTurn ? 0 : 1) + (e.UsedDisassembleThisTurn ? 0 : 1);
                int moves = e.MainPhaseActionsRemaining, abil = e.AaoAbilitiesLeft(e.CurrentTurnPlayerIndex);
                string warn = maneuver
                    ? (moves > 0 || abil > 0 ? $"Passing gives up your {moves} movement{(moves == 1 ? "" : "s")} and {abil} abilit{(abil == 1 ? "y" : "ies")} for the rest of this round." +
                                               (e.AaoTideSeat < 0 ? " You'd take the Tide marker (you pick the order of the battles)." : "") : null)
                    : e.AaoStep == CrittersGameEngine.AllAtOnceStep.Develop && e.CurrentPhase != TurnPhase.MainPhase && (exc > 0 || e.AaoCanRecruit || e.CurrentPhase == TurnPhase.DrawPhase)
                        ? (e.CurrentPhase == TurnPhase.DrawPhase ? "This skips the rest of your Excavation phase and your whole Preparation phase (Recruit, Craft, Assemble, Disassemble)." :
                           (e.AaoCanRecruit ? "You haven't recruited yet this turn. " : "") + (exc > 0 ? $"You still have {exc} of 3 Preparation crafts (Craft, Assemble, Disassemble). " : "") +
                           "You move later, one go at a time.")
                        : null;
                if (warn != null) ShowConfirm(maneuver ? "Pass for the round?" : "Finish preparing?", warn, go, maneuver ? "Pass" : "Finish", "Keep playing");
                else go();
                return;
            }
            if (left != null) ShowConfirm("End your turn?", left + "\n\nEnd the turn anyway?", go, "End turn", "Keep playing");
            else go();
        }

        /// <summary>A sentence about the actions still unused this turn, or null when there's nothing left worth warning about.</summary>
        private string WhatsLeftThisTurn()
        {
            var e = _engine;
            int exc = (e.UsedUnearthThisTurn ? 0 : 1) + (e.UsedFactionCraftThisTurn ? 0 : 1) + (e.UsedAssembleThisTurn ? 0 : 1) + (e.UsedDisassembleThisTurn ? 0 : 1);
            switch (e.CurrentPhase)
            {
                case TurnPhase.DrawPhase:
                    return "You haven't taken your Excavation actions (Unearth, Craft, Assemble, Disassemble) or your 3 Main phase actions yet.";
                case TurnPhase.ExcavationPhase:
                    return exc > 0
                        ? $"You still have {exc} of 4 Excavation actions and all 3 Main phase actions (Move, Battle, Loot, Recruit)."
                        : "You still have all 3 Main phase actions (Move, Battle, Loot, Recruit).";
                case TurnPhase.MainPhase:
                    return e.MainPhaseActionsRemaining > 0
                        ? $"You still have {e.MainPhaseActionsRemaining} Main phase action{(e.MainPhaseActionsRemaining == 1 ? "" : "s")} (Move, Battle, Loot, Recruit)."
                        : null;
            }
            return null;
        }

        // ------------------------------------------------------------------
        // WARNINGS: a short ember line above the bottom-left corner
        // ------------------------------------------------------------------

        private void BuildToast(Transform canvas)
        {
            _toastText = CreateText(canvas, "IllegalToast", "", 13, TextAnchor.LowerLeft,
                new Vector2(0.006f, 0.064f), new Vector2(0.55f, 0.106f), Vector2.zero, Vector2.zero, RuinTheme.EmberText);
            _toastText.raycastTarget = false;
            var sh = _toastText.gameObject.AddComponent<Outline>();
            sh.effectColor = new Color(0.1f, 0.05f, 0.02f, 0.9f); sh.effectDistance = new Vector2(1f, -1f);
            _toastText.gameObject.SetActive(false);
        }

        /// <summary>Shows why something wasn't allowed for a few seconds (it also stays in the Activity log).</summary>
        private void ShowToast(string message)
        {
            if (_toastText == null || string.IsNullOrEmpty(message)) return;
            if (_toastRoutine != null) StopCoroutine(_toastRoutine);
            _toastRoutine = StartCoroutine(ToastRoutine(message));
        }

        private IEnumerator ToastRoutine(string message)
        {
            _toastText.text = message;
            _toastText.gameObject.SetActive(true);
            _toastText.transform.SetAsLastSibling();
            var c = RuinTheme.EmberText;
            for (float t = 0f; t < 4.5f; t += Time.unscaledDeltaTime)
            {
                c.a = t < 3.5f ? 1f : Mathf.Clamp01(1f - (t - 3.5f));
                _toastText.color = c;
                yield return null;
            }
            _toastText.gameObject.SetActive(false);
            _toastRoutine = null;
        }

        /// <summary>"you already moved" -> "You already moved"</summary>
        private static string Sentence(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            s = s.Trim();
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }
    }
}
