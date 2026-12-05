using System.Collections.Generic;
using System.Linq;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>
    /// Placeholder data for previewing the screens outside a match. It is a real engine game (four factions set up by
    /// the rules), with a few values nudged so every widget has something to show.
    /// </summary>
    public static class PlaceholderGame
    {
        public static CrittersGameEngine Create()
        {
            var e = new CrittersGameEngine(20261204);
            e.StartNewMatch(new List<FactionId> { FactionId.GlacierKingdom, FactionId.CarnivorousQueen, FactionId.FirestartingSquirrels, FactionId.CapybaraCaravan },
                            new List<string> { "Player 1", "Player 2", "Player 3", "Player 4" });
            for (int guard = 0; e.PendingChoice != null && guard < 20; guard++)
            {
                var c = e.PendingChoice;
                int opt = c.OptionEnabled.IndexOf(true);
                e.ResolveChoice(c.PlayerIndex, opt >= 0 ? opt : -1, c.Tiles.Count > 0 ? c.Tiles[0] : default(HexCoord));
            }

            int[] authority = { 12, 9, 17, 6 };
            for (int i = 0; i < e.Players.Count; i++) e.Players[i].Authority = authority[i % authority.Length];

            var p = e.Players[0];
            p.ResourcePile.Clear();
            p.ResourcePile.AddRange(new[] { ResourceType.Wood, ResourceType.Wood, ResourceType.Stone, ResourceType.Gold, ResourceType.Gold });
            var cards = RulebookDatabase.GetAllRelicCardDefs();
            p.RelicHand.Clear();
            foreach (var id in new[] { "war_horn", "brass_shield", "marble_aqueduct", "locked_chest" })
            {
                var c = cards.FirstOrDefault(x => x.Id == id);
                if (c != null) p.RelicHand.Add(c);
            }
            p.TableRelics.Clear();
            var crafted = cards.FirstOrDefault(x => x.Id == "statue_of_the_goddess");
            if (crafted != null) p.TableRelics.Add(crafted);

            e.CurrentTurnPlayerIndex = 0;
            e.CurrentPhase = TurnPhase.ExcavationPhase;
            e.MainPhaseActionsRemaining = 3;
            return e;
        }

        public static BattleReport SampleBattle(CrittersGameEngine e)
        {
            return new BattleReport
            {
                TileCoord = e.Board.Keys.First(),
                AttackerPlayerIndex = 2, DefenderPlayerIndex = 1,
                AttackerDice1 = 5, DefenderDice1 = 2,
                AttackerDiceBonus = 1, DefenderDiceBonus = 0,
                AttackerUnitAttackSum = 3, DefenderUnitDefenseSum = 2,
                AttackerTotal = 9, DefenderTotal = 4,
                IsTie = false, WinnerPlayerIndex = 2, LoserPlayerIndex = 1, WinnerDamageDealt = 2,
                DestroyedUnitNames = new List<string> { "Larvae", "Larvae" }
            };
        }

        public static CrittersGameEngine Finish(CrittersGameEngine e)
        {
            e.Players[2].Authority = 30;
            e.WinnerPlayerIndex = 2;
            e.CurrentPhase = TurnPhase.GameOver;
            return e;
        }
    }
}
