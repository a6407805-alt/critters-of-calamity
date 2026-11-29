using System;
using System.Collections.Generic;
using System.Linq;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    /// <summary>One page of the tutorial: what the popup says, and what happens on the board when it opens.</summary>
    public class TutorialStep
    {
        public string Title;
        public string Body;
        /// <summary>Runs when the page opens (null: nothing changes on the board).</summary>
        public Action<CrittersGameEngine> Do;
        /// <summary>The tile the camera looks at, if any.</summary>
        public HexCoord? Focus;
    }

    /// <summary>
    /// The tutorial: a guided, automated playthrough of the Full Turn Example (rulebook Part 15), plus the setup
    /// and the rules around it. The player only clicks Next; every action really happens in the game engine.
    /// </summary>
    public static class TutorialScript
    {
        // Seats: you (Curly Tail), the Tanukis, then the Horde (so the Horde sits just before you in turn order).
        public const int You = 0, Tanuki = 1, Horde = 2;
        public static readonly HexCoord WarParty1 = new HexCoord(-3, 0);
        public static readonly HexCoord WarParty2 = new HexCoord(-4, 1);
        public static readonly HexCoord BattleTile = new HexCoord(-2, 0);
        public static readonly HexCoord BurrowA = new HexCoord(2, -4);
        public static readonly HexCoord BurrowB = new HexCoord(4, -4);
        public static readonly HexCoord ShrineTile = new HexCoord(3, 1);

        /// <summary>A fresh 3-player game with an empty board, ready for the tutorial's setup page.</summary>
        public static CrittersGameEngine CreateGame()
        {
            var e = new CrittersGameEngine(20261128);
            e.StartNewMatch(new List<FactionId> { FactionId.CurlyTail, FactionId.TroubleMakingTanukis, FactionId.HordeOfTheMillions },
                            new List<string> { "You", "Tanuki player", "Horde player" });
            ClearBoard(e);
            e.CurrentTurnPlayerIndex = You;
            e.CurrentPhase = TurnPhase.DrawPhase;
            e.GameLog.Clear();
            return e;
        }

        static void ClearBoard(CrittersGameEngine e)
        {
            foreach (var t in e.Board.Values)
            {
                t.Units.Clear();
                t.Tokens.Clear();
                t.Building = null;
                t.Overlay = FactionOverlayTileType.None;
            }
        }

        /// <summary>Setup in reverse turn order: the Horde, then the Tanukis, then you.</summary>
        static void PlaceSetup(CrittersGameEngine e)
        {
            ClearBoard(e);
            var horde = e.Players[Horde]; var tan = e.Players[Tanuki]; var you = e.Players[You];
            e.PlaceBuilding(BurrowA, BuildingType.Burrow, horde); e.SpawnUnit(BurrowA, "millions", horde, 2, true);
            e.PlaceBuilding(BurrowB, BuildingType.Burrow, horde); e.SpawnUnit(BurrowB, "millions", horde, 2, true);
            e.PlaceBuilding(ShrineTile, BuildingType.Shrine, tan); e.SpawnUnit(ShrineTile, "tanuki", tan, 3, true);
            e.PlaceBuilding(WarParty1, BuildingType.WarParty, you);
            e.SpawnUnit(WarParty1, "curly_tail", you, 1, true);
            e.SpawnUnit(WarParty1, "warband", you, 4, true);
            e.Log("Setup: the Horde, then the Tanukis, then you placed your starting pieces.");
        }

        /// <summary>The starting state of the Full Turn Example (Part 15): your second turn is about to begin.</summary>
        static void SecondTurnState(CrittersGameEngine e)
        {
            var you = e.Players[You]; var horde = e.Players[Horde];
            // Last turn you crafted a second War Party; the Horde marched 3 Millions next to your first War Party.
            e.PlaceBuilding(WarParty2, BuildingType.WarParty, you);
            foreach (var t in new[] { BurrowA, BurrowB }) e.Board[t].Units.RemoveAll(u => u.OwnerPlayerIndex == Horde);
            e.SpawnUnit(BurrowA, "millions", horde, 1, true);
            e.SpawnUnit(BattleTile, "millions", horde, 3, true);

            you.Authority = 0;
            you.CurlyTailThirstForGlory = 1;
            you.CurlyTailHunger = 1;
            you.CurlyTailMomentum = 0;
            you.ResourcePile.Clear();
            you.ResourcePile.AddRange(new[] { ResourceType.Stone, ResourceType.Gold, ResourceType.Gold, ResourceType.Wood });
            you.RelicHand.Clear();
            you.RelicHand.Add(TakeRelic(e, "marble_aqueduct"));

            // Stack the decks so the turn plays out like the rulebook example:
            // relic deck: Dilapidated Bridge (Draw phase), then War Horn (Pillage)
            var horn = TakeRelic(e, "war_horn");
            var bridge = TakeRelic(e, "dilapidated_bridge");
            e.RelicDeck.Add(horn);
            e.RelicDeck.Add(bridge);
            // random resource draws: Gold (Pillage), then Wood (Momentum Level 0 in the End phase)
            e.ForcedResourceDraws.Clear();
            e.ForcedResourceDraws.AddRange(new[] { ResourceType.Gold, ResourceType.Wood });
            // Forage deck: attacking the Horde makes you draw one; a Rummage card that gives the Horde 1 Gold
            var rummage = e.ForageDeck.FirstOrDefault(c => c.Id == "rummage_gold") ?? e.ForageDiscard.FirstOrDefault(c => c.Id == "rummage_gold");
            if (rummage != null) { e.ForageDeck.Remove(rummage); e.ForageDiscard.Remove(rummage); e.ForageDeck.Insert(0, rummage); }
            // the dice of the battle: you roll a 3, the Horde rolls a 2
            e.ForcedD3Rolls.Clear();
            e.ForcedD3Rolls.AddRange(new[] { 3, 2 });

            e.RoundNumber = 2;
            e.CurrentTurnPlayerIndex = You;
            e.CurrentPhase = TurnPhase.DrawPhase;
            e.Log("Your second turn is about to begin.");
        }

        static RelicCardDef TakeRelic(CrittersGameEngine e, string id)
        {
            foreach (var pile in new[] { e.RelicDeck, e.RelicDiscardPile, e.ExcavationArea })
            {
                var c = pile.FirstOrDefault(r => r.Id == id);
                if (c != null) { pile.Remove(c); return c; }
            }
            foreach (var pl in e.Players)
            {
                var c = pl.RelicHand.FirstOrDefault(r => r.Id == id);
                if (c != null) { pl.RelicHand.Remove(c); return c; }
            }
            return RulebookDatabase.GetAllRelicCardDefs().First(r => r.Id == id);
        }

        /// <summary>Answers every battle prompt and choice the way the rulebook example does (Spoils of War: Stone).</summary>
        static void AutoAnswer(CrittersGameEngine e)
        {
            for (int guard = 0; guard < 40; guard++)
            {
                if (e.PendingBattle != null && e.PendingBattle.CurrentDecision != null)
                {
                    var d = e.PendingBattle.CurrentDecision;
                    e.RespondToBattleDecision(d.Options.Count > 0 ? 2 : 0);
                    continue;
                }
                if (e.PendingChoice != null)
                {
                    var c = e.PendingChoice;
                    int pick = c.Kind == "spoils" ? 1 : Math.Max(0, c.OptionEnabled.IndexOf(true));
                    if (c.Tiles.Count > 0) e.ResolveChoice(c.PlayerIndex, -1, c.Tiles[0]);
                    else if (!e.ResolveChoice(c.PlayerIndex, pick, default(HexCoord))) e.ResolveChoice(c.PlayerIndex, -2, default(HexCoord));
                    continue;
                }
                break;
            }
        }

        public static List<TutorialStep> Steps()
        {
            var s = new List<TutorialStep>();
            s.Add(new TutorialStep
            {
                Title = "Welcome to Critters of Calamity",
                Body = "Factions of woodland critters compete to rule the Continent. The first player to reach <b>30 Authority</b> wins.\n\n" +
                       "This tutorial plays one full turn for you, step by step, then explains the rest of the rules. " +
                       "Read each page, then click <b>Next</b>. Take as long as you like. Click <b>Exit tutorial</b> at any time to go back to the menu.\n\n" +
                       "You can drag the camera with the arrow keys or WASD, zoom with the scroll wheel, and orbit with the right mouse button."
            });
            s.Add(new TutorialStep
            {
                Title = "Your screen",
                Body = "<b>Top bar:</b> every player's name, faction and Authority, plus the round, turn and phase.\n" +
                       "<b>Turn Guide (right):</b> everything you can do right now. Click an action, then click a green tile.\n" +
                       "<b>Bottom strip:</b> your resource cards and the relic cards in your Hand.\n" +
                       "<b>My Faction / Table & Decks (top left):</b> your meters and supply, the battle log, the Excavation Area and the selected tile.\n" +
                       "<b>Rulebook & Factions:</b> the full rules and every faction's tab. <b>Settings:</b> screen and music."
            });
            s.Add(new TutorialStep
            {
                Title = "Picking factions and turn order",
                Body = "At the start of a game everyone clicks to roll a six-sided die. The highest roll picks a faction first, then the next highest, and so on.\n\n" +
                       "Then everyone rolls again for turn order: the highest roll goes first.\n\n" +
                       "In this tutorial you play <b>Curly Tail's Warband</b>, a boar warlord and his warband. The <b>Trouble Making Tanukis</b> and the " +
                       "<b>Horde of the Millions</b> sit at the table with you. You go first, the Tanukis second, and the Horde third."
            });
            s.Add(new TutorialStep
            {
                Title = "Setup",
                Body = "Setup happens in <b>reverse turn order</b>: the player who goes last sets up first. On your setup step the game highlights the legal tiles in green and you click one.\n\n" +
                       "The Horde placed 2 Burrows with 2 Millions on each. The Tanukis placed a Shrine and 3 Tanukis (their Coin Tokens come later). " +
                       "You placed Curly Tail, 4 Warband units and a War Party. Curly Tail must start at least 4 tiles from everyone else.\n\n" +
                       "Each faction's setup is on its faction tab and in rulebook Part 17.",
                Do = PlaceSetup, Focus = WarParty1
            });
            s.Add(new TutorialStep
            {
                Title = "Jump ahead: your second turn",
                Body = "Let's skip to the start of your second turn (rulebook Part 15).\n\n" +
                       "Last turn you crafted a <b>second War Party</b>. Curly Tail's meters: <b>Thirst for Glory 1</b> (+1 Attack), <b>Hunger 1</b>, <b>Momentum 0</b>.\n" +
                       "You have 0 Authority, 2 Gold, 1 Wood and 1 Stone, and a Marble Aqueduct in your Hand.\n\n" +
                       "The Horde marched <b>3 Millions</b> onto the forest tile right next to your War Party. Time to deal with them.",
                Do = SecondTurnState, Focus = BattleTile
            });
            s.Add(new TutorialStep
            {
                Title = "1. Draw phase",
                Body = "Every turn has four phases: <b>Draw, Excavation, Main and End</b>.\n\n" +
                       "In the Draw phase you draw 1 relic card. You drew a <b>Dilapidated Bridge</b> (see the bottom strip). " +
                       "The game then moves on to the Excavation phase by itself.",
                Do = e => e.BeginTurn(You), Focus = WarParty1
            });
            s.Add(new TutorialStep
            {
                Title = "2. Excavation phase: Forge",
                Body = "Curly Tail's Warband can <b>Forge</b> golden equipment as a free craft. You pay 1 Gold for the <b>Golden Sword</b> and equip it to Curly Tail.\n\n" +
                       "Crafting it the first time gives <b>2 Authority</b>. Curly Tail is now <b>5/2/2</b> (Attack / Defense / HP).",
                Do = e => e.UseFactionAbility("forge:golden_sword", default(HexCoord), default(HexCoord), 0), Focus = WarParty1
            });
            s.Add(new TutorialStep
            {
                Title = "The other Excavation actions",
                Body = "In the Excavation phase you may also take each of these once:\n" +
                       "<b>Unearth:</b> pay a relic card's cost in the Excavation Area to craft it right away.\n" +
                       "<b>Craft:</b> build one of your faction's buildings, tokens or tiles.\n" +
                       "<b>Assemble:</b> pay to craft a relic card from your Hand.\n" +
                       "<b>Disassemble:</b> discard a relic card for the resources printed on it.\n\n" +
                       "This turn you don't need any of them, so the game moves on."
            });
            s.Add(new TutorialStep
            {
                Title = "3. Main phase",
                Body = "You get <b>3 Main phase actions</b>: Move, Battle, Loot and Recruit, in any mix.\n\n" +
                       "Because the Horde played just before you, its <b>Prolific Creatures</b> trait adds Millions to tiles where they have 1 or 2 units next to enemies. " +
                       "The tile next to your War Party already has 3 Millions, so nothing is added.",
                Do = e => e.AdvancePhase(), Focus = BattleTile
            });
            s.Add(new TutorialStep
            {
                Title = "Action 1: Move",
                Body = "<b>Move:</b> pick a tile with your units and move any of them together to one adjacent tile.\n\n" +
                       "Curly Tail and 2 Warband units move onto the Millions' tile. A tile can hold units from up to <b>4 factions</b>, at most 6 from each and 12 in all, so this is allowed.",
                Do = e =>
                {
                    var from = e.Board[WarParty1];
                    var ids = from.Units.Where(u => u.OwnerPlayerIndex == You && u.Definition.Id == "curly_tail")
                        .Concat(from.Units.Where(u => u.OwnerPlayerIndex == You && u.Definition.Id == "warband").Take(2))
                        .Select(u => u.InstanceId).ToList();
                    e.TryMoveUnits(WarParty1, BattleTile, ids);
                },
                Focus = BattleTile
            });
            s.Add(new TutorialStep
            {
                Title = "Free action: Supply Line",
                Body = "Species traits and unit abilities are <b>free actions</b>: they don't use up your 3 actions.\n\n" +
                       "You discard 1 Wood to place a <b>Supply Line Token</b> on the tile next to your War Party where your units now stand. Supply Lines let your Warband travel faster.",
                Do = e => e.UseFactionAbility("supply_line", BattleTile, default(HexCoord), 0), Focus = BattleTile
            });
            s.Add(new TutorialStep
            {
                Title = "Action 2: Battle",
                Body = "<b>Battle:</b> attack another faction's units on a tile where you have units.\n\n" +
                       "In a real game a popup asks each side to click <b>Roll</b>; here the tutorial rolls for you. Watch the dice: you roll a <b>3</b>, the Horde rolls a <b>2</b>.\n\n" +
                       "<b>Your Total:</b> 3 + 7 Attack Points = 10. <b>Horde's Total:</b> 2 + 0 Defense Points = 2. You win!\n\n" +
                       "Close the battle result popup when you've read it, then click Next.",
                Do = e => { e.TryBattleOnTile(BattleTile, Horde); AutoAnswer(e); }, Focus = BattleTile
            });
            s.Add(new TutorialStep
            {
                Title = "What the battle did",
                Body = "<b>Damage:</b> your 7 Attack Points minus their 0 Defense is 7, but you deal at most 1 HP per unit that fought, so 3. All 3 Millions are removed.\n" +
                       "<b>Loser damage:</b> normally the loser deals 1 HP back, but the Horde is <i>Oblivious to Danger</i> and never does.\n" +
                       "<b>Momentum</b> rises to 1. <b>Spoils of War</b> gave you 1 Stone. Curly Tail's <b>Pillage</b> gave you 1 Gold and, at Momentum 1, a War Horn relic.\n" +
                       "Attacking the Horde also makes you draw a <b>Forage</b> card. This one, a Rummage card, gave the Horde 1 Gold.",
                Focus = BattleTile
            });
            s.Add(new TutorialStep
            {
                Title = "Action 3: Recruit",
                Body = "<b>Recruit:</b> place 1 basic unit at each of your recruitment buildings. You have 2 War Parties, so you get 2 new Warband units.",
                Do = e => e.TryRecruit(), Focus = WarParty1
            });
            s.Add(new TutorialStep
            {
                Title = "4. End phase",
                Body = "Your actions are spent, so the turn ends.\n\n" +
                       "First Curly Tail's meters: <b>Thirst for Glory</b> rises to 2 (an extra tile of movement), you pay <b>Hunger 1</b> by discarding 1 Stone, then Hunger rises to 2.\n\n" +
                       "Then the End phase: <b>Momentum 0</b> draws you 1 resource card (a Wood), you discard down to 5 relic cards and 6 resource cards if needed, and the Excavation Area refills to 5.\n\n" +
                       "The End phase summary popup lists all of it. Close it, then click Next.",
                Do = e => { e.AdvancePhase(); AutoAnswer(e); }, Focus = WarParty1
            });
            s.Add(new TutorialStep
            {
                Title = "Your turn in review",
                Body = "You gained <b>2 Authority</b>, removed 3 Millions, recruited 2 Warband units and stretched your supply line.\n\n" +
                       "Next turn Curly Tail is 5/2/2 with an extra tile of movement, his next Pillage still draws a relic card, and your Gold can forge more golden equipment. The Warband is starting to snowball.\n\n" +
                       "It's now the Tanukis' turn. A few more rules before you play for real."
            });
            s.Add(new TutorialStep
            {
                Title = "Looting",
                Body = "<b>Loot</b> (a Main phase action): pick a tile with your units and no enemy pieces. Each tile can be looted once per turn.\n" +
                       "<b>Forest:</b> draw the top resource card. <b>Stream:</b> roll; odd 1 Stone, even 1 Gold. <b>Ruin:</b> roll; odd a relic card, even 1 Gold.\n\n" +
                       "Resources pay for buildings, relics and abilities. At the end of your turn you keep at most 5 relic cards and 6 resource cards (some factions keep more)."
            });
            s.Add(new TutorialStep
            {
                Title = "Buildings, tokens and removing pieces",
                Body = "A tile holds at most <b>1 building</b>, <b>2 tokens</b> and <b>12 units</b>, from up to <b>4 factions</b> with at most 6 each.\n\n" +
                       "When none of an enemy's units are on a tile, their buildings and tokens there are <b>isolated</b>. A Battle action removes 1 isolated piece for each of your units on the tile, with no dice, and each one gives you 1 Authority.\n\n" +
                       "Removing enemy special units gives the Authority listed on their faction tab."
            });
            s.Add(new TutorialStep
            {
                Title = "Every faction plays differently",
                Body = "Each faction has its own way to score Authority, its own species traits and its own units. Open <b>Rulebook & Factions</b>, then the <b>Factions</b> tab, to see how any faction scores and how to score off them.\n\n" +
                       "If you lose every unit and building, the <b>comeback</b> rule lets you rebuild for free (Part 8).\n\n" +
                       "That's everything you need. Click <b>Finish</b> to return to the menu and start a game. Good luck!"
            });
            return s;
        }
    }
}
