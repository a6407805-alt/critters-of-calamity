using UnityEngine.UIElements;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>
    /// A faction's crest: its identifying color (the only place the color appears besides units and the player tag)
    /// inside a carved stone ring, with a portrait of the faction's main special unit (initials until one is rendered).
    /// </summary>
    [UxmlElement]
    public partial class FactionCrest : VisualElement
    {
        readonly Label _initials;

        public FactionCrest()
        {
            AddToClassList("crest");
            var field = Ui.El("crest__field");
            _initials = Ui.Text("", "crest__initials", "t-display-heavy");
            field.Add(Ui.El("crest__portrait"));   // the faction's main special unit (Portraits.uss); initials if none
            field.Add(_initials);
            Add(field);
            Add(Ui.El("crest__ring"));
        }

        public void SetFaction(FactionDef f)
        {
            Ui.SwapClass(this, "faction--", f != null ? Ui.FactionSlug(f.Id) : "none");
            _initials.text = f != null ? Ui.Initials(f.Name) : "?";
        }

        public void SetSize(string size) => Ui.SwapClass(this, "crest--", size);
    }
}
