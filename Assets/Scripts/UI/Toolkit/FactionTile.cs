using System;
using UnityEngine.UIElements;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>
    /// A faction in the faction grid (lobby and faction pick): crest, name, difficulty (1 to 3) and a one-line playstyle.
    /// </summary>
    [UxmlElement]
    public partial class FactionTile : VisualElement
    {
        readonly FactionCrest _crest;
        readonly Label _name;
        readonly Label _summary;
        readonly Label _status;
        readonly VisualElement _difficulty;

        public FactionDef Faction { get; private set; }
        public event Action<FactionTile> Clicked;

        public FactionTile()
        {
            AddToClassList("faction-tile");
            _crest = new FactionCrest();
            _crest.SetSize("md");
            var col = Ui.El("faction-tile__col");
            _name = Ui.Text("", "faction-tile__name", "t-strong");
            _difficulty = Ui.El("faction-tile__difficulty");
            _summary = Ui.Text("", "faction-tile__summary");
            _status = Ui.Text("", "faction-tile__status", "t-strong");
            col.Add(_name);
            col.Add(_difficulty);
            col.Add(_summary);
            col.Add(_status);
            Add(_crest);
            Add(col);
            RegisterCallback<ClickEvent>(_ => { if (!ClassListContains("is-disabled")) Clicked?.Invoke(this); });
        }

        public void Bind(FactionDef f, int difficulty, string summary)
        {
            Faction = f;
            _crest.SetFaction(f);
            _name.text = f.Name;
            _summary.text = summary ?? "";
            _difficulty.Clear();
            _difficulty.Add(Ui.Text(FactionDifficulty.Label(difficulty), "faction-tile__difficulty-label"));
            for (int i = 1; i <= 3; i++) _difficulty.Add(Ui.El("difficulty-pip", i <= difficulty ? "is-on" : "is-off"));
        }

        /// <summary>status: shown under the summary ("Taken by Player 2"); clickable: whether it can be picked now.</summary>
        public void SetState(string status, bool clickable, bool taken)
        {
            _status.text = status ?? "";
            Ui.Hide(_status, string.IsNullOrEmpty(status));
            EnableInClassList("is-disabled", !clickable);
            EnableInClassList("is-taken", taken);
            EnableInClassList("is-pickable", clickable);
        }
    }

    /// <summary>
    /// Difficulty ratings for the faction grid. The rulebook doesn't rate factions: these are PLACEHOLDERS proposed from
    /// how many unique systems each faction juggles, waiting for the designer's confirmation.
    /// </summary>
    public static class FactionDifficulty
    {
        public static int For(FactionId f)
        {
            switch (f)
            {
                case FactionId.CurlyTail: return 2;            // fight, forge gold, one meter (Momentum)
                case FactionId.HordeOfTheMillions: return 1;   // spread Burrows and units, Plague is passive
                case FactionId.PlatypusPapacy: return 1;       // Faith, Pope levels and Crusades
                case FactionId.FirestartingSquirrels: return 2;// fire placement and timing, Charcoal
                case FactionId.BriaredFlower: return 2;        // Thorns economy and seed spreading
                case FactionId.CarnivorousQueen: return 3;     // one big piece, Voracity, evolution, Larvae and Ensnared
                case FactionId.Necromouser: return 2;          // Cauldron of Dead, Miasma, summons
                case FactionId.TroubleMakingTanukis: return 1; // hidden traps, coins, Shrines
                case FactionId.CapybaraCaravan: return 2;      // streams, Guests, the Trader
                case FactionId.GoatCabal: return 3;            // Purgatory, demons and their bindings, Grimoire
                case FactionId.GlacierKingdom: return 2;       // Glacier Tiles, walls, Snowfall and Avalanches
                case FactionId.Kaiser: return 2;               // Fortress tiers, many unit types
                case FactionId.Cockatrice: return 1;           // one piece, shinies, the Gizzard
                case FactionId.ToadstoolApothecaries: return 2;// gardens, potions, poison, Rotten cards
                case FactionId.ShrewdNegotiators: return 3;    // deals on other turns, hiring, the Ledger, the Split
            }
            return 2;
        }

        public static string Label(int d) => d <= 1 ? "Easy" : d == 2 ? "Medium" : "Hard";
    }
}
