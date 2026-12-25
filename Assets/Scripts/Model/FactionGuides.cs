using System.Collections.Generic;
using System.Text;

namespace CrittersOfCalamity.Model
{
    /// <summary>
    /// How to play each faction, written for someone sitting down for the first time. Used by the Objective panel (the
    /// short version), the Factions pages (the full turn walkthrough), the start-of-game goal screen and the Turn Guide
    /// (where your building can go).
    /// </summary>
    public static class FactionGuides
    {
        public class Step
        {
            public string Name;   // the ability or action, as the Turn Guide names it
            public string When;   // when and how to use it, in plain words
            public Step(string name, string when) { Name = name; When = when; }
        }

        public class Guide
        {
            public string Description;   // what kind of faction this is
            public string Objective;     // how it reaches 30 Authority
            public string Engine;        // how the abilities feed each other
            public Step[] Draw, Excavation, Main, End;
            public Step[] Mechanics;     // words and pieces only this faction uses
            public Step[] OffTurn;       // abilities that go off on other players' turns
            public string Watch;         // the mistake to avoid
            public string BuildWhere;    // where its building can go (Turn Guide hint)

            /// <summary>The older one-line plan (used by the goal screen).</summary>
            public string Plan => Objective;
        }

        public const string Objective = "Be the first player to reach 30 Authority. The game ends the moment anyone gets there.";

        /// <summary>The rule every faction shares at the end of a turn.</summary>
        public const string EndCleanup = "Cleanup: keep at most 6 relic cards (crafted ones count) and 6 resources. You choose which relic cards to discard and which resources go back to the deck. The Excavation Area refills to 5.";

        static Step S(string n, string w) => new Step(n, w);

        static readonly Dictionary<FactionId, Guide> Guides = new Dictionary<FactionId, Guide>
        {
            [FactionId.CurlyTail] = new Guide
            {
                Description = "A warband led by a ferocious boar. Strong early, it wins by attacking and by dressing Curly Tail in golden gear.",
                Objective = "Forge golden items for Curly Tail (2 Authority each, five items) and win battles once Momentum is at Level 2 (1 Authority per win). Removing enemy buildings, tokens and special units scores too.",
                Engine = "Battles you start and win raise Momentum, and Pillage pays you a resource for each win. Those resources pay for golden gear, and the gear makes Curly Tail strong enough to keep winning. Loyalty pulls your Warbands back to Curly Tail when the fight moves on.",
                Draw = new[] { S("Draw", "You draw 1 relic card. If Curly Tail was knocked out, he returns now at a War Party with 1 HP and 1 Warband.") },
                Excavation = new[]
                {
                    S("Forge", "Once per Excavation phase, pay Gold to forge a golden item onto Curly Tail: Sword (1 Gold, +1 Attack), Chest Plate (1 Gold, +2 Defense), War Axe, Gauntlet, Crown (2 Gold each). Each is worth 2 Authority the first time."),
                    S("Craft a War Party", "1 Wood and 1 Stone on a tile with a Warband. Recruit places a Warband at every War Party.")
                },
                Main = new[]
                {
                    S("Move and Battle", "Bring Curly Tail and Warbands next to an enemy and attack. Each win you start raises Momentum; a loss drops Momentum and Hunger to 0."),
                    S("Spoils of War and Pillage", "Your first win each turn gives 1 Wood or Stone. From Momentum Level 1, Pillage draws 1 random resource after every win and Hunger drops by 1."),
                    S("Taunt", "At Thirst for Glory 3: pull an enemy basic unit within 2 tiles one tile closer, and start a free battle if it lands on Curly Tail."),
                    S("Loyalty", "Free, once per Main phase: every Warband on one tile moves 1 tile closer to Curly Tail."),
                    S("Recruit", "1 Warband at every War Party.")
                },
                End = new[]
                {
                    S("Meters", "At the end of your Main phase Thirst for Glory goes up, then Curly Tail eats resources equal to his Hunger, then Hunger goes up. If you can't feed him, he loses 2 Momentum and 2 Thirst for Glory, and Hunger drops to 0.")
                },
                Mechanics = new[]
                {
                    S("Momentum", "Goes up when your side attacks and wins. At Level 1 it unlocks Pillage: draw 1 random resource card after each win, and Hunger drops by 1. At Level 2, every win is also worth 1 Authority."),
                    S("Hunger", "Rises every turn. Curly Tail eats 1 resource at Levels 1 and 2, and 2 at Levels 3 and 4. Losing a battle you started, or not being able to feed him, resets it."),
                    S("Thirst for Glory", "Rises every turn. At Level 2 Curly Tail moves 2 tiles; at Level 3 he can Taunt."),
                    S("Strategic Retreat", "When Curly Tail is removed, all three meters drop to 0 and he sits out until your next Draw phase.")
                },
                OffTurn = new[]
                {
                    S("Strategic Retreat", "If Curly Tail is removed, he is set aside instead: you lose 2 resources and up to 2 golden items, all three meters drop to 0, and he returns at 1 HP with 1 Warband on a War Party at the start of your next Draw phase."),
                    S("Winning on defense", "Spoils of War (your first win each turn) and Pillage (Momentum 1+) also happen when you win a battle someone else started."),
                },
                Watch = "Losing a battle you started resets Momentum and Hunger. Attack when the numbers are on your side.",
                BuildWhere = "War Party: on a tile with one of your Warbands."
            },
            [FactionId.HordeOfTheMillions] = new Guide
            {
                Description = "An endless swarm of rabbits. Weak one by one, impossible to clear out, and always foraging on someone else's tile.",
                Objective = "Every 2 Burrows on the board give 1 Authority at the start of each of your End phases. Groups of 3 Millions on tiles with enemy pieces give up to 1 more each turn. A Plague: Tribute card drawn by a player who shares a tile with you gives you 2 Authority.",
                Engine = "Burrows make Millions for free every turn (Out of Hibernation) and through Recruit. Millions crowd onto enemy tiles, where they multiply on their own (Prolific Creatures), score On the Search for Food and make enemies draw Forage cards. More Burrows means more income and more rabbits.",
                Draw = new[] { S("Draw", "You draw 1 relic card.") },
                Excavation = new[]
                {
                    S("Craft a Burrow", "1 Wood, on a tile with a Millions unit and no enemy units. Every pair of Burrows is 1 Authority every turn."),
                    S("Craft a Catapult", "Any player: 1 Stone and 1 Wood on a tile with Millions and your units. It flings 1 to 3 Millions (you choose how many) up to 3 tiles.")
                },
                Main = new[]
                {
                    S("Recruit", "1 Millions at every Burrow."),
                    S("Move", "Send groups of 3 or more onto tiles with enemy pieces."),
                    S("Other People's Gluttony", "Discard 1 Gold to put a Gluttony Token on a Millions tile. Once per turn in your End phase, a Gluttony Token lures 1 enemy unit from next door onto it, and that unit must fight your Millions there."),
                    S("Summon the King", "1 Gold, 1 Stone, 1 Wood: the King appears at a Burrow and every other player draws a Forage card. With the King on the board, Multiply places 1 Millions anywhere once per turn.")
                },
                End = new[]
                {
                    S("Burrow Effect", "1 Authority for every 2 Burrows."),
                    S("Burrow Upkeep", "Discard 1 Wood or Stone for every 2 Burrows; each one you can't pay removes 2 Burrows."),
                    S("Out of Hibernation", "Every Burrow with fewer than 3 Millions gets 1 more."),
                    S("On the Search for Food", "1 Authority for every 3 Millions on a tile with enemy pieces, at most 1 a turn.")
                },
                Mechanics = new[]
                {
                    S("Forage", "Another player who ends their turn sharing a tile with Millions draws a Forage card. Plague: Tribute gives you 2 Authority; other Plague cards spread Millions or sickness."),
                    S("Prolific Creatures", "At the start of the next player's Main phase, every tile with your Millions and an enemy piece gets 1 more Millions (up to 3)."),
                    S("Oblivious to Danger", "When the Horde loses a battle it doesn't take the loser's 1 HP of damage.")
                },
                OffTurn = new[]
                {
                    S("Forage", "In each other player's End phase, if they have units on a tile with a Millions, they draw a Forage card and it happens to them (Plague cards can summon Millions onto their tiles or pay you Authority)."),
                    S("Swarming the King and Catapults", "When the King is summoned or a Catapult lands Millions on someone's pieces, those players draw Forage cards too.")
                },
                Watch = "Upkeep grows with your Burrows. Keep enough Wood and Stone, or you lose Burrows two at a time.",
                BuildWhere = "Burrow: on a tile with your Millions and no enemy units."
            },
            [FactionId.PlatypusPapacy] = new Guide
            {
                Description = "A holy order whose Pilgrims die for the cause, building Faith until the Platy-Pope calls a Crusade that only gets stronger.",
                Objective = "Pilgrims that end a move on an enemy tile martyr themselves for 1 Faith. At 5 Faith, Alms levels up the Platy-Pope for 3 Authority and starts a Crusade. Higher levels unlock more ways to score.",
                Engine = "Faith is the fuel: Martyrdom, Indulgences (Gold), Holy Relics and Crusade victories fill it, and Alms spends it to level the Platy-Pope. Each level adds Crusaders to Recruit and new powers (Crucifixion at 3, Conversion at 4, Faith to Authority at 5), and every level-up starts a 2-turn Crusade.",
                Draw = new[] { S("Prophetic Vision", "Look at the top 3 relic cards, keep 1 and put the others on the bottom.") },
                Excavation = new[]
                {
                    S("Platy-Pope returns", "If he was removed and the Citadel stands, he comes back at the Citadel (Level 1, Faith 0)."),
                    S("Rebuild the Citadel", "If it was destroyed: 1 Wood and 1 Stone, with 1 Pilgrim and 1 Crusader.")
                },
                Main = new[]
                {
                    S("Recruit", "At the Citadel: 1 Pilgrim, plus 1 Crusader from Level 1 and 2 more from Level 3."),
                    S("Martyrdom", "Move Pilgrims onto tiles with enemy units. Each one there can be removed for 1 Faith."),
                    S("Indulgences", "Discard 1 Gold for 2 Faith."),
                    S("Alms", "At 5 Faith: the Platy-Pope goes up 1 level, you gain 3 Authority and a Crusade starts."),
                    S("Holy Relic Token", "With a Crusader on the board: 1 Wood, 1 Stone, 1 Gold for 1 Authority now and 1 Faith every End phase."),
                    S("Crucifixion, Conversion, Faith to Authority", "Level 3: remove a Pilgrim for 1 Faith. Level 4: turn an enemy basic unit into a Pilgrim for 2 Faith. Level 5: spend 5 Faith for 1 Authority.")
                },
                End = new[] { S("Holy Relics", "Each Holy Relic Token gives 1 Faith (5 at most).") },
                Mechanics = new[]
                {
                    S("Faith", "A meter from 0 to 5. Anything above 5 is lost, so spend it."),
                    S("Crusade", "Lasts your next 2 turns (a box beside the board counts the turns left): Crusaders get +1 Attack, removing enemy buildings, tokens and specials gives 1 extra Authority, and wins give Faith. From Platy-Pope Level 2, each enemy unit your Crusaders remove scores 1 Authority (and enemies score 1 per Crusader they remove)."),
                    S("Unyielding", "Platy-Pope never moves. Removing him gives the remover 2 Authority and costs you 1.")
                },
                OffTurn = new[]
                {
                    S("Crusade Faith", "During a Crusade, every battle your side wins gives 1 Faith, even one someone else started."),
                    S("Platy-Pope falls", "If an enemy removes the Platy-Pope during a Crusade, you lose 1 Authority. He comes back in your next Excavation phase.")
                },
                Watch = "Keep the Citadel safe. Without it the Platy-Pope can't come back and you can't Recruit.",
                BuildWhere = "The Citadel: rebuild it on a forest or stream tile if it was destroyed."
            },
            [FactionId.TroubleMakingTanukis] = new Guide
            {
                Description = "Mischievous coin collectors who scamper around the forest hiding pranks and traps under fallen leaves.",
                Objective = "Carry Coin Tokens to your Shrines. Each Coin that reaches a Shrine is worth 3 Authority, and there are 12 on the board.",
                Engine = "Fallen Leaves let Tanukis move an extra tile, so laying leaves toward Coins makes every trip faster. Shrines built close to Coins shorten the trip again, and a Shrine built right on a Coin scores it at once. Leaves also hide Prank and Trap tiles that slow down anyone chasing you.",
                Draw = new[]
                {
                    S("Belly Drums", "With the Band on the board: place Fallen Leaves on up to 2 tiles that hold Coins.")
                },
                Excavation = new[] { S("Craft a Shrine", "2 Wood on a forest or Fallen Leaves tile with a Tanuki or the Band. A Shrine on a Coin scores it right away.") },
                Main = new[]
                {
                    S("Move", "Tanukis pick up Coins on their tile (up to 2) and carry them. Moves that end on Fallen Leaves go 1 tile further."),
                    S("Scampering", "Once per Main phase: a random Fallen Leaves tile on a forest tile with a Tanuki or the Band."),
                    S("Summon the Band", "3 Tanukis on one tile and 1 Gold: they become A Band of Troublemakers (2/2/3)."),
                    S("Taiko Drum", "1 Main action, with the Band on a tile with an enemy: a Tanuki runs in free from an adjacent forest or Fallen Leaves tile, the Band battles there, then the Band and its Tanukis slip to an adjacent tile you pick and may drop a Fallen Leaves tile on it."),
                    S("Switcheroo", "Free, once per Main phase, with the Band or a Tanuki on the board: two of your Fallen Leaves tiles (flipped too) swap places."),
                    S("Recruit", "1 Tanuki at every Shrine.")
                },
                End = new[] { S("Nothing special", "Your End phase is only the shared cleanup.") },
                Mechanics = new[]
                {
                    S("Coin Tokens", "Can't be destroyed. A Coin on a tile with your Tanukis always travels with them, unless 3 or more units of one enemy faction guard it."),
                    S("Fallen Leaves", "Face down they are Prank or Trap. An enemy ending a move on one flips it: Prank drops a Coin, Trap freezes their units for a turn."),
                    S("Quick Feet", "When Tanukis are hit on a crowded tile, the survivors scatter and leave leaves behind.")
                },
                OffTurn = new[]
                {
                    S("Fallen Leaves flip", "When an enemy group ends a move on a hidden Fallen Leaves tile, it flips. A Trap Leaf stops those units moving for the rest of that turn and their next turn; a Prank Leaf drops a Coin Token there."),
                    S("Quick Feet", "When 1 HP or more is dealt to your Tanukis on a tile with 2 or more Tanukis, the survivors scatter to adjacent tiles with no enemy units and leave a Fallen Leaves tile behind. In a Taiko Drum battle they don't scatter: you just place 1 random Fallen Leaves tile."),
                    S("No Honor Amongst Troublemakers", "If the Band is removed, it splits into up to 3 Tanukis on the forest and Fallen Leaves tiles around it.")
                },
                Watch = "An unguarded Shrine is easy Authority for enemies. Keep a Tanuki on it or nearby.",
                BuildWhere = "Shrine: on a forest or Fallen Leaves tile with a Tanuki or the Band."
            },
            [FactionId.Necromouser] = new Guide
            {
                Description = "A late-game hoarder that collects the dead from every fight near its Miasma and raises them as undead horrors.",
                Objective = "Hold Dead in your Cauldron (1 Authority for every 2 Dead each End phase, at most 2) and spend them on special units worth 1 or 3 Authority when summoned.",
                Engine = "Any unit removed on or next to a Miasma Tile, anyone's, adds Dead to the Cauldron. Arise turns Dead into Skeletons, and Skeletons can become new Miasma Tiles (Spread the Bad News), which widens the area where Dead are collected. Spending Gold on equipment also spreads Miasma (Plague).",
                Draw = new[] { S("Necrosis", "Draw phase only: explode a Bloat for 1 HP to every enemy unit on its tile (more with Locket of Memory and Ring of Favor).") },
                Excavation = new[] { S("No building", "You have no building and can't Recruit. Use your relic actions and save resources (you keep 8).") },
                Main = new[]
                {
                    S("Arise", "Once per turn: 1 Dead becomes a Skeleton on a Miasma Tile or on the Necromouser's tile."),
                    S("Spread the Bad News", "Once per turn: remove a Skeleton to put a Miasma Tile where it stood."),
                    S("Necromancy", "Once per turn, with the Necromouser on the board: Bloat (1 Dead, 1 Authority), Vanguard (3 Dead, 3 Authority) or Brute (3 Dead, 3 Authority)."),
                    S("Equipment", "Lockets, Rings, Helmets, Shields, Swords and Boots for your specials. Spending Gold lets you place another Miasma Tile."),
                    S("Battle", "Fight near Miasma, where every removal fills the Cauldron.")
                },
                End = new[] { S("Undead Shackles", "1 Authority for every 2 Dead in the Cauldron, at most 2.") },
                Mechanics = new[]
                {
                    S("Cauldron and Dead", "An off-board pile. Each removal event near Miasma adds 1 Dead per faction."),
                    S("Miasma Tiles", "Always active. The first unit removed on or next to one brings out the Necromouser himself, with 2 Skeletons, on a tile next to where it fell (you pick)."),
                    S("Cowardice", "Necromouser can't be attacked while your units share his tile.")
                },
                OffTurn = new[]
                {
                    S("The Cauldron", "Whenever any unit is removed on or next to a Miasma Tile, on anyone's turn, 1 Dead per faction goes into your Cauldron."),
                    S("Necromouser awakens", "The first unit removed near your Miasma brings the Necromouser out with 2 Skeletons on a tile next to where it fell; you pick the tile."),
                    S("Cowardice", "If the Necromouser drops to 0 HP he flees at 1 HP to a tile 2 away that you choose and places up to 3 Miasma Tiles on the adjacent tiles you choose. The player who knocked him down scores 1 Authority, and removing any of his summons scores 1.")
                },
                Watch = "Spending Dead lowers your End phase income. Summon when the Authority is worth more than what you give up.",
                BuildWhere = "Necromouser has no building."
            },
            [FactionId.FirestartingSquirrels] = new Guide
            {
                Description = "Arsonists who burn the forest down and profit from the chaos.",
                Objective = "Your Fire Tiles burn every End phase. Score 1 Authority per 1 HP of fire damage and per 2 enemy units driven out (Flames of War, up to 3), 1 per Gold card you burn, and 1 per relic card you burn that costs Gold to craft.",
                Engine = "Charcoal (from looting Fire Tiles) pays for Acorn Firestarters and the Pyromaniac's Oil Spills. Firestarters start fires next to enemies; Oil lets fire take any tile, ruins, streams and other factions' tiles included. Each Fire Tile spreads once and burns out after 2 of your End phases, so keep lighting new ones.",
                Draw = new[] { S("Draw", "You draw 1 relic card.") },
                Excavation = new[]
                {
                    S("Craft an Acorn Firestarter", "Uses your Craft action: 1 Charcoal and 1 Wood. It sits with your crafted cards until you light it. It takes your whole Excavation phase: no unearthing, assembling or Bunker that turn."),
                    S("Craft a Bunker", "2 Stone on a tile with a Squirrel. Fire never harms the Bunker or the Squirrels on its tile.")
                },
                Main = new[]
                {
                    S("Light an Acorn Firestarter", "Once per turn: a Fire Tile on a forest tile with a Squirrel (or any tile with Oil)."),
                    S("Unquenchable Spirit", "1 action: a Squirrel on a Fire Tile loots it for 1 Charcoal."),
                    S("Disruption", "At most 3 times per game: burn 1 of your resources and 1 Excavation card."),
                    S("Pyromaniac", "Summoned free on a Fire Tile while 2 or more Fire Tiles are on the board. Immune to fire, places fires (Pyromancy: burn any 1 resource), moves them (Flameweaver) and spills Oil (1 Charcoal: an Oil Token on a tile next to him; that tile can become a Fire Tile whatever it is).")
                },
                End = new[]
                {
                    S("Fire Tiles burn", "Each one burns a building or token, drives out enemy units (1 HP to each that ends on a Fire, forest or ruin tile), spreads once in its life to an adjacent forest or Oil tile, and burns the top resource."),
                    S("Flames of War", "Score from the damage the fire did and the enemies it drove out."),
                    S("Burn out", "A Fire Tile that has burned in 2 of your End phases leaves the board.")
                },
                Mechanics = new[]
                {
                    S("Fire Tile", "Hurts units that enter (unless they pay 1 Stone to put it out). Only Squirrels can loot it (for Charcoal). Enemies can put it out with 1 Stone for 1 Authority. It burns out after 2 rounds."),
                    S("Burned Area", "Cards burned by Squirrel effects leave the game. See them on the table."),
                    S("Charcoal", "A resource only Squirrels use.")
                },
                OffTurn = new[]
                {
                    S("Fire Tiles hurt", "When other players move onto one of your Fire Tiles, 1 of the units that entered takes 1 HP, unless that player pays 1 Stone to put the fire out."),
                    S("Thaw", "At the start of your Draw phase, Glacier Tiles next to your Fire Tiles melt back into the tiles they were.")
                },
                Watch = "Fire hurts your own units too unless they're in a Bunker or are the Pyromaniac.",
                BuildWhere = "Bunker: on a tile with one of your Squirrels."
            },
            [FactionId.CapybaraCaravan] = new Guide
            {
                Description = "Peaceful hosts and traders who grow the river network and profit from everyone passing through.",
                Objective = "Score 1 Authority each End phase when any player has a Guest at your Wallows (Customary Greeting, at most 1 per turn) and 1 for every Traded Good sold by your Trader.",
                Engine = "Wallows on busy streams turn visitors into Guests, and each turn a Guest is on the board scores you Customary Greeting. The Trader walks to other players so they can buy, and each sale also places their unit at your Wallow as a Guest. Dredge keeps the stall stocked with goods people want.",
                Draw = new[] { S("Draw", "You draw 1 relic card.") },
                Excavation = new[]
                {
                    S("Craft a Wallow", "1 Wood and 1 Stone on a tile with one of your Capybaras on it."),
                    S("Bring Back the Trader", "If he was removed: discard 2 relic cards to place him at a Wallow.")
                },
                Main = new[]
                {
                    S("Peddling", "Once per turn, free: move the Trader 2 land tiles or 3 stream tiles, toward other players."),
                    S("Dredge", "Discard a relic card to swap a card in the Trader's stall for any Traded Good."),
                    S("Mellow", "When the Trader is attacked, he deals no damage back."),
                    S("Passing Through", "The Trader never stops other players building or looting on his tile."),
                    S("Capybara Forage", "Once per turn, a Capybara on a stream draws a relic card."),
                    S("Riverkeeper", "With 2 Wallows: 1 Stone and 2 Gold, a 0/0/3 special unit. Capybaras on its tile get +1 Attack. Deceivers: a guest that destroys a Wallow, attacks a Capybara unit or deals damage to one becomes a Deceiver, and so does every other guest of that faction: never a guest again, and the Riverkeeper can drown them."),
                    S("Riverkeeper's Pact", "Once per turn with the Riverkeeper on the board, buy 1 of his gear: Deluge (1 Stone, his tile becomes a river), Gracious Host (1 Wood, once per turn and once per player each game: a player with no Guest places 1 of their basic units at one of your Wallows as a Guest) or Retribution (1 Gold, on a stream: the Riverkeeper drowns a basic Deceiver on his tile for 1 HP, +1 Authority)."),
                    S("Recruit", "1 Capybara at every Wallow.")
                },
                End = new[] { S("Customary Greeting", "1 Authority if any player has a Guest (at most 1 per turn).") },
                Mechanics = new[]
                {
                    S("Peaceful", "The Capybara Trader never attacks. Your other capybaras can still start battles. A guest you attack stops being a guest, but isn't a Deceiver."),
                    S("Guest", "An enemy unit at a Wallow with a Capybara, on the Riverkeeper's tile, or placed after buying. Your own units are never Guests. A Guest has +1 Defense (a Deceiver loses it). You score Customary Greeting for it. Guests don't stop you from looting their tile or building a Wallow there."),
                    S("Traded Goods Stall", "3 cards the Trader sells. You gain 1 Authority for each sale."),
                    S("Semiaquatic", "One Move action carries Capybaras across 2 stream tiles.")
                },
                OffTurn = new[]
                {
                    S("Watering Hole", "Enemy units that move onto a tile with your Wallow and a Capybara, or onto the Riverkeeper's tile, become Guests (+1 Defense), and you score Customary Greeting for them."),
                    S("Guests never block you", "Guests don't stop you looting their tile or building a Wallow there, and your Capybaras and Wallow don't stop a guest's owner looting or building there either.")
                },
                Watch = "You're weak in battle. Removing the Trader, a Wallow or the Riverkeeper gives enemies Authority.",
                BuildWhere = "Wallow: on a stream or forest tile with one of your Capybaras on it."
            },
            [FactionId.BriaredFlower] = new Guide
            {
                Description = "A single deadly flower that hurls thorns across the board and scatters seeds wherever they land.",
                Objective = "Hit enemies with Thistle Barrage (1 Authority per 2 HP of damage) and spread Thorned Saplings across many tiles (Pollination: 1 Authority at 4 or more tiles).",
                Engine = "Every Barrage plants new Saplings next to its target, so attacking also spreads you for Pollination. Saplings and Prickly Thickets feed Thorns back to the Briar (Sun Eater, Consume Thicket). Propagation plants Thorn Seed Tokens, and 2 on one forest tile let Bloom Forth raise a second Briar. When a Briar's Thorns run out, it turns frenzied and still fights.",
                Draw = new[] { S("Draw", "You draw 1 relic card.") },
                Excavation = new[] { S("Craft a Prickly Thicket", "2 Wood on a forest tile with a Sapling or the Briar. Standing on one gives Barrage +1 range."),
                    S("Bloom Forth", "Your whole Excavation phase: remove 2 Thorn Seed Tokens on a forest or Fallen Leaves tile to summon a Briar there with 3 Thorns (your second Briar only comes this way).") },
                Main = new[]
                {
                    S("Thistle Barrage", "Up to twice: hit a tile within 3 tiles (4 from a Thicket). 1 Thorn and 1 resource per unit, 1 HP each, then Saplings appear next to it. The owner picks which units are hit."),
                    S("Clear structures", "A Barrage can instead remove unguarded enemy buildings and tokens for 1 Thorn and 1 resource: 1 Authority each, plus 1 extra Authority for clearing."),
                    S("Sun Eater", "Remove 2 Saplings near a Briar and 2 resources (your choice) to give it 2 Thorns."),
                    S("Bursting Into Bloom", "1 Main action: remove a Sapling on a tile with an enemy unit to deal it 1 HP."),
                    S("Furious Lashing", "At 0 Thorns: 1 HP to an enemy on or next to the Briar."),
                    S("In Half Bloom", "If no Briar is on the board: 2 resources and 3 Saplings bring one back at a Thicket."),
                    S("Propagation", "1 Main action and 1 Wood: place a Thorn Seed Token on a forest or Fallen Leaves tile up to 3 tiles from a Briar."),
                    S("Wither", "Once per Main phase: a Briar removes itself. Gain 1 Wood and place 2 Thorn Seed Tokens on a forest tile up to 3 tiles away. Use it to escape when you are boxed in."),
                    S("Recruit", "1 Sapling at every Prickly Thicket.")
                },
                End = new[] { S("Pollination", "Saplings on 4 or more different tiles: 1 Authority.") },
                Mechanics = new[]
                {
                    S("Thorns", "Each Briar's own ammunition (the first starts with 6). Each Thorn can also block 1 HP of damage."),
                    S("Frenzied Bloom", "At 0 Thorns the Briar gets +3 Attack and Furious Lashing."),
                    S("Rooted in Place", "The Briar moves only 1 tile per turn. The Briar, Thorned Saplings and Thorn Seed Tokens can only be placed, recruited, moved or pushed onto forest or Fallen Leaves tiles (never Fire, stream, ruin, Glacier or Capybara Stream Tiles).")
                },
                OffTurn = new[]
                {
                    S("Last Gasp", "If the Blooming Briar is removed at 0 Thorns, it deals 1 HP to an enemy unit on its tile and a Thorned Sapling sprouts on an adjacent forest or Fallen Leaves tile."),
                    S("Rooted", "Your plants can only ever be on forest or Fallen Leaves tiles. An effect that would push them anywhere else leaves them where they are.")
                },
                Watch = "Plan the Briar's position a turn ahead; it can't run.",
                BuildWhere = "Prickly Thicket: on a forest tile with your Thorned Sapling or the Briar."
            },
            [FactionId.GoatCabal] = new Guide
            {
                Description = "An occult cabal that sacrifices its own flock to bind demons, which reshape the board as long as the Cabal keeps paying.",
                Objective = "You start with 3 Authority. Grimoire cards read every turn give (or take) Authority, the Effigy Offering turns Goats into Authority, and demons earn more: 2 Authority the first time you summon each one, A Gift from Midian, Greed from Lord of War.",
                Engine = "Goats are your currency. Purging them (Sparagmos, Invocation, Effigy Offering) fills Purgatory, and Purgatory pays for demons. Summoning Circles recruit more Goats to purge. Each demon has a Binding cost every End phase; if you don't pay it, it turns on you.",
                Draw = new[]
                {
                    S("Secrets of the Ancients", "After you draw, the top Grimoire card is read and applied. If you can't pay its cost, it fizzles.")
                },
                Excavation = new[]
                {
                    S("Effigy Offering", "Once: Purge a Goat on your Effigy tile for 1 Gold or 1 Authority."),
                    S("Effigy", "Return 1 Purged to place an Effigy Token on a Summoning Circle (1 Effigy per tile)."),
                    S("Craft a Summoning Circle", "On a tile with 5+ Goats: Purge 1 and pay 1 Wood and 1 Stone.")
                },
                Main = new[]
                {
                    S("Sparagmos", "Once per turn: Purge 1 Goat from a Summoning Circle."),
                    S("Invocation", "Purge a Goat and pay 1 Wood and 1 Stone to place an Invocation Token on a Summoning Circle."),
                    S("Canto Inferno", "Remove the token and pay a demon's cost in Purged: Faust (2), Midian (2), Serpentine Sovereign (3), Lord of War (3), Horned Beast (5). Faust also costs 1 Wood, and Midian also costs 1 relic card from your Hand. The first time you summon each demon you gain 2 Authority."),
                    S("Recruit", "1 Goat at every Summoning Circle.")
                },
                End = new[] { S("Bindings", "Each demon's Binding is checked. Pay it, or the demon is Unbound and its penalty hits you. Appeasement: remove 2 Goats from Purgatory to keep a demon bound instead. You can keep 10 Gold.") },
                Mechanics = new[]
                {
                    S("Purgatory", "An off-board card where Purged Goats wait. Demons are paid for by returning Purged Goats to your supply."),
                    S("Grimoire", "Your own deck, read one card per Draw phase."),
                    S("Suspicion", "Enemies need at least as many units as there are Goats to move onto a Summoning Circle.")
                },
                OffTurn = new[]
                {
                    S("Greed (Lord of War)", "Every battle the Lord of War wins, on anyone's turn, you take 1 Authority or 1 Gold."),
                    S("Fear (Lord of War)", "Enemy units on his tile have -1 Defense."),
                    S("Subservience (Horned Beast)", "A player under a Subservience restriction pays it in their own Draw phase.")
                },
                Watch = "Some Grimoire cards and Bindings cost Authority. Keep a cushion.",
                BuildWhere = "Summoning Circle: on a tile with 5 or more of your Goats (Purge 1), or on any tile but a stream with one of your demons and no enemy units."
            },
            [FactionId.CarnivorousQueen] = new Guide
            {
                Description = "A lone predator that stalks stragglers, wraps them in silk and evolves through five stages as she feeds.",
                Objective = "Ensnare enemy basic units on the Queen's tile (1 Feeding each) and evolve (4 Authority each time). Law of Nature turns your own Larvae into healing, Feeding and Voracity, so you evolve sooner.",
                Engine = "Ensnaring costs Voracity and fills Feeding. At 2, 4, 7 and 9 Feeding she evolves in your Draw phase, which refills 5 Voracity, makes her stronger (and 5% bigger) and drafts a Mutation. Stage 5 is Pinnacle. Recruit lays Eggs at your Chrysalises, Swarm hatches Eggs into Larvae, and Ensnared units hatch into Larvae too. Larvae feed Law of Nature, Verdant Voracity and Darwinism. The Queen moves 2 forest tiles per Move action when she goes alone.",
                Draw = new[]
                {
                    S("Hatching", "Every Ensnared becomes one of your Larvae."),
                    S("Survival of the Fittest", "In your Draw phase, at 2, 4, 7 or 9 Feeding and only while the Queen is on the board: evolve, gain 4 Authority and 5 Voracity, and draft a Mutation."),
                    S("Swarm", "Once (twice with Thoracic Hinges): an Egg Token becomes a Larvae."),
                    S("Thoracic Hinges (mutation)", "Once per turn (Draw or Excavation): discard any 1 resource for an Egg Token on the Queen's tile.")
                },
                Excavation = new[] { S("Place a Chrysalis", "2 Wood and 1 Stone on a forest tile at least 2 tiles away from every enemy unit. You can't Unearth or Assemble relics."), S("Pupate (mutation)", "Once: discard any 2 resources to place a Chrysalis on a legal tile.") },
                Main = new[]
                {
                    S("Move", "1 action: the Queen moving on her own can go 2 tiles if both are forest. Larvae move 1."),
                    S("Nesting", "Once per turn: discard a relic card for an Egg Token on a Chrysalis tile (until you draft Thoracic Hinges)."),
                    S("Ensnare", "Once per turn, 1 action and 1 Voracity: remove a basic enemy unit on her tile for 1 Feeding. The Abdomen mutation lifts the once-per-turn limit and makes the first Ensnare each turn free."),
                    S("Verdant Voracity", "2 Voracity: jump to a tile with one of your Larvae (it is removed), no action used."),
                    S("Law of Nature", "Once per turn: eat a Larvae on her tile to heal 1 HP and gain 1 Feeding and 2 Voracity."),
                    S("Darwinism", "If she was removed: an Egg and a Larvae bring her back at a Chrysalis."),
                    S("Recruit", "1 Egg Token at every Chrysalis.")
                },
                End = new[] { S("Nothing special", "Your End phase is only the shared cleanup.") },
                Mechanics = new[]
                {
                    S("Voracity", "Up to 15. Spent on abilities; only evolving refills it."),
                    S("Feeding", "Rises when she removes or Ensnares units. It decides when she evolves."),
                    S("Ensnared", "A wrapped enemy unit on the board. It deals no damage back, and you can't put your damage on it while anything else of yours is in the battle. If it takes HP damage first, it turns back into its old owner's unit.")
                },
                OffTurn = new[]
                {
                    S("Membranous Wings", "If you drafted it, after the Queen survives a battle she started (not one where she was attacked), or Ensnares, you may spend 1 Voracity to fly her up to 2 tiles for 1 Authority."),
                    S("Ensnared turn back", "If HP damage is dealt to an Ensnared, it turns back into the unit it was, for the player it belonged to. Someone attacking a tile with Ensnared and your other units picks one: battle the Ensnared to free them, or attack your other units.")
                },
                Watch = "Voracity runs out fast. Spend it on Ensnare first.",
                BuildWhere = "Chrysalis: on a forest tile at least 2 tiles away from every enemy unit."
            },
            [FactionId.GlacierKingdom] = new Guide
            {
                Description = "Penguins who freeze the forest into an icy fortress, wall it with icebergs and send avalanches through anyone nearby.",
                Objective = "Score 1 Authority every time one of your effects pushes another faction's units or tokens off a tile (Cold Shoulder): spreading ice, Slip and Slide, and Avalanches.",
                Engine = "Ice Age spreads a Glacier Tile every Draw phase, shoving enemies off it. Penguins slide across the ice to shove more, and the Snowfall builds up over turns until an Avalanche pushes every enemy within 2 tiles 1 tile away. The more ice, the further you reach.",
                Draw = new[]
                {
                    S("Ice Age", "Place a Glacier Tile next to your ice; enemies on it are pushed off."),
                    S("Snowfall or Avalanche", "Once per Draw phase, pick one. Snowfall: start the snow (Level 1) or raise it a level; Level 2 builds into a Snowman for 1 Authority (No, Snow Day!). Avalanche: bring the Snowman down: every enemy unit and token within 2 tiles is pushed 1 tile; Penguins stay put. You have 1 Snowfall Token of each level.")
                },
                Excavation = new[]
                {
                    S("Craft an Igloo", "1 Wood and 1 Stone on a Glacier Tile with a Penguin."),
                    S("Frozen Harbor", "1 Wood and 1 Stone on an outer-ring tile (the sea) with your Penguin, or a stream-side Glacier Tile: 1 extra Excavation action every turn."),
                    S("Iceberg Wall", "Twice per Excavation phase: 1 Stone for a wall on a Glacier Tile's edge. Nothing moves across it.")
                },
                Main = new[]
                {
                    S("Slip and Slide", "1 Move action, from the Turn Guide: click a Glacier Tile with your Penguins, then a Glacier Tile in a straight line, and choose how many Penguins slide. They can shove enemies they land on."),
                    S("Ice Fishing", "Loot a Glacier Tile (only you can): 1 Stone or 1 Gold at random."),
                    S("Deep Sea Fishing", "Once, 1 action: the Emperor Penguin on the Frozen Harbor's tile brings back 1 Authority."),
                    S("Emperor Penguin", "2 Gold, whenever he isn't on the board: Ice Age places 1 extra tile."),
                    S("Recruit", "1 Penguin at every Igloo and the Frozen Harbor.")
                },
                End = new[] { S("Nothing special", "Your End phase is only the shared cleanup.") },
                Mechanics = new[]
                {
                    S("Glacier Tiles", "Enemies can loot them only for 1 Stone, and can't build or place faction tiles on them or remove them."),
                    S("Huddle", "Each Penguin on a tile with 3 or more of your Penguins has +1 Defense, attacking or defending."),
                    S("Frozen", "Units pushed into walls or melting ice are frozen for a turn.")
                },
                OffTurn = new[]
                {
                    S("Huddle", "Penguins on a tile with 3 or more of your Penguins get +1 Defense, defending too."),
                    S("Iceberg Walls", "Nothing moves across them on anyone's turn, and units pushed into one take 1 HP instead of moving."),
                    S("Thaw", "In the Squirrels' Draw phase, your Glacier Tiles next to their Fire Tiles melt.")
                },
                Watch = "Penguins are fragile (0/0/1). Keep them in groups of 3 or more for Huddle.",
                BuildWhere = "Igloo: on one of your Glacier Tiles with a Penguin."
            },
            [FactionId.Kaiser] = new Guide
            {
                Description = "The Consul, a rooster of the Republic, turns the old ruins into legion forts. The harder a fortress's legions fight, the stronger the troops it trains.",
                Objective = "Build Fortresses on ruins (2 Authority each), upgrade them (2 Authority per tier) and turn your units into Veterans (1 Authority each). Removing enemy buildings, tokens and special units scores too.",
                Engine = "March the Consul from ruin to ruin and build a Fortress on each. Fight with units of a Fortress's tier: once they have dealt HP or removed enemy units equal to its tier, over any number of turns, it earns its upgrade. Higher tiers train stronger troops and units that keep fighting become Veterans.",
                Draw = new[] { S("Draw", "You draw 1 relic card.") },
                Excavation = new[]
                {
                    S("Build a Fortress", "On a ruin with no building and no enemy units: 2 Stone, whether or not one of your units is there (the Consul needn't be). It starts at tier 1 and you gain 2 Authority. Only once every 2 rounds (your setup Fortress doesn't count)."),
                    S("Upgrade a Fortress", "Once per Excavation phase (not your Craft action): 1 Stone to raise a Fortress that has earned it by 1 tier (3 at most). 2 Authority."),
                    S("Return the Consul", "If the Consul isn't on the board, discard 2 Gold to place him at one of your Fortresses.")
                },
                Main = new[]
                {
                    S("Recruit (Dictator)", "Each Fortress trains 1 unit of your choice from its tier or lower: tier 1 Legionary or Centurion; tier 2 also Archer or Cavalry; tier 3 also Bombard or Praetor."),
                    S("Volley (Archers)", "Free, once per turn for each Archer: an Archer with another of your units on a tile next to it deals 1 HP to an enemy unit on a tile next to it."),
                    S("Siege (Bombards)", "Free, once per turn per Bombard, with another of your units (not a Bombard) on its tile: aim a cone of 3 tiles next to it. On each tile, 1 HP to one enemy unit or knock down one enemy building, even a guarded one (1 Authority)."),
                    S("Move, Battle, Loot", "As normal. Cavalry moving on their own go 2 tiles."),
                },
                End = new[]
                {
                    S("Cleanup", "Keep at most 6 relic cards and 6 resources.")
                },
                Mechanics = new[]
                {
                    S("Earning an upgrade", "Units of a Fortress's tier deal HP or remove enemy units equal to its tier (1 for tier 1, 2 for tier 2), added up over one or many turns. Either one counts: HP dealt or units removed, whichever is more in a battle (Frogs popped by Fragile count as removed). Volley counts for tier 2. An earned upgrade waits until you use it."),
                    S("Eagle Standard", "Your other units on the Consul's tile get +1 Attack."),
                    S("Veterans", "A unit that has used its ability twice or fought 2 battles becomes a Veteran, once: +1 Attack, +1 Defense, +1 HP, and 1 Authority to you."),
                    S("Shield Wall and Command", "A Legionary gets +1 Defense while 3 or more Legionaries share its tile. A Centurion gets +1 Attack on a tile with a Legionary."),
                    S("Ride Down", "Cavalry get +2 Attack in a battle against a lone unit."),
                    S("Martial Law", "When your side wins a battle a Praetor is in, 1 extra HP goes to one enemy unit in it (no cap). Then it rests through your next turn."),
                    S("Archers alone", "If every unit on your side of a battle is an Archer, your side deals no loser damage.")
                },
                OffTurn = new[]
                {
                    S("Fighting on defense", "HP your units deal in a battle another player starts still counts toward Fortress upgrades."),
                    S("Fortress falls", "An enemy removing a Fortress scores its tier in Authority. It goes back to your supply at tier 1.")
                },
                Watch = "Fortresses only go on ruins, and there are only a few. Archers and Bombards are 0/0/1: keep Legionaries in front of them.",
                BuildWhere = "Fortress: on a ruin with one of your units, no enemy units and no building."
            },
            [FactionId.Cockatrice] = new Guide
            {
                Description = "A lone bird that charges across the board after anything that glitters. It doesn't know the shinies are Ananke gemstones, but it eats them all the same.",
                Objective = "Every shiny the Cockatrice eats is worth 3 Authority. The Gizzard turns eaten gems into extra charges, board control and Gold. Removing enemy buildings, tokens and special units scores too.",
                Engine = "Shinies start on streams and ruins. Each time the Cockatrice eats one, a new shiny jumps to a random enemy unit, so there is always a fresh target, and that target can fight back. Oh Shiny! charges toward the nearest shiny; Impulsive fights for it; the Gizzard spends sets of eaten gems.",
                Draw = new[] { S("Draw", "You draw 1 relic card."), S("Growing back", "A Cockatrice that hatched from an Egg and is below 3/3/3 gains +1 Attack and +1 Defense.") },
                Excavation = new[]
                {
                    S("Lay an Egg (Craft)", "Only while the Cockatrice is off the board: 1 Wood and 1 Stone on a forest tile with no enemy units, at least 3 tiles from every shiny.")
                },
                Main = new[]
                {
                    S("Oh Shiny!", "Move action, once per turn: within 3 tiles of a shiny, charge up to 2 tiles, ending closer to the nearest shiny (3 tiles toward a Targeted unit). You choose the route. Every enemy unit without a shiny on the tiles you pass through and where you land is pushed to a random adjacent tile."),
                    S("Impulsive", "Free, after any of your moves: eat a Shiny Token with no enemies on it; if enemies are there, or a unit holds a shiny, start a free battle and eat the shiny if you win."),
                    S("The Gizzard", "Each gem in it feeds you: Ruby +1 Attack, Lapis +1 Defense, Emerald +1 HP, Topaz +1 move. Free, once per Main phase, spend a set (losing those bonuses): 2 different gems for Gem Fever (one more Oh Shiny!), 3 different for Confounding Glare (push every enemy within 2 tiles, not holders), 2 the same for Bird Brain (rampage up to 3 tiles on your route, peck 1 enemy unit for 1 HP, push the rest aside)."),
                    S("Digest", "Free: consume any 1 gem in the Gizzard (losing its bonus) to heal the Cockatrice 1 HP."),
                    S("Hatch (Recruit)", "Remove your Egg and place the Cockatrice on its tile at 0/0/3.")
                },
                End = new[] { S("Cleanup", "Keep at most 6 relic cards and 6 resources.") },
                Mechanics = new[]
                {
                    S("Gems", "Ruby +1 Attack, Emerald +1 HP, Lapis Lazuli +1 Defense, Topaz: moves 2 tiles when it moves alone. Every gem is face up."),
                    S("Targeted", "A unit handed a shiny is Targeted until the end of your turn: Oh Shiny! goes 1 tile further when it charges closer to it."),
                    S("A new shiny", "Each eaten gem goes into the Gizzard (4 at most) and back to the Gem Bag. A new one jumps to a random unit, never the Cockatrice and never the faction that just lost one.")
                },
                OffTurn = new[]
                {
                    S("Dropped shinies", "A holder removed by anyone but the Cockatrice passes its shiny to another unit on its tile, or drops it as a Shiny Token. A holder that removes itself sends its shiny to a random unit of another faction."),
                    S("Picking up and passing", "Other players pick up Shiny Tokens (1 Authority) and can pass a shiny to another player's unit next to them once per turn (no Authority: it just makes that unit the target).")
                },
                Watch = "The Cockatrice is your only unit. If it falls, the remover scores 2 Authority and you spend turns laying, hatching and growing it back.",
                BuildWhere = "Egg: on a forest tile with no enemy units, 3+ tiles from every shiny, while the Cockatrice is off the board."
            },
            [FactionId.ToadstoolApothecaries] = new Guide
            {
                Description = "Poison dart frogs in mushroom hats. They grow strange gardens, brew potions, and leave the forest sick wherever they're attacked.",
                Objective = "Every enemy unit removed by poison is worth 2 Authority. Every Rotten card an enemy draws is worth 1, and so is every Rotten Relic that turns up in the Excavation Area. Removing enemy buildings, tokens and special units scores too.",
                Engine = "Frogs are living traps: attack them and 3 burst at once, poisoning the attacker and ending the battle. The Toad Herbalist sends Frogs leaping at enemies and brews potions from the mushrooms your Gardens grow. Rotten cards poison whoever draws them. Poison builds up slowly, then pays out big.",
                Draw = new[] { S("Draw", "You draw 1 relic card."), S("Sprouting", "Every Seed Token on your Gardens becomes a Mushroom Token.") },
                Excavation = new[]
                {
                    S("Craft a Garden", "1 Wood and 1 Stone on a forest tile with a Frog and no enemy units."),
                    S("Brew", "Free, once per Excavation phase: spend mushrooms from your Foraging Bag on a potion. Toxic Ooze (2): 2 poison counters on an enemy unit up to 2 tiles from the Herbalist. Tonic (1): heal 1 HP on the Herbalist. White Rot (1): 2 Rotten Relics into the relic deck. Potions count toward your 6-card limit.")
                },
                Main = new[]
                {
                    S("Plant Seeds", "Free, once per Garden each turn: one click plants a Seed Token on every Garden with one of your Frogs (2 tokens per tile at most)."),
                    S("Harvest", "Free, once per Garden each turn: one click puts every Mushroom Token on your Gardens into your Foraging Bag; for each Garden harvested a Rotten Relic and a Rotten Resource are shuffled into their decks."),
                    S("Compost", "Free, as often as you like: discard a Rotten Relic from your hand for 1 mushroom in your Foraging Bag."),
                    S("Summon the Herbalist", "While the Toad Herbalist is off the board: 1 Wood and 1 Gold, at a Garden."),
                    S("Croak", "Free, once per turn: up to 2 Frogs on the Herbalist's tile bounce onto adjacent tiles (one each, or both onto one). A Frog that lands among enemies explodes and poisons a random enemy unit there."),
                    S("Brew", "Free, once per turn while the Herbalist is on the board: Brew in your Main phase too."),
                    S("Use a potion", "Free: flip it faceup and resolve it."),
                    S("Recruit", "2 Frogs at every Garden.")
                },
                End = new[] { S("Cleanup", "Keep at most 6 relic cards (crafted cards and potions count) and 6 resources.") },
                Mechanics = new[]
                {
                    S("Poison counters", "At the start of a player's Draw phase, each of their units with 3 or more counters takes 1 HP and loses 3. A unit removed that way is worth 2 Authority to you. Frogs and the Herbalist are immune."),
                    S("Rotten cards", "12 Rotten Relics and 8 Rotten Resources. When another player draws one, a random unit of theirs gains 1 poison counter and you gain 1 Authority. They can't be unearthed, assembled, disassembled or spent and count toward the limits. A Rotten Resource you draw is discarded and redrawn; a Rotten Relic you draw stays in your hand for Compost."),
                    S("Rotten Relics in the Excavation Area", "Each one that turns up there is worth 1 Authority to you. Nobody can unearth it; it rots away at the end of the round.")
                },
                OffTurn = new[]
                {
                    S("Fragile", "When a battle is declared on a tile with your Frogs, 3 of them (never the Herbalist) burst at once and the battle ends. Each puts 1 poison counter on a random attacking unit there. It counts as a battle you lost and the attacker won (Momentum, Pillage, the Crusade's +1 Faith, the Consul's Fortress upgrades)."),
                    S("Death Throes", "A Frog that dies defending puts 1 poison counter on a random unit of the player it was fighting. Frogs that die while you attack poison nobody."),
                    S("Toxic Hide", "Each time the Toad Herbalist takes HP damage in a battle, 1 poison counter goes on a random unit of the faction that dealt it.")
                },
                Watch = "Frogs can't hold ground: attacking them always costs you 3 of them. An unguarded Garden is free Authority for enemies, and the Herbalist is fragile at 0/0/2.",
                BuildWhere = "Garden: on a forest tile with one of your Frogs and no enemy units."
            },
            [FactionId.ShrewdNegotiators] = new Guide
            {
                Description = "A mole and a shrew who run the forest's black market. The Mole tunnels in, steals critters for his stall and hires out Thugs, Thieves and Snitches. The Shrew puts prices on heads and peddles junk. Everyone hates them, and everyone buys from them.",
                Objective = "Every deal another player makes with you is worth 1 Authority: hiring mercenaries, buying a stolen unit from your stall or buying from the Shrew's Ledger. A special unit sold from the stall is worth 2 (and 1 more when it dies), a Bounty unit that dies 1, every hired Snatchling that comes back alive 1 (Debt Collected) and every Knockoff Blade that breaks 1. Removing enemy buildings, tokens and special units scores too.",
                Engine = "The Mole steals enemy basic units for his 3-slot stall, and the other players buy copies of them: each is a Contracted unit in a brown hat, with +1 Attack and +1 Defense that keeps its abilities (usable only when its new owner meets their requirements) and turns back to you if it ever hurts you. Thugs, Thieves and Snitches are hired out through your tunnels, and you profit when the contract ends. The Shrew puts Bounties on special units (a dead one joins the stall) and sells Weak Points, Stimulants, Extended Contracts and Knockoff Blades. Your Tunnel Tokens grow into a network your units travel in one move.",
                Draw = new[] { S("Draw", "You draw 1 relic card.") },
                Excavation = new[]
                {
                    S("Craft a Black Market", "1 Wood and 1 Stone on a forest tile with one of your units and no enemy units."),
                    S("Back in Business", "Once per Excavation phase: discard 1 relic card to place the missing Mole or Shrew on the other's tile (they rejoin as the duo at 0/0/2), or one of them at a Black Market if neither is on the board.")
                },
                Main = new[]
                {
                    S("Abduction", "The Mole, Main action, once per turn: Tunnel Tokens on the Mole's tile and a non-stream tile up to 3 away; steal 1 enemy basic unit there (not a Chrysalis). It joins your stall (3 slots: when it's full, you choose which one it replaces, or keep the stall as it is). The faction you took from is safe on your next turn."),
                    S("Bounty", "The Shrew, free, once per Main phase: put a Bounty on 1 enemy special unit (not a hired mercenary). When it dies, you gain 1 Authority and whoever removed it gains 1 Gold, and it joins your stall: copies sell for 1 Gold (2 Authority to you, and 1 more when the copy dies)."),
                    S("Tunnel Network", "Move action, needs the Mole: your units on a Tunnel tile move to any other Tunnel tile."),
                    S("Snitch", "Free, once per turn while you control a Snitch: look at another player's hand of your choice."),
                    S("Thief", "Free, once per Main phase while you control a Thief: Swipe 1 relic card of your choice from a player whose hand you looked at with a Snitch this turn. That player is safe from your Swipes for the next two rounds."),
                    S("Recruit", "1 Thug at one Black Market, or a copy of a unit in the Mole's stall (a special one costs 1 Gold each time, and you can have as many as you pay for). Thieves and Snitches are never recruited: they only come out to be hired.")
                },
                End = new[] { S("Cleanup", "Keep at most 6 relic cards and 6 resources.") },
                Mechanics = new[]
                {
                    S("Snatchlings", "Thug 1/0/1 (basic), pure muscle, the only one you recruit. Thief 0/0/1 (special), Swipes a relic card from a hand you snooped on. Snitch 0/0/1 (special), lets its controller look at another player's hand once per turn."),
                    S("Contracted", "A unit bought from your stall wears a brown hat and has +1 Attack and +1 Defense and keeps its abilities, usable only when its new owner meets every requirement (a stolen Archer can Volley with a friendly unit next to it; a stolen Emperor Penguin can't fish without its own Frozen Harbor). If it deals damage to your units, it runs to the nearest Mole or Shrew after the battle and works for you. A Bounty copy's controller may pay 1 Gold or 2 resources to keep it."),
                    S("The Shrew's Ledger", "Weak Point (2): the marked unit takes 1 extra HP in its next battle. Stimulant (1): a unit gets +1 movement this turn, then can't move or attack next turn. Extended Contract (1): your hired mercenaries stay 2 more turns. Knockoff Blade (1): equip a unit; when it attacks it rolls a 4-sided die (0 to 3) for extra Attack, and a 0 breaks the blade (1 Authority to you)."),
                    S("Exploit", "Your own Snatchlings deal 1 extra HP to a unit with a Weak Point.")
                },
                OffTurn = new[]
                {
                    S("One deal per turn", "Each other player may make one deal with you in their Main phase while you have a Black Market: hire mercenaries (needs the Mole: 1 resource for a Thug, Thief or Snitch, 2 for any two) or buy one Ledger item (needs the Shrew). Payments go to you, and each deal is 1 Authority."),
                    S("The stall", "Once per turn in their Main phase, any other player may buy a copy of a unit in your stall: 1 resource for a basic unit (1 Authority to you), 1 Gold for a special one (2 Authority to you). It stays in the stall, and it doesn't count as their deal."),
                    S("Contracts", "Hired Snatchlings act as the buyer's units, take damage after the buyer's own units, and go home after 2 of the buyer's turns (Fine Print): 1 Authority each (Debt Collected)."),
                    S("The Split", "When the Mole and Shrew take HP damage, keep one (the remover gains 1 Authority). The Mole escapes through a Tunnel and comes up at any of your Tunnel Tokens; the Shrew runs to the nearest Black Market (or an adjacent tile if you have none).")
                },
                Watch = "The Mole and Shrew are fragile, and losing either one shuts off half your shop: no stealing, Tunnels or hiring without the Mole, no Ledger without the Shrew. Keep a relic card in hand to bring them back.",
                BuildWhere = "Black Market: on a forest tile with one of your units and no enemy units."
            }
        };

        public static Guide For(FactionId id) => Guides.TryGetValue(id, out var g) ? g : null;

        /// <summary>The faction page: description, objective, how it fits together, a full turn, its own words, and a warning.</summary>
        public static string Describe(FactionDef f, bool includeTitle = true)
        {
            var g = For(f.Id);
            var sb = new StringBuilder();
            if (includeTitle) sb.AppendLine($"<size=22><b>{f.Name}</b></size>");
            if (g == null) { sb.AppendLine(f.HowToScoreAuthority); return sb.ToString(); }
            sb.AppendLine(g.Description);
            sb.AppendLine();
            sb.AppendLine("<b><color=#C9A85C>Objective</color></b>");
            sb.AppendLine($"Reach 30 Authority first. {g.Objective}");
            sb.AppendLine();
            sb.AppendLine("<b><color=#C9A85C>How it fits together</color></b>");
            sb.AppendLine(g.Engine);
            sb.AppendLine();
            sb.AppendLine("<b><color=#C9A85C>A turn, phase by phase</color></b>");
            AppendPhase(sb, "1. Draw phase", "You always draw 1 relic card first.", g.Draw);
            AppendPhase(sb, "2. Excavation phase", "You may do each of these once, in any order: Unearth (pay to craft a card from the Excavation Area), Craft your building, Assemble (craft a card from your hand), Disassemble (scrap a card for resources).", g.Excavation);
            AppendPhase(sb, "3. Main phase", "You have 3 actions: Move, Battle, Loot or Recruit, in any mix. Abilities marked free don't use one.", g.Main);
            AppendPhase(sb, "4. End phase", EndCleanup, g.End);
            if (g.OffTurn != null && g.OffTurn.Length > 0)
            {
                sb.AppendLine("<b><color=#C9A85C>On other players' turns</color></b>  <size=13><color=#C8B89A>These go off by themselves, and everyone gets a popup when they do.</color></size>");
                foreach (var o in g.OffTurn) sb.AppendLine($" • <b>{o.Name}:</b> {o.When}");
                sb.AppendLine();
            }
            sb.AppendLine();
            sb.AppendLine("<b><color=#C9A85C>Words to know</color></b>");
            foreach (var m in g.Mechanics) sb.AppendLine($" • <b>{m.Name}:</b> {m.When}");
            sb.AppendLine();
            sb.AppendLine($"<b><color=#C9A85C>Watch out</color></b>\n{g.Watch}");
            return sb.ToString();
        }

        static void AppendPhase(StringBuilder sb, string title, string common, Step[] steps)
        {
            sb.AppendLine($"<b>{title}</b>  <size=13><color=#C8B89A>{common}</color></size>");
            if (steps != null)
                foreach (var s in steps) sb.AppendLine($" • <b>{s.Name}:</b> {s.When}");
            sb.AppendLine();
        }
    }
}
