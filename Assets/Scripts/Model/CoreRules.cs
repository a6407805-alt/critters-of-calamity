using System.Collections.Generic;

namespace CrittersOfCalamity.Model
{
    /// <summary>
    /// The basic rules, short. The game handles setup, turn order, battle math and every faction's bookkeeping, so these
    /// pages only cover what a player decides: what to do on a turn and what each action does. Each faction's own rules
    /// are on its faction page (FactionGuides).
    /// </summary>
    public static class CoreRules
    {
        public class Section
        {
            public string Title;
            public string Body;
            public Section(string t, string b) { Title = t; Body = b; }
        }

        public static readonly List<Section> Sections = new List<Section>
        {
            new Section("How to win",
                "Be the first player to reach <b>30 Authority</b>. The game ends the moment anyone gets there.\n\n" +
                "Every faction earns Authority its own way (its faction page explains how). Every faction can also score by removing other " +
                "players' pieces: 1 Authority for a building or token, and more for special units (each faction page lists them).\n\n" +
                "If two players reach 30 at once, the player whose turn it is wins, or else the next in turn order."),

            new Section("Choosing factions",
                "The turn order is dealt at random, then factions are picked in reverse turn order: whoever goes last picks first. Each faction can be picked once.\n\n" +
                "<b>Draft mode</b> (4 players, chosen in the lobby): 6 factions are drawn at random. Everyone has 1 secret ban vote, and the faction with the most votes is banned. " +
                "On a tie, the factions with fewer votes drop out and everyone votes again between the tied ones. If the last two options draw twice, one of them is banned at random. " +
                "Then the 5 factions left are drafted in reverse turn order."),

            new Section("Your turn",
                "Every turn has four phases, always in this order. The tracker at the top shows where you are, and the Turn Guide on the left lists what you can do right now.\n\n" +
                "<b>1. Draw.</b> Draw 1 relic card. Some factions have Draw phase abilities too.\n\n" +
                "<b>2. Excavation.</b> You may do each of these once, in any order:\n" +
                " • <b>Unearth:</b> pay a card's cost to craft it straight from the Excavation Area on the table.\n" +
                " • <b>Craft:</b> pay for your faction's building and place it on a legal tile with no enemy units (the Turn Guide says where).\n" +
                " • <b>Assemble:</b> pay a card's cost to craft it from your hand.\n" +
                " • <b>Disassemble:</b> scrap a relic card for the resources printed on it.\n\n" +
                "<b>3. Main.</b> Take 3 actions, any mix, repeats allowed: <b>Move</b>, <b>Battle</b>, <b>Loot</b>, <b>Recruit</b>. Abilities called free don't use an action.\n\n" +
                "<b>4. End.</b> First you may <b>Quarry</b> (free, once per turn): mark a ruin where you have a unit and no enemy unit stands. If one of your units is still on it at the start of your next Excavation phase, you draw 1 relic card. Each ruin can be quarried only twice per game. Your End phase effects happen on their own and a popup lists what they did. Then you keep at most 6 resources (you pick which go back) and 6 relic cards " +
                "(crafted cards count), and the Excavation Area refills to 5.\n\n" +
                "Press <b>End Phase</b> to move on to the next phase, or the red <b>End Turn</b> button to finish the whole turn."),

            new Section("Moving",
                "A Move picks one tile with your units and moves any of them together to one adjacent tile (some abilities move further).\n\n" +
                "Stacking: a tile holds at most 6 of one faction's units, 12 units in all, from at most 4 factions, plus 1 building and 2 tokens. " +
                "If only some of your units fit, only that many move.\n\n" +
                "Some tiles and tokens slow units down: an Oil Token costs 2 actions to leave, a Gluttony Token can lure your units in to fight the Horde, and " +
                "an Iceberg Wall can't be crossed. When something blocks you, the warning above the bottom-left corner says why."),

            new Section("Battles",
                "A Battle is a fight with one other faction's units on a tile you share. It uses 1 Main phase action. You attack; they defend.\n\n" +
                "<b>Each side rolls a die from 1 to 3.</b> Attacker: die + total Attack. Defender: die + total Defense. Higher total wins; a tie " +
                "costs each side 1 HP.\n\n" +
                "<b>Damage.</b> The winner deals its Attack minus the loser's Defense: at least 1, at most 1 per winning unit, and each unit takes " +
                "at most 1 HP. The loser always deals 1 HP back (the Horde and a side of only Pilgrims don't).\n\n" +
                "Units at 0 HP are removed. Relic cards like Iron Halberd or Brass Shield are offered at the right moment. The game shows every step."),

            new Section("Looting",
                "Loot a tile that has your units and no enemy pieces, once per tile per turn:\n" +
                " • <b>Forest:</b> draw a resource (Wood, Stone or Gold).\n" +
                " • <b>Stream:</b> 50% Stone, 50% Gold.\n" +
                " • <b>Ruin:</b> 1 Stone.\n" +
                " • <b>Fallen Leaves:</b> 1 Wood.\n" +
                " • <b>Miasma Tile:</b> 1 Wood, 1 Stone or 1 Gold at random. Anyone can loot it.\n" +
                "Glacier Tile: 1 Stone for other factions (the Penguins fish there for Stone or Gold). Fire Tiles can only be looted by the Squirrels."),

            new Section("Relic cards and resources",
                "<b>Resources</b> are Wood, Stone and Gold (the Squirrels also use Charcoal). During your turn you can gather more than the cap, but in your End phase you keep at most <b>6 resources</b> (the Necromouser keeps 8; the Goat Cabal keeps 10 Gold and 6 others). You choose which ones go back to the resource deck.\n\n" +
                "<b>Relic cards</b> are the Ananke's leftovers. Each shows a cost, an effect and what it gives when disassembled:\n" +
                " • <b>When Crafted</b> cards do their effect once and are discarded.\n" +
                " • <b>Effect</b> cards stay with you as crafted cards (light green frame, Assembled band) until you use them.\n\n" +
                "You can hold more during your turn, but in your End phase you keep at most <b>6 relic cards</b>, crafted and uncrafted together, and you choose which to discard.\n\n" +
                "<b>On the table:</b> the Excavation Area (5 faceup cards you can Unearth), the Relic Deck, the Discarded Relics pile (click it to see " +
                "every discarded card) and, when the Squirrels play, the Burned Area."),

            new Section("Removing buildings and tokens",
                "A building, token or faction tile can only be attacked while it is <b>isolated</b>: none of its owner's units are on its tile. " +
                "Click a building to see whether it's protected.\n\n" +
                "As a Battle action on a tile where you have units, remove up to one isolated enemy building, token or tile for each of your units " +
                "there. No dice are rolled. Each building or token gives 1 Authority.\n\n" +
                "Coin Tokens and unflipped Fallen Leaves can't be removed.\n\n" +
                "<b>First round protection:</b> if another player destroys one of your buildings during the first round, you place a new one " +
                "for free on a legal tile (no building, no enemy units, the right terrain for it), with 1 basic unit."),

            new Section("Pieces and words",
                " • <b>Unit:</b> a piece that moves and fights. Stats are Attack / Defense / HP. Hover any piece to see them.\n" +
                " • <b>Basic unit:</b> placed by Recruit at your buildings. <b>Special unit:</b> summoned by an ability, one at a time.\n" +
                " • <b>Building:</b> where Recruit places your basic units. One per tile.\n" +
                " • <b>Token:</b> a marker with an effect on its tile. Two per tile.\n" +
                " • <b>Faction tile:</b> replaces a tile's terrain (Fire, Glacier, Miasma, Fallen Leaves, Capybara streams).\n" +
                " • <b>Supply:</b> your pieces not on the board. Removed pieces go back to it.\n" +
                " • <b>Free:</b> doesn't use one of your phase actions.\n" +
                " • <b>Remove:</b> take a piece off the board, back to its owner's supply."),

            new Section("If you're wiped out",
                "If you have no units at all on the board (no basic units and no special units; your buildings don't matter) in your Excavation phase, you may place your building and 2 basic units on a " +
                "forest tile with no enemy units for 1 Wood and 1 Stone, whatever your faction (the Papacy rebuilds its Citadel for the same cost instead, the Cockatrice hatches from its Egg, and the Necro-mouser has no building).\n\n" +
                "When a deck runs out, its discards are shuffled into a new deck.")
        };
    }
}
