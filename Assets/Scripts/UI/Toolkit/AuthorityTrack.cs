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
                _markers.Add(m);
            }
            _value.text = $"{mine}/{Goal}";
        }
    }
}
