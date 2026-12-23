using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrittersOfCalamity.Model
{
    /// <summary>
    /// Core Rulebook: Eight Faction Edition
    /// 1. Curly Tail's Warband
    /// 2. Horde of Millions
    /// 3. Platypus Papacy
    /// 4. Trouble Making Tanukis
    /// 5. Necro-mouser
    /// 6. Firestarting Squirrels
    /// 7. Capybara Caravan
    /// 8. Briared Flower
    /// </summary>
    public enum FactionId
    {
        // (new factions are appended; the numbers are kept for saved games)
        CurlyTail = 0,
        HordeOfTheMillions = 1,
        PlatypusPapacy = 2,
        TroubleMakingTanukis = 3,
        Necromouser = 4,
        FirestartingSquirrels = 5,
        CapybaraCaravan = 6,
        BriaredFlower = 7,
        GoatCabal = 8,
        CarnivorousQueen = 9,
        GlacierKingdom = 10,
        Kaiser = 11,
        Cockatrice = 12,
        ToadstoolApothecaries = 13,
        ShrewdNegotiators = 14
    }

    public enum FactionDifficultyTier
    {
        RecommendedForNewPlayers
    }

    public enum ResourceType
    {
        Wood,
        Stone,
        Gold,
        Charcoal, // Firestarting Squirrels faction resource (6 cards)
        Rotten    // Toadstool Apothecaries: can't be spent; poisons whoever draws it
    }

    /// <summary>
    /// Rulebook Part 1 & Part 2:
    /// "The board has about 108 tiles: roughly 90 forest tiles, 14 stream tiles, and 4 ruin tiles."
    /// "Tile types are forest (green), ruin (gray), stream (light blue), and unique faction tiles (Fallen Leaves)."
    /// </summary>
    public enum TileTerrainType
    {
        Forest, // Green (90 tiles)
        Ruin,   // Gray (4 tiles)
        Stream, // Light Blue (14 tiles)
        Miasma  // a Necromouser Miasma Tile replaces whatever terrain it covers
    }

    public enum FactionOverlayTileType
    {
        None = 0,
        Miasma_Hidden,       // Necro-mouser facedown setup
        Miasma_Revealed,     // Necro-mouser faceup
        Fire,                // Firestarting Squirrels (6 tiles)
        FallenLeaf_Unflipped,// Trouble Making Tanukis facedown (15 stack: 9 Prank, 6 Trap, plus the free one under the starting Shrine)
        FallenLeaf_Trap,     // Flipped Trap Leaf
        FallenLeaf_Prank,    // Flipped Prank Leaf
        CapybaraStream,      // Capybara Caravan Stream Tile overlay (8 tiles)
        Glacier,             // Glacier Kingdom (20 tiles)
        SupplyLine           // Curly Tail's Warband Supply Line Tile (8 tiles, forest only)
    }

    public enum TurnPhase
    {
        PreGame_DraftRoll,
        PreGame_FactionPick,
        PreGame_TurnOrderRoll,
        PreGame_CapybaraSpecialSetup,
        PreGame_ReverseFactionSetup,
        PreGame_TanukiCoinSetup,
        DrawPhase,
        ExcavationPhase,
        MainPhase,
        EndPhase,
        GameOver
    }

    public enum BuildingType
    {
        None = 0,
        WarParty,        // Curly Tail's Warband (5 pieces)
        Burrow,          // Horde of Millions (3 pieces)
        TheCitadel,      // Platypus Papacy (1 piece, can be placed on forest or stream)
        Shrine,          // Trouble Making Tanukis (3 pieces)
        Bunker,          // Firestarting Squirrels (3 pieces)
        Wallow,          // Capybara Caravan (5 pieces)
        PricklyThicket,  // Briared Flower (4 pieces)
        SummoningCircle, // Goat Cabal (3 pieces)
        Chrysalis,       // Carnivorous Queen (3 pieces; also a 0/2/2 unit on the same tile)
        Igloo,           // Glacier Kingdom (4 pieces)
        FrozenHarbor,    // Glacier Kingdom (1 piece)
        Fortress,        // The Kaiser (4 pieces, tier 1 to 3, ruins only)
        CockatriceEgg,   // The Cockatrice (1 piece: it lays an Egg to come back)
        Garden,          // Toadstool Apothecaries (3 pieces)
        BlackMarket      // Shrewd Negotiators (3 pieces)
    }

    /// <summary>The names players see for buildings.</summary>
    public static class BuildingNames
    {
        public static string Of(BuildingType b)
        {
            switch (b)
            {
                case BuildingType.WarParty: return "War Party";
                case BuildingType.TheCitadel: return "Citadel";
                case BuildingType.PricklyThicket: return "Prickly Thicket";
                case BuildingType.SummoningCircle: return "Summoning Circle";
                case BuildingType.FrozenHarbor: return "Frozen Harbor";
                case BuildingType.CockatriceEgg: return "Egg";
                case BuildingType.BlackMarket: return "Black Market";
                default: return b.ToString();
            }
        }
    }

    public enum TokenType
    {
        None = 0,
        Gluttony,        // Horde of Millions (3 pieces)
        Catapult,        // Horde of Millions (2 pieces, any player can craft, 2 uses each)
        HolyRelic,       // Platypus Papacy (2 pieces, can be placed on stream with Citadel)
        SupplyLine,      // Curly Tail's Warband (8 pieces)
        Coin,            // Trouble Making Tanukis (20 pieces, 12 placed in setup after all players)
        Oil,          // Firestarting Squirrels (3 pieces)
        InitiationRite,  // Goat Cabal (2 pieces)
        Effigy,          // Goat Cabal (3 pieces)
        Egg,             // Carnivorous Queen (8 pieces)
        Snowfall1,       // Glacier Kingdom Snowfall Token, Level 1 (3 pieces)
        Snowfall2,       // Level 2 (3 pieces)
        Snowfall3,       // Level 3, the Snowman (3 pieces)
        ThornSeed,       // Briared Flower Thorn Seed Token (6 pieces)
        Seed,            // Toadstool Apothecaries: a planted Seed (8 Seed and Mushroom Tokens together)
        Mushroom,        // Toadstool Apothecaries: a sprouted Seed
        Tunnel           // Shrewd Negotiators (8 pieces)
    }

    /// <summary>The names players see for tokens (the enum names are kept for saved games and replays).</summary>
    public static class TokenNames
    {
        public static string Of(TokenType t)
        {
            switch (t)
            {
                case TokenType.HolyRelic: return "Holy Relic";
                case TokenType.SupplyLine: return "Supply Line";
                case TokenType.InitiationRite: return "Invocation";
                case TokenType.Snowfall1: return "Snowfall Level 1";
                case TokenType.Snowfall2: return "Snowfall Level 2";
                case TokenType.Snowfall3: return "Snowman";
                case TokenType.ThornSeed: return "Thorn Seed";
                case TokenType.Seed: return "Seed Token";
                case TokenType.Mushroom: return "Mushroom Token";
                case TokenType.Tunnel: return "Tunnel";
                default: return t.ToString();
            }
        }
    }

    [Serializable]
    public struct HexCoord : IEquatable<HexCoord>
    {
        public int q;
        public int r;

        public HexCoord(int q, int r)
        {
            this.q = q;
            this.r = r;
        }

        public int s => -q - r;

        public static int Distance(HexCoord a, HexCoord b)
        {
            return (Mathf.Abs(a.q - b.q) + Mathf.Abs(a.q + a.r - b.q - b.r) + Mathf.Abs(a.r - b.r)) / 2;
        }

        public static readonly HexCoord[] Directions = new HexCoord[]
        {
            new HexCoord(1, 0), new HexCoord(1, -1), new HexCoord(0, -1),
            new HexCoord(-1, 0), new HexCoord(-1, 1), new HexCoord(0, 1)
        };

        public HexCoord Neighbor(int dirIndex)
        {
            var d = Directions[((dirIndex % 6) + 6) % 6];
            return new HexCoord(q + d.q, r + d.r);
        }

        public List<HexCoord> GetNeighbors()
        {
            var list = new List<HexCoord>(6);
            for (int i = 0; i < 6; i++)
                list.Add(Neighbor(i));
            return list;
        }

        public Vector3 ToWorldPosition(float hexSize = 1.15f)
        {
            float x = hexSize * (Mathf.Sqrt(3f) * q + Mathf.Sqrt(3f) / 2f * r);
            float z = hexSize * (1.5f * r);
            return new Vector3(x, 0f, z);
        }

        public bool Equals(HexCoord other) => q == other.q && r == other.r;
        public override bool Equals(object obj) => obj is HexCoord other && Equals(other);
        public override int GetHashCode() => (q * 397) ^ r;
        public override string ToString() => $"({q}, {r})";
    }

    [Serializable]
    public class ResourceCost
    {
        public int Wood;
        public int Stone;
        public int Gold;
        public int Charcoal;
        public int AnyResource;
        /// <summary>The "any" part must be paid with Wood or Stone (Forest Clearing).</summary>
        public bool WoodOrStone;

        public ResourceCost(int wood = 0, int stone = 0, int gold = 0, int any = 0, int charcoal = 0)
        {
            Wood = wood;
            Stone = stone;
            Gold = gold;
            AnyResource = any;
            Charcoal = charcoal;
        }

        public override string ToString()
        {
            var parts = new List<string>();
            if (Wood > 0) parts.Add($"{Wood} Wood");
            if (Stone > 0) parts.Add($"{Stone} Stone");
            if (Gold > 0) parts.Add($"{Gold} Gold");
            if (Charcoal > 0) parts.Add($"{Charcoal} Charcoal");
            if (AnyResource > 0) parts.Add(WoodOrStone ? $"{AnyResource} Wood or Stone" : $"{AnyResource} Any");
            return parts.Count > 0 ? string.Join(", ", parts) : "Free";
        }
    }

    [Serializable]
    public class RelicCardDef
    {
        public string Id;
        public string Name;
        public int CopiesInDeck;
        public ResourceCost Cost;
        public ResourceCost DisassembleGain;
        public bool DisassembleChoiceWoodOrStone;
        public bool KeepOnTableWhenCrafted;
        public bool HasCraftedEffect;
        public string EffectText;
    }

    [Serializable]
    public class UnitDef
    {
        public string Id;
        public string Name;
        public FactionId Faction;
        public bool IsSpecialUnit;
        public int BaseAttack;
        public int BaseDefense;
        public int BaseMaxHP;
        public int SupplyCount;
        public string SummoningCondition;
        public string AbilitiesText;
        /// <summary>Set on a Contracted unit's card (a stolen or Bounty unit): the unit it was made from. It keeps that unit's
        /// id, model and supply slot, so its abilities still find it (it uses them only when it meets their requirements).</summary>
        public string BaseId;
        public string ModelId => string.IsNullOrEmpty(BaseId) ? Id : BaseId;
    }

    [Serializable]
    public class EquipmentDef
    {
        public string Id;
        public string Name;
        public FactionId Faction;
        public string TargetUnitId;
        public int MaxPerUnit;
        public int SupplyCount;
        public ResourceCost Cost;
        public int BonusAttack;
        public int BonusDefense;
        public int BonusHP;
        public int BonusMove;
        public int AuthorityOnCraft;
        public string EffectText;
    }

    [Serializable]
    public class FactionSubDeckCardDef
    {
        public string Id;
        public string DeckName;
        public string Title;
        public int Copies;
        public ResourceCost Cost;
        public string EffectText;
    }

    [Serializable]
    public class FactionDef
    {
        public FactionId Id;
        public string Name;
        public FactionDifficultyTier Tier;
        public int DifficultyRatingOutOf10;
        public string ShortSummary;
        public string HowToScoreAuthority; // plain-language summary of the faction's Authority sources (Part 15)
        public string LoreDescription;
        public string SetupInstructions;
        public Color PrimaryColor;      // the models' color
        public Color SecondaryColor;
        public Color? BannerColor;      // the faction color in the menus and HUD, when it differs from the models
        public Color UiColor => BannerColor ?? PrimaryColor;
        /// <summary>The faction color for names, edges and lines on the dark panels: a near-black faction (the Shrewd
        /// Negotiators) uses its brass trim instead, so it still reads.</summary>
        public Color AccentColor
        {
            get
            {
                var c = UiColor;
                return Mathf.Max(c.r, Mathf.Max(c.g, c.b)) < 0.25f ? SecondaryColor : c;
            }
        }
        public BuildingType PrimaryBuilding;
        public ResourceCost PrimaryBuildingCost;
        public string BuildingRules;
        public List<string> SpeciesTraits = new List<string>();
        public List<string> EnemyAuthorityScoring = new List<string>();
        public List<string> MaterialsManifest = new List<string>();
        public List<UnitDef> Units = new List<UnitDef>();
        public List<EquipmentDef> Equipment = new List<EquipmentDef>();
        public List<FactionSubDeckCardDef> SubDeckCards = new List<FactionSubDeckCardDef>();
    }
}
