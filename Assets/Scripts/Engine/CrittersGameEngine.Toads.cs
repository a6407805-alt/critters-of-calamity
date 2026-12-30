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
    /// Rotten cards) or potions, and the Toad Herbalist sends Frogs leaping onto enemies. Poison builds up, then pays out:
    /// 3 counters deal 1 HP in their owner's Draw phase, and a unit removed by poison is worth 2 Authority.
    /// </summary>
    public partial class CrittersGameEngine
    {
        public const int SeedTokenSupply = 8, RottenSupply = 8, RottenRelicSupply = 12, PotionsPerType = 4, PoisonThreshold = 3, FragileFrogs = 3;
        public static readonly string[] PotionKinds = { "ooze", "tonic", "white_rot" };   // (Fungi Rot was removed in 0.8.16)
        public static string PotionName(string k) => k == "ooze" ? "Toxic Ooze" : k == "tonic" ? "Tonic" : k == "fungi_rot" ? "Fungi Rot" : "White Rot";
        public static int PotionCost(string k) => k == "ooze" ? 2 : 1;
        public static string PotionText(string k)
        {
            switch (k)
            {
                case "ooze": return "Put 2 poison counters on an enemy unit up to 2 tiles from the Toad Herbalist.";
                case "tonic": return "Heal 1 HP on the Toad Herbalist.";
                case "fungi_rot": return "Shuffle 2 Rotten Resources into the resource deck.";
                default: return "Shuffle 2 Rotten Relics into the relic deck.";
            }
        }

        public static RelicCardDef RottenRelicCard => new RelicCardDef
        {
            Id = "rotten_relic", Name = "Rotten Relic", CopiesInDeck = 0, Cost = new ResourceCost(), DisassembleGain = new ResourceCost(),
            EffectText = "Rotten (Toadstool Apothecaries): when drawn, 1 random unit of yours gains 1 poison counter and the Apothecaries gain 1 Authority. It can't be unearthed, assembled or disassembled; it stays in your hand and counts toward your 6-card limit. In the Excavation Area it gives the Apothecaries 1 Authority and rots away at the end of the round. The Apothecaries' own Rotten Relics have no effect: they can Compost each into 1 mushroom."
        };
        static bool IsRotten(RelicCardDef c) => c != null && c.Id == "rotten_relic";

        PlayerState ApothecaryPlayer => Players.FirstOrDefault(p => p.Faction != null && p.Faction.Id == FactionId.ToadstoolApothecaries);
        bool IsApothecary(PlayerState p) => p != null && p.Faction != null && p.Faction.Id == FactionId.ToadstoolApothecaries;
        static bool PoisonImmune(UnitInstance u) => u.Definition.Id == "frog" || u.Definition.Id == "toad_alchemist";
        static bool IsFrog(UnitInstance u) => u.Definition.Id == "frog";

        public int RottenRelicsOut => RelicDeck.Count(IsRotten) + ExcavationArea.Count(IsRotten) + Players.Sum(p => p.RelicHand.Count(IsRotten));
        public int RottenResourcesOut => ResourceDeck.Count(r => r == ResourceType.Rotten) + Players.Sum(p => p.ResourcePile.Count(r => r == ResourceType.Rotten));
        public int SeedTokensOut => Board.Values.Sum(t => t.Tokens.Count(k => k.Type == TokenType.Seed || k.Type == TokenType.Mushroom)) +
                                    Players.Where(IsApothecary).Sum(p => p.ForagingBag);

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

        /// <summary>Frogs that die in a battle the Toads didn't start (since 0.8.16 Frogs dying in an attack poison nobody) each put 1 poison counter on a random unit of the
        /// player they were fighting: one in the battle if any are left there, otherwise anywhere on the board.</summary>
        void FrogBattleDeaths(HexTileState tile, List<UnitInstance> losses, int enemySeat)
        {
            int n = losses.Count(IsFrog);
            if (n == 0 || enemySeat < 0 || enemySeat >= Players.Count) return;
            int hit = 0;
            for (int i = 0; i < n; i++)
            {
                var u = PoisonRandomUnit(enemySeat, "a dying Frog", tile) ?? PoisonRandomUnit(enemySeat, "a dying Frog");
                if (u != null) hit++;
            }
            if (hit > 0) Log($"{n} Frog(s) died in the battle at {tile.Coord}: {hit} poison counter(s) on {Players[enemySeat].DisplayName}'s units.");
        }

        // ---------------- Fragile ----------------
        /// <summary>Fragile: when a battle is declared on a tile with the Apothecaries' Frogs, 3 Frogs there (never the Herbalist)
        /// burst at once, each leaving 1 poison counter on a random attacking unit on the tile, and the battle ends before it
        /// starts. Returns true when that happened (the caller cancels the battle).</summary>
        public bool FragileOnBattle(HexTileState t, PlayerState attacker, PlayerState defender)
        {
            if (!IsApothecary(defender) || attacker == defender) return false;
            var frogs = t.Units.Where(u => u.OwnerPlayerIndex == defender.PlayerIndex && IsFrog(u)).Take(FragileFrogs).ToList();
            if (frogs.Count == 0) return false;
            foreach (var f in frogs) t.Units.Remove(f);
            for (int i = 0; i < frogs.Count; i++) PoisonRandomUnit(attacker.PlayerIndex, "Fragile", t);
            Log($"Fragile! {frogs.Count} Frog(s) at {t.Coord} burst into poison and the battle is over before it began.");
            Announce("Fragile!", $"{attacker.DisplayName} attacked the Frogs at {t.Coord}: {frogs.Count} of them burst at once, poisoning {attacker.DisplayName}'s units there, and the battle ends.");
            // the Frogs popping counts as a lost battle for the Apothecaries and a won one for the attacker
            FragileWinEffects(t, attacker, frogs.Count);
            return true;
        }

        /// <summary>Fragile counts as a won battle for the attacker: Curly Tail's Momentum and Pillage, the Crusade's +1 Faith,
        /// the Lord of War's Greed, and the popped Frogs count as removed units toward the Chicken Consul's Fortress upgrades.</summary>
        void FragileWinEffects(HexTileState t, PlayerState attacker, int popped)
        {
            var units = t.Units.Where(u => u.OwnerPlayerIndex == attacker.PlayerIndex).ToList();
            if (attacker.Faction.Id == FactionId.CurlyTail) { CurlyMomentumUp(attacker); CurlyWinEffects(attacker); }
            if (attacker.Faction.Id == FactionId.PlatypusPapacy && attacker.CrusadeActive)
            {
                attacker.PlatypusFaith = Mathf.Min(5, attacker.PlatypusFaith + 1);
                Log($"Crusade: {attacker.DisplayName} won the battle against the Frogs (+1 Faith).");
            }
            if (attacker.Faction.Id == FactionId.GoatCabal && units.Any(u => u.Definition.Id == "lord_of_war"))
            {
                var greed = NewChoice("greed", attacker.PlayerIndex, "Greed (Lord of War)", "The Lord of War won the battle. Take 1 Authority or 1 Gold.");
                AddOption(greed, "Gain 1 Authority");
                AddOption(greed, "Gain 1 Gold");
            }
            if (IsKaiser(attacker))
                for (int tier = 1; tier < FortressMaxTier; tier++)
                    if (units.Any(u => KaiserUnitTier(u.Definition.Id) == tier))
                        KaiserAddProgress(attacker, tier, popped, $"tier {tier} units popped {popped} Frogs");
        }

        /// <summary>Croak landing: each Frog that lands on a tile with enemy units bursts, leaving 1 poison counter on a random enemy unit there.</summary>
        int BurstOnLanding(HexTileState t, List<UnitInstance> frogs, PlayerState ap)
        {
            var enemies = t.Units.Where(u => u.OwnerPlayerIndex != ap.PlayerIndex && !PoisonImmune(u)).ToList();
            if (!t.Units.Any(u => u.OwnerPlayerIndex != ap.PlayerIndex)) return 0;
            foreach (var f in frogs)
            {
                t.Units.Remove(f);
                if (enemies.Count > 0) AddPoison(enemies[_rng.Next(enemies.Count)], 1, "a Frog burst (Croak)");
            }
            return frogs.Count;
        }

        // rotten relics already scored while sitting in the Excavation Area
        readonly HashSet<RelicCardDef> _rottenScoredInExcavation = new HashSet<RelicCardDef>();

        // ---------------- Rotten cards ----------------
        void ShuffleRottenPair(PlayerState ap, string why)
        {
            bool any = false;
            if (RottenRelicsOut < RottenRelicSupply) { RelicDeck.Insert(_rng.Next(RelicDeck.Count + 1), RottenRelicCard); any = true; }
            if (RottenResourcesOut < RottenSupply) { ResourceDeck.Insert(_rng.Next(ResourceDeck.Count + 1), ResourceType.Rotten); any = true; }
            if (any) Log($"{why}: a Rotten Relic and a Rotten Resource were shuffled into their decks.");
        }

        /// <summary>After every command: any Rotten card that reached a player's hand or pile since last time goes off.
        /// The Apothecaries discard their own and draw again; a Rotten card in the Excavation Area goes back into the deck.</summary>
        public void SweepRotten()
        {
            var ap = ApothecaryPlayer;
            if (ap == null) return;
            // a Rotten Relic turned up in the Excavation Area: 1 Authority to the Apothecaries (once per card)
            int fresh = 0;
            foreach (var r in ExcavationArea.Where(IsRotten))
                if (_rottenScoredInExcavation.Add(r)) fresh++;
            _rottenScoredInExcavation.RemoveWhere(r => !ExcavationArea.Contains(r));
            if (fresh > 0)
            {
                AwardAuthority(ap.PlayerIndex, fresh, "a Rotten Relic in the Excavation Area");
                Announce("Rotten Relic", $"{fresh} Rotten Relic{(fresh == 1 ? "" : "s")} turned up in the Excavation Area: the Toadstool Apothecaries gain {fresh} Authority. It blocks that slot until it rots away at the end of the round; nobody can unearth it.");
            }
            RelicDiscardPile.RemoveAll(IsRotten);   // a discarded Rotten card goes back to the Apothecaries' supply
            foreach (var p in Players)
            {
                int handRot = p.RelicHand.Count(IsRotten), pileRot = p.ResourcePile.Count(r => r == ResourceType.Rotten);
                int newRelics = handRot - p.RottenRelicsSeen, newRes = pileRot - p.RottenResourcesSeen;
                if (p == ap)
                {
                    // the Apothecaries' own Rotten Relics stay in their hand with no effect: Compost turns each into a mushroom
                    if (newRelics > 0) Log($"{p.DisplayName} drew their own Rotten Relic: no effect, and they can Compost it into a mushroom.");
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
                    // Rapidfire: everyone loots every round, so this Authority is capped at RapidfireRottenCap a round
                    if (AllAtOnce)
                    {
                        if (_rfRottenRound != RoundNumber) { _rfRottenRound = RoundNumber; _rfRottenScored = 0; }
                        if (_rfRottenScored >= RapidfireRottenCap) continue;
                        _rfRottenScored++;
                    }
                    AwardAuthority(ap.PlayerIndex, 1, $"{p.DisplayName} drew a Rotten card");
                }
                if (newRelics + newRes > 0)
                    Announce("Rotten!", $"{p.DisplayName} drew {newRelics + newRes} Rotten card(s) from the Toadstool Apothecaries: a random unit of theirs gains a poison counter for each, and the Apothecaries gain 1 Authority each. Rotten cards can't be crafted, disassembled or spent, and count toward the limits.");
                p.RottenRelicsSeen = handRot;
                p.RottenResourcesSeen = pileRot;
            }
        }

        /// <summary>The end of each round: Rotten Relics in the Excavation Area rot away (back to the Apothecaries' supply)
        /// and their slots refill.</summary>
        /// <summary>Rapidfire: the most Authority the Apothecaries gain from other players' Rotten draws in one round.</summary>
        public const int RapidfireRottenCap = 2;
        int _rfRottenRound = -1, _rfRottenScored;

        void RotAwayExcavation()
        {
            int n = ExcavationArea.RemoveAll(IsRotten);
            if (n == 0) return;
            RefillExcavationArea();
            Log($"End of the round: {n} Rotten Relic{(n == 1 ? "" : "s")} rotted away in the Excavation Area, and the slots refilled.");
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
            // (nothing at the start of the turn: the old Vigor Draught is gone)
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
                    Id = field ? "field_kit" : "brew", Name = field ? "Brew" : "Brew a potion", Phase = phase, Target = AbilityTarget.None,
                    Summary = (field ? "Free (no action), once per turn while the Herbalist is on the board: brew in your Main phase too. " : "Free, once per Excavation phase: ") +
                              $"spend mushrooms from your Foraging Bag ({p.ForagingBag}) on a potion: Toxic Ooze 2; Tonic or White Rot 1. Potions count toward your 6-card limit.",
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

            // Compost (free): a Rotten Relic in the Apothecaries' hand becomes 1 mushroom in the Foraging Bag
            L.Add(new AbilitySpec
            {
                Id = "compost", Name = "Compost a Rotten Relic", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = "Free (no action), as often as you like: discard a Rotten Relic from your hand and put 1 mushroom in your Foraging Bag. The Rotten Relic goes back to your supply.",
                Check = pl => !pl.RelicHand.Any(IsRotten) ? "No Rotten Relic in your hand." :
                              SeedTokensOut >= SeedTokenSupply ? "All 8 Seed and Mushroom Tokens are in use." : null,
                Run = (pl, a, b, o) =>
                {
                    var r = pl.RelicHand.FirstOrDefault(IsRotten);
                    if (r == null || SeedTokensOut >= SeedTokenSupply) return false;
                    pl.RelicHand.Remove(r);
                    pl.RottenRelicsSeen = pl.RelicHand.Count(IsRotten);
                    pl.ForagingBag++;
                    Log($"{pl.DisplayName} composted a Rotten Relic into 1 mushroom (Foraging Bag: {pl.ForagingBag}).");
                    return true;
                }
            });

            // Plant (free, once per Garden each turn): a Seed Token on a Garden with one of your Frogs
            L.Add(new AbilitySpec
            {
                Id = "plant", Name = "Plant Seeds", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = $"Free (no action), once per Garden each turn: a Seed Token is planted on every one of your Gardens with a Frog (2 tokens per tile at most). Seeds sprout into Mushrooms in your next Draw phase. Tokens left: {Mathf.Max(0, SeedTokenSupply - SeedTokensOut)} of {SeedTokenSupply}.",
                Check = pl => SeedTokensOut >= SeedTokenSupply ? "All 8 Seed and Mushroom Tokens are in use." :
                              GardensOf(me).Any(t => t.Units.Any(u => mine(u) && IsFrog(u)) && t.Tokens.Count < 2 && Uses("plant:" + t.Coord) == 0) ? null : "No Garden with a Frog has room (or each was planted this turn).",
                Run = (pl, a, b, o) =>
                {
                    int n = 0;
                    foreach (var t in GardensOf(me).Where(t => t.Units.Any(u => mine(u) && IsFrog(u)) && t.Tokens.Count < 2 && Uses("plant:" + t.Coord) == 0).ToList())
                    {
                        if (SeedTokensOut >= SeedTokenSupply) break;
                        t.Tokens.Add(new TokenInstance { Type = TokenType.Seed, OwnerPlayerIndex = me, Faction = pl.Faction.Id });
                        MarkUsed("plant:" + t.Coord);
                        n++;
                    }
                    if (n == 0) return false;
                    Log($"{pl.DisplayName} planted {n} Seed{(n == 1 ? "" : "s")} on their Gardens.");
                    return true;
                }
            });

            // Harvest (free, once per Garden each turn): all Mushroom Tokens on one Garden into the Foraging Bag, then 1 Rotten pair into the decks
            L.Add(new AbilitySpec
            {
                Id = "harvest", Name = "Harvest", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = "Free (no action), once per Garden each turn: every Mushroom Token on your Gardens goes into your Foraging Bag. For each Garden harvested, shuffle 1 Rotten Relic into the relic deck and 1 Rotten Resource into the resource deck.",
                Check = pl => GardensOf(me).Any(t => t.Tokens.Any(k => k.Type == TokenType.Mushroom) && Uses("harvest:" + t.Coord) == 0) ? null : "No Mushroom Tokens on your Gardens yet (Seeds sprout in your Draw phase), or each was harvested this turn.",
                Run = (pl, a, b, o) =>
                {
                    int total = 0;
                    foreach (var t in GardensOf(me).Where(t => t.Tokens.Any(k => k.Type == TokenType.Mushroom) && Uses("harvest:" + t.Coord) == 0).ToList())
                    {
                        int n = t.Tokens.RemoveAll(k => k.Type == TokenType.Mushroom);
                        if (n == 0) continue;
                        pl.ForagingBag += n; total += n;
                        MarkUsed("harvest:" + t.Coord);
                        ShuffleRottenPair(pl, "Harvest");
                    }
                    if (total == 0) return false;
                    Log($"{pl.DisplayName} harvested {total} Mushroom(s) from their Gardens (Foraging Bag: {pl.ForagingBag}).");
                    return true;
                }
            });

            // Summon the Toad: 1 Wood and 1 Gold, at a Garden
            if (toad == null)
                L.Add(new AbilitySpec
                {
                    Id = "summon_toad", Name = "Summon the Toad Herbalist", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                    Summary = "While the Toad Herbalist isn't on the board: pay 1 Wood and 1 Gold to place them at one of your Gardens.",
                    Prompt1 = "Click one of your Gardens.",
                    Check = pl => !CanAfford(pl, new ResourceCost(wood: 1, gold: 1)) ? "Needs 1 Wood and 1 Gold." :
                                  GardensOf(me).Any(t => CanAddUnitToTile(t, me)) ? null : "You need a Garden with room.",
                    Legal1 = (pl, t) => myGarden(t) && CanAddUnitToTile(t, me),
                    Run = (pl, a, b, o) =>
                    {
                        SpendResources(pl, new ResourceCost(wood: 1, gold: 1));
                        SpawnUnit(a, "toad_alchemist", pl, 1);
                        Log($"{pl.DisplayName} summoned the Toad Herbalist at {a}.");
                        return true;
                    }
                });

            // Croak (free, once per turn): up to 2 Frogs on the Herbalist's tile leap onto adjacent tiles (one tile each, or
            // both onto the same one); a Frog that lands among enemies bursts and poisons one of them
            Func<HexTileState, bool> croakTarget = t =>
            {
                var tt = toadTile();
                return tt != null && HexCoord.Distance(t.Coord, tt.Coord) == 1 && WallBetween(t.Coord, tt.Coord) == null &&
                       (t.Units.Any(u => !mine(u)) || CanAddUnitToTile(t, me));
            };
            if (toad != null)
                L.Add(new AbilitySpec
                {
                    Id = "croak", Name = "Croak", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                    Summary = "Free (no action), once per turn: choose 1 or 2 Frogs on the Herbalist's tile and send them together onto 1 adjacent tile. " +
                              "A Frog that lands on a tile with enemy units explodes and puts 1 poison counter on a random enemy unit there.",
                    Prompt1 = "Click a tile next to the Herbalist for the Frogs to bounce to.",
                    Check = pl => Uses("croak") > 0 ? "Already croaked this turn." :
                                  toadTile() == null || !toadTile().Units.Any(u => mine(u) && IsFrog(u)) ? "No Frog on the Herbalist's tile." :
                                  Board.Values.Any(croakTarget) ? null : "No tile next to the Herbalist to leap to.",
                    Legal1 = (pl, t) => croakTarget(t),
                    Choices = (pl, a, b) => toadTile() != null && toadTile().Units.Count(u => mine(u) && IsFrog(u)) >= 2 ? new List<string> { "Send 2 Frogs", "Send 1 Frog" } : null,
                    Run = (pl, a, b, o) =>
                    {
                        var from = toadTile();
                        var frogs = from.Units.Where(u => mine(u) && IsFrog(u)).Take(o == 1 ? 1 : 2).ToList();
                        if (frogs.Count == 0 || !Board.ContainsKey(a) || !croakTarget(Board[a])) return false;
                        MarkUsed("croak");
                        int burst = 0;
                        var spots = new List<HexCoord>();
                        for (int i = 0; i < frogs.Count; i++)
                        {
                            var at = a;   // both Frogs go to the same tile
                            var to = Board[at];
                            var f = frogs[i];
                            // a Frog that won't burst needs room on its landing tile (6 per faction, 12 in all)
                            if (!to.Units.Any(u => !mine(u)) && !CanAddUnitToTile(to, me))
                            {
                                Log($"Croak: no room for another Frog at {at}, so it stays put.");
                                continue;
                            }
                            from.Units.Remove(f); to.Units.Add(f); f.HasMovedThisTurn = true; NoteTravel(f, from.Coord, to.Coord, TravelKind.Leap);
                            int n = BurstOnLanding(to, new List<UnitInstance> { f }, pl);
                            burst += n;
                            spots.Add(at);
                            Log(n > 0 ? $"Croak! A Frog bounced onto {at} and exploded among the enemy, spreading poison." : $"Croak! A Frog bounced to {at}.");
                        }
                        if (burst > 0) Announce("Croak!", $"{burst} Frog{(burst == 1 ? "" : "s")} bounced onto the enemy and exploded, spreading poison.");
                        return true;
                    }
                });

            // Use a potion (free): flip it faceup and resolve it
            foreach (var kind in PotionKinds.Where(k => p.Potions.Contains(k)))
            {
                string k = kind;
                bool targeted = k == "ooze";
                Func<HexTileState, List<UnitInstance>> victims = t =>
                {
                    var tt = toadTile();
                    return tt != null && HexCoord.Distance(t.Coord, tt.Coord) <= 2 ? t.Units.Where(u => !mine(u) && !PoisonImmune(u)).ToList() : new List<UnitInstance>();
                };
                L.Add(new AbilitySpec
                {
                    Id = "potion:" + k, Name = $"Use a potion: {PotionName(k)}", Phase = TurnPhase.MainPhase, Target = targeted ? AbilityTarget.Tile : AbilityTarget.None,
                    Summary = $"Free: use a {PotionName(k)} ({p.Potions.Count(x => x == k)} held). {PotionText(k)}",
                    Prompt1 = "Click the tile of an enemy unit up to 2 tiles from the Herbalist.",
                    Check = pl =>
                    {
                        switch (k)
                        {
                            case "ooze": return toadTile() == null ? "The Herbalist isn't on the board." : Board.Values.Any(t => victims(t).Count > 0) ? null : "No enemy unit within 2 tiles of the Herbalist.";
                            case "tonic": { var h = AllUnits.FirstOrDefault(u => mine(u) && u.Definition.Id == "toad_alchemist"); return h == null ? "The Herbalist isn't on the board." : h.CurrentHP >= h.MaxHP ? "The Herbalist isn't hurt." : null; }
                            case "fungi_rot": return RottenResourcesOut >= RottenSupply ? "All 8 Rotten Resources are already out." : null;
                            default: return RottenRelicsOut >= RottenRelicSupply ? $"All {RottenRelicSupply} Rotten Relics are already out." : null;
                        }
                    },
                    Legal1 = (pl, t) => victims(t).Count > 0,
                    Choices = (pl, a, b) => targeted && victims(Board[a]).Count > 1 ? victims(Board[a]).Select(u => $"{Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name} ({u.CurrentHP}/{u.MaxHP} HP, {u.Poison} poison)").ToList() : null,
                    Run = (pl, a, b, o) =>
                    {
                        switch (k)
                        {
                            case "ooze":
                            {
                                var ts = victims(Board[a]);
                                if (ts.Count == 0 || !pl.Potions.Remove(k)) return false;
                                var u = ts[Mathf.Clamp(o, 0, ts.Count - 1)];
                                AddPoison(u, 2, "Toxic Ooze");
                                Reaction(Players[u.OwnerPlayerIndex], "Toxic Ooze", $"The Herbalist splashed Toxic Ooze on your {u.Definition.Name}: 2 poison counters.");
                                return true;
                            }
                            case "tonic":
                            {
                                var h = AllUnits.FirstOrDefault(u => mine(u) && u.Definition.Id == "toad_alchemist");
                                if (h == null || !pl.Potions.Remove(k)) return false;
                                h.CurrentHP = Mathf.Min(h.MaxHP, h.CurrentHP + 1);
                                Log("Tonic: the Toad Herbalist heals 1 HP.");
                                return true;
                            }
                            case "fungi_rot":
                            {
                                if (!pl.Potions.Remove(k)) return false;
                                int n = 0;
                                for (int i = 0; i < 2 && RottenResourcesOut < RottenSupply; i++) { ResourceDeck.Insert(_rng.Next(ResourceDeck.Count + 1), ResourceType.Rotten); n++; }
                                Log($"Fungi Rot: {n} Rotten Resource(s) shuffled into the resource deck.");
                                return true;
                            }
                            default:
                            {
                                if (!pl.Potions.Remove(k)) return false;
                                int n = 0;
                                for (int i = 0; i < 2 && RottenRelicsOut < RottenRelicSupply; i++) { RelicDeck.Insert(_rng.Next(RelicDeck.Count + 1), RottenRelicCard); n++; }
                                Log($"White Rot: {n} Rotten Relic(s) shuffled into the relic deck.");
                                return true;
                            }
                        }
                    }
                });
            }
        }

        /// <summary>Toxic Hide: each time the Toad Herbalist takes HP damage in a battle, 1 poison counter on a random unit of the faction that dealt it.</summary>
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
