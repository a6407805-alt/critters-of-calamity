using UnityEngine;
using System.Linq;
using UnityEngine.UIElements;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>
    /// The faction board, sliding in from the left: the faction's own tracks (meters and counters), its faction
    /// actions with when they can be used, and its supply. The text comes from the engine and the HUD's existing
    /// rulebook-based summaries, so nothing here restates a rule.
    /// </summary>
    internal class FactionBoardScreen
    {
        readonly ToolkitUI _ui;
        readonly VisualElement _panel;
        readonly VisualElement _tracks, _actions, _supply;
        readonly Label _title, _authority;
        readonly FactionCrest _crest;

        public bool IsOpen { get; private set; }

        public FactionBoardScreen(ToolkitUI ui, VisualElement root)
        {
            _ui = ui;
            _panel = root.Q("faction-board");
            _tracks = root.Q("board-tracks");
            _actions = root.Q("board-actions");
            _supply = root.Q("board-supply");
            _title = root.Q<Label>("board-faction");
            _authority = root.Q<Label>("board-authority");
            _crest = new FactionCrest();
            _crest.SetSize("lg");
            root.Q("board-crest").Add(_crest);
            root.Q<Button>("board-close").clicked += Close;
        }

        /// <summary>Another player's board (from the top bar's portrait strip); -1 is your own.</summary>
        int _seat = -1;

        public void Toggle() { if (IsOpen && _seat < 0) Close(); else { _seat = -1; Open(); } }

        /// <summary>Opens another player's faction board (or closes it when it's already showing).</summary>
        public void OpenFor(int seat)
        {
            if (IsOpen && _seat == seat) { Close(); return; }
            _seat = seat;
            Open();
        }

        public void Open()
        {
            IsOpen = true;
            _panel.AddToClassList("is-open");
            var e = _ui.Engine;
            if (e != null && e.Players.Count > 0)
            {
                var p = e.Players[UnityEngine.Mathf.Clamp(_seat >= 0 ? _seat : _ui.Viewer, 0, e.Players.Count - 1)];
                if (p.Faction != null) Refresh(e, p);
            }
        }

        public void Close()
        {
            IsOpen = false;
            _seat = -1;
            _panel.RemoveFromClassList("is-open");
        }

        public void Refresh(CrittersGameEngine e, PlayerState p)
        {
            if (_seat >= 0 && _seat < e.Players.Count && e.Players[_seat].Faction != null) p = e.Players[_seat];
            _crest.SetFaction(p.Faction);
            _title.text = p.Faction.Name;
            _authority.text = $"{p.Authority} / {AuthorityTrack.Goal} Authority";

            Fill(_ui, e, p, _tracks, _actions, _supply);
        }

        /// <summary>Fills the three blocks of a faction sheet (also used by the faction book's "Your faction" tab).</summary>
        internal static void Fill(ToolkitUI ui, CrittersGameEngine e, PlayerState p, VisualElement tracks, VisualElement actions, VisualElement supply)
        {
            var _ui = ui; var _tracks = tracks; var _actions = actions; var _supply = supply;
            // tracks: the HUD's meter summary ("Name: value | Name: value")
            _tracks.Clear();
            string meters = Strip(_ui.Hud.ToolkitMeterSummary(p) ?? "");
            foreach (var part in meters.Split('|', '\n').Select(s => s.Trim()).Where(s => s.Length > 0))
            {
                var row = Ui.El("track-row");
                int colon = part.IndexOf(':');
                row.Add(Ui.Text(colon > 0 ? part.Substring(0, colon) : part, "track-row__name"));
                if (colon > 0)
                {
                    string value = part.Substring(colon + 1).Trim();
                    bool stacked = value.Length > 14;
                    row.EnableInClassList("is-stacked", stacked);
                    row.Add(stacked ? Ui.Text(value, "track-row__value") : Ui.Text(value, "track-row__value", "t-number"));
                }
                _tracks.Add(row);
            }
            if (_tracks.childCount == 0) _tracks.Add(Ui.Text("This faction has no extra tracks.", "supply-row"));

            // faction actions
            _actions.Clear();
            foreach (var a in e.GetFactionAbilities(p).Where(a => !a.IsGeneral && a.Id != "frozen_harbor"))   // the Harbor is a building craft
            {
                var row = Ui.El("action-row", a.Available ? "is-available" : "");
                if (p.Faction != null)
                {
                    // the faction's own color: a solid stripe down the left and a faint wash behind the text
                    var fc = p.Faction.AccentColor;
                    row.style.borderLeftWidth = 5f;
                    row.style.borderLeftColor = fc;
                    row.style.backgroundColor = new Color(fc.r * 0.35f, fc.g * 0.35f, fc.b * 0.35f, a.Available ? 0.85f : 0.45f);
                }
                var head = Ui.El("action-row__head");
                head.Add(Ui.Text(a.Name, "action-row__name", "t-strong"));
                string when = Ui.PhaseName(a.Phase) + (a.Phase2.HasValue ? " or " + Ui.PhaseName(a.Phase2.Value) : "") + " phase" +
                              " · " + CrittersTabletopHUD.AbilityActionCost(a.Summary);
                head.Add(Ui.Text(when, "action-row__phase"));
                row.Add(head);
                row.Add(Ui.Text(a.Summary, "action-row__summary"));
                if (!a.Available && !string.IsNullOrEmpty(a.Blocked)) row.Add(Ui.Text(a.Blocked, "action-row__blocked"));
                _actions.Add(row);
            }
            if (_actions.childCount == 0) _actions.Add(Ui.Text("No faction actions.", "supply-row"));

            // supply
            _supply.Clear();
            foreach (var line in Strip(_ui.Hud.ToolkitSupply(p) ?? "").Replace("\r", "").Split('\n').Where(l => l.Trim().Length > 0))
                _supply.Add(Ui.Text(line.Trim(), "supply-row"));
        }


        /// <summary>The HUD's summaries carry uGUI rich-text tags; the toolkit labels show plain text.</summary>
        static string Strip(string s) => System.Text.RegularExpressions.Regex.Replace(s, "<.*?>", "");
    }
}
