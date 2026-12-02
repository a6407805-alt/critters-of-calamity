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
    /// The tutorial: a page-by-page walk through every mechanic of the game. The board shows a sample setup so the
    /// player can see the pieces being described. The player only clicks Next.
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

        /// <summary>A sample clash for the battle pages: Curly Tail's war band meets a swarm of Millions.</summary>
        static void PlaceClash(CrittersGameEngine e)
        {
            var horde = e.Players[Horde]; var you = e.Players[You];
            e.SpawnUnit(BattleTile, "curly_tail", you, 1, true);
            e.SpawnUnit(BattleTile, "warband", you, 2, true);
            e.SpawnUnit(BattleTile, "millions", horde, 3, true);
            e.Log("A sample battle: Curly Tail's war band faces 3 Millions.");
        }

        static TutorialStep Page(string title, string body, Action<CrittersGameEngine> run = null, HexCoord? focus = null)
            => new TutorialStep { Title = title, Body = body, Do = run, Focus = focus };

        public static List<TutorialStep> Steps()
        {
            var s = new List<TutorialStep>();
            s.Add(Page("Welcome to Critters of Calamity",
                "Factions of woodland critters compete to rule the Continent. The first player to reach <b>30 Authority</b> wins.\n\n" +
                "This tutorial walks through every mechanic of the game, one page at a time. Read each page, then click <b>Next</b>. " +
                "Click <b>Exit tutorial</b> at any time to go back to the menu.\n\n" +
                "Camera: arrow keys or WASD to move, scroll wheel to zoom, right mouse button to orbit."));
            s.Add(Page("Your screen",
                "<b>Top bar:</b> every player's name, faction and Authority (out of 30), plus Factions and Settings.\n" +
                "<b>Turn tracker (under the top bar):</b> whose turn it is, their faction, the four phases with the current one lit up, and how many actions are left.\n" +
                "<b>Turn Guide (left):</b> everything you can do right now. Click an action, then click a green tile. End Phase moves to the next phase.\n" +
                "<b>Objective (right):</b> how your faction wins, in a few lines. Its Meters page shows your meters and supply.\n" +
                "<b>Activity (right, below):</b> everything that has happened, battles included, and the tile you last clicked.\n" +
                "<b>Bottom:</b> your resources and your relic cards. Crafted cards stand a little higher with a bronze frame and a Crafted band.\n" +
                "<b>End Turn (bottom right, red):</b> finishes your whole turn. It asks first if you still have actions left.\n" +
                "<b>The table around the board:</b> the Excavation Area, the Relic Deck, the Discarded relics pile and, when the Squirrels play, the Burned Area. Click any of them.\n\n" +
                "When something isn't allowed, a short red line above the bottom-left corner says why. Click any unit, building or token to see what it does."));
            s.Add(Page("The board",
                "The Continent is a map of hex tiles. Each tile is a <b>Forest</b>, <b>Stream</b> or <b>Ruin</b>, and some are special tiles such as Glacier Tiles.\n\n" +
                "A tile holds at most <b>1 building</b>, <b>2 tokens</b> and <b>12 units</b>, from up to <b>4 factions</b> with at most <b>6 units from each</b>. " +
                "Units that would not fit are overflow and go back to your supply.\n\n" +
                "Green tiles are where the action you picked can legally happen."));
            s.Add(Page("Picking factions and turn order",
                "The game draws the turn order at random and reveals it card by card: 1st, 2nd, 3rd, 4th. " +
                "Factions are then picked in reverse turn order, so whoever goes last gets the first pick.\n\n" +
                "In this tutorial you are <b>Curly Tail's Warband</b>, with the <b>Trouble Making Tanukis</b> and the <b>Horde of the Millions</b> at the table."));
            s.Add(Page("Setup",
                "Setup happens in <b>reverse turn order</b>: the player who goes last sets up first. On your setup step the game highlights the legal tiles in green and you click one.\n\n" +
                "Setup rules: you can't set up next to another faction's start, and nobody may set up within <b>2 tiles of the Penguins</b> (and the Penguins may not set up within 2 tiles of anyone else). " +
                "Each faction's setup is listed on its faction tab.\n\n" +
                "On the board: the Horde has 2 Burrows with Millions, the Tanukis a Shrine, and you a War Party with Curly Tail and a Warband.",
                PlaceSetup, WarParty1));
            s.Add(Page("Your turn: four phases",
                "Every turn has four phases in order: <b>Draw, Excavation, Main and End</b>.\n\n" +
                "The Turn Guide always shows which phase you are in and what you may still do. Some free actions (species traits and unit abilities) can be used at any point they say they are allowed, and they never cost one of your Main phase actions."));
            s.Add(Page("1. Draw phase",
                "You draw 1 relic card into your Hand. Some factions draw or gain more at this point. The game then moves to the Excavation phase by itself.\n\n" +
                "Resources and relics are separate decks. Resource cards are Wood, Stone and Gold and pay for almost everything. Relic cards are powerful items and effects."));
            s.Add(Page("2. Excavation phase",
                "You may take each of these once:\n" +
                "<b>Unearth:</b> pay the cost of one of the 5 faceup cards in the Excavation Area (on the table around the board) to craft it right away.\n" +
                "<b>Craft:</b> build one of your faction's buildings, tokens or tiles by paying its cost.\n" +
                "<b>Assemble:</b> pay to craft a relic card from your Hand.\n" +
                "<b>Disassemble:</b> discard a relic card from your Hand for the resources printed on it.\n\n" +
                "Free crafts from your faction (such as Curly Tail's Forge) don't use up your Craft. Some factions cannot Unearth at all, such as the Carnivorous Queen."));
            s.Add(Page("Relics",
                "Relic cards are crafted, then do what they say: equipment goes on a unit, some stay in play, some are one-use. " +
                "Crafting a relic the first time can award Authority.\n\n" +
                "Some relics have a special Disassemble. For example, the <b>Forest Clearing</b> relic lets you choose which resources you get when you craft or disassemble it: you pick 2 resource cards, and at most 1 of them can be Gold."));
            s.Add(Page("3. Main phase",
                "You get <b>3 Main phase actions</b>: Move, Battle, Loot and Recruit, in any mix, and you may repeat the same one. " +
                "Faction traits that trigger at the start of the Main phase happen first.",
                null, WarParty1));
            s.Add(Page("Action: Move",
                "Pick a tile with your units and move any of them together to one adjacent tile. Some units, tokens and meters change how far you can go.\n\n" +
                "The stacking limits apply: at most 6 units from one faction on a tile, 12 in total, and 4 factions.",
                null, WarParty1));
            s.Add(Page("Action: Loot",
                "Pick a tile where you have units and no enemy pieces. Each tile can be looted once per turn.\n" +
                "<b>Forest:</b> draw the top resource card. <b>Stream:</b> roll; odd 1 Stone, even 1 Gold. <b>Ruin:</b> roll; odd a relic card, even 1 Gold.\n" +
                "<b>Glacier Tile:</b> roll a die; 1 to 3 gives 1 Stone, 4 to 6 gives 1 Gold (no dice popup).\n\n" +
                "At the end of your turn you keep at most 6 relic cards (crafted ones count) and 6 resource cards (some factions keep more resources). You choose which relic cards to discard."));
            s.Add(Page("Action: Recruit",
                "Place 1 basic unit at each of your recruitment buildings (for example each War Party or Burrow). " +
                "Your faction's unit supply is limited; if you have no room, you simply don't get the unit.\n\n" +
                "Some factions have other ways to add units, such as Multiply, which can target any tile."));
            s.Add(Page("Action: Battle",
                "Pick a tile where you have units and an enemy faction has units, then choose which of your units fight. The defender must fight with every unit they have on the tile.",
                PlaceClash, BattleTile));
            s.Add(Page("Battle: dice and totals",
                "The attacker, then the defender, clicks <b>Roll</b>: each side rolls one 3-sided die (1, 2 or 3).\n\n" +
                "<b>Attack Points</b> and <b>Defense Points</b> are the totals of the fighting units' Attack and Defense. " +
                "<b>Attacker's Total</b> = die + Attack Points. <b>Defender's Total</b> = die + Defense Points. The higher Total wins. " +
                "On a tie each side takes 1 HP on one of its fighting units and the battle ends.\n\n" +
                "Cards and traits such as Iron Halberd or War Horn can be used at this moment; a popup asks.",
                null, BattleTile));
            s.Add(Page("Battle: damage and aftermath",
                "<b>Damage</b> = the winner's Attack Points minus the loser's Defense Points: at least 1, and at most 1 per winning unit that fought. Each unit takes at most 1 HP per battle, and every player picks which of their own units take it.\n\n" +
                "<b>Loser damage:</b> the loser always deals 1 HP back, except the Horde (Oblivious to Danger) and a side made only of Pilgrims.\n" +
                "Winning an attack raises <b>meters</b> such as Momentum; losing can lower them. After-battle effects like Spoils of War and Pillage happen next, in the order you choose.",
                null, BattleTile));
            s.Add(Page("Removing buildings, tokens and tiles",
                "An enemy's buildings, tokens and removable tiles can only be attacked while they are <b>isolated</b>: none of their owner's units are on the tile.\n\n" +
                "As a Battle action pick a tile where you have units and remove as many isolated enemy pieces as you have units there. No dice. Each building or token removed gives you <b>1 Authority</b>. " +
                "Coin Tokens and unflipped Fallen Leaves can never be removed this way."));
            s.Add(Page("Authority and winning",
                "Each faction scores Authority in its own way, listed on its faction tab. Crafting things, winning battles and removing enemy pieces often score too.\n\n" +
                "The first player to reach <b>30 Authority</b> wins immediately."));
            s.Add(Page("4. End phase",
                "At the end of your turn: meters tick (such as Hunger and Thirst for Glory), faction end-of-turn effects resolve, you draw any resource cards you are owed, " +
                "discard down to 6 relic cards (crafted ones count, you choose) and 6 resource cards, and the Excavation Area refills to 5 cards.\n\n" +
                "An End phase summary popup lists everything that happened. Close it and play passes to the next player."));
            s.Add(Page("Special units and abilities",
                "Unit abilities and species traits are listed on the unit's card. Click any unit to see the abilities it has <b>right now</b> and what each does.\n\n" +
                "When an ability needs a target, the Turn Guide asks you to pick it and the legal tiles light up green. Many abilities can be used once per turn; the Turn Guide tells you which are used up."));
            s.Add(Page("If a deck runs out, and comebacks",
                "If a deck is empty, shuffle its discard pile to make a new one.\n\n" +
                "If you lose every unit and building, the <b>comeback</b> rule lets you rebuild so you are never out of the game for good."));
            s.Add(Page("Every faction plays differently",
                "There are 11 factions, each with its own scoring, species traits and units. For example the Horde swarms with cheap Millions, the Penguins build Glacier Tiles and Iceberg Walls, " +
                "and the Carnivorous Queen grows Larvae into Chrysalises and evolves, spending Voracity on her powers.\n\n" +
                "Open <b>Factions</b> in the top bar for how each one at the table plays, phase by phase, and how to score off them.\n\n" +
                "That's everything. Click <b>Finish</b> to return to the menu and start a game. Good luck!"));
            return s;
        }
    }
}
