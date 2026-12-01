using System.Collections.Generic;

namespace CrittersOfCalamity.Model
{
    /// <summary>
    /// A beginner's guide to each faction: the plan in a sentence or two, and what to do in each phase of a turn.
    /// Shown on the My Faction drawer, the faction tab of the Rulebook, and the start-of-game popup.
    /// </summary>
    public static class FactionGuides
    {
        public class Guide
        {
            public string Plan;            // how this faction gets to 30 Authority, in plain words
            public string[] TurnSteps;     // Draw, Excavation, Main, End
            public string Watch;           // the danger to watch out for
        }

        public const string Objective = "Be the first player to reach 30 Authority. The game ends the moment anyone gets there.";

        static readonly Dictionary<FactionId, Guide> Guides = new Dictionary<FactionId, Guide>
        {
            [FactionId.CurlyTail] = new Guide
            {
                Plan = "Fight. Curly Tail's Warband scores by winning battles and by forging golden gear for Curly Tail. Every golden item is worth 2 Authority the first time you forge it, and once Momentum reaches Level 2 every battle you win is worth 1 more Authority.",
                TurnSteps = new[]
                {
                    "Draw: take your relic card. If Curly Tail was knocked out (Strategic Retreat), he comes back now at a War Party.",
                    "Excavation: Forge a golden item with Gold when you can (2 Authority each). Build War Parties so you can Recruit more Warbands.",
                    "Main: Move Curly Tail and Warbands next to enemies and Battle. Wins raise Momentum. Watch Hunger: if it fills, Curly Tail suffers.",
                    "End: keep at most 5 relic cards and 6 resource cards."
                },
                Watch = "If Curly Tail is removed, Hunger, Momentum and Thirst for Glory all drop to 0, so don't throw him into fights you can't win."
            },
            [FactionId.HordeOfTheMillions] = new Guide
            {
                Plan = "Spread. Every 2 Burrows on the board give 1 Authority at the start of each of your End phases, and stacks of 3 Millions on tiles with enemy pieces give more (On the Search for Food, at most 2 a turn). Plague cards steal Authority from players who share tiles with you.",
                TurnSteps = new[]
                {
                    "Draw: take your relic card.",
                    "Excavation: build a Burrow wherever you can (each pair of Burrows is 1 Authority every turn).",
                    "Main: Recruit (1 Millions at every Burrow) and Move groups of 3 or more onto tiles that hold enemy pieces.",
                    "End: Burrow Effect and On the Search for Food score automatically; the popup says exactly why. Burrows cost upkeep: discard Wood or Stone for every 2 Burrows."
                },
                Watch = "Millions are weak in a fight. Keep Burrows away from strong attackers, since each removed Burrow gives the attacker Authority."
            },
            [FactionId.PlatypusPapacy] = new Guide
            {
                Plan = "Build Faith and level up the Platy-Pope. Pilgrims martyr themselves on enemy tiles (1 Authority and 1 Faith each). At 5 Faith, Alms raises the Platy-Pope's level for 1 Authority, and every level-up starts a Crusade that makes your Crusaders stronger and pays extra for removing enemy pieces.",
                TurnSteps = new[]
                {
                    "Draw: Prophetic Vision lets you pick 1 of the top 3 relic cards.",
                    "Excavation: if the Platy-Pope is off the board, he returns at the Citadel. Rebuild the Citadel if it was destroyed.",
                    "Main: Recruit at the Citadel, walk Pilgrims onto enemy tiles (Martyrdom), use Alms at 5 Faith, and attack with Crusaders during a Crusade.",
                    "End: keep at most 5 relic cards and 6 resource cards."
                },
                Watch = "If the Platy-Pope is removed, his level and Faith reset. Keep him away from the front line."
            },
            [FactionId.TroubleMakingTanukis] = new Guide
            {
                Plan = "Collect Coins. 12 Coin Tokens are scattered across the forest. Tanukis pick up Coins they share a tile with (up to 2) and carry them. Every Coin brought onto a tile with your Shrine is worth 3 Authority.",
                TurnSteps = new[]
                {
                    "Draw: Rustling in the Trees places a Fallen Leaves tile next to a Shrine. Leaves speed up your moves and can hide Prank and Trap Leaves.",
                    "Excavation: build Shrines close to clusters of Coins, so each trip is short.",
                    "Main: Move Tanukis onto Coins, then carry them home to a Shrine. Moves that end on Fallen Leaves go 1 tile further.",
                    "End: keep at most 5 relic cards and 6 resource cards."
                },
                Watch = "Enemies can remove your Shrines for Authority when no Tanuki is guarding them. Coins can never be destroyed, so a lost Coin can always be picked up again."
            },
            [FactionId.Necromouser] = new Guide
            {
                Plan = "Harvest the dead. Units removed on or next to a Miasma Tile go into your Cauldron as Dead. In each End phase, every 2 Dead give 1 Authority (at most 2). Spend Dead to summon undead: Skeletons with Arise, and special units (The Bloat 1, The Vanguard 3, The Brute 4 Authority).",
                TurnSteps = new[]
                {
                    "Draw: take your relic card.",
                    "Excavation: you have no building and can't Recruit. Spend Gold on equipment to spread Miasma.",
                    "Main: start fights near Miasma Tiles to fill the Cauldron, Arise Skeletons, and summon specials when the Authority is worth more than the Dead you'd keep.",
                    "End: Undead Shackles scores from the Dead you still hold. You can keep 8 resource cards."
                },
                Watch = "Every Dead you spend lowers your End phase income, so balance summoning against hoarding."
            },
            [FactionId.FirestartingSquirrels] = new Guide
            {
                Plan = "Burn the forest. Fire Tiles hurt enemies, drive them out and spread every End phase. You score for fire damage (Flames of War), for Fire Tiles next to other factions (Forest Fire), and for every Gold card you burn.",
                TurnSteps = new[]
                {
                    "Draw: take your relic card.",
                    "Excavation: build a Bunker to protect Squirrels, and craft Acorn Firestarters.",
                    "Main: use Firestarters and Pyromancy to put Fire Tiles next to enemies. Disruption burns 2 of your resource cards to burn a card from the Excavation Area or an enemy's pile.",
                    "End: each Fire Tile burns, drives units out, spreads to a random adjacent forest (or Oil) tile, and burns the top resource card. Then Flames of War and Forest Fire score."
                },
                Watch = "Other players can put out a Fire Tile with 2 Stone and score for it. Fire hurts your own units too unless they are immune."
            },
            [FactionId.CapybaraCaravan] = new Guide
            {
                Plan = "Be the host. Enemy units at your Wallows become Guests, and in each End phase you score 1 Authority for every player who has a Guest. Your Capybara Trader sells Traded Goods: every sale gives you and the buyer 1 Authority.",
                TurnSteps = new[]
                {
                    "Draw: take your relic card.",
                    "Excavation: build Wallows on or beside streams, where other players will pass through.",
                    "Main: move the Trader next to other players so they can buy, use Dredge to put better goods in the stall, and keep the Riverkeeper with your Capybaras (Don't Wallow gives them +1 Attack).",
                    "End: Customary Greeting scores for each player with a Guest."
                },
                Watch = "You are weak in battle. Removing the Trader, a Wallow or the Riverkeeper gives your enemies Authority."
            },
            [FactionId.BriaredFlower] = new Guide
            {
                Plan = "Plant and pierce. Spread Thorned Seeds across many tiles (Pollination: 1 Authority at 4+ tiles, 2 at 7+). Grow the Blooming Briar and spend Thorns on Thistle Barrage to hit enemies from range (1 Authority per 2 HP of damage).",
                TurnSteps = new[]
                {
                    "Draw: take your relic card.",
                    "Excavation: build Prickly Thickets on forest tiles with your Seeds; they power up the Briar.",
                    "Main: spread Seeds, fire Thistle Barrage up to twice a turn, and if the Briar was removed, bring it back with In Half Bloom.",
                    "End: Pollination counts your Seed tiles."
                },
                Watch = "The Briar moves only 1 tile per turn and never onto streams. Plan its position ahead."
            },
            [FactionId.GoatCabal] = new Guide
            {
                Plan = "Make pacts. You start with 5 Authority. Each Draw phase you mill a Grimoire card (some give Authority, some take it). Purge your own Goats to fuel Invocation and summon five demons, each with a powerful effect, and score with the Effigy Token.",
                TurnSteps = new[]
                {
                    "Draw: the Grimoire card resolves. Effigy Offering can Purge a Goat on your Effigy tile for 1 Gold or 1 Authority.",
                    "Excavation: build Summoning Circles on tiles with 5+ Goats.",
                    "Main: Invocation on a Summoning Circle puts down an Initiation Rite Token, then Canto Inferno summons a demon there. The Turn Guide lists every demon's requirements.",
                    "End: you can keep up to 10 Gold."
                },
                Watch = "Some Grimoire cards cost Authority. Keep a cushion so a bad card doesn't set you back too far."
            },
            [FactionId.CarnivorousQueen] = new Guide
            {
                Plan = "Hunt and evolve. The Queen Ensnares enemy units on her tile (2 Authority each), which also fills Feeding. Enough Feeding lets her evolve (2 Authority and 5 Voracity each time) and draft a Mutation. Law of Nature turns your own Larvae into Authority.",
                TurnSteps = new[]
                {
                    "Draw: Ensnared units hatch into Larvae. Evolve if Feeding is high enough. Swarm turns an Egg Token into a Larvae.",
                    "Excavation: place Chrysalises on forest tiles (you can't Unearth or Assemble relics).",
                    "Main: move the Queen onto tiles with lone enemy units and Ensnare them (1 Voracity and 1 action each). Recruit adds Larvae at every Chrysalis.",
                    "End: keep at most 5 relic cards and 6 resource cards."
                },
                Watch = "Voracity only comes back when she evolves, so spend it on Ensnare first. An enemy who attacks its own Ensnared unit gets it back."
            },
            [FactionId.GlacierKingdom] = new Guide
            {
                Plan = "Freeze and shove. Glacier Tiles spread every Draw phase, and every time one of your effects pushes other factions' units off a tile you score 1 Authority (Cold Shoulder). Avalanches push units far and score the same way.",
                TurnSteps = new[]
                {
                    "Draw: Ice Age places a new Glacier Tile next to your ice (pushing enemies off it), and Avalanche builds up Snowfall or Cascades it.",
                    "Excavation: build Igloos to Recruit more Penguins, and a Frozen Harbor for an extra Excavation action.",
                    "Main: Slip and Slide Penguins across the ice to shove enemies, and loot Glacier Tiles with Ice Fishing (only you can).",
                    "End: keep at most 5 relic cards and 6 resource cards."
                },
                Watch = "Penguins are fragile (0/1/1). Stay on the ice, where Huddle makes groups of 3 or more tougher."
            }
        };

        public static Guide For(FactionId id) => Guides.TryGetValue(id, out var g) ? g : null;

        /// <summary>The whole guide as rich text (for the My Faction drawer and the Rulebook faction tab).</summary>
        public static string Describe(FactionDef f, bool includeTitle = true)
        {
            var g = For(f.Id);
            var sb = new System.Text.StringBuilder();
            if (includeTitle) sb.AppendLine($"<b>HOW TO PLAY {f.Name.ToUpperInvariant()}</b>");
            sb.AppendLine($"<b>Objective:</b> {Objective}");
            if (g == null) { sb.AppendLine(f.HowToScoreAuthority); return sb.ToString(); }
            sb.AppendLine();
            sb.AppendLine($"<b>Your path to 30:</b> {g.Plan}");
            sb.AppendLine();
            sb.AppendLine("<b>On your turn:</b>");
            foreach (var s in g.TurnSteps)
            {
                int c = s.IndexOf(':');
                sb.AppendLine(c > 0 ? $" • <b>{s.Substring(0, c)}:</b>{s.Substring(c + 1)}" : $" • {s}");
            }
            sb.AppendLine();
            sb.AppendLine($"<b>Watch out:</b> {g.Watch}");
            return sb.ToString();
        }
    }
}
