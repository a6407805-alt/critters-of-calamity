using System;
using System.Collections.Generic;
using System.Linq;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    /// <summary>
    /// The start of a game, before the first turn:
    /// 1. Part 3: every player rolls a six-sided die; the highest roll picks a faction first, then the next highest, and so on.
    /// 2. Players pick factions in that order (each faction once).
    /// 3. Part 5: every player rolls a six-sided die again; the highest roll takes the first turn and play continues clockwise.
    /// 4. Every deck is shuffled and starting cards are dealt. Capybara Caravan places its streams, then each
    ///    player, in reverse turn order, clicks the tiles for their starting pieces (Part 15 "Setup"). The Tanuki
    ///    player's Coin Tokens go down after everyone else, then the first turn begins.
    /// Ties are rerolled: only the tied players roll again, and their new roll breaks the tie.
    /// </summary>
    public enum SetupStepKind { Faction, CapybaraStreams, TanukiCoins }

    public partial class CrittersGameEngine
    {
        /// <summary>Seat index of the player who took the first turn (setup runs in reverse from here).</summary>
        public int FirstPlayerIndex;

        /// <summary>For each seat, every six-sided die result rolled in the current roll-off (rerolls are appended).</summary>
        public List<List<int>> PreGameRollHistory = new List<List<int>>();
        /// <summary>For each seat, the two dice of their latest roll (0 = not rolled yet).</summary>
        public List<int> PreGameLastDie1 = new List<int>();
        public List<int> PreGameLastDie2 = new List<int>();
        /// <summary>Seats that still need to roll in the current round (everyone at first, then only tied players).</summary>
        public List<int> PreGameSeatsToRoll = new List<int>();

        /// <summary>Turn order drawn at random when the game starts: seat of the 1st player, then the 2nd, and so on (clockwise from the 1st).</summary>
        public List<int> TurnOrder = new List<int>();

        /// <summary>Faction pick order (reverse turn order: whoever goes last picks first) and how many have picked.</summary>
        public List<int> FactionPickOrder = new List<int>();
        public int FactionPickCursor;

        /// <summary>Players in setup order (reverse turn order), how many have finished, and the current player's chosen tiles.</summary>
        public List<int> SetupOrder = new List<int>();
        public int SetupCursor;
        public List<HexCoord> SetupPicks = new List<HexCoord>();
        /// <summary>What each setup step is: a faction's normal setup, the Capybara streams, or the Tanuki coins.</summary>
        public List<SetupStepKind> SetupKinds = new List<SetupStepKind>();

        public SetupStepKind CurrentSetupKind =>
            CurrentSetupPlayer >= 0 && SetupCursor < SetupKinds.Count ? SetupKinds[SetupCursor] : SetupStepKind.Faction;

        /// <summary>How many tiles the current setup step needs.</summary>
        public int CurrentSetupTilesNeeded
        {
            get
            {
                int seat = CurrentSetupPlayer;
                if (seat < 0) return 0;
                switch (CurrentSetupKind)
                {
                    case SetupStepKind.CapybaraStreams: return CapybaraStreamTiles;
                    case SetupStepKind.TanukiCoins: return 12;
                }
                return SetupTilesNeeded(Players[seat].Faction.Id);
            }
        }

        public string CurrentSetupInstructions
        {
            get
            {
                int seat = CurrentSetupPlayer;
                if (seat < 0) return "";
                switch (CurrentSetupKind)
                {
                    case SetupStepKind.CapybaraStreams:
                        return $"Special setup, before anyone else: click {CapybaraStreamTiles} forest tiles one at a time to turn them into streams. Each new stream must touch a stream and can't go on the outer ring of the map.";
                    case SetupStepKind.TanukiCoins:
                        return "Everyone has set up. Click 12 different forest tiles for your Coin Tokens. Coins must be at least 2 tiles apart, at least 2 tiles from your Shrine, and not on a tile with another player's pieces.";
                }
                if (SetupFallbackSeat == seat && SetupFallbackTiles.Count > 0)
                    return $"No tile passes the setup rules for you, so you set up on the free tile farthest from everyone else's pieces. {SetupFallbackTiles.Count} tiles tie for farthest: click the one you want.";
                return SetupInstructions(Players[seat].Faction.Id);
            }
        }

        /// <summary>A player with no legal setup tile whose farthest free tiles tie: they pick one of these.</summary>
        public List<HexCoord> SetupFallbackTiles = new List<HexCoord>();
        public int SetupFallbackSeat = -1;

        public bool IsPreGame => CurrentPhase == TurnPhase.PreGame_DraftRoll ||
                                 CurrentPhase == TurnPhase.PreGame_FactionPick ||
                                 CurrentPhase == TurnPhase.PreGame_TurnOrderRoll ||
                                 CurrentPhase == TurnPhase.PreGame_ReverseFactionSetup;

        public int CurrentSetupPlayer =>
            CurrentPhase == TurnPhase.PreGame_ReverseFactionSetup && SetupCursor < SetupOrder.Count ? SetupOrder[SetupCursor] : -1;

        public int CurrentFactionPicker =>
            CurrentPhase == TurnPhase.PreGame_FactionPick && !IsBanVoting && FactionPickCursor < FactionPickOrder.Count
                ? FactionPickOrder[FactionPickCursor] : -1;

        /// <summary>
        /// Starts a game at the roll for faction pick order. The board is built and players are seated, but
        /// nobody has a faction yet and no cards are dealt.
        /// </summary>
        public void StartPreGame(List<string> playerNames)
        {
            PrepareTableAndPlayers(playerNames);
            StartRollOff();   // keeps the roll lists sized (nobody rolls any more)
            PreGameSeatsToRoll.Clear();
            // Turn order is drawn at random: a random first player, then clockwise. Factions are picked in reverse turn order.
            int first = _rng.Next(Players.Count);
            TurnOrder = Enumerable.Range(0, Players.Count).Select(i => (first + i) % Players.Count).ToList();
            FirstPlayerIndex = first;
            FactionPickOrder = Enumerable.Reverse(TurnOrder).ToList();
            FactionPickCursor = 0;
            CurrentPhase = TurnPhase.PreGame_FactionPick;
            Log($"Turn order: {string.Join(", ", TurnOrder.Select((sx, i) => $"{Ordinal(i + 1)} {Players[sx].DisplayName}"))}. Factions are picked in reverse order, so {Players[FactionPickOrder[0]].DisplayName} picks first.");
            if (DraftMode && Players.Count == 4) StartDraft();
            OnStateChanged?.Invoke();
        }

        public bool CanRollPreGameDice(int seat)
        {
            if (CurrentPhase != TurnPhase.PreGame_DraftRoll && CurrentPhase != TurnPhase.PreGame_TurnOrderRoll) return false;
            return PreGameSeatsToRoll.Contains(seat);
        }

        public bool RollPreGameDice(int seat)
        {
            if (!CanRollPreGameDice(seat)) return false;

            int total = RollD6();
            PreGameRollHistory[seat].Add(total);
            PreGameLastDie1[seat] = total;
            PreGameLastDie2[seat] = 0;
            PreGameSeatsToRoll.Remove(seat);

            string what = CurrentPhase == TurnPhase.PreGame_DraftRoll ? "faction pick order" : "turn order";
            Log($"{Players[seat].DisplayName} rolled {total} for {what}.");

            if (PreGameSeatsToRoll.Count == 0)
                ResolveRollOff();

            OnStateChanged?.Invoke();
            return true;
        }

        // ------------------------------------------------------------------
        // DRAFT MODE (4 players): 6 random factions, one ban vote each, then a reverse draft of the 5 left
        // ------------------------------------------------------------------
        public const int DraftPoolSize = 6, DraftTieRevotes = 5;
        /// <summary>Set before StartPreGame: play the 4-player draft (6 random factions, ban one, then draft).</summary>
        public bool DraftMode;
        /// <summary>The factions in the draft (the 6 drawn, minus the banned one once the vote is over).</summary>
        public List<FactionId> DraftPool = new List<FactionId>();
        /// <summary>What the ban vote is between right now (all 6 at first, then only the tied ones). Empty when the vote is over.</summary>
        public List<FactionId> BanCandidates = new List<FactionId>();
        /// <summary>Each seat's ban vote this round (-1 = not voted yet).</summary>
        public List<int> BanVotes = new List<int>();
        public int BanRound, BanTwoWayTies;
        public FactionId? BannedFaction;
        public bool IsBanVoting => CurrentPhase == TurnPhase.PreGame_FactionPick && BanCandidates.Count > 0;

        void StartDraft()
        {
            var all = RulebookDatabase.GetAllFactions().Select(f => f.Id).ToList();
            DraftPool.Clear();
            for (int i = 0; i < DraftPoolSize && all.Count > 0; i++) { int k = _rng.Next(all.Count); DraftPool.Add(all[k]); all.RemoveAt(k); }
            BanCandidates = DraftPool.ToList();
            BanVotes = Enumerable.Repeat(-1, Players.Count).ToList();
            BanRound = 0; BanTwoWayTies = 0; BannedFaction = null;
            Log($"Draft: the factions in play are {string.Join(", ", DraftPool.Select(FactionName))}. Everyone votes to ban one.");
        }

        static string FactionName(FactionId f) => RulebookDatabase.GetAllFactions().First(x => x.Id == f).Name;

        /// <summary>Seats that still have to vote in this round of the ban vote.</summary>
        public List<int> SeatsToBanVote => IsBanVoting ? Enumerable.Range(0, Players.Count).Where(i => BanVotes[i] < 0).ToList() : new List<int>();

        public bool CanBanVote(int seat, FactionId f) =>
            IsBanVoting && seat >= 0 && seat < BanVotes.Count && BanVotes[seat] < 0 && BanCandidates.Contains(f);

        public bool BanVote(int seat, FactionId f)
        {
            if (!CanBanVote(seat, f)) return false;
            BanVotes[seat] = (int)f;
            Log($"{Players[seat].DisplayName} cast a ban vote.");
            if (BanVotes.All(v => v >= 0)) TallyBanVotes();
            OnStateChanged?.Invoke();
            return true;
        }

        void TallyBanVotes()
        {
            var counts = BanCandidates.ToDictionary(f => f, f => BanVotes.Count(v => v == (int)f));
            int top = counts.Values.Max();
            var tied = BanCandidates.Where(f => counts[f] == top).ToList();
            string tally = string.Join(", ", BanCandidates.Where(f => counts[f] > 0).Select(f => $"{FactionName(f)} {counts[f]}"));
            if (tied.Count == 2) BanTwoWayTies++;
            // a second tie (the revote drew again): one of the tied factions is banned at random
            bool coinFlip = tied.Count > 1 && BanRound >= 1;
            if (tied.Count > 1 && !coinFlip)
            {
                // a tie: the options with fewer votes drop out and everyone votes again between the tied ones
                BanRound++;
                BanCandidates = tied;
                BanVotes = Enumerable.Repeat(-1, Players.Count).ToList();
                Log($"Ban vote tied ({tally}). Vote again between {string.Join(" and ", tied.Select(FactionName))}.");
                Announce("Ban vote tied", $"The votes were {tally}. The others drop out: vote again between {string.Join(" and ", tied.Select(FactionName))}.");
                return;
            }
            var banned = tied.Count == 1 ? tied[0] : tied[_rng.Next(tied.Count)];
            BannedFaction = banned;
            DraftPool.Remove(banned);
            BanCandidates.Clear();
            Log($"Ban vote: {tally}. {FactionName(banned)} is banned" + (tied.Count > 1 ? " (the vote tied twice, so one of the tied factions was banned at random)." : ".") +
                $" Now the reverse draft: {Players[FactionPickOrder[0]].DisplayName} picks first from {string.Join(", ", DraftPool.Select(FactionName))}.");
            Announce("Faction banned", $"{FactionName(banned)} is banned ({tally}). Now the reverse draft: {Players[FactionPickOrder[0]].DisplayName} picks first.");
        }

        public bool CanPickFaction(int seat, FactionId faction)
        {
            if (CurrentPhase != TurnPhase.PreGame_FactionPick) return false;
            if (seat != CurrentFactionPicker) return false;
            if (DraftMode && DraftPool.Count > 0 && !DraftPool.Contains(faction)) return false;   // the draft: only the factions drawn (not the banned one)
            return Players.All(p => p.Faction == null || p.Faction.Id != faction);
        }

        public bool PickFaction(int seat, FactionId faction)
        {
            if (!CanPickFaction(seat, faction)) return false;

            Players[seat].Faction = RulebookDatabase.GetAllFactions().First(f => f.Id == faction);
            Log($"{Players[seat].DisplayName} picked {Players[seat].Faction.Name}.");
            FactionPickCursor++;

            if (FactionPickCursor >= FactionPickOrder.Count)
            {
                int first = TurnOrder.Count > 0 ? TurnOrder[0] : 0;
                Log($"Every faction is picked. {Players[first].DisplayName} takes the first turn. Setup now runs in reverse turn order.");
                FinishSetupAndBeginFirstTurn(first, manualSetup: true); // shuffle and deal
                BeginSetupPlacement();
            }

            OnStateChanged?.Invoke();
            return true;
        }

        /// <summary>Seats sorted best roll first (by each seat's roll history, so rerolls break ties).</summary>
        public List<int> PreGameRanking()
        {
            var seats = Enumerable.Range(0, Players.Count).ToList();
            seats.Sort((a, b) => CompareHistories(PreGameRollHistory[b], PreGameRollHistory[a]));
            return seats;
        }

        /// <summary>Seats that are currently tied with someone and must reroll.</summary>
        public bool IsSeatTied(int seat)
        {
            if (PreGameRollHistory.Count <= seat || PreGameRollHistory[seat].Count == 0) return false;
            for (int other = 0; other < Players.Count; other++)
                if (other != seat && CompareHistories(PreGameRollHistory[seat], PreGameRollHistory[other]) == 0)
                    return true;
            return false;
        }

        // ------------------------------------------------------------------
        // SETUP: each player clicks the tiles for their starting pieces
        // ------------------------------------------------------------------

        void BeginSetupPlacement()
        {
            CurrentPhase = TurnPhase.PreGame_ReverseFactionSetup;
            SetupOrder.Clear();
            SetupKinds.Clear();
            // (The Capybara Caravan's special stream setup was removed in 0.8.17: it sets up on the map's own streams.)
            for (int k = Players.Count - 1; k >= 0; k--)
            {
                int seat = (FirstPlayerIndex + k) % Players.Count;   // last player in turn order first
                if (Players[seat].Faction.Id == FactionId.Necromouser) continue;   // Miasma goes down at the very end
                SetupOrder.Add(seat); SetupKinds.Add(SetupStepKind.Faction);
            }
            // The Tanuki player places 12 Coin Tokens after everyone else (Faction 4 Setup step 2)
            foreach (var tan in Players.Where(pl => pl.Faction.Id == FactionId.TroubleMakingTanukis))
            { SetupOrder.Add(tan.PlayerIndex); SetupKinds.Add(SetupStepKind.TanukiCoins); }
            // Necromouser places its Miasma Tiles last of all, after any Coin Tokens.
            foreach (var necro in Players.Where(pl => pl.Faction.Id == FactionId.Necromouser))
            { SetupOrder.Add(necro.PlayerIndex); SetupKinds.Add(SetupStepKind.Faction); }
            PlaceStartingShinies();   // the Cockatrice's starting Shiny Token goes down before anyone sets up
            SetupCursor = 0;
            SetupPicks.Clear();
            Log($"Setup in reverse turn order: {string.Join(", ", SetupOrder.Select(i => Players[i].DisplayName))}.");
            SkipSetupPlayersWithNoLegalTile();
        }

        /// <summary>How many tiles a faction's setup needs.</summary>
        public static int SetupTilesNeeded(FactionId faction)
        {
            switch (faction)
            {
                case FactionId.HordeOfTheMillions: return 2;     // 2 Burrows
                case FactionId.Necromouser: return 3;            // 3 Miasma Tiles
                case FactionId.CarnivorousQueen: return 2;       // the Queen's tile (Queen, Chrysalis, Larvae), then an adjacent forest tile (1 Egg)
                case FactionId.GlacierKingdom: return 2;         // 2 Glacier Tiles next to each other, 2 Penguins on each, an Igloo on the first
                default: return 1;
            }
        }

        /// <summary>Plain-language instructions for a faction's setup tiles.</summary>
        public static string SetupInstructions(FactionId faction)
        {
            switch (faction)
            {
                case FactionId.CurlyTail: return "Click a forest or ruin tile at least 4 tiles away from every other player's pieces, for Curly Tail, 4 Warband units and a War Party.";
                case FactionId.HordeOfTheMillions: return "Click 2 different forest tiles with no enemy units, at least 3 tiles from every enemy building and more than 2 tiles from every other player's pieces. Each gets a Burrow and 2 Millions units. No one else may set up within 2 tiles of yours.";
                case FactionId.PlatypusPapacy: return "Click a forest or stream tile with no enemy units for the Citadel, 3 Pilgrims and the Platy-Pope.";
                case FactionId.TroubleMakingTanukis: return "Click a forest tile at least 3 tiles from every other player's units for 3 Tanukis, a Shrine and a random Fallen Leaves tile. Your 12 Coin Tokens are placed after everyone else sets up.";
                case FactionId.Necromouser: return "Everyone else has set up. Click 3 tiles anywhere on the board (ignoring other factions' setup limits, next to each other is fine) for your Miasma Tiles.";
                case FactionId.FirestartingSquirrels: return "Click a forest tile at least 4 tiles from every other player's units and buildings for your Bunker and 3 Squirrels. No one else may set up within 3 tiles of your pieces.";
                case FactionId.CapybaraCaravan: return "Click a stream tile with no enemy units for 3 Capybaras, the Capybara Trader and a Wallow.";
                case FactionId.BriaredFlower: return "Click a forest tile with no enemy units within 4 tiles for the Blooming Briar, 2 Thorned Saplings and a Prickly Thicket.";
                case FactionId.CarnivorousQueen: return "Click a forest tile at least 3 tiles from every other player's units for the Queen, a Chrysalis and 1 Larvae. Then click a forest tile next to it with no enemy units for 1 Egg Token.";
                case FactionId.GlacierKingdom: return "Click 2 tiles next to each other, with no enemy units and no faction tile. Each becomes a Glacier Tile with 2 Penguins; the first also gets an Igloo.";
                case FactionId.GoatCabal: return "Click a forest or ruin tile at least 2 tiles away from every enemy piece for 4 Goats and a Summoning Circle.";
                case FactionId.Kaiser: return "Click a ruin tile with no enemy units and no building, more than 3 tiles from every other player's pieces, for the Consul, a Legionary, a Centurion and a tier 1 Fortress. If no ruin qualifies, any free ruin will do. No one else may set up within 3 tiles of your pieces.";
                case FactionId.Cockatrice: return "Click a forest tile at least 3 tiles away from every Shiny Token, and more than 3 tiles from every other player's pieces, for the Cockatrice. No one else may set up within 3 tiles of it.";
                case FactionId.ToadstoolApothecaries: return "Click a forest tile more than 3 tiles from every other player's pieces for a Garden, 3 Frogs and the Toad Herbalist. No one else may set up within 3 tiles of your pieces.";
                case FactionId.ShrewdNegotiators: return "Click a forest tile at least 3 tiles from every other player's pieces for the Mole and Shrew, a Black Market and 2 Thugs. No one else may set up within 2 tiles of your pieces.";
            }
            return "Click a tile.";
        }

        /// <summary>Whether a tile is a legal next pick for this player's setup (Part 5 and Part 15 "Setup").</summary>
        public const int CitadelSetupRing = 3;   // no other player's setup pieces within 3 tiles of the Citadel
        public const int BunkerSetupRing = 3;    // no other player's setup units within 3 tiles of a Bunker
        public const int SquirrelSetupRing = 3;  // the Squirrels set up at least 4 tiles from other factions' buildings
        public const int BurrowSetupRing = 2;
        public const int ShrineSetupRing = 2;    // no other player's setup pieces within 2 tiles of the starting Shrine; it keeps 2 tiles from their units    // no other player's setup pieces within 2 tiles of a Burrow; Burrows likewise from enemy buildings

        bool EnemyBuildingNear(int seat, HexCoord c, int ring, BuildingType? type = null) =>
            Board.Values.Any(t => t.Building != null && t.Building.OwnerPlayerIndex >= 0 && t.Building.OwnerPlayerIndex != seat &&
                                  (type == null || t.Building.Type == type.Value) && HexCoord.Distance(t.Coord, c) <= ring);

        /// <summary>Set while the Consul has no ruin that passes the usual setup rules: then any free ruin will do.</summary>
        bool _kaiserRuinFallback, _kaiserChecking;

        /// <summary>Whether the Consul has a ruin that passes every setup rule (if not, the Consul may pick any free ruin).</summary>
        bool KaiserHasLegalRuin(PlayerState p, IList<HexCoord> picksSoFar)
        {
            bool was = _kaiserRuinFallback;
            _kaiserRuinFallback = false;
            bool any = Board.Values.Any(t => t.EffectiveTerrain == TileTerrainType.Ruin && IsLegalSetupTile(p, t.Coord, picksSoFar, out _));
            _kaiserRuinFallback = was;
            return any;
        }

        public bool IsLegalSetupTile(PlayerState p, HexCoord c, IList<HexCoord> picksSoFar, out string reason)
        {
            reason = null;
            if (p.Faction.Id == FactionId.Kaiser && !_kaiserRuinFallback && !_kaiserChecking)
            {
                _kaiserChecking = true;
                bool none = !KaiserHasLegalRuin(p, picksSoFar);
                _kaiserChecking = false;
                if (none)
                {
                    if (!Board.TryGetValue(c, out var rt)) { reason = "That isn't a tile."; return false; }
                    if (rt.EffectiveTerrain != TileTerrainType.Ruin) { reason = "No ruin passes the setup rules, so the Consul may pick any free ruin."; return false; }
                    if (rt.Building != null) { reason = "That ruin already has a building."; return false; }
                    if (rt.Units.Any(u => u.OwnerPlayerIndex != p.PlayerIndex)) { reason = "That tile has enemy units."; return false; }
                    return true;
                }
            }
            if (!Board.TryGetValue(c, out var tile)) { reason = "That isn't a tile."; return false; }
            if (picksSoFar.Contains(c)) { reason = "You already picked that tile."; return false; }

            // Setup restrictions only care about enemy units (Part 5).
            var enemyUnitTiles = Board.Values.Where(t => t.Units.Any(u => u.OwnerPlayerIndex != p.PlayerIndex)).Select(t => t.Coord).ToList();
            bool enemyUnitsHere = enemyUnitTiles.Contains(c);
            var terrain = tile.EffectiveTerrain;

            // Miasma Tiles go down last and ignore every other faction's setup restrictions, the Citadel's ring included
            // (only the Citadel's own tile is off limits).
            if (p.Faction.Id == FactionId.Necromouser)
            {
                if (tile.Overlay != FactionOverlayTileType.None) { reason = "A unique faction tile is already there."; return false; }
                if (tile.Building != null && tile.Building.Type == BuildingType.TheCitadel) { reason = "That's the Citadel's own tile."; return false; }
                if (picksSoFar.Contains(c)) { reason = "You already picked that tile."; return false; }
                return true;
            }

            // No other player sets up anything within 3 tiles of the Citadel.
            if (p.Faction.Id != FactionId.PlatypusPapacy &&
                Board.Values.Any(t => HexCoord.Distance(t.Coord, c) <= CitadelSetupRing && t.Building != null &&
                                      t.Building.Type == BuildingType.TheCitadel && t.Building.OwnerPlayerIndex != p.PlayerIndex))
            { reason = $"Too close to the Citadel (no one sets up within {CitadelSetupRing} tiles of it)."; return false; }

            // Nobody else sets up on a Glacier Tile.
            if (IsGlacier(tile) && tile.OverlayOwnerPlayerIndex != p.PlayerIndex && p.Faction.Id != FactionId.Necromouser)
            { reason = "That's a Glacier Tile: only the Glacier Kingdom sets up there."; return false; }

            // Nobody else may place within 4 tiles of any Briared Flower piece during setup.
            if (p.Faction.Id != FactionId.BriaredFlower)
            {
                foreach (var briar in Players.Where(o => o.PlayerIndex != p.PlayerIndex && o.Faction != null && o.Faction.Id == FactionId.BriaredFlower))
                {
                    bool near = Board.Values.Any(t => HexCoord.Distance(t.Coord, c) <= 4 &&
                        (t.Units.Any(u => u.OwnerPlayerIndex == briar.PlayerIndex) || (t.Building != null && t.Building.OwnerPlayerIndex == briar.PlayerIndex)));
                    if (near) { reason = "Too close to the Briared Flower (it keeps everyone 4 tiles away during setup)."; return false; }
                }
            }

            // The Firestarting Squirrels and everyone else stay at least 4 tiles apart during setup, both ways
            // (no Squirrel piece within 3 tiles of anyone else's units, and no one sets up within 3 tiles of a Squirrel piece).
            if (p.Faction.Id != FactionId.FirestartingSquirrels)
            {
                foreach (var sq in Players.Where(o => o.PlayerIndex != p.PlayerIndex && o.Faction != null && o.Faction.Id == FactionId.FirestartingSquirrels))
                {
                    bool near = Board.Values.Any(t => HexCoord.Distance(t.Coord, c) <= SquirrelSetupRing &&
                        (t.Units.Any(u => u.OwnerPlayerIndex == sq.PlayerIndex) || (t.Building != null && t.Building.OwnerPlayerIndex == sq.PlayerIndex) ||
                         (t.Overlay == FactionOverlayTileType.Fire && t.OverlayOwnerPlayerIndex == sq.PlayerIndex)));
                    if (near) { reason = "Too close to the Firestarting Squirrels (everyone sets up at least 4 tiles away from them)."; return false; }
                }
            }
            else if (Board.Values.Any(t => HexCoord.Distance(t.Coord, c) <= SquirrelSetupRing && t.Units.Any(u => u.OwnerPlayerIndex != p.PlayerIndex)))
            { reason = "The Squirrels must set up at least 4 tiles away from every other player's units."; return false; }

            // Keep-away rings, both ways: the Chicken Consul, the Cockatrice and the Toadstool Apothecaries keep 3 tiles from
            // other factions' pieces, the Shrewd Negotiators and the Horde 2 (nobody else may set up that close to them either).
            foreach (var kv in new[] { new KeyValuePair<FactionId, int>(FactionId.ToadstoolApothecaries, 3), new KeyValuePair<FactionId, int>(FactionId.Kaiser, 3),
                                       new KeyValuePair<FactionId, int>(FactionId.Cockatrice, 3), new KeyValuePair<FactionId, int>(FactionId.ShrewdNegotiators, 2),
                                       new KeyValuePair<FactionId, int>(FactionId.HordeOfTheMillions, 2) })
            {
                if (_kaiserRuinFallback && p.Faction.Id == FactionId.Kaiser) continue;   // no legal ruin: the Consul picks any free ruin
                string who = kv.Key == FactionId.ToadstoolApothecaries ? "Toadstool Apothecaries" : kv.Key == FactionId.Kaiser ? "Chicken Consul" :
                             kv.Key == FactionId.Cockatrice ? "Cockatrice" : kv.Key == FactionId.HordeOfTheMillions ? "Horde of Millions" : "Shrewd Negotiators";
                Func<HexTileState, int, bool> owns = (t, seat) => t.Units.Any(u => u.OwnerPlayerIndex == seat) || (t.Building != null && t.Building.OwnerPlayerIndex == seat);
                if (p.Faction.Id == kv.Key)
                {
                    if (Board.Values.Any(t => HexCoord.Distance(t.Coord, c) <= kv.Value && Players.Any(o => o.PlayerIndex != p.PlayerIndex && owns(t, o.PlayerIndex))))
                    { reason = $"The {who} set up more than {kv.Value} tiles away from every other player's pieces."; return false; }
                }
                else foreach (var o in Players.Where(o => o.PlayerIndex != p.PlayerIndex && o.Faction != null && o.Faction.Id == kv.Key))
                    if (Board.Values.Any(t => HexCoord.Distance(t.Coord, c) <= kv.Value && owns(t, o.PlayerIndex)))
                    { reason = $"Too close to the {who} (no one sets up within {kv.Value} tiles of them)."; return false; }
            }

            // Nobody else may place within 2 tiles of a Goat unit during setup.
            if (p.Faction.Id != FactionId.GoatCabal && NearGoatUnit(p.PlayerIndex, c))
            { reason = "Too close to the Goat Cabal (no pieces within 2 tiles of a Goat during setup)."; return false; }

            // Nobody else may set up within 2 tiles of the Penguins (or their Glacier Tile), and the Penguins keep 2 tiles from everyone.
            if (p.Faction.Id != FactionId.GlacierKingdom && NearPenguins(p.PlayerIndex, c))
            { reason = "Too close to the Glacier Kingdom (no pieces within 2 tiles of a Penguin during setup)."; return false; }
            if (p.Faction.Id == FactionId.GlacierKingdom && Board.Values.Any(t => HexCoord.Distance(t.Coord, c) <= 2 &&
                    (t.Units.Any(u => u.OwnerPlayerIndex != p.PlayerIndex) || (t.Building != null && t.Building.OwnerPlayerIndex != p.PlayerIndex) ||
                     t.Tokens.Any(k => k.OwnerPlayerIndex != p.PlayerIndex) ||
                     (t.OverlayOwnerPlayerIndex >= 0 && t.OverlayOwnerPlayerIndex != p.PlayerIndex && t.Overlay != FactionOverlayTileType.CapybaraStream))))
            { reason = "Glacier Kingdom must set up at least 3 tiles away from every other player's pieces."; return false; }

            // Carnivorous Queen keeps 2 tiles from everyone's units during setup, and everyone keeps 2 tiles from hers.
            if (p.Faction.Id == FactionId.CarnivorousQueen && Board.Values.Any(t => HexCoord.Distance(t.Coord, c) <= 2 && t.Units.Any(u => u.OwnerPlayerIndex != p.PlayerIndex)))
            { reason = "Carnivorous Queen sets up at least 3 tiles away from every other player's units."; return false; }
            if (p.Faction.Id != FactionId.CarnivorousQueen && Board.Values.Any(t => HexCoord.Distance(t.Coord, c) <= 2 &&
                    t.Units.Any(u => u.OwnerPlayerIndex != p.PlayerIndex && Players[u.OwnerPlayerIndex].Faction?.Id == FactionId.CarnivorousQueen)))
            { reason = "Too close to the Carnivorous Queen (no one sets up within 2 tiles of her units)."; return false; }

            // Nobody else may set up within 4 tiles of Curly Tail.
            if (p.Faction.Id != FactionId.CurlyTail && NearCurlyTail(p.PlayerIndex, c))
            { reason = "Too close to Curly Tail (no one sets up within 4 tiles of him)."; return false; }

            // Nobody else may set up units within 3 tiles of a Bunker.
            if (p.Faction.Id != FactionId.FirestartingSquirrels && EnemyBuildingNear(p.PlayerIndex, c, BunkerSetupRing, BuildingType.Bunker))
            { reason = $"Too close to a Bunker (no one sets up within {BunkerSetupRing} tiles of a Bunker)."; return false; }

            // Nobody else may set up within 2 tiles of the Tanukis' starting Shrine.
            if (p.Faction.Id != FactionId.TroubleMakingTanukis && EnemyBuildingNear(p.PlayerIndex, c, ShrineSetupRing, BuildingType.Shrine))
            { reason = $"Too close to the Tanukis' Shrine (no one sets up within {ShrineSetupRing} tiles of it)."; return false; }

            // Nobody else may set up within 2 tiles of a Burrow.
            if (p.Faction.Id != FactionId.HordeOfTheMillions && EnemyBuildingNear(p.PlayerIndex, c, BurrowSetupRing, BuildingType.Burrow))
            { reason = $"Too close to a Burrow (no one sets up within {BurrowSetupRing} tiles of a Burrow)."; return false; }

            // The Squirrels can't set up within 3 tiles of another faction's building.
            if (p.Faction.Id == FactionId.FirestartingSquirrels && EnemyBuildingNear(p.PlayerIndex, c, SquirrelSetupRing))
            { reason = $"The Squirrels can't set up within {SquirrelSetupRing} tiles of another faction's building."; return false; }

            // The Horde can't place a Burrow within 2 tiles of an enemy building.
            if (p.Faction.Id == FactionId.HordeOfTheMillions && EnemyBuildingNear(p.PlayerIndex, c, BurrowSetupRing))
            { reason = $"A Burrow can't go within {BurrowSetupRing} tiles of another faction's building."; return false; }

            switch (p.Faction.Id)
            {
                case FactionId.GoatCabal:
                {
                    if (terrain != TileTerrainType.Forest && terrain != TileTerrainType.Ruin) { reason = "Goat Cabal sets up on a forest or ruin tile."; return false; }
                    bool enemyNear = Board.Values.Any(t => HexCoord.Distance(t.Coord, c) < 2 &&
                        (t.Units.Any(u => u.OwnerPlayerIndex != p.PlayerIndex) || (t.Building != null && t.Building.OwnerPlayerIndex != p.PlayerIndex) ||
                         t.Tokens.Any(k => k.OwnerPlayerIndex != p.PlayerIndex) || (t.Overlay != FactionOverlayTileType.None && t.OverlayOwnerPlayerIndex >= 0 &&
                         t.OverlayOwnerPlayerIndex != p.PlayerIndex && t.Overlay != FactionOverlayTileType.CapybaraStream)));
                    if (enemyNear) { reason = "Must be at least 2 tiles away from every enemy piece."; return false; }
                    return true;
                }
                case FactionId.CurlyTail:
                    if (terrain != TileTerrainType.Forest && terrain != TileTerrainType.Ruin) { reason = "Curly Tail sets up on a forest or ruin tile."; return false; }
                    if (Board.Values.Any(t => HexCoord.Distance(t.Coord, c) < 4 &&
                            (t.Units.Any(u => u.OwnerPlayerIndex != p.PlayerIndex) ||
                             (t.Building != null && t.Building.OwnerPlayerIndex != p.PlayerIndex) ||
                             t.Tokens.Any(k => k.OwnerPlayerIndex != p.PlayerIndex) ||
                             (t.OverlayOwnerPlayerIndex >= 0 && t.OverlayOwnerPlayerIndex != p.PlayerIndex && t.Overlay != FactionOverlayTileType.CapybaraStream))))
                    { reason = "Curly Tail must set up at least 4 tiles away from every other player's pieces."; return false; }
                    return true;

                case FactionId.HordeOfTheMillions:
                case FactionId.TroubleMakingTanukis:
                    if (terrain != TileTerrainType.Forest) { reason = "Must be a forest tile."; return false; }
                    if (tile.Overlay != FactionOverlayTileType.None) { reason = "A faction tile is already there (the Shrine starts with a Fallen Leaves tile)."; return false; }
                    if (enemyUnitTiles.Any(e => HexCoord.Distance(e, c) <= ShrineSetupRing))
                    { reason = $"The starting Shrine can't go within {ShrineSetupRing} tiles of another player's units."; return false; }
                    return true;

                case FactionId.PlatypusPapacy:
                    if (terrain != TileTerrainType.Forest && terrain != TileTerrainType.Stream) { reason = "Must be a forest or stream tile."; return false; }
                    if (enemyUnitsHere) { reason = "That tile has enemy units."; return false; }
                    return true;

                case FactionId.Necromouser:
                    if (tile.Overlay != FactionOverlayTileType.None) { reason = "A unique faction tile is already there."; return false; }
                    if (picksSoFar.Contains(c)) { reason = "You already picked that tile."; return false; }
                    return true;

                case FactionId.FirestartingSquirrels:
                    if (terrain != TileTerrainType.Forest) { reason = "Must be a forest tile."; return false; }
                    if (enemyUnitsHere) { reason = "That tile has enemy units."; return false; }
                    return true;

                case FactionId.CapybaraCaravan:
                    if (terrain != TileTerrainType.Stream) { reason = "Must be a stream tile."; return false; }
                    if (enemyUnitsHere) { reason = "That tile has enemy units."; return false; }
                    return true;

                case FactionId.CarnivorousQueen:
                    if (terrain != TileTerrainType.Forest) { reason = "Must be a forest tile."; return false; }
                    if (enemyUnitsHere) { reason = "That tile has enemy units."; return false; }
                    if (picksSoFar.Count > 0)
                    {
                        if (HexCoord.Distance(picksSoFar[0], c) != 1) { reason = "The Egg Token goes on a forest tile next to the Queen's tile."; return false; }
                        if (tile.Tokens.Count >= 2) { reason = "That tile already has 2 tokens."; return false; }
                    }
                    return true;

                case FactionId.GlacierKingdom:
                    if (tile.Overlay != FactionOverlayTileType.None) { reason = "A faction tile is already there."; return false; }
                    if (enemyUnitsHere) { reason = "That tile has enemy units."; return false; }
                    if (picksSoFar.Count > 0 && HexCoord.Distance(picksSoFar[0], c) != 1) { reason = "Your second Glacier Tile must be next to the first."; return false; }
                    return true;

                case FactionId.BriaredFlower:
                    if (terrain != TileTerrainType.Forest) { reason = "Must be a forest tile."; return false; }
                    if (enemyUnitTiles.Any(e => HexCoord.Distance(e, c) <= 4)) { reason = "No enemy units may be within 4 tiles."; return false; }
                    return true;

                case FactionId.ShrewdNegotiators:
                    if (terrain != TileTerrainType.Forest) { reason = "The Negotiators set up on a forest tile."; return false; }
                    if (enemyUnitsHere) { reason = "That tile has enemy units."; return false; }
                    if (tile.Building != null) { reason = "That tile already has a building."; return false; }
                    return true;

                case FactionId.ToadstoolApothecaries:
                    if (terrain != TileTerrainType.Forest) { reason = "The Apothecaries set up on a forest tile."; return false; }
                    if (enemyUnitsHere) { reason = "That tile has enemy units."; return false; }
                    if (tile.Building != null) { reason = "That tile already has a building."; return false; }
                    return true;

                case FactionId.Cockatrice:
                    if (terrain != TileTerrainType.Forest) { reason = "The Cockatrice sets up on a forest tile."; return false; }
                    if (enemyUnitsHere) { reason = "That tile has enemy units."; return false; }
                    if (NearestShinyDistance(c) < 3) { reason = "The Cockatrice starts at least 3 tiles away from every Shiny Token."; return false; }
                    return true;

                case FactionId.Kaiser:
                    if (terrain != TileTerrainType.Ruin) { reason = "The Consul sets up on a ruin tile."; return false; }
                    if (enemyUnitsHere) { reason = "That tile has enemy units."; return false; }
                    if (tile.Building != null) { reason = "That ruin already has a building."; return false; }
                    return true;
            }
            return true;
        }

        /// <summary>Curly Tail setup rule: other factions can't set up within 4 tiles of Curly Tail.</summary>
        bool NearCurlyTail(int seat, HexCoord c) =>
            Board.Values.Any(t => HexCoord.Distance(t.Coord, c) <= 4 &&
                                  t.Units.Any(u => u.OwnerPlayerIndex != seat && u.Definition.Id == "curly_tail"));

        /// <summary>Glacier Kingdom setup rule: other factions can't place pieces within 2 tiles of a Penguin or a Glacier Tile.</summary>
        bool NearPenguins(int seat, HexCoord c) =>
            Board.Values.Any(t => HexCoord.Distance(t.Coord, c) <= 2 &&
                                  (t.Units.Any(u => u.OwnerPlayerIndex != seat && u.Definition.Id == "penguin") ||
                                   (IsGlacier(t) && t.OverlayOwnerPlayerIndex != seat)));

        /// <summary>Goat Cabal setup rule: other factions can't place pieces within 2 tiles of a Goat unit.</summary>
        bool NearGoatUnit(int seat, HexCoord c) =>
            Board.Values.Any(t => HexCoord.Distance(t.Coord, c) <= 2 &&
                                  t.Units.Any(u => u.OwnerPlayerIndex != seat && u.Definition.Id == "goat"));

        /// <summary>Every tile the current setup player could click next (for highlighting).</summary>
        public List<HexCoord> LegalSetupTiles()
        {
            int seat = CurrentSetupPlayer;
            if (seat < 0) return new List<HexCoord>();
            var p = Players[seat];
            return Board.Keys.Where(c => IsLegalSetupStepTile(p, c, out _)).ToList();
        }

        /// <summary>Legality for whichever setup step is current (streams, coins, or the faction's own setup).</summary>
        bool IsLegalSetupStepTile(PlayerState p, HexCoord c, out string reason)
        {
            reason = null;
            if (!Board.TryGetValue(c, out var tile)) { reason = "That isn't a tile."; return false; }
            switch (CurrentSetupKind)
            {
                case SetupStepKind.CapybaraStreams:
                    if (tile.BaseTerrain != TileTerrainType.Forest || tile.Overlay != FactionOverlayTileType.None) { reason = "Streams can only go on forest tiles."; return false; }
                    if (IsOuterRing(c)) { reason = "Stream Tiles can't go on the outer ring of the map."; return false; }
                    if (!c.GetNeighbors().Any(n => Board.TryGetValue(n, out var nt) && nt.EffectiveTerrain == TileTerrainType.Stream))
                    { reason = "Each new stream must touch a stream tile."; return false; }
                    return true;
                case SetupStepKind.TanukiCoins:
                    if (tile.EffectiveTerrain != TileTerrainType.Forest) { reason = "Coins go on forest tiles."; return false; }
                    // Coins may go on any forest tile at least 2 tiles from your Shrine and from every other Coin.
                    if (Board.Values.Any(t => t.Building != null && t.Building.Type == BuildingType.Shrine && t.Building.OwnerPlayerIndex == p.PlayerIndex &&
                                              HexCoord.Distance(t.Coord, c) < 2))
                    { reason = "Coins must be at least 2 tiles away from your Shrine."; return false; }
                    if (tile.Building != null && tile.Building.Type == BuildingType.Shrine) { reason = "Not on a Shrine."; return false; }
                    // never on a tile with another player's pieces: units, buildings or their unique faction tile
                    if (tile.Units.Any(u => u.OwnerPlayerIndex != p.PlayerIndex) || (tile.Building != null && tile.Building.OwnerPlayerIndex != p.PlayerIndex) ||
                        (tile.Overlay != FactionOverlayTileType.None && tile.OverlayOwnerPlayerIndex >= 0 && tile.OverlayOwnerPlayerIndex != p.PlayerIndex))
                    { reason = "Coins can't go on a tile with another player's pieces."; return false; }
                    if (tile.Tokens.Any(t => t.Type == TokenType.Coin) || tile.Tokens.Count >= 2) { reason = "No room for a coin there."; return false; }
                    if (Board.Values.Any(t => t.Tokens.Any(k => k.Type == TokenType.Coin) && HexCoord.Distance(t.Coord, c) < 2))
                    { reason = "Coins must be at least 2 tiles apart."; return false; }
                    return true;
            }
            if (SetupFallbackSeat == p.PlayerIndex && SetupFallbackTiles.Count > 0)
            {
                if (SetupFallbackTiles.Contains(c)) return true;
                reason = "Pick one of the tiles tied for farthest from everyone else's pieces."; return false;
            }
            if (!IsLegalSetupTile(p, c, SetupPicks, out reason)) return false;
            // A first pick that leaves no legal tile for the rest of the pieces is a dead end: don't offer it (matches PlaceSetupTile's guard).
            if (CurrentSetupKind == SetupStepKind.Faction && !SetupPicks.Contains(c) && SetupPicks.Count + 1 < SetupTilesNeeded(p.Faction.Id))
            {
                var after = new List<HexCoord>(SetupPicks) { c };
                if (!Board.Keys.Any(k => !after.Contains(k) && IsLegalSetupTile(p, k, after, out _)))
                { reason = "That spot leaves no room for the rest of your starting pieces."; return false; }
            }
            return true;
        }

        public bool CanPlaceSetupTile(int seat, HexCoord c, out string reason)
        {
            reason = null;
            if (seat != CurrentSetupPlayer) { reason = "It isn't your turn to set up."; return false; }
            if (CurrentSetupKind == SetupStepKind.Faction && SetupPicks.Contains(c)) return true; // clicking a picked tile again un-picks it
            return IsLegalSetupStepTile(Players[seat], c, out reason);
        }

        /// <summary>Pick (or un-pick) a setup tile. When enough tiles are picked, the pieces go down and setup moves on.</summary>
        public bool PlaceSetupTile(int seat, HexCoord c)
        {
            if (!CanPlaceSetupTile(seat, c, out _)) return false;
            var p = Players[seat];

            if (CurrentSetupKind != SetupStepKind.Faction)
            {
                // Streams and coins go down one click at a time
                if (CurrentSetupKind == SetupStepKind.CapybaraStreams)
                {
                    Board[c].Overlay = FactionOverlayTileType.CapybaraStream;
                    Board[c].OverlayOwnerPlayerIndex = seat;
                }
                else PlaceToken(c, TokenType.Coin, p);
                SetupPicks.Add(c);
                if (SetupPicks.Count >= CurrentSetupTilesNeeded)
                {
                    Log(CurrentSetupKind == SetupStepKind.CapybaraStreams
                        ? $"{p.DisplayName} placed {CapybaraStreamTiles} Stream Tiles." : $"{p.DisplayName} placed 12 Coin Tokens.");
                    SetupPicks.Clear();
                    SetupCursor++;
                }
                SkipSetupPlayersWithNoLegalTile();
                OnStateChanged?.Invoke();
                return true;
            }

            if (SetupFallbackSeat == seat && SetupFallbackTiles.Contains(c))
            {
                SetupFallbackTiles.Clear(); SetupFallbackSeat = -1;
                Log($"{p.DisplayName} had no legal setup tile and chose {c}, one of the tiles farthest from everyone else.");
                ApplyFactionSetup(p, AutoSetupPicks(p, c));
                SetupPicks.Clear();
                SetupCursor++;
                SkipSetupPlayersWithNoLegalTile();
                OnStateChanged?.Invoke();
                return true;
            }

            if (SetupPicks.Contains(c))
            {
                int removedAt = SetupPicks.IndexOf(c);
                SetupPicks.Remove(c);
                // Squirrels and the Queen: the second tile has to touch the first, so taking the first back starts over.
                if (p.Faction.Id == FactionId.CarnivorousQueen && removedAt == 0)
                    SetupPicks.Clear();
                OnStateChanged?.Invoke();
                return true;
            }

            SetupPicks.Add(c);
            if (SetupPicks.Count < SetupTilesNeeded(p.Faction.Id) &&
                !Board.Keys.Any(k => !SetupPicks.Contains(k) && IsLegalSetupTile(p, k, SetupPicks, out _)))
            {
                // This tile would leave no legal tile for the rest of the pieces: don't let the player get stuck.
                SetupPicks.Remove(c);
                Nope("That spot leaves no room for the rest of your starting pieces. Pick somewhere with more free space around it.");
                OnStateChanged?.Invoke();
                return false;
            }
            if (SetupPicks.Count >= SetupTilesNeeded(p.Faction.Id))
            {
                ApplyFactionSetup(p, SetupPicks.ToList());
                SetupPicks.Clear();
                SetupCursor++;
                SkipSetupPlayersWithNoLegalTile();
            }
            OnStateChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Moves past finished players; if a player somehow has no legal tile at all, sets them up automatically.
        /// When everyone is done, the Tanuki coins go down and the first turn begins.
        /// </summary>
        void SkipSetupPlayersWithNoLegalTile()
        {
            while (SetupCursor < SetupOrder.Count)
            {
                var p = Players[SetupOrder[SetupCursor]];
                if (SetupFallbackSeat != p.PlayerIndex) { SetupFallbackTiles.Clear(); SetupFallbackSeat = -1; }
                if (LegalSetupTiles().Count > 0) return;
                if (CurrentSetupKind == SetupStepKind.Faction)
                {
                    var homes = FarthestSetupHomes(p);
                    if (homes.Count > 1)
                    {
                        // a tie for farthest: the player picks which of those tiles to set up on
                        SetupFallbackTiles = homes; SetupFallbackSeat = p.PlayerIndex;
                        Log($"{p.DisplayName} has no legal setup tile; {homes.Count} free tiles tie for farthest from everyone else, so they choose.");
                        return;
                    }
                    Log($"{p.DisplayName} had no legal setup tile, so their pieces went on the free tile farthest from everyone else's.");
                    ApplyFactionSetup(p, AutoSetupPicks(p, homes.Count == 1 ? homes[0] : FarthestSetupHome(p)));
                }
                else Log($"{p.DisplayName} has no legal tile left for {(CurrentSetupKind == SetupStepKind.TanukiCoins ? "Coin Tokens" : "streams")} ({SetupPicks.Count} placed).");
                SetupPicks.Clear();
                SetupCursor++;
            }

            BeginFirstTurn();
        }

        /// <summary>When a player has no legal setup tile, their pieces go on the free tile that suits their faction (forest,
        /// stream, ruin...) farthest from every other faction's pieces; the outer ring only if nothing inland is free.</summary>
        HexCoord FarthestSetupHome(PlayerState p)
        {
            Func<HexTileState, bool> suits = t =>
            {
                var terr = t.BaseTerrain;
                switch (p.Faction.Id)
                {
                    case FactionId.CapybaraCaravan: return terr == TileTerrainType.Stream;
                    case FactionId.PlatypusPapacy: return terr == TileTerrainType.Forest || terr == TileTerrainType.Stream;
                    case FactionId.GlacierKingdom: return terr != TileTerrainType.Ruin;
                    case FactionId.Kaiser: return terr == TileTerrainType.Ruin;
                    case FactionId.CurlyTail: case FactionId.GoatCabal: return terr == TileTerrainType.Forest || terr == TileTerrainType.Ruin;
                    default: return terr == TileTerrainType.Forest;
                }
            };
            Func<HexTileState, bool> free = t => t.Units.Count == 0 && t.Building == null && t.Overlay == FactionOverlayTileType.None && t.Tokens.Count == 0;
            var pool = Board.Values.Where(t => free(t) && suits(t) && !IsOuterRing(t.Coord)).ToList();
            if (pool.Count == 0) pool = Board.Values.Where(t => free(t) && suits(t)).ToList();
            if (pool.Count == 0) pool = Board.Values.Where(t => free(t) && t.BaseTerrain == TileTerrainType.Forest).ToList();
            var best = pool.OrderByDescending(t => DistanceToOtherPieces(t.Coord, p.PlayerIndex)).ThenBy(t => t.Coord.q).ThenBy(t => t.Coord.r).FirstOrDefault();
            return best != null ? best.Coord : AutoSetupAnchors[p.PlayerIndex % AutoSetupAnchors.Length];
        }

        /// <summary>Every free tile tied for farthest from the other factions' pieces (the same pool as FarthestSetupHome).</summary>
        List<HexCoord> FarthestSetupHomes(PlayerState p)
        {
            var first = FarthestSetupHome(p);
            if (!Board.ContainsKey(first)) return new List<HexCoord>();
            int d = DistanceToOtherPieces(first, p.PlayerIndex);
            var t0 = Board[first];
            bool outer = IsOuterRing(first);
            return Board.Values.Where(t => t.Units.Count == 0 && t.Building == null && t.Overlay == FactionOverlayTileType.None && t.Tokens.Count == 0 &&
                                           t.BaseTerrain == t0.BaseTerrain && IsOuterRing(t.Coord) == outer && DistanceToOtherPieces(t.Coord, p.PlayerIndex) == d)
                               .Select(t => t.Coord).OrderBy(c => c.q).ThenBy(c => c.r).ToList();
        }

        public static string Ordinal(int n) => n == 1 ? "1st" : n == 2 ? "2nd" : n == 3 ? "3rd" : n + "th";

        void ResetPreGameRolls()
        {
            SetupOrder.Clear();
            SetupCursor = 0;
            SetupPicks.Clear();
            PreGameRollHistory.Clear();
            PreGameLastDie1.Clear();
            PreGameLastDie2.Clear();
            PreGameSeatsToRoll.Clear();
            FactionPickOrder.Clear();
            FactionPickCursor = 0;
        }

        void StartRollOff()
        {
            PreGameRollHistory.Clear();
            PreGameLastDie1.Clear();
            PreGameLastDie2.Clear();
            PreGameSeatsToRoll.Clear();
            for (int i = 0; i < Players.Count; i++)
            {
                PreGameRollHistory.Add(new List<int>());
                PreGameLastDie1.Add(0);
                PreGameLastDie2.Add(0);
                PreGameSeatsToRoll.Add(i);
            }
        }

        void ResolveRollOff()
        {
            // Anyone whose rolls exactly match someone else's rolls again.
            var tied = Enumerable.Range(0, Players.Count).Where(IsSeatTied).ToList();
            if (tied.Count > 0)
            {
                PreGameSeatsToRoll.AddRange(tied);
                Log($"Tie! {string.Join(", ", tied.Select(t => Players[t].DisplayName))} roll again.");
                return;
            }

            var ranking = PreGameRanking();
            if (CurrentPhase == TurnPhase.PreGame_DraftRoll)
            {
                FactionPickOrder = ranking;
                FactionPickCursor = 0;
                CurrentPhase = TurnPhase.PreGame_FactionPick;
                Log($"Faction pick order: {string.Join(", ", ranking.Select(r => Players[r].DisplayName))}.");
            }
            else
            {
                int first = ranking[0];
                Log($"{Players[first].DisplayName} rolled highest and goes first.");
                FinishSetupAndBeginFirstTurn(first, manualSetup: true); // shuffle and deal
                BeginSetupPlacement();
            }
        }

        static int CompareHistories(List<int> a, List<int> b)
        {
            int n = System.Math.Min(a.Count, b.Count);
            for (int i = 0; i < n; i++)
                if (a[i] != b[i]) return a[i].CompareTo(b[i]);
            return 0; // equal so far: still tied
        }
    }
}
