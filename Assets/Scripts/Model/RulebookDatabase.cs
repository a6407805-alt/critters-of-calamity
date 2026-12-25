using System.Collections.Generic;
using UnityEngine;
using CrittersOfCalamity.Visuals;

namespace CrittersOfCalamity.Model
{
    /// <summary>
    /// Complete, verbatim database for Critters of Calamity - Core Rulebook: Eight Faction Edition:
    /// - 40 Relic Deck cards (Part 14)
    /// - 64 Resource Deck cards (24 Stone, 24 Wood, 16 Gold)
    /// - 7-card Forage Deck (3 Plague + 4 Rummage; used cards go to a discard pile, reshuffled when the deck runs out)
    /// - 8-card Traded Goods Deck (Part 15 Faction 7)
    /// - The 8 Core Factions (Part 15):
    ///   1. Curly Tail's Warband (4/10)
    ///   2. Horde of Millions (2/10)
    ///   3. Platypus Papacy (2/10)
    ///   4. Trouble Making Tanukis (4/10)
    ///   5. Necro-mouser (6/10)
    ///   6. Firestarting Squirrels (6/10)
    ///   7. Capybara Caravan (5/10)
    ///   8. Briared Flower (7/10)
    /// </summary>
    public static class RulebookDatabase
    {
        /// <summary>How many of each building a faction owns (Part 15 materials lists).</summary>
        public static int BuildingSupply(BuildingType type)
        {
            switch (type)
            {
                case BuildingType.WarParty: return 5;
                case BuildingType.Burrow: return 3;
                case BuildingType.TheCitadel: return 1;
                case BuildingType.Shrine: return 3;
                case BuildingType.Bunker: return 3;
                case BuildingType.Wallow: return 3;
                case BuildingType.PricklyThicket: return 4;
                case BuildingType.SummoningCircle: return 3;
                case BuildingType.Chrysalis: return 3;
                case BuildingType.Igloo: return 2;
                case BuildingType.FrozenHarbor: return 1;
                case BuildingType.Fortress: return 4;
                case BuildingType.CockatriceEgg: return 1;
                case BuildingType.Garden: return 3;
                case BuildingType.BlackMarket: return 3;
            }
            return 0;
        }

        /// <summary>Tokens each faction owns (Part 15 materials lists). Catapults are shared: any player may craft one.</summary>
        public static List<KeyValuePair<TokenType, int>> TokenSupply(FactionId faction)
        {
            var list = new List<KeyValuePair<TokenType, int>>();
            switch (faction)
            {
                case FactionId.CurlyTail: break;
                case FactionId.HordeOfTheMillions:
                    list.Add(new KeyValuePair<TokenType, int>(TokenType.Gluttony, 3));
                    list.Add(new KeyValuePair<TokenType, int>(TokenType.Catapult, 2));
                    break;
                case FactionId.PlatypusPapacy: list.Add(new KeyValuePair<TokenType, int>(TokenType.HolyRelic, 2)); break;
                case FactionId.TroubleMakingTanukis: list.Add(new KeyValuePair<TokenType, int>(TokenType.Coin, 20)); break;
                case FactionId.FirestartingSquirrels: list.Add(new KeyValuePair<TokenType, int>(TokenType.Oil, 3)); break;
                case FactionId.GoatCabal:
                    list.Add(new KeyValuePair<TokenType, int>(TokenType.InitiationRite, 2));
                    list.Add(new KeyValuePair<TokenType, int>(TokenType.Effigy, 3));
                    break;
                case FactionId.CarnivorousQueen: list.Add(new KeyValuePair<TokenType, int>(TokenType.Egg, 8)); break;
                case FactionId.ShrewdNegotiators: list.Add(new KeyValuePair<TokenType, int>(TokenType.Tunnel, 8)); break;
                case FactionId.BriaredFlower: list.Add(new KeyValuePair<TokenType, int>(TokenType.ThornSeed, 6)); break;
                case FactionId.GlacierKingdom:
                    list.Add(new KeyValuePair<TokenType, int>(TokenType.Snowfall1, 1));
                    list.Add(new KeyValuePair<TokenType, int>(TokenType.Snowfall2, 1));
                    list.Add(new KeyValuePair<TokenType, int>(TokenType.Snowfall3, 1));
                    break;
            }
            return list;
        }

        /// <summary>Unique faction tiles each faction owns (Part 15 materials lists).</summary>
        public static List<KeyValuePair<string, int>> FactionTileSupply(FactionId faction)
        {
            var list = new List<KeyValuePair<string, int>>();
            switch (faction)
            {
                case FactionId.TroubleMakingTanukis: list.Add(new KeyValuePair<string, int>("Fallen Leaves", 18)); break;
                case FactionId.Necromouser: list.Add(new KeyValuePair<string, int>("Miasma", 9)); break;
                case FactionId.FirestartingSquirrels: list.Add(new KeyValuePair<string, int>("Fire", 6)); break;
                case FactionId.CapybaraCaravan: list.Add(new KeyValuePair<string, int>("Stream", 12)); break;
                case FactionId.GlacierKingdom: list.Add(new KeyValuePair<string, int>("Glacier", 14)); list.Add(new KeyValuePair<string, int>("Iceberg Wall", 16)); break;
            }
            return list;
        }

        public static List<ResourceType> BuildStandard50ResourceDeck()
        {
            // 64 cards: 24 Stone, 24 Wood, 16 Gold
            var deck = new List<ResourceType>(64);
            for (int i = 0; i < 24; i++) deck.Add(ResourceType.Stone);
            for (int i = 0; i < 24; i++) deck.Add(ResourceType.Wood);
            for (int i = 0; i < 16; i++) deck.Add(ResourceType.Gold);
            return deck;
        }

        /// <summary>Goat Cabal's 14-card Grimoire (Faction 9). Read one at a time; see CrittersGameEngine.Goat.cs.</summary>
        public static List<FactionSubDeckCardDef> BuildGoatGrimoire14()
        {
            var texts = new[]
            {
                "gr_purged_1|Gain 1 Purged",
                "gr_trade_purged_auth|Lose 1 Purged, gain 1 Authority",
                "gr_auth_for_purged|Lose 2 Authority, gain 2 Purged",
                "gr_hand_for_auth|Discard 1 card from your hand, gain 2 Authority",
                "gr_draw_for_auth|Draw 1 card, lose 2 Authority",
                "gr_res_for_purged|Discard 2 resources of your choice from your resource pile, gain 2 Purged",
                "gr_gold_2|Gain 2 Gold",
                "gr_gold_for_auth|Lose 1 Gold, gain 2 Authority",
                "gr_draw2_discard1|Draw 2 cards from the relic deck, then discard 1",
                "gr_gold_1|Gain 1 Gold",
                "gr_auth_for_gold|Lose 2 Authority, gain 1 Gold",
                "gr_auth_3|Gain 3 Authority",
                "gr_auth_gold_purged|Gain 1 Authority, 1 Gold, 1 Purged",
                "gr_gold_3_cost|Gain 3 Gold, lose 1 Authority, 1 Purged"
            };
            var list = new List<FactionSubDeckCardDef>();
            foreach (var t in texts)
            {
                var parts = t.Split('|');
                list.Add(new FactionSubDeckCardDef { Id = parts[0], DeckName = "Grimoire", Title = "Grimoire", Copies = 1, EffectText = "When read: " + parts[1] });
            }
            return list;
        }

        public static List<FactionSubDeckCardDef> BuildMillionsForageDeck8()
        {
            return new List<FactionSubDeckCardDef>
            {
                new FactionSubDeckCardDef { Id = "plague_authority", DeckName = "Forage Deck", Title = "Plague: Tribute", Copies = 1, EffectText = "The Horde player gains 2 Authority." },
                new FactionSubDeckCardDef { Id = "plague_infest", DeckName = "Forage Deck", Title = "Plague: Rummaging Swarm", Copies = 1, EffectText = "Place 1 Millions unit from the Horde player's supply on a tile with one of your pieces, then discard 1 resource from your Resource Pile." },
                new FactionSubDeckCardDef { Id = "plague_sickness", DeckName = "Forage Deck", Title = "Plague: Sickness", Copies = 1, EffectText = "One of your units on a tile with a Millions unit loses 1 HP. Then the Horde player summons 1 Millions unit on any tile with an enemy unit." },
                new FactionSubDeckCardDef { Id = "rummage_stone_1", DeckName = "Forage Deck", Title = "Rummage: 1 Stone", Copies = 1, EffectText = "The Horde player gains 1 Stone from the resource deck." },
                new FactionSubDeckCardDef { Id = "rummage_wood_1", DeckName = "Forage Deck", Title = "Rummage: 1 Wood", Copies = 1, EffectText = "The Horde player gains 1 Wood from the resource deck." },
                new FactionSubDeckCardDef { Id = "rummage_pilfer", DeckName = "Forage Deck", Title = "Rummage: Pilfer", Copies = 1, EffectText = "The Horde player takes 1 random resource from a player who has a unit on a tile with a Millions unit." },
                new FactionSubDeckCardDef { Id = "rummage_gold", DeckName = "Forage Deck", Title = "Rummage: 1 Gold", Copies = 1, EffectText = "The Horde player gains 1 Gold from the resource deck." }
            };
        }

        public static List<FactionSubDeckCardDef> BuildCapybaraTradedGoodsDeck8()
        {
            return new List<FactionSubDeckCardDef>
            {
                new FactionSubDeckCardDef { Id = "tg_rusty_shovel", DeckName = "Traded Goods", Title = "Rusty Shovel", Copies = 1, Cost = new ResourceCost(any: 1), EffectText = "Cost: 1 Resource. The next time you use the looting action, you can draw 3 cards from the resource deck and end the looting action, then discard this card." },
                new FactionSubDeckCardDef { Id = "tg_clay_edict", DeckName = "Traded Goods", Title = "Equipment - Clay Edict", Copies = 1, Cost = new ResourceCost(any: 2), EffectText = "Cost: 2 Resources. During your main phase, pick a tile with your units: all of your units on that tile gain +1 tile movement for this turn, then discard this card." },
                new FactionSubDeckCardDef { Id = "tg_prayer_beads", DeckName = "Traded Goods", Title = "Prayer Beads", Copies = 1, Cost = new ResourceCost(any: 1), EffectText = "Cost: 1 Resource. During your excavation phase, draw the top 2 cards from the relic deck, then discard this card." },
                new FactionSubDeckCardDef { Id = "tg_silver_spoon", DeckName = "Traded Goods", Title = "Silver Spoon", Copies = 1, Cost = new ResourceCost(any: 1), EffectText = "Cost: 1 Resource. During your excavation phase, add 2 relic cards from the discard pile to your hand." },
                new FactionSubDeckCardDef { Id = "tg_broken_pickaxe", DeckName = "Traded Goods", Title = "Broken Pickaxe", Copies = 1, Cost = new ResourceCost(any: 1), EffectText = "Cost: 1 Resource. Use it in your Excavation phase (it stays in your hand until you do): search the relic deck and add any 1 relic card of your choice to your hand, then discard this card." },
                new FactionSubDeckCardDef { Id = "tg_horse_hair_brush", DeckName = "Traded Goods", Title = "Horse Hair Brush", Copies = 1, Cost = new ResourceCost(any: 1), EffectText = "Cost: 1 Resource. During your Excavation phase, you can discard this card. Your next unearth or assemble action is free." },
                new FactionSubDeckCardDef { Id = "tg_salve", DeckName = "Traded Goods", Title = "Equipment - Salve", Copies = 1, Cost = new ResourceCost(any: 1), EffectText = "Cost: 1 Resource. During your main phase, equip this card to a unit; it gains +1 maximum HP and heals 1HP, then discard this card." }
            };
        }

        public static List<RelicCardDef> GetAllRelicCardDefs()
        {
            return new List<RelicCardDef>
            {
                new RelicCardDef
                {
                    Id = "locked_chest", Name = "Locked Chest", CopiesInDeck = 2,
                    Cost = new ResourceCost(wood: 1, stone: 1),
                    DisassembleGain = new ResourceCost(wood: 1),
                    KeepOnTableWhenCrafted = false, HasCraftedEffect = true,
                    EffectText = "When Crafted: Gain 2 Authority."
                },
                new RelicCardDef
                {
                    Id = "damaged_anankian_chariot", Name = "Damaged Anankian Chariot", CopiesInDeck = 2,
                    Cost = new ResourceCost(wood: 1, stone: 1),
                    DisassembleGain = new ResourceCost(wood: 1, stone: 1),
                    KeepOnTableWhenCrafted = false, HasCraftedEffect = true,
                    EffectText = "When Crafted: Recruit 1 basic unit at each of your buildings. They can move, battle and loot this turn. If your faction has more than one kind of basic unit, you choose which kind joins each building. You can only craft it if you have a building on the board to recruit at."
                },
                new RelicCardDef
                {
                    Id = "war_horn", Name = "War Horn", CopiesInDeck = 2,
                    Cost = new ResourceCost(wood: 2),
                    DisassembleGain = new ResourceCost(wood: 1),
                    KeepOnTableWhenCrafted = true, HasCraftedEffect = true,
                    EffectText = "Effect: During your Main phase, discard to gain 1 free Move action this turn."
                },
                new RelicCardDef
                {
                    Id = "iron_halberd", Name = "Iron Halberd", CopiesInDeck = 2,
                    Cost = new ResourceCost(stone: 1),
                    DisassembleGain = new ResourceCost(stone: 1),
                    KeepOnTableWhenCrafted = true, HasCraftedEffect = true,
                    EffectText = "Effect: When you are the Attacker, at the start of Attack and Defense Points phase, discard to roll a six-sided die and add the result to your dice roll."
                },
                new RelicCardDef
                {
                    Id = "brass_shield", Name = "Brass Shield", CopiesInDeck = 2,
                    Cost = new ResourceCost(stone: 1, gold: 1),
                    DisassembleGain = new ResourceCost(stone: 1),
                    KeepOnTableWhenCrafted = true, HasCraftedEffect = true,
                    EffectText = "Effect: In any battle you are part of (win, lose or tie), during Damage Calculation, discard to reduce the damage your units take in this battle by 2 (min 0)."
                },
                new RelicCardDef
                {
                    Id = "statue_of_the_goddess", Name = "Statue of the Goddess", CopiesInDeck = 2,
                    Cost = new ResourceCost(stone: 1, gold: 1),
                    DisassembleGain = new ResourceCost(gold: 1),
                    KeepOnTableWhenCrafted = false, HasCraftedEffect = true,
                    EffectText = "When Crafted: Choose 1 tile with your units. Those units gain +1 Attack in their next battle. Until that battle, they can only move together."
                },
                new RelicCardDef
                {
                    Id = "overgrown_wall", Name = "Overgrown Wall", CopiesInDeck = 2,
                    Cost = new ResourceCost(stone: 1),
                    DisassembleGain = new ResourceCost(stone: 1),
                    KeepOnTableWhenCrafted = true, HasCraftedEffect = true,
                    EffectText = "Effect: When you are the Defender, at the start of the Attack and Defense Points phase (after the dice are rolled), discard this card and roll a six-sided die. The Attacker subtracts the result from their dice roll."
                },
                new RelicCardDef
                {
                    Id = "abandoned_road", Name = "Rally", CopiesInDeck = 2,
                    Cost = new ResourceCost(wood: 1, gold: 1),
                    DisassembleGain = new ResourceCost(gold: 1),
                    KeepOnTableWhenCrafted = true, HasCraftedEffect = true,
                    EffectText = "Effect: During your Main phase, discard this card to take 1 extra Battle action."
                },
                new RelicCardDef
                {
                    Id = "bejeweled_chalice", Name = "Bejeweled Chalice", CopiesInDeck = 2,
                    Cost = new ResourceCost(wood: 1, stone: 1),
                    DisassembleGain = new ResourceCost(stone: 1),
                    KeepOnTableWhenCrafted = false, HasCraftedEffect = true,
                    EffectText = "When Crafted: Gain 1 Gold and draw 1 relic card into your Hand."
                },
                new RelicCardDef
                {
                    Id = "political_treatise", Name = "Political Treatise", CopiesInDeck = 2,
                    Cost = new ResourceCost(wood: 1),
                    DisassembleGain = new ResourceCost(wood: 1),
                    KeepOnTableWhenCrafted = true, HasCraftedEffect = true,
                    EffectText = "Effect: When you are the Defender, at the start of Attack and Defense Points phase, discard to roll a six-sided die and add the result to your dice roll."
                },
                new RelicCardDef
                {
                    Id = "marble_aqueduct", Name = "Marble Aqueduct", CopiesInDeck = 2,
                    Cost = new ResourceCost(wood: 1, stone: 1),
                    DisassembleGain = new ResourceCost(stone: 1),
                    KeepOnTableWhenCrafted = false, HasCraftedEffect = true,
                    EffectText = "When Crafted: Choose one: (A) discard 1 card of your choice from Hand to draw 2 resources; or (B) return any 2 burned resources to your Resource Pile. You can't craft it if you have no other card in your Hand to discard and nothing is burned."
                },
                new RelicCardDef
                {
                    Id = "looted_vault", Name = "Looted Vault", CopiesInDeck = 2,
                    Cost = new ResourceCost(wood: 1, stone: 1),
                    DisassembleGain = new ResourceCost(wood: 1),
                    DisassembleChoiceWoodOrStone = true,
                    KeepOnTableWhenCrafted = false, HasCraftedEffect = true,
                    EffectText = "When Crafted: Draw 2 relic cards into your Hand, then disassemble 1 of your relic cards (Hand or Table) for its resources. (Disassemble: 1 Wood or 1 Stone)"
                },
                new RelicCardDef
                {
                    Id = "underground_passage", Name = "Underground Passage", CopiesInDeck = 2,
                    Cost = new ResourceCost(wood: 1, stone: 1),
                    DisassembleGain = new ResourceCost(wood: 1),
                    DisassembleChoiceWoodOrStone = true,
                    KeepOnTableWhenCrafted = false, HasCraftedEffect = true,
                    EffectText = "When Crafted: Choose another player. Take 1 random resource from their Resource Pile (if they have 5 or more, take 2 instead)."
                },
                new RelicCardDef
                {
                    Id = "hallow_ground", Name = "Hallowed Ground", CopiesInDeck = 2,
                    Cost = new ResourceCost(gold: 1),
                    DisassembleGain = new ResourceCost(gold: 1),
                    KeepOnTableWhenCrafted = false, HasCraftedEffect = true,
                    EffectText = "When Crafted: Remove 1 basic unit of another player from the board. Can't be crafted if there is none."
                },
                new RelicCardDef
                {
                    Id = "ceremonial_bow_and_arrow", Name = "Ceremonial Bow and Arrow", CopiesInDeck = 2,
                    Cost = new ResourceCost(wood: 1),
                    DisassembleGain = new ResourceCost(wood: 1),
                    KeepOnTableWhenCrafted = true, HasCraftedEffect = true,
                    EffectText = "Effect: During your turn, discard this card to choose 1 crafted card another player holds (a relic on their Table, a crafted Acorn Firestarter or a bought Traded Good). They lose it."
                },
                new RelicCardDef
                {
                    Id = "dilapidated_bridge", Name = "Dilapidated Bridge", CopiesInDeck = 3,
                    Cost = new ResourceCost(wood: 1),
                    DisassembleGain = new ResourceCost(wood: 2),
                    KeepOnTableWhenCrafted = false, HasCraftedEffect = true,
                    EffectText = "When Crafted: Gain 2 Wood."
                },
                new RelicCardDef
                {
                    Id = "abandoned_well", Name = "Abandoned Well", CopiesInDeck = 3,
                    Cost = new ResourceCost(stone: 1),
                    DisassembleGain = new ResourceCost(stone: 2),
                    KeepOnTableWhenCrafted = false, HasCraftedEffect = true,
                    EffectText = "When Crafted: Gain 2 Stone."
                },
                new RelicCardDef
                {
                    Id = "forest_clearing", Name = "Forest Clearing", CopiesInDeck = 4,
                    Cost = new ResourceCost(any: 1) { WoodOrStone = true },
                    DisassembleGain = new ResourceCost(wood: 1, stone: 1),
                    KeepOnTableWhenCrafted = false, HasCraftedEffect = true,
                    EffectText = "Pay 1 Wood or 1 Stone. When Crafted: Gain 1 Wood and 1 Stone."
                },
                new RelicCardDef
                {
                    Id = "forbidden_jar", Name = "Forbidden Jar", CopiesInDeck = 2,
                    Cost = new ResourceCost(stone: 1, gold: 1),
                    DisassembleGain = new ResourceCost(stone: 1),
                    KeepOnTableWhenCrafted = false, HasCraftedEffect = true,
                    EffectText = "When Crafted: place 1 of your faction's unique tiles (Fire, Miasma, Fallen Leaves, Capybara Stream or Glacier Tile) on any tile within 2 tiles of one of your units, even one holding another faction's unique tile (that tile is removed). Factions without unique faction tiles can't unearth or assemble this card."
                },
                new RelicCardDef
                {
                    Id = "windmill", Name = "Windmill", CopiesInDeck = 2,
                    Cost = new ResourceCost(wood: 1),
                    DisassembleGain = new ResourceCost(wood: 1),
                    KeepOnTableWhenCrafted = false, HasCraftedEffect = true,
                    EffectText = "When Crafted: you may remove 1 unique faction tile (not your own faction's) within 3 tiles of one of your units (Glacier Tiles included). If removing that tile normally scores Authority (a Miasma Tile, a Fire Tile or a flipped Trap Fallen Leaves tile: 1), you score it. Can't be crafted if there is none in range."
                }
            };
        }

        public static List<RelicCardDef> BuildFull40RelicDeck()
        {
            var defs = GetAllRelicCardDefs();
            var deck = new List<RelicCardDef>(40);
            foreach (var d in defs)
            {
                for (int i = 0; i < d.CopiesInDeck; i++)
                    deck.Add(d);
            }
            return deck;
        }

        public static List<FactionDef> GetAllFactions()
        {
            return new List<FactionDef>
            {
                // Faction 1: Curly Tail's Warband (Part 15 Faction 1)
                new FactionDef
                {
                    Id = FactionId.CurlyTail,
                    Name = "Curly Tail's Warband",
                    Tier = FactionDifficultyTier.RecommendedForNewPlayers,
                    DifficultyRatingOutOf10 = 6,
                    ShortSummary = "Snowballing early game faction led by a ferocious boar. Race to forge golden armor and secure supply lines to quickly cross the map.",
                    HowToScoreAuthority = "Golden Arms and Armor (Forge: once in your Excavation phase, pay Gold to craft a golden item and equip it to Curly Tail): 2 Authority each, the first time each item is crafted. Momentum Level 2+ (Momentum rises each time your side attacks and wins): 1 Authority every time you win a battle. (From Momentum Level 1, Pillage draws you 1 resource card after every win.) Removing enemy buildings, tokens and special units.",
                    LoreDescription = "Curly Tail, a boar warlord, stumbled upon the old political treatises of the Ananke and admired their indomitable warrior spirit. His loyal Warband pillages to forge golden arms from plundered wealth, stretching supply lines across the Continent like a closing fist.",
                    SetupInstructions = "Place Curly Tail, 4 Warband units, and 1 War Party on a forest or ruin tile at least 4 tiles away from every other player's pieces. Other players cannot set up within 4 tiles of Curly Tail. Set all three meters to Level 0.",
                    PrimaryColor = Palette.FromHex("#4A4D52"),
                    SecondaryColor = Palette.FromHex("#F5C445"),
                    BannerColor = Palette.FromHex("#7C8088"),   // the faction color in menus and the Turn Guide (as in Theme.uss)
                    PrimaryBuilding = BuildingType.WarParty,
                    PrimaryBuildingCost = new ResourceCost(wood: 1, stone: 1),
                    BuildingRules = "War Party: Craft (1 Wood, 1 Stone) on a tile with a Warband unit. Recruit: Place 1 Warband unit at each War Party.",
                    SpeciesTraits = new List<string>
                    {
                        "Spoils of War: The first time you win a battle each turn, after the battle gain 1 Wood or 1 Stone (your choice) from the resource deck.",
                        "End of Main Phase Meters: (1) Raise Thirst for Glory by 1 -> (2) Pay current Hunger level effect (Level 1: 1 resource, Level 2: 1 resource, Level 3: 2 resources, Level 4: 2 resources; you choose which resources Curly Tail eats; if you can't pay it all, pay what you can, then lose 2 Momentum and 2 Thirst for Glory, and Hunger drops to 0 instead of rising) -> (3) Raise Hunger by 1.",
                        "Momentum Meter (Attacker battles only): Attack win -> +1 Momentum. Attack loss -> Momentum and Hunger drop to 0, -2 Thirst for Glory. Level 1+: Pillage, draw 1 random resource after every battle you win (never more than 1, and no relic card), and Hunger drops by 1.",
                        "Loyalty (Warbands, free, once per Main phase): every Warband on one tile moves 1 tile closer to Curly Tail.",
                    },
                    EnemyAuthorityScoring = new List<string>
                    {
                        "Removing a War Party: 1 Authority.",
                        "Removing Curly Tail (Strategic Retreat): 2 Authority. Curly Tail then sits out until the start of your next Draw phase, and his Hunger, Momentum and Thirst for Glory drop to 0."
                    },
                    MaterialsManifest = new List<string>
                    {
                        "20 Warband units", "1 Curly Tail special unit",
                        "5 War Party Buildings", "3 Meter Boards (Thirst for Glory, Hunger, Momentum)",
                        "5 Golden Equipment Cards (Golden Sword, Golden War Axe, Golden Gauntlet, Golden Chest Plate, Tyrant's Crown)"
                    },
                    Units = new List<UnitDef>
                    {
                        new UnitDef { Id = "warband", Name = "Warband", Faction = FactionId.CurlyTail, IsSpecialUnit = false, BaseAttack = 1, BaseDefense = 0, BaseMaxHP = 1, SupplyCount = 20, SummoningCondition = "Recruit at War Parties", AbilitiesText = "Loyalty (free, once per Main phase): every Warband on one tile moves 1 tile closer to Curly Tail. Forge (free craft, 1x/Excavation): Pay Gold to craft & equip 1 Golden Equipment to Curly Tail. Spoils of War: the first battle your side wins each turn (attacking or defending) gives 1 Wood or 1 Stone. Pillage (Momentum 1+): after every battle your side wins, draw 1 random resource and Hunger drops by 1." },
                        new UnitDef { Id = "curly_tail", Name = "Curly Tail, the Tyrannical", Faction = FactionId.CurlyTail, IsSpecialUnit = true, BaseAttack = 3, BaseDefense = 1, BaseMaxHP = 2, SupplyCount = 1, SummoningCondition = "Starts on board. Strategic Retreat: when removed he is set aside (returning 2 equipped items to supply, Hunger, Momentum and Thirst for Glory drop to 0) and comes back at 1 HP on a War Party with 1 Warband at the start of your next Draw phase.", AbilitiesText = "Thirst for Glory: Lv1 +1 Attack; Lv2 he (and Warbands moving with him) moves 2 tiles; Lv3 +1 Defense. Taunt (Glory Lv3+): Pull an enemy basic unit within 2 tiles 1 tile closer; if on Curly Tail's tile, start a free battle. Strategic Retreat (on any turn): if removed, he is set aside instead (you lose 2 resources and up to 2 golden items, all meters drop to 0) and returns at 1 HP with 1 Warband on a War Party at the start of your next Draw phase. Spoils of War and Pillage also count his wins." }
                    },
                    Equipment = new List<EquipmentDef>
                    {
                        new EquipmentDef { Id = "golden_sword", Name = "Golden Sword", Faction = FactionId.CurlyTail, TargetUnitId = "curly_tail", MaxPerUnit = 1, SupplyCount = 1, Cost = new ResourceCost(gold: 1), BonusAttack = 1, AuthorityOnCraft = 2, EffectText = "When Crafted: Gain 2 Authority (first craft only). Effect: Curly Tail gains +1 Attack." },
                        new EquipmentDef { Id = "golden_war_axe", Name = "Golden War Axe", Faction = FactionId.CurlyTail, TargetUnitId = "curly_tail", MaxPerUnit = 1, SupplyCount = 1, Cost = new ResourceCost(gold: 2), AuthorityOnCraft = 2, EffectText = "When Crafted: Gain 2 Authority. Effect: Once per turn, start 1 free Battle on Curly Tail's tile that includes Curly Tail (it does not use a Main phase action; use it from the Turn Guide). Curly Tail cannot be moved by enemy effects." },
                        new EquipmentDef { Id = "golden_gauntlet", Name = "Golden Gauntlet", Faction = FactionId.CurlyTail, TargetUnitId = "curly_tail", MaxPerUnit = 1, SupplyCount = 1, Cost = new ResourceCost(gold: 2), AuthorityOnCraft = 2, EffectText = "When Crafted: Gain 2 Authority. Effect: When Curly Tail wins a battle, choose 1 enemy special unit to take 2 HP of the damage dealt (ignoring 1 HP limit)." },
                        new EquipmentDef { Id = "golden_chestplate", Name = "Golden Chest Plate", Faction = FactionId.CurlyTail, TargetUnitId = "curly_tail", MaxPerUnit = 1, SupplyCount = 1, Cost = new ResourceCost(gold: 1), BonusDefense = 2, AuthorityOnCraft = 2, EffectText = "When Crafted: Gain 2 Authority. Effect: Curly Tail gains +2 Defense." },
                        new EquipmentDef { Id = "tyrants_crown", Name = "Tyrant's Crown", Faction = FactionId.CurlyTail, TargetUnitId = "curly_tail", MaxPerUnit = 1, SupplyCount = 1, Cost = new ResourceCost(gold: 2), BonusHP = 2, AuthorityOnCraft = 2, EffectText = "When Crafted: Gain 2 Authority. Effect: Curly Tail gains +2 maximum HP and heals to full HP when equipped." }
                    }
                },

                // Faction 2: Horde of Millions (Part 15 Faction 2)
                new FactionDef
                {
                    Id = FactionId.HordeOfTheMillions,
                    Name = "Horde of Millions",
                    Tier = FactionDifficultyTier.RecommendedForNewPlayers,
                    DifficultyRatingOutOf10 = 2,
                    ShortSummary = "Mid game faction made up of an endless swarm of rabbits that wins by digging in everywhere, foraging on other critters' tiles and being impossible to remove.",
                    HowToScoreAuthority = "Burrow Effect (at the start of your End phase, count your Burrows on the board): 1 Authority for every 2 Burrows. On the Search for Food (in your End phase, count Millions on each tile that has enemy pieces): 1 Authority for every 3 Millions on such a tile, at most 1 per turn. Plague card (an enemy who shares a tile with Millions draws from the Forage deck in their End phase; attacking the Horde does not make anyone Forage): Plague: Tribute gives you 2 Authority. Removing enemy buildings, tokens and special units.",
                    LoreDescription = "The Millions are a horde of hungry rabbits that do not seek to conquer the Continent so much as fill it. Burrow by burrow they multiply, and wherever they rummage for food, nothing is left for anyone else.",
                    SetupInstructions = "Place 2 Burrows on 2 separate forest tiles with no enemy units. A Burrow can't go within 2 tiles of another faction's building or units. Then place 2 Millions units on each of those tiles. During setup, no other player may set up within 2 tiles of the Horde's pieces.",
                    PrimaryColor = Palette.FromHex("#D99B66"),
                    BannerColor = Palette.FromHex("#F27BBF"),   // the Horde's faction color is pink; the models keep their colors
                    SecondaryColor = Palette.FromHex("#F5E6D3"),
                    PrimaryBuilding = BuildingType.Burrow,
                    PrimaryBuildingCost = new ResourceCost(wood: 1),
                    BuildingRules = "Burrow: Craft (1 Wood) on a tile with a Millions unit and no enemy units. Start of End Phase: +1 Authority per 2 Burrows. End Phase Upkeep: Discard 1 Wood or 1 Stone of your choice per 2 Burrows (or remove 2 Burrows per unpaid Wood).",
                    SpeciesTraits = new List<string>
                    {
                        "Out of Hibernation: During your End phase, at each Burrow tile with fewer than 3 Millions units, place 1 Millions unit.",
                        "Prolific Creatures: At the start of the next player's Main phase, place 1 Millions unit on every tile with >= 1 Millions and >= 1 enemy piece (unless already >= 3 Millions).",
                        "On the Search for Food: During your End phase, gain 1 Authority per 3 Millions on each tile with >= 1 enemy piece (max 1 Authority/turn).",
                        "Oblivious to Danger: When the Horde loses a battle, it does not deal mandatory loser damage."
                    },
                    EnemyAuthorityScoring = new List<string>
                    {
                        "Removing a Burrow, Gluttony Token, or Catapult Token: 1 Authority.",
                        "Using your own Catapult (non-Horde players): 1 Authority per use.",
                        "Removing the King of the Millions: 2 Authority."
                    },
                    MaterialsManifest = new List<string>
                    {
                        "30 Millions units", "1 King of the Millions special unit",
                        "2 Catapult Tokens", "3 Gluttony Tokens", "3 Burrow Buildings", "7-Card Forage Deck (3 Plague, 4 Rummage)"
                    },
                    Units = new List<UnitDef>
                    {
                        new UnitDef { Id = "millions", Name = "Millions", Faction = FactionId.HordeOfTheMillions, IsSpecialUnit = false, BaseAttack = 0, BaseDefense = 0, BaseMaxHP = 1, SupplyCount = 30, SummoningCondition = "Recruit at Burrows", AbilitiesText = "Forage: Each other player's End phase, if sharing a tile with a Millions, they draw 1 Forage card, apply it, and shuffle it back. Other People's Gluttony (free craft, Excavation): Discard 1 Gold -> place Gluttony Token on a Millions tile. Gluttony's Lure: once per turn in your End phase, a Gluttony Token lures 1 enemy unit from an adjacent tile onto it, and that unit fights the Millions there in a free battle. Prolific Creatures (on the next player's turn): at the start of the next player's Main phase, 1 Millions joins every tile with a Millions and an enemy piece (up to 3). Out of Hibernation: in your End phase, 1 Millions comes out of each Burrow with fewer than 3. On the Search for Food: in your End phase, 1 Authority per 3 Millions on a tile with an enemy piece (1 per turn). Oblivious to Danger: when the Horde loses a battle it deals no damage back. Forage cards drawn by other players can also summon Millions onto their tiles." },
                        new UnitDef { Id = "king_of_the_millions", Name = "King of the Millions", Faction = FactionId.HordeOfTheMillions, IsSpecialUnit = true, BaseAttack = 0, BaseDefense = 0, BaseMaxHP = 2, SupplyCount = 1, SummoningCondition = "Discard 1 Gold, 1 Stone, and 1 Wood -> Place King on a tile with a Burrow (can be summoned again after being removed).", AbilitiesText = "Spread the Fun: When summoned, every other player draws 1 Forage card. Multiply: Once per Main phase, place 1 Millions unit on any tile with room for it." }
                    },
                    SubDeckCards = BuildMillionsForageDeck8()
                },

                // Faction 3: Platypus Papacy (Part 15 Faction 3)
                new FactionDef
                {
                    Id = FactionId.PlatypusPapacy,
                    Name = "Platypus Papacy",
                    Tier = FactionDifficultyTier.RecommendedForNewPlayers,
                    DifficultyRatingOutOf10 = 2,
                    ShortSummary = "Mid to late game faction that martyrs Pilgrims to fuel a Crusade that only grows stronger with time.",
                    HowToScoreAuthority = "Alms (at 5 Faith, level up the Platy-Pope): 3 Authority. Martyrdom (when a Pilgrim ends a Move on a tile with enemy units, remove it) gives 1 Faith. Holy Relic Token (a Crusader ability: pay 1 Wood, 1 Stone and 1 Gold to put the token on the Citadel's tile): 1 Authority when placed. Alms (spend 5 Faith while the Platy-Pope is on the board to raise his level): 1 Authority each time. Level 5 (once per turn, spend 5 Faith): 1 Authority. Crusade (Level 2 and up: your Crusaders remove an enemy unit during a Crusade): 1 Authority each. Removing enemy buildings, tokens and special units (1 extra Authority during a Crusade, which starts each time the Platy-Pope levels up).",
                    LoreDescription = "The Papacy holds the platypus to be the divinely inspired creation of a divine being. Turning away from the heresy of the Ananke, the Platypus Pilgrims carry their gospel into hostile lands and die for it gladly.",
                    SetupInstructions = "Place the Citadel, 3 Pilgrims, and the Platy-Pope on a forest or stream tile with no enemy units. Set the Faith Meter and the Platy-Pope Level Meter to 0. During setup, no other player may set up any piece within 3 tiles of the Citadel.",
                    PrimaryColor = Palette.FromHex("#C49A6C"),
                    SecondaryColor = Palette.FromHex("#F5E6A8"),
                    PrimaryBuilding = BuildingType.TheCitadel,
                    PrimaryBuildingCost = new ResourceCost(wood: 2, stone: 2),
                    BuildingRules = "The Citadel (1 piece, forest or stream tile): Recruits Pilgrims + Crusaders based on Platy-Pope Level (Lv0: 1 Pilgrim; Lv1+: +1 Crusader; Lv3+: +2 more Crusaders). If not on board, rebuild in Excavation for 1 Wood + 1 Stone and place 1 Pilgrim + 1 Crusader.",
                    SpeciesTraits = new List<string>
                    {
                        "Prophetic Vision: At the start of your Draw phase, before drawing, look at top 3 Relic cards: add 1 to Hand and put 2 on bottom of deck.",
                        "Alms: Once per Main phase while Platy-Pope is on board and Faith == 5 -> Raise Platy-Pope Level by 1, gain 3 Authority, reset Faith to 0.",
                        "Indulgences: During your Main phase, discard 1 Gold to gain 2 Faith.",
                        "Peaceful Travelers (Pilgrims): When a side made up only of Pilgrims loses a battle, it does not deal the 1 HP of mandatory loser damage.",
                        "Crucifixion (Platy-Pope Level 3+): Once per turn (no more), during your Main phase, remove 1 of your Pilgrims from the board to gain 1 Faith.",
                        "Platy-Pope Return: Start of Excavation phase, if Platy-Pope is off board and Citadel is on board, place Platy-Pope at Citadel at full HP (Level resets to 1, Faith to 0).",
                        "Crusade: When the Platy-Pope reaches Level 1, and each time it levels up after that, enter a Crusade for your next 2 turns (overlapping Crusades add together). During a Crusade, Crusaders gain +1 Attack, removing an enemy building, token or special unit gives 1 extra Authority, and winning a battle gives 1 Faith. At Level 2 and up, Crusaders removing enemy units score Authority (and enemies removing Crusaders score too)."
                    },
                    EnemyAuthorityScoring = new List<string>
                    {
                        "Removing 2 or more Crusaders in one battle: 1 Authority (plus 1 per Crusader removed during a Crusade at Lv4+).",
                        "Removing a Holy Relic Token or The Citadel: 1 Authority.",
                        "Removing the Platy-Pope: 2 Authority (and Papacy loses 1 Authority)."
                    },
                    MaterialsManifest = new List<string>
                    {
                        "6 Pilgrim units", "13 Crusader units",
                        "1 Platy-Pope special unit", "2 Holy Relic Tokens", "1 Citadel Building", "1 Faith Meter & Platy-Pope Level Meter Board"
                    },
                    Units = new List<UnitDef>
                    {
                        new UnitDef { Id = "pilgrim", Name = "Pilgrim", Faction = FactionId.PlatypusPapacy, IsSpecialUnit = false, BaseAttack = 0, BaseDefense = 0, BaseMaxHP = 1, SupplyCount = 6, SummoningCondition = "Recruit at The Citadel", AbilitiesText = "Martyrdom: When a Pilgrim ends a Move action on a tile with enemy units, remove that Pilgrim to gain 1 Faith. Peaceful Travelers: when a side made up only of Pilgrims loses a battle, it does not deal the 1 HP of mandatory loser damage." },
                        new UnitDef { Id = "crusader", Name = "Crusader", Faction = FactionId.PlatypusPapacy, IsSpecialUnit = false, BaseAttack = 1, BaseDefense = 1, BaseMaxHP = 1, SupplyCount = 13, SummoningCondition = "Recruit at The Citadel (Platy-Pope Lv1+)", AbilitiesText = "Holy Relic Token: Once per Main phase while a Crusader is on board, discard 1W+1S+1G to place 1 Holy Relic Token on the Citadel's tile and immediately gain 1 Authority (+1 Faith each End phase). Crusade: during a Crusade, Crusaders get +1 Attack and every battle your side wins gives 1 Faith." },
                        new UnitDef { Id = "platy_pope", Name = "Platy-Pope", Faction = FactionId.PlatypusPapacy, IsSpecialUnit = true, BaseAttack = 0, BaseDefense = 2, BaseMaxHP = 2, SupplyCount = 1, SummoningCondition = "Starts on board; returns at Citadel at start of Excavation phase if removed.", AbilitiesText = "Unyielding: Cannot move or be moved. Crusade (2 turns on each level-up): Crusaders +1 Attack, +1 extra Authority on removing enemy building/token/special unit, +1 Faith on battle win. Lv3: Crucifixion (once per turn, remove 1 Pilgrim -> +1 Faith). Lv4: Conversion (2 Faith: turn an enemy basic unit on a Crusader's tile into a Pilgrim). Lv5: Spend 5 Faith -> +1 Authority." }
                    }
                },

                // Faction 4: Trouble Making Tanukis (Part 15 Faction 4)
                new FactionDef
                {
                    Id = FactionId.TroubleMakingTanukis,
                    Name = "Trouble Making Tanukis",
                    Tier = FactionDifficultyTier.RecommendedForNewPlayers,
                    DifficultyRatingOutOf10 = 2,
                    ShortSummary = "Mid game faction that scampers around the board collecting coins while hiding pranks and traps beneath fallen leaves.",
                    HowToScoreAuthority = "Scoring Coins (move a Coin Token onto a tile with your Shrine, or build a Shrine on a Coin; Tanukis carry up to 2 coins as they move): 3 Authority for each coin. Removing enemy buildings, tokens and special units.",
                    LoreDescription = "Inspired by the religious works of the Ananke, the Tanukis scamper across the Continent gathering the Ananke's scattered coins and dropping them off at shrines while leaving traps for travelers.",
                    SetupInstructions = "1. Place 3 Tanuki units, 1 Shrine and a random Fallen Leaves tile (an extra one: your supply of 18 stays full) on a forest tile at least 3 tiles from every other player's units; no one else sets up within 2 tiles of it. 2. After ALL other players finish setup, place 12 Coin Tokens on 12 different forest tiles with none of another player's pieces (units, buildings or faction tiles), each at least 2 tiles away from every other Coin Token and from your Shrine.",
                    PrimaryColor = Palette.FromHex("#A8792C"),
                    SecondaryColor = Palette.FromHex("#F2C94C"),
                    BannerColor = Palette.FromHex("#B8862F"),   // the faction color in menus and the Turn Guide (as in Theme.uss)
                    PrimaryBuilding = BuildingType.Shrine,
                    PrimaryBuildingCost = new ResourceCost(wood: 2),
                    BuildingRules = "Shrine: Craft (2 Wood) on a forest or Fallen Leaves tile with a Tanuki or Band. Scoring Coins: Whenever a Coin Token is moved or placed onto a tile with a Shrine, return the Coin Token to supply and gain 3 Authority!",
                    SpeciesTraits = new List<string>
                    {
                        "The Coin Hunt (compulsory): A Coin Token on the same tile as your Tanukis/Band is held and always moves with them; they can carry up to 2 Coins (a tile still holds at most 2 tokens). A Coin on a tile with 3 or more units of one enemy faction is guarded: your units can't pick it up.",
                        "Leaf Runner: your Move actions can go 1 extra tile when they end on a Fallen Leaves tile.",
                        "Quick Feet: When >= 1 HP damage is dealt to your Tanukis on a tile with >= 2 Tanukis, after 0 HP units are removed, move remaining units to adjacent tiles with no enemy units and place 1 Fallen Leaves tile on one forest tile a unit moved to. In a Taiko Drum battle they don't scatter: Quick Feet just places 1 random Fallen Leaves tile (on the battle tile, or else an adjacent forest tile), and the Band moves them afterwards as usual.",
                        "Scampering: Once during your Main phase, place 1 random Fallen Leaves tile on a forest tile with a Tanuki unit or the Band of Troublemakers.",
                        "Switcheroo (free, once per Main phase, with the Band or a basic Tanuki on the board): two of your Fallen Leaves tiles, flipped ones included, swap places."
                    },
                    EnemyAuthorityScoring = new List<string>
                    {
                        "Removing a flipped Fallen Leaves tile (isolated): the remover gains 1 Wood, no Authority (returns to forest tile, leaf shuffled back into stack).",
                        "Removing a Shrine: 1 Authority.",
                        "Removing A Band of Troublemakers: 2 Authority."
                    },
                    MaterialsManifest = new List<string>
                    {
                        "18 Tanuki units", "1 A Band of Troublemakers special unit",
                        "3 Shrine Buildings", "20 Coin Tokens", "10 Prank Leaf Fallen Leaves Tiles", "8 Trap Leaf Fallen Leaves Tiles", "1 extra Fallen Leaves Tile for the starting Shrine (not part of the supply)"
                    },
                    Units = new List<UnitDef>
                    {
                        new UnitDef { Id = "tanuki", Name = "Tanuki", Faction = FactionId.TroubleMakingTanukis, IsSpecialUnit = false, BaseAttack = 1, BaseDefense = 1, BaseMaxHP = 1, SupplyCount = 18, SummoningCondition = "Recruit at Shrines", AbilitiesText = "Scampering: once per Main phase, place a random Fallen Leaves tile on a forest tile with a Tanuki unit. Any player can Loot a Fallen Leaves tile for 1 Wood. Quick Feet (on any turn): when 1 HP or more is dealt to your Tanukis on a tile with 2 or more Tanukis, the survivors scatter to adjacent tiles with no enemy units and leave a Fallen Leaves tile behind. The Coin Hunt (on any turn): Tanukis carry up to 2 Coin Tokens. A Coin Token on a tile with your Tanukis is picked up and moves with them, at most 2 at a time (a tile still holds at most 2 tokens); moving a Coin onto your Shrine scores 3 Authority. Leaf Runner: a Move that ends on a Fallen Leaves tile can go 1 extra tile." },
                        new UnitDef { Id = "band_of_troublemakers", Name = "A Band of Troublemakers", Faction = FactionId.TroubleMakingTanukis, IsSpecialUnit = true, BaseAttack = 2, BaseDefense = 2, BaseMaxHP = 3, SupplyCount = 1, SummoningCondition = "During Main phase, if 3+ Tanukis are on the same tile, remove 3 Tanukis and discard 1 Gold to place the Band. You can only have one Band at a time.", AbilitiesText = "Belly Drums (Draw phase): Place a Fallen Leaves tile on up to 2 forest tiles with a Coin Token and no enemy units. Taiko Drum (1 Main phase action, with the Band on a tile with an enemy unit): 1 Tanuki from your supply runs in free from an adjacent forest or Fallen Leaves tile, then the Band declares a battle there. After the HP damage, the Band and the basic Tanukis on its tile move to an adjacent tile of your choice, and you may place 1 random Fallen Leaves tile there. Switcheroo (free, once per Main phase, with the Band or a basic Tanuki on the board): two of your Fallen Leaves tiles, flipped ones included, swap places. No Honor Amongst Troublemakers: On 0 HP, return to supply and place 1 Tanuki on up to 3 adjacent forest/Fallen Leaves tiles (remover gains 2 Authority). The Coin Hunt: the Band carries up to 2 Coin Tokens. Coins on its tile are picked up and move with it, at most 2 at a time; a Coin moved onto your Shrine scores 3 Authority. Leaf Runner: a Move that ends on a Fallen Leaves tile can go 1 extra tile." }
                    }
                },

                // Faction 5: Necro-mouser (Part 15 Faction 5)
                new FactionDef
                {
                    Id = FactionId.Necromouser,
                    Name = "Necro-mouser",
                    Tier = FactionDifficultyTier.RecommendedForNewPlayers,
                    DifficultyRatingOutOf10 = 6,
                    ShortSummary = "Late game faction that harvests the dead from every battle, hoards resources, and spends fallen units to summon powerful undead horrors.",
                    HowToScoreAuthority = "Undead Shackles (once in your End phase, count the Dead in your Cauldron, which fills from every battle): 1 Authority for every 2 Dead, at most 2 per turn. Summoning special units (remove Dead from the Cauldron while the Necromouser is on the board): Bloat 1, Vanguard 3, Brute 3. Ring of Favor (equipment: when the Bloat explodes): 1 more Authority. Removing enemy buildings, tokens and special units.",
                    LoreDescription = "The incarnate of death came to the Continent long before the other factions did. Where armies clash he seeds his creeping miasma, and the fallen of every banner rise again in his service.",
                    SetupInstructions = "At the very end of setup (after any Tanuki Coin Tokens), place 3 Miasma Tiles faceup on any tiles, ignoring other factions' setup restrictions (except the Citadel's); they can be next to each other. Start with 2 Dead in the Cauldron.",
                    PrimaryColor = Palette.FromHex("#7B46B8"),
                    SecondaryColor = Palette.FromHex("#D6C9E8"),
                    BannerColor = Palette.FromHex("#8E5CC4"),   // the faction color in menus and the Turn Guide (as in Theme.uss)
                    PrimaryBuilding = BuildingType.None,
                    PrimaryBuildingCost = new ResourceCost(),
                    BuildingRules = "Necromouser has no building and cannot use the recruitment main phase action or the comeback mechanic.",
                    SpeciesTraits = new List<string>
                    {
                        "Hoarder: You can hold up to 8 resources instead of 6.",
                        "Plague: When you spend Gold on equipment, you must place 1 Miasma Tile directly adjacent to an existing Miasma Tile (if one is left and a tile is free).",
                        "Undead Shackles: Once during your end phase, gain 1 Authority per 2 Dead in the Cauldron (cap 2 Authority per turn).",
                        "Cauldron: When a unit is removed on a Miasma Tile or an adjacent tile, place 1 removed unit from each faction onto the Cauldron as 'Dead'.",
                        "Arise: Once per turn, spend 1 Dead from the Cauldron to summon 1 Skeleton Unit on a Miasma Tile or on the Necromouser's tile.",
                        "Miasma Tiles: a Miasma Tile replaces the tile it covers (it is no longer a forest, stream or ruin). Any player can loot it for 1 Wood, 1 Stone or 1 Gold at random."
                    },
                    EnemyAuthorityScoring = new List<string>
                    {
                        "Removing a Necromouser special unit (the Bloat, the Vanguard or the Brute): 1 Authority (the Bloat also gives the remover 1 random resource), + free loot 1 equipment material (adds 1 Skeleton to Cauldron).",
                        "Reducing the Necromouser to 0 HP (Cowardice triggers): 1 Authority.",
                        "Removing an isolated Miasma Tile: Attacker gains 1 Authority, Necromouser adds 1 Skeleton from supply to Cauldron."
                    },
                    MaterialsManifest = new List<string>
                    {
                        "1 Necromouser special unit", "3 Bloat special units",
                        "3 Vanguard special units", "3 Brute special units", "18 Skeleton units",
                        "9 Miasma Tiles", "1 Cauldron Card", "6 Sword, 3 Helmet, 3 Shield, 3 Boots, 3 Locket, 3 Ring Equipment Cards"
                    },
                    Units = new List<UnitDef>
                    {
                        new UnitDef { Id = "skeleton", Name = "Skeleton", Faction = FactionId.Necromouser, IsSpecialUnit = false, BaseAttack = 1, BaseDefense = 0, BaseMaxHP = 1, SupplyCount = 18, SummoningCondition = "Arise trait or Miasma awakening", AbilitiesText = "Spread the Bad News: Once during your main phase, remove 1 Skeleton Unit from the board (does not go to Cauldron) to place a Miasma Tile on its tile. Summoned by Arise: once per turn, spend 1 Dead from the Cauldron to summon 1 Skeleton on a Miasma Tile or on the Necromouser's tile." },
                        new UnitDef { Id = "necromouser", Name = "Necromouser", Faction = FactionId.Necromouser, IsSpecialUnit = true, BaseAttack = 0, BaseDefense = 0, BaseMaxHP = 1, SupplyCount = 1, SummoningCondition = "First time a unit is removed on/adjacent to a Miasma Tile: summon the Necromouser + 2 Skeletons on a tile next to where it fell (the Necromouser player picks; Miasma Tiles are not flipped).", AbilitiesText = "Necromancy: Summon 1 special unit/turn. Cowardice: Cannot be attacked while friendly units share his tile; when isolated and removed, move to a tile 2 away of your choice and place up to 3 Miasma Tiles on adjacent tiles of your choice (the player who reduced him to 0 HP scores 1 Authority). Each special unit he summons gives 1 Authority to whoever removes it. The Cauldron (on any turn): whenever a unit is removed on or next to a Miasma Tile, 1 Dead per faction goes into the Cauldron. Awakening: the first unit removed near your Miasma brings him out with 2 Skeletons on a tile next to it." },
                        new UnitDef { Id = "the_bloat", Name = "Bloat", Faction = FactionId.Necromouser, IsSpecialUnit = true, BaseAttack = 1, BaseDefense = 2, BaseMaxHP = 1, SupplyCount = 3, SummoningCondition = "Remove 1 Dead from Cauldron -> Gain 1 Authority, summon on Necromouser's tile.", AbilitiesText = "Necrosis works even on a Glacier Tile, frozen or not. Necrosis (Draw phase only): Explode to deal 1 HP to every enemy unit on its tile. If removed before exploding, remover gains 1 Authority + 1 resource." },
                        new UnitDef { Id = "the_vanguard", Name = "Vanguard", Faction = FactionId.Necromouser, IsSpecialUnit = true, BaseAttack = 0, BaseDefense = 2, BaseMaxHP = 2, SupplyCount = 3, SummoningCondition = "Remove 3 Dead from Cauldron -> Gain 3 Authority, summon on Necromouser's tile.", AbilitiesText = "Devotion: If Necromouser is defending on an adjacent tile, Vanguard and all friendly units on Vanguard's tile join the defending battle." },
                        new UnitDef { Id = "the_brute", Name = "Brute", Faction = FactionId.Necromouser, IsSpecialUnit = true, BaseAttack = 2, BaseDefense = 0, BaseMaxHP = 2, SupplyCount = 3, SummoningCondition = "Remove 3 Dead from Cauldron -> Gain 3 Authority, summon on Necromouser's tile.", AbilitiesText = "Can equip up to 2 Anankian Swords (+1 ATK each) and 1 Leather Boots (+1 Move)." }
                    },
                    Equipment = new List<EquipmentDef>
                    {
                        new EquipmentDef { Id = "locket_of_memory", Name = "Locket of Memory", Faction = FactionId.Necromouser, TargetUnitId = "the_bloat", MaxPerUnit = 1, SupplyCount = 3, Cost = new ResourceCost(stone: 2), EffectText = "Bloat explosion gains a 1-tile radius." },
                        new EquipmentDef { Id = "ring_of_favor", Name = "Ring of Favor", Faction = FactionId.Necromouser, TargetUnitId = "the_bloat", MaxPerUnit = 1, SupplyCount = 3, Cost = new ResourceCost(wood: 1, gold: 1), EffectText = "When Bloat explodes, gain 1 more Authority and place a Miasma Tile on that tile. The Miasma Tile replaces any tile already there, even another faction's unique tile." },
                        new EquipmentDef { Id = "anankian_helmet", Name = "Anankian Helmet", Faction = FactionId.Necromouser, TargetUnitId = "the_vanguard", MaxPerUnit = 1, SupplyCount = 3, Cost = new ResourceCost(wood: 1, stone: 1), EffectText = "Once per game, when your units in a battle with the equipped Vanguard are about to take damage, take 1 HP less." },
                        new EquipmentDef { Id = "anankian_shield", Name = "Anankian Shield", Faction = FactionId.Necromouser, TargetUnitId = "the_vanguard", MaxPerUnit = 1, SupplyCount = 3, Cost = new ResourceCost(stone: 1, gold: 1), BonusDefense = 1, EffectText = "+1 Defense to equipped Vanguard and any other friendly units on its tile." },
                        new EquipmentDef { Id = "anankian_sword", Name = "Anankian Sword", Faction = FactionId.Necromouser, TargetUnitId = "the_brute", MaxPerUnit = 2, SupplyCount = 6, Cost = new ResourceCost(stone: 1, gold: 1), BonusAttack = 1, EffectText = "+1 Attack to equipped Brute (up to 2 Swords per Brute)." },
                        new EquipmentDef { Id = "leather_boots", Name = "Leather Boots", Faction = FactionId.Necromouser, TargetUnitId = "the_brute", MaxPerUnit = 1, SupplyCount = 3, Cost = new ResourceCost(wood: 1), BonusMove = 1, EffectText = "+1 tile movement per movement action for every unit of yours moving off the Brute's tile." }
                    }
                },

                // Faction 6: Firestarting Squirrels (Part 15 Faction 6)
                new FactionDef
                {
                    Id = FactionId.FirestartingSquirrels,
                    Name = "Firestarting Squirrels",
                    Tier = FactionDifficultyTier.RecommendedForNewPlayers,
                    DifficultyRatingOutOf10 = 6,
                    ShortSummary = "Aggressive early game faction that burns down the forest and profits from the chaos, forcing enemies off tiles with fire and disrupting their resources.",
                    HowToScoreAuthority = "Flames of War (after your Fire Tiles resolve in your End phase): 1 Authority for every 1 HP of fire damage to enemy units and for every 2 enemy units the fire moved, at most 3 per End phase. Burning Gold (Disruption or Burn the Deck burns a Gold card): 1 Authority each. Burning a relic card that costs Gold to craft (Disruption, Flameweaver, Ignite): 1 Authority each. Removing enemy buildings, tokens and special units.",
                    LoreDescription = "The Squirrels use Acorn Firestarters to create Fire Tiles that damage enemy units, drive enemies out, and burn the Continent's resources.",
                    SetupInstructions = "Place 1 Bunker and 3 Squirrel Units on a forest tile at least 4 tiles from every other player's units and buildings (no one else may set up within 3 tiles of a Squirrel piece either). Place 2 Charcoal resources in your resource pile. During setup, no other player may place units within 3 tiles of a Bunker.",
                    PrimaryColor = Palette.FromHex("#E85E1C"),   // a slightly more orange take on the Fire Tile color
                    SecondaryColor = Palette.FromHex("#3B322C"),
                    PrimaryBuilding = BuildingType.Bunker,
                    PrimaryBuildingCost = new ResourceCost(stone: 2),
                    BuildingRules = "Bunker: Craft (2 Stone) on a tile with a Squirrel unit. Fire Tiles never damage or burn the Bunker, and Squirrel units on a tile with a Bunker cannot take damage from or be moved by a Fire Tile.",
                    SpeciesTraits = new List<string>
                    {
                        "Unquenchable Spirit: Once per Main phase, a Squirrel or the Pyromaniac on a Fire Tile can use a Main Phase action to loot the Fire Tile for 1 Charcoal card. Only the Squirrels can loot Fire Tiles, and only for Charcoal.",
                        "Flames of War: End of Fire Tile resolutions -> +1 Authority per 1 HP damage dealt to enemies, +1 Authority per 2 enemies moved by Fire (max 3/turn).",
                        "Burn Out: a Fire Tile leaves the board after it has burned in 2 of your End phases. It spreads only once in its life.",
                        "Thaw: at the start of your Draw phase, every Glacier Tile next to one of your Fire Tiles melts back into the tile it was before.",
                        "Disruption: Once per Main phase, at most 3 times per game -> Burn 1 card of your choice from your Resource Pile and 1 card from the Excavation Area (+1 Authority if you burned Gold, and +1 if the burned relic costs Gold to craft).",
                        "Removing a Fire Tile (during Main phase with unit on it, discard 1 Stone): 1 Authority.",
                        "Removing the Pyromaniac: 2 Authority."
                    },
                    MaterialsManifest = new List<string>
                    {
                        "15 Squirrel units", "1 Pyromaniac special unit",
                        "6 Fire Tiles", "3 Oil Tokens", "3 Bunker Buildings", "6 Charcoal Resources", "3 Acorn Firestarter Cards"
                    },
                    Units = new List<UnitDef>
                    {
                        new UnitDef { Id = "squirrel", Name = "Squirrel", Faction = FactionId.FirestartingSquirrels, IsSpecialUnit = false, BaseAttack = 1, BaseDefense = 0, BaseMaxHP = 1, SupplyCount = 15, SummoningCondition = "Recruit at Bunkers", AbilitiesText = "Acorn Firestarter (Excavation phase, uses your Craft action and your whole Excavation phase: no unearthing, assembling or Bunker that turn): Discard 1 Charcoal + 1 Wood to craft; it sits with your crafted cards; discard 1 crafted Firestarter to place a Fire Tile on a Squirrel's forest tile or a tile with an Oil Token. Fire Tiles (on any turn): when enemies move onto one of your Fire Tiles, 1 of the units that entered takes 1 HP. Unquenchable Spirit: once per Main phase, a Squirrel on a Fire Tile can use 1 Main action to loot it for 1 Charcoal. Flames of War: in your End phase, 1 Authority per 1 HP your fire deals to enemies and per 2 enemy units it drives out (up to 3)." },
                        new UnitDef { Id = "pyromaniac", Name = "Pyromaniac", Faction = FactionId.FirestartingSquirrels, IsSpecialUnit = true, BaseAttack = 2, BaseDefense = 0, BaseMaxHP = 2, SupplyCount = 1, SummoningCondition = "Main phase, while there are 2 or more Fire Tiles on the board: summon on a Fire Tile (no cost).", AbilitiesText = "Affinity: Immune to Fire Tiles. Flameweaver: Burn 1 hand card of your choice -> move 1 Fire Tile to an adjacent tile that can take one. Pyromancy: Burn any 1 resource -> place a Fire Tile on Pyromaniac's tile. Oil Spill: Burn 1 Charcoal -> place an Oil Token on a tile next to the Pyromaniac, even one with other factions' units, a stream, a ruin or a faction's unique tile. Any tile with an Oil Token can become a Fire Tile (Flameweaver, an Acorn Firestarter, or a fire spreading onto it)." }
                    }
                },

                // Faction 7: Capybara Caravan (Part 15 Faction 7)
                new FactionDef
                {
                    Id = FactionId.CapybaraCaravan,
                    Name = "Capybara Caravan",
                    Tier = FactionDifficultyTier.RecommendedForNewPlayers,
                    DifficultyRatingOutOf10 = 5,
                    ShortSummary = "Peaceful economic faction that expands the stream network and profits from enemy movements through guests and trade.",
                    HowToScoreAuthority = "Customary Greeting (once in your End phase, if any player has a Guest unit): 1 Authority (at most 1 per turn). Traveling Caravan (another player buys a Traded Good from your Trader's stall): 1 Authority each sale, and 1 more each time a Traded Good's effect is used. Removing enemy buildings, tokens and special units.",
                    LoreDescription = "At the bottom of the stream are remnants of the Ananke, and the capybaras dredge that memory up one relic at a time and sell those relics using their merchants.",
                    SetupInstructions = "Place 3 Capybara units, the Capybara Trader, and 1 Wallow on a stream tile.",
                    PrimaryColor = Palette.FromHex("#68B5D6"),
                    SecondaryColor = Palette.FromHex("#5BC0BE"),
                    PrimaryBuilding = BuildingType.Wallow,
                    PrimaryBuildingCost = new ResourceCost(wood: 1, stone: 1),
                    BuildingRules = "Wallow: Craft (1 Wood, 1 Stone) on a stream or forest tile with one of your Capybara units on it.",
                    SpeciesTraits = new List<string>
                    {
                        "Watering Hole: An enemy unit becomes a Guest when it enters a tile with a Wallow and a Capybara unit, when a Wallow is built on its tile, when it is placed after buying from the Capybara Trader, or while it is on the Riverkeeper's tile. The Capybaras' own units (the Riverkeeper and the Capybara Trader included) are never Guests. A Guest has +1 Defense (a Deceiver doesn't). A Guest stops being one when it leaves its tile, attacks the Capybara Trader or the Riverkeeper, or destroys a Wallow; when one guest breaks the peace that way, every guest of that faction becomes a Deceiver. A guest the Capybaras attack stops being a guest but does not become a Deceiver (Deceivers are the Riverkeeper's to punish). Guests never stop the Capybaras from looting a tile or building a Wallow on it, and the Capybaras and their Wallow never stop a guest's owner from looting that tile or building there.",
                        "Peaceful: the Capybara Trader never attacks (he can't start a battle or join an attack). Your other capybaras still can.",
                        "Passing Through: the Capybara Trader never stops another player from building or looting on his tile.",
                        "Customary Greeting: Once during your End phase, gain 1 Authority if any player (you included) has a Guest unit (at most 1 Authority per turn)."
                    },
                    EnemyAuthorityScoring = new List<string>
                    {
                        "Buying a Traded Good Card from the Capybara Trader: 1 Authority to the Capybara player (the buyer gains none).",
                        "Removing the Capybara Trader or a Wallow: 1 Authority.",
                        "Removing the Riverkeeper: 2 Authority."
                    },
                    MaterialsManifest = new List<string>
                    {
                        "3 Wallows", "Traded Goods Deck (7 cards)", "Riverkeeper's Pact gear (3 cards: Deluge, Gracious Host, Retribution)",
                        "1 Riverkeeper special unit", "1 Capybara Trader special unit",
                        "15 Capybara units", "12 Stream Tiles (all start in the supply; a Stream Tile never goes on a tile that is already a stream)"
                    },
                    Units = new List<UnitDef>
                    {
                        new UnitDef { Id = "capybara", Name = "Capybara", Faction = FactionId.CapybaraCaravan, IsSpecialUnit = false, BaseAttack = 0, BaseDefense = 0, BaseMaxHP = 2, SupplyCount = 15, SummoningCondition = "Recruit at Wallows", AbilitiesText = "Forage: Once per Main phase on a stream tile, draw 1 relic deck card. Semiaquatic: For 1 Move action, move across 2 stream tiles. Watering Hole (on any turn): enemy units that move onto a tile with your Wallow and a Capybara become Guests. Customary Greeting: in your End phase, 1 Authority if any player has a Guest unit." },
                        new UnitDef { Id = "capybara_trader", Name = "Capybara Trader", Faction = FactionId.CapybaraCaravan, IsSpecialUnit = true, BaseAttack = 0, BaseDefense = 2, BaseMaxHP = 2, SupplyCount = 1, SummoningCondition = "Starts on board; if off board during Excavation phase, discard 2 relic cards of your choice from your Hand to place it at a Wallow.", AbilitiesText = "Peaceful: never attacks. Traveling Caravan: Players with a unit on the Trader's tile can buy from the 3-card Traded Goods Stall, choosing which resources pay for it (+1 Authority to the Capybaras, buyer places 1 basic unit as Guest at a Wallow). Peddling: 1 free Move action each turn (up to 2 land or 3 stream tiles). Dredge: discard 1 relic card to remove 1 card from the Trader's stall, then replace it with any other Traded Good card from the deck. Buying is always optional. Mellow: when attacked, he deals no damage back. Passing Through: he never stops other players building or looting on his tile. He is never a Guest." },
                        new UnitDef { Id = "riverkeeper", Name = "Riverkeeper", Faction = FactionId.CapybaraCaravan, IsSpecialUnit = true, BaseAttack = 0, BaseDefense = 0, BaseMaxHP = 3, SupplyCount = 1, SummoningCondition = "During Main phase with 2+ Wallows on board: Discard 1 Stone + 2 Gold -> Summon at a Wallow.", AbilitiesText = "Rejuvenate: During your Main phase, discard 1 Gold to heal the Riverkeeper 1 HP (repeatable). The Riverkeeper's Pact: once per turn while he is on the board, buy 1 of his 3 gear cards (a faction deck of their own; only he can wear them, no one else can buy them, and he loses them if he leaves the board). Deluge (1 Stone): free, once per Main phase, his tile becomes a river tile (any tile, even another faction's unique tile). Gracious Host (1 Wood): free, once per turn, choose a player who has no Guest and whom you haven't invited yet (each player once per game); they place 1 of their basic units from their supply at one of your Wallows (their choice), and it becomes a Guest. Retribution (1 Gold): free, once per turn while he stands on a stream tile, drown 1 basic Deceiver on his tile (it loses 1 HP) and gain 1 Authority. Deceivers: a guest that destroys a Wallow, attacks a Capybara unit or deals damage to one becomes a Deceiver, and so does every other guest of its faction; it can never be a guest again, and the Riverkeeper can drown it." }
                    },
                    SubDeckCards = BuildCapybaraTradedGoodsDeck8()
                },

                // Faction 8: Briared Flower (Part 15 Faction 8)
                new FactionDef
                {
                    Id = FactionId.BriaredFlower,
                    Name = "Briared Flower",
                    Tier = FactionDifficultyTier.RecommendedForNewPlayers,
                    DifficultyRatingOutOf10 = 4,
                    ShortSummary = "Explosive special unit faction that scores Authority by hurling thorns across the board and scattering seeds in its wake.",
                    HowToScoreAuthority = "Thistle Barrage (up to twice in your Main phase, spend Thorns and resources to hit enemy units within range of a Briar): 1 Authority for every 2 HP of damage. Furious Lashing (at 0 Thorns, once per Main phase, hit 1 enemy unit within 1 tile): 1 Authority if it removes that unit. Bursting Into Bloom (remove a Thorned Sapling to hit an enemy unit on its tile): 1 Authority if it removes that unit. Pollination (in your End phase, count the tiles with your Thorned Saplings): 1 Authority with 4 or more tiles. Removing enemy buildings, tokens and special units.",
                    LoreDescription = "Born with an instinctual hatred of other creatures, the Blooming Briar hurls its spines across the Continent so that its seedlings might take root, and when stripped bare, thrashes out one last fury.",
                    SetupInstructions = "Place the Blooming Briar with 6 Thorns, 2 Thorned Saplings, and 1 Prickly Thicket on a forest tile with no enemy pieces within 4 tiles. Other factions cannot place their pieces within 4 tiles of any Briared Flower pieces during setup.",
                    PrimaryColor = Palette.FromHex("#C2295A"),
                    SecondaryColor = Palette.FromHex("#5E8C31"),
                    BannerColor = Palette.FromHex("#FF4C75"),   // the faction color in menus and the Turn Guide (as in Theme.uss)
                    PrimaryBuilding = BuildingType.PricklyThicket,
                    PrimaryBuildingCost = new ResourceCost(wood: 2),
                    BuildingRules = "Prickly Thicket: Craft (2 Wood) on a forest tile with a Thorned Sapling or Blooming Briar. Effect: Once per Main phase, if Blooming Briar is on a Prickly Thicket tile, remove the Prickly Thicket to give Blooming Briar +1 Thorn.",
                    SpeciesTraits = new List<string>
                    {
                        "In Half Bloom: During Main phase, remove 2 resources from Resource Pile and 3 Thorned Saplings from the board to place 1 Blooming Briar with 2 Thorns at a Prickly Thicket.",
                        "Branching Out: Thistle Barrage gains +1 tile range while the Blooming Briar is on one of your Prickly Thickets (3 tiles -> 4 tiles).",
                        "Rooted In Place: During your turn, the Blooming Briar can only move 1 tile for the entire turn. The Blooming Briar and Thorned Saplings can only move onto forest tiles (not fire, stream, ruin or glacier tiles), and the Briar cannot be moved onto stream tiles.",
                        "Pollination: During your End phase, gain 1 Authority if you have Thorned Saplings on 4+ different tiles.",
                        "Propagation: In your Main phase, use 1 Main Phase action (a recruitment action) and pay 1 Wood to place a Thorn Seed Token on a forest or Fallen Leaves tile up to 3 tiles from a Blooming Briar.",
                        "Wither: Once per Main phase, as a free effect, a Blooming Briar can remove itself from the board. You gain 1 Wood, then place 2 Thorn Seed Tokens on a forest or Fallen Leaves tile up to 3 tiles from where it stood.",
                        "Rooted: the Blooming Briar, Thorned Saplings and Thorn Seed Tokens can only be placed, recruited, moved or pushed onto forest or Fallen Leaves tiles (never Fire, stream, ruin, Glacier or Capybara Stream Tiles). An effect that would push them anywhere else leaves them where they are.",
                        "Bloom Forth: In your Excavation phase, instead of anything else that phase, remove 2 of your Thorn Seed Tokens on a forest tile to summon a Blooming Briar there with 3 Thorns. Your second Blooming Briar can only be summoned this way.",
                        "Two Briars: each Blooming Briar has its own Thorns. Abilities spend or add Thorns on the Briar they use."
                    },
                    EnemyAuthorityScoring = new List<string>
                    {
                        "Removing a Prickly Thicket: 1 Authority.",
                        "Removing a Blooming Briar: 2 Authority (at 0 Thorns it triggers Last Gasp: 1 HP damage + places 1 Thorned Sapling on an adjacent forest tile)."
                    },
                    MaterialsManifest = new List<string>
                    {
                        "1 Thorn Meter",
                        "2 Blooming Briar special units", "20 Thorned Sapling units", "6 Thorn Seed Tokens",
                        "4 Prickly Thicket Buildings", "12 Thorn Tokens (markers for each Blooming Briar's Thorned Body)"
                    },
                    Units = new List<UnitDef>
                    {
                        new UnitDef { Id = "thorned_seed", Name = "Thorned Sapling", Faction = FactionId.BriaredFlower, IsSpecialUnit = false, BaseAttack = 0, BaseDefense = 0, BaseMaxHP = 1, SupplyCount = 20, SummoningCondition = "Recruit at Prickly Thickets or spawned via Thistle Barrage / Last Gasp", AbilitiesText = "Bursting Into Bloom: Once during your Main phase, use 1 Main phase action to remove 1 Thorned Sapling on a tile with an enemy unit to deal 1HP damage to 1 enemy unit there, then gain 1 Authority if you removed an enemy unit. Pollination: in your End phase, 1 Authority if your Saplings are on 4+ different tiles. Rooted: can only be placed, recruited, moved or pushed onto forest or Fallen Leaves tiles." },
                        new UnitDef { Id = "blooming_briar", Name = "Blooming Briar", Faction = FactionId.BriaredFlower, IsSpecialUnit = true, BaseAttack = 6, BaseDefense = 0, BaseMaxHP = 1, SupplyCount = 2, SummoningCondition = "The first starts on the board with 6 Thorns and respawns via In Half Bloom; the second can only be summoned with Bloom Forth (3 Thorns).", AbilitiesText = "Each Briar has its own Thorns. With 1-6 Thorns: Thistle Barrage (up to 2x/Main phase, 3 tile range, 4 on a Prickly Thicket, 1 Thorn + 1 resource of your choice per unit -> 1 HP each, the owner picks which units, & spawn Saplings; +1 Auth per 2 HP dealt; or 1 Thorn + 1 resource to remove isolated enemy buildings/tokens within 3 tiles, +1 extra Authority), Thorn Armor (1 Thorn blocks 1 HP), Sun Eater (2 Saplings + 2 resources of your choice -> +2 Thorns). At 0 Thorns (Frenzied Bloom): Withered Blossom (+3 ATK, 2 HP bypass), Furious Lashing (1 HP to 1 enemy unit within 1 tile; +1 Auth if it is removed), Last Gasp (when removed: 1 HP to an enemy on its tile and a Thorned Sapling on an adjacent forest tile). Last Gasp (on any turn): if removed at 0 Thorns, it deals 1 HP to an enemy unit on its tile and a Thorned Sapling sprouts next to it. Rooted: moves only 1 tile per turn, and only onto forest or Fallen Leaves tiles." }
                    }
                },

                // Faction 9: Goat Cabal (Part 15 Faction 9)
                new FactionDef
                {
                    Id = FactionId.GoatCabal,
                    Name = "Goat Cabal",
                    Tier = FactionDifficultyTier.RecommendedForNewPlayers,
                    DifficultyRatingOutOf10 = 9,
                    ShortSummary = "Occult faction that sacrifices its own flock, treasure and Authority to summon demons that reshape the Continent, so long as it keeps paying.",
                    HowToScoreAuthority = "Starts with 3 Authority. First summoning of each demon: 2 Authority (once per demon per game). Grimoire cards (read each turn from your faction deck): some give Authority, some take it. Effigy Token (in your Excavation phase, Purge 1 Goat on a tile with your Effigy Token): 1 Authority or 1 Gold. A Gift (when Midian is summoned): 1 Authority per Summoning Circle on the board. Greed (Lord of War rolls a die in each of its battles): 1 Authority on an even roll. Removing enemy buildings, tokens and special units.",
                    LoreDescription = "When the Ananke vanished, an older force whispered in the shadows. The Cabal traded their souls for its favor, and now they trade everything else.",
                    SetupInstructions = "Place 4 Goat units and a Summoning Circle on a forest or ruin tile 2 tiles away from all enemy pieces. Place 1 Goat on the Purgatory card. Add 1 Gold to your resource pile and start with 3 Authority. Other factions cannot place pieces within 2 tiles of a Goat unit during setup.",
                    PrimaryColor = Palette.FromHex("#7E1F22"),   // the Horned Beast's dark red: the Goats' robes too
                    SecondaryColor = Palette.FromHex("#D2462F"),
                    BannerColor = Palette.FromHex("#7E1F22"),   // the faction color in menus and the Turn Guide (as in Theme.uss)
                    PrimaryBuilding = BuildingType.SummoningCircle,
                    PrimaryBuildingCost = new ResourceCost(wood: 1, stone: 1),
                    BuildingRules = "Summoning Circle: Once during your Excavation phase, on a tile with 5 or more Goat units (Purge 1 of those Goats), or on any tile but a stream with one of your demons and no enemy units, discard 1 Wood and 1 Stone to craft a Summoning Circle there. Recruit summons 1 Goat at each Summoning Circle.",
                    SpeciesTraits = new List<string>
                    {
                        "Purgatory: Purged Goats go onto the Purgatory card, an off-board spot only you use.",
                        "Secrets of the Ancients: In your Draw phase, after you draw, read the top Grimoire card and apply it. If you can't pay its cost, the whole card fizzles.",
                        "Kleptomancy: You can hold up to 10 Gold and 6 other resources.",
                        "Suspicion: Enemies can only move onto a Summoning Circle tile with at least as many units as there are Goats there.",
                        "Sparagmos: Once per Main phase, Purge 1 Goat from a Summoning Circle tile.",
                        "Appeasement: when a demon would become Unbound in your End phase, you may remove 2 Goats from Purgatory to keep it bound instead."
                    },
                    EnemyAuthorityScoring = new List<string>
                    {
                        "Removing a demon: 2 Authority.",
                        "Removing a Summoning Circle, Invocation Token, or Effigy Token: 1 Authority."
                    },
                    MaterialsManifest = new List<string>
                    {
                        "1 Purgatory Card",
                        "20 Goat Unit Pieces", "5 Demon Special Unit Pieces & Cards (Faust, Midian, Serpentine Sovereign, Lord of War, Horned Beast)",
                        "2 Invocation Tokens", "3 Effigy Tokens", "3 Summoning Circle Buildings", "14 Card Grimoire Deck"
                    },
                    Units = new List<UnitDef>
                    {
                        new UnitDef { Id = "goat", Name = "Goat", Faction = FactionId.GoatCabal, IsSpecialUnit = false, BaseAttack = 0, BaseDefense = 1, BaseMaxHP = 1, SupplyCount = 20, SummoningCondition = "Recruit at Summoning Circles", AbilitiesText = "Invocation: Purge 1 Goat on a Summoning Circle and discard 1 Wood, 1 Stone, 1 Gold to place an Invocation Token on that Summoning Circle. Canto Inferno: once per Main phase, remove an Invocation Token and pay a demon's cost to summon it there. Effigy: once per Excavation phase, return 1 Purged to supply to place an Effigy Token on a Summoning Circle. Suspicion (on any turn): enemies can only move onto a Summoning Circle tile with at least as many units as there are Goats there. Sparagmos: once per Main phase, Purge 1 Goat from a Summoning Circle tile." },
                        new UnitDef { Id = "faust", Name = "Faust", Faction = FactionId.GoatCabal, IsSpecialUnit = true, BaseAttack = 0, BaseDefense = 2, BaseMaxHP = 2, SupplyCount = 1, SummoningCondition = "Canto Inferno: 2 Purged to supply and 1 Wood.", AbilitiesText = "In the Pursuit of Knowledge: when summoned, read 2 Grimoire cards. Bargain: once per turn, return 1 Purged to your supply to read the top Grimoire card. Binding: lose 1 Gold in your End phase. Unbound: lose 1 Authority." },
                        new UnitDef { Id = "the_midian", Name = "Midian", Faction = FactionId.GoatCabal, IsSpecialUnit = true, BaseAttack = 0, BaseDefense = 2, BaseMaxHP = 2, SupplyCount = 1, SummoningCondition = "Canto Inferno: 2 Purged to supply and discard 1 relic card from your Hand.", AbilitiesText = "A Gift: when summoned, gain 1 Authority per Summoning Circle. All Turns to Gold: once per Main phase, gain 1 free Gold. Binding: in your End phase, purge 1 Goat on his tile. Unbound: roll a die (1-3: lose 1 Gold, 4-6: lose 1 Authority)." },
                        new UnitDef { Id = "serpentine_sovereign", Name = "Serpentine Sovereign", Faction = FactionId.GoatCabal, IsSpecialUnit = true, BaseAttack = 0, BaseDefense = 2, BaseMaxHP = 3, SupplyCount = 1, SummoningCondition = "Canto Inferno: 3 Purged to supply.", AbilitiesText = "Royal Decree: in your Main phase, use 1 Main Phase action to mark a tile up to 4 tiles away; at the start of your next Draw phase everything on it is removed (+1 Authority if that destroys another faction's unique tile). You can use it again once it resolves. Binding: lose 1 Gold in your End phase. Unbound: lose 1 Authority." },
                        new UnitDef { Id = "lord_of_war", Name = "Lord of War", Faction = FactionId.GoatCabal, IsSpecialUnit = true, BaseAttack = 6, BaseDefense = 0, BaseMaxHP = 3, SupplyCount = 1, SummoningCondition = "Canto Inferno: 3 Purged to supply.", AbilitiesText = "Fear: all enemy units on its tile lose 1 Defense. Onslaught: 3 free battles per Main phase. Greed: every battle it wins gives you 1 Authority or 1 Gold (your choice). Binding: lose 1 Gold in your End phase. Unbound: lose 1 Authority." },
                        new UnitDef { Id = "horned_beast", Name = "Horned Beast", Faction = FactionId.GoatCabal, IsSpecialUnit = true, BaseAttack = 6, BaseDefense = 6, BaseMaxHP = 3, SupplyCount = 1, SummoningCondition = "Canto Inferno: 5 Purged to supply.", AbilitiesText = "Subservience: when summoned, choose a restriction on every other player for their next two turns: (1) no unearthing, assembling or disassembling; (2) in their Draw phase they each give you 1 random resource, and you gain 1 Authority for each player who can't. Binding: lose 2 Gold in your End phase. Unbound: lose 1 Authority." }
                    },
                    SubDeckCards = BuildGoatGrimoire14()
                },

                // Faction 10: Carnivorous Queen (Part 15 Faction 10)
                new FactionDef
                {
                    Id = FactionId.CarnivorousQueen,
                    Name = "Carnivorous Queen",
                    Tier = FactionDifficultyTier.RecommendedForNewPlayers,
                    DifficultyRatingOutOf10 = 8,
                    ShortSummary = "A lone predator that stalks from the shadows, ensnares stragglers, and evolves through five stages as she feeds.",
                    HowToScoreAuthority = "Evolving (Survival of the Fittest): 4 Authority each time. The Scaphism and Carapace mutations. Removing enemy buildings, tokens and special units.",
                    LoreDescription = "With the Ananke gone, the forest became untamed. In the deep woods something feasts on the unsuspecting creatures of the Continent, and every meal makes it something worse.",
                    SetupInstructions = "Place the Carnivorous Queen, 1 Chrysalis and 1 Larvae unit on a forest tile at least 3 tiles away from every other player's units (and no one else sets up within 2 tiles of hers). Then place 1 Egg Token on one forest tile adjacent to her tile with no enemy units. Start at Stage 1 with 6 Voracity and 0 Feeding.",
                    PrimaryColor = Palette.FromHex("#4F6B2E"),
                    SecondaryColor = Palette.FromHex("#C9B23A"),
                    BannerColor = Palette.FromHex("#6E9A3A"),   // the faction color in menus and the Turn Guide (as in Theme.uss)
                    PrimaryBuilding = BuildingType.Chrysalis,
                    PrimaryBuildingCost = new ResourceCost(wood: 2, stone: 1),
                    BuildingRules = "Chrysalis (a 0/2/2 unit that works like a building): Once during your Excavation phase, discard 2 Wood and 1 Stone to place a Chrysalis on a forest tile at least 2 tiles away from every enemy unit. It can't move, be moved or attack, but it defends in battles and can be attacked. Recruit lays 1 Egg Token at each Chrysalis.",
                    SpeciesTraits = new List<string>
                    {
                        "Darwinism: In your Main phase, if the Queen is off the board, remove 1 Egg Token and 1 Larvae to place her on a Chrysalis tile at her current Stage, with half her maximum HP (rounded up).",
                        "Nesting: Once per turn in your Main phase, discard 1 relic card from your Hand to place an Egg Token on a Chrysalis tile. (Drafting the Thoracic Hinges mutation replaces Nesting.)",
                        "Swarm: Once per turn (twice with Thoracic Hinges), in your Draw phase, remove 1 Egg Token and place 1 Larvae where it was.",
                        "Lack of Humanity: You cannot use the Assemble action or unearth relics.",
                        "Stalker: when the Queen moves on her own (not with her Larvae), one Move action can cover 2 forest tiles (the tile in between must be forest too).",
                        "Voracity Meter (max 15): +5 every time the Queen evolves. It is spent on her abilities (Ensnare 1, Verdant Voracity 2, Membranous Wings 1); Law of Nature gives 2 back. She starts with 6. Every evolution also gives 4 Authority and makes the Queen 5% bigger.",
                        "Feeding (evolution meter, 0 to 9): +1 when the Queen removes or ensnares a basic unit, +2 when she removes a special unit. Evolve at 2 (Stage 2), 4 (Stage 3), 7 (Stage 4) and 9 (Stage 5, Pinnacle).",
                        "Ensnared: they never deal damage back in a battle, and the Queen can't put her side's damage on an Ensnared while any other unit of hers is in the battle."
                    },
                    EnemyAuthorityScoring = new List<string>
                    {
                        "Removing the Carnivorous Queen: 2 Authority. When another player attacks a tile with Ensnared and other Queen units, they choose: battle the Ensnared (to free them) or attack the other units and leave the Ensnared out of it.",
                        "Removing an Egg Token: 1 Authority.",
                        "Removing a Chrysalis: 1 Authority."
                    },
                    MaterialsManifest = new List<string>
                    {
                        "1 Voracity and Feeding Meter", "5 Carnivorous Queen Stage Cards", "Equipment Mutation Deck (6 cards)",
                        "1 Carnivorous Queen Special Unit Piece", "6 Larvae Unit Pieces", "8 Ensnared Unit Pieces", "8 Egg Tokens", "3 Chrysalis Unit Pieces"
                    },
                    Units = new List<UnitDef>
                    {
                        new UnitDef { Id = "larvae", Name = "Larvae", Faction = FactionId.CarnivorousQueen, IsSpecialUnit = false, BaseAttack = 0, BaseDefense = 0, BaseMaxHP = 1, SupplyCount = 6, SummoningCondition = "Swarming: once in your Draw phase, Swarm hatches 1 of your Egg Tokens into a Larvae where the Egg was. Also, each Ensnared turns into a Larvae at the start of your Draw phase.", AbilitiesText = "Summoned by Swarming (an Egg Token hatches into a Larvae in your Draw phase) or when an Ensnared hatches. Food for the Queen: Law of Nature, Darwinism and Verdant Voracity use your Larvae." },
                        new UnitDef { Id = "carnivorous_queen", Name = "Carnivorous Queen", Faction = FactionId.CarnivorousQueen, IsSpecialUnit = true, BaseAttack = 2, BaseDefense = 1, BaseMaxHP = 3, SupplyCount = 1, SummoningCondition = "Starts on the board. Darwinism brings her back.", AbilitiesText = "Stage 1 Lurker 2/1/3, Stage 2 Stalker 3/1/4, Stage 3 Cryptid Nightmare 4/2/5, Stage 4 Apex Predator 5/2/5, Stage 5 Pinnacle 6/4/5. Ensnare, Verdant Voracity, Law of Nature, Survival of the Fittest. On other players' turns: Membranous Wings (if drafted) lets her fly up to 2 tiles after a battle she survives. Scaphism gives 2 Voracity. Stalker: when she moves on her own, one Move action can cover 2 forest tiles. Darwinism: if she is off the board, in your Main phase remove 1 Egg Token and 1 Larvae to place her on a Chrysalis tile at her current Stage with half her HP." },
                        new UnitDef { Id = "ensnared", Name = "Ensnared", Faction = FactionId.CarnivorousQueen, IsSpecialUnit = false, BaseAttack = 0, BaseDefense = 0, BaseMaxHP = 1, SupplyCount = 8, SummoningCondition = "Ensnare: replaces a removed enemy unit", AbilitiesText = "Can't move, attack or use abilities. Can be attacked and moved by effects, but deals no damage back in battles, and the Queen can only put her side's damage on it once nothing else of hers is left in the battle. At the start of the Queen player's Draw phase it turns into a Larvae. If HP damage is dealt to it first, it turns back into the unit it was, for the player it belonged to." },
                        new UnitDef { Id = "chrysalis", Name = "Chrysalis", Faction = FactionId.CarnivorousQueen, IsSpecialUnit = false, BaseAttack = 0, BaseDefense = 2, BaseMaxHP = 2, SupplyCount = 3, SummoningCondition = "Built in your Excavation phase", AbilitiesText = "Acts like a building. Can't move, be moved or attack. Defends in battles and can be attacked, but deals no damage back." }
                    },
                    Equipment = new List<EquipmentDef>
                    {
                        new EquipmentDef { Id = "mut_fervor", Name = "Pupate", Faction = FactionId.CarnivorousQueen, TargetUnitId = "carnivorous_queen", MaxPerUnit = 1, SupplyCount = 1, Cost = new ResourceCost(), EffectText = "Once per Excavation phase, you may discard any 2 resources to place 1 Chrysalis on a legal tile." },
                        new EquipmentDef { Id = "mut_thoracic_hinges", Name = "Thoracic Hinges", Faction = FactionId.CarnivorousQueen, TargetUnitId = "carnivorous_queen", MaxPerUnit = 1, SupplyCount = 1, Cost = new ResourceCost(), EffectText = "Replaces Nesting. Once per turn, in your Draw or Excavation phase, discard any 1 resource to place 1 Egg Token on the Queen's tile. Swarm can hatch 2 Eggs each turn." },
                        new EquipmentDef { Id = "mut_membranous_wings", Name = "Membranous Wings", Faction = FactionId.CarnivorousQueen, TargetUnitId = "carnivorous_queen", MaxPerUnit = 1, SupplyCount = 1, Cost = new ResourceCost(), EffectText = "After the Queen attacks or Ensnares (never when she is attacked), you may spend 1 Voracity to move her up to 2 tiles. Each time she flies, gain 1 Authority." },
                        new EquipmentDef { Id = "mut_abdomen", Name = "Abdomen", Faction = FactionId.CarnivorousQueen, TargetUnitId = "carnivorous_queen", MaxPerUnit = 1, SupplyCount = 1, Cost = new ResourceCost(), EffectText = "Ensnare is no longer once per turn: the Queen can Ensnare as often as she has actions and Voracity, and the first Ensnare each turn uses no Main phase action (it still costs 1 Voracity and still gives 1 Feeding)." },
                        new EquipmentDef { Id = "mut_scaphism", Name = "Scaphism", Faction = FactionId.CarnivorousQueen, TargetUnitId = "carnivorous_queen", MaxPerUnit = 1, SupplyCount = 1, Cost = new ResourceCost(), EffectText = "Free action, once per turn: with the Queen on a tile with your Ensnared or Larvae, remove 1 of them from that tile. The Queen gains 2 Voracity and you gain 1 Authority." },
                        new EquipmentDef { Id = "mut_carapace", Name = "Carapace", Faction = FactionId.CarnivorousQueen, TargetUnitId = "carnivorous_queen", MaxPerUnit = 1, SupplyCount = 1, Cost = new ResourceCost(), BonusHP = 1, EffectText = "+1 maximum HP (heal 1 when drafted) and 2 Authority when you draft it." }
                    }
                },

                // Faction 11: Glacier Kingdom (Part 15 Faction 11)
                new FactionDef
                {
                    Id = FactionId.GlacierKingdom,
                    Name = "Glacier Kingdom",
                    Tier = FactionDifficultyTier.RecommendedForNewPlayers,
                    DifficultyRatingOutOf10 = 6,
                    ShortSummary = "Penguins who freeze the forest into an icy fortress, wall it off with icebergs, and send avalanches through anyone who comes close.",
                    HowToScoreAuthority = "Cold Shoulder: 1 Authority each time a Glacier Kingdom effect moves another faction's units or tokens off a tile (buildings never move). Removing enemy buildings, tokens and special units. No, Snow Day! (building a Snowman with Buildup): 1 Authority.",
                    LoreDescription = "From the far North the Penguins arrived by iceberg, and the cold follows them across the board. The Kingdom does not chase its enemies; it freezes the forest into a fortress and lets the avalanches do the rest.",
                    SetupInstructions = "Place 2 Glacier Tiles next to each other on tiles with no enemy units. Place 2 Penguin units on each, and 1 Igloo on one of them.",
                    PrimaryColor = Palette.FromHex("#24466B"),
                    SecondaryColor = Palette.FromHex("#EAF4FA"),
                    BannerColor = Palette.FromHex("#3D6E9E"),   // the faction color in menus and the Turn Guide (as in Theme.uss)
                    PrimaryBuilding = BuildingType.Igloo,
                    PrimaryBuildingCost = new ResourceCost(wood: 1, stone: 1),
                    BuildingRules = "Igloo: During your Excavation phase, discard 1 Wood and 1 Stone to place an Igloo on a Glacier Tile with a Penguin. Frozen Harbor: once during your Excavation phase, discard 1 Wood and 1 Stone to place it on an outer-ring tile (the sea) with your Penguin or your Glacier Tile, or on your Glacier Tile next to a stream. Recruit summons 1 Penguin at each Igloo and at the Frozen Harbor.",
                    SpeciesTraits = new List<string>
                    {
                        "Ice Age: Once in your Draw phase, place 1 Glacier Tile next to a Glacier Tile already on the board.",
                        "Cold Shoulder: Each time a Glacier Kingdom effect (a new Glacier Tile, an Avalanche, Slip and Slide) moves another faction's units or tokens off a tile, gain 1 Authority. Buildings are never moved.",
                        "Snowfall and Avalanche: You have 1 Snowfall Token of each level. Once in your Draw phase, choose Snowfall (place your Level 1 Snowfall Token on a Glacier Tile, or raise your Snowfall one level; a Level 2 token builds into a Snowman) or Avalanche (remove your Snowman and push every enemy unit and token within 2 tiles 1 tile; your Penguins are never pushed).",
                        "Avalanche: No, Snow Day!: when you build a Snowman, gain 1 Authority.",
                        "Glacier Tiles: placing one pushes enemy units and tokens on it to an adjacent tile. Enemies loot Glacier Tiles only for 1 Stone, and can't build or place faction tiles on them, and can't remove them.",
                        "Frozen Harbor: while it is on the board, take 1 extra Excavation action each turn, and the Emperor Penguin on its tile can go Deep Sea Fishing (once per Main phase, 1 Main phase action) for 1 Authority.",
                        "Huddle: each Penguin on a tile with 3 or more of your Penguins has +1 Defense, attacking or defending.",
                        "Thaw: in the Firestarting Squirrels' Draw phase, every Glacier Tile next to one of their Fire Tiles melts back into the tile it was before."
                    },
                    EnemyAuthorityScoring = new List<string>
                    {
                        "Removing an Iceberg Wall: 1 Authority.",
                        "Removing Emperor Penguin: 2 Authority.",
                        "Removing an Igloo or the Frozen Harbor: 1 Authority."
                    },
                    MaterialsManifest = new List<string>
                    {
                        "18 Penguin Unit Pieces", "1 Emperor Penguin Unit Piece", "14 Glacier Tiles", "2 Igloo Buildings",
                        "1 Frozen Harbor Building", "16 Iceberg Wall Pieces", "1 Snowfall Token of each Level (1, 2 and 3)"
                    },
                    Units = new List<UnitDef>
                    {
                        new UnitDef { Id = "penguin", Name = "Penguin", Faction = FactionId.GlacierKingdom, IsSpecialUnit = false, BaseAttack = 0, BaseDefense = 0, BaseMaxHP = 1, SupplyCount = 18, SummoningCondition = "Recruit at Igloos and the Frozen Harbor", AbilitiesText = "Slip and Slide (choose how many Penguins on a Glacier Tile slide together in a straight line for 1 Move action, shoving enemies 1 tile). Huddle (each Penguin on a tile with 3 or more of your Penguins has +1 Defense). Ice Fishing (only Penguins can loot Glacier Tiles: 1 Stone or 1 Gold, picked at random). Iceberg Wall (twice per Excavation phase, free: 1 Stone for a wall on a Glacier Tile edge). Cold Shoulder (on any turn): every time a Glacier Kingdom effect moves another faction's units or tokens off a tile, you gain 1 Authority." },
                        new UnitDef { Id = "emperor_penguin", Name = "Emperor Penguin", Faction = FactionId.GlacierKingdom, IsSpecialUnit = true, BaseAttack = 0, BaseDefense = 2, BaseMaxHP = 3, SupplyCount = 1, SummoningCondition = "Main phase, while he isn't on the board (he can be summoned again after he is removed): discard 2 Gold to place him on a Glacier Tile with an Igloo or the Frozen Harbor.", AbilitiesText = "Frozen World: Ice Age places 1 more Glacier Tile. Deep Sea Fishing: only the Emperor Penguin, standing on the Frozen Harbor's tile, can fish the open sea (once per Main phase, 1 action) for 1 Authority." }
                    }
                },
                // Faction 12: The Kaiser
                new FactionDef
                {
                    Id = FactionId.Kaiser,
                    Name = "Chicken Consul",
                    Tier = FactionDifficultyTier.RecommendedForNewPlayers,
                    DifficultyRatingOutOf10 = 5,
                    ShortSummary = "A rooster of the Republic, elected Consul, who turns the old ruins into legion forts. The harder a fortress's legions fight, the stronger the troops it trains.",
                    HowToScoreAuthority = "Build Fortresses on ruins (2 Authority each), upgrade them (2 Authority per tier) and make Veterans (1 Authority each). Removing enemy buildings, tokens and special units.",
                    LoreDescription = "The Consul, a rooster elected by the Senate of the Coop, claims the Ananke ruins for the Republic and turns each one into a legion fort. The harder a fortress's legions fight, the stronger the troops it trains.",
                    SetupInstructions = "Place the Consul, 3 Legionaries and 1 tier 1 Fortress on a ruin tile with no enemy units, more than 3 tiles from every other player's pieces (no one else may set up within 3 tiles of yours). If no ruin meets these rules, choose any free ruin. The setup Fortress does not score Authority.",
                    PrimaryColor = Palette.FromHex("#8E1B24"),
                    SecondaryColor = Palette.FromHex("#E2B44C"),
                    BannerColor = Palette.FromHex("#B0303A"),   // the faction color in menus and the Turn Guide (as in Theme.uss)
                    PrimaryBuilding = BuildingType.Fortress,
                    PrimaryBuildingCost = new ResourceCost(stone: 2),
                    BuildingRules = "Fortress: Craft (2 Stone) on a ruin tile that has no building, with any of your units on it and no enemy units (the Consul needn't be there), or on a ruin with no enemy units even if none of your units are there; it starts at tier 1 and you gain 2 Authority. You can craft a Fortress only once every 2 rounds (the Fortress placed in setup doesn't count). Only on ruins, one per ruin. Recruit (Dictator): each Fortress places 1 unit of your choice from its tier or any lower tier (tier 1: Legionary, Centurion; tier 2: also Archer, Cavalry; tier 3: also Bombard, Praetor). Upgrade a Fortress: once per Excavation phase (not your Craft action), pay 1 Stone to raise a Fortress that has earned it by 1 tier (3 at most) and gain 2 Authority. A Fortress on a ruin stops other players from looting it.",
                    SpeciesTraits = new List<string>
                    {
                        "Fortress tiers: a tier 1 Fortress earns its upgrade once your tier 1 units have dealt 1 HP or removed 1 enemy unit, and a tier 2 Fortress once your tier 2 units have dealt 2 HP or removed 2 enemy units, added up over one or many turns (in any battle they fight, attacking or defending; Archers' Volley counts for tier 2). It is either one: HP dealt or enemy units removed, whichever is more in a battle, so units removed without HP damage (like Frogs that pop with Fragile) count too. Each upgrade earned is used on one Fortress of that tier, and it stays until you use it.",
                        "Veterans: the first time one of your units has used its ability twice or fought 2 battles, it becomes a Veteran: +1 Attack, +1 Defense and +1 HP (once) and you gain 1 Authority.",
                        "Return the Consul: in your Excavation phase, if the Consul isn't on the board, discard 2 Gold to place him at one of your Fortresses.",
                        "Volley (Archers, free): once per turn for each Archer, an Archer with another of your units on a tile next to it deals 1 HP to an enemy unit on an adjacent tile (you choose the unit).",
                        "Siege (Bombard, free): once per turn per Bombard, with another of your units (not a Bombard) on its tile to crew it, aim its cone (3 tiles next to the Bombard that are also next to each other). On each tile of the cone, deal 1 HP to one enemy unit or knock down one enemy building, even a guarded one (1 Authority each building).",
                        "Wiped out: pay 1 Wood and 1 Stone to place a tier 1 Fortress, the Consul and 2 Legionaries on a ruin tile with no building and no enemy units. If no ruin qualifies, place the Consul and 2 Legionaries on a forest tile with no enemy units, with no Fortress."
                    },
                    EnemyAuthorityScoring = new List<string>
                    {
                        "Removing a Fortress: Authority equal to its tier (1 to 3). The ruin returns to normal and the Fortress goes back to the Consul's supply at tier 1.",
                        "Removing the Consul: 2 Authority.",
                    },
                    MaterialsManifest = new List<string>
                    {
                        "1 Consul Special Unit", "4 Fortress Buildings (tier 1 to 3)", "10 Legionary and 4 Centurion units (tier 1)",
                        "4 Archer and 4 Cavalry units (tier 2)", "1 Bombard and 1 Praetor unit (tier 3)"
                    },
                    Units = new List<UnitDef>
                    {
                        new UnitDef { Id = "legionary", Name = "Legionary", Faction = FactionId.Kaiser, IsSpecialUnit = false, BaseAttack = 1, BaseDefense = 1, BaseMaxHP = 1, SupplyCount = 10, SummoningCondition = "Recruit at any Fortress (tier 1)", AbilitiesText = "Shield Wall: +1 Defense while 3 or more Legionaries share its tile." },
                        new UnitDef { Id = "centurion", Name = "Centurion", Faction = FactionId.Kaiser, IsSpecialUnit = false, BaseAttack = 1, BaseDefense = 1, BaseMaxHP = 1, SupplyCount = 4, SummoningCondition = "Recruit at any Fortress (tier 1)", AbilitiesText = "Command: +1 Attack while on a tile with a Legionary. Each Centurion gets it." },
                        new UnitDef { Id = "archer", Name = "Archer", Faction = FactionId.Kaiser, IsSpecialUnit = false, BaseAttack = 0, BaseDefense = 0, BaseMaxHP = 1, SupplyCount = 4, SummoningCondition = "Recruit at a tier 2 or 3 Fortress", AbilitiesText = "Volley: free, once per turn for each Archer, an Archer with another of your units on a tile next to it deals 1 HP to an enemy unit on an adjacent tile (you choose the unit; units only). If every unit on your side of a battle is an Archer, your side deals no loser damage." },
                        new UnitDef { Id = "cavalry", Name = "Cavalry", Faction = FactionId.Kaiser, IsSpecialUnit = false, BaseAttack = 2, BaseDefense = 0, BaseMaxHP = 1, SupplyCount = 4, SummoningCondition = "Recruit at a tier 2 or 3 Fortress", AbilitiesText = "Charge: a Move action with only Cavalry goes 2 tiles. Ride Down: +2 Attack in a battle against a lone unit." },
                        new UnitDef { Id = "bombard", Name = "Bombard", Faction = FactionId.Kaiser, IsSpecialUnit = false, BaseAttack = 0, BaseDefense = 0, BaseMaxHP = 1, SupplyCount = 1, SummoningCondition = "Recruit at a tier 3 Fortress", AbilitiesText = "Siege: free, once per turn per Bombard, with another of your units (not a Bombard) on its tile, aim its cone of 3 tiles. On each tile, deal 1 HP to one enemy unit or knock down one enemy building, even a guarded one (1 Authority)." },
                        new UnitDef { Id = "consul", Name = "Praetor", Faction = FactionId.Kaiser, IsSpecialUnit = false, BaseAttack = 2, BaseDefense = 1, BaseMaxHP = 2, SupplyCount = 1, SummoningCondition = "Recruit at a tier 3 Fortress", AbilitiesText = "Martial Law: when your side wins a battle the Praetor is in, deal 1 extra HP to one enemy unit in that battle, ignoring the damage cap and the 1 HP per unit limit. He can't use it again during your next turn." },
                        new UnitDef { Id = "kaiser_rolls", Name = "Consul", Faction = FactionId.Kaiser, IsSpecialUnit = true, BaseAttack = 2, BaseDefense = 2, BaseMaxHP = 2, SupplyCount = 1, SummoningCondition = "Starts on the board. If removed, discard 2 Gold in your Excavation phase to return him at a Fortress.", AbilitiesText = "Eagle Standard: your other units on his tile get +1 Attack. He builds Fortresses on ruins." }
                    }
                },
                // Faction 13: the Cockatrice
                new FactionDef
                {
                    Id = FactionId.Cockatrice,
                    Name = "Cockatrice",
                    Tier = FactionDifficultyTier.RecommendedForNewPlayers,
                    DifficultyRatingOutOf10 = 3,
                    ShortSummary = "A lone bird that charges across the board after anything that glitters, eating the gemstones it finds.",
                    HowToScoreAuthority = "Every shiny the Cockatrice eats is worth 3 Authority. The Gizzard turns eaten gems into extra charges, board control and Gold. Removing enemy buildings, tokens and special units.",
                    LoreDescription = "A lone bird that charges across the board after anything that glitters. It doesn't know the shinies are Ananke gemstones, but it eats them all the same.",
                    SetupInstructions = "Before any faction sets up, the game places 1 Shiny Token on a random ruin tile and 1 on a random stream tile. Place the Cockatrice on a forest tile at least 3 tiles away from every Shiny Token and more than 3 tiles from every other player's pieces (no one else may set up within 3 tiles of it). After every player has set up, 1 random unit of each other player gets a shiny; nobody starts Targeted.",
                    PrimaryColor = Palette.FromHex("#1E7A57"),
                    SecondaryColor = Palette.FromHex("#E9C46A"),
                    BannerColor = Palette.FromHex("#2A9D6F"),   // the faction color in menus and the Turn Guide (as in Theme.uss)
                    PrimaryBuilding = BuildingType.CockatriceEgg,
                    PrimaryBuildingCost = new ResourceCost(wood: 1, stone: 1),
                    BuildingRules = "Egg (your only building): Lay an Egg (Craft) only while the Cockatrice is not on the board: 1 Wood and 1 Stone on a forest tile with no enemy units, at least 3 tiles away from every shiny. Hatch (Recruit action): remove your Egg and place the Cockatrice on its tile at 0/0/3. Growing back: in your Draw phase, a hatched Cockatrice below 3/3/3 gains +1 Attack and +1 Defense.",
                    SpeciesTraits = new List<string>
                    {
                        "Oh Shiny! (Move action, once per turn): if the Cockatrice is within 3 tiles of a shiny, it moves up to 2 tiles and must end closer to the nearest shiny (up to 3 tiles if it ends closer to a Targeted unit). You choose the route it charges along. Every enemy unit without a shiny on each tile of that route, and on the tile it ends on, is pushed to a random adjacent tile. Pushed units follow stacking and terrain rules, and a unit with no legal tile stays put. Shiny holders are never pushed.",
                        "Targeted: a unit that is handed a shiny (a new shiny, a pass or a pick-up) is Targeted until the end of the Cockatrice's turn. Charging closer to a Targeted unit gives Oh Shiny! 1 more tile.",
                        "Impulsive (free): after any Move action ends, check the Cockatrice's tile. A Shiny Token with no enemy units: it eats the shiny. A Shiny Token with enemy units: it starts a free battle against one faction there and eats the shiny if it wins. A unit holding a shiny: it starts a free battle against that unit's faction, and if it wins, it snatches and eats the shiny.",
                        "Eating: each shiny eaten is worth 3 Authority. Its gem is logged in the Gizzard and goes back into the Gem Bag. A new gem is drawn and given to a random unit on the board (never the Cockatrice, never the faction that held the shiny just eaten); if no unit qualifies, it becomes a Shiny Token on a random stream tile.",
                        "The Gizzard records up to 4 eaten gems (a fifth makes you drop one), and each gem in it feeds the Cockatrice: Ruby +1 Attack, Lapis Lazuli +1 Defense, Emerald +1 HP, Topaz +1 tile on its normal moves. Any battle the Cockatrice wins against a shiny holder snatches and eats that shiny. Once per Main phase, free, spend a set (the spent gems lose their bonuses): 2 different gems, Gem Fever (one extra Oh Shiny! this turn); 3 different gems, Confounding Glare (every enemy unit within 2 tiles of the Cockatrice, except shiny holders, is pushed to a random adjacent tile); 2 of the same gem, Bird Brain (the Cockatrice rampages up to 3 tiles on a route you choose, pecks 1 enemy unit for 1 HP once, pushes every enemy unit without a shiny off each tile it enters to an adjacent tile you choose, and eats the shiny of a holder it removes). Digest (free): consume any 1 gem in the Gizzard, losing its bonus, to heal the Cockatrice 1 HP.",
                        "Gems (12 in the Gem Bag, 3 of each): a unit holding a shiny gets its bonus. Ruby +1 Attack. Emerald +1 HP (losing it never drops the holder below 1 HP). Lapis Lazuli +1 Defense. Topaz: moves 2 tiles with one Move action when it moves alone. Every gem is face up, so everyone (the Cockatrice most of all) can see which gem each shiny is.",
                        "Dropped shinies: if a shiny holder is removed by anything other than the Cockatrice, the shiny passes to a random other unit on that tile (any faction, never the Cockatrice). If no other units are there, it drops as a Shiny Token. A holder that removes itself (Wither, Crucifixion, a sacrifice) passes its shiny to a random unit of another faction.",
                        "Picking up: another faction's unit that ends a move on a Shiny Token, with no Cockatrice on that tile, picks it up. That player gains 1 Authority.",
                        "Passing the shiny: once per turn, free, in their Main phase, a player may pass their holder's shiny to another player's unit on the same or an adjacent tile (never the Cockatrice, never back to the player who passed it to them). Passing scores nothing; the unit that takes it becomes the Cockatrice's target.",
                        "If the Cockatrice is removed: it doesn't use the shared wiped-out rule. Lay an Egg instead. Relic cards that place basic units do nothing for you."
                    },
                    EnemyAuthorityScoring = new List<string>
                    {
                        "Removing the Cockatrice: 2 Authority.",
                        "Removing an Egg: 1 Authority.",
                        "Picking up a dropped Shiny Token: 1 Authority."
                    },
                    MaterialsManifest = new List<string>
                    {
                        "1 Cockatrice Special Unit", "1 Egg Building", "6 Shiny Tokens", "1 Gem Bag with 12 gems (3 Ruby, 3 Emerald, 3 Lapis Lazuli, 3 Topaz)", "9 Shiny Holder markers"
                    },
                    Units = new List<UnitDef>
                    {
                        new UnitDef { Id = "cockatrice", Name = "Cockatrice", Faction = FactionId.Cockatrice, IsSpecialUnit = true, BaseAttack = 3, BaseDefense = 3, BaseMaxHP = 3, SupplyCount = 1, SummoningCondition = "Starts on the board. Hatches from an Egg at 0/0/3 and grows back +1 Attack and +1 Defense each Draw phase.", AbilitiesText = "Oh Shiny! (Move action, once per turn): charge up to 2 tiles toward the nearest shiny within 3 tiles, pushing enemy units out of the way. Impulsive: after any move, eat a lone Shiny Token or start a free battle for one. The Gizzard: spend sets of eaten gems. Digest (free): consume any 1 gem to heal 1 HP." }
                    }
                },
                // Faction 14: the Toadstool Apothecaries
                new FactionDef
                {
                    Id = FactionId.ToadstoolApothecaries,
                    Name = "Toadstool Apothecaries",
                    Tier = FactionDifficultyTier.RecommendedForNewPlayers,
                    DifficultyRatingOutOf10 = 6,
                    ShortSummary = "Poison dart frogs in mushroom hats. They grow strange gardens, brew potions, and leave the forest sick wherever they're attacked.",
                    HowToScoreAuthority = "Every enemy unit removed by poison is worth 2 Authority. Every Rotten card an enemy draws is worth 1, and so is every Rotten Relic that turns up in the Excavation Area. Removing enemy buildings, tokens and special units.",
                    LoreDescription = "Poison dart frogs in mushroom hats. They grow strange gardens, brew potions, and leave the forest sick wherever they're attacked. Poison builds up slowly, then pays out big.",
                    SetupInstructions = "Place 1 Garden, 3 Frogs and the Toad Herbalist on a forest tile more than 3 tiles from every other player's pieces. No one else may set up within 3 tiles of yours.",
                    PrimaryColor = Palette.FromHex("#A8501A"),
                    SecondaryColor = Palette.FromHex("#3BB0C9"),
                    BannerColor = Palette.FromHex("#E0702A"),   // the faction color in menus and the Turn Guide (as in Theme.uss)
                    PrimaryBuilding = BuildingType.Garden,
                    PrimaryBuildingCost = new ResourceCost(wood: 1, stone: 1),
                    BuildingRules = "Garden (3): Craft for 1 Wood and 1 Stone on a forest tile with one of your Frogs and no enemy units. Recruit places 2 Frogs at every Garden. Plant Seeds on Gardens; in your Draw phase they sprout into Mushrooms.",
                    SpeciesTraits = new List<string>
                    {
                        "Sprouting (Draw phase): every Seed Token on your Gardens becomes a Mushroom Token.",
                        "Brew (free, once per Excavation phase): spend mushrooms from your Foraging Bag to make 1 potion. Toxic Ooze (2): 2 poison counters on an enemy unit up to 2 tiles from the Toad Herbalist. Tonic (1): heal 1 HP on the Toad Herbalist. White Rot (1): shuffle 2 Rotten Relics into the relic deck. You have 4 of each; potions count toward your 6-card limit.",
                        "Plant Seeds (free, once per Garden each turn): one click places a Seed Token on every Garden tile with one of your Frogs (at most 2 tokens per tile, 8 Seed and Mushroom Tokens in all).",
                        "Harvest (free, once per Garden each turn): one click moves every Mushroom Token on your Gardens into your Foraging Bag. For each Garden harvested, shuffle 1 Rotten Relic into the relic deck and 1 Rotten Resource into the resource deck.",
                        "Summon the Herbalist: if the Toad Herbalist isn't on the board, pay 1 Wood and 1 Gold to place them at a Garden. Croak (free, once per turn): up to 2 Frogs on the Herbalist's tile bounce onto adjacent tiles (one tile each, or both onto the same tile); a Frog that lands on a tile with enemy units explodes and puts 1 poison counter on a random enemy unit there. Brew in the Main phase (free, once per turn): while the Herbalist is on the board, you may Brew once in your Main phase too. Planting, Harvesting, Brewing and Croaking never use a Main phase action.",
                        "Fragile: when another player declares a battle on a tile with your Frogs, 3 Frogs there (never the Herbalist) burst at once and the battle ends before it starts. Each Frog that bursts puts 1 poison counter on a random attacking unit on that tile. Frogs removed this way give nobody Authority. It counts as a battle you lost and the attacker won (Momentum, Pillage, the Crusade's +1 Faith, and the popped Frogs count toward the Chicken Consul's Fortress upgrades).",
                        "Death Throes: a Frog that dies defending (or in a battle the Toads didn't start) puts 1 poison counter on a random unit of the player it was fighting (one in that battle if any are left there). Frogs that die while the Toads attack poison nobody.",
                        "Poison: at the start of a player's Draw phase, each of their units with 3 or more poison counters takes 1 HP and loses 3 counters. If that removes the unit, you gain 2 Authority. Your Frogs and the Herbalist are immune to poison.",
                        "Rotten cards (12 Rotten Relics, 8 Rotten Resources): when another player draws one, 1 of their units at random gains 1 poison counter and you gain 1 Authority. Rotten cards can't be unearthed, assembled, disassembled or spent, and count toward the limits. A discarded Rotten card goes back to your supply. A Rotten Resource you draw yourself is discarded and you draw again; a Rotten Relic you draw yourself has no effect and stays in your hand.",
                        "Compost (free, any time in your Main phase): discard a Rotten Relic from your hand to put 1 mushroom in your Foraging Bag.",
                        "Rotten Relics in the Excavation Area: each one that turns up there gives you 1 Authority. Nobody can unearth it; it rots away at the end of the round (back to your supply) and the slot refills.",
                        "Toxic Hide: each time the Toad Herbalist takes HP damage in a battle, 1 poison counter goes on a random unit of the faction that dealt it."
                    },
                    EnemyAuthorityScoring = new List<string>
                    {
                        "Removing a Garden: 1 Authority.",
                        "Removing a Seed or Mushroom Token: 1 Authority.",
                        "Removing the Toad Herbalist: 2 Authority.",
                        "Frogs give no Authority when removed."
                    },
                    MaterialsManifest = new List<string>
                    {
                        "1 Toad Herbalist Special Unit", "15 Frog Units (in mushroom hats)", "3 Garden Buildings", "8 Seed / Mushroom Tokens",
                        "12 Rotten Relic Cards and 8 Rotten Resource Cards", "20 Poison Counters", "4 Potion Cards of each type (Toxic Ooze, Tonic, White Rot)"
                    },
                    Units = new List<UnitDef>
                    {
                        new UnitDef { Id = "frog", Name = "Frog", Faction = FactionId.ToadstoolApothecaries, IsSpecialUnit = false, BaseAttack = 0, BaseDefense = 0, BaseMaxHP = 1, SupplyCount = 15, SummoningCondition = "Recruit: 2 Frogs at every Garden", AbilitiesText = "Fragile: a battle declared on its tile pops 3 Frogs at once and ends; each leaves 1 poison counter on an attacking unit, and it counts as a won battle for the attacker. Death Throes: dying while defending puts 1 poison counter on a random unit of the player it fought (dying while the Toads attack poisons nobody). Immune to poison." },
                        new UnitDef { Id = "toad_alchemist", Name = "Toad Herbalist", Faction = FactionId.ToadstoolApothecaries, IsSpecialUnit = true, BaseAttack = 0, BaseDefense = 0, BaseMaxHP = 2, SupplyCount = 1, SummoningCondition = "Starts on the board. If removed: 3 mushrooms from your Foraging Bag and 1 Gold, at a Garden.", AbilitiesText = "Croak (free): up to 2 Frogs bounce onto adjacent tiles, exploding among enemies. Brew: brew in your Main phase too. Toxic Ooze and Tonic work around the Herbalist. Toxic Hide: HP damage the Herbalist takes poisons the faction that dealt it. Immune to poison." }
                    }
                },
                // Faction 15: the Shrewd Negotiators
                new FactionDef
                {
                    Id = FactionId.ShrewdNegotiators,
                    Name = "Shrewd Negotiators",
                    Tier = FactionDifficultyTier.RecommendedForNewPlayers,
                    DifficultyRatingOutOf10 = 7,
                    ShortSummary = "A mole and a shrew who run the forest's black market. Everyone hates them, and everyone buys from them.",
                    HowToScoreAuthority = "Every deal another player makes with you is worth 1 Authority: hiring mercenaries, buying a stolen unit from your stall or buying from the Shrew's Ledger. A special unit sold from the stall is worth 2, and 1 more when it dies. A Bounty unit that dies is worth 1 (and whoever removed it gets 1 Gold). Every hired Snatchling that comes back alive is worth 1 more (Debt Collected), and every Knockoff Blade that breaks 1. Removing enemy buildings, tokens and special units.",
                    LoreDescription = "A mole and a shrew who run the forest's black market. The Mole tunnels in, snatches critters and hires them out as Snatchlings. The Shrew puts prices on heads and peddles junk.",
                    SetupInstructions = "Place the Mole and Shrew, 1 Black Market and 2 Thug Snatchlings on a forest tile at least 3 tiles from every other player's pieces (no one else may set up within 2 tiles of yours).",
                    PrimaryColor = Palette.FromHex("#1B1B1F"),   // black (with brass trim): the Black Market's colors
                    SecondaryColor = Palette.FromHex("#D9B26A"),
                    BannerColor = Palette.FromHex("#26262B"),   // the faction color in menus and the Turn Guide (as in Theme.uss)
                    PrimaryBuilding = BuildingType.BlackMarket,
                    PrimaryBuildingCost = new ResourceCost(wood: 1, stone: 1),
                    BuildingRules = "Black Market (3): Craft for 1 Wood and 1 Stone on a forest tile with one of your units and no enemy units. Recruit places 1 Thug, or a copy of a unit in the Mole's stall, at one Black Market, as often as you have Main phase actions (a special unit from the stall costs 1 Gold each time; you never recruit Thieves or Snitches: they only come out to be hired).",
                    SpeciesTraits = new List<string>
                    {
                        "Abduction (the Mole, Main action, once per turn): place a Tunnel Token on the Mole's tile and on a non-stream tile up to 3 tiles away (skip any tile that already has one), and steal 1 enemy basic unit on that tile, never a Chrysalis (it goes back to its owner's supply). It joins your stall, which holds 3 units; when the stall is full you choose which one it replaces, or keep the stall as it is. You can't abduct from the same faction again on your next turn.",
                        "The stall: once per turn in their Main phase, every other player may buy a copy of a unit in your stall (it stays in the stall): 1 resource for a basic unit (1 Authority to you) or 1 Gold for a special one (2 Authority to you). It comes out at one of the buyer's buildings with the unit's stats plus 1 Attack and 1 Defense and is Contracted. It keeps its abilities but can only use one when its new owner meets every requirement (a stolen Archer can Volley with a friendly unit next to it; a stolen Emperor Penguin can't fish without its own Frozen Harbor). Copies of basic units count in their original owner's supply.",
                        "Contracted: a unit bought from you wears a brown hat (the color of the Black Market's base). If it deals damage to your units in a battle, after the battle it runs to the nearest Mole or Shrew and works for you from then on (a Bounty unit's controller may pay 1 Gold or 2 resources to keep it).",
                        "Bounty (the Shrew, free, once per Main phase): put a Bounty on 1 enemy special unit (not a hired mercenary). When it dies, by anyone's hand, you gain 1 Authority and the player who removed it gains 1 Gold, and it joins your stall (see the stall). You gain 2 Authority for each copy sold, and 1 more when that copy dies.",
                        "Tunnel Network (Move action, needs the Mole on the board): your units on a tile with one of your Tunnel Tokens move to any other tile with one.",
                        "Back in Business (once per Excavation phase): discard 1 relic card to place the missing Mole or Shrew on the other's tile, where they rejoin as the duo at 0/0/2. If neither is on the board, place one of them at a Black Market.",
                        "One deal per turn: once in each other player's Main phase, while you have a Black Market on the board, that player may make one deal with you: hire mercenaries (needs the Mole) or buy one Ledger item (needs the Shrew). Payments go to you, and you gain 1 Authority per deal. With the Mole gone there is no Abduction, no Tunnels and no hiring; with the Shrew gone there is no Ledger. Buying from the stall is separate (also once per turn).",
                        "Mercenaries (hiring): 1 resource for 1 Thug, Thief or Snitch, or 2 resources for any 2 of them. They are always for hire while any are left: ones waiting at your Black Markets go first, then fresh ones from your supply. Tunnel Tokens go on the Mole's tile and on the buyer's tile; the mercenaries come out there and act as the buyer's units. Mercenaries First Fight Last: the buyer's own units take damage before hired Snatchlings. Fine Print: after 2 of the buyer's turns they return to the Mole's tile (or a Black Market). Debt Collected: 1 Authority for each that returns alive.",
                        "The Shrew's Ledger: Weak Point (2 resources): mark an enemy unit, which takes 1 extra HP in its next battle. Stimulant (1 resource): 1 of your units gets +1 movement this turn, then can't move or attack on your next turn. Extended Contract (1 resource): all your hired mercenaries stay 2 more of your turns. Knockoff Blade (1 resource): equip one of your units; whenever it attacks, after the attacker's roll it rolls a 4-sided die (0 to 3) and adds it to its Attack. A 0 destroys the blade and the Negotiators gain 1 Authority.",
                        "Exploit: your own Snatchlings (not hired ones) deal 1 extra HP to a unit marked with a Weak Point.",
                        "The Split: when the Mole and Shrew take HP damage, you choose one of them to remove (the remover gains 1 Authority). If the Mole gets away, he dives into a Tunnel Token on that tile (one goes down if there is none) and comes up at any of your Tunnel Tokens. If the Shrew gets away, she runs to the nearest Black Market, or to an adjacent tile of your choice if you have none."
                    },
                    EnemyAuthorityScoring = new List<string>
                    {
                        "Splitting the Mole and Shrew: 1 Authority.",
                        "Removing a lone Mole or Shrew: 1 Authority.",
                        "Removing a Black Market or a Tunnel Token: 1 Authority."
                    },
                    MaterialsManifest = new List<string>
                    {
                        "1 Mole and Shrew Duo, 1 Mole and 1 Shrew", "3 Black Market Buildings", "6 Thug Snatchlings (basic), 4 Thief and 4 Snitch Snatchlings (special)",
                        "8 Tunnel Tokens", "4 Weak Point markers", "6 Contract markers", "Brown hats for Contracted units", "Bounty markers"
                    },
                    Units = new List<UnitDef>
                    {
                        new UnitDef { Id = "thug", Name = "Thug", Faction = FactionId.ShrewdNegotiators, IsSpecialUnit = false, BaseAttack = 1, BaseDefense = 0, BaseMaxHP = 1, SupplyCount = 6, SummoningCondition = "A Snatchling: Recruit or the Split; hired as a mercenary", AbilitiesText = "Pure muscle." },
                        new UnitDef { Id = "bandit", Name = "Thief", Faction = FactionId.ShrewdNegotiators, IsSpecialUnit = true, BaseAttack = 0, BaseDefense = 0, BaseMaxHP = 1, SupplyCount = 4, SummoningCondition = "A special Snatchling: only hired out as a mercenary (never recruited)", AbilitiesText = "Swipe: free, once per Main phase, the player who controls a Thief takes 1 relic card of their choice from a player whose hand they looked at with a Snitch this turn. They can't swipe from that player again for the next two rounds." },
                        new UnitDef { Id = "sapper", Name = "Snitch", Faction = FactionId.ShrewdNegotiators, IsSpecialUnit = true, BaseAttack = 0, BaseDefense = 0, BaseMaxHP = 1, SupplyCount = 4, SummoningCondition = "A special Snatchling: only hired out as a mercenary (never recruited)", AbilitiesText = "Snoop: the player who controls a Snitch may, once per turn in their Main phase, look at another player's hand of their choice." },
                        new UnitDef { Id = "mole_and_shrew", Name = "Mole and Shrew", Faction = FactionId.ShrewdNegotiators, IsSpecialUnit = true, BaseAttack = 0, BaseDefense = 0, BaseMaxHP = 2, SupplyCount = 1, SummoningCondition = "Starts on the board; Back in Business reunites them.", AbilitiesText = "The duo: Abduction, the stall and hiring (the Mole), Bounty and the Ledger (the Shrew). Splits when it takes HP damage (The Split)." },
                        new UnitDef { Id = "mole", Name = "Mole", Faction = FactionId.ShrewdNegotiators, IsSpecialUnit = true, BaseAttack = 0, BaseDefense = 0, BaseMaxHP = 1, SupplyCount = 1, SummoningCondition = "After the Split, or Back in Business.", AbilitiesText = "Abduction, the stall and hiring." },
                        new UnitDef { Id = "shrew", Name = "Shrew", Faction = FactionId.ShrewdNegotiators, IsSpecialUnit = true, BaseAttack = 0, BaseDefense = 0, BaseMaxHP = 1, SupplyCount = 1, SummoningCondition = "After the Split, or Back in Business.", AbilitiesText = "Bounty and the Shrew's Ledger." }
                    }
                }
            };
        }
    }
}
