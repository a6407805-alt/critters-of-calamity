using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    /// <summary>
    /// Part 17 Faction 10: The Carnivorous Queen. A lone predator with a Rage meter (spent on her abilities) and a
    /// Feeding meter (her evolution through four stages, each with a drafted Mutation). The Chrysalis is a building and
    /// a 0/2/2 unit on the same tile; Ensnare exiles enemy units for good and leaves an Ensnared in their place.
    /// </summary>
    public partial class CrittersGameEngine
    {
        public const int QueenRageMax = 15;
        public const int QueenFeedingMax = 7;
        public static readonly int[] QueenEvolveAt = { 0, 0, 2, 4, 7 };          // Feeding needed to reach Stage 2, 3, 4
        public static readonly string[] QueenStageNames = { "", "Lurker", "Stalker", "Cryptid Nightmare", "Apex Predator" };
        static readonly int[] QueenStageAtk = { 0, 2, 3, 4, 5 };
        static readonly int[] QueenStageDef = { 0, 1, 1, 2, 2 };
        static readonly int[] QueenStageHp = { 0, 3, 3, 4, 5 };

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
            int s = Mathf.Clamp(p.QueenStage, 1, 4);
            q.BonusAttack = QueenStageAtk[s] - q.Definition.BaseAttack;
            q.BonusDefense = QueenStageDef[s] - q.Definition.BaseDefense;
            q.MaxHP = QueenStageHp[s] + (HasMutation(p, "mut_carapace") ? 1 : 0);
            q.CurrentHP = keepDamage ? Mathf.Clamp(q.MaxHP - damage, 1, q.MaxHP) : q.MaxHP;
            q.EquippedItems = p.Faction.Equipment.Where(e => p.QueenMutations.Contains(e.Id)).ToList();
        }

        void GainRage(PlayerState q, int n, string why)
        {
            if (q == null || n <= 0) return;
            int before = q.QueenRage;
            q.QueenRage = Mathf.Min(QueenRageMax, q.QueenRage + n);
            if (q.QueenRage != before) Log($"{q.DisplayName}'s Rage +{q.QueenRage - before} ({why}): {q.QueenRage}/{QueenRageMax}.");
        }

        /// <summary>Rage for the Queen when another player places a building, token or faction tile (not during setup).</summary>
        void RageOnEnemyPlacement(int ownerSeat, string what)
        {
            if (IsPreGame) return;
            var q = QueenPlayer;
            if (q == null || ownerSeat < 0 || ownerSeat == q.PlayerIndex) return;
            GainRage(q, 1, $"{Players[ownerSeat].DisplayName} placed {what}");
        }

        /// <summary>Rage for the Queen when another player unearths, assembles or recruits.</summary>
        void RageOnEnemyAction(PlayerState actor, string what)
        {
            var q = QueenPlayer;
            if (q == null || actor == null || actor.PlayerIndex == q.PlayerIndex) return;
            GainRage(q, 1, $"{actor.DisplayName} {what}");
        }

        /// <summary>Feeding, Rage and Serrated Claws when the Queen removes or ensnares enemy units.</summary>
        void QueenFed(PlayerState q, IEnumerable<UnitInstance> victims, bool ensnared)
        {
            foreach (var v in victims)
            {
                if (v.OwnerPlayerIndex == q.PlayerIndex) continue;
                int feed = v.Definition.IsSpecialUnit ? 2 : 1;
                q.QueenFeeding = Mathf.Min(QueenFeedingMax, q.QueenFeeding + feed);
                GainRage(q, 1, ensnared ? "the Queen ensnared a unit" : "the Queen removed a unit");
                Log($"{q.DisplayName}'s Feeding +{feed}: {q.QueenFeeding}/{QueenFeedingMax}.");
                if (!ensnared && HasMutation(q, "mut_serrated_claws"))
                {
                    q.QueenTempAttack += 2;
                    FreeMoveActions++;
                    AwardAuthority(q.PlayerIndex, 1, "Serrated Claws");
                    Log("Serrated Claws: the Queen gains +2 Attack until the End phase and 1 free Move action.");
                }
            }
        }

        /// <summary>Called after a battle's damage: credit the Queen with the units her side removed while she fought.</summary>
        void QueenBattleRemovals(PlayerState side, List<UnitInstance> sideUnits, List<UnitInstance> enemyLosses)
        {
            if (side.Faction.Id != FactionId.CarnivorousQueen || enemyLosses.Count == 0) return;
            if (!sideUnits.Any(IsQueen)) return;
            QueenFed(side, enemyLosses, false);
        }

        /// <summary>Hidden ends when 5 or more enemy units stand on her tile.</summary>
        void UpdateQueenHidden()
        {
            var q = QueenPlayer;
            if (q == null || !q.QueenHidden) return;
            var u = QueenUnit(q);
            if (u == null) { q.QueenHidden = false; return; }
            var t = FindUnitTile(u);
            if (t != null && t.Units.Count(x => x.OwnerPlayerIndex != q.PlayerIndex) >= 5)
            {
                q.QueenHidden = false;
                Log("The Queen is no longer Hidden: 5 or more enemy units are on her tile.");
            }
        }

        /// <summary>Whether a unit is the Hidden Queen (she sits out battles).</summary>
        bool IsHiddenQueen(UnitInstance u) => IsQueen(u) && Players[u.OwnerPlayerIndex].QueenHidden;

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
            if (!HasMutation(q, "mut_carapace") || q.QueenCarapaceUsed) return dmg;
            q.QueenCarapaceUsed = true;
            Log("Carapace prevented 1 HP of damage to the Queen.");
            return dmg - 1;
        }

        void QueenEndPhase(PlayerState p)
        {
            if (p.QueenHidden && QueenUnit(p) != null) AwardAuthority(p.PlayerIndex, 1, "Watching From The Dark");
            p.QueenTempAttack = 0;
        }

        /// <summary>Exiles one enemy unit (gone from the game and its supply) and puts an Ensnared in its place.</summary>
        void Ensnare(PlayerState q, HexTileState t, UnitInstance victim)
        {
            var owner = Players[victim.OwnerPlayerIndex];
            t.Units.Remove(victim);
            owner.ExiledUnits.TryGetValue(victim.Definition.Id, out int n);
            owner.ExiledUnits[victim.Definition.Id] = n + 1;
            SpawnUnit(t.Coord, "ensnared", q, 1, ignoreStackingLimit: true);
            Log($"{q.DisplayName}'s Queen ensnared {owner.DisplayName}'s {victim.Definition.Name} at {t.Coord}. It is exiled from the game.");
            AwardAuthority(q.PlayerIndex, 1, "Ensnare");
            QueenFed(q, new[] { victim }, true);
            OfferMembranousWings(q);
        }

        /// <summary>Membranous Wings: after the Queen battles or Ensnares, spend 2 Rage to fly up to 2 tiles and hide.</summary>
        void OfferMembranousWings(PlayerState q)
        {
            if (q == null || !HasMutation(q, "mut_membranous_wings") || q.QueenRage < 2) return;
            var u = QueenUnit(q);
            if (u == null) return;
            var from = FindUnitTile(u);
            var tiles = Board.Values.Where(t => t != from && HexCoord.Distance(t.Coord, from.Coord) <= 2 && CanAddUnitToTile(t, q.PlayerIndex))
                                    .Select(t => t.Coord).ToList();
            if (tiles.Count == 0) return;
            var c = NewChoice("queen_wings", q.PlayerIndex, "Membranous Wings",
                "Spend 2 Rage to fly the Queen up to 2 tiles and become Hidden? Click a green tile, or skip.");
            c.Tiles = tiles;
            c.CanSkip = true;
            c.SkipLabel = "Stay put";
        }

        /// <summary>Survival of the Fittest: move up a stage and draft a Mutation.</summary>
        void EvolveQueen(PlayerState p, string mutationId)
        {
            p.QueenStage = Mathf.Min(4, p.QueenStage + 1);
            if (!string.IsNullOrEmpty(mutationId) && !p.QueenMutations.Contains(mutationId)) p.QueenMutations.Add(mutationId);
            var u = QueenUnit(p);
            if (u != null)
            {
                ApplyQueenStage(u, p);
                if (mutationId == "mut_carapace") u.CurrentHP = Mathf.Min(u.MaxHP, u.CurrentHP + 1);
            }
            var mut = p.Faction.Equipment.FirstOrDefault(e => e.Id == mutationId);
            Log($"{p.DisplayName}'s Queen evolved to Stage {p.QueenStage}, {QueenStageNames[p.QueenStage]}" + (mut != null ? $", and drafted {mut.Name}." : "."));
            Announce($"The Queen evolves: Stage {p.QueenStage}, {QueenStageNames[p.QueenStage]}",
                $"{QueenStageAtk[p.QueenStage]}/{QueenStageDef[p.QueenStage]}/{QueenStageHp[p.QueenStage]}" +
                (mut != null ? $"\n<b>{mut.Name}</b>: {mut.EffectText}" : ""));
        }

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
            if (p.QueenStage < 4)
            {
                int need = QueenEvolveAt[p.QueenStage + 1];
                L.Add(new AbilitySpec
                {
                    Id = "evolve", Name = "Survival of the Fittest (evolve)", Phase = TurnPhase.DrawPhase, Target = AbilityTarget.None,
                    Summary = $"Once in your Draw phase, at {need} Feeding: evolve to Stage {p.QueenStage + 1} ({QueenStageNames[p.QueenStage + 1]}, " +
                              $"{QueenStageAtk[p.QueenStage + 1]}/{QueenStageDef[p.QueenStage + 1]}/{QueenStageHp[p.QueenStage + 1]}) and draft 1 Mutation. Damage stays.",
                    Check = pl => Uses("evolve") > 0 ? "You already evolved this Draw phase." :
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
                Summary = "In your Draw phase, as often as you like: remove 1 of your Egg Tokens and place 1 Larvae where it was.",
                Prompt1 = "Click a tile with one of your Egg Tokens.",
                Check = pl => UnitSupplyLeft(pl, "larvae") <= 0 ? "All 6 Larvae are on the board." : null,
                Legal1 = (pl, t) => t.Tokens.Any(k => k.Type == TokenType.Egg && k.OwnerPlayerIndex == me) && CanAddUnitToTile(t, me),
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    t.Tokens.Remove(t.Tokens.First(k => k.Type == TokenType.Egg && k.OwnerPlayerIndex == me));
                    SpawnUnit(a, "larvae", pl, 1);
                    Log($"{pl.DisplayName}'s Egg at {a} hatched into a Larvae (Swarm).");
                    return true;
                }
            });

            if (HasMutation(p, "mut_thoracic_hinges"))
                L.Add(new AbilitySpec
                {
                    Id = "swarm_eggs", Name = "Swarm: lay 2 Eggs (Thoracic Hinges)", Phase = TurnPhase.DrawPhase, Target = AbilityTarget.Tile,
                    Summary = "Once in your Draw phase: discard 2 relic cards from your Hand to place 2 Egg Tokens on Chrysalis tiles (the second goes on another Chrysalis if this one is full).",
                    Prompt1 = "Click one of your Chrysalis tiles.",
                    Check = pl => Uses("swarm_eggs") > 0 ? "Already used this Draw phase." : pl.RelicHand.Count < 2 ? "Needs 2 relic cards in your Hand." :
                                  TokenSupplyLeft(pl, TokenType.Egg) <= 0 ? "All 8 Egg Tokens are on the board." : null,
                    Legal1 = (pl, t) => t.Building != null && t.Building.Type == BuildingType.Chrysalis && t.Building.OwnerPlayerIndex == me && CanPlaceTokenOn(t, TokenType.Egg),
                    Choices = (pl, a, b) =>
                    {
                        var o = new List<string>();
                        for (int i = 0; i < pl.RelicHand.Count; i++)
                            for (int j = i + 1; j < pl.RelicHand.Count; j++) o.Add($"Discard {pl.RelicHand[i].Name} and {pl.RelicHand[j].Name}");
                        return o;
                    },
                    Run = (pl, a, b, o) =>
                    {
                        int k = 0, ii = 0, jj = 1;
                        for (int i = 0; i < pl.RelicHand.Count; i++)
                            for (int j = i + 1; j < pl.RelicHand.Count; j++) { if (k == o) { ii = i; jj = j; } k++; }
                        var c2 = pl.RelicHand[jj]; var c1 = pl.RelicHand[ii];
                        pl.RelicHand.Remove(c2); pl.RelicHand.Remove(c1);
                        RelicDiscardPile.Add(c1); RelicDiscardPile.Add(c2);
                        int placed = 0;
                        var spots = new List<HexTileState> { Board[a] };
                        spots.AddRange(Board.Values.Where(t => !t.Coord.Equals(a) && t.Building != null && t.Building.Type == BuildingType.Chrysalis && t.Building.OwnerPlayerIndex == me));
                        foreach (var t in spots)
                            while (placed < 2 && TokenSupplyLeft(pl, TokenType.Egg) > 0 && CanPlaceTokenOn(t, TokenType.Egg)) { PlaceToken(t.Coord, TokenType.Egg, pl); placed++; }
                        MarkUsed("swarm_eggs");
                        Log($"{pl.DisplayName} discarded 2 relic cards to lay {placed} Egg Token(s) (Thoracic Hinges).");
                        return true;
                    }
                });

            // ---- Main phase ----
            L.Add(new AbilitySpec
            {
                Id = "hidden", Name = "Hidden Amongst the Trees", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = "Once per Main phase, spend 2 Rage: the Queen becomes Hidden. Hidden, she sits out battles and her movement can't be restricted. It ends when she attacks or 5+ enemy units are on her tile.",
                Check = pl => needQueen() ?? (pl.QueenHidden ? "The Queen is already Hidden." : Uses("hidden") > 0 ? "Already used this Main phase." :
                              pl.QueenRage < 2 ? "Needs 2 Rage." :
                              qTile().Units.Count(u => u.OwnerPlayerIndex != me) >= 5 ? "There are 5 or more enemy units on her tile." : null),
                Run = (pl, a, b, o) =>
                {
                    pl.QueenRage -= 2;
                    pl.QueenHidden = true;
                    MarkUsed("hidden");
                    Log($"{pl.DisplayName}'s Queen vanished into the trees (Hidden).");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "ensnare", Name = "Ensnare", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = (HasMutation(p, "mut_abdomen") ? "Free action (Abdomen)" : "1 Main phase action") +
                          " and 3 Rage: exile 1 basic enemy unit on the Queen's tile for good and put an Ensnared in its place. Gain 1 Authority and 1 Feeding.",
                Check = pl =>
                {
                    var why = needQueen(); if (why != null) return why;
                    if (pl.QueenRage < 3) return "Needs 3 Rage.";
                    if (!HasMutation(pl, "mut_abdomen") && MainPhaseActionsRemaining <= 0) return "You have no Main phase actions left.";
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
                    pl.QueenRage -= 3;
                    if (!HasMutation(pl, "mut_abdomen")) MainPhaseActionsRemaining--;
                    Ensnare(pl, t, victim);
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "verdant_voracity", Name = "Verdant Voracity", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Once per turn, spend 3 Rage: move the Queen to any tile with your Chrysalis or a Larvae, without using an action.",
                Prompt1 = "Click a tile with your Chrysalis or a Larvae.",
                Check = pl => needQueen() ?? (Uses("verdant_voracity") > 0 ? "Already used this turn." : pl.QueenRage < 3 ? "Needs 3 Rage." : null),
                Legal1 = (pl, t) => t != qTile() && (Has(t, pl, "chrysalis") || Has(t, pl, "larvae")) && CanAddUnitToTile(t, me),
                Run = (pl, a, b, o) =>
                {
                    var from = qTile();
                    pl.QueenRage -= 3;
                    MarkUsed("verdant_voracity");
                    RelocateUnits(from, Board[a], new List<UnitInstance> { QueenUnit(pl) });
                    Log($"{pl.DisplayName}'s Queen crept through the undergrowth to {a} (Verdant Voracity).");
                    UpdateQueenHidden();
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "law_of_nature", Name = "Law of Nature", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = "Once per turn, spend 2 Rage: remove 1 of your Chrysalis or Larvae on the Queen's tile and heal her 1 HP, give her +1 Attack until your End phase, or gain 1 Authority.",
                Check = pl => needQueen() ?? (Uses("law_of_nature") > 0 ? "Already used this turn." : pl.QueenRage < 2 ? "Needs 2 Rage." :
                              !Has(qTile(), pl, "larvae") && !Has(qTile(), pl, "chrysalis") ? "No Chrysalis or Larvae on the Queen's tile." : null),
                Choices = (pl, a, b) =>
                {
                    var o = new List<string>();
                    var t = qTile(); if (t == null) return o;
                    foreach (var food in new[] { "larvae", "chrysalis" })
                        if (Has(t, pl, food))
                            foreach (var eff in new[] { "heal the Queen 1 HP", "+1 Attack until your End phase", "gain 1 Authority" })
                                o.Add($"Consume a {(food == "larvae" ? "Larvae" : "Chrysalis")}: {eff}");
                    return o;
                },
                Run = (pl, a, b, o) =>
                {
                    var t = qTile();
                    var foods = new[] { "larvae", "chrysalis" }.Where(f => Has(t, pl, f)).ToList();
                    if (foods.Count == 0) return false;
                    int pick = Mathf.Clamp(o, 0, foods.Count * 3 - 1);
                    string food = foods[pick / 3];
                    int eff = pick % 3;
                    var u = t.Units.First(x => x.OwnerPlayerIndex == me && x.Definition.Id == food);
                    pl.QueenRage -= 2;
                    MarkUsed("law_of_nature");
                    t.Units.Remove(u);
                    if (food == "chrysalis" && t.Building != null && t.Building.Type == BuildingType.Chrysalis) t.Building = null;
                    if (food == "larvae") GainRage(pl, 1, "one of your Larvae was removed");
                    if (eff == 0) HealQueen(pl, 1);
                    else if (eff == 1) pl.QueenTempAttack += 1;
                    else AwardAuthority(me, 1, "Law of Nature");
                    Log($"{pl.DisplayName}'s Queen consumed her own {u.Definition.Name} (Law of Nature).");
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
                    pl.QueenHidden = false;
                    Log($"{pl.DisplayName}'s Queen emerged from the Chrysalis at {a} (Darwinism), Stage {pl.QueenStage} at {q.CurrentHP}/{q.MaxHP} HP.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "nesting", Name = "Nesting", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "In your Main phase: discard 1 relic card from your Hand to place an Egg Token on a Chrysalis tile.",
                Prompt1 = "Click one of your Chrysalis tiles.",
                Check = pl => pl.RelicHand.Count == 0 ? "Needs a relic card in your Hand." :
                              TokenSupplyLeft(pl, TokenType.Egg) <= 0 ? "All 8 Egg Tokens are on the board." : null,
                Legal1 = (pl, t) => t.Building != null && t.Building.Type == BuildingType.Chrysalis && t.Building.OwnerPlayerIndex == me && CanPlaceTokenOn(t, TokenType.Egg),
                Choices = (pl, a, b) => pl.RelicHand.Select(r => $"Discard {r.Name}").ToList(),
                Run = (pl, a, b, o) =>
                {
                    var card = pl.RelicHand[Mathf.Clamp(o, 0, pl.RelicHand.Count - 1)];
                    pl.RelicHand.Remove(card);
                    RelicDiscardPile.Add(card);
                    PlaceToken(a, TokenType.Egg, pl);
                    Log($"{pl.DisplayName} discarded a relic card to lay an Egg Token at {a} (Nesting).");
                    return true;
                }
            });

            if (HasMutation(p, "mut_mandibles"))
                L.Add(new AbilitySpec
                {
                    Id = "mandibles", Name = "Mandibles", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                    Summary = "Once per Main phase, spend 2 Rage and 1 Gold (or 2 other resources): deal 1 HP to an enemy unit on the Queen's tile, ignoring Defense, with no battle.",
                    Check = pl => needQueen() ?? (Uses("mandibles") > 0 ? "Already used this Main phase." : pl.QueenRage < 2 ? "Needs 2 Rage." :
                                  !pl.ResourcePile.Contains(ResourceType.Gold) && pl.ResourcePile.Count < 2 ? "Needs 1 Gold or 2 resources." :
                                  !qTile().Units.Any(u => u.OwnerPlayerIndex != me) ? "No enemy unit is on the Queen's tile." : null),
                    Choices = (pl, a, b) =>
                    {
                        var o = new List<string>();
                        var t = qTile(); if (t == null) return o;
                        foreach (var u in t.Units.Where(x => x.OwnerPlayerIndex != me))
                        {
                            string who = $"{Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name} ({u.CurrentHP} HP)";
                            if (pl.ResourcePile.Contains(ResourceType.Gold)) o.Add($"Bite {who}, pay 1 Gold");
                            if (pl.ResourcePile.Count(r => r != ResourceType.Gold) >= 2) o.Add($"Bite {who}, pay 2 other resources");
                        }
                        return o;
                    },
                    Run = (pl, a, b, o) =>
                    {
                        var t = qTile();
                        var opts = new List<KeyValuePair<UnitInstance, bool>>();
                        foreach (var u in t.Units.Where(x => x.OwnerPlayerIndex != me))
                        {
                            if (pl.ResourcePile.Contains(ResourceType.Gold)) opts.Add(new KeyValuePair<UnitInstance, bool>(u, true));
                            if (pl.ResourcePile.Count(r => r != ResourceType.Gold) >= 2) opts.Add(new KeyValuePair<UnitInstance, bool>(u, false));
                        }
                        if (opts.Count == 0) return false;
                        var pick = opts[Mathf.Clamp(o, 0, opts.Count - 1)];
                        if (pick.Value) RemoveResources(pl, ResourceType.Gold, 1);
                        else for (int i = 0; i < 2; i++) ReturnResourceToDeck(pl.ResourcePile, pl.ResourcePile.FindIndex(r => r != ResourceType.Gold));
                        pl.QueenRage -= 2;
                        MarkUsed("mandibles");
                        var v = pick.Key;
                        v.CurrentHP -= 1;
                        Log($"{pl.DisplayName}'s Queen bit {Players[v.OwnerPlayerIndex].DisplayName}'s {v.Definition.Name} for 1 HP (Mandibles).");
                        if (v.CurrentHP <= 0)
                        {
                            RemoveUnitFromBoard(t, v, me);
                            QueenFed(pl, new[] { v }, false);
                        }
                        return true;
                    }
                });

            if (HasMutation(p, "mut_scaphism"))
                L.Add(new AbilitySpec
                {
                    Id = "scaphism", Name = "Scaphism", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                    Summary = "1 Main phase action and 3 Rage: remove every Ensnared from the board. Gain 1 Authority and heal the Queen 1 HP for each.",
                    Check = pl => pl.QueenRage < 3 ? "Needs 3 Rage." : MainPhaseActionsRemaining <= 0 ? "You have no Main phase actions left." :
                                  !OnBoard(pl, "ensnared") ? "No Ensnared on the board." : null,
                    Run = (pl, a, b, o) =>
                    {
                        int n = 0;
                        foreach (var t in Board.Values)
                            n += t.Units.RemoveAll(u => u.OwnerPlayerIndex == me && u.Definition.Id == "ensnared");
                        pl.QueenRage -= 3;
                        MainPhaseActionsRemaining--;
                        HealQueen(pl, n);
                        AwardAuthority(me, n, "Scaphism");
                        Log($"{pl.DisplayName}'s Queen fed on {n} Ensnared (Scaphism).");
                        return true;
                    }
                });
        }

        /// <summary>Choices the Queen opens. Returns true when handled.</summary>
        bool ResolveQueenChoice(PendingChoiceState c, PlayerState p, int option, HexCoord tile, bool skip)
        {
            if (c.Kind != "queen_wings") return false;
            if (!skip && p.QueenRage >= 2)
            {
                var u = QueenUnit(p);
                if (u != null)
                {
                    p.QueenRage -= 2;
                    RelocateUnits(FindUnitTile(u), Board[tile], new List<UnitInstance> { u });
                    p.QueenHidden = true;
                    Log($"{p.DisplayName}'s Queen flew to {tile} and became Hidden (Membranous Wings).");
                    UpdateQueenHidden();
                }
            }
            return true;
        }
    }
}
