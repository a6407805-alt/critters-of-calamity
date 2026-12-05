using System.Collections.Generic;
using UnityEngine.UIElements;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>
    /// The four phases of a turn from the rulebook (Draw, Excavation, Main, End), the current one lit in moss, the
    /// finished ones dimmed. Sweep() replays the left-to-right reveal used at the start of a turn.
    /// </summary>
    [UxmlElement]
    public partial class PhaseTracker : VisualElement
    {
        static readonly TurnPhase[] Phases = { TurnPhase.DrawPhase, TurnPhase.ExcavationPhase, TurnPhase.MainPhase, TurnPhase.EndPhase };
        readonly List<VisualElement> _pills = new List<VisualElement>();
        readonly List<Label> _details = new List<Label>();

        public PhaseTracker()
        {
            AddToClassList("phase-tracker");
            for (int i = 0; i < Phases.Length; i++)
            {
                var pill = Ui.El("phase-pill", "phase-pill--" + i);
                pill.Add(Ui.Text((i + 1).ToString(), "phase-pill__num", "t-number"));
                var col = Ui.El("phase-pill__col");
                col.Add(Ui.Text(Ui.PhaseName(Phases[i]), "phase-pill__name", "t-strong"));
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
            int ci = System.Array.IndexOf(Phases, current);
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
