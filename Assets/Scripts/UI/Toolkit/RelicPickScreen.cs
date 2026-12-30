using UnityEngine.UIElements;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Multiplayer;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>
    /// All At Once (since 0.9.2): the Draw phase relic pick. Three random relic cards from the relic deck, shown as cards;
    /// the drawing player clicks the one to keep. Everyone else sees whose pick it is (not the cards).
    /// </summary>
    internal class RelicPickScreen
    {
        readonly ToolkitUI _ui;
        readonly VisualElement _root;
        PendingChoiceState _shown;

        public bool IsOpen { get; private set; }

        public RelicPickScreen(ToolkitUI ui, VisualElement container)
        {
            _ui = ui;
            _root = container.Q("relic-pick");
            _root.pickingMode = PickingMode.Position;
            _root.style.backgroundColor = new UnityEngine.Color(0.03f, 0.06f, 0.04f, 0.9f);
        }

        public void Sync()
        {
            var e = _ui.Engine;
            var c = e != null && !_ui.Previewing ? e.PendingChoice : null;
            if (c == null || c.Kind != "aao_relic_pick") { if (IsOpen) Close(); return; }
            IsOpen = true;
            Ui.Hide(_root, false);
            if (c == _shown) return;
            _shown = c;
            Build(e, c);
        }

        void Close()
        {
            IsOpen = false;
            _shown = null;
            Ui.Hide(_root, true);
        }

        void Build(CrittersGameEngine e, PendingChoiceState c)
        {
            _root.Clear();
            var p = e.Players[c.PlayerIndex];
            var s = _ui.Session;
            bool mine = s != null && (!s.OneSeat || s.MySeat == c.PlayerIndex);
            var panel = Ui.El("pick3__panel");
            panel.Add(Ui.Text(mine ? "Pick a relic card" : $"{p.DisplayName} is picking a relic card", "pick3__title"));
            panel.Add(Ui.Text(mine
                ? $"{p.DisplayName}'s Excavation phase. {c.Cards.Count} random cards from the relic deck: keep 1 in your hand, the others are shuffled back in. Then comes your Preparation phase."
                : "They keep 1 of 3 random relic cards; the others go back into the deck.", "pick3__sub"));
            if (mine)
            {
                var row = Ui.El("pick3__row");
                for (int i = 0; i < c.Cards.Count; i++)
                {
                    int idx = i;
                    var card = c.Cards[i];
                    var slot = Ui.El("pick3__slot");
                    var rc = new RelicCard();
                    rc.Bind(card, true, Ui.CostText(e.RelicListCost(card)), catalog: true);   // Rapidfire prices
                    rc.Clicked += _ => Pick(idx);
                    slot.Add(rc);
                    slot.Add(Ui.Text(card.Name, "pick3__name"));
                    string fx = card.EffectText ?? "";
                    // the printed cost in the text is the base one; the tag above shows the Rapidfire price
                    if (fx.StartsWith("Pay ") && fx.IndexOf(". ") > 0) fx = fx.Substring(fx.IndexOf(". ") + 2);
                    slot.Add(Ui.Text(fx, "pick3__fx"));
                    slot.Add(Ui.Btn("Keep this one", () => Pick(idx), "pick3__btn", "btn--gold"));
                    row.Add(slot);
                }
                panel.Add(row);
            }
            _root.Add(panel);
        }

        void Pick(int i) => _ui.Session.Submit(GameCommand.Choice(i, default(HexCoord)));
    }
}
