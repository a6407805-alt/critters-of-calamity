using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    /// <summary>
    /// Part 15 Faction 10: Carnivorous Queen. A lone predator with a Voracity meter (spent on her abilities) and a
    /// Feeding meter (her evolution through five stages, each with a drafted Mutation). The Chrysalis is a 0/2/2 unit that
    /// works like a building; Ensnare removes an enemy unit and leaves an Ensnared in its place.
    /// </summary>
    public partial class CrittersGameEngine
    {
        public const int QueenVoracityMax = 15;
        public const int QueenFeedingMax = 9;
        public const int QueenVoracityPerEvolution = 5;
        // Tuning (Voracity costs and payouts). Public statics so the balance sims can sweep them.
        public static int QueenStartVoracity = 6, EnsnareCost = 1, EnsnareAuthority = 0, EvolveAuthority = 4, FervorCost = 2, HingesCost = 1, VerdantCost = 2, LawCost = 1, LawAuthority = 2,
                          WingsCost = 1;
        public static readonly int[] QueenEvolveAt = { 0, 0, 2, 4, 7, 9 };       // Feeding needed to reach Stage 2, 3, 4, 5
        public const int QueenTopStage = 5;
        public static readonly string[] QueenStageNames = { "", "Lurker", "Stalker", "Cryptid Nightmare", "Apex Predator", "Pinnacle" };
        /// <summary>What Law of Nature can consume on the Queen's tile.</summary>
        static readonly string[] LawFoods = { "larvae" };
        public static readonly int[] QueenStageAtk = { 0, 2, 3, 4, 5, 6 };
        public static readonly int[] QueenStageDef = { 0, 1, 1, 2, 2, 4 };
        public static readonly int[] QueenStageHp = { 0, 3, 4, 5, 5, 5 };

        PlayerState QueenPlayer => Players.FirstOrDefault(x => x.Faction != null && x.Faction.Id == FactionId.CarnivorousQueen);

        bool IsQueen(UnitInstance u) => u != null && u.Definition.Id == "carnivorous_queen";

        /// <summary>The Queen's unit on the board, or null.</summary>
        public UnitInstance QueenUnit(PlayerState p) =>
            Board.Values.SelectMany(t => t.Units).FirstOrDefault(u => u.OwnerPlayerIndex == p.PlayerIndex && IsQueen(u));

        bool HasMutation(PlayerState p, string id) => p.QueenMutations.Contains(id);

        /// <summary>Units that can never move or attack (the Chrysalis), or never move or attack on their own (Ensnared).</summary>
        static bool IsRooted(UnitInstance u) => u.Definition.Id == "chrysalis" || u.Definition.Id == "ensnared";

        /// <summary>The Queen's stage stats and drafted Carapace, kept on the unit so battles and HP pips see them.</summary>
        void ApplyQueenStage(UnitInstance q, PlayerState p, bool keepDamage = true)
        {
            int damage = q.MaxHP - q.CurrentHP;
            int s = Mathf.Clamp(p.QueenStage, 1, QueenTopStage);
            q.BonusAttack = QueenStageAtk[s] - q.Definition.BaseAttack;
            q.BonusDefense = QueenStageDef[s] - q.Definition.BaseDefense + p.QueenScaphismDefense;
            q.MaxHP = QueenStageHp[s] + (HasMutation(p, "mut_carapace") ? 1 : 0);
            q.CurrentHP = keepDamage ? Mathf.Clamp(q.MaxHP - damage, 1, q.MaxHP) : q.MaxHP;
            q.EquippedItems = p.Faction.Equipment.Where(e => p.QueenMutations.Contains(e.Id)).ToList();
        }

        void GainVoracity(PlayerState q, int n, string why)
        {
            if (q == null || n <= 0) return;
            int before = q.QueenVoracity;
            q.QueenVoracity = Mathf.Min(QueenVoracityMax, q.QueenVoracity + n);
            if (q.QueenVoracity != before) Log($"{q.DisplayName}'s Voracity +{q.QueenVoracity - before} ({why}): {q.QueenVoracity}/{QueenVoracityMax}.");
        }

        /// <summary>Feeding when the Queen removes or ensnares enemy units.</summary>
        void QueenFed(PlayerState q, IEnumerable<UnitInstance> victims, bool ensnared)
        {
            foreach (var v in victims)
            {
                if (v.OwnerPlayerIndex == q.PlayerIndex) continue;
                int feed = v.Definition.IsSpecialUnit ? 2 : 1;
                q.QueenFeeding = Mathf.Min(QueenFeedingMax, q.QueenFeeding + feed);
                Log($"{q.DisplayName}'s Feeding +{feed}: {q.QueenFeeding}/{QueenFeedingMax}.");
            }
        }

        /// <summary>Called after a battle's damage: credit the Queen with the units her side removed while she fought.</summary>
        void QueenBattleRemovals(PlayerState side, List<UnitInstance> sideUnits, List<UnitInstance> enemyLosses)
        {
            if (side.Faction.Id != FactionId.CarnivorousQueen || enemyLosses.Count == 0) return;
            if (!sideUnits.Any(IsQueen)) return;
            QueenFed(side, enemyLosses, false);
        }

        /// <summary>The Chrysalis is one piece: its building and its unit come and go together.</summary>
        void TidyChrysalides()
        {
            foreach (var t in Board.Values)
            {
                var cu = t.Units.Where(u => u.Definition.Id == "chrysalis").ToList();
                bool b = t.Building != null && t.Building.Type == BuildingType.Chrysalis;
                if (cu.Count > 0 && !b) foreach (var u in cu) t.Units.Remove(u);
                else if (b && cu.Count == 0) { t.Building = null; Log($"The Chrysalis at {t.Coord} is gone."); }
            }
        }

        /// <summary>Carapace: the first time the Queen would take damage each turn, prevent 1 HP of it. Returns the damage left.</summary>
        int QueenCarapace(UnitInstance u, int dmg)
        {
            if (dmg <= 0 || !IsQueen(u)) return dmg;
            var q = Players[u.OwnerPlayerIndex];
            return dmg;   // Carapace only gives +1 maximum HP now
        }

        void QueenEndPhase(PlayerState p)
        {
            p.QueenTempAttack = 0;
        }

        /// <summary>Curly Tail set aside by Strategic Retreat, waiting to come back at the start of his owner's next Draw phase.</summary>
        private readonly Dictionary<int, UnitInstance> _curlyTailRetreatUnit = new Dictionary<int, UnitInstance>();

        /// <summary>Strategic Retreat: at the start of your Draw phase, Curly Tail returns at 2 HP (2/2 since 0.8.22) to a War Party with 1 Warband.</summary>
        public const int CurlyReturnHp = 2;
        void CurlyTailRetreatReturn(PlayerState p)
        {
            if (p.Faction.Id != FactionId.CurlyTail || !p.CurlyTailSetAsideForRecruit) return;
            var wp = Board.Values.FirstOrDefault(t => t.Building != null && t.Building.Type == BuildingType.WarParty &&
                                                      t.Building.OwnerPlayerIndex == p.PlayerIndex && CanAddUnitToTile(t, p.PlayerIndex));
            if (wp == null) { Log("Strategic Retreat: Curly Tail waits, because no War Party has room for him."); return; }
            p.CurlyTailSetAsideForRecruit = false;
            if (_curlyTailRetreatUnit.TryGetValue(p.PlayerIndex, out var ct) && ct != null)
            {
                _curlyTailRetreatUnit.Remove(p.PlayerIndex);
                ct.CurrentHP = Mathf.Min(ct.MaxHP, CurlyReturnHp);
                wp.Units.Add(ct);
            }
            else foreach (var u in SpawnUnit(wp.Coord, "curly_tail", p, 1)) u.CurrentHP = Mathf.Min(u.MaxHP, CurlyReturnHp);
            SpawnUnit(wp.Coord, "warband", p, 1);
            Log($"Strategic Retreat: Curly Tail returned to the War Party at {wp.Coord} at {CurlyReturnHp} HP with 1 Warband.");
        }

        /// <summary>The Queen's Draw phase: every Ensnared she holds hatches into a Larvae (while Larvae are left).</summary>
        void QueenStartOfTurn(PlayerState p)
        {
            if (p.Faction.Id != FactionId.CarnivorousQueen) return;
            // Scaphism's Defense lasts until the start of her next turn
            if (p.QueenScaphismDefense != 0) { p.QueenScaphismDefense = 0; var qu = QueenUnit(p); if (qu != null) ApplyQueenStage(qu, p); }
            int n = 0;
            foreach (var t in Board.Values)
                foreach (var e in t.Units.Where(u => u.OwnerPlayerIndex == p.PlayerIndex && u.Definition.Id == "ensnared").ToList())
                {
                    if (UnitSupplyLeft(p, "larvae") <= 0) break;
                    t.Units.Remove(e);
                    SpawnUnit(t.Coord, "larvae", p, 1, ignoreStackingLimit: true);
                    n++;
                }
            if (n > 0) Log($"{p.DisplayName}'s {n} Ensnared turned into Larvae.");
        }

        /// <summary>The attacker frees every Ensnared on this tile that was once theirs: each turns back into the unit it was.</summary>
        int FreeEnsnared(HexTileState t, PlayerState attacker)
        {
            int n = 0;
            foreach (var e in t.Units.Where(u => u.Definition.Id == "ensnared" && u.EnsnaredFromSeat == attacker.PlayerIndex).ToList())
            {
                t.Units.Remove(e);
                string id = e.EnsnaredFromUnitId;
                var def = attacker.Faction.Units.FirstOrDefault(u => u.Id == id);
                if (def != null && UnitSupplyLeft(attacker, id) > 0 && CanAddUnitToTile(t, attacker.PlayerIndex)) SpawnUnit(t.Coord, id, attacker, 1);
                n++;
                Log($"{attacker.DisplayName} attacked the Ensnared at {t.Coord} and freed it: it is a {def?.Name ?? "unit"} again.");
            }
            if (n > 0) Announce("Ensnared freed", $"{attacker.DisplayName} attacked {n} Ensnared that used to be theirs at {t.Coord}. They turned back into {attacker.DisplayName}'s units.");
            return n;
        }

        /// <summary>An Ensnared that takes HP damage turns back into the unit it was, for the player it belonged to (if that
        /// unit is still in their supply). Returns false when it can't, and it is removed as usual.</summary>
        bool TurnEnsnaredBack(HexTileState t, UnitInstance e)
        {
            var was = Players[e.EnsnaredFromSeat];
            string id = e.EnsnaredFromUnitId;
            var def = was.Faction?.Units.FirstOrDefault(u => u.Id == id);
            if (def == null || UnitSupplyLeft(was, id) <= 0) return false;
            t.Units.Remove(e);
            // it needs room (6 per faction): if its old owner's units already fill the tile, it lands on the nearest tile with room
            var land = CanAddUnitToTile(t, was.PlayerIndex) ? t
                     : t.Coord.GetNeighbors().Where(n => Board.ContainsKey(n) && CanAddUnitToTile(Board[n], was.PlayerIndex)).Select(n => Board[n]).FirstOrDefault();
            if (land == null) { Log($"The Ensnared at {t.Coord} broke free, but {was.DisplayName}'s {def.Name} had no room nearby and went back to the supply."); return true; }
            SpawnUnit(land.Coord, id, was, 1, ignoreStackingLimit: true);
            Log($"The Ensnared at {t.Coord} took HP damage and broke free: it is {was.DisplayName}'s {def.Name} again" + (land != t ? $" (no room there, so it stepped to {land.Coord})." : "."));
            Announce("Ensnared broke free", $"HP damage broke the Ensnared at {t.Coord} free. It turned back into {was.DisplayName}'s {def.Name}.");
            return true;
        }

        /// <summary>Removes one enemy unit (it goes back to its owner's supply) and puts an Ensnared in its place.</summary>
        void Ensnare(PlayerState q, HexTileState t, UnitInstance victim)
        {
            var owner = Players[victim.OwnerPlayerIndex];
            t.Units.Remove(victim);
            foreach (var e in SpawnUnit(t.Coord, "ensnared", q, 1, ignoreStackingLimit: true))
            { e.EnsnaredFromUnitId = victim.Definition.Id; e.EnsnaredFromSeat = victim.OwnerPlayerIndex; }
            Log($"{q.DisplayName}'s Queen ensnared {owner.DisplayName}'s {victim.Definition.Name} at {t.Coord}.");
            if (EnsnareAuthority > 0) AwardAuthority(q.PlayerIndex, EnsnareAuthority, "Ensnare");
            QueenFed(q, new[] { victim }, true);
            OfferMembranousWings(q);
        }

        /// <summary>Membranous Wings: after the Queen attacks or Ensnares (not when she is attacked), spend 1 Voracity to fly up to 2 tiles.</summary>
        /// <summary>Membranous Wings gives at most this much Authority each turn.</summary>
        public const int WingsAuthorityPerTurn = 2;

        void OfferMembranousWings(PlayerState q)
        {
            if (q == null || !HasMutation(q, "mut_membranous_wings") || q.QueenVoracity < WingsCost) return;
            var u = QueenUnit(q);
            if (u == null) return;
            var from = FindUnitTile(u);
            var tiles = Board.Values.Where(t => t != from && HexCoord.Distance(t.Coord, from.Coord) <= 2 && CanAddUnitToTile(t, q.PlayerIndex))
                                    .Select(t => t.Coord).ToList();
            if (tiles.Count == 0) return;
            var c = NewChoice("queen_wings", q.PlayerIndex, "Membranous Wings",
                $"Spend {WingsCost} Voracity to fly the Queen up to 2 tiles? Click a green tile, or skip.");
            c.Tiles = tiles;
            c.CanSkip = true;
            c.SkipLabel = "Stay put";
        }

        /// <summary>Survival of the Fittest: move up a stage and draft a Mutation.</summary>
        void EvolveQueen(PlayerState p, string mutationId)
        {
            p.QueenStage = Mathf.Min(QueenTopStage, p.QueenStage + 1);
            // each Mutation can be drafted only once: a repeat id is ignored (no second bonus)
            if (!string.IsNullOrEmpty(mutationId) && p.QueenMutations.Contains(mutationId)) mutationId = null;
            if (!string.IsNullOrEmpty(mutationId)) p.QueenMutations.Add(mutationId);
            var u = QueenUnit(p);
            if (u != null)
            {
                ApplyQueenStage(u, p);
                if (mutationId == "mut_carapace") u.CurrentHP = Mathf.Min(u.MaxHP, u.CurrentHP + 1);
            }
            if (mutationId == "mut_carapace") AwardAuthority(p.PlayerIndex, 2, "Carapace drafted");
            GainVoracity(p, QueenVoracityPerEvolution, "she evolved");
            AwardAuthority(p.PlayerIndex, EvolveAuthority, "The Queen evolved");
            var mut = p.Faction.Equipment.FirstOrDefault(e => e.Id == mutationId);
            Log($"{p.DisplayName}'s Queen evolved to Stage {p.QueenStage}, {QueenStageNames[p.QueenStage]}" + (mut != null ? $", and drafted {mut.Name}." : "."));
            Announce($"The Queen evolves: Stage {p.QueenStage}, {QueenStageNames[p.QueenStage]}",
                $"{QueenStageAtk[p.QueenStage]}/{QueenStageDef[p.QueenStage]}/{QueenStageHp[p.QueenStage]}\n+{QueenVoracityPerEvolution} Voracity and +{EvolveAuthority} Authority" +
                (mut != null ? $"\n<b>{mut.Name}</b>: {mut.EffectText}" : ""));
        }

        /// <summary>Every different way to pay "any n resources" from what the player holds (Rotten never counts).</summary>
        static List<List<ResourceType>> AnyResourceCombos(PlayerState pl, int n)
        {
            var res = new List<List<ResourceType>>();
            ComboWalk(pl, n, 0, new List<ResourceType>(), res);
            return res;
        }

        static readonly ResourceType[] ComboKinds = { ResourceType.Wood, ResourceType.Stone, ResourceType.Gold, ResourceType.Charcoal };
        static void ComboWalk(PlayerState pl, int n, int from, List<ResourceType> cur, List<List<ResourceType>> res)
        {
            if (cur.Count == n) { res.Add(new List<ResourceType>(cur)); return; }
            for (int i = from; i < ComboKinds.Length; i++)
            {
                var k = ComboKinds[i];
                if (pl.ResourcePile.Count(r => r == k) <= cur.Count(r => r == k)) continue;
                cur.Add(k); ComboWalk(pl, n, i, cur, res); cur.RemoveAt(cur.Count - 1);
            }
        }

        static string ComboText(List<ResourceType> c) =>
            string.Join(" and ", c.GroupBy(r => r).Select(g => $"{g.Count()} {g.Key}"));

        void HealQueen(PlayerState p, int n)
        {
            var u = QueenUnit(p);
            if (u == null || n <= 0) return;
            u.CurrentHP = Mathf.Min(u.MaxHP, u.CurrentHP + n);
        }

        /// <summary>The Queen's abilities.</summary>
        private void AddQueen(List<AbilitySpec> L, PlayerState p, int me)
        {
            var queen = QueenUnit(p);
            Func<HexTileState> qTile = () => { var u = QueenUnit(p); return u == null ? null : FindUnitTile(u); };
            Func<string> needQueen = () => QueenUnit(p) == null ? "The Queen isn't on the board." : QueenUnit(p).Frozen ? "The Queen is frozen." : null;

            // ---- Draw phase ----
            if (p.QueenStage < QueenTopStage)
            {
                int need = QueenEvolveAt[p.QueenStage + 1];
                L.Add(new AbilitySpec
                {
                    Id = "evolve", Name = "Survival of the Fittest (evolve)", Phase = TurnPhase.DrawPhase, Target = AbilityTarget.None,
                    Summary = $"Once in your Draw phase, while the Queen is on the board and at {need} Feeding: evolve to Stage {p.QueenStage + 1} ({QueenStageNames[p.QueenStage + 1]}, " +
                              $"{QueenStageAtk[p.QueenStage + 1]}/{QueenStageDef[p.QueenStage + 1]}/{QueenStageHp[p.QueenStage + 1]}) and draft 1 Mutation. Damage stays.",
                    Check = pl => QueenUnit(pl) == null ? "The Queen must be on the board to evolve." :
                                  Uses("evolve") > 0 ? "You already evolved this Draw phase." :
                                  pl.QueenFeeding < need ? $"Needs {need} Feeding (you have {pl.QueenFeeding})." : null,
                    Choices = (pl, a, b) => pl.Faction.Equipment.Where(e => !pl.QueenMutations.Contains(e.Id))
                                               .Select(e => $"Draft {e.Name}: {e.EffectText}").ToList(),
                    Run = (pl, a, b, o) =>
                    {
                        var pool = pl.Faction.Equipment.Where(e => !pl.QueenMutations.Contains(e.Id)).ToList();
                        string id = pool.Count > 0 ? pool[Mathf.Clamp(o, 0, pool.Count - 1)].Id : null;
                        MarkUsed("evolve");
                        EvolveQueen(pl, id);
                        return true;
                    }
                });
            }

            L.Add(new AbilitySpec
            {
                Id = "swarm", Name = "Swarm (hatch an Egg)", Phase = TurnPhase.DrawPhase, Target = AbilityTarget.Tile,
                Summary = "Once per turn (twice with Thoracic Hinges), in your Draw phase: remove 1 of your Egg Tokens and place 1 Larvae where it was.",
                Prompt1 = "Click a tile with one of your Egg Tokens.",
                Check = pl => Uses("swarm") >= (HasMutation(pl, "mut_thoracic_hinges") ? 2 : 1) ? "You already used Swarm this turn." : UnitSupplyLeft(pl, "larvae") <= 0 ? "All 6 Larvae are on the board." : null,
                Legal1 = (pl, t) => t.Tokens.Any(k => k.Type == TokenType.Egg && k.OwnerPlayerIndex == me) && CanAddUnitToTile(t, me),
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    t.Tokens.Remove(t.Tokens.First(k => k.Type == TokenType.Egg && k.OwnerPlayerIndex == me));
                    SpawnUnit(a, "larvae", pl, 1);
                    MarkUsed("swarm");
                    Log($"{pl.DisplayName}'s Egg at {a} hatched into a Larvae (Swarm).");
                    return true;
                }
            });

            // Nesting: the Queen's base way to lay Eggs, until Thoracic Hinges is drafted (it replaces Nesting)
            if (!HasMutation(p, "mut_thoracic_hinges"))
            L.Add(new AbilitySpec
            {
                Id = "nesting", Name = "Nesting", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Once per turn in your Main phase: discard 1 relic card from your Hand to place an Egg Token on a Chrysalis tile.",
                Prompt1 = "Click one of your Chrysalis tiles.",
                Check = pl => Uses("nesting") > 0 ? "Already used this turn." : pl.RelicHand.Count == 0 ? "Needs a relic card in your Hand." :
                              TokenSupplyLeft(pl, TokenType.Egg) <= 0 ? "All 8 Egg Tokens are on the board." : null,
                Legal1 = (pl, t) => t.Building != null && t.Building.Type == BuildingType.Chrysalis && t.Building.OwnerPlayerIndex == me && CanPlaceTokenOn(t, TokenType.Egg),
                Choices = (pl, a, b) => pl.RelicHand.Select(r => $"Discard {r.Name}").ToList(),
                Run = (pl, a, b, o) =>
                {
                    var card = pl.RelicHand[Mathf.Clamp(o, 0, pl.RelicHand.Count - 1)];
                    pl.RelicHand.Remove(card);
                    RelicDiscardPile.Add(card);
                    PlaceToken(a, TokenType.Egg, pl);
                    MarkUsed("nesting");
                    Log($"{pl.DisplayName} discarded a relic card to lay an Egg Token at {a} (Nesting).");
                    return true;
                }
            });

            // Thoracic Hinges (mutation, replaces Nesting once drafted): pay any 1 resource to lay 1 Egg Token on the Queen's own
            // tile, once per turn in the Draw or the Excavation phase (and Swarm hatches a second Egg each turn, above)
            if (HasMutation(p, "mut_thoracic_hinges"))
            L.Add(new AbilitySpec
            {
                Id = "hinges_egg", Name = "Thoracic Hinges (lay an Egg)", Phase = TurnPhase.DrawPhase, Phase2 = TurnPhase.ExcavationPhase, Target = AbilityTarget.None,
                Summary = $"Once per turn, in your Draw or Excavation phase: discard any {HingesCost} resource to place 1 Egg Token on the Queen's tile.",
                Check = pl => needQueen() ?? (Uses("hinges_egg") > 0 ? "Already used this turn." :
                              pl.SpendableCount < HingesCost ? $"Needs {HingesCost} resource." :
                              TokenSupplyLeft(pl, TokenType.Egg) <= 0 ? "All 8 Egg Tokens are on the board." :
                              !CanPlaceTokenOn(qTile(), TokenType.Egg) ? "The Queen's tile can't take another token." : null),
                Choices = (pl, a, b) => AnyResourceCombos(pl, HingesCost).Select(c => "Discard " + ComboText(c)).ToList(),
                Run = (pl, a, b, o) =>
                {
                    var t = qTile();
                    var combos = AnyResourceCombos(pl, HingesCost);
                    if (t == null || combos.Count == 0 || !CanPlaceTokenOn(t, TokenType.Egg)) return false;
                    foreach (var r in combos[Mathf.Clamp(o, 0, combos.Count - 1)]) RemoveResources(pl, r, 1);
                    PlaceToken(t.Coord, TokenType.Egg, pl);
                    MarkUsed("hinges_egg");
                    Log($"{pl.DisplayName}'s Queen laid an Egg Token on her own tile at {t.Coord} (Thoracic Hinges).");
                    return true;
                }
            });

            // Pupate (mutation): once per Excavation phase, discard any 2 resources to place 1 Chrysalis on a legal tile
            if (HasMutation(p, "mut_fervor"))
                L.Add(new AbilitySpec
                {
                    Id = "fervor", Name = "Pupate (place a Chrysalis)", Phase = TurnPhase.ExcavationPhase, Target = AbilityTarget.Tile,
                    Summary = $"Once per Excavation phase: discard any {FervorCost} resources to place 1 Chrysalis on a legal tile (a forest tile at least 2 tiles from every enemy unit).",
                    Prompt1 = "Click a forest tile for the Chrysalis.",
                    Check = pl => Uses("fervor") > 0 ? "Already used this Excavation phase." : pl.SpendableCount < FervorCost ? $"Needs {FervorCost} resources." :
                                  BuildingSupplyLeft(pl, BuildingType.Chrysalis) <= 0 ? "All your Chrysalises are on the board." :
                                  !Board.Values.Any(t => IsLegalBuildingTile(pl, t, out _)) ? "No tile can take a Chrysalis right now." : null,
                    Legal1 = (pl, t) => IsLegalBuildingTile(pl, t, out _),
                    Choices = (pl, a, b) => AnyResourceCombos(pl, FervorCost).Select(c => "Discard " + ComboText(c)).ToList(),
                    Run = (pl, a, b, o) =>
                    {
                        var combos = AnyResourceCombos(pl, FervorCost);
                        if (combos.Count == 0 || !IsLegalBuildingTile(pl, Board[a], out _)) return false;
                        foreach (var r in combos[Mathf.Clamp(o, 0, combos.Count - 1)]) RemoveResources(pl, r, 1);
                        PlaceBuilding(a, BuildingType.Chrysalis, pl);
                        MarkUsed("fervor");
                        Log($"{pl.DisplayName} placed a Chrysalis at {a} (Pupate).");
                        return true;
                    }
                });

            // Mend the Chrysalis: 1 resource heals a Chrysalis 1 HP (Excavation phase, as often as you pay)
            Func<UnitInstance, bool> hurtChrysalis = u => u.OwnerPlayerIndex == me && u.Definition.Id == "chrysalis" && u.CurrentHP < u.MaxHP;
            L.Add(new AbilitySpec
            {
                Id = "mend_chrysalis", Name = "Mend a Chrysalis", Phase = TurnPhase.ExcavationPhase, Target = AbilityTarget.Tile,
                Summary = "In your Excavation phase: pay any 1 resource to repair one of your damaged Chrysalises by 1 HP (as often as you can pay).",
                Prompt1 = "Click a damaged Chrysalis.",
                Check = pl => pl.SpendableCount < 1 ? "Needs 1 resource." : AllUnits.Any(hurtChrysalis) ? null : "None of your Chrysalises is damaged.",
                Legal1 = (pl, t) => t.Units.Any(hurtChrysalis),
                Choices = (pl, a, b) => new[] { ResourceType.Wood, ResourceType.Stone, ResourceType.Gold }.Where(r => pl.ResourcePile.Contains(r)).Select(r => $"Pay 1 {r}").ToList(),
                Run = (pl, a, b, o) =>
                {
                    var c = Board[a].Units.FirstOrDefault(hurtChrysalis);
                    var kinds = new[] { ResourceType.Wood, ResourceType.Stone, ResourceType.Gold }.Where(r => pl.ResourcePile.Contains(r)).ToList();
                    if (c == null || kinds.Count == 0) return false;
                    RemoveResources(pl, kinds[Mathf.Clamp(o, 0, kinds.Count - 1)], 1);
                    c.CurrentHP = Mathf.Min(c.MaxHP, c.CurrentHP + 1);
                    Log($"{pl.DisplayName} mended the Chrysalis at {a} ({c.CurrentHP}/{c.MaxHP} HP).");
                    return true;
                }
            });

            // ---- Main phase ----
            L.Add(new AbilitySpec
            {
                Id = "ensnare", Name = "Ensnare", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = (HasMutation(p, "mut_abdomen") ? (Uses("abdomen_free") == 0 ? "Abdomen: no limit, and this first one is free" : "Abdomen: no limit; 1 Main phase action") : "Once per turn, 1 Main phase action") +
                          $" and {EnsnareCost} Voracity: remove 1 basic enemy unit on the Queen's tile (it returns to its owner's supply) and put an Ensnared in its place. Gain 1 Feeding.",
                Check = pl =>
                {
                    var why = needQueen(); if (why != null) return why;
                    if (!HasMutation(pl, "mut_abdomen") && Uses("ensnare") > 0) return "Ensnare is once per turn (the Abdomen mutation lifts the limit).";
                    if (pl.QueenVoracity < EnsnareCost) return $"Needs {EnsnareCost} Voracity.";
                    if (!(HasMutation(pl, "mut_abdomen") && Uses("abdomen_free") == 0) && MainPhaseActionsRemaining <= 0) return "You have no Main phase actions left.";
                    if (UnitSupplyLeft(pl, "ensnared") <= 0) return "All 8 Ensnared pieces are on the board.";
                    if (qTile().Units.Count(u => u.OwnerPlayerIndex == me) >= MaxUnitsPerFactionPerTile) return $"You already have {MaxUnitsPerFactionPerTile} units on this tile, so there's no room for an Ensnared.";
                    if (!qTile().Units.Any(u => u.OwnerPlayerIndex != me && !u.Definition.IsSpecialUnit && !IsRooted(u)))
                        return "No basic enemy unit is on the Queen's tile.";
                    return null;
                },
                Choices = (pl, a, b) =>
                {
                    var t = qTile();
                    if (t == null) return new List<string>();
                    return t.Units.Where(u => u.OwnerPlayerIndex != me && !u.Definition.IsSpecialUnit && !IsRooted(u))
                                  .Select(u => $"{Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name}").Distinct().ToList();
                },
                Run = (pl, a, b, o) =>
                {
                    var t = qTile();
                    var groups = t.Units.Where(u => u.OwnerPlayerIndex != me && !u.Definition.IsSpecialUnit && !IsRooted(u))
                                        .GroupBy(u => $"{Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name}").ToList();
                    if (groups.Count == 0) return false;
                    var victim = groups[Mathf.Clamp(o, 0, groups.Count - 1)].First();
                    pl.QueenVoracity -= EnsnareCost;
                    MarkUsed("ensnare");
                    if (HasMutation(pl, "mut_abdomen") && Uses("abdomen_free") == 0) MarkUsed("abdomen_free");
                    else MainPhaseActionsRemaining--;
                    Ensnare(pl, t, victim);
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "verdant_voracity", Name = "Verdant Voracity", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = $"Once per turn, spend {VerdantCost} Voracity: move the Queen to any tile with one of your Larvae, without using an action. That Larvae is removed (she takes its place).",
                Prompt1 = "Click a tile with one of your Larvae.",
                Check = pl => needQueen() ?? (Uses("verdant_voracity") > 0 ? "Already used this turn." : pl.QueenVoracity < VerdantCost ? $"Needs {VerdantCost} Voracity." : null),
                Legal1 = (pl, t) => t != qTile() && Has(t, pl, "larvae"),
                Run = (pl, a, b, o) =>
                {
                    var from = qTile();
                    var to = Board[a];
                    var larva = to.Units.FirstOrDefault(x => x.OwnerPlayerIndex == me && x.Definition.Id == "larvae");
                    if (larva == null) return false;
                    to.Units.Remove(larva);
                    pl.QueenVoracity -= VerdantCost;
                    MarkUsed("verdant_voracity");
                    RelocateUnits(from, to, new List<UnitInstance> { QueenUnit(pl) });
                    Log($"{pl.DisplayName}'s Queen crept through the undergrowth to {a} and took the place of a Larvae (Verdant Voracity).");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "law_of_nature", Name = "Law of Nature", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = "Once per turn: remove 1 of your Larvae on the Queen's tile. She heals 1 HP and gains 1 Feeding and 2 Voracity.",
                Check = pl => needQueen() ?? (Uses("law_of_nature") > 0 ? "Already used this turn." :
                              !Has(qTile(), pl, "larvae") ? "No Larvae on the Queen's tile." : null),
                Choices = (pl, a, b) =>
                {
                    var o = new List<string>();
                    var t = qTile(); if (t == null) return o;
                    foreach (var food in LawFoods)
                        if (Has(t, pl, food))
                            o.Add("Consume a Larvae: heal 1 HP, gain 1 Feeding and 1 Voracity");
                    return o;
                },
                Run = (pl, a, b, o) =>
                {
                    var t = qTile();
                    var foods = LawFoods.Where(f => Has(t, pl, f)).ToList();
                    if (foods.Count == 0) return false;
                    string food = foods[Mathf.Clamp(o, 0, foods.Count - 1)];
                    var u = t.Units.First(x => x.OwnerPlayerIndex == me && x.Definition.Id == food);
                    MarkUsed("law_of_nature");
                    t.Units.Remove(u);
                    if (food == "chrysalis" && t.Building != null && t.Building.Type == BuildingType.Chrysalis) t.Building = null;
                    HealQueen(pl, 1);
                    pl.QueenFeeding = Mathf.Min(QueenFeedingMax, pl.QueenFeeding + 1);
                    GainVoracity(pl, 2, "Law of Nature");
                    Log($"{pl.DisplayName}'s Queen consumed her own {u.Definition.Name} (Law of Nature): healed 1 HP, Feeding {pl.QueenFeeding}/{QueenFeedingMax}.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "darwinism", Name = "Darwinism (return the Queen)", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "If the Queen isn't on the board: remove 1 Egg Token and 1 Larvae to place her on a Chrysalis tile at her current Stage, Mutations and Feeding, with half her maximum HP (rounded up).",
                Prompt1 = "Click one of your Chrysalis tiles.",
                Check = pl => QueenUnit(pl) != null ? "The Queen is on the board." :
                              !Board.Values.Any(t => t.Tokens.Any(k => k.Type == TokenType.Egg && k.OwnerPlayerIndex == me)) ? "Needs an Egg Token on the board." :
                              !OnBoard(pl, "larvae") ? "Needs a Larvae on the board." : null,
                Legal1 = (pl, t) => t.Building != null && t.Building.Type == BuildingType.Chrysalis && t.Building.OwnerPlayerIndex == me && CanAddUnitToTile(t, me),
                Run = (pl, a, b, o) =>
                {
                    var eggTile = Board.Values.First(t => t.Tokens.Any(k => k.Type == TokenType.Egg && k.OwnerPlayerIndex == me));
                    eggTile.Tokens.Remove(eggTile.Tokens.First(k => k.Type == TokenType.Egg && k.OwnerPlayerIndex == me));
                    var lt = Board.Values.First(t => t.Units.Any(u => u.OwnerPlayerIndex == me && u.Definition.Id == "larvae"));
                    lt.Units.Remove(lt.Units.First(u => u.OwnerPlayerIndex == me && u.Definition.Id == "larvae"));
                    var q = SpawnUnit(a, "carnivorous_queen", pl, 1, ignoreStackingLimit: true).FirstOrDefault();
                    if (q == null) return false;
                    ApplyQueenStage(q, pl, keepDamage: false);
                    q.CurrentHP = (q.MaxHP + 1) / 2;
                    Log($"{pl.DisplayName}'s Queen emerged from the Chrysalis at {a} (Darwinism), Stage {pl.QueenStage} at {q.CurrentHP}/{q.MaxHP} HP.");
                    return true;
                }
            });

            if (HasMutation(p, "mut_scaphism"))
                L.Add(new AbilitySpec
                {
                    Id = "scaphism", Name = "Scaphism", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                    Summary = "Free, once per turn: with the Queen on a tile with your Ensnared or Larvae, remove 1 of them there. The Queen gains 2 Voracity and you gain 1 Authority.",
                    Prompt1 = "Click the Queen's tile (it needs your Ensnared or Larvae).",
                    Check = pl => needQueen() ?? (Uses("scaphism") > 0 ? "Already used Scaphism this turn." : !Board.Values.Any(t => t.Units.Any(IsQueen) && t.Units.Any(x => x.OwnerPlayerIndex == me) && (Has(t, pl, "ensnared") || Has(t, pl, "larvae")))
                                  ? "The Queen must be on a tile with your Ensnared or Larvae." : null),
                    Legal1 = (pl, t) => t.Units.Any(x => x.OwnerPlayerIndex == me && IsQueen(x)) && (Has(t, pl, "ensnared") || Has(t, pl, "larvae")),
                    Choices = (pl, a2, b2) =>
                    {
                        var o = new List<string>();
                        if (!Board.TryGetValue(a2, out var t)) return o;
                        if (Has(t, pl, "ensnared")) o.Add("Remove an Ensnared");
                        if (Has(t, pl, "larvae")) o.Add("Remove a Larvae");
                        return o;
                    },
                    Run = (pl, a2, b2, o) =>
                    {
                        var t = Board[a2];
                        var kinds = new List<string>();
                        if (Has(t, pl, "ensnared")) kinds.Add("ensnared");
                        if (Has(t, pl, "larvae")) kinds.Add("larvae");
                        if (kinds.Count == 0) return false;
                        string kind = kinds[Mathf.Clamp(o, 0, kinds.Count - 1)];
                        var u = t.Units.First(x => x.OwnerPlayerIndex == me && x.Definition.Id == kind);
                        t.Units.Remove(u);   // free: no Main phase action
                        MarkUsed("scaphism");
                        GainVoracity(pl, 2, "Scaphism");
                        AwardAuthority(me, 1, "Scaphism");
                        Log($"{pl.DisplayName}'s Queen fed on an {u.Definition.Name} at {a2} (Scaphism): +2 Voracity and 1 Authority.");
                        return true;
                    }
                });
        }

        /// <summary>Choices the Queen opens. Returns true when handled.</summary>
        bool ResolveQueenChoice(PendingChoiceState c, PlayerState p, int option, HexCoord tile, bool skip)
        {
            if (c.Kind == "ensnared_battle")
            {
                if (skip || option < 0) { Log($"{p.DisplayName} called off the battle at {c.Coord}."); return true; }
                _ensnaredBattleMode = option == 0 ? 1 : 2;
                TryBattleOnTile(c.Coord, c.Number, c.UnitIds.Count > 0 && c.UnitIds[0] == "1");
                _ensnaredBattleMode = 0;
                return true;
            }
            if (c.Kind != "queen_wings") return false;
            if (!skip && p.QueenVoracity >= WingsCost)
            {
                var u = QueenUnit(p);
                if (u != null)
                {
                    p.QueenVoracity -= WingsCost;
                    RelocateUnits(FindUnitTile(u), Board[tile], new List<UnitInstance> { u }, TravelKind.Leap);
                    Log($"{p.DisplayName}'s Queen flew to {tile} (Membranous Wings).");
                    // at most 2 Authority from Membranous Wings each turn
                    if (Uses("wings_auth:" + p.PlayerIndex) < WingsAuthorityPerTurn) { MarkUsed("wings_auth:" + p.PlayerIndex); AwardAuthority(p.PlayerIndex, 1, "Membranous Wings"); }
                }
            }
            return true;
        }
    }
}
