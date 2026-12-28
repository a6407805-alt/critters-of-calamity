using System;
using UnityEngine.UIElements;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Visuals;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>
    /// A relic card. Crafted cards are "repaired" (a light green outline, no cracks); cards still in the hand or the Excavation
    /// Area "need renovation" (cracks and moss). The art comes from the relic--{id} class in RelicArt.uss; cards without
    /// art show their name and effect text instead.
    /// </summary>
    [UxmlElement]
    public partial class RelicCard : VisualElement
    {
        readonly VisualElement _art;
        readonly VisualElement _overlay;
        readonly Label _name;
        readonly Label _effect;
        readonly Label _state;
        readonly Label _cost;
        string _idClass;

        public RelicCardDef Card { get; private set; }
        public bool Crafted { get; private set; }
        public event Action<RelicCard> Clicked;

        public RelicCard()
        {
            AddToClassList("relic-card");
            _art = Ui.El("relic-card__art");
            _overlay = Ui.El("relic-card__overlay");
            var plate = Ui.El("relic-card__plate");
            _name = Ui.Text("", "relic-card__name", "t-strong");
            _effect = Ui.Text("", "relic-card__effect");
            plate.Add(_name);
            plate.Add(_effect);
            _state = Ui.Text("", "relic-card__state");
            _cost = Ui.Text("", "relic-card__cost", "t-number");
            Add(_art);
            Add(plate);
            Add(_overlay);
            Add(_state);
            Add(_cost);
            RegisterCallback<ClickEvent>(_ => Clicked?.Invoke(this));
        }

        public void Bind(RelicCardDef card, bool crafted, string costText, bool catalog = false)
        {
            Card = card;
            Crafted = crafted;
            if (_idClass != null) _art.RemoveFromClassList(_idClass);
            _idClass = "relic--" + (card?.Id ?? "none");
            _art.AddToClassList(_idClass);
            EnableInClassList("has-art", card != null && RelicArt.Get(card.Id) != null);
            EnableInClassList("is-repaired", crafted);
            EnableInClassList("needs-renovation", !crafted);
            _name.text = card?.Name ?? "";
            _effect.text = card?.EffectText ?? "";
            _state.text = crafted ? "Assembled" : "Needs to be assembled";
            _cost.text = costText ?? "";
            Ui.Hide(_cost, string.IsNullOrEmpty(costText));
            // the faction book shows the deck as a catalogue: no assembled state, no green frame
            Ui.Hide(_state, catalog);
            if (catalog) { RemoveFromClassList("is-repaired"); RemoveFromClassList("needs-renovation"); }
        }
    }
}
