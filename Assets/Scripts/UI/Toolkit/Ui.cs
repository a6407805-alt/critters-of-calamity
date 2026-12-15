using System.Linq;
using UnityEngine.UIElements;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>
    /// Small helpers for building UI Toolkit elements. They only create elements and toggle USS classes:
    /// every visual property lives in the USS files under Resources/UIToolkit.
    /// </summary>
    public static class Ui
    {
        public static VisualElement El(params string[] classes)
        {
            var e = new VisualElement();
            foreach (var c in classes) if (!string.IsNullOrEmpty(c)) e.AddToClassList(c);
            return e;
        }

        public static Label Text(string text, params string[] classes)
        {
            var l = new Label(text ?? "");
            foreach (var c in classes) if (!string.IsNullOrEmpty(c)) l.AddToClassList(c);
            return l;
        }

        public static Button Btn(string text, System.Action onClick, params string[] classes)
        {
            var b = new Button(onClick) { text = text ?? "" };
            b.AddToClassList("btn");
            foreach (var c in classes) if (!string.IsNullOrEmpty(c)) b.AddToClassList(c);
            return b;
        }

        public static void Hide(VisualElement e, bool hidden)
        {
            if (e != null) e.EnableInClassList("is-hidden", hidden);
        }

        /// <summary>Replaces a family of modifier classes (prefix + value) with a single one.</summary>
        public static void SwapClass(VisualElement e, string prefix, string value)
        {
            foreach (var c in e.GetClasses().Where(c => c.StartsWith(prefix)).ToList()) e.RemoveFromClassList(c);
            if (!string.IsNullOrEmpty(value)) e.AddToClassList(prefix + value);
        }

        /// <summary>The USS slug of a faction, used for its single identifying color (crest, markers, player tag).</summary>
        public static string FactionSlug(FactionId f)
        {
            switch (f)
            {
                case FactionId.CurlyTail: return "curly-tail";
                case FactionId.HordeOfTheMillions: return "horde";
                case FactionId.PlatypusPapacy: return "papacy";
                case FactionId.TroubleMakingTanukis: return "tanukis";
                case FactionId.Necromouser: return "necromouser";
                case FactionId.FirestartingSquirrels: return "squirrels";
                case FactionId.CapybaraCaravan: return "capybara";
                case FactionId.BriaredFlower: return "briar";
                case FactionId.GoatCabal: return "goat";
                case FactionId.CarnivorousQueen: return "queen";
                case FactionId.GlacierKingdom: return "glacier";
                case FactionId.Kaiser: return "kaiser";
                case FactionId.Cockatrice: return "cockatrice";
                case FactionId.ToadstoolApothecaries: return "toadstool";
                case FactionId.ShrewdNegotiators: return "shrewd";
            }
            return "none";
        }

        /// <summary>Two letters for a crest: "Horde of the Millions" -> "HM", "Necro-mouser" -> "NM".</summary>
        public static string Initials(string name)
        {
            if (string.IsNullOrEmpty(name)) return "?";
            var words = name.Replace("-", " ").Replace("'s", "").Split(' ')
                .Where(w => w.Length > 0 && w != "The" && w != "the" && w != "of").ToList();
            if (words.Count == 0) return name.Substring(0, 1).ToUpper();
            if (words.Count == 1) return words[0].Substring(0, 1).ToUpper();
            return (words[0].Substring(0, 1) + words[1].Substring(0, 1)).ToUpper();
        }

        public static string CostText(ResourceCost c)
        {
            if (c == null) return "free";
            var parts = new System.Collections.Generic.List<string>();
            if (c.Wood > 0) parts.Add($"{c.Wood} Wood");
            if (c.Stone > 0) parts.Add($"{c.Stone} Stone");
            if (c.Gold > 0) parts.Add($"{c.Gold} Gold");
            if (c.Charcoal > 0) parts.Add($"{c.Charcoal} Charcoal");
            if (c.AnyResource > 0) parts.Add(c.WoodOrStone ? $"{c.AnyResource} Wood or Stone" : $"{c.AnyResource} any");
            return parts.Count == 0 ? "free" : string.Join(", ", parts);
        }

        public static string PhaseName(TurnPhase p)
        {
            switch (p)
            {
                case TurnPhase.DrawPhase: return "Draw";
                case TurnPhase.ExcavationPhase: return "Excavation";
                case TurnPhase.MainPhase: return "Main";
                case TurnPhase.EndPhase: return "End";
                case TurnPhase.GameOver: return "Game over";
            }
            return "Setup";
        }
    }
}
