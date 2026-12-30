using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    [Serializable]
    /// <summary>System.Random that counts its draws (same sequence as System.Random with the same seed).</summary>
    public sealed class CountingRandom : System.Random
    {
        public long Calls;
        public CountingRandom() { }
        public CountingRandom(int seed) : base(seed) { }
        public override int Next() { Calls++; return base.Next(); }
        public override int Next(int maxValue) { Calls++; return base.Next(maxValue); }
        public override int Next(int minValue, int maxValue) { Calls++; return base.Next(minValue, maxValue); }
        public override double NextDouble() { Calls++; return base.NextDouble(); }
        public override void NextBytes(byte[] buffer) { Calls++; base.NextBytes(buffer); }
    }

    public class UnitInstance
    {
        public string InstanceId;
        public int OwnerPlayerIndex;
        public FactionId Faction;
        public UnitDef Definition;
        public int CurrentHP;
        public int MaxHP;
        public int Thorns;              // the Blooming Briar's own Thorns (0-6)
        public int BonusAttack;
        public int BonusDefense;
        private bool _isGuest;
        /// <summary>A Capybara guest. A Deceiver can never be a guest again.</summary>
        public bool IsGuest { get => _isGuest && !IsDeceiver; set => _isGuest = value && !IsDeceiver; }
        /// <summary>Deceiver (Capybara Caravan): a guest that destroyed a Wallow, attacked a Capybara unit or dealt damage to one.
        /// It loses guest status for good, and the Riverkeeper can drown it (Retribution).</summary>
        public bool IsDeceiver;
        public bool CannotMoveThisTurn;
        public bool HasMovedThisTurn;
        public int AaoMoves;               // All At Once: times moved this round (energy used; see EnergyOf)
        public int TrapLeafTurnsRemaining; // Trap Leaf immobilizes for rest of turn + next turn (Part 15 Faction 4)
        public bool IsTrapped;             // held by a Trap Leaf (a debuff): can't move or be moved by effects
        public bool CleansedThisTurn;      // Papacy Level 2: debuffs removed (ignores Gluttony this turn)
        public int ClayEdictTurns;         // Traded Good Clay Edict: +1 tile movement while above 0
        public bool Veteran;               // the Chicken Consul's Veterans: +1 Attack, +1 Defense, +1 HP (once)
        public int VetBattles, VetAbilities; // toward Veteran: 2 battles or 2 ability uses
        public int StimTurns;              // the Shrew's Stimulant: 2 on the turn it's bought, 1 on the owner's next turn (no moving or attacking)
        public bool Frozen;                // (retired: the Glacier Kingdom no longer freezes units)
        public string EnsnaredFromUnitId;  // an Ensnared: the unit it was before the Queen caught it
        public int EnsnaredFromSeat = -1;  // an Ensnared: the player who controlled that unit
        public List<EquipmentDef> EquippedItems = new List<EquipmentDef>();
        public int Poison;                 // Toadstool Apothecaries poison counters (3 deal 1 HP in the owner's Draw phase)
        public bool MushroomHat;           // a Frog wearing a Mushroom Hat
        public int VigorTurn = -1;         // the turn a Vigor Draught was drunk (+1/+1 until it ends)
        public bool CockatriceTargeted;    // handed a shiny: the Cockatrice charges 1 tile further toward it until its turn ends
        public int HiredFromSeat = -1;     // a Shrewd Negotiators Snatchling under contract: the Negotiators' seat (owner is the buyer)
        public int HireTurnsLeft;          // Fine Print: buyer's turns left on the contract
        public bool SapperUsed;            // a Snitch's blast this turn (hired: this contract)
        public bool WeakPoint;             // marked by the Shrew: 1 extra HP in its next battle
        public bool KnockoffBlade;         // the Shrew's Knockoff Blade: when it attacks, +0 to +3 Attack (a 4-sided die); a 0 breaks it
        public int KnockoffRoll = -1;      // this battle's Knockoff Blade roll (-1: none)
        public bool Contracted;            // bought from the Shrewd Negotiators' stall: wears a brown hat, keeps its abilities (if it meets their requirements)
        public bool StallRecruit;          // the Negotiators recruited it from their own stall
        public int ContractedFromSeat = -1; // a stolen unit: the player it was taken from (it still counts in their supply)
        public bool Bounty;                // marked by the Shrew: when it dies, the Negotiators sell copies of it
        public bool BountyCopy;            // a copy bought from the Bounty board (not part of anyone's supply)

        public int EffectiveAttack => Mathf.Max(0, Definition.BaseAttack + BonusAttack + EquippedItems.Sum(e => e.BonusAttack));
        public int EffectiveDefense => Mathf.Max(0, Definition.BaseDefense + BonusDefense + EquippedItems.Sum(e => e.BonusDefense));
    }

    [Serializable]
    public class BuildingInstance
    {
        public BuildingType Type;
        public int OwnerPlayerIndex;
        public FactionId Faction;
        public int Tier = 1;   // a Kaiser Fortress's tier (1 to 3)
    }

    [Serializable]
    public class TokenInstance
    {
        public TokenType Type;
        public int OwnerPlayerIndex;
        public FactionId Faction;
        public int RemainingUses = 2; // Catapult Tokens have 2 uses (Part 15 Faction 2)
    }

    [Serializable]
    public class HexTileState
    {
        public HexCoord Coord;
        public TileTerrainType BaseTerrain;
        public FactionOverlayTileType Overlay = FactionOverlayTileType.None;
        public int OverlayOwnerPlayerIndex = -1;
        public BuildingInstance Building = null; // Max 1 building per tile (Part 4 Line 97)
        public List<TokenInstance> Tokens = new List<TokenInstance>(); // Max 2 tokens per tile (Part 4 Line 97)
        public List<UnitInstance> Units = new List<UnitInstance>();   // Max 6 units per faction per tile (Part 10 Line 175)
        public bool LootedThisTurn = false;
        public bool IsBoardEdge = false;
        public bool HasStatueOfGoddessBuff = false;
        /// <summary>For an unflipped Fallen Leaves tile: whether it is a Trap Leaf (known only to the Tanuki player).</summary>
        public bool LeafIsTrap = false;
        public bool LeafIsStarter = false;   // the Tanukis' free starting Fallen Leaves tile under the Shrine (not part of their supply of 18)
        /// <summary>A Fire Tile can burn on top of a Fallen Leaves tile: the leaves come back when the fire is put out.</summary>
        public FactionOverlayTileType UnderFireOverlay = FactionOverlayTileType.None;
        public int UnderFireOwner = -1;
        /// <summary>How many of the Squirrels' End phases this Fire Tile has burned in. It burns out after 2.</summary>
        public int FireBurns = 0;
        public bool FireSpread;        // a Fire Tile spreads only once in its life (it still burns twice)

        public TileTerrainType EffectiveTerrain
        {
            get
            {
                if (Overlay == FactionOverlayTileType.CapybaraStream)
                    return TileTerrainType.Stream;
                if (Overlay == FactionOverlayTileType.Miasma_Revealed || Overlay == FactionOverlayTileType.Miasma_Hidden)
                    return TileTerrainType.Miasma;   // a Miasma Tile replaces the tile it covers
                return BaseTerrain;
            }
        }
    }

    [Serializable]
    public class PlayerState
    {
        public int PlayerIndex;
        public string DisplayName;
        public FactionDef Faction;
        public int Authority = 0;
        public int SetupDiceRoll = 0;

        // Card zones (Part 1: Hand, Resource Pile, Table)
        public List<ResourceType> ResourcePile = new List<ResourceType>();
        public List<RelicCardDef> RelicHand = new List<RelicCardDef>();
        public List<RelicCardDef> TableRelics = new List<RelicCardDef>();
        public List<FactionSubDeckCardDef> PurchasedTradedGoods = new List<FactionSubDeckCardDef>();
        /// <summary>The Riverkeeper's Pact gear the Capybaras have bought ("deluge", "gracious_host", "retribution"); lost if he leaves the board.</summary>
        public List<string> RiverkeeperGear = new List<string>();

        public bool HorseHairBrushReady;   // Traded Good discarded in an Excavation phase: the next unearth or assemble is free

        // Faction 1: Curly Tail's Warband Meters & State
        public int CurlyTailThirstForGlory = 0; // 0-4
        public int CurlyTailHunger = 0;         // 0-4
        public bool Quarrying;                 // Quarry: a ruin marked in your last End phase
        public HexCoord QuarryTile;
        public int CurlyTailMomentum = 0;       // 0-4
        public int CurlyTailMomentumHp;         // the +1 HP Momentum 3+ currently gives Curly Tail (0 or 1)
        public bool CurlyTailWonBattleThisTurn = false;
        public bool CurlyTailSetAsideForRecruit = false;
        public HashSet<string> CraftedGoldenItemIds = new HashSet<string>(); // Only score When Crafted Authority first time

        // Faction 2: Horde of Millions State
        public bool KingOfTheMillionsSummonedOnce = false;

        // Faction 3: Platypus Papacy Meters & State
        public int PlatypusFaith = 0;           // 0-5
        public int PlatyPopeLevel = 0;          // 0-5
        public int CrusadeTurnsRemaining = 0;   // Crusade turns still to come
        public bool CrusadeActive = false;      // this turn is a Crusade turn ("for your next 2 turns")
        public bool PlatyPopeOnBoard = true;

        // Faction 4: Trouble Making Tanukis
        // Fallen Leaves tiles in the Tanuki player's supply (18: true = Trap Leaf (8), false = Prank Leaf (10)).
        // Placing one takes a random tile from supply; removing one returns it here.
        public List<bool> FallenLeavesStack = new List<bool>();

        // Faction 5: Necro-mouser
        public int NecromouserCauldronDeadCount = 0;
        public int NecromouserSpecialSummonsUsed = 0; // how many special units Necromancy has summoned (no limit)
        public bool NecromouserAwakened = false;

        // Faction 6: Firestarting Squirrels
        public int SquirrelsCraftedFirestarters = 0;
        public bool PyromaniacSummonedOnce = false;

        // Faction 7: Capybara Caravan
        public bool TraderUsedPeddlingThisTurn = false;

        // Faction 8: Briared Flower
        public int ThistleBarrageUsesThisTurn = 0;

        // Faction 9: Goat Cabal
        public List<int> GraciousHostInvited = new List<int>();   // Capybara: seats already invited with Gracious Host (once per player per game)
        public int LastFortressCraftRound = -99;   // Chicken Consul: the round he last crafted a Fortress (the setup Fortress doesn't count)
        public int GoatPurged = 0;                                   // Goats on the Purgatory card
        public List<FactionSubDeckCardDef> Grimoire = new List<FactionSubDeckCardDef>();
        public List<FactionSubDeckCardDef> GrimoireDiscard = new List<FactionSubDeckCardDef>();
        public string LastGrimoireText;
        public Dictionary<string, int> DemonStates = new Dictionary<string, int>(); // see CrittersGameEngine.Demon* constants
        public List<string> DemonsEverSummoned = new List<string>();
        public int DisruptionsUsed;                                                 // Disruption: at most 3 times per game                 // first summon of each demon gives 2 Authority (once per game)
        public bool RoyalDecreeArmed;
        public HexCoord RoyalDecreeTile;
        public bool LoseMainActionNextTurn;                           // Horned Beast unbound

        // Faction 10: Carnivorous Queen
        public int QueenStage = 1;          // 1 Lurker, 2 Stalker, 3 Cryptid Nightmare, 4 Apex Predator
        public int QueenVoracity;           // 0-15
        public int QueenFeeding;            // 0-7 (the evolution meter)
        public int QueenTempAttack;         // Law of Nature and Serrated Claws: until your End phase
        public int QueenScaphismDefense;
        public bool NecroHelmetUsed;           // Anankian Helmet: once per game, take 1 HP less in a battle     // Scaphism: +1 Defense per use until the start of the Queen's next turn
        public bool QueenCarapaceUsed;      // Carapace: the first damage each turn is reduced by 1
        public List<string> QueenMutations = new List<string>();   // drafted Mutation ids (kept when she returns with Darwinism)

        // Faction 11: Glacier Kingdom
        public bool EmperorSummonedOnce;
        public bool BlizzardActive;         // until the Glacier player's next Draw phase
        public bool GlacierMovedEnemy;      // Cold Shoulder: a Glacier piece moved an enemy unit since your last End phase
        // Faction 12: The Kaiser
        public int KaiserCreditsTier1, KaiserCreditsTier2;   // Fortress upgrades earned and not yet used
        public int KaiserProgressTier1, KaiserProgressTier2; // HP dealt or units removed toward the next upgrade of each tier
        public int KaiserMartialLawCooldown;                 // 0 ready, 1 used (rests next turn), 2 resting this turn
        // Faction 13: the Cockatrice
        public List<int> Gizzard = new List<int>();          // eaten gems (GemType), up to 4
        // Faction 14: the Toadstool Apothecaries
        public int ForagingBag;                              // harvested mushrooms
        public List<string> Potions = new List<string>();
        public int AbductLastSeat = -1, AbductLastTurn = -99;   // Abduction can't take from the same faction again on your next turn
        public int SpendableCount => ResourcePile.Count(r => r != ResourceType.Rotten);   // Rotten cards can't be spent    // crafted potion cards (tonic, antidote, vigor, venom)
        public int RottenRelicsSeen, RottenResourcesSeen;    // Rotten cards already resolved in this hand or pile
        // A Horned Beast restriction placed on this player (Subservience): 1-4, for this many of their turns
        public int SubservienceRestriction;
        public int SubservienceTurnsLeft;
    }

    /// <summary>An Iceberg Wall standing on the edge between two adjacent tiles (Glacier Kingdom).</summary>
    [Serializable]
    public class IcebergWall
    {
        public HexCoord A, B;   // the two tiles it separates (A is the Glacier Tile it was built from)
        public int HP = 2;
        public int OwnerPlayerIndex;
        public bool Joins(HexCoord x, HexCoord y) => (A.Equals(x) && B.Equals(y)) || (A.Equals(y) && B.Equals(x));
    }

    [Serializable]
    public class BattleReport
    {
        public HexCoord TileCoord;
        public int AttackerPlayerIndex;
        public int DefenderPlayerIndex;
        public int AttackerDice1;
        public int AttackerDice2;
        public int DefenderDice1;
        public int DefenderDice2;
        public int AttackerDiceBonus;
        public int DefenderDiceBonus;
        public int AttackerUnitAttackSum;
        public int DefenderUnitDefenseSum;
        public int AttackerTotal;
        public int DefenderTotal;
        public bool IsTie;
        public int WinnerPlayerIndex;
        public int LoserPlayerIndex;
        public int WinnerDamageDealt;
        public int MandatoryLoserDamageDealt;
        public List<string> DestroyedUnitNames = new List<string>();
        public string SummaryLog;
        /// <summary>All At Once: a three-lane battle (no dice). The totals are the damage each side dealt.</summary>
        public bool Lanes;
        public int Clashes;
        /// <summary>What happened in a lane battle, clash by clash, for the battle screen.</summary>
        public List<string> LaneLines = new List<string>();
        /// <summary>0: the attacker retreated, 1: the defender retreated, -1: nobody did.</summary>
        public int Retreated = -1;
    }

    public enum BattleDecisionKind
    {
        IronHalberd,       // Attacker, start of Attack and Defense Points (after the dice)
        WarHorn,           // Defender, start of Attack and Defense Points (after the dice)
        OvergrownWall,     // Defender, start of Attack and Defense Points (after the dice)
        PoliticalTreatise, // Defender, start of Attack and Defense Points (after the dice)
        BrassShield,       // Either side, Damage Calculation
        AnankianHelmet,    // Necromouser, once per game: take 1 HP less
        AssignDamage,      // The owner picks which of their units take the HP damage
        QuickFeet,         // Trouble Making Tanukis trait, after 0 HP units are removed
        CopperFigurine,    // Traded Good: after the dice are rolled, re-roll 1 die
        RollDice,          // each side clicks to roll its own die
        LanePlace,         // All At Once lane battle: put a fighter from reserve into an empty lane (or stop)
        LaneSpend,         // All At Once lane battle: spend a resource or a battle relic on a lane (or pass)
        LaneRetreat        // All At Once lane battle: stay or retreat after a clash
    }

    public class BattleDecision
    {
        public BattleDecisionKind Kind;
        public int PlayerIndex;
        public string Title;
        public string Prompt;
        /// <summary>For pick-one decisions (AssignDamage): labels and the unit each option stands for.</summary>
        public List<string> Options = new List<string>();
        public List<string> UnitIds = new List<string>();
        /// <summary>Lane decisions: the lane each option is about (-1 for none) and what kind of option it is (LaneOption).</summary>
        public List<int> Lanes = new List<int>();
        public List<LaneOption> Codes = new List<LaneOption>();
    }

    public enum PendingBattleStage
    {
        AttackerRollWindow,
        DefenderRollWindow,
        RollDice,
        FigurineAttackerWindow,
        FigurineDefenderWindow,
        HalberdWindow,
        WarHornWindow,
        OvergrownWallWindow,
        TreatiseWindow,
        DamageCalculation,
        BrassAttackerWindow,
        BrassDefenderWindow,
        HelmetAttackerWindow,
        HelmetDefenderWindow,
        AssignDamage,
        ApplyDamage,
        QuickFeetWindow,
        Finish,
        Lanes   // All At Once: a three-lane battle runs here (CrittersGameEngine.Lanes.cs), then goes to QuickFeetWindow
    }

    /// <summary>A unit battle in progress, paused while a player decides whether to use a card or trait.</summary>
    public class PendingBattleState
    {
        public HexTileState Tile;
        public PlayerState Attacker;
        public PlayerState Defender;
        public List<UnitInstance> AttackerUnits;
        public List<UnitInstance> DefenderUnits;
        public BattleReport Report;
        public bool ConsumesMainPhaseAction;
        public PendingBattleStage Stage;
        public BattleDecision CurrentDecision;

        public int AttackerRoll;
        public int DefenderRoll;
        public int AttackerAttackPoints;
        public int AttackerDefensePoints;
        public int DefenderAttackPoints;
        public int DefenderDefensePoints;

        public bool AttackerWon;
        public int FinalWinnerDamage;
        public int MandatoryLoserDamage;
        public int DamageToAttacker;
        public int DamageToDefender;
        /// <summary>Units each side's owner chose to take damage first (Attacker side, Defender side).</summary>
        public List<UnitInstance> AttackerDamageOrder = new List<UnitInstance>();
        public List<UnitInstance> DefenderDamageOrder = new List<UnitInstance>();
        public int QuickFeetEligiblePlayerIndex = -1;
        /// <summary>An Impulsive battle (the Cockatrice fights for a shiny).</summary>
        public bool Impulsive;
        /// <summary>Units that were guests when the battle began (a guest that deals damage to a Capybara becomes a Deceiver).</summary>
        public List<UnitInstance> GuestsAtStart = new List<UnitInstance>();
        /// <summary>All At Once: the lane battle's state (null in a dice battle).</summary>
        public LaneBattleState Lanes;
    }

    /// <summary>
    /// Full deterministic rules engine implementing Critters of Calamity - Core Rulebook: Eight Faction Edition:
    /// - 108-Tile Hexagonal Gameboard (90 Forest tiles, 14 Stream tiles, 4 Ruin tiles - Part 2 Line 43)
    /// - 4 Players, 30 Authority victory condition with Authority floor 0 & Resource floor 0 (Part 7)
    /// - Stacking limit: max 6 units per faction per tile (ignored during setup - Part 10)
    /// - Reverse turn-order setup + Tanuki Coin Tokens placed last (Part 5 Lines 121-126)
    /// - 40-card Relic Deck + 5-slot Excavation Area + Discard Area
    /// - 50-card Resource Deck (20 Stone, 20 Wood, 10 Gold) with exact search/fallback rules (Part 2 Lines 55-58)
    /// - 8-card Forage Deck (reshuffled after every draw - Part 9) & 8-card Traded Goods Deck + 3-card Stall
    /// - 4-Phase Turn Structure (Draw, Excavation, Main [3 actions], End)
    /// - 5-Phase 3-sided die Battle Calculator with Damage Cap & Mandatory Loser Damage
    /// </summary>
    public partial class CrittersGameEngine
    {
        public const int VictoryAuthorityThreshold = 30;
        public const int ExcavationAreaCapacity = 5;
        public const int MaxUnitsPerFactionPerTile = 6; // Part 10: Stacking Limit
        public const int MaxFactionsPerTile = 4;        // Part 10: at most 4 factions' units share a tile
        public const int MaxUnitsPerTile = 12;          // Part 10: at most 12 units on a tile in all

        public List<PlayerState> Players = new List<PlayerState>();
        public Dictionary<HexCoord, HexTileState> Board = new Dictionary<HexCoord, HexTileState>();

        public List<RelicCardDef> RelicDeck = new List<RelicCardDef>();
        /// <summary>Relic cards taken out of the deck in Rapidfire (All At Once).</summary>
        public static readonly string[] RapidfireRemovedRelics = { "locked_chest", "underground_passage" };
        public List<RelicCardDef> RelicDiscardPile = new List<RelicCardDef>();
        public List<RelicCardDef> ExcavationArea = new List<RelicCardDef>();

        public List<ResourceType> ResourceDeck = new List<ResourceType>();
        public List<ResourceType> BurnedResources = new List<ResourceType>();

        // Faction Specific Decks (Part 4 Line 111)
        public List<FactionSubDeckCardDef> ForageDeck = new List<FactionSubDeckCardDef>();
        public List<FactionSubDeckCardDef> ForageDiscard = new List<FactionSubDeckCardDef>();
        public List<FactionSubDeckCardDef> TradedGoodsDeck = new List<FactionSubDeckCardDef>();
        public List<FactionSubDeckCardDef> TradedGoodsStall = new List<FactionSubDeckCardDef>(); // 3 faceup stall cards
        public List<FactionSubDeckCardDef> TradedGoodsDiscard = new List<FactionSubDeckCardDef>();

        public int CurrentTurnPlayerIndex = 0;
        public int TurnNumber = 1;   // counts every player's turn
        public int RoundNumber = 1;  // goes up each time play comes back around to the first player
        public TurnPhase CurrentPhase = TurnPhase.PreGame_DraftRoll;

        // Excavation Phase flags (once each in any order per turn)
        public bool UsedUnearthThisTurn;
        public bool UsedFactionCraftThisTurn;
        public bool UsedAssembleThisTurn;
        public bool UsedDisassembleThisTurn;

        // Main Phase actions (up to 3 per turn)
        public int MainPhaseActionsRemaining = 3;
        /// <summary>Extra Battle actions from Rally this turn (they don't count toward the three Main Phase actions).</summary>
        public int ExtraBattleActions = 0;

        public int WinnerPlayerIndex = -1;
        public List<string> GameLog = new List<string>();
        public BattleReport LastBattleReport;

        // A unit battle waiting on a player's decision (relic cards / Quick Feet). Other actions are blocked until it finishes.
        public PendingBattleState PendingBattle;
        public bool IsBattlePending => PendingBattle != null;

        private CountingRandom _rng;

        /// <summary>For a bot's copy of the game (since 0.9.3): a fresh random future and freshly shuffled decks, so trying a move
        /// on the copy doesn't tell the bot what the dice or the next cards will be.</summary>
        public void ReseedForLookahead(int seed)
        {
            _rng = new CountingRandom(seed);
            Shuffle(RelicDeck);
            Shuffle(ResourceDeck);
        }
        private int _unitUidCounter = 1;
        private int _privateNotices;

        /// <summary>
        /// Changes whenever something hidden comes out: a die or shuffle (any random draw), a card leaving a facedown
        /// deck, or a private notice. An action that leaves it unchanged revealed nothing and can be taken back.
        /// </summary>
        public long HiddenInfoSignature
        {
            get
            {
                long h = _rng.Calls;
                h = h * 131 + _privateNotices;
                h = h * 131 + RelicDeck.Count;
                h = h * 131 + ResourceDeck.Count;
                h = h * 131 + ForageDeck.Count;
                h = h * 131 + TradedGoodsDeck.Count;
                foreach (var p in Players) h = h * 131 + p.Grimoire.Count * 17 + p.FallenLeavesStack.Count;
                return h;
            }
        }

        public event Action OnStateChanged;
        public event Action<BattleReport> OnBattleResolved;
        public event Action<BattleDecision> OnBattleDecisionRequired;
        /// <summary>Both battle dice have just been rolled (the HUD animates them).</summary>
        public event Action<BattleReport> OnDiceRolled;
        /// <summary>A die rolled for an effect (looting, a relic card, Greed...): seat (-1 if no one in particular), what it was for, sides, result.</summary>
        public event Action<int, string, int, int> OnEffectRoll;
        /// <summary>A tile was looted: seat, tile, the resources gained and how many relic cards (the board animates it).</summary>
        public event Action<int, HexCoord, List<ResourceType>, int> OnLooted;

        /// <summary>Rolls a die for an effect and tells the screen, so every roll is seen.</summary>
        private int EffectRoll(int seat, string what, int sides = 6)
        {
            int r = sides == 3 ? RollD3() : sides == 4 ? _rng.Next(1, 5) : RollD6();
            OnEffectRoll?.Invoke(seat, what, sides, r);
            return r;
        }

        public CrittersGameEngine(int seed = 0)
        {
            _rng = seed == 0 ? new CountingRandom() : new CountingRandom(seed);
        }

        private int _logTotal;
        /// <summary>How many log lines have ever been written (the log itself keeps only the last 150).</summary>
        public int LogTotal => _logTotal;
        private int _endPhaseLogMark = -1;

        private void AnnounceEndPhase(PlayerState p)
        {
            if (_endPhaseLogMark < 0) return;
            int added = Mathf.Min(GameLog.Count, _logTotal - _endPhaseLogMark);
            _endPhaseLogMark = -1;
            var raw = GameLog.Skip(GameLog.Count - added)
                .Select(l => System.Text.RegularExpressions.Regex.Replace(l, @"^\[T\d+\] ", ""))
                .Where(l => !l.EndsWith("entered 4. End Phase.") && !l.StartsWith("[You]") && !l.StartsWith("Not allowed:"))
                .ToList();
            var effects = new List<string>();
            var cleanup = new List<string>();
            foreach (var line in raw)
            {
                string l = line;
                // "X gained +2 Authority (Reason) -> Total: 12/30." reads as "Reason: +2 Authority for X (now 12 of 30)."
                var m = System.Text.RegularExpressions.Regex.Match(l, @"^(.+?) gained \+(\d+) Authority \((.+)\) -> Total: (\d+)/(\d+)\.$");
                if (m.Success)
                    l = $"{m.Groups[3].Value}: +{m.Groups[2].Value} Authority for {m.Groups[1].Value} (now {m.Groups[4].Value} of {m.Groups[5].Value}).";
                bool isCleanup = l.StartsWith("Resource limit") || l.StartsWith("Hand limit") || l.StartsWith("Kleptomancy limit") || l.StartsWith("Excavation Area refilled");
                (isCleanup ? cleanup : effects).Add(" • " + l);
            }
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("<b>Effects that triggered</b>");
            if (effects.Count == 0) sb.AppendLine(" • None of this faction's End phase effects applied this turn.");
            foreach (var l in effects.Take(16)) sb.AppendLine(l);
            if (effects.Count > 16) sb.AppendLine($" • ...and {effects.Count - 16} more (see the Activity log).");
            if (cleanup.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("<b>Cleanup</b>");
                foreach (var l in cleanup.Take(8)) sb.AppendLine(l);
                if (cleanup.Count > 8) sb.AppendLine($" • ...and {cleanup.Count - 8} more.");
            }
            Announce($"{p.DisplayName}'s End phase ({p.Faction.Name})", sb.ToString().TrimEnd());
        }
        /// <summary>A bot's lookahead copy: keeps its log to itself instead of writing to the Unity console.</summary>
        [System.NonSerialized] public bool Quiet;

        public void Log(string message)
        {
            string entry = $"[T{TurnNumber}] {message}";
            GameLog.Add(entry);
            _logTotal++;
            if (GameLog.Count > 150)
                GameLog.RemoveAt(0);
            if (!Quiet) Debug.Log($"[CrittersEngine] {entry}");
        }

        public int RollD6() => _rng.Next(1, 7);
        /// <summary>The battle die: one 3-sided die (1 to 3). Faction pick order and turn order use RollD6.</summary>
        public int RollD3()
        {
            // The tutorial stacks the dice so its battle plays out like the rulebook example
            if (ForcedD3Rolls.Count > 0) { int r = ForcedD3Rolls[0]; ForcedD3Rolls.RemoveAt(0); return r; }
            return _rng.Next(1, 4);
        }
        /// <summary>Tutorial only: the next 3-sided die results, in order.</summary>
        public List<int> ForcedD3Rolls = new List<int>();

        /// <summary>
        /// Starts a match with factions already chosen and Player 1 going first (used by tests and quick starts).
        /// Online and local games use StartPreGame instead, which rolls for pick order, lets players pick
        /// factions, and rolls for turn order (Part 3 and Part 5).
        /// </summary>
        public void StartNewMatch(List<FactionId> chosenFactions, List<string> playerNames = null)
        {
            var names = new List<string>();
            for (int i = 0; i < chosenFactions.Count; i++)
                names.Add((playerNames != null && i < playerNames.Count) ? playerNames[i] : $"Player {i + 1}");
            PrepareTableAndPlayers(names);

            var allFactions = RulebookDatabase.GetAllFactions();
            for (int i = 0; i < chosenFactions.Count; i++)
                Players[i].Faction = allFactions.First(f => f.Id == chosenFactions[i]);

            FinishSetupAndBeginFirstTurn(0);
        }

        /// <summary>Clears everything, builds the 108-tile board, and seats the players (no factions yet).</summary>
        private void PrepareTableAndPlayers(List<string> names)
        {
            Players.Clear();
            Board.Clear();
            GameLog.Clear();
            WinnerPlayerIndex = -1;
            TurnNumber = 1;
            RoundNumber = 1;
            PendingBattle = null;
            ResetPreGameRolls();

            // 1. Build Exact 108-Tile Hexagonal Continent Map: 90 Forest, 14 Stream, 4 Ruin (Part 2 Line 43)
            GenerateCanonical108TileBoard();

            for (int i = 0; i < names.Count; i++)
            {
                Players.Add(new PlayerState
                {
                    PlayerIndex = i,
                    DisplayName = names[i],
                    Faction = null,
                    Authority = 0
                });
            }
        }

        /// <summary>
        /// Part 2 and Part 5, once factions and turn order are known: shuffle every deck, deal each player
        /// 2 resources and 1 relic card, fill the Excavation Area, run faction setup in reverse turn
        /// order, then start the first player's turn.
        /// </summary>
        private void FinishSetupAndBeginFirstTurn(int firstPlayerIndex, bool manualSetup = false)
        {
            // Build & Shuffle 40-Card Relic Deck and 50-Card Resource Deck (Part 2)
            RelicDeck = RulebookDatabase.BuildFull40RelicDeck();
            if (AllAtOnce) RelicDeck.RemoveAll(c => RapidfireRemovedRelics.Contains(c.Id));   // Rapidfire plays without these
            Shuffle(RelicDeck);
            RelicDiscardPile.Clear();
            ExcavationArea.Clear();

            ResourceDeck = RulebookDatabase.BuildStandard50ResourceDeck();
            Shuffle(ResourceDeck);
            BurnedResources.Clear();

            // Faction-Specific Decks (Forage 8, Traded Goods 8)
            ForageDeck = RulebookDatabase.BuildMillionsForageDeck8();
            Shuffle(ForageDeck);

            TradedGoodsDeck = RulebookDatabase.BuildCapybaraTradedGoodsDeck8();
            Shuffle(TradedGoodsDeck);
            TradedGoodsStall.Clear();
            TradedGoodsDiscard.Clear();
            RefillTradedGoodsStall();

            FirstPlayerIndex = firstPlayerIndex;
            for (int k = 0; k < Players.Count; k++)
            {
                var p = Players[(firstPlayerIndex + k) % Players.Count];
                p.ResourcePile.Clear();
                p.RelicHand.Clear();
                p.FallenLeavesStack.Clear();

                // Tanukis' 18 Fallen Leaves (10 Prank = false, 8 Trap = true); the one under the starting Shrine is extra
                for (int pr = 0; pr < FallenLeavesPrank; pr++) p.FallenLeavesStack.Add(false);
                for (int tr = 0; tr < FallenLeavesTraps; tr++) p.FallenLeavesStack.Add(true);
                Shuffle(p.FallenLeavesStack);

                // Part 5: Draw 2 cards from resource deck into Resource Pile, 1 card from relic deck into Hand
                for (int r = 0; r < 2; r++)
                    p.ResourcePile.Add(DrawRandomResourceCard());
                var startRelic = DrawRelicCard();
                if (startRelic != null)
                    p.RelicHand.Add(startRelic);
            }

            // Part 5: Place top 5 cards of relic deck faceup in the Excavation Area
            RefillExcavationArea();

            if (!manualSetup)
            {
                PerformReverseOrderFactionSetups();
                BeginFirstTurn();
            }
        }

        private void BeginFirstTurn()
        {
            int firstPlayerIndex = FirstPlayerIndex;
            CurrentTurnPlayerIndex = firstPlayerIndex;
            GiveStartingShinies();
            if (AllAtOnce) { Log($"Rapidfire: {Players[firstPlayerIndex].DisplayName} has the first initiative."); AaoBeginRound(); return; }
            Log($"{Players[firstPlayerIndex].DisplayName} takes the first turn. Play continues clockwise.");
            BeginTurn(firstPlayerIndex);
        }

        /// <summary>
        /// Generates the Continent: a radius-4 hex island (61 hexes) with its 6 corner tips trimmed, so the coast is round
        /// and six-fold symmetric: 55 tiles (since 0.8.16; it was a radius-5 island of 77 tiles).
        /// </summary>
        public const int BoardRadius = 4;
        /// <summary>The outer ring of the map: the coastal tiles (any tile with water on at least one side).</summary>
        public bool IsOuterRing(HexCoord c) => Board.TryGetValue(c, out var t) && t.IsBoardEdge;

        private void GenerateCanonical108TileBoard()
        {
            const int radius = BoardRadius;   // 55 tiles
            var excluded = new HashSet<HexCoord>
            {
                new HexCoord(radius, 0), new HexCoord(0, radius), new HexCoord(-radius, radius),
                new HexCoord(-radius, 0), new HexCoord(0, -radius), new HexCoord(radius, -radius)
            };

            // 9 Stream tiles: one single line that swerves from edge to edge through the middle of the Continent
            // (since 0.8.19 there are no side branches: (0,1) and (1,-1) became forest)
            var streamCoords = new HashSet<HexCoord>
            {
                new HexCoord(-4, 2), new HexCoord(-3, 2), new HexCoord(-2, 1), new HexCoord(-1, 1),
                new HexCoord(0, 0),  new HexCoord(1, 0),  new HexCoord(2, -1), new HexCoord(3, -1),
                new HexCoord(4, -2)
            };

            // Exactly 4 Ruin tiles symmetrically placed in the 4 regions of the Continent
            var ruinCoords = new HashSet<HexCoord>
            {
                new HexCoord(-1, -1),   // (the left and right ruins sit one tile closer to the middle since 0.8.16)
                new HexCoord(1, 1),
                new HexCoord(-1, 2),
                new HexCoord(1, -3)
            };

            for (int q = -radius; q <= radius; q++)
            {
                int r1 = Mathf.Max(-radius, -q - radius);
                int r2 = Mathf.Min(radius, -q + radius);
                for (int r = r1; r <= r2; r++)
                {
                    var coord = new HexCoord(q, r);
                    if (excluded.Contains(coord)) continue;

                    TileTerrainType terrain = TileTerrainType.Forest;
                    if (streamCoords.Contains(coord))
                        terrain = TileTerrainType.Stream;
                    else if (ruinCoords.Contains(coord))
                        terrain = TileTerrainType.Ruin;

                    Board[coord] = new HexTileState
                    {
                        Coord = coord,
                        BaseTerrain = terrain
                    };
                }
            }

            // Mark board edge tiles (tiles with fewer than 6 neighbors because water around board is not a tile - Part 1 Line 21)
            foreach (var tile in Board.Values)
            {
                tile.IsBoardEdge = tile.Coord.GetNeighbors().Count(n => Board.ContainsKey(n)) < 6;
            }

            Log($"Generated Rulebook Continent Board: {Board.Count} Tiles (" +
                $"{Board.Values.Count(t => t.BaseTerrain == TileTerrainType.Forest)} Forest, " +
                $"{Board.Values.Count(t => t.BaseTerrain == TileTerrainType.Stream)} Stream, " +
                $"{Board.Values.Count(t => t.BaseTerrain == TileTerrainType.Ruin)} Ruin).");
        }

        // Well-separated quadrant start hexes used when setup is done automatically (tests and quick starts).
        private static readonly HexCoord[] AutoSetupAnchors = new HexCoord[]
        {
            new HexCoord(-3, 0),
            new HexCoord(3, 0),
            new HexCoord(2, -4),
            new HexCoord(-2, 4)
        };

        /// <summary>Automatic setup: Capybara streams, every faction at a fixed anchor in reverse turn order, then Tanuki coins.</summary>
        private void PerformReverseOrderFactionSetups()
        {
            RunCapybaraSpecialSetup();
            PlaceStartingShinies();
            for (int k = Players.Count - 1; k >= 0; k--)
            {
                int i = (FirstPlayerIndex + k) % Players.Count; // last player in turn order sets up first
                ApplyFactionSetup(Players[i], AutoSetupPicks(Players[i], AutoSetupAnchors[i % AutoSetupAnchors.Length]));
            }
            PlaceTanukiCoins();
        }

        /// <summary>
        /// Part 15 Faction 7: the Capybara Caravan places its 4 Stream Tiles before any other player sets up.
        /// Each Stream Tile goes on a forest tile next to another stream tile.
        /// </summary>
        public const int CapybaraStreamTiles = 4;    // Faction 7 Special Setup

        private void RunCapybaraSpecialSetup()
        {
            foreach (var p in Players.Where(pl => pl.Faction.Id == FactionId.CapybaraCaravan))
            {
                int placedStreams = 0;
                foreach (var tile in Board.Values)
                {
                    if (tile.BaseTerrain == TileTerrainType.Forest && tile.Overlay == FactionOverlayTileType.None && placedStreams < CapybaraStreamTiles)
                    {
                        bool adjStream = tile.Coord.GetNeighbors().Any(n => Board.ContainsKey(n) && Board[n].EffectiveTerrain == TileTerrainType.Stream);
                        if (adjStream && !AutoSetupAnchors.Contains(tile.Coord) && !IsOuterRing(tile.Coord))
                        {
                            tile.Overlay = FactionOverlayTileType.CapybaraStream;
                            tile.OverlayOwnerPlayerIndex = p.PlayerIndex;
                            placedStreams++;
                        }
                    }
                }
                Log($"{p.DisplayName} completed Capybara Caravan Special Setup (placed {placedStreams} connected Stream Tiles onto Forest Tiles).");
            }
        }

        /// <summary>Distance from a tile to the nearest piece (unit, building, token or faction tile) of any other player; 99 if none.</summary>
        int DistanceToOtherPieces(HexCoord c, int seat)
        {
            int best = 99;
            foreach (var t in Board.Values)
            {
                bool other = t.Units.Any(u => u.OwnerPlayerIndex != seat) || (t.Building != null && t.Building.OwnerPlayerIndex != seat) ||
                             t.Tokens.Any(k => k.OwnerPlayerIndex != seat) ||
                             (t.Overlay != FactionOverlayTileType.None && t.OverlayOwnerPlayerIndex >= 0 && t.OverlayOwnerPlayerIndex != seat);
                if (other) best = Mathf.Min(best, HexCoord.Distance(c, t.Coord));
            }
            return best;
        }

        /// <summary>Tiles an automatic setup uses for a faction, starting from an anchor tile.</summary>
        private List<HexCoord> AutoSetupPicks(PlayerState p, HexCoord home)
        {
            if (p.Faction.Id == FactionId.Cockatrice)
            {
                // a forest tile at least 3 tiles from every shiny, nearest the anchor
                var f = Board.Values.Where(t => t.EffectiveTerrain == TileTerrainType.Forest && t.Units.Count == 0 && t.Building == null && NearestShinyDistance(t.Coord) >= 3)
                                    .OrderBy(t => HexCoord.Distance(t.Coord, home)).FirstOrDefault();
                if (f != null) home = f.Coord;
            }
            if (p.Faction.Id == FactionId.CapybaraCaravan && Board[home].EffectiveTerrain != TileTerrainType.Stream)
            {
                // the Capybaras start on the map's own streams (no special stream setup since 0.8.17): the free stream nearest the anchor
                var st = Board.Values.Where(t => t.EffectiveTerrain == TileTerrainType.Stream && t.Building == null && !t.Units.Any(u => u.OwnerPlayerIndex != p.PlayerIndex))
                                     .OrderBy(t => HexCoord.Distance(t.Coord, home)).ThenByDescending(t => DistanceToOtherPieces(t.Coord, p.PlayerIndex)).FirstOrDefault();
                if (st != null) home = st.Coord;
            }
            if (p.Faction.Id == FactionId.Kaiser)
            {
                // the Kaiser starts on the free ruin nearest the anchor (farthest from everyone else among equals)
                var ruin = Board.Values.Where(t => t.EffectiveTerrain == TileTerrainType.Ruin && t.Building == null && !t.Units.Any(u => u.OwnerPlayerIndex != p.PlayerIndex))
                                       .OrderBy(t => HexCoord.Distance(t.Coord, home)).ThenByDescending(t => DistanceToOtherPieces(t.Coord, p.PlayerIndex)).FirstOrDefault();
                if (ruin != null) home = ruin.Coord;
            }
            var picks = new List<HexCoord> { home };
            switch (p.Faction.Id)
            {
                case FactionId.HordeOfTheMillions:
                {
                    var second = home.GetNeighbors().FirstOrDefault(n => Board.ContainsKey(n) && Board[n].EffectiveTerrain == TileTerrainType.Forest && Board[n].Units.Count == 0);
                    if (Board.ContainsKey(second)) picks.Add(second);
                    break;
                }
                case FactionId.Necromouser:
                {
                    var m2 = new HexCoord(home.q / 2, home.r / 2);
                    var m3 = new HexCoord(-home.q / 2, -home.r / 2);
                    if (Board.ContainsKey(m2) && HexCoord.Distance(home, m2) >= 2) picks.Add(m2);
                    if (Board.ContainsKey(m3) && HexCoord.Distance(home, m3) >= 2 && HexCoord.Distance(m2, m3) >= 2) picks.Add(m3);
                    break;
                }
                case FactionId.GlacierKingdom:
                    // the second Glacier Tile goes on the neighbour farthest from everyone else
                    foreach (var n in home.GetNeighbors().OrderByDescending(x => DistanceToOtherPieces(x, p.PlayerIndex)))
                        if (picks.Count < 2 && Board.ContainsKey(n) && Board[n].Units.Count == 0 && Board[n].Overlay == FactionOverlayTileType.None)
                            picks.Add(n);
                    break;
                case FactionId.CarnivorousQueen:
                    foreach (var n in home.GetNeighbors())
                        if (picks.Count < 2 && Board.ContainsKey(n) && Board[n].EffectiveTerrain == TileTerrainType.Forest && Board[n].Units.Count == 0 &&
                            Board[n].Overlay == FactionOverlayTileType.None)
                            picks.Add(n);
                    break;
            }
            return picks;
        }

        /// <summary>
        /// Places a faction's starting pieces (Part 15 "Setup") on the chosen tiles. The stacking limit is ignored
        /// during setup (Part 5). picks[0] is the main tile; Horde uses 2 tiles, Necro-mouser 3, Squirrels 3.
        /// </summary>
        private void ApplyFactionSetup(PlayerState p, List<HexCoord> picks)
        {
            var homeCoord = picks[0];
            switch (p.Faction.Id)
            {
                case FactionId.CurlyTail:
                    // Curly Tail, 4 Warband units, and 1 War Party on a forest or ruin tile >= 2 tiles from enemy units
                    PlaceBuilding(homeCoord, BuildingType.WarParty, p);
                    SpawnUnit(homeCoord, "curly_tail", p, 1, ignoreStackingLimit: true);
                    SpawnUnit(homeCoord, "warband", p, 4, ignoreStackingLimit: true);
                    break;

                case FactionId.HordeOfTheMillions:
                    // 2 Burrows on 2 separate forest tiles with no enemy units, 2 Millions units on each
                    foreach (var c in picks.Take(2))
                    {
                        PlaceBuilding(c, BuildingType.Burrow, p);
                        SpawnUnit(c, "millions", p, 2, ignoreStackingLimit: true);
                    }
                    break;

                case FactionId.PlatypusPapacy:
                    // The Citadel, 3 Pilgrims, and the Platy-Pope on a forest or stream tile with no enemy units
                    PlaceBuilding(homeCoord, BuildingType.TheCitadel, p);
                    SpawnUnit(homeCoord, "pilgrim", p, 3, ignoreStackingLimit: true);
                    SpawnUnit(homeCoord, "platy_pope", p, 1, ignoreStackingLimit: true);
                    p.PlatyPopeOnBoard = true;
                    break;

                case FactionId.TroubleMakingTanukis:
                    // 3 Tanuki units and 1 Shrine on a forest tile with no enemy units (Coins are placed after everyone's setup)
                    PlaceBuilding(homeCoord, BuildingType.Shrine, p);
                    SpawnUnit(homeCoord, "tanuki", p, 3, ignoreStackingLimit: true);
                    // a random Fallen Leaves tile under the Shrine: an extra one, so the supply stays at 18
                    p.FallenLeavesStack.Add(_rng.Next(FallenLeavesPrank + FallenLeavesTraps) < FallenLeavesTraps);
                    PlaceOverlayTile(homeCoord, FactionOverlayTileType.FallenLeaf_Unflipped, p.PlayerIndex);
                    Board[homeCoord].LeafIsStarter = true;
                    break;

                case FactionId.Necromouser:
                    // 3 Miasma Tiles (always faceup and active) anywhere, 2 Dead start in the Cauldron
                    p.NecromouserCauldronDeadCount = 2;
                    foreach (var c in picks.Take(3))
                        PlaceOverlayTile(c, FactionOverlayTileType.Miasma_Revealed, p.PlayerIndex);
                    break;

                case FactionId.FirestartingSquirrels:
                    // 3 Squirrels and the Bunker on one forest tile, and 2 Charcoal in all (no Acorn Firestarter)
                    PlaceBuilding(homeCoord, BuildingType.Bunker, p);
                    SpawnUnit(homeCoord, "squirrel", p, 3, ignoreStackingLimit: true);
                    p.ResourcePile.Add(ResourceType.Charcoal);
                    p.ResourcePile.Add(ResourceType.Charcoal);
                    break;

                case FactionId.CapybaraCaravan:
                    // 3 Capybara units, the Capybara Trader, and 1 Wallow on a stream tile
                    PlaceBuilding(homeCoord, BuildingType.Wallow, p);
                    SpawnUnit(homeCoord, "capybara", p, 3, ignoreStackingLimit: true);
                    SpawnUnit(homeCoord, "capybara_trader", p, 1, ignoreStackingLimit: true);
                    break;

                case FactionId.GoatCabal:
                    // 4 Goats and a Summoning Circle; 1 Goat on Purgatory; 1 Gold; 3 Authority; the Grimoire shuffled
                    PlaceBuilding(homeCoord, BuildingType.SummoningCircle, p);
                    SpawnUnit(homeCoord, "goat", p, 4, ignoreStackingLimit: true);
                    p.GoatPurged = 1;
                    GainSpecificResourceFromDeck(p, ResourceType.Gold);
                    p.Authority = 3;
                    SetupGrimoire(p);
                    break;

                case FactionId.CarnivorousQueen:
                    // The Queen, 1 Chrysalis and 1 Larvae on a forest tile; 1 Egg Token on an adjacent forest tile
                    p.QueenStage = 1; p.QueenVoracity = QueenStartVoracity; p.QueenFeeding = 0;
                    PlaceBuilding(homeCoord, BuildingType.Chrysalis, p);
                    foreach (var q in SpawnUnit(homeCoord, "carnivorous_queen", p, 1, ignoreStackingLimit: true)) ApplyQueenStage(q, p, keepDamage: false);
                    SpawnUnit(homeCoord, "larvae", p, 1, ignoreStackingLimit: true);
                    if (picks.Count > 1) PlaceToken(picks[1], TokenType.Egg, p);
                    break;

                case FactionId.Cockatrice:
                    SpawnUnit(homeCoord, "cockatrice", p, 1, ignoreStackingLimit: true);
                    break;

                case FactionId.ShrewdNegotiators:
                    // the Mole and Shrew, 1 Black Market and 2 Thug Snatchlings on a forest tile with no enemy units
                    PlaceBuilding(homeCoord, BuildingType.BlackMarket, p);
                    SpawnUnit(homeCoord, "mole_and_shrew", p, 1, ignoreStackingLimit: true);
                    SpawnUnit(homeCoord, "thug", p, 2, ignoreStackingLimit: true);
                    break;

                case FactionId.ToadstoolApothecaries:
                    // 1 Garden and 3 Frogs on a forest tile with no enemy units
                    PlaceBuilding(homeCoord, BuildingType.Garden, p);
                    SpawnUnit(homeCoord, "frog", p, 3, ignoreStackingLimit: true);
                    SpawnUnit(homeCoord, "toad_alchemist", p, 1, ignoreStackingLimit: true);   // the Toad Herbalist
                    break;

                case FactionId.Kaiser:
                    // the Consul and 3 Legionaries, with a tier 1 Fortress if it is a free ruin (no Authority for it)
                    if (Board[homeCoord].EffectiveTerrain == TileTerrainType.Ruin && Board[homeCoord].Building == null)
                        PlaceBuilding(homeCoord, BuildingType.Fortress, p);
                    SpawnUnit(homeCoord, "kaiser_rolls", p, 1, ignoreStackingLimit: true);   // the Consul
                    SpawnUnit(homeCoord, "legionary", p, 3, ignoreStackingLimit: true);
                    break;

                case FactionId.GlacierKingdom:
                    // 2 Glacier Tiles next to each other, 2 Penguins on each, and an Igloo on the first
                    PlaceOverlayTile(homeCoord, FactionOverlayTileType.Glacier, p.PlayerIndex);
                    PlaceBuilding(homeCoord, BuildingType.Igloo, p);
                    SpawnUnit(homeCoord, "penguin", p, 2, ignoreStackingLimit: true);
                    if (picks.Count > 1)
                    {
                        PlaceOverlayTile(picks[1], FactionOverlayTileType.Glacier, p.PlayerIndex);
                        SpawnUnit(picks[1], "penguin", p, 2, ignoreStackingLimit: true);
                    }
                    break;

                case FactionId.BriaredFlower:
                    // Blooming Briar with 6 Thorns, 2 Thorned Saplings, and 1 Prickly Thicket on a forest tile with no enemy pieces within 4 tiles
                    PlaceBuilding(homeCoord, BuildingType.PricklyThicket, p);
                    foreach (var br in SpawnUnit(homeCoord, "blooming_briar", p, 1, ignoreStackingLimit: true)) br.Thorns = 6;
                    SpawnUnit(homeCoord, "thorned_seed", p, 2, ignoreStackingLimit: true);
                    break;
            }

            Log($"[Setup] {p.DisplayName} set up {p.Faction.Name} at {string.Join(", ", picks)}.");
        }

        /// <summary>
        /// Part 5 and Part 15 Faction 4: after every other player has finished setup, the Tanuki player places
        /// 12 Coin Tokens on 12 different forest tiles with no enemy units, each at least 2 tiles from every other coin.
        /// </summary>
        private void PlaceTanukiCoins()
        {
            foreach (var tanukiPlayer in Players.Where(pl => pl.Faction.Id == FactionId.TroubleMakingTanukis))
            {
                var coinCoords = new List<HexCoord>();
                foreach (var tile in Board.Values)
                {
                    if (coinCoords.Count >= 12) break;
                    bool hasEnemyUnits = tile.Units.Any(u => u.OwnerPlayerIndex != tanukiPlayer.PlayerIndex);
                    bool hasShrine = tile.Building != null && tile.Building.Type == BuildingType.Shrine;
                    if (tile.EffectiveTerrain == TileTerrainType.Forest && !hasEnemyUnits && !hasShrine && !NearGoatUnit(tanukiPlayer.PlayerIndex, tile.Coord))
                    {
                        if (coinCoords.All(c => HexCoord.Distance(c, tile.Coord) >= 2))
                        {
                            PlaceToken(tile.Coord, TokenType.Coin, tanukiPlayer);
                            coinCoords.Add(tile.Coord);
                        }
                    }
                }
                Log($"{tanukiPlayer.DisplayName} placed {coinCoords.Count} Coin Tokens across Forest tiles after all players completed setup.");
            }
        }

        /// <summary>A popup only the given seat should see (what they drew this Draw phase).</summary>
        public event Action<int, string, string> OnPrivateNotice;
        private int _drawSummarySeat = -1;
        private List<string> _drawStartHand = new List<string>();
        private List<ResourceType> _drawStartRes = new List<ResourceType>();

        /// <summary>Tells the turn player which relic cards and resources they gained during their Draw phase.</summary>
        private void AnnounceDrawPhaseGains(PlayerState p)
        {
            if (_drawSummarySeat != p.PlayerIndex) return;
            _drawSummarySeat = -1;
            var hand = new List<string>(_drawStartHand);
            var newRelics = new List<RelicCardDef>();
            foreach (var r in p.RelicHand) { if (!hand.Remove(r.Id)) newRelics.Add(r); }
            var res = new List<ResourceType>(_drawStartRes);
            var newRes = new List<ResourceType>();
            foreach (var r in p.ResourcePile) { if (!res.Remove(r)) newRes.Add(r); }

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("<b>Relic card drawn:</b>");
            if (newRelics.Count == 0) sb.AppendLine(" • none (the relic deck was empty)");
            foreach (var r in newRelics) sb.AppendLine($" • <b>{r.Name}</b> (cost {r.Cost})");
            sb.AppendLine();
            sb.AppendLine("<b>Resources gained:</b>");
            if (newRes.Count == 0) sb.AppendLine(" • none");
            foreach (var g in newRes.GroupBy(x => x).OrderBy(g => (int)g.Key)) sb.AppendLine($" • {g.Count()} {g.Key}");
            _privateNotices++;
            OnPrivateNotice?.Invoke(p.PlayerIndex, "Your Draw phase", sb.ToString().TrimEnd());
        }

        private void EnterExcavationPhase(PlayerState p)
        {
            if (WinnerPlayerIndex >= 0) return;   // the game ended during the Draw phase (a Grimoire card won it): stay at GameOver
            CurrentPhase = TurnPhase.ExcavationPhase;
            CollectQuarry(p);   // a ruin you quarried last turn and still hold pays 1 relic card

            // Platypus Papacy: Platy-Pope Return at the start of Excavation Phase (Part 15 Faction 3 Line 561)
            if (p.Faction.Id == FactionId.PlatypusPapacy)
            {
                bool popePresent = Board.Values.SelectMany(t => t.Units).Any(u => u.OwnerPlayerIndex == p.PlayerIndex && u.Definition.Id == "platy_pope");
                var citadelTile = Board.Values.FirstOrDefault(t => t.Building != null && t.Building.Type == BuildingType.TheCitadel && t.Building.OwnerPlayerIndex == p.PlayerIndex);
                if (!popePresent && citadelTile != null)
                {
                    SpawnUnit(citadelTile.Coord, "platy_pope", p, 1);
                    p.PlatyPopeOnBoard = true;
                    p.PlatyPopeLevel = p.PlatyPopeLevel == 0 ? 0 : 1;
                    p.PlatypusFaith = 0;
                    Log($"Platy-Pope Return! Platy-Pope returned at The Citadel ({citadelTile.Coord}) at Level {p.PlatyPopeLevel} with 0 Faith.");
                }
            }
        }

        public void BeginTurn(int playerIndex)
        {
            if (WinnerPlayerIndex >= 0) return;

            CurrentTurnPlayerIndex = playerIndex;
            var p = Players[CurrentTurnPlayerIndex];

            // Reset per-turn flags (All At Once has no Unearth: it counts as used)
            UsedUnearthThisTurn = AllAtOnce;
            UsedFactionCraftThisTurn = false;
            _taikoSeat = -1;   // a Taiko Drum never carries over to another turn
            UsedAssembleThisTurn = false;
            UsedDisassembleThisTurn = false;
            MainPhaseActionsRemaining = 3;
            ExtraBattleActions = 0;
            FreeMoveActions = 0;
            _harborExtraUsed = false;
            AbilityUses.Clear();
            _aaoRecruited = false;
            _aaoAbilitiesLeft = AaoAbilitiesPerTurn;
            _aaoUsedAbilities.Clear();
            foreach (var qp in Players.Where(x => x.Faction != null && x.Faction.Id == FactionId.CarnivorousQueen)) qp.QueenCarapaceUsed = false;
            GlacierStartOfTurn(p);
            QueenStartOfTurn(p);
            KaiserStartOfTurn(p);
            ToadStartOfTurn(p);
            NegotiatorStartOfTurn(p);
            if (WinnerPlayerIndex >= 0) { OnStateChanged?.Invoke(); return; }   // Debt Collected can win the game here
            CurlyTailRetreatReturn(p);
            TidyChrysalides();
            p.CurlyTailWonBattleThisTurn = false;
            p.ThistleBarrageUsesThisTurn = 0;
            p.TraderUsedPeddlingThisTurn = false;

            // Crusade: "for your next 2 turns" (Part 15 Faction 3)
            p.CrusadeActive = p.CrusadeTurnsRemaining > 0;
            if (p.CrusadeActive)
            {
                p.CrusadeTurnsRemaining--;
                Log($"{p.DisplayName} is on Crusade this turn ({p.CrusadeTurnsRemaining} Crusade turn(s) left after this one).");
            }

            foreach (var tile in Board.Values)
            {
                tile.LootedThisTurn = false;
                foreach (var u in tile.Units)
                {
                    if (u.OwnerPlayerIndex != playerIndex) continue;
                    u.CleansedThisTurn = false;
                    if (u.ClayEdictTurns > 0) u.ClayEdictTurns--;
                    if (u.TrapLeafTurnsRemaining > 0)
                    {
                        u.TrapLeafTurnsRemaining--;   // Trap Leaf: still stuck during this, their next turn
                        u.CannotMoveThisTurn = true;
                        u.IsTrapped = true;
                    }
                    else
                    {
                        u.CannotMoveThisTurn = false;
                        u.IsTrapped = u.Definition.Id == "chrysalis";   // the Chrysalis never moves or is moved
                    }
                    u.HasMovedThisTurn = false;
                }
            }

            // 1. Draw Phase (Part 6). Prophetic Vision happens first, before the normal draw.
            CurrentPhase = TurnPhase.DrawPhase;
            _drawSummarySeat = p.PlayerIndex;
            _drawStartHand = p.RelicHand.Select(r => r.Id).ToList();
            _drawStartRes = new List<ResourceType>(p.ResourcePile);
            Log($"{p.DisplayName} began turn {TurnNumber} (1. Draw Phase).");
            GoatStartOfDrawPhase(p);
            CockatriceDrawPhase(p);
            ToadStartOfDrawPhase(p);
            if (p.Faction.Id == FactionId.FirestartingSquirrels) MeltGlaciersNearFire(p);
            if (!OfferPropheticVision(p))
                FinishDrawPhaseDraw(p);
            OnStateChanged?.Invoke();
        }

        /// <summary>The normal Draw phase draw. The phase stays open only if the player has Draw-phase abilities to use.</summary>
        private void FinishDrawPhaseDraw(PlayerState p)
        {
            if (AllAtOnce) { AaoStartExcavation(p); return; }   // All At Once: loot, then pick 1 of 3 (see AllAtOnce.cs)
            var drawn = DrawRelicCard();
            if (drawn != null)
            {
                p.RelicHand.Add(drawn);
                Log($"{p.DisplayName} drew '{drawn.Name}'.");
            }
            // Goat Cabal, Secrets of the Ancients: after drawing, read the top Grimoire card (mandatory)
            if (p.Faction.Id == FactionId.GoatCabal) MillGrimoire(p, 1);
            if (WinnerPlayerIndex >= 0) return;
            if (PendingChoice != null) return;   // a Grimoire choice: the Draw phase continues after it
            if (!HasDrawPhaseOptions(p))
                EnterExcavationPhase(p);
        }

        /// <summary>
        /// Ends every phase left in this turn, one after another, as if End Phase were pressed each time. Stops early when
        /// a choice or a battle needs an answer (the player answers it, then can end the turn again).
        /// </summary>
        public void EndTurn()
        {
            int turn = TurnNumber, seat = CurrentTurnPlayerIndex;
            for (int guard = 0; guard < 8; guard++)
            {
                if (CurrentPhase == TurnPhase.GameOver || PendingBattle != null || PendingChoice != null || TurnNumber != turn) return;
                if (AllAtOnce && CurrentTurnPlayerIndex != seat) return;   // All At Once: the go moved to another player
                var before = CurrentPhase;
                AdvancePhase();
                if (CurrentPhase == before && TurnNumber == turn && PendingChoice == null && PendingBattle == null) return;   // nothing moved on
            }
        }

        public void AdvancePhase()
        {
            if (CurrentPhase == TurnPhase.GameOver) return;
            if (PendingBattle != null) return; // finish the battle first
            if (PendingChoice != null) return; // answer the choice first

            var p = Players[CurrentTurnPlayerIndex];
            if (CurrentPhase == TurnPhase.DrawPhase)
            {
                EnterExcavationPhase(p);
            }
            else if (CurrentPhase == TurnPhase.ExcavationPhase)
            {
                KaiserEndOfExcavation(p);
                CurrentPhase = TurnPhase.MainPhase;
                MainPhaseActionsRemaining = MainActionsPerTurn;
                if (p.LoseMainActionNextTurn)
                {
                    p.LoseMainActionNextTurn = false;
                    MainPhaseActionsRemaining = MainActionsPerTurn - 1;
                    Log($"{p.DisplayName} has only {MainPhaseActionsRemaining} Main phase actions (Unbound Horned Beast).");
                }

                // Horde of Millions: Prolific Creatures triggers at start of the NEXT player's Main Phase (Part 15 Faction 2 Line 484)
                int prevPlayerIndex = (CurrentTurnPlayerIndex - 1 + Players.Count) % Players.Count;
                var prevPlayer = Players[prevPlayerIndex];
                if (prevPlayer.Faction.Id == FactionId.HordeOfTheMillions)
                {
                    var spawnedAt = new List<HexCoord>();
                    foreach (var tile in Board.Values)
                    {
                        int mCount = tile.Units.Count(u => u.Faction == FactionId.HordeOfTheMillions);
                        bool hasEnemy = tile.Units.Any(u => u.Faction != FactionId.HordeOfTheMillions) ||
                                        (tile.Building != null && tile.Building.Faction != FactionId.HordeOfTheMillions) ||
                                        tile.Tokens.Any(tk => tk.Faction != FactionId.HordeOfTheMillions);
                        if (mCount >= 1 && mCount < 3 && hasEnemy)
                        {
                            SpawnUnit(tile.Coord, "millions", prevPlayer, 1);
                            Log($"Prolific Creatures spawned 1 Millions at {tile.Coord}.");
                            spawnedAt.Add(tile.Coord);
                        }
                    }
                    if (spawnedAt.Count > 0)
                        Reaction(prevPlayer, "Prolific Creatures (Millions)", $"At the start of {p.DisplayName}'s Main phase, 1 Millions was added to every tile with a Millions and an enemy piece (fewer than 3 Millions): {string.Join(", ", spawnedAt)}.");
                }

                Log($"{p.DisplayName} entered 3. Main Phase ({MainPhaseActionsRemaining} Actions remaining).");
                if (AaoAfterEnteringMain()) { OnStateChanged?.Invoke(); return; }
            }
            else if (CurrentPhase == TurnPhase.MainPhase)
            {
                if (AaoPass()) return;   // All At Once: End phase in the Maneuver step means pass for the round
                // Curly Tail's meters resolve at the END OF YOUR MAIN PHASE in exact order (Part 15 Faction 1 Line 394):
                // 1. Raise Thirst for Glory by 1. 2. Pay current Hunger level effect. 3. Raise Hunger by 1.
                if (p.Faction.Id == FactionId.CurlyTail && !ResolveCurlyTailEndOfMainPhaseMeters(p))
                {
                    OnStateChanged?.Invoke();   // the End phase starts once Curly Tail's meal is chosen (see "hunger_pay")
                    return;
                }

                ExecuteEndPhase();
            }

            OnStateChanged?.Invoke();
        }

        /// <summary>
        /// Curly Tail's meters at the end of the Main phase: 1. Thirst +1, 2. pay Hunger, 3. Hunger +1.
        /// Returns false when the player has to choose which resources Curly Tail eats (the End phase waits for that choice).
        /// </summary>
        /// <summary>What Curly Tail eats at each Hunger level: 0, 1, 1, 2 and 2 resources.</summary>
        public static int HungerResources(int level) => level <= 0 ? 0 : level <= 2 ? 1 : 2;

        private bool ResolveCurlyTailEndOfMainPhaseMeters(PlayerState p)
        {
            // 1. Raise Thirst for Glory by 1
            p.CurlyTailThirstForGlory = Mathf.Min(4, p.CurlyTailThirstForGlory + 1);

            // 2. Pay the effect of your current Hunger level
            if (p.CurlyTailHunger == 0)
            {
                Log($"{p.DisplayName}'s Hunger is at Level 0: Curly Tail eats nothing.");
                FinishCurlyTailHunger(p, true);
                return true;
            }
            int resNeeded = HungerResources(p.CurlyTailHunger);
            bool paidFully = p.SpendableCount >= resNeeded;
            int resPay = Mathf.Min(resNeeded, p.SpendableCount);   // pay what you can
            if (resPay == 0)
            {
                FinishCurlyTailHunger(p, paidFully);
                return true;
            }
            // The player chooses which resources Curly Tail eats
            var c = NewChoice("hunger_pay", p.PlayerIndex, "Curly Tail is hungry",
                (resPay == 1 ? $"Hunger Level {p.CurlyTailHunger}: choose 1 resource for Curly Tail to eat."
                             : $"Hunger Level {p.CurlyTailHunger}: choose resource 1 of {resPay} for Curly Tail to eat.") +
                (paidFully ? "" : " You can't pay all of it, so you will also lose 2 Momentum and 2 Thirst for Glory, and Hunger drops to 0."));
            AddResourceOptions(c, p);
            c.Number = resPay;
            c.Flag = paidFully;
            return false;
        }

        /// <summary>Hunger is paid (or not): apply the penalty if needed, then raise Hunger by 1.</summary>
        private void FinishCurlyTailHunger(PlayerState p, bool paidFully)
        {
            if (!paidFully)
            {
                p.CurlyTailMomentum = Mathf.Max(0, p.CurlyTailMomentum - 2);
                SyncMomentumHp(p);
                p.CurlyTailThirstForGlory = Mathf.Max(0, p.CurlyTailThirstForGlory - 2);
                Log($"{p.DisplayName} could not pay Hunger Level {p.CurlyTailHunger} -> Lost 2 Momentum and 2 Thirst for Glory, and Hunger drops to 0.");
                p.CurlyTailHunger = 0;   // he ate what there was: Hunger resets instead of rising
                return;
            }
            // 3. Raise Hunger by 1
            p.CurlyTailHunger = Mathf.Min(4, p.CurlyTailHunger + 1);
        }

        private void ExecuteEndPhase()
        {
            CurrentPhase = TurnPhase.EndPhase;
            Log($"{Players[CurrentTurnPlayerIndex].DisplayName} entered 4. End Phase.");
            _endPhaseLogMark = _logTotal;
            _endPhaseIgniteAsked = false;
            _endPhaseFiresResolved = false;
            _hordeUpkeepLeft = -1;
            _gluttonyLureAsked = false;
            _endPhaseEffectsDone = false;
            _bindingsHandled.Clear();
            _bindingsGiveUp = false;
            _appeaseAsked.Clear();
            _quarryAsked = false;
            ContinueEndPhase();
        }

        /// <summary>The End phase, resumable after the Squirrels' Ignite choice.</summary>
        private void ContinueEndPhase()
        {
            var p = Players[CurrentTurnPlayerIndex];
            if (_endPhaseEffectsDone) { FinishEndPhase(p); return; }   // resuming after a hand-limit discard
            if (AskQuarry(p)) return;   // Quarry (free, every faction): asked first, then the End phase carries on
            bool resumingAfterIgnite = _endPhaseIgniteAsked;

            // Step 1: Resolve "start of your end phase" effects (Part 6 Line 152)
            if (p.Faction.Id == FactionId.HordeOfTheMillions && !resumingAfterIgnite)
            {
                // Burrow Effect (start of your End phase): gain 1 Authority for every 2 Burrows on the board
                int burrows = Board.Values.Count(t => t.Building != null && t.Building.Type == BuildingType.Burrow && t.Building.OwnerPlayerIndex == p.PlayerIndex);
                if (burrows >= 2)
                    AwardAuthority(p.PlayerIndex, burrows / 2, $"Burrow Effect: the Horde has {burrows} Burrows on the board, and every 2 Burrows give 1 Authority at the start of its End phase");
                else
                    Log($"Burrow Effect: {p.DisplayName} has {burrows} Burrow{(burrows == 1 ? "" : "s")} on the board (2 are needed for 1 Authority), so nothing was scored.");
            }

            // Step 2: Resolve other "during your end phase" effects (Part 6 Line 153)
            switch (p.Faction.Id)
            {
                case FactionId.CurlyTail:
                    break;   // Momentum Level 0 has no effect

                case FactionId.HordeOfTheMillions:
                    // Burrow Upkeep: discard 1 Wood or Stone (the player's choice) for every 2 Burrows; remove 2 Burrows for each unpaid one
                    var burrowTiles = Board.Values.Where(t => t.Building != null && t.Building.Type == BuildingType.Burrow && t.Building.OwnerPlayerIndex == p.PlayerIndex).ToList();
                    if (_hordeUpkeepLeft < 0) _hordeUpkeepLeft = burrowTiles.Count / 2;
                    while (_hordeUpkeepLeft > 0)
                    {
                        bool hasWood = p.ResourcePile.Contains(ResourceType.Wood), hasStone = p.ResourcePile.Contains(ResourceType.Stone);
                        if (hasWood && hasStone)
                        {
                            _endPhaseIgniteAsked = true;   // on resuming, don't pay out the Burrow Effect a second time
                            var uc = NewChoice("horde_upkeep", p.PlayerIndex, "Burrow Upkeep",
                                $"Pay 1 of the {_hordeUpkeepLeft} Burrow Upkeep: discard 1 Wood or 1 Stone.");
                            AddOption(uc, "Discard 1 Wood", true);
                            AddOption(uc, "Discard 1 Stone", true);
                            uc.CanSkip = false;
                            OnStateChanged?.Invoke();
                            return;
                        }
                        _hordeUpkeepLeft--;
                        if (hasWood) { RemoveResources(p, ResourceType.Wood, 1); Log($"Burrow Upkeep: {p.DisplayName} paid 1 Wood."); }
                        else if (hasStone) { RemoveResources(p, ResourceType.Stone, 1); Log($"Burrow Upkeep: {p.DisplayName} paid 1 Stone."); }
                        else
                        {
                            for (int rem = 0; rem < 2 && burrowTiles.Count > 0; rem++)
                            {
                                burrowTiles[0].Building = null;
                                burrowTiles.RemoveAt(0);
                            }
                            Log($"{p.DisplayName} could not pay 1 Wood or 1 Stone Burrow Upkeep -> Removed 2 Burrows.");
                        }
                    }
                    // Gluttony's Lure: once per turn, a Gluttony Token pulls 1 enemy unit in from next door; it must fight
                    if (!_gluttonyLureAsked)
                    {
                        _gluttonyLureAsked = true;
                        _lureOptions = GluttonyLureOptions(p);
                        if (_lureOptions.Count > 0)
                        {
                            _endPhaseIgniteAsked = true;   // on resuming, don't pay out the Burrow Effect a second time
                            var lc = NewChoice("gluttony_lure", p.PlayerIndex, "Gluttony's Lure",
                                "Once per turn: a Gluttony Token lures 1 enemy unit from an adjacent tile onto its tile. That unit then fights your Millions there in a free battle (only that unit attacks).");
                            foreach (var o in _lureOptions)
                                AddOption(lc, $"Lure {Players[o.Unit.OwnerPlayerIndex].DisplayName}'s {o.Unit.Definition.Name} from {o.From.Coord} to {o.To.Coord}");
                            AddOption(lc, "Don't lure anyone this turn");
                            lc.CanSkip = false;
                            OnStateChanged?.Invoke();
                            return;
                        }
                    }
                    // Out of Hibernation: at each Burrow tile with < 3 Millions, place 1 Millions (Line 483)
                    foreach (var bt in Board.Values.Where(t => t.Building != null && t.Building.Type == BuildingType.Burrow && t.Building.OwnerPlayerIndex == p.PlayerIndex))
                    {
                        if (bt.Units.Count(u => u.OwnerPlayerIndex == p.PlayerIndex) < 3)
                        {
                            SpawnUnit(bt.Coord, "millions", p, 1);
                            Log($"Out of Hibernation: 1 Millions came out of the Burrow at {bt.Coord}.");
                        }
                    }
                    // On the Search for Food: +1 Authority per 3 Millions on tiles with enemy pieces (max 1/turn) (Line 485)
                    int foodAuth = 0, foodTiles = 0, foodMillions = 0;
                    foreach (var tile in Board.Values)
                    {
                        int mHere = tile.Units.Count(u => u.OwnerPlayerIndex == p.PlayerIndex);
                        bool enemyHere = tile.Units.Any(u => u.OwnerPlayerIndex != p.PlayerIndex) ||
                                         (tile.Building != null && tile.Building.OwnerPlayerIndex != p.PlayerIndex) ||
                                         tile.Tokens.Any(tk => tk.OwnerPlayerIndex != p.PlayerIndex);
                        if (enemyHere && mHere >= 3)
                        { foodAuth += (mHere / 3); foodTiles++; foodMillions += mHere; }
                    }
                    if (foodAuth > 0)
                        AwardAuthority(p.PlayerIndex, Mathf.Min(1, foodAuth),
                            $"On the Search for Food: {foodMillions} Millions share {foodTiles} tile(s) with other factions' pieces, and every 3 Millions on such a tile give 1 Authority (at most 1 a turn)");
                    else
                        Log("On the Search for Food: no tile has 3 or more Millions together with another faction's pieces, so nothing was scored.");
                    break;

                case FactionId.PlatypusPapacy:
                    int holyRelics = Board.Values.Sum(t => t.Tokens.Count(tk => tk.Type == TokenType.HolyRelic && tk.OwnerPlayerIndex == p.PlayerIndex));
                    int faithBefore = p.PlatypusFaith;
                    p.PlatypusFaith = Mathf.Min(5, p.PlatypusFaith + holyRelics);
                    if (holyRelics > 0)
                        Log($"Holy Relics: {p.DisplayName}'s {holyRelics} Holy Relic token(s) gave {p.PlatypusFaith - faithBefore} Faith (now {p.PlatypusFaith} of 5).");
                    else
                        Log("Holy Relics: no Holy Relic Tokens on the board, so no Faith was gained.");
                    break;

                case FactionId.Necromouser:
                    // Undead Shackles: 1 Authority with 2 or more Dead in the Cauldron (never more, since 0.8.22)
                    int shackleAuth = p.NecromouserCauldronDeadCount >= 2 ? 1 : 0;
                    if (shackleAuth > 0) AwardAuthority(p.PlayerIndex, shackleAuth, $"Undead Shackles: {p.NecromouserCauldronDeadCount} Dead in the Cauldron (2 or more: 1 Authority)");
                    else Log($"Undead Shackles: the Cauldron holds {p.NecromouserCauldronDeadCount} Dead (2 are needed for 1 Authority), so nothing was scored.");
                    break;

                case FactionId.FirestartingSquirrels:
                {
                    // (Ignite was removed: Fire Tiles spread on their own every End phase.)
                    int fires = Board.Values.Count(t => t.Overlay == FactionOverlayTileType.Fire && t.OverlayOwnerPlayerIndex == p.PlayerIndex);
                    if (!_endPhaseFiresResolved)
                    {
                    _endPhaseFiresResolved = true;
                    int totalBefore = _logTotal;
                    ResolveSquirrelsFireTilesEndPhase(p);
                    if (fires > 0)
                    {
                        int added = Mathf.Min(GameLog.Count, _logTotal - totalBefore);
                        var lines = GameLog.Skip(GameLog.Count - added).Select(l => " • " + System.Text.RegularExpressions.Regex.Replace(l, @"^\[T\d+\] ", ""));
                        Announce($"{p.DisplayName}'s {fires} Fire Tile(s) burn",
                            "Each Fire Tile resolves in order: 1. Squirrels on it clear out for Charcoal. 2. One building or token burns. " +
                            "3. Enemy units are driven to an adjacent tile (forest costs 1 HP). 4. The fire spreads to a random adjacent tile. 5. The top resource burns (Gold gives 1 Authority). " +
                            "A Fire Tile that has now burned in 2 of your End phases burns out and leaves the board.\n\n" +
                            "What happened at each Fire Tile is listed in the End phase popup that follows.");
                    }
                    }
                }
                    break;

                case FactionId.CapybaraCaravan:
                    int guestOwners = Players.Count(pl => Board.Values.SelectMany(t => t.Units).Any(u => u.OwnerPlayerIndex == pl.PlayerIndex && u.IsGuest));
                    // capped at 1 Authority per turn however many players have a Guest
                    if (guestOwners > 0) AwardAuthority(p.PlayerIndex, 1, $"Customary Greeting: {guestOwners} player(s) have a Guest unit (1 Authority per turn)");
                    else Log("Customary Greeting: no player has a Guest unit, so nothing was scored.");
                    break;

                case FactionId.GoatCabal:
                    if (ResolveDemonBindings(p)) { OnStateChanged?.Invoke(); return; }   // paused for a binding choice
                    break;

                case FactionId.CarnivorousQueen:
                    QueenEndPhase(p);
                    break;

                case FactionId.GlacierKingdom:
                    GlacierEndPhase(p);
                    break;

                case FactionId.Cockatrice:
                    ClearCockatriceTargets();
                    break;
                case FactionId.Kaiser:
                    KaiserEndPhase(p);
                    break;

                // (Briared Flower: Pollination was removed in 0.8.22)
            }

            // Horde of Millions Forage Trait (Part 15 Faction 2 Line 489):
            // During each OTHER player's End phase, if that player has 1+ units on a tile with a Millions unit, they draw at most 1 Forage card. The Horde player never draws Forage cards.
            if (p.Faction.Id != FactionId.HordeOfTheMillions)
            {
                bool sharesTileWithMillions = Board.Values.Any(t =>
                    t.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex) &&
                    t.Units.Any(u => u.Faction == FactionId.HordeOfTheMillions));
                if (sharesTileWithMillions)
                {
                    DrawAndResolveForageCard(p, $"{p.DisplayName} ended their turn with units on a tile with a Millions unit.");
                }
            }

            // Capybara Caravan: the Trader's stall refills (Guests no longer draw a resource)
            RefillTradedGoodsStall();

            if (CurrentPhase == TurnPhase.GameOver) return;
            _endPhaseEffectsDone = true;
            FinishEndPhase(p);
        }

        /// <summary>Relic cards a player may hold at the end of their turn, crafted and uncrafted together.</summary>
        public const int RelicHandLimit = 6;
        private bool _endPhaseEffectsDone;

        /// <summary>Total relic cards held: the hand plus crafted cards.</summary>
        public static int RelicCardsHeld(PlayerState p) => p.RelicHand.Count + p.TableRelics.Count + p.Potions.Count;

        /// <summary>The crafted cards Ceremonial Bow and Arrow can shoot: facedown Table relics, then crafted Acorn
        /// Firestarters, then bought Traded Goods (in that order, for the target index).</summary>
        public static int BowTargetCount(PlayerState p) => p.TableRelics.Count + p.SquirrelsCraftedFirestarters + p.PurchasedTradedGoods.Count;
        public static string BowTargetName(PlayerState p, int i) =>
            i < p.TableRelics.Count ? $"facedown card #{i + 1}" :
            i < p.TableRelics.Count + p.SquirrelsCraftedFirestarters ? "crafted Acorn Firestarter" :
            p.PurchasedTradedGoods[i - p.TableRelics.Count - p.SquirrelsCraftedFirestarters].Title;

        /// <summary>The most resources a player can hold at any moment: 6 (the Necromouser's Hoarder keeps 8, the Goat Cabal's Kleptomancy 10 Gold and 6 others).</summary>
        public static int ResourceCap(PlayerState p) => p.Faction != null && p.Faction.Id == FactionId.Necromouser ? 8 : 6;

        /// <summary>Resource cap: cards over the limit go back to the resource deck, newest first.</summary>
        public void EnforceResourceCap(PlayerState p)
        {
            if (p == null || p.Faction == null) return;
            if (p.Faction.Id == FactionId.GoatCabal)
            {
                // Kleptomancy: keep up to 10 Gold and 6 other resources
                while (p.ResourcePile.Count(r => r == ResourceType.Gold) > 10) { Log($"Kleptomancy limit: {p.DisplayName} returned 1 Gold to the resource deck."); ReturnResourceToDeck(p.ResourcePile, p.ResourcePile.LastIndexOf(ResourceType.Gold)); }
                while (p.ResourcePile.Count(r => r != ResourceType.Gold) > 6) { Log($"Resource limit: {p.DisplayName} returned 1 {p.ResourcePile[p.ResourcePile.FindLastIndex(r => r != ResourceType.Gold)]} to the resource deck."); ReturnResourceToDeck(p.ResourcePile, p.ResourcePile.FindLastIndex(r => r != ResourceType.Gold)); }
                return;
            }
            int max = ResourceCap(p);
            while (p.ResourcePile.Count > max)
            {
                Log($"Resource limit ({max}): {p.DisplayName} returned 1 {p.ResourcePile[p.ResourcePile.Count - 1]} to the resource deck.");
                ReturnResourceToDeck(p.ResourcePile, p.ResourcePile.Count - 1);
            }
        }

        /// <summary>The kinds of resource the player could discard to get down to their limit (empty when within it).</summary>
        public List<ResourceType> ResourceTypesOverLimit(PlayerState p)
        {
            var list = new List<ResourceType>();
            if (p?.Faction == null) return list;
            if (p.Faction.Id == FactionId.GoatCabal)
            {
                if (p.ResourcePile.Count(r => r == ResourceType.Gold) > 10) { list.Add(ResourceType.Gold); return list; }
                if (p.ResourcePile.Count(r => r != ResourceType.Gold) > 6)
                    list.AddRange(p.ResourcePile.Where(r => r != ResourceType.Gold).Distinct().OrderBy(r => r));
                return list;
            }
            if (p.ResourcePile.Count > ResourceCap(p)) list.AddRange(p.ResourcePile.Distinct().OrderBy(r => r));
            return list;
        }

        /// <summary>Applies the resource cap to every player (after each action).</summary>
        public void EnforceResourceCaps()
        {
            foreach (var p in Players) EnforceResourceCap(p);
        }

        /// <summary>The End phase after its effects: hand limits, refilling the Excavation Area, and passing the turn.</summary>
        private void FinishEndPhase(PlayerState p)
        {
            // Step 3: the resource limit and 6 relic cards. You can go over either during a turn; at the end of your
            // own turn you choose what to discard, one card at a time.
            var overTypes = ResourceTypesOverLimit(p);
            if (overTypes.Count > 0)
            {
                int max = ResourceCap(p);
                bool goatGold = p.Faction.Id == FactionId.GoatCabal && p.ResourcePile.Count(r => r == ResourceType.Gold) > 10;
                var rc = NewChoice("resource_limit", p.PlayerIndex, $"Resource limit: {(goatGold ? "10 Gold" : max.ToString())}",
                    goatGold ? $"You hold {p.ResourcePile.Count(r => r == ResourceType.Gold)} Gold. Kleptomancy keeps 10. Discard 1 Gold."
                             : $"You hold {(p.Faction.Id == FactionId.GoatCabal ? p.ResourcePile.Count(r => r != ResourceType.Gold) : p.ResourcePile.Count)} resources and can keep {max}. Pick one to put back in the resource deck.");
                foreach (var t in overTypes) { AddOption(rc, $"Discard 1 {t} (you have {p.ResourcePile.Count(r => r == t)})", true); rc.Resources.Add(t); }
                rc.CanSkip = false;
                OnStateChanged?.Invoke();
                return;
            }
            if (RelicCardsHeld(p) > RelicHandLimit)
            {
                // The player picks which card goes, crafted or not, one at a time
                int over = RelicCardsHeld(p) - RelicHandLimit;
                var hc = NewChoice("hand_limit", p.PlayerIndex, "Hand limit: 6 relic cards",
                    $"You hold {RelicCardsHeld(p)} relic cards (crafted and uncrafted together). Discard {over} so you end your turn with 6. Pick one to discard.");
                foreach (var card in p.RelicHand) AddOption(hc, $"Discard {card.Name} (uncrafted, in hand)", true);
                foreach (var card in p.TableRelics) AddOption(hc, $"Discard {card.Name} (crafted)", true);
                foreach (var k in p.Potions) AddOption(hc, $"Discard a {PotionName(k)} (potion)", true);
                hc.CanSkip = false;
                OnStateChanged?.Invoke();
                return;
            }

            // Step 4: Refill the Excavation Area to 5 faceup cards (Part 6 Line 155)
            int before = ExcavationArea.Count;
            RefillExcavationArea();
            if (ExcavationArea.Count > before)
                Log($"Excavation Area refilled: {string.Join(", ", ExcavationArea.Skip(before).Select(c => c.Name))} turned faceup.");

            // Subservience restrictions last for the restricted player's next two turns
            if (p.SubservienceTurnsLeft > 0) p.SubservienceTurnsLeft--;

            // Every End phase gets a popup listing what happened, mandatory effects included
            AnnounceEndPhase(p);

            if (AllAtOnce) { AaoAfterEndPhase(); return; }

            // Advance to next player clockwise
            int nextPlayer = (CurrentTurnPlayerIndex + 1) % Players.Count;
            TurnNumber++;
            if (nextPlayer == FirstPlayerIndex)
            {
                RoundNumber++;
                RotAwayExcavation();
            }
            BeginTurn(nextPlayer);
        }

        /// <summary>The Squirrels' Draw phase: every Glacier Tile next to one of their Fire Tiles melts back into the tile it was before.</summary>
        private void MeltGlaciersNearFire(PlayerState squirrels)
        {
            var melt = Board.Values.Where(t => t.Overlay == FactionOverlayTileType.Glacier &&
                                               Neighbors(t).Any(n => n.Overlay == FactionOverlayTileType.Fire && n.OverlayOwnerPlayerIndex == squirrels.PlayerIndex)).ToList();
            foreach (var t in melt)
            {
                t.Overlay = FactionOverlayTileType.None;
                t.OverlayOwnerPlayerIndex = -1;
                Log($"The fire melted the Glacier Tile at {t.Coord}; it is a {t.EffectiveTerrain} tile again.");
            }
            if (melt.Count > 0)
                Announce("Thaw (Firestarting Squirrels)", $"{melt.Count} Glacier Tile(s) next to {squirrels.DisplayName}'s Fire Tiles melted at the start of their Draw phase and turned back into the tiles they were.");
        }

        private void ResolveSquirrelsFireTilesEndPhase(PlayerState squirrelPlayer)
        {
            // Part 15 Faction 6: resolve each Fire Tile one at a time, steps 1-5 in order.
            int me = squirrelPlayer.PlayerIndex;
            int totalEnemyDamageDealt = 0;
            int totalEnemiesDrivenOut = 0;
            var damagedThisEndPhase = new HashSet<string>();   // end phase damage cap: 1 HP per unit (Oil Token extra excepted)
            var drivenOutThisEndPhase = new HashSet<string>(); // a unit is driven out at most once per end phase
            var fireTiles = Board.Values.Where(t => t.Overlay == FactionOverlayTileType.Fire && t.OverlayOwnerPlayerIndex == me).ToList();

            Func<UnitInstance, HexTileState, bool> Protected = (u, at) =>
                u.Definition.Id == "pyromaniac" ||                                         // Affinity
                (u.Faction == FactionId.FirestartingSquirrels && at.Building != null && at.Building.Type == BuildingType.Bunker);

            // Deals 1 HP from the resolution, respecting the cap (1 per unit per End phase); returns true if dealt
            Func<UnitInstance, HexTileState, bool> Burn = (u, at) =>
            {
                if (Protected(u, at)) return false;
                int dmg = 0;
                if (!damagedThisEndPhase.Contains(u.InstanceId)) { dmg++; damagedThisEndPhase.Add(u.InstanceId); }
                if (dmg == 0) return false;
                u.CurrentHP -= dmg;
                if (u.OwnerPlayerIndex != me) totalEnemyDamageDealt += dmg;
                if (u.CurrentHP <= 0) RemoveUnitFromBoard(at, u, u.OwnerPlayerIndex == me ? -1 : me);
                return true;
            };

            foreach (var ft in fireTiles)
            {
                if (ft.Overlay != FactionOverlayTileType.Fire) continue; // put out earlier this phase
                BeginRemovalEvent();

                // 1. Clear Squirrels: return your Squirrels here to supply for 1 Charcoal each (Bunker squirrels are untouched)
                foreach (var sq in ft.Units.Where(u => u.OwnerPlayerIndex == me && u.Definition.Id == "squirrel" && !Protected(u, ft)).ToList())
                {
                    ft.Units.Remove(sq);
                    GainCharcoal(squirrelPlayer);
                }

                // 2. Burn structures: remove 1 building or token (never Oil Tokens, never Coins); doubles burn every one on every Fire Tile
                if (ft.Building != null && !(ft.Building.Type == BuildingType.Bunker && ft.Building.OwnerPlayerIndex == me))
                {
                    if (ft.Building.OwnerPlayerIndex != me) NoteBuildingDestroyed(ft);   // a round 1 loss is rebuilt
                    ft.Building = null;
                }
                else
                {
                    var tk = ft.Tokens.FirstOrDefault(k => k.Type != TokenType.Oil && k.Type != TokenType.Coin && k.OwnerPlayerIndex != me);
                    if (tk != null) ft.Tokens.Remove(tk);
                }

                // 3. Drive out enemies: each goes to an adjacent tile (the game picks the least harmful: no Fire, then a
                //    stream). A unit that ends on a Fire Tile, a forest tile or a ruin tile takes 1 HP (cap applies);
                //    a stream that isn't on fire is safe.
                Func<HexTileState, bool> hurts = at => at.Overlay == FactionOverlayTileType.Fire || at.EffectiveTerrain != TileTerrainType.Stream;
                foreach (var enemy in ft.Units.Where(u => u.OwnerPlayerIndex != me).ToList())
                {
                    if (drivenOutThisEndPhase.Contains(enemy.InstanceId) || Protected(enemy, ft) || !CanBeMovedByEnemyEffect(enemy))
                    {
                        // already driven out once (or can't be moved): it ends on this Fire Tile
                        Burn(enemy, ft);
                        continue;
                    }
                    var dest = Neighbors(ft).Where(n => CanAddUnitToTile(n, enemy.OwnerPlayerIndex) &&
                                                        !(IsPlant(enemy) && !IsBriarGround(n)))
                        .OrderBy(n => n.Overlay == FactionOverlayTileType.Fire ? 1 : 0)
                        .ThenBy(n => n.EffectiveTerrain == TileTerrainType.Stream ? 0 : 1)
                        .FirstOrDefault();
                    if (dest == null) { Burn(enemy, ft); continue; } // no legal tile: it stays on the Fire Tile (Part 10)
                    RelocateUnits(ft, dest, new List<UnitInstance> { enemy });
                    drivenOutThisEndPhase.Add(enemy.InstanceId);
                    totalEnemiesDrivenOut++;
                    if (hurts(dest) && dest.Units.Contains(enemy)) Burn(enemy, dest);
                }

                // 4. Spread: once in its life, a Fire Tile spreads to a random adjacent tile that can take one, dealing 1 HP to every unit there
                if (!ft.FireSpread && FireTilesLeft(squirrelPlayer) > 0)
                {
                    var options = Neighbors(ft).Where(CanTakeFireTile).OrderBy(t => t.Coord.q).ThenBy(t => t.Coord.r).ToList();
                    if (options.Count > 0)
                    {
                        var spread = options[_rng.Next(options.Count)];
                        PlaceFireTile(spread, me);
                        ft.FireSpread = true;
                        Log($"The fire spread from {ft.Coord} to {spread.Coord}!");
                        foreach (var u in spread.Units.ToList()) Burn(u, spread);
                    }
                    else Log($"The fire at {ft.Coord} had nowhere to spread.");
                }

                // 5. Burn the Deck: burn the top resource; Gold gains 1 Authority
                if (ResourceDeck.Count > 0)
                {
                    var burned = DrawRandomResourceCard();
                    BurnedResources.Add(burned);
                    Log($"The Fire Tile at {ft.Coord} burned 1 {burned} from the top of the resource deck.");
                    if (burned == ResourceType.Gold)
                        AwardAuthority(me, 1, "Burned Gold from the resource deck");
                }

                // 6. Burn out: a Fire Tile leaves the board after it has burned in 2 End phases
                if (ft.Overlay == FactionOverlayTileType.Fire)
                {
                    ft.FireBurns++;
                    if (ft.FireBurns >= 2)
                    {
                        RemoveFireTile(ft);
                        Log($"The Fire Tile at {ft.Coord} burned out after 2 rounds and left the board.");
                    }
                }
            }

            // Flames of War: 1 Authority per 1 HP dealt to enemies and per 2 enemy units moved (max 4 per End phase)
            int flamesAuth = Mathf.Min(3, totalEnemyDamageDealt + (totalEnemiesDrivenOut / 2));
            if (flamesAuth > 0)
                AwardAuthority(me, flamesAuth, "Flames of War");
        }

        // =====================================================================
        // FACTION SUB-DECK RESOLVERS (Forage Deck & Traded Goods Deck)
        // =====================================================================

        public void DrawAndResolveForageCard(PlayerState drawingPlayer, string why = null)
        {
            // Part 9 Line 173 & Part 15 Faction 2 Line 493:
            // "After a Forage card is used, it goes back into the Forage deck and the deck is shuffled."
            // The Forage deck works like the relic and resource decks: used cards go to a discard pile, and the
            // discard pile is shuffled back in only when the deck runs out.
            if (ForageDeck.Count == 0)
            {
                ForageDeck = ForageDiscard.Count > 0 ? new List<FactionSubDeckCardDef>(ForageDiscard) : RulebookDatabase.BuildMillionsForageDeck8();
                ForageDiscard.Clear();
                Shuffle(ForageDeck);
                Log("The Forage deck ran out and was reshuffled.");
            }
            var card = ForageDeck[0];
            ForageDeck.RemoveAt(0);
            ForageDiscard.Add(card);

            var millionsPlayer = Players.FirstOrDefault(pl => pl.Faction.Id == FactionId.HordeOfTheMillions);
            Log($"{drawingPlayer.DisplayName} drew Forage Card '{card.Title}' ({ForageDeck.Count} left before a reshuffle): {card.EffectText}");
            Announce($"{drawingPlayer.DisplayName} drew a Forage card",
                (why != null ? $"<i>Why: {why}</i>\n\n" : "") + $"<b>{card.Title}</b>\n{card.EffectText}");

            switch (card.Id)
            {
                case "plague_authority":
                    if (millionsPlayer != null) AwardAuthority(millionsPlayer.PlayerIndex, 2, "Forage Plague: Tribute");
                    break;
                case "plague_infest":
                    if (drawingPlayer.ResourcePile.Count > 0)
                        ReturnResourceToDeck(drawingPlayer.ResourcePile, 0);
                    if (millionsPlayer != null && UnitSupplyLeft(millionsPlayer, "millions") > 0)
                    {
                        // Any tile with one of the drawer's pieces (units, buildings or tokens) where the Horde has room.
                        int drawer = drawingPlayer.PlayerIndex, hSeat = millionsPlayer.PlayerIndex;
                        var swarmTiles = Board.Values.Where(t => (t.Units.Any(u => u.OwnerPlayerIndex == drawer) ||
                                                                  (t.Building != null && t.Building.OwnerPlayerIndex == drawer) ||
                                                                  t.Tokens.Any(k => k.OwnerPlayerIndex == drawer)) && CanAddUnitToTile(t, hSeat))
                                                     .Select(t => t.Coord).ToList();
                        if (swarmTiles.Count == 1) { SpawnUnit(swarmTiles[0], "millions", millionsPlayer, 1); Log($"Plague: Rummaging Swarm: 1 Millions appeared at {swarmTiles[0]}."); }
                        else if (swarmTiles.Count > 1)
                        {
                            var sc = NewChoice("plague_summon", hSeat, "Plague: Rummaging Swarm",
                                $"Place 1 Millions on a tile with one of {drawingPlayer.DisplayName}'s pieces. Click a green tile.");
                            sc.Tiles = swarmTiles;
                        }
                        else Log("Plague: Rummaging Swarm: there was no tile with room for a Millions unit.");
                    }
                    break;
                case "plague_sickness":
                    var sharedTile = Board.Values.FirstOrDefault(t =>
                        t.Units.Any(u => u.OwnerPlayerIndex == drawingPlayer.PlayerIndex) &&
                        t.Units.Any(u => u.Faction == FactionId.HordeOfTheMillions));
                    if (sharedTile != null)
                    {
                        var victim = sharedTile.Units.First(u => u.OwnerPlayerIndex == drawingPlayer.PlayerIndex);
                        victim.CurrentHP -= 1;
                        if (victim.CurrentHP <= 0)
                            RemoveUnitFromBoard(sharedTile, victim, millionsPlayer != null ? millionsPlayer.PlayerIndex : -1);
                    }
                    // Then the Horde summons 1 Millions on any tile with an enemy unit.
                    if (millionsPlayer != null && UnitSupplyLeft(millionsPlayer, "millions") > 0)
                    {
                        int hordeSeat = millionsPlayer.PlayerIndex;
                        var plagueTiles = Board.Values.Where(t => t.Units.Any(u => u.OwnerPlayerIndex != hordeSeat) && CanAddUnitToTile(t, hordeSeat))
                                                      .Select(t => t.Coord).ToList();
                        if (plagueTiles.Count > 0)
                        {
                            var pc = NewChoice("plague_summon", hordeSeat, "Plague: Sickness",
                                "Summon 1 Millions on any tile with an enemy unit. Click a green tile.");
                            pc.Tiles = plagueTiles;
                        }
                    }
                    break;
                case "rummage_stone_1":
                case "rummage_stone_2":
                    if (millionsPlayer != null)
                    {
                        GainSpecificResourceFromDeck(millionsPlayer, ResourceType.Stone);
                    }
                    break;
                case "rummage_wood_1":
                case "rummage_wood_2":
                    if (millionsPlayer != null)
                    {
                        GainSpecificResourceFromDeck(millionsPlayer, ResourceType.Wood);
                    }
                    break;
                case "rummage_gold":
                    if (millionsPlayer != null)
                        GainSpecificResourceFromDeck(millionsPlayer, ResourceType.Gold);
                    break;
                case "rummage_pilfer":
                    if (millionsPlayer != null)
                    {
                        int h = millionsPlayer.PlayerIndex;
                        var marks = Players.Where(x => x.PlayerIndex != h && x.ResourcePile.Count > 0 &&
                                                       Board.Values.Any(t => t.Units.Any(u => u.OwnerPlayerIndex == x.PlayerIndex) && t.Units.Any(u => u.OwnerPlayerIndex == h && u.Definition.Id == "millions"))).ToList();
                        if (marks.Count == 0) { Log("Rummage: Pilfer: nobody with a unit next to the Millions had a resource to take."); break; }
                        var mark = marks.Contains(drawingPlayer) ? drawingPlayer : marks[_rng.Next(marks.Count)];
                        int i = _rng.Next(mark.ResourcePile.Count);
                        var r = mark.ResourcePile[i];
                        mark.ResourcePile.RemoveAt(i);
                        millionsPlayer.ResourcePile.Add(r);
                        Log($"Rummage: Pilfer: the Millions took 1 {r} from {mark.DisplayName}.");
                        Reaction(mark, "Pilfered!", $"The Horde of Millions rummaged through your things and took 1 {r}.");
                    }
                    break;
            }
        }

        public void RefillTradedGoodsStall()
        {
            while (TradedGoodsStall.Count < 3)
            {
                if (TradedGoodsDeck.Count == 0)
                {
                    if (TradedGoodsDiscard.Count == 0) break;
                    TradedGoodsDeck.AddRange(TradedGoodsDiscard);
                    TradedGoodsDiscard.Clear();
                    Shuffle(TradedGoodsDeck);
                }
                var top = TradedGoodsDeck[TradedGoodsDeck.Count - 1];
                TradedGoodsDeck.RemoveAt(TradedGoodsDeck.Count - 1);
                TradedGoodsStall.Add(top);
            }
        }

        /// <summary>Traveling Caravan: a player with a unit on the Capybara Trader's tile may buy from the stall.</summary>
        public bool CanBuyTradedGood(PlayerState buyer, int stallIndex, out string reason)
        {
            reason = null;
            if (CurrentPhase != TurnPhase.MainPhase || buyer.PlayerIndex != CurrentTurnPlayerIndex) { reason = "Only during your Main phase."; return false; }
            if (PendingBattle != null || PendingChoice != null) { reason = "Finish what's in progress first."; return false; }
            var capy = Players.FirstOrDefault(pl => pl.Faction != null && pl.Faction.Id == FactionId.CapybaraCaravan);
            if (capy == null || capy.PlayerIndex == buyer.PlayerIndex) { reason = "Only other players buy from the Capybara Trader."; return false; }
            if (stallIndex < 0 || stallIndex >= TradedGoodsStall.Count) { reason = "That stall slot is empty."; return false; }
            var trader = Board.Values.FirstOrDefault(t => t.Units.Any(u => u.OwnerPlayerIndex == capy.PlayerIndex && u.Definition.Id == "capybara_trader"));
            bool onTile = trader != null && trader.Units.Any(u => u.OwnerPlayerIndex == buyer.PlayerIndex);
            if (!onTile) { reason = "You need a unit on the Capybara Trader's tile."; return false; }
            if (!CanAfford(buyer, TradedGoodsStall[stallIndex].Cost)) { reason = $"Costs {TradedGoodsStall[stallIndex].Cost}."; return false; }
            if (BoughtFromTraderThisTurn(buyer)) { reason = "You already bought from the Capybara Trader this turn."; return false; }
            return true;
        }

        public bool TryBuyTradedGoodFromCapybaraStall(int stallIndex)
        {
            var buyer = Players[CurrentTurnPlayerIndex];
            if (!CanBuyTradedGood(buyer, stallIndex, out var why)) return Nope(why);
            BuyTradedGood(buyer, stallIndex);
            OnStateChanged?.Invoke();
            return true;
        }

        /// <summary>Takes stall slot stallIndex; the buyer picks which resources pay for it, then the Capybara player gains 1 Authority.</summary>
        /// <summary>Each player buys from the Capybara Trader at most once per turn (whoever's turn it is).</summary>
        public bool BoughtFromTraderThisTurn(PlayerState p) => AbilityUses.TryGetValue("trader_bought:" + p.PlayerIndex, out var n) && n > 0;

        private void BuyTradedGood(PlayerState buyer, int stallIndex)
        {
            AbilityUses["trader_bought:" + buyer.PlayerIndex] = 1;
            var card = TradedGoodsStall[stallIndex];
            TradedGoodsStall.RemoveAt(stallIndex);
            PayTradedGoodRest(buyer, card, card.Cost.AnyResource);
        }

        /// <summary>Asks for the next resource while there's a real choice (2+ kinds in the pile); otherwise pays the rest and finishes.</summary>
        private void PayTradedGoodRest(PlayerState buyer, FactionSubDeckCardDef card, int left)
        {
            if (left > 0 && buyer.ResourcePile.Count > 0 && buyer.ResourcePile.Distinct().Count() > 1)
            {
                var c = NewChoice("tg_pay", buyer.PlayerIndex, $"Pay for {card.Title}",
                    $"Choose a resource to pay for {card.Title} ({left} more to pay).");
                AddResourceOptions(c, buyer);
                c.Good = card;
                c.Number = left;
                return;
            }
            for (int i = 0; i < left && buyer.ResourcePile.Count > 0; i++)
            {
                var r = buyer.ResourcePile[0];
                ReturnResourceToDeck(buyer.ResourcePile, 0);
                Log($"{buyer.DisplayName} paid 1 {r} for {card.Title}.");
            }
            FinishTradedGoodPurchase(buyer, card);
        }

        private void FinishTradedGoodPurchase(PlayerState buyer, FactionSubDeckCardDef card)
        {
            var capyPlayer = Players.First(pl => pl.Faction.Id == FactionId.CapybaraCaravan);
            buyer.PurchasedTradedGoods.Add(card);
            Log($"{buyer.DisplayName} bought {card.Title} from the Capybara Trader.");
            AwardAuthority(capyPlayer.PlayerIndex, 1, $"Sold Traded Good '{card.Title}'");

            // The buyer places 1 basic unit from their supply on a Wallow as a guest (they pick the Wallow)
            OfferGuestPlacement(buyer, capyPlayer);
        }

        /// <summary>A Traded Good was used. (Using one no longer gives the Capybara player Authority, since 0.8.19.)</summary>
        internal void TradedGoodUsed(PlayerState p, FactionSubDeckCardDef g)
        {
            Log($"{p.DisplayName} used the Traded Good '{g.Title}'.");
        }

        /// <summary>
        /// The Capybara Trader arrives on a tile with enemy units: each of those players may buy one Traded Good
        /// before the Capybara player acts again.
        /// </summary>
        private void OfferTraderVisit(PlayerState capy, HexTileState tile)
        {
            if (TradedGoodsStall.Count == 0) return;
            foreach (var seat in tile.Units.Where(u => u.OwnerPlayerIndex != capy.PlayerIndex).Select(u => u.OwnerPlayerIndex).Distinct().OrderBy(x => x).ToList())
                OfferTraderPurchase(capy, seat, $"{capy.DisplayName}'s Capybara Trader arrived on your tile.");
        }

        /// <summary>One player may buy one Traded Good from the stall right now (a popup), unless they already bought this turn.</summary>
        private void OfferTraderPurchase(PlayerState capy, int seat, string why)
        {
            if (TradedGoodsStall.Count == 0 || BoughtFromTraderThisTurn(Players[seat])) return;
            {
                var buyer = Players[seat];
                var c = NewChoice("trader_visit", seat, "The Capybara Trader is here",
                    $"{why} You may buy one Traded Good, or not. If you buy, the Capybaras gain 1 Authority, and you place 1 of your basic units at a Wallow, where it has guest status.");
                foreach (var g in TradedGoodsStall)
                    AddOption(c, $"<b>Buy {g.Title}</b> (cost {g.Cost})\n{g.EffectText}", CanAfford(buyer, g.Cost));
                c.CanSkip = true;
                c.SkipLabel = "Don't buy anything";
            }
        }

        /// <summary>Things everyone at the table should see in a popup (Grimoire reads, Forage cards, Fire, ...).</summary>
        public event Action<string, string> OnAnnouncement;
        public void Announce(string title, string body) => OnAnnouncement?.Invoke(title, body);

        /// <summary>A faction ability that goes off on someone else's turn: everyone gets a popup naming whose ability it was
        /// and what it did, so it never happens silently.</summary>
        private void Reaction(PlayerState owner, string ability, string what)
        {
            if (owner == null) return;
            bool offTurn = owner.PlayerIndex != CurrentTurnPlayerIndex;
            if (!offTurn || IsPreGame) return;
            string faction = owner.Faction != null ? owner.Faction.Name : "";
            Announce($"{ability} ({faction})", $"{owner.DisplayName}'s ability went off on {Players[CurrentTurnPlayerIndex].DisplayName}'s turn.\n\n{what}");
        }

        /// <summary>Writes why a play isn't legal to the activity feed, then fails.</summary>
        private bool Nope(string why) { LastRejectReason = why; Log("Not allowed: " + why); return false; }
        /// <summary>Why the last rejected action wasn't allowed (set by the rules when they refuse something; cleared before each command).</summary>
        public string LastRejectReason;
        private BattleReport NopeBattle(string why) { LastRejectReason = why; Log("Not allowed: " + why); return null; }

        /// <summary>Why the turn player can't do a Main phase action right now (null when they can).</summary>
        private string MainActionProblem()
        {
            if (PendingBattle != null) return "finish the battle first.";
            if (PendingChoice != null) return "finish the current choice first.";
            if (CurrentPhase != TurnPhase.MainPhase) return "that is a Main phase action.";
            if (MainPhaseActionsRemaining <= 0) return "you have no Main phase actions left this turn.";
            return null;
        }

        /// <summary>Like MainActionProblem, but a free Move action (Serrated Claws) also lets a Move happen.</summary>
        private string MoveActionProblem()
        {
            if (FreeMoveActions > 0 && PendingBattle == null && PendingChoice == null && CurrentPhase == TurnPhase.MainPhase) return null;
            return MainActionProblem();
        }

        /// <summary>Why the turn player can't Loot this tile (null when they can).</summary>
        public string LootProblem(HexCoord coord)
        {
            if (AllAtOnce) return "in Rapidfire, Loot isn't a Main phase action: you loot up to 4 tiles in your Excavation phase.";
            var m = MainActionProblem(); if (m != null) return m;
            if (!Board.TryGetValue(coord, out var tile)) return "that isn't a tile.";
            if (tile.LootedThisTurn) return $"{coord} was already looted this turn.";
            var p = Players[CurrentTurnPlayerIndex];
            if (!tile.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex)) return $"you need a unit on {coord} to loot it.";
            if (HasBlockingEnemyUnits(tile, p)) return $"enemy units are on {coord}. You can't loot a tile with enemy pieces" + (p.Faction.Id == FactionId.CapybaraCaravan ? " (your guests don't count)." : ".");
            if (BuildingBlocksLoot(tile, p) ||
                tile.Tokens.Any(tk => tk.OwnerPlayerIndex != p.PlayerIndex && tk.Type != TokenType.Coin))
                return $"an enemy building or token is on {coord}. Remove it before you loot.";
            if (IsGlacier(tile) && p.Faction.Id == FactionId.GlacierKingdom && !Has(tile, p, "penguin"))
                return "a Penguin has to be on the Glacier Tile to loot it (Ice Fishing).";
            if (tile.Overlay == FactionOverlayTileType.Fire)
            {
                if (p.Faction.Id != FactionId.FirestartingSquirrels) return "only the Squirrels can loot a Fire Tile.";
                if (!tile.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex && (u.Definition.Id == "squirrel" || u.Definition.Id == "pyromaniac"))) return "a Squirrel or the Pyromaniac has to be on the Fire Tile to loot it.";
                return "you already hold all 6 Charcoal cards.";
            }
            return "that tile can't be looted right now.";
        }

        public bool CanAfford(PlayerState p, ResourceCost cost)
        {
            int w = p.ResourcePile.Count(r => r == ResourceType.Wood);
            int s = p.ResourcePile.Count(r => r == ResourceType.Stone);
            int g = p.ResourcePile.Count(r => r == ResourceType.Gold);
            int c = p.ResourcePile.Count(r => r == ResourceType.Charcoal);

            if (w < cost.Wood || s < cost.Stone || g < cost.Gold || c < cost.Charcoal)
                return false;

            int remaining = (w - cost.Wood) + (s - cost.Stone) + (cost.WoodOrStone ? 0 : (g - cost.Gold) + (c - cost.Charcoal));
            return remaining >= cost.AnyResource;
        }

        /// <summary>Forest Clearing's "1 Wood or 1 Stone" is still owed: the player picks which when it resolves.</summary>
        private bool _forestClearingOwed;

        private void SpendForCraft(PlayerState p, RelicCardDef card, ResourceCost cost)
        {
            _forestClearingOwed = false;
            if (card != null && card.Id == "forest_clearing" && cost.WoodOrStone && cost.AnyResource > 0 &&
                p.ResourcePile.Contains(ResourceType.Wood) && p.ResourcePile.Contains(ResourceType.Stone))
            {
                // holding both: the player chooses Wood or Stone (a choice right after it's crafted)
                var rest = new ResourceCost(cost.Wood, cost.Stone, cost.Gold, cost.AnyResource - 1, cost.Charcoal) { WoodOrStone = true };
                SpendResources(p, rest);
                _forestClearingOwed = true;
                return;
            }
            SpendResources(p, cost);
        }

        public void SpendResources(PlayerState p, ResourceCost cost)
        {
            RemoveResources(p, ResourceType.Wood, cost.Wood);
            RemoveResources(p, ResourceType.Stone, cost.Stone);
            RemoveResources(p, ResourceType.Gold, cost.Gold);
            RemoveResources(p, ResourceType.Charcoal, cost.Charcoal);
            for (int i = 0; i < cost.AnyResource && p.ResourcePile.Count > 0; i++)
            {
                if (cost.WoodOrStone)
                {
                    int w = p.ResourcePile.Count(r => r == ResourceType.Wood), st = p.ResourcePile.Count(r => r == ResourceType.Stone);
                    int idx = p.ResourcePile.IndexOf(w >= st && w > 0 ? ResourceType.Wood : ResourceType.Stone);
                    if (idx < 0) break;
                    ReturnResourceToDeck(p.ResourcePile, idx);
                }
                else
                {
                    int idx = p.ResourcePile.FindIndex(r => r != ResourceType.Rotten);   // Rotten cards can't be spent
                    if (idx < 0) break;
                    ReturnResourceToDeck(p.ResourcePile, idx);
                }
            }
        }

        private void RemoveResources(PlayerState p, ResourceType type, int count)
        {
            for (int i = 0; i < count; i++)
            {
                int idx = p.ResourcePile.IndexOf(type);
                if (idx >= 0)
                    ReturnResourceToDeck(p.ResourcePile, idx);
            }
        }

        /// <summary>
        /// A relic whose When Crafted effect can't be carried out can't be crafted. Marble Aqueduct needs a card left in
        /// your Hand to discard (effect A) or burned resources to take back (effect B). Null when it can be crafted.
        /// </summary>
        public string CraftEffectProblem(PlayerState p, RelicCardDef card, bool fromHand)
        {
            if (card == null) return null;
            if (card.Id == "marble_aqueduct")
            {
                int handAfter = p.RelicHand.Count - (fromHand ? 1 : 0);
                if (handAfter <= 0 && BurnedResources.Count == 0)
                    return "you can't craft the Marble Aqueduct without another card in your Hand to discard (or burned resources to take back).";
            }
            if (card.Id == "forbidden_jar")
            {
                if (!HasUniqueFactionTiles(p.Faction.Id))
                    return "your faction has no unique faction tiles, so it can't unearth or assemble the Forbidden Jar.";
                if (ForbiddenJarTiles(p).Count == 0)
                    return $"there's no legal tile for one of your {UniqueTileName(p.Faction.Id)}s right now (or none are left in your supply).";
            }
            if (card.Id == "windmill" && WindmillTiles(p).Count == 0)
                return $"there's no other faction's unique tile within {WindmillRange} tiles of your units, so the Windmill has nothing to remove.";
            if (card.Id == "hallow_ground" && HallowedTiles(p).Count == 0)
                return "there's no enemy basic unit on the board for Hallowed Ground to remove.";
            if (card.Id == "damaged_anankian_chariot" && !Board.Values.Any(t => t.Building != null && t.Building.OwnerPlayerIndex == p.PlayerIndex))
                return "you can't craft the Damaged Anankian Chariot without a building of yours on the board to recruit at.";
            return null;
        }

        public bool TryUnearthRelic(int excavationIndex)
        {
            if (PendingChoice != null) return Nope("finish the current choice first.");
            if (AllAtOnce) return Nope("Rapidfire has no Excavation Area: you pick a relic card in your Excavation phase instead.");
            if (CurrentPhase != TurnPhase.ExcavationPhase) return Nope("you can only unearth in your Excavation phase.");
            if (Players[CurrentTurnPlayerIndex].Faction.Id == FactionId.CarnivorousQueen) return Nope("the Carnivorous Queen can't unearth relics.");
            if (excavationIndex >= 0 && excavationIndex < ExcavationArea.Count && IsRotten(ExcavationArea[excavationIndex]))
                return Nope("a Rotten Relic can't be unearthed. It rots away at the end of the round.");
            if (UsedUnearthThisTurn && !HarborExtraFree(Players[CurrentTurnPlayerIndex])) return Nope("you already unearthed a relic this turn.");
            if (RelicActionsBlocked(Players[CurrentTurnPlayerIndex])) return Nope("Subservience: no unearthing this turn.");
            if (excavationIndex < 0 || excavationIndex >= ExcavationArea.Count) return false;

            var p = Players[CurrentTurnPlayerIndex];
            var card = ExcavationArea[excavationIndex];
            var cost = RelicCostFor(p, card);
            if (!CanAfford(p, cost)) return Nope($"{card.Name} costs {cost} and you can't pay it.");
            var effectProblem = CraftEffectProblem(p, card, false);
            if (effectProblem != null) return Nope(effectProblem);

            // Unearth: pay the card's cost to craft it immediately.
            SpendForCraft(p, card, cost);
            UseHorseHairBrushIfDiscounted(p, card);
            ExcavationArea.RemoveAt(excavationIndex);
            TakeExcavationSlot(ref UsedUnearthThisTurn);

            ResolveCraftedRelic(p, card, "Unearthed");
            OnStateChanged?.Invoke();
            return true;
        }

        public bool TryAssembleRelicFromHand(int handIndex)
        {
            if (PendingChoice != null) return Nope("finish the current choice first.");
            if (CurrentPhase != TurnPhase.ExcavationPhase) return Nope("you can only assemble in your Excavation phase.");
            if (Players[CurrentTurnPlayerIndex].Faction.Id == FactionId.CarnivorousQueen) return Nope("Lack of Humanity: the Carnivorous Queen can't assemble.");
            if (UsedAssembleThisTurn && !HarborExtraFree(Players[CurrentTurnPlayerIndex])) return Nope("you already assembled a relic this turn.");
            if (RelicActionsBlocked(Players[CurrentTurnPlayerIndex])) return Nope("Subservience: no assembling this turn.");
            var p = Players[CurrentTurnPlayerIndex];
            if (handIndex < 0 || handIndex >= p.RelicHand.Count) return false;

            var card = p.RelicHand[handIndex];
            if (IsRotten(card)) return Nope("a Rotten Relic can't be crafted.");
            var cost = RelicCostFor(p, card);
            if (!CanAfford(p, cost)) return Nope($"{card.Name} costs {cost} and you can't pay it.");
            var effectProblem = CraftEffectProblem(p, card, true);
            if (effectProblem != null) return Nope(effectProblem);

            SpendForCraft(p, card, cost);
            UseHorseHairBrushIfDiscounted(p, card);
            p.RelicHand.RemoveAt(handIndex);
            TakeExcavationSlot(ref UsedAssembleThisTurn);

            ResolveCraftedRelic(p, card, "Assembled");
            OnStateChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Disassemble (Part 6): discard 1 relic card from your Hand (or your Table, fromTable) for its listed resources.
        /// Looted Vault lets you pick Wood (woodOrStone 0) or Stone (1).
        /// </summary>
        public bool TryDisassembleRelicFromHand(int handIndex, bool fromTable = false, int woodOrStone = 0)
        {
            if (PendingChoice != null) return Nope("finish the current choice first.");
            if (CurrentPhase != TurnPhase.ExcavationPhase) return Nope("you can only disassemble in your Excavation phase.");
            if (UsedDisassembleThisTurn && !HarborExtraFree(Players[CurrentTurnPlayerIndex])) return Nope("you already disassembled a relic this turn.");
            if (RelicActionsBlocked(Players[CurrentTurnPlayerIndex])) return Nope("Subservience: no disassembling this turn.");
            var p = Players[CurrentTurnPlayerIndex];
            var pile = fromTable ? p.TableRelics : p.RelicHand;
            if (handIndex < 0 || handIndex >= pile.Count) return false;
            if (IsRotten(pile[handIndex])) return Nope("a Rotten Relic can't be disassembled.");

            if (ResourcesObtainable() == 0) return Nope("the resource deck is empty, so disassembling would give you nothing.");
            int before = p.ResourcePile.Count;
            var card = pile[handIndex];
            pile.RemoveAt(handIndex);
            RelicDiscardPile.Add(card);
            TakeExcavationSlot(ref UsedDisassembleThisTurn);

            if (card.DisassembleChoiceWoodOrStone)
            {
                var r = woodOrStone == 1 ? ResourceType.Stone : ResourceType.Wood;
                GainSpecificResourceFromDeck(p, r);
                Log($"{p.DisplayName} disassembled '{card.Name}' for 1 {r}.");
            }
            else
            {
                GrantResourceCostToPile(p, card.DisassembleGain);
                Log($"{p.DisplayName} disassembled '{card.Name}' for {card.DisassembleGain}.");
            }
            NoteRelicFx(p, card, true, p.ResourcePile.Skip(before));
            if (p.ResourcePile.Count > ResourceCap(p) && p.Faction.Id != FactionId.GoatCabal)
                Log($"{p.DisplayName} is over the {ResourceCap(p)}-resource limit and will put the extras back in the End phase.");
            OnStateChanged?.Invoke();
            return true;
        }

        private static string DisassembleLabel(RelicCardDef r) => r.DisassembleChoiceWoodOrStone ? "1 Wood" : r.DisassembleGain.ToString();

        /// <summary>Looted Vault: discard the chosen relic (Hand first, then Table) and gain its Disassemble resources. Not the Disassemble action.</summary>
        private void VaultDisassemble(PlayerState p, int option)
        {
            List<RelicCardDef> pile = option < p.RelicHand.Count ? p.RelicHand : p.TableRelics;
            int idx = option < p.RelicHand.Count ? option : option - p.RelicHand.Count;
            if (idx < 0 || idx >= pile.Count) return;
            var card = pile[idx];
            pile.RemoveAt(idx);
            RelicDiscardPile.Add(card);
            if (card.DisassembleChoiceWoodOrStone) GainSpecificResourceFromDeck(p, ResourceType.Wood);
            else GrantResourceCostToPile(p, card.DisassembleGain);
            Log($"Looted Vault: {p.DisplayName} disassembled '{card.Name}' for {DisassembleLabel(card)}.");
        }

        /// <summary>Part 8 Comeback Mechanic (since 0.8.17): the same check for every faction, no basic units and no special
        /// units of yours on the board (buildings don't matter). The Papacy rebuilds its Citadel and the Cockatrice hatches
        /// from its Egg instead, so they have their own way back.</summary>
        public bool QualifiesForComeback(PlayerState p) =>
            p.Faction.Id != FactionId.PlatypusPapacy && p.Faction.Id != FactionId.Cockatrice && p.Faction.PrimaryBuilding != BuildingType.None &&
            !Board.Values.Any(t => t.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex));

        /// <summary>Whether the player's recruitment building can be crafted on this tile now (Part 4 and Part 15 "Building").</summary>
        public bool IsLegalBuildingTile(PlayerState p, HexTileState t, out string reason)
        {
            reason = null;
            var type = p.Faction.PrimaryBuilding;
            int me = p.PlayerIndex;
            if (type == BuildingType.None) { reason = "Your faction has no building."; return false; }
            if (t.Building != null) { reason = "That tile already has a building."; return false; }
            if (t.Overlay == FactionOverlayTileType.Fire) { reason = "Nothing but Oil Tokens can go on a Fire Tile."; return false; }
            if (IsGlacier(t) && t.OverlayOwnerPlayerIndex != me) { reason = "Enemies can't build on a Glacier Tile."; return false; }
            if (BuildingSupplyLeft(p, type) <= 0) { reason = $"All your {type} pieces are on the board."; return false; }
            if (HasBlockingEnemyUnits(t, p)) { reason = p.Faction.Id == FactionId.CapybaraCaravan ? "You can't build on a tile with an enemy unit (your guests don't count)." : "You can't build on a tile with an enemy unit."; return false; }

            bool forest = t.EffectiveTerrain == TileTerrainType.Forest;
            bool stream = t.EffectiveTerrain == TileTerrainType.Stream;
            if (stream && type != BuildingType.TheCitadel && type != BuildingType.Wallow && !(type == BuildingType.Igloo && IsGlacier(t))) { reason = "Buildings can't go on stream tiles."; return false; }

            if (p.Faction.Id == FactionId.Kaiser && QualifiesForComeback(p)) return KaiserComebackTile(p, t, out reason);
            if (QualifiesForComeback(p))
            {
                // Comeback: the building and 2 basic units go on a forest tile with no enemy units
                if (!forest) { reason = "Comeback: pick a forest tile."; return false; }
                if (HasEnemyUnits(t, me)) { reason = "Comeback: the tile must have no enemy units."; return false; }
                return true;
            }

            switch (type)
            {
                case BuildingType.WarParty:
                    if (!Has(t, p, "warband")) { reason = "A War Party goes on a tile with a Warband unit."; return false; }
                    return true;
                case BuildingType.Burrow:
                    if (!Has(t, p, "millions")) { reason = "A Burrow goes on a tile with a Millions unit."; return false; }
                    return true;
                case BuildingType.TheCitadel:
                    if (!forest && !stream) { reason = "The Citadel goes on a forest or stream tile."; return false; }
                    if (HasEnemyUnits(t, me)) { reason = "The Citadel needs a tile with no enemy units."; return false; }
                    return true;
                case BuildingType.Shrine:
                    if (!forest) { reason = "A Shrine goes on a forest or Fallen Leaves tile."; return false; }
                    if (!Has(t, p, "tanuki") && !Has(t, p, "band_of_troublemakers")) { reason = "A Shrine needs a Tanuki or the Band on the tile."; return false; }
                    return true;
                case BuildingType.Bunker:
                    if (!Has(t, p, "squirrel")) { reason = "A Bunker goes on a tile with a Squirrel."; return false; }
                    return true;
                case BuildingType.Wallow:
                    if ((stream || forest) && Has(t, p, "capybara")) return true;
                    reason = "A Wallow goes on a tile with one of your Capybaras on it (not next to one).";
                    return false;
                case BuildingType.SummoningCircle:
                    if (t.Units.Count(u => u.OwnerPlayerIndex == me && u.Definition.Id == "goat") >= 5) return true;
                    // or: any tile but a stream with one of your summoned demons on it, and no enemy units
                    if (t.Units.Any(u => u.OwnerPlayerIndex == me && u.Definition.IsSpecialUnit) && !stream && !HasEnemyUnits(t, me)) return true;
                    reason = stream && t.Units.Any(u => u.OwnerPlayerIndex == me && u.Definition.IsSpecialUnit)
                        ? "A Summoning Circle can't go on a stream."
                        : "A Summoning Circle needs 5 or more Goats on the tile, or one of your demons on a tile (not a stream) with no enemy units.";
                    return false;
                case BuildingType.Chrysalis:
                    if (!forest) { reason = "A Chrysalis goes on a forest tile."; return false; }
                    if (Board.Values.Any(x => HexCoord.Distance(x.Coord, t.Coord) < 2 && x.Units.Any(u => u.OwnerPlayerIndex != me)))
                    { reason = "A Chrysalis goes on a forest tile at least 2 tiles away from every enemy unit."; return false; }
                    if (!CanAddUnitToTile(t, me)) { reason = "No room for the Chrysalis on that tile."; return false; }
                    return true;
                case BuildingType.Igloo:
                    if (!IsGlacier(t)) { reason = "An Igloo goes on one of your Glacier Tiles."; return false; }
                    if (!Has(t, p, "penguin")) { reason = "An Igloo needs a Penguin on the tile."; return false; }
                    return true;
                case BuildingType.CockatriceEgg:
                    return EggTileLegal(p, t, out reason);
                case BuildingType.BlackMarket:
                    if (!forest) { reason = "A Black Market goes on a forest tile."; return false; }
                    if (!t.Units.Any(u => u.OwnerPlayerIndex == me)) { reason = "A Black Market needs one of your units on the tile."; return false; }
                    return true;
                case BuildingType.Garden:
                    if (!forest) { reason = "A Garden goes on a forest tile."; return false; }
                    if (!Has(t, p, "frog")) { reason = "A Garden needs one of your Frogs on the tile."; return false; }
                    return true;
                case BuildingType.Fortress:
                    if (t.EffectiveTerrain != TileTerrainType.Ruin) { reason = "A Fortress goes on a ruin tile."; return false; }
                    // the ruin must be held: one of the Consul's units on it and no enemy units (the Consul himself needn't be there)
                    if (t.Units.Any(u => u.OwnerPlayerIndex != p.PlayerIndex)) { reason = "The ruin must be clear of enemy units to build a Fortress."; return false; }
                    // with none of your units there you can still claim the ruin, for 2 Stone
                    if (!t.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex) && !CanAfford(p, FortressClaimCost))
                    { reason = "A Fortress costs 2 Stone."; return false; }
                    return true;
                case BuildingType.PricklyThicket:
                    if (!forest) { reason = "A Prickly Thicket goes on a forest tile."; return false; }
                    if (!Has(t, p, "thorned_seed") && !Has(t, p, "blooming_briar")) { reason = "A Prickly Thicket needs a Thorned Sapling or the Briar on the tile."; return false; }
                    return true;
            }
            return true;
        }

        public List<HexCoord> LegalBuildingTiles(PlayerState p) =>
            Board.Values.Where(t => IsLegalBuildingTile(p, t, out _)).Select(t => t.Coord).ToList();

        public bool CanCraftBuildingNow(PlayerState p, out string reason)
        {
            reason = null;
            if (CurrentPhase != TurnPhase.ExcavationPhase) { reason = "Only in your Excavation phase."; return false; }
            if (p.Faction.PrimaryBuilding == BuildingType.None) { reason = "Your faction has no building."; return false; }
            bool comeback = QualifiesForComeback(p);
            if (!comeback && UsedFactionCraftThisTurn && !HarborExtraFree(p)) { reason = "You already used your Craft action."; return false; }
            if (p.Faction.Id == FactionId.PlatypusPapacy)
            {
                if (Board.Values.Any(t => t.Building != null && t.Building.Type == BuildingType.TheCitadel && t.Building.OwnerPlayerIndex == p.PlayerIndex))
                { reason = "The Citadel is already on the board."; return false; }
                if (!CanAfford(p, ComebackCost)) { reason = "Rebuilding the Citadel costs 1 Wood and 1 Stone."; return false; }
                return true;
            }
            if (!comeback && p.Faction.Id == FactionId.Kaiser && RoundNumber < p.LastFortressCraftRound + FortressCraftEveryRounds)
            { reason = $"You can craft a Fortress once every {FortressCraftEveryRounds} rounds (next in round {p.LastFortressCraftRound + FortressCraftEveryRounds})."; return false; }
            var cost = comeback ? ComebackCost : p.Faction.PrimaryBuildingCost;
            if (!CanAfford(p, cost)) { reason = comeback ? "A comeback costs 1 Wood and 1 Stone." : $"Costs {cost}."; return false; }
            return true;
        }

        /// <summary>Every faction pays the same for a comeback (and the Papacy to rebuild its Citadel): 1 Wood and 1 Stone.</summary>
        public static ResourceCost ComebackCost => new ResourceCost(wood: 1, stone: 1);

        /// <summary>The basic units the Damaged Anankian Chariot can bring to a building: the faction's recruitable basic units
        /// with supply left (the Chicken Consul's Fortress offers what its tier trains; the Queen's Ensnared and Chrysalises
        /// only come from her abilities).</summary>
        List<UnitDef> ChariotBasics(PlayerState p, HexTileState tile)
        {
            IEnumerable<UnitDef> pool = p.Faction.Units.Where(u => !u.IsSpecialUnit && u.Id != "ensnared" && u.Id != "chrysalis");
            if (p.Faction.Id == FactionId.Kaiser && tile.Building != null && tile.Building.Type == BuildingType.Fortress)
            {
                var opts = KaiserRecruitOptions(p, tile);
                pool = pool.Where(u => opts.Contains(u.Id));
            }
            return pool.Where(u => UnitSupplyLeft(p, u.Id) > 0).ToList();
        }

        /// <summary>The Chicken Consul claiming an empty ruin with none of his units on it: 2 Stone, the same as any Fortress.</summary>
        public static ResourceCost FortressClaimCost => new ResourceCost(stone: 2);

        /// <summary>The Chicken Consul crafts a Fortress at most once every this many rounds (the one placed in setup doesn't count).</summary>
        public const int FortressCraftEveryRounds = 3;

        public bool TryFactionCraftBuilding(HexCoord targetCoord)
        {
            if (PendingBattle != null) return Nope("finish the battle first.");
            if (PendingChoice != null) return Nope("finish the current choice first.");
            if (!Board.TryGetValue(targetCoord, out var tile)) return false;
            var p = Players[CurrentTurnPlayerIndex];
            if (!CanCraftBuildingNow(p, out var why) || !IsLegalBuildingTile(p, tile, out why)) return Nope(why);

            bool comeback = QualifiesForComeback(p);
            var cost = (p.Faction.Id == FactionId.PlatypusPapacy || comeback) ? ComebackCost : p.Faction.PrimaryBuildingCost;
            bool claim = !comeback && p.Faction.Id == FactionId.Kaiser && !tile.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex);
            if (claim) cost = FortressClaimCost;   // no unit of his on the ruin: 2 Stone
            SpendResources(p, cost);
            // Glacier comeback: the Igloo needs ice under it
            if (comeback && p.Faction.Id == FactionId.GlacierKingdom && !IsGlacier(tile)) PlaceGlacierTile(p, targetCoord);
            if (comeback && p.Faction.Id == FactionId.Kaiser) { KaiserComeback(p, tile); OnStateChanged?.Invoke(); return true; }
            PlaceBuilding(targetCoord, p.Faction.PrimaryBuilding, p);
            if (!comeback && p.Faction.Id == FactionId.Kaiser) { AwardAuthority(p.PlayerIndex, 2, "Built a Fortress"); p.LastFortressCraftRound = RoundNumber; }

            if (comeback)
            {
                var basic = p.Faction.Units.FirstOrDefault(u => !u.IsSpecialUnit);
                if (basic != null) SpawnUnit(targetCoord, basic.Id, p, 2);
                Log($"{p.DisplayName} made a comeback at {targetCoord}: a {p.Faction.PrimaryBuilding} and 2 basic units (free craft, 1 Wood and 1 Stone).");
            }
            else
            {
                TakeExcavationSlot(ref UsedFactionCraftThisTurn);
                if (p.Faction.Id == FactionId.GoatCabal) PurgeGoatFrom(tile, p);   // one of the 5 Goats is purged
                if (p.Faction.Id == FactionId.PlatypusPapacy)
                {
                    // Rebuilding: also place 1 Pilgrim and 1 Crusader
                    SpawnUnit(targetCoord, "pilgrim", p, 1);
                    SpawnUnit(targetCoord, "crusader", p, 1);
                }
                Log($"{p.DisplayName} crafted a {p.Faction.PrimaryBuilding} at {targetCoord}.");
            }

            OnStateChanged?.Invoke();
            return true;
        }

        /// <summary>Crafts equipment through the matching ability (Curly Tail forges in Excavation; Necro-mouser equips in Main).</summary>
        public bool TryCraftAndEquipFactionEquipment(string equipmentId)
        {
            var p = Players[CurrentTurnPlayerIndex];
            string forge = "forge:" + equipmentId, equip = "equip:" + equipmentId;
            if (GetFactionAbilities(p).Any(a => a.Id == forge))
                return UseFactionAbility(forge, default(HexCoord), default(HexCoord), 0);
            var targets = AbilityTargets(p, equip, null);
            return targets.Count > 0 && UseFactionAbility(equip, targets[0], default(HexCoord), 0);
        }

        /// <summary>The last relic crafted or disassembled, for the card animation (not part of the game state).</summary>
        public int RelicFxCount;
        public RelicCardDef RelicFxCard;
        public bool RelicFxDisassemble;
        public int RelicFxPlayer;
        public List<ResourceType> RelicFxGain = new List<ResourceType>();

        void NoteRelicFx(PlayerState p, RelicCardDef card, bool disassemble, IEnumerable<ResourceType> gain)
        {
            RelicFxCount++;
            RelicFxCard = card; RelicFxDisassemble = disassemble; RelicFxPlayer = p.PlayerIndex;
            RelicFxGain = gain != null ? gain.ToList() : new List<ResourceType>();
        }

        private void ResolveCraftedRelic(PlayerState p, RelicCardDef card, string verb)
        {
            Log($"{p.DisplayName} {verb} '{card.Name}'.");
            NoteRelicFx(p, card, false, null);
            if (card.KeepOnTableWhenCrafted)
            {
                p.TableRelics.Add(card);
                return;
            }

            switch (card.Id)
            {
                case "locked_chest":
                    AwardAuthority(p.PlayerIndex, 2, "Locked Chest");
                    break;
                case "damaged_anankian_chariot":
                    // 1 basic unit at each of your buildings; it may move this turn. A faction with several kinds of basic
                    // unit (the Chicken Consul's Legionaries, Cavalry and so on) picks which kind for each building.
                    {
                        foreach (var tile in Board.Values.Where(t => t.Building != null && t.Building.OwnerPlayerIndex == p.PlayerIndex).ToList())
                        {
                            var basics = ChariotBasics(p, tile);
                            if (basics.Count == 0) continue;
                            if (basics.Count == 1) { SpawnUnit(tile.Coord, basics[0].Id, p, 1); continue; }
                            var ch = NewChoice("chariot_pick", p.PlayerIndex, "Damaged Anankian Chariot",
                                $"Choose the basic unit that joins your {tile.Building.Type} at {tile.Coord}.");
                            ch.Coord = tile.Coord;
                            foreach (var b in basics) { AddOption(ch, $"{b.Name} ({b.BaseAttack}/{b.BaseDefense}/{b.BaseMaxHP}, {UnitSupplyLeft(p, b.Id)} left)"); ch.UnitIds.Add(b.Id); }
                        }
                    }
                    break;
                case "statue_of_the_goddess":
                case "marble_aqueduct":
                case "underground_passage":
                case "hallow_ground":
                    OfferCraftedRelicChoice(p, card); // the player chooses (Part 14)
                    break;
                case "bejeweled_chalice":
                    GainSpecificResourceFromDeck(p, ResourceType.Gold);
                    var r = DrawRelicCard();
                    if (r != null) p.RelicHand.Add(r);
                    break;
                case "forbidden_jar":
                    OfferForbiddenJar(p);
                    break;
                case "windmill":
                    OfferWindmill(p);
                    break;
                case "forest_clearing":
                    if (_forestClearingOwed)
                    {
                        _forestClearingOwed = false;
                        OfferForestClearingChoice(p);   // pay 1 Wood or 1 Stone, then gain 1 Wood and 1 Stone
                        break;
                    }
                    GainSpecificResourceFromDeck(p, ResourceType.Wood);
                    GainSpecificResourceFromDeck(p, ResourceType.Stone);
                    Log($"Forest Clearing: {p.DisplayName} gained 1 Wood and 1 Stone.");
                    break;
                case "dilapidated_bridge":
                case "abandoned_well":
                    // These cards' When Crafted effect is their Disassemble effect
                    for (int i = 0; i < card.DisassembleGain.Wood; i++) GainSpecificResourceFromDeck(p, ResourceType.Wood);
                    for (int i = 0; i < card.DisassembleGain.Stone; i++) GainSpecificResourceFromDeck(p, ResourceType.Stone);
                    for (int i = 0; i < card.DisassembleGain.Gold; i++) GainSpecificResourceFromDeck(p, ResourceType.Gold);
                    Log($"{card.Name}: {p.DisplayName} gained {card.DisassembleGain}.");
                    break;
                case "looted_vault":
                    for (int i = 0; i < 2; i++)
                    {
                        var drawn = DrawRelicCard();
                        if (drawn != null) p.RelicHand.Add(drawn);
                    }
                    // Then disassemble 1 of your relics (Hand or Table) for its resources
                    if (p.RelicHand.Count + p.TableRelics.Count > 0)
                    {
                        var vc = NewChoice("vault_disassemble", p.PlayerIndex, "Looted Vault", "Disassemble 1 of your relic cards (Hand or Table) for its resources.");
                        foreach (var hr in p.RelicHand) { AddOption(vc, $"Hand: {hr.Name} (gain {DisassembleLabel(hr)})", true); vc.Cards.Add(hr); }   // Cards: hover shows each card
                        foreach (var tr in p.TableRelics) { AddOption(vc, $"Table: {tr.Name} (gain {DisassembleLabel(tr)})", true); vc.Cards.Add(tr); }
                        vc.CanSkip = false;
                    }
                    break;
            }

            RelicDiscardPile.Add(card);
        }

        // =====================================================================
        // 3. MAIN PHASE ACTIONS (Move, Battle, Loot, Recruit)
        // =====================================================================

        /// <summary>How many more of this player's units fit on the tile (6 per faction, 12 in all, at most 4 factions).</summary>
        public int RoomOnTile(HexTileState tile, int ownerPlayerIndex) =>
            CanAddUnitToTile(tile, ownerPlayerIndex)
                ? Math.Min(MaxUnitsPerFactionPerTile - tile.Units.Count(u => u.OwnerPlayerIndex == ownerPlayerIndex), MaxUnitsPerTile - tile.Units.Count)
                : 0;

        /// <summary>Why a unit of this player can't be added to the tile (null when it can).</summary>
        public string StackingProblem(HexTileState tile, int ownerPlayerIndex)
        {
            int mine = tile.Units.Count(u => u.OwnerPlayerIndex == ownerPlayerIndex);
            if (mine >= MaxUnitsPerFactionPerTile) return $"you already have {MaxUnitsPerFactionPerTile} units on {tile.Coord}, the most one faction can have on a tile";
            if (tile.Units.Count >= MaxUnitsPerTile) return $"{tile.Coord} already holds {MaxUnitsPerTile} units, the most any tile can hold";
            if (mine == 0 && tile.Units.Select(u => u.OwnerPlayerIndex).Distinct().Count() >= MaxFactionsPerTile)
                return $"{MaxFactionsPerTile} other factions already have units on {tile.Coord}, the most that can share a tile";
            return null;
        }

        public bool CanAddUnitToTile(HexTileState tile, int ownerPlayerIndex)
        {
            // Part 10 Line 175: Each tile can hold at most 6 units from the same faction.
            int mine = tile.Units.Count(u => u.OwnerPlayerIndex == ownerPlayerIndex);
            if (mine >= MaxUnitsPerFactionPerTile) return false;
            if (tile.Units.Count >= MaxUnitsPerTile) return false;   // 12 units in all
            // At most 4 factions' units can share a tile
            if (mine == 0 && tile.Units.Select(u => u.OwnerPlayerIndex).Distinct().Count() >= MaxFactionsPerTile) return false;
            return true;
        }

        /// <summary>Destinations a Move action from this tile could reach with these units (for highlighting).</summary>
        public List<HexCoord> LegalMoveDestinations(HexCoord fromCoord, ICollection<string> onlyUnitIds = null) =>
            Board.Keys.Where(c => ValidateMove(fromCoord, c, onlyUnitIds, false, out _, out _)).ToList();

        static bool IsPlant(UnitInstance u) => u.Definition.Id == "blooming_briar" || u.Definition.Id == "thorned_seed";

        /// <summary>The only ground the Briared Flower's pieces (the Blooming Briar, Thorned Saplings, Thorn Seed Tokens) can be on:
        /// a forest tile or any Fallen Leaves tile. Never a stream, ruin, Fire, Glacier, Miasma or Capybara Stream Tile.</summary>
        public static bool IsBriarGround(HexTileState t) =>
            t != null && (IsFallenLeaves(t) ||
                          (t.BaseTerrain == TileTerrainType.Forest && t.Overlay == FactionOverlayTileType.None));

        private bool ValidateMove(HexCoord fromCoord, HexCoord toCoord, ICollection<string> onlyUnitIds, bool log,
                                  out List<UnitInstance> movableUnits, out int actionCost)
        {
            movableUnits = null;
            actionCost = 1;
            var mp = MoveActionProblem();
            if (mp != null) { if (log) Nope(mp); return false; }
            if (!Board.TryGetValue(fromCoord, out var fromTile) || !Board.TryGetValue(toCoord, out var toTile)) return false;

            var p = Players[CurrentTurnPlayerIndex];
            movableUnits = fromTile.Units.Where(u =>
                u.OwnerPlayerIndex == p.PlayerIndex &&
                !u.CannotMoveThisTurn &&
                u.StimTurns != 1 &&                // a Stimulant crash: no moving this turn
                u.Definition.Id != "platy_pope" && // Platy-Pope is Unyielding (cannot move)
                !(u.Definition.Id == "blooming_briar" && u.HasMovedThisTurn) && // Rooted in Place: 1 tile per turn
                !IsRooted(u) &&                                                  // the Chrysalis and Ensnared never move themselves
                (onlyUnitIds == null || onlyUnitIds.Count == 0 || onlyUnitIds.Contains(u.InstanceId)) // "any number of your units"
            ).ToList();

            // All At Once: energy is how many times a unit can move each round
            if (AllAtOnce && CurrentPhase == TurnPhase.MainPhase && movableUnits.Count > 0)
            {
                movableUnits = movableUnits.Where(u => EnergyLeft(u) > 0).ToList();
                if (movableUnits.Count == 0)
                {
                    if (log) Nope($"your units on {fromCoord} have no energy left this round (energy is how many times a unit can move each round; a group that ran into enemy units is spent).");
                    return false;
                }
            }

            // The Blooming Briar and its Thorned Saplings are plants: they only move onto plain forest tiles
            bool forestForPlants = toTile.EffectiveTerrain == TileTerrainType.Forest && toTile.Overlay != FactionOverlayTileType.Fire && !IsGlacier(toTile);
            if (!forestForPlants && movableUnits.Any(IsPlant))
            {
                movableUnits = movableUnits.Where(u => !IsPlant(u)).ToList();
                if (movableUnits.Count == 0)
                {
                    if (log) Nope("the Blooming Briar and Thorned Saplings can only move onto forest tiles (not fire, stream, ruin or glacier tiles).");
                    return false;
                }
            }

            if (movableUnits.Count == 0)
            {
                if (log) Nope(fromTile.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex)
                    ? $"none of your units on {fromCoord} can move right now (they already moved, are rooted, or can't move)."
                    : $"you have no units on {fromCoord}.");
                return false;
            }

            // Part 10 Line 177: Stacking Limit (cannot move units onto a tile if it would put more than 6 of your units there)
            int existingFriendly = toTile.Units.Count(u => u.OwnerPlayerIndex == p.PlayerIndex);
            int maxMovable = MaxUnitsPerFactionPerTile - existingFriendly;
            if (maxMovable <= 0)
            {
                if (log) Nope($"Stacking Limit (Part 10): Cannot move onto {toCoord} because you already have 6 units there!");
                return false;
            }
            maxMovable = Math.Min(maxMovable, MaxUnitsPerTile - toTile.Units.Count);
            if (maxMovable <= 0)
            {
                if (log) Nope($"Stacking Limit (Part 10): {toCoord} already holds {MaxUnitsPerTile} units, the most any tile can hold.");
                return false;
            }
            if (movableUnits.Count > maxMovable)
                movableUnits = movableUnits.Take(maxMovable).ToList();
            // Part 10: at most 4 factions' units on a tile
            if (existingFriendly == 0 && toTile.Units.Select(u => u.OwnerPlayerIndex).Distinct().Count() >= MaxFactionsPerTile)
            {
                if (log) Nope($"Stacking Limit (Part 10): {MaxFactionsPerTile} other factions already have units on {toCoord}, the most that can share a tile.");
                return false;
            }

            bool unrestricted = false;

            // Thoracic Hinges: enemies need 2 Main phase actions to enter a tile with the Queen's Chrysalis

            // Goat Cabal Suspicion: enemies need at least as many units as the Goats on a Summoning Circle tile
            if (!unrestricted && toTile.Building != null && toTile.Building.Type == BuildingType.SummoningCircle && toTile.Building.OwnerPlayerIndex != p.PlayerIndex)
            {
                int goats = toTile.Units.Count(u => u.OwnerPlayerIndex == toTile.Building.OwnerPlayerIndex && u.Definition.Id == "goat");
                if (movableUnits.Count < goats)
                {
                    if (log) Nope($"Suspicion: you need at least {goats} units to move onto that Summoning Circle.");
                    return false;
                }
            }



            // (Gluttony Tokens no longer hold units in place: they lure them in during the Horde's End phase.)

            int dist = HexCoord.Distance(fromCoord, toCoord);
            int maxDist = 1;
            // Capybara Semiaquatic: 2 Stream Tiles
            if (p.Faction.Id == FactionId.CapybaraCaravan && fromTile.EffectiveTerrain == TileTerrainType.Stream && toTile.EffectiveTerrain == TileTerrainType.Stream)
                maxDist = 2;
            // Carnivorous Queen herself (moving alone, not her Larvae): one Move action can cover 2 forest tiles (the tile between must be forest too)
            if (p.Faction.Id == FactionId.CarnivorousQueen && movableUnits.All(IsQueen) && fromTile.EffectiveTerrain == TileTerrainType.Forest && toTile.EffectiveTerrain == TileTerrainType.Forest &&
                fromCoord.GetNeighbors().Any(m => Board.TryGetValue(m, out var mt) && mt.EffectiveTerrain == TileTerrainType.Forest &&
                                                  HexCoord.Distance(m, toCoord) == 1 && WallBetween(fromCoord, m) == null && WallBetween(m, toCoord) == null))
                maxDist = 2;
            // Curly Tail Thirst for Glory Lv2+ or Supply Line Network
            if (p.Faction.Id == FactionId.CurlyTail)
            {
                if (p.CurlyTailThirstForGlory >= 2 && movableUnits.Any(u => u.Definition.Id == "curly_tail"))
                    maxDist = 2;
                // linked War Parties (within 2 tiles of each other): one Move
                if (!fromTile.Coord.Equals(toTile.Coord) && RoadReach(fromCoord, p.PlayerIndex).Contains(toCoord))
                    maxDist = 99;
            }
            // the Chicken Consul's roads, bridges and Fortresses: one network, travelled in a single Move (at most 4 road or bridge steps)
            if (p.Faction.Id == FactionId.Kaiser && !fromTile.Coord.Equals(toTile.Coord) && RoadReach(fromCoord, p.PlayerIndex).Contains(toCoord))
                maxDist = 99;
            // A Topaz shiny: its holder moves 2 tiles when it moves alone
            if (movableUnits.Count == 1 && Shinies.Count > 0 && ShinyOf(movableUnits[0]) is Shiny ts && ts.Gem == GemType.Topaz)
                maxDist = Math.Max(maxDist, 2);
            // the Cockatrice: +1 move for each Topaz in its Gizzard
            if (movableUnits.Count == 1 && movableUnits[0].Definition.Id == "cockatrice")
                maxDist += GizzardCount(p, GemType.Topaz);
            // Kaiser Cavalry (Charge): a Move made only with Cavalry goes 2 tiles
            if (p.Faction.Id == FactionId.Kaiser && movableUnits.All(u => u.Definition.Id == "cavalry"))
                maxDist = Math.Max(maxDist, 2);
            // Platypus Crusader Lv3+: Move action made only with Crusaders may move up to 2 tiles (Line 575)
            if (p.Faction.Id == FactionId.PlatypusPapacy && p.PlatyPopeLevel >= 3 && movableUnits.All(u => u.Definition.Id == "crusader"))
                maxDist = 2;
            // Leather Boots on Brute: every unit moving off his tile gets +1 tile
            if (fromTile.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex && u.EquippedItems.Any(e => e.BonusMove > 0)))
                maxDist += 1;
            // Clay Edict: +1 tile movement when every moving unit has it
            if (movableUnits.All(u => u.ClayEdictTurns > 0))
                maxDist += 1;
            // Tanukis move 1 extra tile when they move onto a Fallen Leaves tile
            if (p.Faction.Id == FactionId.TroubleMakingTanukis && IsFallenLeaves(toTile))
                maxDist += 1;
            // Rooted in Place: the Blooming Briar only moves 1 tile
            if (movableUnits.Any(u => u.Definition.Id == "blooming_briar"))
                maxDist = 1;
            // The Briar's plants only ever stand on forest or Fallen Leaves tiles
            if (movableUnits.Any(IsPlant) && !IsBriarGround(toTile))
            {
                if (log) Nope("The Blooming Briar and Thorned Saplings can only move onto forest or Fallen Leaves tiles.");
                return false;
            }

            if (dist == 0 || dist > maxDist)
            {
                if (log) Nope(dist == 0 ? "pick a different tile to move to." : $"{toCoord} is {dist} tiles away and these units can move {maxDist} tile{(maxDist == 1 ? "" : "s")}.");
                return false;
            }
            // Iceberg Walls: no unit moves across one (the Supply Line network jumps between its own tiles)
            if (!unrestricted && maxDist < 99 && !PathFreeOfWalls(fromCoord, toCoord, maxDist))
            {
                if (log) Nope($"an Iceberg Wall blocks the way to {toCoord}.");
                return false;
            }
            // Horned Beast's Subservience, restriction 1: movements cost 1 more action
            if (HasRestriction(p, 1))
            {
                actionCost++;
                if (MainPhaseActionsRemaining < actionCost)
                {
                    if (log) Nope($"Subservience: moving costs {actionCost} actions this turn.");
                    return false;
                }
            }
            return true;
        }

        public bool TryMoveUnits(HexCoord fromCoord, HexCoord toCoord, ICollection<string> onlyUnitIds = null)
        {
            if (!ValidateMove(fromCoord, toCoord, onlyUnitIds, true, out var movableUnits, out int actionCost)) return false;
            var p = Players[CurrentTurnPlayerIndex];
            var fromTile = Board[fromCoord];
            var toTile = Board[toCoord];

            foreach (var u in movableUnits)
            {
                fromTile.Units.Remove(u);
                toTile.Units.Add(u);
                u.HasMovedThisTurn = true;
                NoteMoveAction(u, fromCoord, toCoord);
                u.IsGuest = BecomesGuestOnArrival(toTile, u.OwnerPlayerIndex, u.Definition.Id);   // leaving its tile ends guest status
            }
            if (movableUnits.Any(u => u.IsGuest && p.Faction.Id != FactionId.CapybaraCaravan))
                Reaction(Players.FirstOrDefault(pl => pl.Faction != null && pl.Faction.Id == FactionId.CapybaraCaravan), "Watering Hole",
                    $"{p.DisplayName}'s units moved onto {toCoord}, a Capybara Wallow (or the Riverkeeper's tile), and became Guests. The Capybaras score Customary Greeting for them.");
            if (movableUnits.Any(u => u.Definition.Id == "riverkeeper")) WelcomeGuestsAtRiverkeeper(toTile);

            // Trouble Making Tanukis: The Coin Hunt (compulsory - Line 614) & Shrine Coin Scoring (+2 Authority - Line 612)
            if (p.Faction.Id == FactionId.TroubleMakingTanukis)
            {
                MoveAndScoreTanukiCoin(fromTile, toTile, p.PlayerIndex);
            }

            // Fallen Leaves Flipping when an enemy group ends a Move action on an unflipped Fallen Leaves tile (Lines 626-629)
            FlipFallenLeaves(toTile, p.PlayerIndex, false);

            // Entering a Fire Tile: 1 of the moving player's units takes 1 HP (Faction 6)
            if (p.Faction.Id != FactionId.FirestartingSquirrels)
                ApplyFireEntryDamage(toTile, movableUnits, p.PlayerIndex);

            // Martyrdom (Faction 3): Pilgrims that end a Move action on a tile with enemy units MAY be removed
            if (p.Faction.Id == FactionId.PlatypusPapacy && toTile.Units.Any(u => u.OwnerPlayerIndex != p.PlayerIndex) &&
                movableUnits.Any(u => u.Definition.Id == "pilgrim" && toTile.Units.Contains(u)))
                OfferMartyrdom(p, toTile);

            // The Capybara Trader arriving on a tile with enemy units opens its stall to them
            if (p.Faction.Id == FactionId.CapybaraCaravan && toTile.Units.Any(u => u.OwnerPlayerIndex != p.PlayerIndex) &&
                movableUnits.Any(u => u.Definition.Id == "capybara_trader" && toTile.Units.Contains(u)))
                OfferTraderVisit(p, toTile);

            // (Roads and Bridges were removed from the Chicken Consul in 0.8.19: nobody lays them any more.)

            // Moving onto the Capybara Trader's tile opens his stall to the mover
            if (p.Faction.Id != FactionId.CapybaraCaravan && movableUnits.Any(u => toTile.Units.Contains(u)))
            {
                var capyP = Players.FirstOrDefault(pl => pl.Faction != null && pl.Faction.Id == FactionId.CapybaraCaravan);
                if (capyP != null && toTile.Units.Any(u => u.OwnerPlayerIndex == capyP.PlayerIndex && u.Definition.Id == "capybara_trader"))
                    OfferTraderPurchase(capyP, p.PlayerIndex, $"Your units moved onto the tile with {capyP.DisplayName}'s Capybara Trader.");
            }

            if (FreeMoveActions > 0 && actionCost == 1) FreeMoveActions--;
            else MainPhaseActionsRemaining -= actionCost;
            Log($"{p.DisplayName} moved {movableUnits.Count} unit(s) from {fromCoord} to {toCoord}. ({MainPhaseActionsRemaining} {(AllAtOnce ? "movements" : "actions")} left)");
            AaoAfterMove(toTile, movableUnits, p.PlayerIndex);
            // The Cockatrice's shinies: another faction picks up a Shiny Token; the Cockatrice turns Impulsive after its moves
            ShinyPickUp(p, toTile, movableUnits);
            if (IsCockatrice(p) && movableUnits.Any(u => u.Definition.Id == "cockatrice" && toTile.Units.Contains(u))) CockatriceImpulsive(p);
            OnStateChanged?.Invoke();
            return true;
        }

        /// <summary>A hidden Fallen Leaves tile flips when another faction's units end a Move on it, or are pushed onto it.</summary>
        private void FlipFallenLeaves(HexTileState toTile, int seat, bool pushed)
        {
            var p = Players[seat];
            var toCoord = toTile.Coord;
            if (toTile.Overlay == FactionOverlayTileType.FallenLeaf_Unflipped && p.Faction.Id != FactionId.TroubleMakingTanukis)
            {
                var tanukiOwner = Players.FirstOrDefault(pl => pl.Faction.Id == FactionId.TroubleMakingTanukis);
                bool isTrap = toTile.LeafIsTrap; // decided when the tile was placed from the Tanuki player's supply

                if (isTrap)
                {
                    toTile.Overlay = FactionOverlayTileType.FallenLeaf_Trap;
                    // "all enemy units on this tile cannot move, and cannot be moved by effects, for the rest of this
                    // turn and during that enemy's next turn" (the enemy is the player who moved onto it)
                    foreach (var u in toTile.Units.Where(x => x.OwnerPlayerIndex == p.PlayerIndex))
                    {
                        u.CannotMoveThisTurn = true;
                        u.IsTrapped = true;
                        u.TrapLeafTurnsRemaining = 1;
                    }
                    Log($"TRAP LEAF flipped at {toCoord}! Enemy units are immobilized for this turn and their next turn!");
                    Reaction(tanukiOwner, "Trap Leaf", $"{p.DisplayName}" + (pushed ? " was pushed onto" : " ended a move on") + $" a hidden Fallen Leaves tile at {toCoord}. It was a Trap Leaf: their units there can't move or be moved for the rest of this turn and their next turn.");
                }
                else
                {
                    toTile.Overlay = FactionOverlayTileType.FallenLeaf_Prank;
                    if (!toTile.Tokens.Any(t => t.Type == TokenType.Coin) && toTile.Tokens.Count < 2)
                    {
                        PlaceToken(toCoord, TokenType.Coin, tanukiOwner ?? p);
                        Log($"PRANK LEAF flipped at {toCoord}! Placed 1 Coin Token from supply!");
                        Reaction(tanukiOwner, "Prank Leaf", $"{p.DisplayName}" + (pushed ? " was pushed onto" : " ended a move on") + $" a hidden Fallen Leaves tile at {toCoord}. It was a Prank Leaf: a Coin Token was dropped there for the Tanukis.");
                        if (toTile.Building != null && toTile.Building.Type == BuildingType.Shrine && tanukiOwner != null)
                        {
                            toTile.Tokens.RemoveAll(t => t.Type == TokenType.Coin);
                            AwardAuthority(tanukiOwner.PlayerIndex, 3, "Coin Scored at Shrine");
                        }
                    }
                }
            }

        }

        /// <summary>Tanukis carry up to 2 Coin Tokens with them; a tile still holds at most 2 tokens.</summary>
        /// <summary>A Coin Token guarded by 3 or more units of one enemy faction can't be picked up by the Tanukis.</summary>
        public bool CoinGuarded(HexTileState t, int tanukiPlayerIndex) =>
            t.Units.Where(u => u.OwnerPlayerIndex != tanukiPlayerIndex).GroupBy(u => u.OwnerPlayerIndex).Any(g => g.Count() >= 3);

        private void MoveAndScoreTanukiCoin(HexTileState fromTile, HexTileState toTile, int tanukiPlayerIndex)
        {
            if (CoinGuarded(fromTile, tanukiPlayerIndex))
            {
                if (fromTile.Tokens.Any(t => t.Type == TokenType.Coin))
                    Log($"The Coin Token at {fromTile.Coord} is guarded by 3 or more enemy units of one faction: the Tanukis can't pick it up.");
                return;
            }
            for (int carried = 0; carried < 2; carried++)
            {
                var coin = fromTile.Tokens.FirstOrDefault(t => t.Type == TokenType.Coin);
                if (coin == null) return;
                bool shrine = toTile.Building != null && toTile.Building.Type == BuildingType.Shrine && toTile.Building.OwnerPlayerIndex == tanukiPlayerIndex;
                if (!shrine && toTile.Tokens.Count >= 2) return;
                fromTile.Tokens.Remove(coin);
                if (shrine) AwardAuthority(tanukiPlayerIndex, 3, "Coin Token Delivered to Shrine");
                else toTile.Tokens.Add(coin);
            }
        }

        /// <summary>Could the turn player Loot this tile right now? (Used for the green tiles too.)</summary>
        public bool CanLootTile(HexCoord coord)
        {
            if (PendingBattle != null || PendingChoice != null) return false;
            if (AllAtOnce) return false;   // All At Once: looting happens in the Draw phase, not as a Main action
            if (CurrentPhase != TurnPhase.MainPhase || MainPhaseActionsRemaining <= 0) return false;
            if (!Board.TryGetValue(coord, out var tile) || tile.LootedThisTurn) return false;

            var p = Players[CurrentTurnPlayerIndex];
            bool hasMyUnits = tile.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex);
            bool hasEnemyPieces = HasBlockingEnemyUnits(tile, p) ||
                                  BuildingBlocksLoot(tile, p) ||
                                  tile.Tokens.Any(tk => tk.OwnerPlayerIndex != p.PlayerIndex && tk.Type != TokenType.Coin);
            if (!hasMyUnits || hasEnemyPieces) return false;
            // Glacier Tiles: Penguins loot them with Ice Fishing; anyone else chips off 1 Stone
            if (IsGlacier(tile))
                return p.Faction.Id != FactionId.GlacierKingdom || Has(tile, p, "penguin");
            // Fire Tiles: only the Squirrels can loot them, and only for Charcoal.
            if (tile.Overlay == FactionOverlayTileType.Fire)
                return p.Faction.Id == FactionId.FirestartingSquirrels && tile.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex && (u.Definition.Id == "squirrel" || u.Definition.Id == "pyromaniac")) &&
                       p.ResourcePile.Count(r => r == ResourceType.Charcoal) < 6;   // spent Charcoal returns to the 6-card supply
            return true;
        }

        /// <summary>What the last loot gave, for the looting player's notice (not part of the game state).</summary>
        public string LastLootResult;

        public bool TryLootTile(HexCoord coord)
        {
            if (!CanLootTile(coord)) return Nope(LootProblem(coord));
            var p = Players[CurrentTurnPlayerIndex];
            int resBefore = p.ResourcePile.Count, relicsBefore = p.RelicHand.Count;
            bool ok = LootTileInner(coord);
            if (ok)
            {
                // Looting always gives something: if the decks ran dry, take any resource instead
                if (p.ResourcePile.Count <= resBefore && p.RelicHand.Count <= relicsBefore)
                {
                    var r = DrawRandomResourceCard();
                    p.ResourcePile.Add(r);
                    Log($"{p.DisplayName}'s loot came up empty, so they drew 1 {r} instead.");
                }
                var gained = new List<string>();
                foreach (var g in p.ResourcePile.Skip(resBefore).GroupBy(x => x)) gained.Add($"{g.Count()} {g.Key}");
                foreach (var c in p.RelicHand.Skip(relicsBefore)) gained.Add($"the relic card '{c.Name}'");
                LastLootResult = gained.Count > 0 ? $"Looted {coord}: you got {string.Join(", ", gained)}." : null;
                OnLooted?.Invoke(p.PlayerIndex, coord, p.ResourcePile.Skip(resBefore).ToList(), Math.Max(0, p.RelicHand.Count - relicsBefore));
                OnStateChanged?.Invoke();
            }
            return ok;
        }

        private bool LootTileInner(HexCoord coord)
        {
            var tile = Board[coord];
            var p = Players[CurrentTurnPlayerIndex];

            if (tile.Overlay == FactionOverlayTileType.Fire)
            {
                p.ResourcePile.Add(ResourceType.Charcoal);
                tile.LootedThisTurn = true;
                MainPhaseActionsRemaining--;
                Log($"{p.DisplayName} looted the Fire Tile at {coord} -> Gained 1 Charcoal.");
                OnStateChanged?.Invoke();
                return true;
            }

            // Glacier Kingdom: the Frozen Harbor gives a Penguin 1 Gold; Ice Fishing is a random 50/50 between Stone and Gold
            if (IsGlacier(tile))
            {
                if (p.Faction.Id != FactionId.GlacierKingdom)
                {
                    GainSpecificResourceFromDeck(p, ResourceType.Stone);   // other factions only chip off Stone
                    Log($"{p.DisplayName} chipped 1 Stone off the Glacier Tile at {coord}.");
                }
                else if (tile.Building != null && tile.Building.Type == BuildingType.FrozenHarbor && tile.Building.OwnerPlayerIndex == p.PlayerIndex)
                {
                    GainSpecificResourceFromDeck(p, ResourceType.Gold);
                    Log($"{p.DisplayName}'s Penguins fished at the Frozen Harbor ({coord}) -> Gained 1 Gold.");
                }
                else
                {
                    var r = _rng.Next(2) == 0 ? ResourceType.Stone : ResourceType.Gold;
                    GainSpecificResourceFromDeck(p, r);
                    Log($"{p.DisplayName} went Ice Fishing at {coord} -> Gained 1 {r}.");
                }
                tile.LootedThisTurn = true;
                MainPhaseActionsRemaining--;
                OnStateChanged?.Invoke();
                return true;
            }

            // Check Rusty Shovel Traded Good card (draw 3 resources and end loot)
            var shovel = p.PurchasedTradedGoods.FirstOrDefault(tg => tg.Id == "tg_rusty_shovel");
            if (shovel != null)
            {
                p.PurchasedTradedGoods.Remove(shovel);
                TradedGoodsDiscard.Add(shovel);
                TradedGoodUsed(p, shovel);
                for (int i = 0; i < 3; i++) p.ResourcePile.Add(DrawRandomResourceCard());
                tile.LootedThisTurn = true;
                MainPhaseActionsRemaining--;
                Log($"{p.DisplayName} used Rusty Shovel while looting {coord} -> Drew 3 Resources!");
                OnStateChanged?.Invoke();
                return true;
            }

            // Part 6 Lines 144-147: Exact Loot table for Core Rulebook: Eight Faction Edition:
            // - Fallen Leaves tile (flipped or unflipped): gain 1 Wood (only Wood) (Line 147 & Line 624)
            // - Forest tile: draw the top card of the resource deck into your Resource Pile (Line 144)
            // - Stream tile: roll a d6 -> Odd: gain 1 Stone. Even: gain 1 Gold (Line 145)
            // - Ruin tile: 1 Stone
            if (tile.EffectiveTerrain == TileTerrainType.Miasma)
            {
                // a Miasma Tile (anyone can loot it): 1 Wood, 1 Stone or 1 Gold at random
                var r = new[] { ResourceType.Wood, ResourceType.Stone, ResourceType.Gold }[_rng.Next(3)];
                GainSpecificResourceFromDeck(p, r);
                Log($"{p.DisplayName} looted the Miasma Tile at {coord} -> Gained 1 {r}.");
            }
            else if (tile.Overlay == FactionOverlayTileType.FallenLeaf_Unflipped ||
                tile.Overlay == FactionOverlayTileType.FallenLeaf_Trap ||
                tile.Overlay == FactionOverlayTileType.FallenLeaf_Prank)
            {
                GainSpecificResourceFromDeck(p, ResourceType.Wood);
                Log($"{p.DisplayName} looted Fallen Leaves Tile {coord} -> Gained 1 Wood.");
            }
            else if (tile.EffectiveTerrain == TileTerrainType.Forest)
            {
                var res = DrawRandomResourceCard();
                p.ResourcePile.Add(res);
                Log($"{p.DisplayName} looted Forest Tile {coord} -> Drew 1 {res}.");
            }
            else if (tile.EffectiveTerrain == TileTerrainType.Stream)
            {
                int roll = EffectRoll(p.PlayerIndex, "Looting a stream: odd = 1 Stone, even = 1 Gold");
                if (roll % 2 == 1)
                {
                    GainSpecificResourceFromDeck(p, ResourceType.Stone);
                    Log($"{p.DisplayName} looted Stream Tile {coord} (rolled {roll} - Odd) -> Gained 1 Stone.");
                }
                else
                {
                    GainSpecificResourceFromDeck(p, ResourceType.Gold);
                    Log($"{p.DisplayName} looted Stream Tile {coord} (rolled {roll} - Even) -> Gained 1 Gold.");
                }
            }
            else if (tile.EffectiveTerrain == TileTerrainType.Ruin)
            {
                // a ruin always gives Stone (since 0.8.16; relic cards come from Quarrying it instead)
                GainSpecificResourceFromDeck(p, ResourceType.Stone);
                Log($"{p.DisplayName} looted Ruin Tile {coord} -> Gained 1 Stone.");
            }

            tile.LootedThisTurn = true;
            MainPhaseActionsRemaining--;
            OnStateChanged?.Invoke();
            return true;
        }

        public bool TryRecruit()
        {
            if (AllAtOnce)
            {
                if (PendingBattle != null || PendingChoice != null) return Nope("finish the battle or choice in progress first.");
                if (CurrentPhase != TurnPhase.ExcavationPhase) return Nope("in Rapidfire you Recruit in your Preparation phase, once a turn.");
                if (_aaoRecruited) return Nope("you already recruited this turn (Rapidfire: once in each Preparation phase).");
                if (AaoUsesRecruitPopup(Players[CurrentTurnPlayerIndex])) return AaoOfferRecruit(Players[CurrentTurnPlayerIndex]);   // pick a unit for each building
                int keep = MainPhaseActionsRemaining;
                bool done = TryRecruitInner();
                MainPhaseActionsRemaining = keep;   // Recruit costs no movement
                if (done) _aaoRecruited = true;
                return done;
            }
            var mp = MainActionProblem();
            if (mp != null) return Nope(mp);
            return TryRecruitInner();
        }

        /// <summary>All At Once: whether this seat can still Recruit in this Preparation phase.</summary>
        public bool AaoCanRecruit => AllAtOnce && CurrentPhase == TurnPhase.ExcavationPhase && !_aaoRecruited && PendingBattle == null && PendingChoice == null;

        bool TryRecruitInner()
        {
            int cap = AllAtOnce ? AaoRecruitCap : int.MaxValue;   // All At Once: at most 3 units a Recruit
            var p = Players[CurrentTurnPlayerIndex];
            if (p.Faction.Id == FactionId.Necromouser) return Nope("the Necromouser has no buildings, so it can't Recruit. Use Necromancy instead."); // Necro-mouser has no building and cannot recruit
            if (p.Faction.Id == FactionId.Kaiser) return TryKaiserRecruit(p);
            if (p.Faction.Id == FactionId.Cockatrice) return TryHatch(p);
            if (p.Faction.Id == FactionId.ShrewdNegotiators) return TryNegotiatorRecruit(p);

            var myBuildingTiles = Board.Values.Where(t => t.Building != null && t.Building.OwnerPlayerIndex == p.PlayerIndex).ToList();
            if (myBuildingTiles.Count == 0) return Nope("Recruit places units at your buildings, and you have none on the board.");

            var basicUnit = p.Faction.Id == FactionId.CarnivorousQueen ? p.Faction.Units.FirstOrDefault(u => u.Id == "larvae")
                                                                        : p.Faction.Units.FirstOrDefault(u => !u.IsSpecialUnit);
            if (basicUnit == null) return false;
            if (p.Faction.Id == FactionId.CarnivorousQueen)   // the Queen recruits at her Chrysalises only
                myBuildingTiles = myBuildingTiles.Where(t => t.Building.Type == BuildingType.Chrysalis).ToList();

            int totalSpawned = 0;
            if (p.Faction.Id == FactionId.CarnivorousQueen)   // the Queen's Recruit lays 1 Egg Token at each Chrysalis
            {
                int eggs = 0;
                foreach (var tile in myBuildingTiles)
                    if (eggs < cap && TokenSupplyLeft(p, TokenType.Egg) > 0 && CanPlaceTokenOn(tile, TokenType.Egg)) { PlaceToken(tile.Coord, TokenType.Egg, p); eggs++; }
                if (eggs == 0) return Nope("Recruit lays an Egg Token at each Chrysalis, and none of them has room (or all 8 Egg Tokens are on the board).");
                MainPhaseActionsRemaining--;
                Log($"{p.DisplayName} used Recruit -> Laid {eggs} Egg Token(s) at their Chrysalis tiles.");
                OnStateChanged?.Invoke();
                return true;
            }
            foreach (var tile in myBuildingTiles)
            {
                if (totalSpawned >= cap) break;
                if (p.Faction.Id == FactionId.PlatypusPapacy)
                {
                    // Part 15 Faction 3 Lines 563-573: Platy-Pope Level Meter stacks!
                    // Lv0: 1 Pilgrim. Lv1+: also 1 Crusader. Lv3+: also 2 more Crusaders (total 1 Pilgrim + 3 Crusaders at Lv3+).
                    totalSpawned += SpawnUnit(tile.Coord, "pilgrim", p, 1).Count;
                    if (p.PlatyPopeLevel >= 1 && totalSpawned < cap)
                        totalSpawned += SpawnUnit(tile.Coord, "crusader", p, 1).Count;
                    if (p.PlatyPopeLevel >= 3 && totalSpawned < cap)
                        totalSpawned += SpawnUnit(tile.Coord, "crusader", p, System.Math.Min(2, cap - totalSpawned)).Count;
                }
                else
                {
                    // the Toadstool Apothecaries' Recruit hatches 2 Frogs at each Garden
                    int per = p.Faction.Id == FactionId.ToadstoolApothecaries ? 2 : 1;
                    totalSpawned += SpawnUnit(tile.Coord, basicUnit.Id, p, System.Math.Min(per, cap - totalSpawned)).Count;
                }
            }

            // nothing could be placed (no room at the buildings, or the supply is empty): the action isn't spent
            if (totalSpawned == 0)
                return Nope("Recruit couldn't place any units: your recruitment buildings have no room, or those units are all on the board. No action was used.");

            MainPhaseActionsRemaining--;
            Log($"{p.DisplayName} used Recruit -> Placed {totalSpawned} unit(s) across {myBuildingTiles.Count} recruitment building(s).");
            OnStateChanged?.Invoke();
            return true;
        }

        // =====================================================================
        // Part 12 & Part 13: 5-PHASE 2D6 BATTLE RESOLUTION & ISOLATED PIECE REMOVAL
        // =====================================================================

        // =====================================================================
        // PART 12 BATTLES (staged so players choose whether to use relic cards)
        // =====================================================================

        /// <summary>
        /// Starts a battle on a tile. Part 13 removals (isolated buildings, tokens, tiles) resolve immediately.
        /// Unit battles run as a staged PendingBattle: whenever a player holds a relic card (or trait) that
        /// "may" be used at the current battle timing, the engine pauses, raises OnBattleDecisionRequired,
        /// and waits for RespondToBattleDecision(bool). Returns the report if the battle finished synchronously,
        /// otherwise null (watch OnBattleResolved).
        /// </summary>
        /// <summary>Set while re-starting a battle after the attacker chose whom to attack on a tile with Ensnared: 1 = the Ensnared, 2 = the others.</summary>
        int _ensnaredBattleMode;

        public BattleReport TryBattleOnTile(HexCoord coord, int targetDefenderPlayerIndex = -1, bool consumesMainPhaseAction = true)
        {
            if (PendingBattle != null) return NopeBattle("finish the battle first.");
            if (PendingChoice != null) return NopeBattle("finish the current choice first.");
            if (CurrentPhase != TurnPhase.MainPhase) return NopeBattle("Battle is a Main phase action.");
            if (AllAtOnce && consumesMainPhaseAction && AaoStep != AllAtOnceStep.Battle)
                return NopeBattle("in Rapidfire, battles happen in the Battle phase: move onto an enemy's tile in the Strategy phase, and the battle is settled after everyone has moved.");
            if (consumesMainPhaseAction && MainPhaseActionsRemaining <= 0 && ExtraBattleActions <= 0) return NopeBattle("you have no Main phase actions left this turn.");
            if (!Board.TryGetValue(coord, out var tile)) return null;

            var attacker = Players[CurrentTurnPlayerIndex];
            // The Chrysalis and Ensnared never attack
            var attackerUnits = tile.Units.Where(u => u.OwnerPlayerIndex == attacker.PlayerIndex && !IsRooted(u) && u.StimTurns != 1).ToList();   // (a Stimulant crash: no attacking)
            // Peaceful (Capybara Caravan): the Capybara Trader never attacks (the other capybaras still can)
            if (attacker.Faction.Id == FactionId.CapybaraCaravan)
            {
                bool hadTrader = attackerUnits.Any(u => u.Definition.Id == "capybara_trader");
                attackerUnits.RemoveAll(u => u.Definition.Id == "capybara_trader");
                if (attackerUnits.Count == 0 && hadTrader) return NopeBattle("Peaceful: the Capybara Trader never attacks. Another of your units has to start the battle.");
            }
            if (attackerUnits.Count == 0) return NopeBattle($"you need your own units on {coord} to battle there (a Chrysalis or Ensnared can't attack).");

            // Find defender faction on this tile (the Hidden Queen can't be found)
            if (targetDefenderPlayerIndex < 0)
            {
                var enemyUnit = tile.Units.FirstOrDefault(u => u.OwnerPlayerIndex != attacker.PlayerIndex);
                if (enemyUnit != null)
                    targetDefenderPlayerIndex = enemyUnit.OwnerPlayerIndex;
                else if (tile.Building != null && tile.Building.OwnerPlayerIndex != attacker.PlayerIndex)
                    targetDefenderPlayerIndex = tile.Building.OwnerPlayerIndex;
                else if (tile.Tokens.Any(t => t.OwnerPlayerIndex != attacker.PlayerIndex && t.Type != TokenType.Coin))
                    targetDefenderPlayerIndex = tile.Tokens.First(t => t.OwnerPlayerIndex != attacker.PlayerIndex && t.Type != TokenType.Coin).OwnerPlayerIndex;
                else if ((tile.Overlay == FactionOverlayTileType.Miasma_Revealed || tile.Overlay == FactionOverlayTileType.Miasma_Hidden ||
                          tile.Overlay == FactionOverlayTileType.FallenLeaf_Trap || tile.Overlay == FactionOverlayTileType.FallenLeaf_Prank) &&
                         tile.OverlayOwnerPlayerIndex != attacker.PlayerIndex && tile.OverlayOwnerPlayerIndex >= 0)
                    targetDefenderPlayerIndex = tile.OverlayOwnerPlayerIndex;
            }

            if (targetDefenderPlayerIndex < 0 || targetDefenderPlayerIndex == attacker.PlayerIndex)
                return NopeBattle($"there is nothing of an enemy's on {coord} to battle.");

            var defender = Players[targetDefenderPlayerIndex];
            // (Ensnared turn back into the unit they were once HP damage is dealt to them: see RemoveUnitFromBoard)
            var defenderUnits = tile.Units.Where(u => u.OwnerPlayerIndex == defender.PlayerIndex).ToList();

            // Necro-mouser Cowardice (Line 678): Cannot be part of a battle or attacked if there are any skeletons or special units on his tile
            if (defender.Faction.Id == FactionId.Necromouser && defenderUnits.Count > 1)
            {
                defenderUnits.RemoveAll(u => u.Definition.Id == "necromouser");
            }

            // The Queen's Ensnared: the attacker chooses to battle the Ensnared (freeing them) or the Queen's other units there
            if (defender.Faction.Id == FactionId.CarnivorousQueen && defenderUnits.Any(u => u.Definition.Id == "ensnared") && defenderUnits.Any(u => u.Definition.Id != "ensnared"))
            {
                int mode = _ensnaredBattleMode; _ensnaredBattleMode = 0;
                if (mode == 0)
                {
                    var ch = NewChoice("ensnared_battle", attacker.PlayerIndex, "Who do you attack?",
                        $"{defender.DisplayName}'s Ensnared are on {coord}. Battle the Ensnared to free them (HP dealt to one turns it back into the unit it was), or attack the Queen's other units there and leave the Ensnared alone.");
                    ch.Coord = coord; ch.Number = defender.PlayerIndex; ch.UnitIds.Add(consumesMainPhaseAction ? "1" : "0");
                    AddOption(ch, $"Battle the Ensnared and free them ({defenderUnits.Count(u => u.Definition.Id == "ensnared")})");
                    AddOption(ch, $"Attack the other units ({string.Join(", ", defenderUnits.Where(u => u.Definition.Id != "ensnared").GroupBy(u => u.Definition.Name).Select(g => g.Count() > 1 ? $"{g.Count()} {g.Key}" : g.Key))})");
                    ch.CanSkip = true; ch.SkipLabel = "Cancel the battle";
                    OnStateChanged?.Invoke();
                    return null;
                }
                if (mode == 1) defenderUnits.RemoveAll(u => u.Definition.Id != "ensnared");
                else defenderUnits.RemoveAll(u => u.Definition.Id == "ensnared");
            }

            // Vanguard Devotion (Line 688): only when the Necromouser himself is the one defending in this battle
            // and a Vanguard is in range (on a tile adjacent to the battle tile). Vanguard and any other of
            // the Necromouser's units on the Vanguard's tile join the defense.
            if (defender.Faction.Id == FactionId.Necromouser && defenderUnits.Any(u => u.Definition.Id == "necromouser"))
            {
                foreach (var nCoord in coord.GetNeighbors())
                {
                    if (Board.TryGetValue(nCoord, out var adjTile) &&
                        adjTile.Units.Any(u => u.OwnerPlayerIndex == defender.PlayerIndex && u.Definition.Id == "the_vanguard"))
                    {
                        foreach (var ally in adjTile.Units.Where(u => u.OwnerPlayerIndex == defender.PlayerIndex))
                            if (!defenderUnits.Contains(ally)) defenderUnits.Add(ally);
                        Log($"Vanguard's Devotion triggered from {nCoord} to defend Necromouser!");
                    }
                }
            }

            // Deceivers: guests that attack a Capybara unit (the Trader, the Riverkeeper or any capybara)
            if (defender.Faction.Id == FactionId.CapybaraCaravan && defenderUnits.Count > 0)
                EndGuestStatus(attackerUnits, "attacked the Capybara Caravan");
            // the Capybaras attacking a guest: it stops being a guest, but it isn't a Deceiver (it did nothing wrong)
            if (attacker.Faction.Id == FactionId.CapybaraCaravan && defenderUnits.Any(u => u.IsGuest))
            {
                foreach (var g in defenderUnits.Where(u => u.IsGuest)) g.IsGuest = false;
                Log($"{attacker.DisplayName} attacked {defender.DisplayName}'s guests at {coord}: they are no longer guests (but not Deceivers).");
            }

            // Part 13: Removing Isolated Enemy Buildings, Tokens, and Removable Tiles (no dice rolled!)
            if (defenderUnits.Count == 0)
            {
                int canRemove = attackerUnits.Count;
                int removedCount = 0;
                int bonusCrusadeAuth = (attacker.Faction.Id == FactionId.PlatypusPapacy && attacker.CrusadeActive) ? 1 : 0;

                if (tile.Building != null && tile.Building.OwnerPlayerIndex == defender.PlayerIndex && canRemove > 0)
                {
                    Log($"{attacker.DisplayName} removed isolated {tile.Building.Type} at {coord}!");
                    if (tile.Building.Type == BuildingType.Wallow) EndGuestStatus(attackerUnits, "destroyed a Wallow");
                    int worth = BuildingWorth(tile.Building);
                    NoteBuildingDestroyed(tile);
                    tile.Building = null;
                    canRemove--;
                    removedCount++;
                    AwardAuthority(attacker.PlayerIndex, worth + bonusCrusadeAuth, "Removed Isolated Enemy Building");
                }
                while (canRemove > 0 && tile.Tokens.Any(t => t.OwnerPlayerIndex == defender.PlayerIndex && t.Type != TokenType.Coin))
                {
                    var tk = tile.Tokens.First(t => t.OwnerPlayerIndex == defender.PlayerIndex && t.Type != TokenType.Coin);
                    tile.Tokens.Remove(tk);
                    canRemove--;
                    removedCount++;
                    AwardAuthority(attacker.PlayerIndex, 1 + bonusCrusadeAuth, $"Removed Isolated {TokenNames.Of(tk.Type)} Token");
                }
                // Flipped Fallen Leaves or isolated Miasma Tile removal (Unflipped Fallen Leaves cannot be removed - Line 231)
                if (canRemove > 0 && tile.OverlayOwnerPlayerIndex == defender.PlayerIndex &&
                    (tile.Overlay == FactionOverlayTileType.Miasma_Revealed || tile.Overlay == FactionOverlayTileType.Miasma_Hidden ||
                     tile.Overlay == FactionOverlayTileType.FallenLeaf_Trap || tile.Overlay == FactionOverlayTileType.FallenLeaf_Prank))
                {
                    var oldOverlay = tile.Overlay;
                    bool wasTrap = (oldOverlay == FactionOverlayTileType.FallenLeaf_Trap);
                    tile.Overlay = FactionOverlayTileType.None;
                    canRemove--;
                    removedCount++;
                    if (oldOverlay == FactionOverlayTileType.FallenLeaf_Trap || oldOverlay == FactionOverlayTileType.FallenLeaf_Prank)
                    {
                        GainSpecificResourceFromDeck(attacker, ResourceType.Wood);   // Fallen Leaves give 1 Wood
                        Log($"{attacker.DisplayName} removed a Fallen Leaves tile -> Gained 1 Wood.");
                        if (wasTrap) AwardAuthority(attacker.PlayerIndex, 1 + bonusCrusadeAuth, "Destroyed a flipped Trap Fallen Leaves tile");
                    }
                    else AwardAuthority(attacker.PlayerIndex, 1, $"Removed Isolated {oldOverlay}");
                    if (defender.Faction.Id == FactionId.Necromouser)
                        defender.NecromouserCauldronDeadCount++;
                    if (defender.Faction.Id == FactionId.TroubleMakingTanukis &&
                        (oldOverlay == FactionOverlayTileType.FallenLeaf_Trap || oldOverlay == FactionOverlayTileType.FallenLeaf_Prank))
                    {
                        if (!tile.LeafIsStarter) defender.FallenLeavesStack.Add(wasTrap); // back to the Tanuki player's supply (the starting tile isn't part of it)
                        tile.LeafIsStarter = false;
                    }
                }

                if (removedCount > 0)
                {
                    if (consumesMainPhaseAction) SpendBattleAction();
                    OnStateChanged?.Invoke();
                }
                return null;
            }

            // Toadstool Apothecaries, Fragile: attacking their Frogs pops 3 of them and the battle ends before it starts
            if (FragileOnBattle(tile, attacker, defender))
            {
                if (consumesMainPhaseAction) SpendBattleAction();
                OnStateChanged?.Invoke();
                return null;
            }

            // (the Taiko Drum no longer goes off by itself when the Tanukis attack: it is the Band's action since 0.8.21)

            // Part 12: 5-Phase Unit Battle (Phase 1: Attack Declaration is complete at this point)
            PendingBattle = new PendingBattleState
            {
                Tile = tile,
                Attacker = attacker,
                Defender = defender,
                AttackerUnits = attackerUnits,
                DefenderUnits = defenderUnits,
                ConsumesMainPhaseAction = consumesMainPhaseAction,
                Impulsive = _impulsiveNext,
                Stage = PendingBattleStage.AttackerRollWindow,
                Report = new BattleReport
                {
                    TileCoord = coord,
                    AttackerPlayerIndex = attacker.PlayerIndex,
                    DefenderPlayerIndex = defender.PlayerIndex
                }
            };
            PendingBattle.GuestsAtStart = attackerUnits.Concat(defenderUnits).Where(u => u.IsGuest).ToList();
            Log($"{attacker.DisplayName} declared an attack on {defender.DisplayName} at {coord}.");
            ContinuePendingBattle();
            return PendingBattle == null ? LastBattleReport : null;
        }

        /// <summary>
        /// Answers the current battle decision ("use this card/trait?") for the player named in
        /// PendingBattle.CurrentDecision, then continues the battle.
        /// </summary>
        public void RespondToBattleDecision(bool use) => RespondToBattleDecision(use ? 1 : 0);

        /// <summary>answer: 1 use, 0 pass, 2+ picks option (answer - 2) of a pick-one decision.</summary>
        public void RespondToBattleDecision(int answer)
        {
            var pb = PendingBattle;
            if (pb == null || pb.CurrentDecision == null) return;
            var decision = pb.CurrentDecision;
            pb.CurrentDecision = null;
            var player = Players[decision.PlayerIndex];
            bool use = answer == 1;
            if (decision.Kind == BattleDecisionKind.LanePlace || decision.Kind == BattleDecisionKind.LaneSpend || decision.Kind == BattleDecisionKind.LaneRetreat)
            {
                LaneAnswer(pb, decision, answer);
                ContinuePendingBattle();
                return;
            }

            if (decision.Kind == BattleDecisionKind.RollDice)   // any answer rolls
            {
                Log($"{player.DisplayName} rolled their die.");
                ContinuePendingBattle();
                return;
            }

            if (decision.Kind == BattleDecisionKind.AssignDamage)
            {
                bool atkSide = player == pb.Attacker;
                var order = atkSide ? pb.AttackerDamageOrder : pb.DefenderDamageOrder;
                var side = atkSide ? pb.AttackerUnits : pb.DefenderUnits;
                int pick = answer >= 2 && answer - 2 < decision.UnitIds.Count ? answer - 2 : 0;
                var unit = side.FirstOrDefault(u => decision.UnitIds.Count > 0 && u.InstanceId == decision.UnitIds[pick]);
                if (unit != null)
                {
                    order.Add(unit);
                    Log($"{player.DisplayName} assigned 1HP to {unit.Definition.Name}.");
                }
                else order.Add(side.First(u => !order.Contains(u)));
                ContinuePendingBattle();
                return;
            }

            if (!use)
            {
                Log($"{player.DisplayName} chose not to use {decision.Title}.");
            }
            else
            {
                switch (decision.Kind)
                {
                    case BattleDecisionKind.WarHorn:
                        if (DiscardTableRelic(player, "war_horn"))
                        {
                            var defBasic = player.Faction.Units.FirstOrDefault(u => !u.IsSpecialUnit);
                            if (defBasic != null)
                            {
                                var hornSpawned = SpawnUnit(pb.Tile.Coord, defBasic.Id, player, 1);
                                pb.DefenderUnits.AddRange(hornSpawned);
                                Log($"{player.DisplayName} discarded War Horn -> placed {hornSpawned.Count} {defBasic.Name} into the defending battle!");
                            }
                        }
                        break;
                    case BattleDecisionKind.OvergrownWall:
                        if (DiscardTableRelic(player, "overgrown_wall"))
                        {
                            int r = EffectRoll(player.PlayerIndex, "Overgrown Wall: subtracted from the Attacker's roll");
                            pb.Report.AttackerDiceBonus -= r;
                            Log($"{player.DisplayName} discarded Overgrown Wall and rolled {r}: -{r} to the Attacker's dice roll.");
                        }
                        break;
                    case BattleDecisionKind.IronHalberd:
                        if (DiscardTableRelic(player, "iron_halberd"))
                        {
                            int r = EffectRoll(player.PlayerIndex, "Iron Halberd: added to the Attacker's roll");
                            pb.Report.AttackerDiceBonus += r;
                            Log($"{player.DisplayName} discarded Iron Halberd and rolled {r}: +{r} to the Attacker's dice roll.");
                        }
                        break;
                    case BattleDecisionKind.PoliticalTreatise:
                        if (DiscardTableRelic(player, "political_treatise"))
                        {
                            int r = EffectRoll(player.PlayerIndex, "Political Treatise: added to the Defender's roll");
                            pb.Report.DefenderDiceBonus += r;
                            Log($"{player.DisplayName} discarded Political Treatise and rolled {r}: +{r} to the Defender's dice roll.");
                        }
                        break;
                    case BattleDecisionKind.BrassShield:
                        if (DiscardTableRelic(player, "brass_shield"))
                        {
                            bool atk = player == pb.Attacker;
                            int before = atk ? pb.DamageToAttacker : pb.DamageToDefender;
                            int after = Mathf.Max(0, before - 2);
                            if (atk) pb.DamageToAttacker = after; else pb.DamageToDefender = after;
                            Log($"{player.DisplayName} discarded Brass Shield (damage taken {before}HP -> {after}HP).");
                        }
                        break;
                    case BattleDecisionKind.AnankianHelmet:
                    {
                        player.NecroHelmetUsed = true;
                        bool atk = player == pb.Attacker;
                        int before = atk ? pb.DamageToAttacker : pb.DamageToDefender;
                        int after = Mathf.Max(0, before - 1);
                        if (atk) pb.DamageToAttacker = after; else pb.DamageToDefender = after;
                        Log($"{player.DisplayName} used the Anankian Helmet (damage taken {before}HP -> {after}HP).");
                        break;
                    }
                    case BattleDecisionKind.QuickFeet:
                        ExecuteQuickFeet(pb, player);
                        break;
                    case BattleDecisionKind.CopperFigurine:
                    {
                        var fig = player.PurchasedTradedGoods.FirstOrDefault(g => g.Id == "tg_copper_figurine");
                        if (fig == null) break;
                        player.PurchasedTradedGoods.Remove(fig);
                        TradedGoodsDiscard.Add(fig);
                        TradedGoodUsed(player, fig);
                        var r = pb.Report;
                        int roll = EffectRoll(player.PlayerIndex, "Copper Figurine: your new battle die", 3);
                        if (player == pb.Attacker) pb.AttackerRoll = r.AttackerDice1 = roll;
                        else pb.DefenderRoll = r.DefenderDice1 = roll;
                        Log($"{player.DisplayName} used the Copper Figurine and re-rolled a {roll}.");
                        RecomputeBattlePoints(pb);
                        break;
                    }
                }
            }

            ContinuePendingBattle();
        }

        private bool HasTableRelic(PlayerState p, string relicId) => p.TableRelics.Any(r => r.Id == relicId);

        /// <summary>A Battle action uses an Rally extra Battle action first, otherwise one of the three Main Phase actions.</summary>
        private void SpendBattleAction()
        {
            if (ExtraBattleActions > 0) ExtraBattleActions--;
            else MainPhaseActionsRemaining = Mathf.Max(0, MainPhaseActionsRemaining - 1);
        }

        /// <summary>Table relics the turn player may use right now on their own turn (Rally, Ceremonial Bow and Arrow).</summary>
        public bool CanUseTableRelic(PlayerState p, string relicId)
        {
            if (PendingBattle != null || IsPreGame || CurrentPhase == TurnPhase.GameOver) return false;
            if (p.PlayerIndex != CurrentTurnPlayerIndex || !HasTableRelic(p, relicId)) return false;
            switch (relicId)
            {
                case "abandoned_road": return CurrentPhase == TurnPhase.MainPhase && !(AllAtOnce && AaoStep != AllAtOnceStep.Maneuver); // "During your Main phase" (Rapidfire: your Strategy phase)
                case "ceremonial_bow_and_arrow": return Players.Any(o => o.PlayerIndex != p.PlayerIndex && BowTargetCount(o) > 0); // "During your turn"
            }
            return false;
        }

        /// <summary>
        /// Use a relic card from your Table on your own turn.
        /// Rally: discard it to take 1 extra Battle action (not one of your three).
        /// Ceremonial Bow and Arrow: discard it to make another player discard a relic card from their Table
        /// (targetPlayer, targetIndex). Cards on a Table are facedown, so the target is picked by position.
        /// </summary>
        public bool UseTableRelic(int seat, string relicId, int targetPlayer = -1, int targetIndex = -1)
        {
            if (seat < 0 || seat >= Players.Count) return false;
            var p = Players[seat];
            if (!CanUseTableRelic(p, relicId)) return false;

            if (relicId == "abandoned_road")
            {
                DiscardTableRelic(p, relicId);
                if (AllAtOnce)
                {
                    // Rapidfire has no Battle action: Rally gives 1 extra movement instead
                    MainPhaseActionsRemaining++;
                    _aaoStartActions++;   // it isn't a move, so the go doesn't end
                    Log($"{p.DisplayName} discarded Rally for 1 extra movement this round (Rapidfire).");
                }
                else
                {
                    ExtraBattleActions++;
                    Log($"{p.DisplayName} discarded Rally for 1 extra Battle action this turn.");
                }
            }
            else if (relicId == "ceremonial_bow_and_arrow")
            {
                if (targetPlayer < 0 || targetPlayer >= Players.Count || targetPlayer == seat) return false;
                var victim = Players[targetPlayer];
                if (targetIndex < 0 || targetIndex >= BowTargetCount(victim)) return false;
                DiscardTableRelic(p, relicId);
                string lostName;
                if (targetIndex < victim.TableRelics.Count)
                {
                    var lost = victim.TableRelics[targetIndex];
                    victim.TableRelics.RemoveAt(targetIndex);
                    RelicDiscardPile.Add(lost);
                    lostName = lost.Name;
                }
                else if (targetIndex < victim.TableRelics.Count + victim.SquirrelsCraftedFirestarters)
                {
                    victim.SquirrelsCraftedFirestarters--;   // the Acorn Firestarter goes back to the Squirrels' faction cards
                    lostName = "Acorn Firestarter";
                }
                else
                {
                    var g = victim.PurchasedTradedGoods[targetIndex - victim.TableRelics.Count - victim.SquirrelsCraftedFirestarters];
                    victim.PurchasedTradedGoods.Remove(g);
                    TradedGoodsDiscard.Add(g);
                    lostName = g.Title;
                }
                Log($"{p.DisplayName} used Ceremonial Bow and Arrow: {victim.DisplayName} lost their crafted '{lostName}'.");
                Announce("Ceremonial Bow and Arrow", $"{p.DisplayName} shot down {victim.DisplayName}'s crafted card: {lostName}.");
            }
            else return false;

            OnStateChanged?.Invoke();
            return true;
        }

        private bool DiscardTableRelic(PlayerState p, string relicId)
        {
            var card = p.TableRelics.FirstOrDefault(r => r.Id == relicId);
            if (card == null) return false;
            p.TableRelics.Remove(card);
            RelicDiscardPile.Add(card);
            return true;
        }

        private void AskRoll(PlayerState player, string side)
        {
            var d = new BattleDecision
            {
                Kind = BattleDecisionKind.RollDice, PlayerIndex = player.PlayerIndex, Title = "Roll your die",
                Prompt = $"You are the {side}. Click to roll your 3-sided die."
            };
            d.Options.Add("Roll the die");
            PendingBattle.CurrentDecision = d;
            OnBattleDecisionRequired?.Invoke(d);
            OnStateChanged?.Invoke();
        }

        private void AskBattleDecision(BattleDecisionKind kind, PlayerState player, string title, string prompt)
        {
            var decision = new BattleDecision { Kind = kind, PlayerIndex = player.PlayerIndex, Title = title, Prompt = prompt };
            PendingBattle.CurrentDecision = decision;
            Log($"Waiting for {player.DisplayName}: use {title}?");
            OnBattleDecisionRequired?.Invoke(decision);
            OnStateChanged?.Invoke();
        }

        /// <summary>Phase 3 inputs: Attack and Defense Points of the participating units (Part 12 Lines 197-202).</summary>
        private void RecomputeBattlePoints(PendingBattleState pb)
        {
            pb.AttackerAttackPoints = pb.AttackerUnits.Sum(u => GetUnitBattleAttack(pb.Attacker, pb.Tile, u));
            pb.AttackerDefensePoints = pb.AttackerUnits.Sum(u => GetUnitBattleDefense(pb.Attacker, pb.Tile, u));
            pb.DefenderAttackPoints = pb.DefenderUnits.Sum(u => GetUnitBattleAttack(pb.Defender, pb.Tile, u));
            pb.DefenderDefensePoints = pb.DefenderUnits.Sum(u => GetUnitBattleDefense(pb.Defender, pb.Tile, u));
            pb.Report.AttackerUnitAttackSum = pb.AttackerAttackPoints;
            pb.Report.DefenderUnitDefenseSum = pb.DefenderDefensePoints;
        }

        private string DescribeBattleTotals(PendingBattleState pb)
        {
            RecomputeBattlePoints(pb);
            int atk = Mathf.Max(0, pb.AttackerRoll + pb.Report.AttackerDiceBonus) + pb.AttackerAttackPoints;
            int def = Mathf.Max(0, pb.DefenderRoll + pb.Report.DefenderDiceBonus) + pb.DefenderDefensePoints;
            return $"Attacker rolled {pb.Report.AttackerDice1} (mod {pb.Report.AttackerDiceBonus:+#;-#;0}) + {pb.AttackerAttackPoints} Attack Points = {atk}\n" +
                   $"Defender rolled {pb.Report.DefenderDice1} (mod {pb.Report.DefenderDiceBonus:+#;-#;0}) + {pb.DefenderDefensePoints} Defense Points = {def}";
        }

        /// <summary>Copper Figurine: the battle totals now, and what each possible re-roll (1, 2 or 3) would make them,
        /// so the player can see whether the re-roll is worth it.</summary>
        private string FigurineMath(PendingBattleState pb, bool forAttacker)
        {
            RecomputeBattlePoints(pb);
            int aBonus = pb.Report.AttackerDiceBonus, dBonus = pb.Report.DefenderDiceBonus;
            Func<int, int> Atk = roll => Mathf.Max(0, roll + aBonus) + pb.AttackerAttackPoints;
            Func<int, int> Def = roll => Mathf.Max(0, roll + dBonus) + pb.DefenderDefensePoints;
            int atkNow = Atk(pb.AttackerRoll), defNow = Def(pb.DefenderRoll);
            Func<int, int, string> Outcome = (a, d) =>
            {
                int mine = forAttacker ? a : d, theirs = forAttacker ? d : a;
                return mine > theirs ? $"you win by {mine - theirs}" : mine < theirs ? $"you lose by {theirs - mine}" : "a tie";
            };
            int myRoll = forAttacker ? pb.AttackerRoll : pb.DefenderRoll;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(DescribeBattleTotals(pb));
            sb.AppendLine($"Right now: {Outcome(atkNow, defNow)}.");
            sb.AppendLine($"Re-rolling your {myRoll} gives a new roll of 1, 2 or 3 (equally likely):");
            int better = 0, worse = 0;
            for (int r = 1; r <= 3; r++)
            {
                int a = forAttacker ? Atk(r) : atkNow, d = forAttacker ? defNow : Def(r);
                int mine = forAttacker ? a : d;
                int nowMine = forAttacker ? atkNow : defNow;
                if (mine > nowMine) better++; else if (mine < nowMine) worse++;
                sb.AppendLine($"  {r}: your total {mine}, {Outcome(a, d)}");
            }
            sb.Append($"{better} of 3 re-rolls do better than now, {worse} of 3 do worse.");
            return sb.ToString();
        }

        /// <summary>Runs the battle forward until it needs a player decision or finishes.</summary>
        private void ContinuePendingBattle()
        {
            while (PendingBattle != null && PendingBattle.CurrentDecision == null)
            {
                var pb = PendingBattle;
                var tile = pb.Tile;
                var attacker = pb.Attacker;
                var defender = pb.Defender;
                var report = pb.Report;

                switch (pb.Stage)
                {
                    // Each side clicks to roll its own die (Attacker, then Defender)
                    case PendingBattleStage.AttackerRollWindow:
                        if (AllAtOnce) { LaneBegin(pb); pb.Stage = PendingBattleStage.Lanes; break; }   // All At Once: three lanes, no dice
                        pb.Stage = PendingBattleStage.DefenderRollWindow;
                        AskRoll(attacker, "Attacker");
                        break;
                    case PendingBattleStage.Lanes:
                        LaneAdvance(pb);
                        break;
                    case PendingBattleStage.DefenderRollWindow:
                        pb.Stage = PendingBattleStage.RollDice;
                        AskRoll(defender, "Defender");
                        break;

                    case PendingBattleStage.RollDice:
                        // Phase 2: Dice Roll (one 3-sided die each)
                        pb.AttackerRoll = report.AttackerDice1 = RollD3();
                        pb.DefenderRoll = report.DefenderDice1 = RollD3();
                        report.AttackerDice2 = report.DefenderDice2 = 0;
                        KnockoffBladeRolls(pb);
                        RecomputeBattlePoints(pb);
                        OnDiceRolled?.Invoke(report);   // the HUD tumbles both dice for 3 seconds
                        pb.Stage = PendingBattleStage.FigurineAttackerWindow;
                        break;

                    // Copper Figurine (Traded Good): after a die has been rolled, re-roll 1 die. Attacker first.
                    case PendingBattleStage.FigurineAttackerWindow:
                        pb.Stage = PendingBattleStage.FigurineDefenderWindow;
                        if (attacker.PurchasedTradedGoods.Any(g => g.Id == "tg_copper_figurine"))
                            AskBattleDecision(BattleDecisionKind.CopperFigurine, attacker, "Copper Figurine",
                                FigurineMath(pb, true) + "\nDiscard Copper Figurine to re-roll your die?");
                        break;

                    case PendingBattleStage.FigurineDefenderWindow:
                        pb.Stage = PendingBattleStage.HalberdWindow;
                        if (defender.PurchasedTradedGoods.Any(g => g.Id == "tg_copper_figurine"))
                            AskBattleDecision(BattleDecisionKind.CopperFigurine, defender, "Copper Figurine",
                                FigurineMath(pb, false) + "\nDiscard Copper Figurine to re-roll your die?");
                        break;

                    // All relic dice effects are offered after the dice, at the start of the Attack and Defense Points
                    // phase. Turn player (the Attacker) first, then the Defender (Part 6 timing rule).
                    case PendingBattleStage.HalberdWindow:
                        pb.Stage = PendingBattleStage.WarHornWindow;
                        if (HasTableRelic(attacker, "iron_halberd"))
                        {
                            AskBattleDecision(BattleDecisionKind.IronHalberd, attacker, "Iron Halberd",
                                DescribeBattleTotals(pb) + "\nDiscard Iron Halberd to roll a six-sided die and add it to your dice roll?");
                        }
                        break;

                    case PendingBattleStage.WarHornWindow:   // the War Horn is now a Main phase card (a free Move action)
                        pb.Stage = PendingBattleStage.OvergrownWallWindow;
                        break;

                    case PendingBattleStage.OvergrownWallWindow:
                        pb.Stage = PendingBattleStage.TreatiseWindow;
                        if (HasTableRelic(defender, "overgrown_wall"))
                        {
                            AskBattleDecision(BattleDecisionKind.OvergrownWall, defender, "Overgrown Wall",
                                DescribeBattleTotals(pb) + "\nDiscard Overgrown Wall to roll a six-sided die; the Attacker subtracts it from their dice roll?");
                        }
                        break;

                    case PendingBattleStage.TreatiseWindow:
                        pb.Stage = PendingBattleStage.DamageCalculation;
                        if (HasTableRelic(defender, "political_treatise"))
                        {
                            AskBattleDecision(BattleDecisionKind.PoliticalTreatise, defender, "Political Treatise",
                                DescribeBattleTotals(pb) + "\nDiscard Political Treatise to roll a six-sided die and add it to your dice roll?");
                        }
                        break;

                    case PendingBattleStage.DamageCalculation:
                        RecomputeBattlePoints(pb); // War Horn may have added a unit
                        tile.HasStatueOfGoddessBuff = false;
                        report.AttackerTotal = Mathf.Max(0, pb.AttackerRoll + report.AttackerDiceBonus) + pb.AttackerAttackPoints;
                        report.DefenderTotal = Mathf.Max(0, pb.DefenderRoll + report.DefenderDiceBonus) + pb.DefenderDefensePoints;
                        pb.Stage = PendingBattleStage.BrassAttackerWindow;

                        if (report.AttackerTotal == report.DefenderTotal)
                        {
                            // Tie: Each side takes 1 HP of damage, skip Phase 4 and go to Phase 5 (Line 204)
                            report.IsTie = true;
                            report.WinnerPlayerIndex = -1;
                            report.LoserPlayerIndex = -1;
                            report.WinnerDamageDealt = 1;
                            report.MandatoryLoserDamageDealt = 1;
                            pb.DamageToAttacker = pb.DamageToDefender = 1;
                            if (MellowDefence(pb)) { pb.DamageToAttacker = 0; Log(MellowLine(pb)); }
                            break;
                        }

                        pb.AttackerWon = report.AttackerTotal > report.DefenderTotal;
                        var winner = pb.AttackerWon ? attacker : defender;
                        var loser = pb.AttackerWon ? defender : attacker;
                        var winnerUnits = pb.AttackerWon ? pb.AttackerUnits : pb.DefenderUnits;
                        report.WinnerPlayerIndex = winner.PlayerIndex;
                        report.LoserPlayerIndex = loser.PlayerIndex;

                        // Damage Dealt = winner's Attack Points minus loser's Defense Points (min 1, max = winner's participating units) (Lines 206-208)
                        int winnerAttackPts = pb.AttackerWon ? pb.AttackerAttackPoints : pb.DefenderAttackPoints;
                        int loserDefensePts = pb.AttackerWon ? pb.DefenderDefensePoints : pb.AttackerDefensePoints;
                        int rawDamage = Mathf.Max(1, winnerAttackPts - loserDefensePts);
                        int damageCap = Mathf.Max(1, winnerUnits.Count);
                        pb.FinalWinnerDamage = Mathf.Min(rawDamage, damageCap);

                        // Mandatory Loser Damage: loser always deals 1 HP back to winner unless Horde of Millions (Oblivious to Danger - Line 210)
                        // Pilgrims (Peaceful Travelers) never deal it back either.
                        var loserUnits = pb.AttackerWon ? pb.DefenderUnits : pb.AttackerUnits;
                        bool onlyPilgrims = loserUnits.Count > 0 && loserUnits.All(u => u.Definition.Id == "pilgrim" || u.Definition.Id == "archer");   // Archers alone deal no loser damage either
                        pb.MandatoryLoserDamage = (loser.Faction.Id == FactionId.HordeOfTheMillions || onlyPilgrims) ? 0 : 1;

                        pb.DamageToAttacker = pb.AttackerWon ? pb.MandatoryLoserDamage : pb.FinalWinnerDamage;
                        pb.DamageToDefender = pb.AttackerWon ? pb.FinalWinnerDamage : pb.MandatoryLoserDamage;
                        if (MellowDefence(pb) && pb.DamageToAttacker > 0) { pb.DamageToAttacker = 0; Log(MellowLine(pb)); }
                        break;

                    // Brass Shield: either side may use it in any battle to reduce the damage its units take by 2. Attacker first.
                    case PendingBattleStage.BrassAttackerWindow:
                        pb.Stage = PendingBattleStage.BrassDefenderWindow;
                        if (pb.DamageToAttacker > 0 && HasTableRelic(attacker, "brass_shield"))
                            AskBattleDecision(BattleDecisionKind.BrassShield, attacker, "Brass Shield",
                                BattleSummaryForPrompt(pb) + $"\n\nYour units are about to take {pb.DamageToAttacker}HP.\n" +
                                "Discard Brass Shield to reduce the damage your units take by 2 (to a minimum of 0)?");
                        break;

                    case PendingBattleStage.BrassDefenderWindow:
                        pb.Stage = PendingBattleStage.HelmetAttackerWindow;
                        if (pb.DamageToDefender > 0 && HasTableRelic(defender, "brass_shield"))
                            AskBattleDecision(BattleDecisionKind.BrassShield, defender, "Brass Shield",
                                BattleSummaryForPrompt(pb) + $"\n\nYour units are about to take {pb.DamageToDefender}HP.\n" +
                                "Discard Brass Shield to reduce the damage your units take by 2 (to a minimum of 0)?");
                        break;

                    // Anankian Helmet: once per game the Necromouser can take 1 HP less (a helmeted unit must be in the battle)
                    case PendingBattleStage.HelmetAttackerWindow:
                        pb.Stage = PendingBattleStage.HelmetDefenderWindow;
                        if (pb.DamageToAttacker > 0 && CanUseHelmet(attacker, pb.AttackerUnits))
                            AskBattleDecision(BattleDecisionKind.AnankianHelmet, attacker, "Anankian Helmet",
                                BattleSummaryForPrompt(pb) + $"\n\nYour units are about to take {pb.DamageToAttacker}HP.\n" +
                                "Use the Anankian Helmet (once per game) to take 1 HP less?");
                        break;

                    case PendingBattleStage.HelmetDefenderWindow:
                        pb.Stage = PendingBattleStage.AssignDamage;
                        if (pb.DamageToDefender > 0 && CanUseHelmet(defender, pb.DefenderUnits))
                            AskBattleDecision(BattleDecisionKind.AnankianHelmet, defender, "Anankian Helmet",
                                BattleSummaryForPrompt(pb) + $"\n\nYour units are about to take {pb.DamageToDefender}HP.\n" +
                                "Use the Anankian Helmet (once per game) to take 1 HP less?");
                        break;

                    // Each player chooses which of their units take the HP damage (when not every unit is hit).
                    case PendingBattleStage.AssignDamage:
                        if (!AskDamageAssignment(pb, true) && !AskDamageAssignment(pb, false))
                            pb.Stage = PendingBattleStage.ApplyDamage;
                        break;

                    case PendingBattleStage.ApplyDamage:
                    {
                        var toadHp = pb.AttackerUnits.Concat(pb.DefenderUnits).Where(u => u.Definition.Id == "toad_alchemist").ToDictionary(u => u, u => u.CurrentHP);
                        ApplyPendingBattleDamage(pb);
                        if (toadHp.Count > 0) ToxicHide(pb, toadHp);
                        NegotiatorAfterDamage(pb);
                    }
                        pb.Stage = PendingBattleStage.QuickFeetWindow;
                        break;

                    case PendingBattleStage.QuickFeetWindow:
                        // Quick Feet (Line 618): after the 0 HP units are removed
                        pb.Stage = PendingBattleStage.Finish;
                        if (pb.QuickFeetEligiblePlayerIndex >= 0)
                        {
                            var tanukiPlayer = Players[pb.QuickFeetEligiblePlayerIndex];
                            AskBattleDecision(BattleDecisionKind.QuickFeet, tanukiPlayer, "Quick Feet",
                                $"Your Tanuki units at {tile.Coord} took damage.\n" +
                                (IsTaikoBattle(pb, tanukiPlayer)
                                    ? "Place 1 random Fallen Leaves tile? (In a Taiko Drum battle your units don't scatter: the Band still moves them afterwards.)"
                                    : "Scatter your remaining units on that tile to adjacent tiles with no enemy units and place 1 Fallen Leaves tile?"));
                        }
                        break;

                    case PendingBattleStage.Finish:
                        FinishPendingBattle(pb);
                        break;
                }
            }
        }

        private void ApplyPendingBattleDamage(PendingBattleState pb)
        {
            BeginRemovalEvent();
            var tile = pb.Tile;
            var attacker = pb.Attacker;
            var defender = pb.Defender;
            var report = pb.Report;

            // Snapshot for Quick Feet: Tanuki units on the battle tile before damage is applied
            var tanukiSide = attacker.Faction.Id == FactionId.TroubleMakingTanukis ? attacker
                           : defender.Faction.Id == FactionId.TroubleMakingTanukis ? defender : null;
            var tanukiHpBefore = new Dictionary<UnitInstance, int>();
            if (tanukiSide != null)
                foreach (var t in tile.Units.Where(u => u.OwnerPlayerIndex == tanukiSide.PlayerIndex && u.Definition.Id == "tanuki"))
                    tanukiHpBefore[t] = t.CurrentHP;

            List<UnitInstance> attackerLosses;
            List<UnitInstance> defenderLosses;

            bool allow2Atk = false, allow2Def = false;
            if (!report.IsTie)
            {
                var winner = pb.AttackerWon ? attacker : defender;
                var winnerUnits = pb.AttackerWon ? pb.AttackerUnits : pb.DefenderUnits;
                bool allow2 = winnerUnits.Any(u => u.EquippedItems.Any(e => e.Id == "golden_gauntlet")) ||
                              (winner.Faction.Id == FactionId.BriaredFlower && winnerUnits.Any(u => u.Definition.Id == "blooming_briar" && u.Thorns == 0));
                if (pb.AttackerWon) allow2Def = allow2; else allow2Atk = allow2;
                report.WinnerDamageDealt = pb.AttackerWon ? pb.DamageToDefender : pb.DamageToAttacker;
                report.MandatoryLoserDamageDealt = pb.AttackerWon ? pb.DamageToAttacker : pb.DamageToDefender;
            }

            // All damage is applied at the same time at the end of Phase 4
            attackerLosses = pb.DamageToAttacker > 0
                ? ApplyBattleDamageToSide(tile, pb.AttackerUnits, pb.DamageToAttacker, defender.PlayerIndex, report, allow2Atk, pb.AttackerDamageOrder)
                : new List<UnitInstance>();
            defenderLosses = pb.DamageToDefender > 0
                ? ApplyBattleDamageToSide(tile, pb.DefenderUnits, pb.DamageToDefender, attacker.PlayerIndex, report, allow2Def, pb.DefenderDamageOrder)
                : new List<UnitInstance>();

            // Toadstool Apothecaries: every Frog that dies defending poisons the attacker
            if (attacker.Faction.Id != FactionId.ToadstoolApothecaries)   // Frogs that die attacking don't poison (0.8.16)
                FrogBattleDeaths(tile, attackerLosses, defender.PlayerIndex);
            FrogBattleDeaths(tile, defenderLosses, attacker.PlayerIndex);

            // Carnivorous Queen feeds on what her side removes while she fights
            QueenBattleRemovals(attacker, pb.AttackerUnits, defenderLosses);
            QueenBattleRemovals(defender, pb.DefenderUnits, attackerLosses);

            // Platypus Papacy Crusader Authority, whichever side removed them and whatever the battle outcome
            ScoreCrusaderBattleRemovals(attacker, pb.AttackerUnits, defender, defenderLosses);
            ScoreCrusaderBattleRemovals(defender, pb.DefenderUnits, attacker, attackerLosses);

            // Quick Feet (Line 618): a player dealt 1+ HP of damage to your Tanuki units on a tile with 2 or more of your Tanuki units
            pb.QuickFeetEligiblePlayerIndex = -1;
            if (tanukiSide != null && tanukiHpBefore.Count >= 2 &&
                tanukiHpBefore.Any(kv => kv.Key.CurrentHP < kv.Value))
            {
                bool hasRemainingUnits = tile.Units.Any(u => u.OwnerPlayerIndex == tanukiSide.PlayerIndex);
                bool hasSafeTile = tile.Coord.GetNeighbors().Any(n => Board.ContainsKey(n) &&
                                    !Board[n].Units.Any(u => u.OwnerPlayerIndex != tanukiSide.PlayerIndex));
                if (hasRemainingUnits && hasSafeTile)
                    pb.QuickFeetEligiblePlayerIndex = tanukiSide.PlayerIndex;
            }
        }

        /// <summary>
        /// Platypus Papacy Crusader scoring for one direction of a battle (remover's units removed victim's units):
        /// - Removing 2 or more Crusaders in one battle: remover gains 1 Authority (Ways Enemies Can Score Authority).
        /// - Level 2+, during a Crusade: when an enemy removes one of your Crusaders, that enemy gains 1 Authority (per Crusader).
        /// - Level 2+, during a Crusade: when one of your Crusaders removes an enemy unit, gain 1 Authority (per unit removed,
        ///   when Crusaders took part in the battle).
        /// </summary>
        private void ScoreCrusaderBattleRemovals(PlayerState remover, List<UnitInstance> removerUnits, PlayerState victim, List<UnitInstance> victimLosses)
        {
            if (victimLosses.Count == 0) return;

            if (victim.Faction.Id == FactionId.PlatypusPapacy)
            {
                int crusadersRemoved = victimLosses.Count(u => u.OwnerPlayerIndex == victim.PlayerIndex && u.Definition.Id == "crusader");
                if (crusadersRemoved >= 2)
                    AwardAuthority(remover.PlayerIndex, 1, "Removed 2+ Platypus Crusaders in one battle");
                if (victim.PlatyPopeLevel >= 2 && victim.CrusadeActive && crusadersRemoved > 0)
                    AwardAuthority(remover.PlayerIndex, crusadersRemoved, $"Removed {crusadersRemoved} Crusader(s) during a Level 2+ Crusade");
            }

            if (remover.Faction.Id == FactionId.PlatypusPapacy && remover.PlatyPopeLevel >= 2 && remover.CrusadeActive &&
                removerUnits.Any(u => u.Definition.Id == "crusader"))
            {
                int enemyUnitsRemoved = victimLosses.Count(u => u.OwnerPlayerIndex != remover.PlayerIndex);
                if (enemyUnitsRemoved > 0)
                    AwardAuthority(remover.PlayerIndex, enemyUnitsRemoved, $"Crusaders removed {enemyUnitsRemoved} enemy unit(s) during a Level 2+ Crusade");
            }
        }

        /// <summary>
        /// Quick Feet (Line 618): move the Tanuki player's remaining units on the battle tile to adjacent tiles with
        /// no enemy units. Units are spread across the safe tiles (each may go to a different tile), the coin follows
        /// the first unit that moves, then 1 Fallen Leaves tile is placed on one forest tile a unit moved to.
        /// </summary>
        private void ExecuteQuickFeet(PendingBattleState pb, PlayerState tanukiPlayer)
        {
            var tile = pb.Tile;
            var safeTiles = tile.Coord.GetNeighbors()
                .Where(n => Board.ContainsKey(n) && !Board[n].Units.Any(u => u.OwnerPlayerIndex != tanukiPlayer.PlayerIndex))
                .Select(n => Board[n])
                .ToList();
            // in a Taiko Drum battle nobody scatters (the Band moves them all afterwards): Quick Feet only places a random Fallen Leaves tile
            if (IsTaikoBattle(pb, tanukiPlayer)) { TaikoQuickFeetLeaf(tile, tanukiPlayer); return; }
            var movers = tile.Units.Where(u => u.OwnerPlayerIndex == tanukiPlayer.PlayerIndex).ToList();
            if (safeTiles.Count == 0 || movers.Count == 0) return;

            var destinations = new List<HexTileState>();
            HexTileState coinDestination = null;
            for (int i = 0; i < movers.Count; i++)
            {
                HexTileState dest = null;
                for (int k = 0; k < safeTiles.Count; k++)
                {
                    var candidate = safeTiles[(i + k) % safeTiles.Count];
                    if (CanAddUnitToTile(candidate, tanukiPlayer.PlayerIndex)) { dest = candidate; break; }
                }
                if (dest == null) continue; // stacking limit: this unit stays

                tile.Units.Remove(movers[i]);
                dest.Units.Add(movers[i]);
                if (!destinations.Contains(dest)) destinations.Add(dest);
                if (coinDestination == null) coinDestination = dest;
            }

            if (coinDestination != null)
                MoveAndScoreTanukiCoin(tile, coinDestination, tanukiPlayer.PlayerIndex);

            var leafTile = destinations.FirstOrDefault(d => d.EffectiveTerrain == TileTerrainType.Forest && d.Overlay == FactionOverlayTileType.None);
            if (leafTile != null)
            {
                PlaceOverlayTile(leafTile.Coord, FactionOverlayTileType.FallenLeaf_Unflipped, tanukiPlayer.PlayerIndex);
                if (!IsFallenLeaves(leafTile)) leafTile = null;   // none left in supply
            }

            Log($"Quick Feet! {tanukiPlayer.DisplayName}'s units scattered to {string.Join(", ", destinations.Select(d => d.Coord.ToString()))}" +
                (leafTile != null ? $" and placed a Fallen Leaves tile at {leafTile.Coord}." : "."));
        }

        private void FinishPendingBattle(PendingBattleState pb)
        {
            var attacker = pb.Attacker;
            var defender = pb.Defender;
            var report = pb.Report;

            if (!report.IsTie)
            {
                var winner = pb.AttackerWon ? attacker : defender;
                var winnerUnits = pb.AttackerWon ? pb.AttackerUnits : pb.DefenderUnits;

                // Phase 5 Step 2: Resolve effects that care about winning or losing the battle (Momentum - Line 215 & Lines 414-418)
                // "Momentum only changes from battles where your faction is the Attacker."
                if (attacker.Faction.Id == FactionId.CurlyTail)
                {
                    if (pb.AttackerWon) CurlyMomentumUp(attacker);
                    else
                    {
                        attacker.CurlyTailMomentum = 0;
                        SyncMomentumHp(attacker);
                        attacker.CurlyTailHunger = 0;
                        attacker.CurlyTailThirstForGlory = Mathf.Max(0, attacker.CurlyTailThirstForGlory - 2);
                        Log($"{attacker.DisplayName} attacked and lost -> Momentum and Hunger drop to 0, Thirst for Glory -2.");
                    }
                }

                // Phase 5 Step 3: Resolve "after a battle" effects (Spoils of War, Pillage, Crusade Faith - Line 216)
                CurlyWinEffects(winner);
                // Lord of War's Greed: a battle he wins gives 1 Authority or 1 Gold (the Goat player picks)
                if (winner.Faction.Id == FactionId.GoatCabal &&
                    (report.WinnerPlayerIndex == report.AttackerPlayerIndex ? pb.AttackerUnits : pb.DefenderUnits).Any(u => u.Definition.Id == "lord_of_war"))
                {
                    var greed = NewChoice("greed", winner.PlayerIndex, "Greed (Lord of War)", "The Lord of War won the battle. Take 1 Authority or 1 Gold.");
                    AddOption(greed, "Gain 1 Authority");
                    AddOption(greed, "Gain 1 Gold");
                }
                if (winner.Faction.Id == FactionId.PlatypusPapacy && winner.CrusadeActive)
                {
                    winner.PlatypusFaith = Mathf.Min(5, winner.PlatypusFaith + 1);
                }
            }

            KaiserAfterBattle(pb);
            CockatriceAfterBattle(pb);
            TaikoAfterBattle(pb);

            // (Attacking the Horde no longer makes the attacker Forage.)
            if (false)
            {
                Log($"{attacker.DisplayName} attacked the Horde: Forage!");
                DrawAndResolveForageCard(attacker, $"{attacker.DisplayName} attacked the Horde of Millions.");
            }

            // Membranous Wings: after the Queen attacks (never when she is attacked), she may fly off and hide
            if (attacker.Faction.Id == FactionId.CarnivorousQueen && pb.AttackerUnits.Any(u => IsQueen(u) && u.CurrentHP > 0)) OfferMembranousWings(attacker);
            TidyChrysalides();

            // Contracted units that hurt the Shrewd Negotiators run back to the Mole or the Shrew
            NegotiatorContractCheck(pb);

            // Deceivers: a guest whose side dealt damage to the Capybaras in this battle
            if (pb.GuestsAtStart.Count > 0)
            {
                var capySide = attacker.Faction.Id == FactionId.CapybaraCaravan ? attacker : defender.Faction.Id == FactionId.CapybaraCaravan ? defender : null;
                if (capySide != null)
                {
                    bool capyAttacked = capySide == attacker;
                    int dealtToCapy = report.IsTie ? 1
                                    : report.WinnerPlayerIndex == capySide.PlayerIndex ? report.MandatoryLoserDamageDealt : report.WinnerDamageDealt;
                    var otherUnits = capyAttacked ? pb.DefenderUnits : pb.AttackerUnits;
                    if (dealtToCapy > 0)
                        EndGuestStatus(pb.GuestsAtStart.Where(u => otherUnits.Contains(u)).Select(u => { u.IsGuest = true; return u; }).ToList(), "dealt damage to the Capybara Caravan");
                }
            }
            if (pb.ConsumesMainPhaseAction) SpendBattleAction();
            report.SummaryLog = $"Battle at {report.TileCoord}: {attacker.DisplayName} ({report.AttackerTotal}) vs {defender.DisplayName} ({report.DefenderTotal}) -> " +
                                (report.IsTie ? "Tie (1HP each)" : $"{Players[report.WinnerPlayerIndex].DisplayName} wins ({report.WinnerDamageDealt}HP dealt)!");
            Log(report.SummaryLog);

            PendingBattle = null;
            LastBattleReport = report;
            OpenNextQueuedChoice();
            OnBattleResolved?.Invoke(report);
            // a lured unit's battle happens in the Horde's End phase, which carries on once it is over
            if (_lureBattleResumesEndPhase && CurrentPhase == TurnPhase.EndPhase && PendingChoice == null)
            {
                _lureBattleResumesEndPhase = false;
                ContinueEndPhase();
                return;
            }
            OnStateChanged?.Invoke();
        }

        /// <summary>Retribution: the last unit the Riverkeeper drowned (for the sinking animation; not game state).</summary>
        public string LastDrownedUnitId;

        private class LureOption { public UnitInstance Unit; public HexTileState From, To; }
        private bool _gluttonyLureAsked;
        private List<LureOption> _lureOptions = new List<LureOption>();
        private bool _lureBattleResumesEndPhase;

        /// <summary>Every enemy unit next to a Gluttony Token (with a Millions unit on it) that could be lured onto it.</summary>
        private List<LureOption> GluttonyLureOptions(PlayerState horde)
        {
            var l = new List<LureOption>();
            foreach (var t in Board.Values.Where(t => t.Tokens.Any(k => k.Type == TokenType.Gluttony && k.OwnerPlayerIndex == horde.PlayerIndex) &&
                                                      t.Units.Any(u => u.OwnerPlayerIndex == horde.PlayerIndex)))
                foreach (var n in t.Coord.GetNeighbors())
                {
                    if (!Board.TryGetValue(n, out var from)) continue;
                    foreach (var u in from.Units.Where(u => u.OwnerPlayerIndex != horde.PlayerIndex && !IsRooted(u) && !u.Frozen))
                        if (RoomOnTile(t, u.OwnerPlayerIndex) > 0 && !l.Any(x => x.Unit == u && x.To == t))
                            l.Add(new LureOption { Unit = u, From = from, To = t });
                }
            return l;
        }

        /// <summary>The gluttony_lure choice: pull the unit in and start its free battle against the Horde there.</summary>
        private void ResolveGluttonyLure(PlayerState horde, int option)
        {
            if (option < 0 || option >= _lureOptions.Count) { Log($"{horde.DisplayName} lured no one this turn."); ContinueEndPhase(); return; }
            var o = _lureOptions[option];
            if (!o.From.Units.Contains(o.Unit)) { ContinueEndPhase(); return; }
            RelocateUnits(o.From, o.To, new List<UnitInstance> { o.Unit });
            var victim = Players[o.Unit.OwnerPlayerIndex];
            Log($"Gluttony's Lure: {victim.DisplayName}'s {o.Unit.Definition.Name} was lured from {o.From.Coord} onto the Gluttony Token at {o.To.Coord}.");
            Reaction(victim, "Gluttony's Lure", $"Your {o.Unit.Definition.Name} was lured onto the Horde's Gluttony Token at {o.To.Coord}. It fights the Millions there in a free battle.");
            var defenders = o.To.Units.Where(u => u.OwnerPlayerIndex == horde.PlayerIndex).ToList();
            if (defenders.Count == 0) { ContinueEndPhase(); return; }
            _lureBattleResumesEndPhase = true;
            PendingBattle = new PendingBattleState
            {
                Tile = o.To, Attacker = victim, Defender = horde,
                AttackerUnits = new List<UnitInstance> { o.Unit }, DefenderUnits = defenders,
                ConsumesMainPhaseAction = false, Stage = PendingBattleStage.AttackerRollWindow,
                Report = new BattleReport { TileCoord = o.To.Coord, AttackerPlayerIndex = victim.PlayerIndex, DefenderPlayerIndex = horde.PlayerIndex }
            };
            Log($"{victim.DisplayName}'s lured {o.Unit.Definition.Name} attacks {horde.DisplayName} at {o.To.Coord} (free battle).");
            ContinuePendingBattle();
            if (PendingBattle == null && _lureBattleResumesEndPhase) { _lureBattleResumesEndPhase = false; ContinueEndPhase(); }
        }

        /// <summary>The tile a unit is standing on (null if it isn't on the board).</summary>
        public HexTileState FindUnitTile(UnitInstance u) => Board.Values.FirstOrDefault(t => t.Units.Contains(u));

        /// <summary>A unit's Attack right now, including meters, Crusade, equipment and tile effects.</summary>
        public int DisplayAttack(UnitInstance u)
        {
            var tile = FindUnitTile(u);
            return tile == null ? u.EffectiveAttack : GetUnitBattleAttack(Players[u.OwnerPlayerIndex], tile, u);
        }

        /// <summary>A unit's Defense right now, including meters, Crusade, equipment and tile effects.</summary>
        public int DisplayDefense(UnitInstance u)
        {
            var tile = FindUnitTile(u);
            return tile == null ? u.EffectiveDefense : GetUnitBattleDefense(Players[u.OwnerPlayerIndex], tile, u);
        }

        /// <summary>Curly Tail attacked and won: Momentum rises 1 (at most 4).</summary>
        void CurlyMomentumUp(PlayerState attacker)
        {
            attacker.CurlyTailMomentum = Mathf.Min(4, attacker.CurlyTailMomentum + 1);
            SyncMomentumHp(attacker);
            Log($"{attacker.DisplayName} attacked and won -> Momentum rose to Level {attacker.CurlyTailMomentum}.");
        }

        /// <summary>Curly Tail's after-a-win effects: Momentum 2+ Authority, Pillage (Momentum 1+), Spoils of War.</summary>
        void CurlyWinEffects(PlayerState winner)
        {
            if (winner.Faction.Id != FactionId.CurlyTail) return;
            if (winner.CurlyTailMomentum >= 2)
                AwardAuthority(winner.PlayerIndex, 1, "Momentum Level 2+: Curly Tail's Warband won a battle");
            if (winner.CurlyTailMomentum >= 1)
            {
                // Momentum Level 1 unlocks Pillage: draw exactly 1 random resource card after every win
                var loot = DrawRandomResourceCard();
                winner.ResourcePile.Add(loot);
                Log($"Pillage (Momentum Level 1+): {winner.DisplayName} drew 1 resource ({loot}).");
                if (winner.CurlyTailHunger > 0)
                {
                    winner.CurlyTailHunger--;   // a good pillage feeds him: Hunger drops by 1
                    Log($"Pillage: Curly Tail ate well. Hunger drops to {winner.CurlyTailHunger}.");
                }
            }
            if (!winner.CurlyTailWonBattleThisTurn)
            {
                winner.CurlyTailWonBattleThisTurn = true;
                var spoils = NewChoice("spoils", winner.PlayerIndex, "Spoils of War",
                    "Your first battle win this turn: gain 1 Wood or 1 Stone from the resource deck.");
                AddOption(spoils, "Gain 1 Wood");
                AddOption(spoils, "Gain 1 Stone");
                Log($"{winner.DisplayName} triggered Spoils of War (first win this turn).");
            }
        }

        /// <summary>Momentum 3+ gives Curly Tail (only him) +1 HP; adds or takes it away as Momentum crosses 3.</summary>
        private void SyncMomentumHp(PlayerState p)
        {
            if (p == null || p.Faction == null || p.Faction.Id != FactionId.CurlyTail) return;
            int want = p.CurlyTailMomentum >= 3 ? 1 : 0;
            if (want == p.CurlyTailMomentumHp) return;
            int delta = want - p.CurlyTailMomentumHp;
            p.CurlyTailMomentumHp = want;
            foreach (var t in Board.Values)
                foreach (var u in t.Units)
                    if (u.OwnerPlayerIndex == p.PlayerIndex && u.Definition.Id == "curly_tail")
                    {
                        u.MaxHP += delta;
                        u.CurrentHP = delta > 0 ? u.CurrentHP + delta : Mathf.Max(1, Mathf.Min(u.CurrentHP, u.MaxHP));
                    }
        }

        private int GetUnitBattleAttack(PlayerState owner, HexTileState tile, UnitInstance u)
        {
            int atk = u.EffectiveAttack;
            if (tile.HasStatueOfGoddessBuff) atk += 1;
            if (u.Frozen) return atk;   // frozen: nothing from its faction's abilities
            if (IsQueen(u)) atk += owner.QueenTempAttack;
            var heldGem = Shinies.Count > 0 ? ShinyOf(u) : null;
            if (heldGem != null && heldGem.Gem == GemType.Ruby) atk += 1;   // a Ruby shiny: +1 Attack
            atk += GizzardAttack(u);   // the Cockatrice: +1 Attack per Ruby in its Gizzard
            if (u.KnockoffBlade && u.KnockoffRoll > 0) atk += u.KnockoffRoll;   // a Knockoff Blade from the Shrew (attacking only)
            if (owner.Faction.Id == FactionId.CurlyTail)
            {
                if (u.Definition.Id == "curly_tail" && owner.CurlyTailThirstForGlory >= 1) atk += 1;
                if (owner.CurlyTailMomentum >= 2) atk += 1;
                if (owner.CurlyTailMomentum >= 4) atk += 1;
            }
            else if (owner.Faction.Id == FactionId.PlatypusPapacy && u.Definition.Id == "crusader")
            {
                if (owner.CrusadeActive) atk += 1;
                if (owner.PlatyPopeLevel >= 2) atk += 1;
            }
            else if (owner.Faction.Id == FactionId.BriaredFlower && u.Definition.Id == "blooming_briar" && u.Thorns == 0)
            {
                atk += 3; // Withered Blossom (+3 Attack at 0 Thorns)
            }
            else if (owner.Faction.Id == FactionId.Kaiser)
            {
                // Imperial Standard: the Kaiser's other units on his tile get +1 Attack
                if (u.Definition.Id != "kaiser_rolls" && tile.Units.Any(x => x.OwnerPlayerIndex == owner.PlayerIndex && x.Definition.Id == "kaiser_rolls")) atk += 1;
                // Command: a Centurion on a tile with a Legionary
                if (u.Definition.Id == "centurion" && tile.Units.Any(x => x.OwnerPlayerIndex == owner.PlayerIndex && x.Definition.Id == "legionary")) atk += 1;
                // Ride Down: Cavalry in a battle against a lone unit
                if (u.Definition.Id == "cavalry" && PendingBattle != null && PendingBattle.Tile == tile)
                {
                    var foes = PendingBattle.AttackerUnits.Contains(u) ? PendingBattle.DefenderUnits : PendingBattle.AttackerUnits;
                    if (foes.Count == 1) atk += 2;
                }
            }
            return atk;
        }

        private static bool IsFallenLeaves(HexTileState t) =>
            t.Overlay == FactionOverlayTileType.FallenLeaf_Unflipped || t.Overlay == FactionOverlayTileType.FallenLeaf_Trap ||
            t.Overlay == FactionOverlayTileType.FallenLeaf_Prank;

        private int GetUnitBattleDefense(PlayerState owner, HexTileState tile, UnitInstance u)
        {
            int def = u.EffectiveDefense;
            // Thoracic Hinges: enemy units next to the Queen's Larvae or a Chrysalis lose 1 Defense
            if (u.Frozen) return def;
            if (owner.Faction.Id == FactionId.CurlyTail && u.Definition.Id == "curly_tail" && owner.CurlyTailThirstForGlory >= 3)
                def += 1;
            // Huddle: every Penguin on a tile with 3 or more of its Penguins has +1 Defense, attacking or defending
            if (owner.Faction.Id == FactionId.GlacierKingdom && u.Definition.Id == "penguin" &&
                tile.Units.Count(x => x.OwnerPlayerIndex == owner.PlayerIndex && x.Definition.Id == "penguin" && !x.Frozen) >= 3)
                def += 1;
            var heldGem = Shinies.Count > 0 ? ShinyOf(u) : null;
            if (heldGem != null && heldGem.Gem == GemType.Lapis) def += 1;   // a Lapis Lazuli shiny: +1 Defense
            def += GizzardDefense(u);   // the Cockatrice: +1 Defense per Lapis Lazuli in its Gizzard
            // Shield Wall: a Legionary with 3 or more Legionaries on its tile
            if (owner.Faction.Id == FactionId.Kaiser && u.Definition.Id == "legionary" &&
                tile.Units.Count(x => x.OwnerPlayerIndex == owner.PlayerIndex && x.Definition.Id == "legionary") >= 3)
                def += 1;
            // Anankian Shield on Vanguard buffs all friendly units on the same tile by +1 Defense
            if (owner.Faction.Id == FactionId.Necromouser &&
                tile.Units.Any(x => x.OwnerPlayerIndex == owner.PlayerIndex && x.EquippedItems.Any(e => e.Id == "anankian_shield")))
            {
                def += 1;
            }
            // Guests of the Capybara Caravan: +1 Defense (a Deceiver is never a guest, so it loses it)
            if (u.IsGuest) def += 1;
            // Fear: enemy units on the Lord of War's tile lose 1 Defense
            if (tile.Units.Any(x => x.Definition.Id == "lord_of_war" && x.OwnerPlayerIndex != owner.PlayerIndex))
                def = Mathf.Max(0, def - 1);
            return def;
        }

        private static bool CanUseHelmet(PlayerState p, List<UnitInstance> units) =>
            !p.NecroHelmetUsed && units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex && u.EquippedItems.Any(e => e.Id == "anankian_helmet"));

        /// <summary>Mellow (the Capybara Trader) and the Queen's Chrysalis deal no damage back when they are the ones attacked.</summary>
        private static bool MellowDefence(PendingBattleState pb) =>
            pb.DefenderUnits.Count > 0 && pb.DefenderUnits.All(u => u.Definition.Id == "capybara_trader" || u.Definition.Id == "chrysalis" || u.Definition.Id == "ensnared");

        /// <summary>The log line when a defence of only Traders, Chrysalises or Ensnared deals no damage back.</summary>
        private static string MellowLine(PendingBattleState pb) =>
            pb.DefenderUnits.Any(u => u.Definition.Id == "capybara_trader") ? "Mellow: the Capybara Trader deals no damage back." :
            pb.DefenderUnits.Any(u => u.Definition.Id == "chrysalis") ? "The Chrysalis deals no damage back." : "The Ensnared deal no damage back.";

        /// <summary>The rolls, the points and the damage each side is about to take, for battle prompts.</summary>
        private string BattleSummaryForPrompt(PendingBattleState pb)
        {
            var r = pb.Report;
            Func<int, string> Mod = m => m == 0 ? "" : (m > 0 ? $" +{m}" : $" {m}");
            var sb = new System.Text.StringBuilder();
            sb.Append($"<b>Attacker</b> ({pb.Attacker.DisplayName}) rolled {r.AttackerDice1}{Mod(r.AttackerDiceBonus)} + {pb.AttackerAttackPoints} Attack = <b>{r.AttackerTotal}</b>\n");
            sb.Append($"<b>Defender</b> ({pb.Defender.DisplayName}) rolled {r.DefenderDice1}{Mod(r.DefenderDiceBonus)} + {pb.DefenderDefensePoints} Defense = <b>{r.DefenderTotal}</b>\n");
            if (r.IsTie) sb.Append("<b>Tie:</b> each side takes 1 HP.\n");
            else sb.Append($"<b>{(pb.AttackerWon ? pb.Attacker.DisplayName + " (attacker)" : pb.Defender.DisplayName + " (defender)")} wins.</b>\n");
            sb.Append($"Damage about to be taken: {pb.Attacker.DisplayName}'s units {pb.DamageToAttacker} HP, {pb.Defender.DisplayName}'s units {pb.DamageToDefender} HP.");
            return sb.ToString();
        }

        /// <summary>
        /// Asks one side's owner to pick the next unit to take damage, when the damage won't reach every unit.
        /// Returns true when a decision was raised.
        /// </summary>
        private bool AskDamageAssignment(PendingBattleState pb, bool attackerSide)
        {
            var player = attackerSide ? pb.Attacker : pb.Defender;
            var units = (attackerSide ? pb.AttackerUnits : pb.DefenderUnits).Where(u => u.CurrentHP > 0).ToList();
            var order = attackerSide ? pb.AttackerDamageOrder : pb.DefenderDamageOrder;
            int dmg = attackerSide ? pb.DamageToAttacker : pb.DamageToDefender;
            if (dmg <= 0 || units.Count <= 1 || units.Count <= dmg || order.Count >= dmg) return false;
            var left = units.Where(u => !order.Contains(u)).ToList();
            if (left.Count > 0) { int minP = left.Min(DamagePriority); left = left.Where(u => DamagePriority(u) == minP).ToList(); }   // hired Snatchlings last, Ensnared after everything
            var d = new BattleDecision
            {
                Kind = BattleDecisionKind.AssignDamage, PlayerIndex = player.PlayerIndex, Title = "Assign damage",
                Prompt = BattleSummaryForPrompt(pb) + $"\n\nYour units take {dmg}HP in this battle. Choose which unit takes the next 1HP ({order.Count + 1} of {dmg})."
            };
            // one box per unit, special units first, each with its own HP
            var same = new Dictionary<string, int>();
            foreach (var u in left.OrderBy(u => u.Definition.IsSpecialUnit ? 0 : 1))
            {
                string hp = u.Definition.Id == "blooming_briar" && u.Thorns > 0 ? $"{u.CurrentHP}/{u.MaxHP} HP, {u.Thorns} Thorns" : $"{u.CurrentHP}/{u.MaxHP} HP";
                int dup = left.Count(x => x.Definition.Id == u.Definition.Id);
                same.TryGetValue(u.Definition.Id, out int k); same[u.Definition.Id] = ++k;
                d.Options.Add($"{u.Definition.Name}{(dup > 1 ? $" {k}" : "")} ({hp})");
                d.UnitIds.Add(u.InstanceId);
            }
            pb.CurrentDecision = d;
            Log($"Waiting for {player.DisplayName} to choose which units take damage.");
            OnBattleDecisionRequired?.Invoke(d);
            OnStateChanged?.Invoke();
            return true;
        }

        private List<UnitInstance> ApplyBattleDamageToSide(HexTileState tile, List<UnitInstance> units, int totalDamage, int killerPlayerIndex, BattleReport report, bool allow2HpToSingleUnit = false, List<UnitInstance> chosenFirst = null)
        {
            var removed = new List<UnitInstance>();
            var ordered = units.OrderBy(DamagePriority).ThenBy(u => u.Definition.IsSpecialUnit ? 1 : 0).ToList();
            if (chosenFirst != null && chosenFirst.Count > 0)
                ordered = chosenFirst.Where(units.Contains).Concat(ordered.Where(u => !chosenFirst.Contains(u))).ToList();
            int remaining = totalDamage;

            foreach (var u in ordered)
            {
                if (remaining <= 0) break;

                var owner = Players[u.OwnerPlayerIndex];
                // Briared Flower Thorn Armor: Remove 1 Thorn instead of taking 1HP
                if (owner.Faction.Id == FactionId.BriaredFlower && u.Definition.Id == "blooming_briar" && u.Thorns > 0)
                {
                    u.Thorns--;
                    remaining--;
                    Log($"Blooming Briar shed 1 Thorn via Thorn Armor ({u.Thorns} Thorns remaining).");
                    continue;
                }

                int hit = (allow2HpToSingleUnit && u.Definition.IsSpecialUnit && remaining >= 2 && u.CurrentHP >= 2) ? 2 : 1;
                remaining -= hit;
                hit = QueenCarapace(u, hit);
                u.CurrentHP -= hit;
                if (u.Definition.Id == "mole_and_shrew" && hit > 0) u.CurrentHP = 0;   // any HP damage splits the duo (The Split)
                if (u.CurrentHP <= 0)
                {
                    report.DestroyedUnitNames.Add(u.Definition.Name);
                    removed.Add(u);
                    RemoveUnitFromBoard(tile, u, killerPlayerIndex);
                }
            }
            return removed;
        }

        /// <summary>Cowardice places this many Miasma Tiles, and costs this many Dead from the Cauldron (since 0.8.22).</summary>
        public const int CowardiceMiasma = 2, CowardiceDeadLost = 3;

        /// <summary>Cowardice, once the Necromouser has fled to escapeTile: he loses 3 Dead from the Cauldron, and up to 2
        /// Miasma Tiles go around him there, on the adjacent tiles his player chooses.</summary>
        void FinishCowardice(PlayerState owner, HexTileState escapeTile)
        {
            int lost = Mathf.Min(CowardiceDeadLost, owner.NecromouserCauldronDeadCount);
            owner.NecromouserCauldronDeadCount -= lost;
            Log($"Cowardice! Necromouser fled to {escapeTile.Coord} at 1 HP and lost {lost} Dead from the Cauldron.");
            Reaction(owner, "Cowardice", $"Necromouser dropped to 0 HP, so instead of being removed he fled to {escapeTile.Coord} at 1 HP. He lost {lost} Dead from the Cauldron. Up to {CowardiceMiasma} Miasma Tiles go around him there, on the tiles you choose.");
            AskCowardicePlace(owner, escapeTile.Coord, CowardiceMiasma);
        }

        /// <summary>Places the next Cowardice Miasma Tile: the player clicks which adjacent tile (automatic when there is no
        /// real choice). When the supply runs out, Miasma Tiles from elsewhere on the board can be moved in instead.</summary>
        void AskCowardicePlace(PlayerState owner, HexCoord at, int left)
        {
            var free = at.GetNeighbors().Where(n => Board.ContainsKey(n) && Board[n].Overlay == FactionOverlayTileType.None).ToList();
            if (left <= 0 || free.Count == 0) return;
            if (MiasmaTilesLeft(owner) <= 0) { OfferCowardiceMiasma(owner, at, Mathf.Min(left, free.Count)); return; }
            if (free.Count <= left)
            {
                PlaceOverlayTile(free[0], FactionOverlayTileType.Miasma_Revealed, owner.PlayerIndex);
                Log($"Cowardice: a Miasma Tile went on {free[0]}.");
                AskCowardicePlace(owner, at, left - 1);
                return;
            }
            var c = NewChoice("cowardice_place", owner.PlayerIndex, "Cowardice",
                $"Click a tile next to the Necromouser for a Miasma Tile ({left} left to place).");
            c.Tiles = free; c.Coord = at; c.Number = left; c.CanSkip = false;
        }

        void ResolveCowardicePlace(PlayerState owner, PendingChoiceState c, HexCoord tile)
        {
            var pick = c.Tiles.Contains(tile) ? tile : c.Tiles[0];
            if (Board[pick].Overlay == FactionOverlayTileType.None && MiasmaTilesLeft(owner) > 0)
            {
                PlaceOverlayTile(pick, FactionOverlayTileType.Miasma_Revealed, owner.PlayerIndex);
                Log($"Cowardice: {owner.DisplayName} placed a Miasma Tile on {pick}.");
            }
            AskCowardicePlace(owner, c.Coord, c.Number - 1);
        }

        /// <summary>Cowardice with too few Miasma Tiles in supply: the Necromouser player picks Miasma Tiles on the board to move next to him.</summary>
        void OfferCowardiceMiasma(PlayerState owner, HexCoord at, int count)
        {
            var around = new HashSet<HexCoord>(at.GetNeighbors());
            if (count <= 0 || !around.Any(n => Board.ContainsKey(n) && Board[n].Overlay == FactionOverlayTileType.None)) return;
            var tiles = Board.Values.Where(t => IsMiasma(t) && t.OverlayOwnerPlayerIndex == owner.PlayerIndex && !around.Contains(t.Coord)).Select(t => t.Coord).ToList();
            if (tiles.Count == 0) return;
            var c = NewChoice("cowardice_miasma", owner.PlayerIndex, "Cowardice",
                $"Your Miasma supply is empty. Click one of your Miasma Tiles elsewhere on the board to move it next to the Necromouser ({count} left to place).");
            c.Tiles = tiles; c.Coord = at; c.Number = count; c.CanSkip = true; c.SkipLabel = "Leave the rest";
        }

        void ResolveCowardiceMiasma(PlayerState owner, PendingChoiceState c, HexCoord from)
        {
            if (!Board.TryGetValue(from, out var src) || !IsMiasma(src) || src.OverlayOwnerPlayerIndex != owner.PlayerIndex) return;
            var dest = c.Coord.GetNeighbors().Where(n => Board.ContainsKey(n) && Board[n].Overlay == FactionOverlayTileType.None).Select(n => Board[n]).FirstOrDefault();
            if (dest == null) return;
            src.Overlay = FactionOverlayTileType.None; src.OverlayOwnerPlayerIndex = -1;
            PlaceOverlayTile(dest.Coord, FactionOverlayTileType.Miasma_Revealed, owner.PlayerIndex);
            Log($"Cowardice: {owner.DisplayName} moved the Miasma Tile at {from} next to the Necromouser ({dest.Coord}).");
            OfferCowardiceMiasma(owner, c.Coord, c.Number - 1);
        }

        /// <summary>Cowardice choice answered: the Necromouser moves to the picked tile.</summary>
        void ResolveCowardice(PlayerState owner, HexCoord to)
        {
            var from = Board.Values.FirstOrDefault(t => t.Units.Any(x => x.OwnerPlayerIndex == owner.PlayerIndex && x.Definition.Id == "necromouser"));
            if (from == null) return;
            var u = from.Units.First(x => x.OwnerPlayerIndex == owner.PlayerIndex && x.Definition.Id == "necromouser");
            var dest = Board.TryGetValue(to, out var d) ? d : from;
            if (dest != from && CanAddUnitToTile(dest, owner.PlayerIndex)) { from.Units.Remove(u); dest.Units.Add(u); NoteTravel(u, from.Coord, dest.Coord); }
            else dest = from;
            FinishCowardice(owner, dest);
        }

        private void RemoveUnitFromBoard(HexTileState tile, UnitInstance u, int removerPlayerIndex)
        {
            // Units that joined a battle from an adjacent tile (Vanguard Devotion) are removed from the tile they stand on
            if (!tile.Units.Contains(u))
            {
                var actualTile = Board.Values.FirstOrDefault(t => t.Units.Contains(u));
                if (actualTile != null) tile = actualTile;
            }
            // Ensnared: HP damage breaks the wrapping, and it turns back into the unit it was, for the player it belonged to
            if (u.Definition.Id == "ensnared" && u.EnsnaredFromSeat >= 0 && u.EnsnaredFromSeat < Players.Count && TurnEnsnaredBack(tile, u)) return;
            var owner = Players[u.OwnerPlayerIndex];
            _removedBy[u.InstanceId] = removerPlayerIndex < 0 ? -2 : removerPlayerIndex;
            NoteBountyRemoval(u, removerPlayerIndex);
            int crusadeBonus = (removerPlayerIndex >= 0 && removerPlayerIndex != owner.PlayerIndex &&
                                Players[removerPlayerIndex].Faction.Id == FactionId.PlatypusPapacy &&
                                Players[removerPlayerIndex].CrusadeActive) ? 1 : 0;

            // 1. Necro-mouser Cowardice: when isolated and removed, he moves 2 tiles away and places 3 adjacent Miasma Tiles; the remover scores 1 Authority
            if (u.Definition.Id == "necromouser")
            {
                u.CurrentHP = 1;
                tile.Units.Remove(u);
                // the player who knocked him down scores 2 Authority
                if (removerPlayerIndex >= 0 && removerPlayerIndex != owner.PlayerIndex)
                    AwardAuthority(removerPlayerIndex, 1 + crusadeBonus, "Reduced the Necromouser to 0 HP (Cowardice)");
                // the Necromouser player picks where he flees: any tile 2 away he can stand on
                var escapes = Board.Values.Where(t => HexCoord.Distance(t.Coord, tile.Coord) == 2 && CanAddUnitToTile(t, owner.PlayerIndex)).Select(t => t.Coord).ToList();
                var escapeTile = escapes.Count > 0 ? Board[escapes[0]] : tile;
                escapeTile.Units.Add(u);   // stands here until the choice is answered
                if (escapes.Count <= 1) { FinishCowardice(owner, escapeTile); return; }
                var ch = NewChoice("necro_cowardice", owner.PlayerIndex, "Cowardice",
                    $"The Necromouser flees at 1 HP from {tile.Coord}. Click a tile 2 away to flee to; he loses 3 Dead from the Cauldron and up to 2 Miasma Tiles go around him there.");
                ch.Tiles = escapes;
                ch.CanSkip = false;
                return;
            }

            // 2. Curly Tail Strategic Retreat (Part 15 Faction 1 Lines 427-432):
            // (1) Remover gains 2 Authority. (2) Discard 2 random resources. (3) Return up to 2 equipped Golden items to supply.
            // (4) Place Curly Tail at 2 HP on a War Party tile with 1 Warband unit (or set aside if no War Party).
            if (u.Definition.Id == "curly_tail")
            {
                if (removerPlayerIndex >= 0 && removerPlayerIndex != owner.PlayerIndex)
                    AwardAuthority(removerPlayerIndex, 2 + crusadeBonus, "Removed Curly Tail (Strategic Retreat)");
                for (int i = 0; i < 2 && owner.ResourcePile.Count > 0; i++)
                    ReturnResourceToDeck(owner.ResourcePile, _rng.Next(owner.ResourcePile.Count));

                int itemsToReturn = Mathf.Min(2, u.EquippedItems.Count);
                for (int i = 0; i < itemsToReturn; i++)
                {
                    var removedEq = u.EquippedItems[0];
                    u.EquippedItems.RemoveAt(0);
                    u.MaxHP = Mathf.Max(2, u.MaxHP - removedEq.BonusHP);
                }

                tile.Units.Remove(u);
                owner.CurlyTailHunger = 0; owner.CurlyTailMomentum = 0; owner.CurlyTailThirstForGlory = 0;
                SyncMomentumHp(owner);
                owner.CurlyTailSetAsideForRecruit = true;
                _curlyTailRetreatUnit[owner.PlayerIndex] = u;
                Log("Strategic Retreat! Curly Tail is set aside. Hunger, Momentum and Thirst for Glory drop to 0. He returns to a War Party at the start of your next Draw phase.");
                Reaction(owner, "Strategic Retreat", "Curly Tail was removed. He is set aside with 2 resources and up to 2 golden items lost, and all three meters drop to 0. He comes back at 2 HP with 1 Warband on a War Party at the start of his owner's next Draw phase.");
                return;
            }

            // 3. Trouble Making Tanukis: No Honor Amongst Troublemakers (Line 637)
            if (u.Definition.Id == "band_of_troublemakers")
            {
                tile.Units.Remove(u);
                if (removerPlayerIndex >= 0 && removerPlayerIndex != owner.PlayerIndex)
                    AwardAuthority(removerPlayerIndex, 2 + crusadeBonus, "Removed A Band of Troublemakers");
                int split = 0;
                HexTileState firstDest = null;
                foreach (var n in tile.Coord.GetNeighbors())
                {
                    if (Board.ContainsKey(n) &&
                        (Board[n].EffectiveTerrain == TileTerrainType.Forest ||
                         Board[n].Overlay == FactionOverlayTileType.FallenLeaf_Unflipped ||
                         Board[n].Overlay == FactionOverlayTileType.FallenLeaf_Trap ||
                         Board[n].Overlay == FactionOverlayTileType.FallenLeaf_Prank) &&
                        CanAddUnitToTile(Board[n], owner.PlayerIndex) && split < 3)
                    {
                        SpawnUnit(n, "tanuki", owner, 1);
                        if (firstDest == null) firstDest = Board[n];
                        split++;
                    }
                }
                if (firstDest != null)
                    MoveAndScoreTanukiCoin(tile, firstDest, owner.PlayerIndex);
                Reaction(owner, "No Honor Amongst Troublemakers", $"A Band of Troublemakers was removed and split into {split} Tanuki(s) on the tiles around it.");
                Log($"No Honor Amongst Troublemakers! The Band split into {split} Tanukis on adjacent forest/Fallen Leaves tiles!");
                return;
            }

            // 4. Briared Flower: Last Gasp (Line 888)
            if (u.Definition.Id == "blooming_briar")
            {
                tile.Units.Remove(u);
                // Last Gasp is a Frenzied Bloom ability: only at 0 Thorns
                if (u.Thorns == 0)
                {
                    var enemyHere = tile.Units.FirstOrDefault(x => x.OwnerPlayerIndex != owner.PlayerIndex);
                    if (enemyHere != null)
                    {
                        enemyHere.CurrentHP -= 1;
                        if (enemyHere.CurrentHP <= 0) RemoveUnitFromBoard(tile, enemyHere, owner.PlayerIndex);
                    }
                    var adjForest = Neighbors(tile).FirstOrDefault(n => IsBriarGround(n) && CanAddUnitToTile(n, owner.PlayerIndex));
                    if (adjForest != null)
                        SpawnUnit(adjForest.Coord, "thorned_seed", owner, 1);
                    Reaction(owner, "Last Gasp", "The Blooming Briar was removed at 0 Thorns. " + (enemyHere != null ? $"Its Last Gasp dealt 1 HP to {Players[enemyHere.OwnerPlayerIndex].DisplayName}'s {enemyHere.Definition.Name}" : "No enemy was on its tile to hit") +
                                                     (adjForest != null ? $", and a Thorned Sapling sprouted at {adjForest.Coord}." : "."));
                }
                if (removerPlayerIndex >= 0 && removerPlayerIndex != owner.PlayerIndex)
                    AwardAuthority(removerPlayerIndex, 2 + crusadeBonus, "Removed the Blooming Briar");
                return;
            }

            // 5. Platy-Pope removal (Line 560): Papacy loses 1 Authority, remover gains 2 Authority, Pope returns next Excavation phase
            if (u.Definition.Id == "platy_pope")
            {
                owner.PlatyPopeOnBoard = false;
                // "During a Crusade ... when the Platy-Pope is removed by an enemy: you lose 1 Authority"
                bool lost = owner.CrusadeActive && removerPlayerIndex >= 0 && removerPlayerIndex != owner.PlayerIndex && WinnerPlayerIndex < 0;
                if (lost) owner.Authority = Mathf.Max(0, owner.Authority - 1);
                Reaction(owner, "Platy-Pope falls", "Platy-Pope was removed" + (lost ? " during a Crusade, so the Papacy loses 1 Authority." : ".") + " He comes back in the Papacy's next Excavation phase.");
            }

            tile.Units.Remove(u);
            // Carnivorous Queen: the Chrysalis counts as a building when removed (1 Authority)
            if (owner.Faction.Id == FactionId.CarnivorousQueen)
            {
                if (u.Definition.Id == "chrysalis")
                {
                    if (tile.Building != null && tile.Building.Type == BuildingType.Chrysalis) tile.Building = null;
                    if (removerPlayerIndex >= 0 && removerPlayerIndex != owner.PlayerIndex)
                        AwardAuthority(removerPlayerIndex, 1 + crusadeBonus, "Removed a Chrysalis");
                }
            }
            if (owner.Faction.Id == FactionId.GoatCabal && DemonIds.Contains(u.Definition.Id))
            {
                owner.DemonStates[u.Definition.Id] = DemonUnsummoned;   // it can be summoned again at its full cost
                if (u.Definition.Id == "serpentine_sovereign") owner.RoyalDecreeArmed = false;
            }

            // Score Authority for removing other Special Units
            if (u.Definition.IsSpecialUnit && removerPlayerIndex >= 0 && removerPlayerIndex != u.OwnerPlayerIndex)
            {
                int authGain = 2;
                if (owner.Faction.Id == FactionId.Necromouser)
                {
                    if (u.Definition.Id == "the_bloat")
                    {
                        authGain = 1;
                        Players[removerPlayerIndex].ResourcePile.Add(DrawRandomResourceCard());
                    }
                    else authGain = 1;   // every summon the Necromouser raises is worth 1
                }
                else if (u.Definition.Id == "capybara_trader" || u.Definition.Id == "mole_and_shrew" || u.Definition.Id == "mole" || u.Definition.Id == "shrew")
                {
                    authGain = 1;   // the Trader; the Mole or the Shrew (splitting the duo removes one of them)
                }
                AwardAuthority(removerPlayerIndex, authGain + crusadeBonus, $"Removed {u.Definition.Name}");
                // Necro-mouser: an attacker who removes an equipped special unit may loot 1 material from its equipment
                if (owner.Faction.Id == FactionId.Necromouser && u.EquippedItems.Count > 0 &&
                    PendingBattle != null && PendingBattle.Attacker.PlayerIndex == removerPlayerIndex)
                    OfferNecroEquipmentLoot(Players[removerPlayerIndex], owner, u);
            }

            if (u.Definition.Id == "mole_and_shrew") StartSplit(owner, tile);

            // Necro-mouser Miasma trigger (Line 667 & Line 675): Any unit removed on or adjacent to a Miasma Tile places 1 unit onto Cauldron & awakens Necromouser
            bool onOrAdjMiasma = (tile.Overlay == FactionOverlayTileType.Miasma_Hidden || tile.Overlay == FactionOverlayTileType.Miasma_Revealed) ||
                                 tile.Coord.GetNeighbors().Any(n => Board.ContainsKey(n) &&
                                     (Board[n].Overlay == FactionOverlayTileType.Miasma_Hidden || Board[n].Overlay == FactionOverlayTileType.Miasma_Revealed));
            if (onOrAdjMiasma)
            {
                foreach (var necroPlayer in Players.Where(pl => pl.Faction.Id == FactionId.Necromouser))
                {
                    // "place 1 of those removed units from each faction onto the Cauldron" (once per faction per removal)
                    if (_cauldronCountedThisEvent.Add(necroPlayer.PlayerIndex * 16 + owner.PlayerIndex))
                    {
                        necroPlayer.NecromouserCauldronDeadCount++;
                        Reaction(necroPlayer, "The Cauldron", $"{owner.DisplayName}'s {u.Definition.Name} was removed on or next to a Miasma Tile, so 1 Dead went into the Necromouser's Cauldron (now {necroPlayer.NecromouserCauldronDeadCount}).");
                    }
                    if (!necroPlayer.NecromouserAwakened)
                    {
                        // he rises on a tile next to where the unit fell (the Necromouser player picks), with 2 Skeletons
                        necroPlayer.NecromouserAwakened = true;
                        int ns = necroPlayer.PlayerIndex;
                        var spots = tile.Coord.GetNeighbors().Where(n => Board.ContainsKey(n) && NecroAwakenSpot(Board[n], ns)).ToList();
                        if (spots.Count == 0) spots = tile.Coord.GetNeighbors().Where(n => Board.ContainsKey(n) && CanAddUnitToTile(Board[n], ns)).ToList();
                        if (spots.Count == 1) NecroAwaken(necroPlayer, spots[0]);
                        else if (spots.Count > 1)
                        {
                            var ac = NewChoice("necro_awaken", ns, "Necromouser awakens",
                                $"A unit fell at {tile.Coord}. Click a green tile next to it: the Necromouser rises there with 2 Skeletons.");
                            ac.Tiles = spots; ac.CanSkip = false;
                        }
                        else NecroAwaken(necroPlayer, tile.Coord);
                    }
                }
            }
        }

        /// <summary>A tile the Necromouser can rise on: room for him and 2 Skeletons, and not a Fire Tile.</summary>
        private bool NecroAwakenSpot(HexTileState t, int seat) =>
            t.Overlay != FactionOverlayTileType.Fire && !IsGlacier(t) && t.Units.Count(u => u.OwnerPlayerIndex == seat) <= MaxUnitsPerFactionPerTile - 3 &&
            t.Units.Count <= MaxUnitsPerTile - 3 && CanAddUnitToTile(t, seat);

        internal void NecroAwaken(PlayerState necro, HexCoord at)
        {
            SpawnUnit(at, "necromouser", necro, 1);
            int sk = Mathf.Min(2, UnitSupplyLeft(necro, "skeleton"));
            if (sk > 0) SpawnUnit(at, "skeleton", necro, sk);
            Log($"THE NECROMOUSER AWAKENS at {at} with {sk} Skeleton(s)!");
        }

        // =====================================================================
        // HELPERS: AUTHORITY, SPECIFIC RESOURCE GAIN (Part 2 Lines 55-58), DECKS, SPAWNING
        // =====================================================================

        public void AwardAuthority(int playerIndex, int amount, string reason)
        {
            if (playerIndex < 0 || playerIndex >= Players.Count || amount == 0) return;
            if (WinnerPlayerIndex >= 0) return;   // the game is over: Authority no longer changes
            var p = Players[playerIndex];
            // Part 7 Line 165: Authority floor cannot go below 0
            p.Authority = Mathf.Max(0, p.Authority + amount);
            Log($"{p.DisplayName} gained +{amount} Authority ({reason}) -> Total: {p.Authority}/{VictoryAuthorityThreshold}.");

            if (p.Authority >= VictoryAuthorityThreshold && WinnerPlayerIndex < 0)
            {
                WinnerPlayerIndex = playerIndex;
                CurrentPhase = TurnPhase.GameOver;
                Log($"VICTORY! {p.DisplayName} ({p.Faction.Name}) reached {p.Authority} Authority and won the game!");
            }
        }

        /// <summary>Tutorial only: the next random resource draws, in order (taken from the deck when it has them).</summary>
        public List<ResourceType> ForcedResourceDraws = new List<ResourceType>();

        /// <summary>How many times the resource deck ran out this game (for the simulator).</summary>
        public int DeckRefills;

        public ResourceType DrawRandomResourceCard()
        {
            if (ForcedResourceDraws.Count > 0)
            {
                var want = ForcedResourceDraws[0];
                ForcedResourceDraws.RemoveAt(0);
                int at = ResourceDeck.LastIndexOf(want);
                if (at >= 0) ResourceDeck.RemoveAt(at);
                return want;
            }
            if (ResourceDeck.Count == 0)
            {
                DeckRefills++;
                // The deck ran out: the Burned Area is shuffled back in (a fresh 50-card deck would add resources that
                // are still in players' piles). Only if nothing is burned either does a new deck come out.
                if (!RecycleBurnedIntoDeck("The resource deck ran out"))
                {
                    ResourceDeck = RulebookDatabase.BuildStandard50ResourceDeck();
                    Log("The resource deck and the Burned Area were both empty: a new resource deck was shuffled.");
                }
                Shuffle(ResourceDeck);
            }
            var card = ResourceDeck[ResourceDeck.Count - 1];
            ResourceDeck.RemoveAt(ResourceDeck.Count - 1);
            return card;
        }

        /// <summary>
        /// Part 2 Lines 55-58: Gaining a specific resource "from the resource deck":
        /// - Search the resource deck for that card, add it to your Resource Pile, and shuffle the deck.
        /// - If no Gold is left when you would gain Gold, roll 1d6: odd -> gain 1 Stone, even -> gain 1 Wood.
        /// - If no Stone or no Wood is left when you would gain it, gain the other basic resource instead.
        /// </summary>
        /// <summary>Shuffles the Burned Area (all but Charcoal) back into the resource deck. False when nothing is burned.</summary>
        bool RecycleBurnedIntoDeck(string why)
        {
            var back = BurnedResources.Where(r => r != ResourceType.Charcoal).ToList();
            if (back.Count == 0) return false;
            BurnedResources.RemoveAll(r => r != ResourceType.Charcoal);
            ResourceDeck.AddRange(back);
            Shuffle(ResourceDeck);
            Log($"{why}: the {back.Count} burned resources were shuffled back into the resource deck.");
            return true;
        }

        /// <summary>How many resources can still come from the deck (the deck plus the Burned Area, which is shuffled back in when needed).</summary>
        public int ResourcesObtainable() => ResourceDeck.Count + BurnedResources.Count(r => r != ResourceType.Charcoal);

        public void GainSpecificResourceFromDeck(PlayerState p, ResourceType requested)
        {
            // Neither the card nor its fallback is in the deck: bring the burned resources back first
            if (!ResourceDeck.Contains(requested))
            {
                bool fallbackInDeck = requested == ResourceType.Gold
                    ? ResourceDeck.Contains(ResourceType.Wood) || ResourceDeck.Contains(ResourceType.Stone)
                    : ResourceDeck.Contains(requested == ResourceType.Stone ? ResourceType.Wood : ResourceType.Stone);
                if (BurnedResources.Contains(requested) || !fallbackInDeck)
                    RecycleBurnedIntoDeck($"No {requested} left in the resource deck");
            }
            int idx = ResourceDeck.IndexOf(requested);
            if (idx >= 0)
            {
                ResourceDeck.RemoveAt(idx);
                Shuffle(ResourceDeck);
                p.ResourcePile.Add(requested);
                return;
            }

            if (requested == ResourceType.Gold)
            {
                int roll = EffectRoll(p.PlayerIndex, "No Gold left in the deck: odd = Stone, even = Wood");
                ResourceType fallback = (roll % 2 == 1) ? ResourceType.Stone : ResourceType.Wood;
                Log($"No Gold left in Resource Deck -> Rolled {roll} for fallback ({fallback}).");
                GainSpecificResourceFromDeck(p, fallback);
                return;
            }

            ResourceType otherBasic = (requested == ResourceType.Stone) ? ResourceType.Wood : ResourceType.Stone;
            int otherIdx = ResourceDeck.IndexOf(otherBasic);
            if (otherIdx >= 0)
            {
                ResourceDeck.RemoveAt(otherIdx);
                Shuffle(ResourceDeck);
                p.ResourcePile.Add(otherBasic);
            }
        }

        public void ReturnResourceToDeck(List<ResourceType> pile, int index)
        {
            if (index < 0 || index >= pile.Count) return;
            var card = pile[index];
            pile.RemoveAt(index);
            if (card != ResourceType.Charcoal && card != ResourceType.Rotten)   // a discarded Rotten card goes back to the Apothecaries' supply
            {
                ResourceDeck.Insert(_rng.Next(ResourceDeck.Count + 1), card);
            }
        }

        public void GrantResourceCostToPile(PlayerState p, ResourceCost gain)
        {
            for (int i = 0; i < gain.Wood; i++) GainSpecificResourceFromDeck(p, ResourceType.Wood);
            for (int i = 0; i < gain.Stone; i++) GainSpecificResourceFromDeck(p, ResourceType.Stone);
            for (int i = 0; i < gain.Gold; i++) GainSpecificResourceFromDeck(p, ResourceType.Gold);
            if (p.Faction.Id == FactionId.FirestartingSquirrels)   // only the Squirrels ever hold Charcoal
                for (int i = 0; i < gain.Charcoal; i++) GainCharcoal(p);
        }

        /// <summary>The Squirrels gain 1 Charcoal, if any of the 6 Charcoal cards is left in the supply (it never goes below 0).</summary>
        public bool GainCharcoal(PlayerState p)
        {
            if (p.ResourcePile.Count(r => r == ResourceType.Charcoal) >= 6) { Log($"{p.DisplayName} already holds all 6 Charcoal cards."); return false; }
            p.ResourcePile.Add(ResourceType.Charcoal);
            return true;
        }

        public RelicCardDef DrawRelicCard()
        {
            if (RelicDeck.Count == 0)
            {
                if (RelicDiscardPile.Count == 0) return null;
                RelicDeck.AddRange(RelicDiscardPile);
                RelicDiscardPile.Clear();
                Shuffle(RelicDeck);
                Log("Relic Deck empty -> Shuffled Discard Area to form a new Relic Deck.");
            }
            var top = RelicDeck[RelicDeck.Count - 1];
            RelicDeck.RemoveAt(RelicDeck.Count - 1);
            return top;
        }

        public void RefillExcavationArea()
        {
            if (AllAtOnce) return;   // All At Once has no Excavation Area (relics come from the Draw phase pick)
            while (ExcavationArea.Count < ExcavationAreaCapacity)
            {
                var card = DrawRelicCard();
                if (card == null) break;
                ExcavationArea.Add(card);
            }
        }

        public List<UnitInstance> SpawnUnit(HexCoord coord, string unitId, PlayerState owner, int count = 1, bool ignoreStackingLimit = false)
        {
            var list = new List<UnitInstance>();
            if (!Board.TryGetValue(coord, out var tile)) return list;
            var def = owner.Faction.Units.FirstOrDefault(u => u.Id == unitId);
            if (def == null) return list;
            // the Briar's plants can only be placed or recruited on forest or Fallen Leaves tiles
            if ((unitId == "blooming_briar" || unitId == "thorned_seed") && !IsBriarGround(tile)) return list;

            int onBoardSupplyUsed = Board.Values.SelectMany(t => t.Units).Count(u => !u.BountyCopy && (u.OwnerPlayerIndex == owner.PlayerIndex || u.HiredFromSeat == owner.PlayerIndex || u.ContractedFromSeat == owner.PlayerIndex) && u.Definition.ModelId == unitId);
            if (unitId == "goat") onBoardSupplyUsed += owner.GoatPurged;   // Purged Goats sit on the Purgatory card, not in the supply
            int availableSupply = Mathf.Max(0, def.SupplyCount - onBoardSupplyUsed);

            int sameFactionOnTile = tile.Units.Count(u => u.OwnerPlayerIndex == owner.PlayerIndex);
            int stackingRoom = ignoreStackingLimit ? 99 : RoomOnTile(tile, owner.PlayerIndex);

            int toSpawn = Mathf.Min(count, Mathf.Min(availableSupply, stackingRoom));

            for (int i = 0; i < toSpawn; i++)
            {
                // Momentum 3+: +1 HP for Curly Tail only (never his Warbands)
                int bonusHp = (unitId == "curly_tail" && owner.CurlyTailMomentumHp > 0) ? 1 : 0;
                var inst = new UnitInstance
                {
                    InstanceId = $"{unitId}_{_unitUidCounter++}",
                    OwnerPlayerIndex = owner.PlayerIndex,
                    Faction = owner.Faction.Id,
                    Definition = def,
                    CurrentHP = def.BaseMaxHP + bonusHp,
                    MaxHP = def.BaseMaxHP + bonusHp,
                    IsGuest = BecomesGuestOnArrival(tile, owner.PlayerIndex, unitId)
                };
                tile.Units.Add(inst);
                list.Add(inst);
            }

            // Trouble Making Tanukis: Score Coin immediately if Shrine is built on a Coin or Coin is on tile with Shrine
            if (owner.Faction.Id == FactionId.TroubleMakingTanukis && tile.Building != null && tile.Building.Type == BuildingType.Shrine &&
                tile.Tokens.Any(t => t.Type == TokenType.Coin))
            {
                tile.Tokens.RemoveAll(t => t.Type == TokenType.Coin);
                AwardAuthority(owner.PlayerIndex, 3, "Coin Scored at Shrine");
            }

            return list;
        }

        /// <summary>
        /// Watering Hole (Part 15 Faction 7): an enemy unit that enters a tile with a Wallow and a Capybara unit, or a tile
        /// with the Riverkeeper, becomes a Guest.
        /// </summary>
        internal bool BecomesGuestOnArrival(HexTileState tile, int unitOwner, string unitId = null)
        {
            var capy = Players.FirstOrDefault(pl => pl.Faction != null && pl.Faction.Id == FactionId.CapybaraCaravan);
            if (capy == null) return false;
            if (capy.PlayerIndex == unitOwner) return false;   // the Capybaras' own units (the Riverkeeper and the Trader too) are never Guests
            bool wallow = tile.Building != null && tile.Building.Type == BuildingType.Wallow && tile.Building.OwnerPlayerIndex == capy.PlayerIndex;
            bool capybara = tile.Units.Any(u => u.OwnerPlayerIndex == capy.PlayerIndex && u.Definition.Id == "capybara");
            bool riverkeeper = tile.Units.Any(u => u.OwnerPlayerIndex == capy.PlayerIndex && u.Definition.Id == "riverkeeper");
            return (wallow && capybara) || riverkeeper;
        }

        /// <summary>Watering Hole case 4: enemy units on the Riverkeeper's tile become Guests when it arrives.</summary>
        internal void WelcomeGuestsAtRiverkeeper(HexTileState tile)
        {
            var rk = tile.Units.FirstOrDefault(u => u.Definition.Id == "riverkeeper");
            if (rk == null) return;
            foreach (var u in tile.Units.Where(u => u.OwnerPlayerIndex != rk.OwnerPlayerIndex)) u.IsGuest = true;
        }

        /// <summary>Watering Hole: guests that attack the Trader or the Riverkeeper, or destroy a Wallow, stop being guests.</summary>
        internal void EndGuestStatus(IEnumerable<UnitInstance> units, string why)
        {
            var ended = units.Where(u => u.IsGuest).ToList();
            // one guest breaking the Watering Hole's peace makes every guest of that faction a Deceiver
            var owners = ended.Select(u => u.OwnerPlayerIndex).Distinct().ToList();
            foreach (var t in Board.Values)
                foreach (var u in t.Units.Where(x => x.IsGuest && owners.Contains(x.OwnerPlayerIndex) && !ended.Contains(x)))
                    ended.Add(u);
            foreach (var u in ended) { u.IsGuest = false; u.IsDeceiver = true; }
            if (ended.Count > 0)
            {
                Log($"{Players[ended[0].OwnerPlayerIndex].DisplayName}'s guests {why}: they are Deceivers now.");
                var capy = Players.FirstOrDefault(pl => pl.Faction != null && pl.Faction.Id == FactionId.CapybaraCaravan);
                if (capy != null)
                    Reaction(capy, "Deceivers", $"{Players[ended[0].OwnerPlayerIndex].DisplayName}'s guests {why}. They are Deceivers now: they can never be guests again, and your Riverkeeper can drown them (Retribution).");
            }
        }

        public void PlaceBuilding(HexCoord coord, BuildingType type, PlayerState owner)
        {
            if (!Board.TryGetValue(coord, out var tile) || type == BuildingType.None) return;
            if (BuildingSupplyLeft(owner, type) <= 0) { Log($"{owner.DisplayName} has no {type} left in supply."); return; }   // a supply never goes below 0
            tile.Building = new BuildingInstance
            {
                Type = type,
                OwnerPlayerIndex = owner.PlayerIndex,
                Faction = owner.Faction.Id
            };

            // Trouble Making Tanukis: Placing a Shrine on a tile with a Coin Token immediately scores the Coin for 2 Authority (Line 612)
            if (type == BuildingType.Shrine && tile.Tokens.Any(t => t.Type == TokenType.Coin))
            {
                tile.Tokens.RemoveAll(t => t.Type == TokenType.Coin);
                AwardAuthority(owner.PlayerIndex, 3, "Shrine Built on Coin Token");
            }
            // Capybara Caravan Watering Hole case 2: building a Wallow on a tile that already has enemy units makes them Guests
            if (type == BuildingType.Wallow)
            {
                foreach (var enemy in tile.Units.Where(u => u.OwnerPlayerIndex != owner.PlayerIndex ||
                                                            ((u.Definition.Id == "riverkeeper" || u.Definition.Id == "capybara_trader") &&
                                                             tile.Units.Any(c => c.OwnerPlayerIndex == owner.PlayerIndex && c.Definition.Id == "capybara"))))
                    enemy.IsGuest = true;
            }
            // The Chrysalis is also a 0/2/2 unit standing on its own tile
            if (type == BuildingType.Chrysalis && !tile.Units.Any(u => u.OwnerPlayerIndex == owner.PlayerIndex && u.Definition.Id == "chrysalis"))
                foreach (var cu in SpawnUnit(coord, "chrysalis", owner, 1, ignoreStackingLimit: true)) cu.IsTrapped = true;
        }

        public void PlaceToken(HexCoord coord, TokenType type, PlayerState owner)
        {
            if (!Board.TryGetValue(coord, out var tile) || type == TokenType.None) return;
            if (tile.Tokens.Count >= 2) return; // Max 2 tokens per tile (Part 4 Line 97)
            // a supply never goes below 0 (tokens a faction doesn't own a supply of, such as Coins at setup, aren't limited here)
            if ((type == TokenType.Catapult || RulebookDatabase.TokenSupply(owner.Faction.Id).Any(kv => kv.Key == type)) && TokenSupplyLeft(owner, type) <= 0)
            {
                Log($"{owner.DisplayName} has no {TokenNames.Of(type)} Tokens left in supply.");
                return;
            }
            // Two Coin Tokens may share a tile now (a Tanuki can carry 2); the 2-token limit above still applies

            tile.Tokens.Add(new TokenInstance
            {
                Type = type,
                OwnerPlayerIndex = owner.PlayerIndex,
                Faction = owner.Faction.Id,
                RemainingUses = 2
            });
        }

        /// <summary>How many of this kind of unique tile its owner still has in supply (Fallen Leaves: the stack).</summary>
        public int OverlaySupplyLeft(PlayerState p, FactionOverlayTileType overlay)
        {
            switch (overlay)
            {
                case FactionOverlayTileType.Fire: return FireTilesLeft(p);
                case FactionOverlayTileType.Miasma_Hidden:
                case FactionOverlayTileType.Miasma_Revealed: return MiasmaTilesLeft(p);
                case FactionOverlayTileType.Glacier: return GlacierTilesLeft(p);
                case FactionOverlayTileType.SupplyLine: return SupplyLineTilesLeft(p);
                case FactionOverlayTileType.CapybaraStream: return StreamTilesLeft(p);
                case FactionOverlayTileType.FallenLeaf_Unflipped:
                case FactionOverlayTileType.FallenLeaf_Trap:
                case FactionOverlayTileType.FallenLeaf_Prank: return p.FallenLeavesStack.Count;
                default: return 1;
            }
        }
        public const int CapybaraStreamSupply = 12;   // 4 placed at setup, then 8 left in the supply
        public int StreamTilesLeft(PlayerState p) => Math.Max(0, CapybaraStreamSupply - Board.Values.Count(t =>
            (t.Overlay == FactionOverlayTileType.CapybaraStream && t.OverlayOwnerPlayerIndex == p.PlayerIndex) ||
            (t.UnderFireOverlay == FactionOverlayTileType.CapybaraStream && t.UnderFireOwner == p.PlayerIndex)));
        static string OverlayName(FactionOverlayTileType o) =>
            o == FactionOverlayTileType.CapybaraStream ? "Stream Tiles" : o == FactionOverlayTileType.SupplyLine ? "Supply Line Tiles" :
            o == FactionOverlayTileType.Glacier ? "Glacier Tiles" : o == FactionOverlayTileType.Fire ? "Fire Tiles" :
            (o == FactionOverlayTileType.Miasma_Hidden || o == FactionOverlayTileType.Miasma_Revealed) ? "Miasma Tiles" : "Fallen Leaves tiles";

        public void PlaceOverlayTile(HexCoord coord, FactionOverlayTileType overlay, int ownerPlayerIndex)
        {
            if (!Board.TryGetValue(coord, out var tile)) return;
            if (tile.Overlay != FactionOverlayTileType.None) return; // A unique faction tile cannot replace another unique faction tile (Line 102)
            // A supply never goes below 0: with none of this tile left, nothing is placed.
            if (ownerPlayerIndex >= 0 && ownerPlayerIndex < Players.Count && OverlaySupplyLeft(Players[ownerPlayerIndex], overlay) <= 0)
            {
                Log($"{Players[ownerPlayerIndex].DisplayName} has no {OverlayName(overlay)} left in supply.");
                return;
            }
            if (overlay == FactionOverlayTileType.FallenLeaf_Unflipped)
            {
                // Take a random Fallen Leaves tile from the Tanuki player's supply; none left means none can be placed.
                if (ownerPlayerIndex < 0 || ownerPlayerIndex >= Players.Count) return;
                var leaves = Players[ownerPlayerIndex].FallenLeavesStack;
                if (leaves.Count == 0)
                {
                    Log($"{Players[ownerPlayerIndex].DisplayName} has no Fallen Leaves tiles left in supply.");
                    return;
                }
                int pick = _rng.Next(leaves.Count);
                tile.LeafIsTrap = leaves[pick];
                tile.LeafIsStarter = false;
                leaves.RemoveAt(pick);
            }
            tile.Overlay = overlay;
            tile.OverlayOwnerPlayerIndex = ownerPlayerIndex;
            if (Roads.Count > 0) SweepCoveredRoads();
        }

        private void Shuffle<T>(List<T> list)
        {
            int n = list.Count;
            while (n > 1)
            {
                n--;
                int k = _rng.Next(n + 1);
                T value = list[k];
                list[k] = list[n];
                list[n] = value;
            }
        }
    }
}
