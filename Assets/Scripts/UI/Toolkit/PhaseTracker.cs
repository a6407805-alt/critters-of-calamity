using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>
    /// The four phases of a turn from the rulebook (Draw, Excavation, Main, End), or All At Once's five, the current one lit in moss, the
    /// finished ones dimmed. Sweep() replays the left-to-right reveal used at the start of a turn.
    /// </summary>
    [UxmlElement]
    public partial class PhaseTracker : VisualElement
    {
        static readonly TurnPhase[] Phases = { TurnPhase.DrawPhase, TurnPhase.ExcavationPhase, TurnPhase.MainPhase, TurnPhase.EndPhase };
        readonly List<VisualElement> _pills = new List<VisualElement>();
        readonly List<Label> _details = new List<Label>();

        static readonly string[] DefaultNames = { Ui.PhaseName(TurnPhase.DrawPhase), Ui.PhaseName(TurnPhase.ExcavationPhase), Ui.PhaseName(TurnPhase.MainPhase), Ui.PhaseName(TurnPhase.EndPhase) };
        string[] _names;

        public PhaseTracker()
        {
            AddToClassList("phase-tracker");
            Configure(DefaultNames);
        }

        /// <summary>Sets the pills' names (All At Once has five phases); rebuilds them only when the names change.</summary>
        public void Configure(string[] names)
        {
            if (_names != null && names.Length == _names.Length && names.SequenceEqual(_names)) return;
            _names = names;
            Clear();
            _pills.Clear();
            _details.Clear();
            EnableInClassList("phase-tracker--five", names.Length > 4);
            for (int i = 0; i < names.Length; i++)
            {
                var pill = Ui.El("phase-pill", "phase-pill--" + i);
                pill.Add(Ui.Text((i + 1).ToString(), "phase-pill__num", "t-number"));
                var col = Ui.El("phase-pill__col");
                col.Add(Ui.Text(names[i], "phase-pill__name", "t-strong"));
                var detail = Ui.Text("", "phase-pill__detail");
                col.Add(detail);
                pill.Add(col);
                Add(pill);
                _pills.Add(pill);
                _details.Add(detail);
            }
        }

        public void SetPhase(TurnPhase current, string detail)
        {
            Configure(DefaultNames);
            SetIndex(System.Array.IndexOf(Phases, current), detail);
        }

        /// <summary>Lights pill ci (0-based), dims the ones before it.</summary>
        public void SetIndex(int ci, string detail)
        {
            for (int i = 0; i < _pills.Count; i++)
            {
                _pills[i].EnableInClassList("is-current", i == ci);
                _pills[i].EnableInClassList("is-done", ci >= 0 && i < ci);
                _pills[i].EnableInClassList("is-upcoming", ci < 0 || i > ci);
                _details[i].text = i == ci ? detail ?? "" : (ci >= 0 && i < ci ? "done" : "");
            }
        }

        /// <summary>Hides the pills instantly, then lets them slide back in one after another (delays are in USS).</summary>
        public void Sweep()
        {
            AddToClassList("is-prep");
            schedule.Execute(() => RemoveFromClassList("is-prep")).StartingIn(30);
        }
    }
}
