using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>
    /// The victory track: Authority from 0 to 30 (the rulebook's win condition), with a marker in each player's faction
    /// color. The viewing player's marker is raised; markers on the same space stack.
    /// </summary>
    [UxmlElement]
    public partial class AuthorityTrack : VisualElement
    {
        public const int Goal = 30;
        readonly VisualElement _markers;
        readonly Label _value;
        readonly Label _tip;     // "Faction: 12 Authority", under the marker the mouse is over
        string _tipPos;

        public AuthorityTrack()
        {
            AddToClassList("authority-track");
            var bar = Ui.El("authority-track__bar");
            for (int i = 0; i <= Goal; i += 5)
            {
                var tick = Ui.El("authority-track__tick", "track-pos--" + i);
                tick.Add(Ui.Text(i.ToString(), "authority-track__tick-label", "t-number"));
                bar.Add(tick);
            }
            _markers = Ui.El("authority-track__markers");
            bar.Add(_markers);
            _tip = Ui.Text("", "track-tip", "is-hidden");
            _tip.pickingMode = PickingMode.Ignore;
            bar.Add(_tip);
            var head = Ui.El("authority-track__head");
            head.Add(Ui.El("authority-track__icon"));
            _value = Ui.Text("0/30", "authority-track__value", "t-number");
            head.Add(_value);
            Add(head);
            Add(bar);
        }

        public struct Entry
        {
            public FactionDef Faction;
            public int Authority;
            public bool IsViewer;
            public string PlayerName;
        }

        public void Bind(IList<Entry> entries)
        {
            _markers.Clear();
            var stack = new Dictionary<int, int>();
            int mine = 0;
            foreach (var e in entries)
            {
                int pos = Mathf.Clamp(e.Authority, 0, Goal);
                stack.TryGetValue(pos, out int k);
                stack[pos] = k + 1;
                var m = Ui.El("track-marker", "track-pos--" + pos, "track-stack--" + Mathf.Min(k, 3),
                              "faction--" + (e.Faction != null ? Ui.FactionSlug(e.Faction.Id) : "none"));
                if (e.IsViewer) { m.AddToClassList("is-viewer"); mine = e.Authority; }
                m.Add(Ui.El("crest__portrait"));   // the faction's main special unit (Portraits.uss hides the initials)
                m.Add(Ui.Text(e.Faction != null ? Ui.Initials(e.Faction.Name) : "?", "track-marker__label", "crest__initials", "t-strong"));
                string tip = $"{(e.Faction != null ? e.Faction.Name : "?")}{(string.IsNullOrEmpty(e.PlayerName) ? "" : $" ({e.PlayerName})")}: {e.Authority} Authority";
                string posClass = "track-pos--" + pos;
                m.RegisterCallback<PointerEnterEvent>(_ => ShowTip(tip, posClass));
                m.RegisterCallback<PointerLeaveEvent>(_ => Ui.Hide(_tip, true));
                _markers.Add(m);
            }
            _value.text = $"{mine}/{Goal}";
            Ui.Hide(_tip, true);
        }

        void ShowTip(string text, string posClass)
        {
            if (_tipPos != null) _tip.RemoveFromClassList(_tipPos);
            _tipPos = posClass;
            _tip.AddToClassList(posClass);
            _tip.text = text;
            Ui.Hide(_tip, false);
            _tip.BringToFront();
        }
    }
}
