using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    /// <summary>
    /// Faction 14: the Toadstool Apothecaries. Poison dart frogs in mushroom hats. Frogs are living traps (Fragile: an enemy
    /// moving onto them removes them and leaves poison), Gardens grow Seeds into Mushrooms, mushrooms become hats (spreading
    /// Rotten cards) or potions, and the Toad Alchemist sends Frogs leaping onto enemies. Poison builds up, then pays out:
    /// 3 counters deal 1 HP in their owner's Draw phase, and a unit removed by poison is worth 2 Authority.
    /// </summary>
    public partial class CrittersGameEngine
    {
        public const int SeedTokenSupply = 8, MushroomHatSupply = 6, RottenSupply = 8, PotionsPerType = 4, PoisonThreshold = 3;
        public static readonly string[] PotionKinds = { "tonic", "antidote", "vigor", "venom" };
        public static string PotionName(string k) => k == "tonic" ? "Tonic" : k == "antidote" ? "Antidote" : k == "vigor" ? "Vigor Draught" : "Venom Flask";
        public static int PotionCost(string k) => k == "vigor" || k == "venom" ? 2 : 1;
        public static string PotionText(string k)
        {
            switch (k)
            {
                case "tonic": return "Heal 1 HP on one of your units.";
                case "antidote": return "Remove all poison counters from another player's unit. You gain 1 Authority.";
                case "vigor": return "One of your units gets +1 Attack and +1 Defense until the end of the turn.";
                default: return "Put 2 poison counters on an enemy unit within 2 tiles of one of your Frogs.";
            }
        }

        public static RelicCardDef RottenRelicCard => new RelicCardDef
        {
            Id = "rotten_relic", Name = "Rotten Relic", CopiesInDeck = 0, Cost = new ResourceCost(), DisassembleGain = new ResourceCost(),
            EffectText = "Rotten (Toadstool Apothecaries): when drawn, 1 random unit of yours gains 1 poison counter and the Apothecaries gain 1 Authority. It can't be crafted or disassembled; it stays in your hand and counts toward your 6-card limit."
        };
        static bool IsRotten(RelicCardDef c) => c != null && c.Id == "rotten_relic";

        PlayerState ApothecaryPlayer => Players.FirstOrDefault(p => p.Faction != null && p.Faction.Id == FactionId.ToadstoolApothecaries);
        bool IsApothecary(PlayerState p) => p != null && p.Faction != null && p.Faction.Id == FactionId.ToadstoolApothecaries;
        static bool PoisonImmune(UnitInstance u) => u.Definition.Id == "frog" || u.Definition.Id == "toad_alchemist";
        static bool IsFrog(UnitInstance u) => u.Definition.Id == "frog";

        public int RottenRelicsOut => RelicDeck.Count(IsRotten) + Players.Sum(p => p.RelicHand.Count(IsRotten));
        public int RottenResourcesOut => ResourceDeck.Count(r => r == ResourceType.Rotten) + Players.Sum(p => p.ResourcePile.Count(r => r == ResourceType.Rotten));
        public int SeedTokensOut => Board.Values.Sum(t => t.Tokens.Count(k => k.Type == TokenType.Seed || k.Type == TokenType.Mushroom)) +
                                    Players.Where(IsApothecary).Sum(p => p.ForagingBag);
        public int HatsOut => AllUnits.Count(u => u.MushroomHat);

        List<HexTileState> GardensOf(int seat) =>
            Board.Values.Where(t => t.Building != null && t.Building.Type == BuildingType.Garden && t.Building.OwnerPlayerIndex == seat).ToList();

        // ---------------- poison ----------------
        void AddPoison(UnitInstance u, int n, string why)
        {
            if (u == null || PoisonImmune(u) || n <= 0) return;
            u.Poison += n;
            Log($"{Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name} gains {n} poison counter{(n == 1 ? "" : "s")} ({u.Poison} now): {why}.");
        }

        /// <summary>1 poison counter on a random unit of this player (on one tile, or anywhere).</summary>
        UnitInstance PoisonRandomUnit(int seat, string why, HexTileState only = null)
        {
            var pool = (only != null ? only.Units : AllUnits).Where(x => x.OwnerPlayerIndex == seat && !PoisonImmune(x)).ToList();
            if (pool.Count == 0) return null;
            var pick = pool[_rng.Next(pool.Count)];
            AddPoison(pick, 1, why);
            return pick;
        }

        /// <summary>At the start of a player's Draw phase: each of their units with 3+ counters takes 1 HP and loses 3.</summary>
        void ResolvePoison(PlayerState p)
        {
            var ap = ApothecaryPlayer;
            if (ap == null) return;
            BeginRemovalEvent();
            foreach (var t in Board.Values.ToList())
                foreach (var u in t.Units.Where(x => x.OwnerPlayerIndex == p.PlayerIndex && x.Poison >= PoisonThreshold).ToList())
                {
                    u.Poison -= PoisonThreshold;
                    u.CurrentHP -= 1;
                    Log($"Poison: {p.DisplayName}'s {u.Definition.Name} takes 1 HP ({Mathf.Max(0, u.CurrentHP)}/{u.MaxHP}).");
                    if (u.CurrentHP <= 0)
                    {
                        RemoveUnitFromBoard(t, u, -1);
                        AwardAuthority(ap.PlayerIndex, 2, $"Poison removed {p.DisplayName}'s {u.Definition.Name}");
                        Reaction(ap, "Poison", $"Poison removed {p.DisplayName}'s {u.Definition.Name} at {t.Coord}.");
                    }
                }
        }

        // ---------------- Fragile ----------------
        /// <summary>An enemy (or a Croak landing) on a tile with Frogs: every Frog there is removed; each leaves 1 poison counter
        /// on a random unit of the enemy faction(s) there. Hat-wearing Frogs spread Rotten cards (1 pair each per 2 hats).</summary>
        void Fragile(HexTileState t, int intruderSeat, PlayerState ap)
        {
            var frogs = t.Units.Where(u => u.OwnerPlayerIndex == ap.PlayerIndex && IsFrog(u)).ToList();
            if (frogs.Count == 0) return;
            int hats = frogs.Count(f => f.MushroomHat);
            foreach (var f in frogs) { t.Units.Remove(f); f.MushroomHat = false; }
            Log($"Fragile! {frogs.Count} Frog(s) at {t.Coord} burst into poison.");
            for (int i = 0; i < frogs.Count; i++)
            {
                if (intruderSeat >= 0) PoisonRandomUnit(intruderSeat, "Fragile", t);
                else
                {
                    var enemies = t.Units.Where(u => u.OwnerPlayerIndex != ap.PlayerIndex && !PoisonImmune(u)).ToList();
                    if (enemies.Count > 0) AddPoison(enemies[_rng.Next(enemies.Count)], 1, "Fragile (Croak)");
                }
            }
            for (int pair = 0; pair < hats / 2; pair++) ShuffleRottenPair(ap, "Mushroom Hats");
            Reaction(ap, "Fragile", $"{frogs.Count} Frog(s) at {t.Coord} were removed and left poison behind.");
        }

        /// <summary>Called whenever units arrive on a tile (moves and pushes): enemies landing on Frogs set off Fragile.</summary>
        void CheckFragileArrival(HexTileState t, IEnumerable<UnitInstance> arrivals)
        {
            var ap = ApothecaryPlayer;
            if (ap == null) return;
            var intruders = arrivals.Where(u => u.OwnerPlayerIndex != ap.PlayerIndex && t.Units.Contains(u)).Select(u => u.OwnerPlayerIndex).Distinct().ToList();
            if (intruders.Count == 0 || !t.Units.Any(u => u.OwnerPlayerIndex == ap.PlayerIndex && IsFrog(u))) return;
            Fragile(t, intruders[0], ap);
        }

        /// <summary>Who stood on each Frog tile after the last command: an enemy found there now that wasn't before was
        /// pushed or placed in, and sets off Fragile (moves are handled as they happen).</summary>
        readonly Dictionary<HexCoord, HashSet<string>> _frogWatch = new Dictionary<HexCoord, HashSet<string>>();

        void SweepFragile(PlayerState ap)
        {
            foreach (var t in Board.Values.ToList())
            {
                if (!t.Units.Any(u => u.OwnerPlayerIndex == ap.PlayerIndex && IsFrog(u))) continue;
                HashSet<string> before;
                if (!_frogWatch.TryGetValue(t.Coord, out before)) continue;
                var newcomer = t.Units.FirstOrDefault(u => u.OwnerPlayerIndex != ap.PlayerIndex && !before.Contains(u.InstanceId));
                if (newcomer != null) Fragile(t, newcomer.OwnerPlayerIndex, ap);
            }
            _frogWatch.Clear();
            foreach (var t in Board.Values)
                if (t.Units.Any(u => u.OwnerPlayerIndex == ap.PlayerIndex && IsFrog(u)))
                    _frogWatch[t.Coord] = new HashSet<string>(t.Units.Select(u => u.InstanceId));
        }

        // ---------------- Rotten cards ----------------
        void ShuffleRottenPair(PlayerState ap, string why)
        {
            bool any = false;
            if (RottenRelicsOut < RottenSupply) { RelicDeck.Insert(_rng.Next(RelicDeck.Count + 1), RottenRelicCard); any = true; }
            if (RottenResourcesOut < RottenSupply) { ResourceDeck.Insert(_rng.Next(ResourceDeck.Count + 1), ResourceType.Rotten); any = true; }
            if (any) Log($"{why}: a Rotten Relic and a Rotten Resource were shuffled into their decks.");
        }

        /// <summary>After every command: any Rotten card that reached a player's hand or pile since last time goes off.
        /// The Apothecaries discard their own and draw again; a Rotten card in the Excavation Area goes back into the deck.</summary>
        public void SweepRotten()
        {
            var ap = ApothecaryPlayer;
            if (ap == null) return;
            if (PendingBattle == null) SweepFragile(ap);
            for (int i = ExcavationArea.Count - 1; i >= 0; i--)
                if (IsRotten(ExcavationArea[i]))
                {
                    var r = ExcavationArea[i];
                    ExcavationArea.RemoveAt(i);
                    RelicDeck.Insert(_rng.Next(RelicDeck.Count + 1), r);
                    var fresh = DrawRelicCard();
                    if (fresh != null && !IsRotten(fresh)) ExcavationArea.Insert(i, fresh);
                    else if (fresh != null) RelicDeck.Insert(0, fresh);
                }
            RelicDiscardPile.RemoveAll(IsRotten);   // a discarded Rotten card goes back to the Apothecaries' supply
            foreach (var p in Players)
            {
                int handRot = p.RelicHand.Count(IsRotten), pileRot = p.ResourcePile.Count(r => r == ResourceType.Rotten);
                int newRelics = handRot - p.RottenRelicsSeen, newRes = pileRot - p.RottenResourcesSeen;
                if (p == ap)
                {
                    // the Apothecaries' own draws: discard and draw again, no effect
                    for (int k = 0; k < Mathf.Max(0, newRelics); k++)
                    {
                        p.RelicHand.Remove(p.RelicHand.Last(IsRotten));
                        var again = DrawRelicCard();
                        if (again != null && !IsRotten(again)) p.RelicHand.Add(again);
                        Log($"{p.DisplayName} drew their own Rotten Relic: it goes back to the supply and they draw again.");
                    }
                    for (int k = 0; k < Mathf.Max(0, newRes); k++)
                    {
                        p.ResourcePile.RemoveAt(p.ResourcePile.LastIndexOf(ResourceType.Rotten));
                        var again = DrawRandomResourceCard();
                        if (again != ResourceType.Rotten) p.ResourcePile.Add(again);
                        Log($"{p.DisplayName} drew their own Rotten Resource: it goes back to the supply and they draw again.");
                    }
                    p.RottenRelicsSeen = p.RelicHand.Count(IsRotten);
                    p.RottenResourcesSeen = p.ResourcePile.Count(r => r == ResourceType.Rotten);
                    continue;
                }
                for (int k = 0; k < newRelics + newRes; k++)
                {
                    PoisonRandomUnit(p.PlayerIndex, "a Rotten card");
                    AwardAuthority(ap.PlayerIndex, 1, $"{p.DisplayName} drew a Rotten card");
                }
                if (newRelics + newRes > 0)
                    Announce("Rotten!", $"{p.DisplayName} drew {newRelics + newRes} Rotten card(s) from the Toadstool Apothecaries: a random unit of theirs gains a poison counter for each, and the Apothecaries gain 1 Authority each. Rotten cards can't be crafted, disassembled or spent, and count toward the limits.");
                p.RottenRelicsSeen = handRot;
                p.RottenResourcesSeen = pileRot;
            }
        }

        // ---------------- turn hooks ----------------
        void ToadStartOfDrawPhase(PlayerState p)
        {
            ResolvePoison(p);
            if (!IsApothecary(p)) return;
            int n = 0;
            foreach (var g in GardensOf(p.PlayerIndex))
                foreach (var k in g.Tokens.Where(k => k.Type == TokenType.Seed)) { k.Type = TokenType.Mushroom; n++; }
            if (n > 0) Log($"Sprouting: {n} Seed Token(s) on your Gardens became Mushrooms.");
        }

        void ToadStartOfTurn(PlayerState p)
        {
            // Vigor Draught lasts until the end of the turn it was drunk
            foreach (var u in AllUnits.Where(u => u.VigorTurn >= 0 && u.VigorTurn != TurnNumber).ToList())
            {
                u.BonusAttack -= 1; u.BonusDefense -= 1; u.VigorTurn = -1;
            }
        }

        // ---------------- potions ----------------
        bool BrewNow(PlayerState pl, string kind)
        {
            int cost = PotionCost(kind);
            if (pl.ForagingBag < cost || pl.Potions.Count(x => x == kind) >= PotionsPerType) return false;
            pl.ForagingBag -= cost;
            pl.Potions.Add(kind);
            Log($"{pl.DisplayName} brewed a {PotionName(kind)} ({cost} mushroom{(cost == 1 ? "" : "s")}).");
            return true;
        }

        void AddApothecary(List<AbilitySpec> L, PlayerState p, int me)
        {
            Func<UnitInstance, bool> mine = u => u.OwnerPlayerIndex == me;
            var toad = AllUnits.FirstOrDefault(u => mine(u) && u.Definition.Id == "toad_alchemist");
            Func<HexTileState> toadTile = () => { var t0 = AllUnits.FirstOrDefault(u => mine(u) && u.Definition.Id == "toad_alchemist"); return t0 == null ? null : FindUnitTile(t0); };
            Func<HexTileState, bool> myGarden = t => t.Building != null && t.Building.Type == BuildingType.Garden && t.Building.OwnerPlayerIndex == me;

            // Brew: once per Excavation phase (and once more in the Main phase with the Toad: Field Kit)
            Func<PlayerState, List<string>> brewable = pl => PotionKinds.Where(k => pl.ForagingBag >= PotionCost(k) && pl.Potions.Count(x => x == k) < PotionsPerType).ToList();
            foreach (var phase in new[] { TurnPhase.ExcavationPhase, TurnPhase.MainPhase })
            {
                bool field = phase == TurnPhase.MainPhase;
                if (field && toad == null) continue;
                L.Add(new AbilitySpec
                {
                    Id = field ? "field_kit" : "brew", Name = field ? "Field Kit (Brew)" : "Brew a potion", Phase = phase, Target = AbilityTarget.None,
                    Summary = (field ? "Free, once per turn while the Toad is on the board: brew in your Main phase too. " : "Free, once per Excavation phase: ") +
                              $"spend mushrooms from your Foraging Bag ({p.ForagingBag}) on a potion: Tonic or Antidote 1, Vigor Draught or Venom Flask 2. Potions count toward your 6-card limit.",
                    Check = pl => Uses(field ? "field_kit" : "brew") > 0 ? "Already brewed." : brewable(pl).Count == 0 ? "Not enough mushrooms in your Foraging Bag." : null,
                    Choices = (pl, a, b) => brewable(pl).Select(k => $"Brew a {PotionName(k)} ({PotionCost(k)}): {PotionText(k)}").ToList(),
                    Run = (pl, a, b, o) =>
                    {
                        var ks = brewable(pl);
                        if (ks.Count == 0) return false;
                        if (!BrewNow(pl, ks[Mathf.Clamp(o, 0, ks.Count - 1)])) return false;
                        MarkUsed(field ? "field_kit" : "brew");
                        return true;
                    }
                });
            }

            // Plant (free, once per Garden each turn): a Seed Token on a Garden with one of your Frogs
            L.Add(new AbilitySpec
            {
                Id = "plant", Name = "Plant a Seed", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = $"Free, once per Garden each turn: place a Seed Token on a Garden tile with one of your Frogs (2 tokens per tile at most). It sprouts into a Mushroom in your next Draw phase. Tokens left: {Mathf.Max(0, SeedTokenSupply - SeedTokensOut)} of {SeedTokenSupply}.",
                Prompt1 = "Click one of your Gardens with a Frog.",
                Check = pl => SeedTokensOut >= SeedTokenSupply ? "All 8 Seed and Mushroom Tokens are in use." :
                              GardensOf(me).Any(t => t.Units.Any(u => mine(u) && IsFrog(u)) && t.Tokens.Count < 2 && Uses("plant:" + t.Coord) == 0) ? null : "No Garden with a Frog has room (or each was planted this turn).",
                Legal1 = (pl, t) => myGarden(t) && t.Units.Any(u => mine(u) && IsFrog(u)) && t.Tokens.Count < 2 && Uses("plant:" + t.Coord) == 0,
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    t.Tokens.Add(new TokenInstance { Type = TokenType.Seed, OwnerPlayerIndex = me, Faction = pl.Faction.Id });
                    MarkUsed("plant:" + a);
                    Log($"{pl.DisplayName} planted a Seed at {a}.");
                    return true;
                }
            });

            // Don a Mushroom Hat (free): a Frog on a Garden takes a Mushroom Token from it and wears it
            L.Add(new AbilitySpec
            {
                Id = "mushroom_hat", Name = "Don a Mushroom Hat", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = $"Free: a Frog on a Garden takes a Mushroom Token from that tile and wears it. When 2 hat-wearing Frogs are removed by Fragile at once, a Rotten Relic and a Rotten Resource are shuffled into their decks. Hats: {HatsOut} of {MushroomHatSupply}.",
                Prompt1 = "Click one of your Gardens with a Mushroom Token and a bare-headed Frog.",
                Check = pl => HatsOut >= MushroomHatSupply ? "All 6 Mushroom Hats are worn." :
                              GardensOf(me).Any(t => t.Tokens.Any(k => k.Type == TokenType.Mushroom) && t.Units.Any(u => mine(u) && IsFrog(u) && !u.MushroomHat)) ? null : "No Garden has both a Mushroom Token and a Frog without a hat.",
                Legal1 = (pl, t) => myGarden(t) && t.Tokens.Any(k => k.Type == TokenType.Mushroom) && t.Units.Any(u => mine(u) && IsFrog(u) && !u.MushroomHat),
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    var tok = t.Tokens.FirstOrDefault(k => k.Type == TokenType.Mushroom);
                    var f = t.Units.FirstOrDefault(u => mine(u) && IsFrog(u) && !u.MushroomHat);
                    if (tok == null || f == null) return false;
                    t.Tokens.Remove(tok);
                    f.MushroomHat = true;
                    Log($"A Frog at {a} put on a Mushroom Hat.");
                    return true;
                }
            });

            // Harvest (Main action): all Mushroom Tokens on one Garden into the Foraging Bag, then 1 Rotten pair into the decks
            L.Add(new AbilitySpec
            {
                Id = "harvest", Name = "Harvest", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Main action: move every Mushroom Token on one of your Gardens into your Foraging Bag. Then shuffle 1 Rotten Relic into the relic deck and 1 Rotten Resource into the resource deck.",
                Prompt1 = "Click one of your Gardens with Mushroom Tokens.",
                Check = pl => MainPhaseActionsRemaining <= 0 ? "No Main phase actions left." : GardensOf(me).Any(t => t.Tokens.Any(k => k.Type == TokenType.Mushroom)) ? null : "No Mushroom Tokens on your Gardens yet (Seeds sprout in your Draw phase).",
                Legal1 = (pl, t) => myGarden(t) && t.Tokens.Any(k => k.Type == TokenType.Mushroom),
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    int n = t.Tokens.RemoveAll(k => k.Type == TokenType.Mushroom);
                    if (n == 0) return false;
                    pl.ForagingBag += n;
                    MainPhaseActionsRemaining--;
                    Log($"{pl.DisplayName} harvested {n} Mushroom(s) at {a} (Foraging Bag: {pl.ForagingBag}).");
                    ShuffleRottenPair(pl, "Harvest");
                    return true;
                }
            });

            // Summon the Toad: 3 mushrooms and 1 Gold, at a Garden
            if (toad == null)
                L.Add(new AbilitySpec
                {
                    Id = "summon_toad", Name = "Summon the Toad Alchemist", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                    Summary = "While the Toad Alchemist isn't on the board: spend 3 mushrooms from your Foraging Bag and discard 1 Gold to place him at one of your Gardens.",
                    Prompt1 = "Click one of your Gardens.",
                    Check = pl => pl.ForagingBag < 3 ? $"Needs 3 mushrooms in your Foraging Bag (you have {pl.ForagingBag})." : Count(pl, ResourceType.Gold) < 1 ? "Needs 1 Gold." :
                                  GardensOf(me).Any(t => CanAddUnitToTile(t, me)) ? null : "You need a Garden with room.",
                    Legal1 = (pl, t) => myGarden(t) && CanAddUnitToTile(t, me),
                    Run = (pl, a, b, o) =>
                    {
                        pl.ForagingBag -= 3;
                        SpendResources(pl, new ResourceCost(gold: 1));
                        SpawnUnit(a, "toad_alchemist", pl, 1);
                        Log($"{pl.DisplayName} summoned the Toad Alchemist at {a}.");
                        return true;
                    }
                });

            // Croak (Main action, once per turn): up to 2 Frogs on the Toad's tile leap onto an adjacent enemy tile and burst
            Func<HexTileState, bool> croakTarget = t =>
            {
                var tt = toadTile();
                return tt != null && HexCoord.Distance(t.Coord, tt.Coord) == 1 && WallBetween(t.Coord, tt.Coord) == null && t.Units.Any(u => !mine(u));
            };
            if (toad != null)
                L.Add(new AbilitySpec
                {
                    Id = "croak", Name = "Croak", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                    Summary = "Main action, once per turn: up to 2 Frogs on the Toad's tile leap onto an adjacent tile with enemy units and burst there (Fragile): each leaves 1 poison counter on a random enemy unit.",
                    Prompt1 = "Click a tile next to the Toad with enemy units.",
                    Check = pl => Uses("croak") > 0 ? "Already croaked this turn." : MainPhaseActionsRemaining <= 0 ? "No Main phase actions left." :
                                  toadTile() == null || !toadTile().Units.Any(u => mine(u) && IsFrog(u)) ? "No Frog on the Toad's tile." :
                                  Board.Values.Any(croakTarget) ? null : "No enemy units next to the Toad.",
                    Legal1 = (pl, t) => croakTarget(t),
                    Choices = (pl, a, b) => toadTile() != null && toadTile().Units.Count(u => mine(u) && IsFrog(u)) >= 2 ? new List<string> { "Send 2 Frogs", "Send 1 Frog" } : null,
                    Run = (pl, a, b, o) =>
                    {
                        var from = toadTile();
                        var to = Board[a];
                        var frogs = from.Units.Where(u => mine(u) && IsFrog(u)).Take(o == 1 ? 1 : 2).ToList();
                        if (frogs.Count == 0) return false;
                        MarkUsed("croak");
                        MainPhaseActionsRemaining--;
                        foreach (var f in frogs) { from.Units.Remove(f); to.Units.Add(f); }
                        Log($"Croak! {frogs.Count} Frog(s) leapt from {from.Coord} onto {a}.");
                        Fragile(to, -1, pl);
                        return true;
                    }
                });

            // Use a potion (free): flip it faceup and resolve it
            foreach (var kind in PotionKinds.Where(k => p.Potions.Contains(k)))
            {
                string k = kind;
                Func<HexTileState, List<UnitInstance>> targets = t =>
                {
                    switch (k)
                    {
                        case "tonic": return t.Units.Where(u => mine(u) && u.CurrentHP < u.MaxHP).ToList();
                        case "antidote": return t.Units.Where(u => !mine(u) && u.Poison > 0).ToList();
                        case "vigor": return t.Units.Where(u => mine(u) && u.VigorTurn < 0).ToList();
                        default:
                            return Board.Values.Any(x => HexCoord.Distance(x.Coord, t.Coord) <= 2 && x.Units.Any(u => mine(u) && IsFrog(u)))
                                ? t.Units.Where(u => !mine(u) && !PoisonImmune(u)).ToList() : new List<UnitInstance>();
                    }
                };
                L.Add(new AbilitySpec
                {
                    Id = "potion:" + k, Name = $"Drink or throw: {PotionName(k)}", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                    Summary = $"Free: use a {PotionName(k)} ({p.Potions.Count(x => x == k)} held). {PotionText(k)}",
                    Prompt1 = "Click the tile of the unit to use it on.",
                    Check = pl => Board.Values.Any(t => targets(t).Count > 0) ? null : "No unit to use it on.",
                    Legal1 = (pl, t) => targets(t).Count > 0,
                    Choices = (pl, a, b) => targets(Board[a]).Count > 1 ? targets(Board[a]).Select(u => $"{Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name} ({u.CurrentHP}/{u.MaxHP} HP, {u.Poison} poison)").ToList() : null,
                    Run = (pl, a, b, o) =>
                    {
                        var ts = targets(Board[a]);
                        if (ts.Count == 0 || !pl.Potions.Remove(k)) return false;
                        var u = ts[Mathf.Clamp(o, 0, ts.Count - 1)];
                        switch (k)
                        {
                            case "tonic": u.CurrentHP = Mathf.Min(u.MaxHP, u.CurrentHP + 1); Log($"Tonic: {u.Definition.Name} heals 1 HP."); break;
                            case "antidote":
                                u.Poison = 0;
                                Log($"Antidote: {Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name} is cured of poison.");
                                AwardAuthority(me, 1, "Gave an Antidote");
                                Reaction(Players[u.OwnerPlayerIndex], "Antidote", $"The Apothecaries cured your {u.Definition.Name} of poison.");
                                break;
                            case "vigor": u.BonusAttack += 1; u.BonusDefense += 1; u.VigorTurn = TurnNumber; Log($"Vigor Draught: {u.Definition.Name} gets +1 Attack and +1 Defense this turn."); break;
                            default: AddPoison(u, 2, "Venom Flask"); Reaction(Players[u.OwnerPlayerIndex], "Venom Flask", $"The Apothecaries threw a Venom Flask at your {u.Definition.Name}: 2 poison counters."); break;
                        }
                        return true;
                    }
                });
            }
        }

        /// <summary>Toxic Hide: each time the Toad Alchemist takes HP damage in a battle, 1 poison counter on a random unit of the faction that dealt it.</summary>
        void ToxicHide(PendingBattleState pb, Dictionary<UnitInstance, int> hpBefore)
        {
            foreach (var kv in hpBefore)
            {
                var toad = kv.Key;
                int lost = kv.Value - Mathf.Max(0, toad.CurrentHP);
                if (lost <= 0) continue;
                int dealer = pb.AttackerUnits.Contains(toad) ? pb.Defender.PlayerIndex : pb.Attacker.PlayerIndex;
                for (int i = 0; i < lost; i++) PoisonRandomUnit(dealer, "Toxic Hide", pb.Tile);
            }
        }
    }
}
