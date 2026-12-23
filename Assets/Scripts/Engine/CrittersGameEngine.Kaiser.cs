using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.Engine
{
    /// <summary>
    /// Faction 12: The Kaiser. Kaiser Rolls builds Fortresses on ruins; each Fortress recruits units of its tier or lower,
    /// and is upgraded (to tier 3 at most) once units of its tier have dealt HP or removed enemy units equal to its tier, added up
    /// over any number of turns (Volley counts for tier 2).
    /// </summary>
    public partial class CrittersGameEngine
    {
        public const int FortressMaxTier = 3;

        /// <summary>Which Fortress tier first unlocks a Kaiser unit (0 for Kaiser Rolls himself).</summary>
        public static int KaiserUnitTier(string unitId)
        {
            switch (unitId)
            {
                case "legionary": case "centurion": return 1;
                case "archer": case "cavalry": return 2;
                case "bombard": case "consul": return 3;
            }
            return 0;
        }

        static readonly string[] KaiserRecruitOrder = { "legionary", "centurion", "archer", "cavalry", "bombard", "consul" };

        bool IsKaiser(PlayerState p) => p != null && p.Faction != null && p.Faction.Id == FactionId.Kaiser;

        List<HexTileState> FortressesOf(int seat) =>
            Board.Values.Where(t => t.Building != null && t.Building.Type == BuildingType.Fortress && t.Building.OwnerPlayerIndex == seat).ToList();

        /// <summary>Authority for removing a building: a Fortress is worth its tier, everything else 1.</summary>
        public static int BuildingWorth(BuildingInstance b) => b != null && b.Type == BuildingType.Fortress ? Mathf.Clamp(b.Tier, 1, FortressMaxTier) : 1;

        // ---------------- Recruit (Dictator): each Fortress places 1 unit of its tier or lower ----------------
        private readonly List<HexCoord> _kaiserRecruitQueue = new List<HexCoord>();
        private int _kaiserRecruitTrained;   // units trained by this Recruit (none at all: the action is given back)

        List<string> KaiserRecruitOptions(PlayerState p, HexTileState fort) =>
            KaiserRecruitOrder.Where(id => KaiserUnitTier(id) <= fort.Building.Tier).ToList();

        bool KaiserCanRecruitAt(PlayerState p, HexTileState fort) =>
            CanAddUnitToTile(fort, p.PlayerIndex) && KaiserRecruitOptions(p, fort).Any(id => UnitSupplyLeft(p, id) > 0);

        bool TryKaiserRecruit(PlayerState p)
        {
            var forts = FortressesOf(p.PlayerIndex).Where(t => KaiserCanRecruitAt(p, t)).ToList();
            if (forts.Count == 0)
                return Nope(FortressesOf(p.PlayerIndex).Count == 0 ? "Recruit places units at your Fortresses, and you have none on the board."
                                                                   : "None of your Fortresses has room, or those units are all on the board. No action was used.");
            MainPhaseActionsRemaining--;
            _kaiserRecruitQueue.Clear();
            _kaiserRecruitTrained = 0;
            _kaiserRecruitQueue.AddRange(forts.Select(t => t.Coord));
            Log($"{p.DisplayName} used Recruit (Dictator): each Fortress places 1 unit.");
            AskNextKaiserRecruit(p);
            OnStateChanged?.Invoke();
            return true;
        }

        void AskNextKaiserRecruit(PlayerState p)
        {
            while (_kaiserRecruitQueue.Count > 0)
            {
                var at = _kaiserRecruitQueue[0];
                _kaiserRecruitQueue.RemoveAt(0);
                if (!Board.TryGetValue(at, out var fort) || fort.Building == null || fort.Building.Type != BuildingType.Fortress || !KaiserCanRecruitAt(p, fort)) continue;
                var opts = KaiserRecruitOptions(p, fort);
                var c = NewChoice("kaiser_recruit", p.PlayerIndex, $"Recruit at the tier {fort.Building.Tier} Fortress",
                    $"Choose the unit the Fortress at {at} trains (tier {fort.Building.Tier} or lower).");
                c.Coord = at;
                foreach (var id in opts)
                {
                    var def = p.Faction.Units.First(u => u.Id == id);
                    int left = UnitSupplyLeft(p, id);
                    AddOption(c, $"{def.Name} (tier {KaiserUnitTier(id)}, {def.BaseAttack}/{def.BaseDefense}/{def.BaseMaxHP}) - {left} left", left > 0);
                    c.UnitIds.Add(id);
                }
                c.CanSkip = true;
                c.SkipLabel = "Train nothing here";
                return;
            }
            // every Fortress was skipped: the Recruit was cancelled, so it doesn't use the action
            if (_kaiserRecruitTrained == 0 && CurrentPhase == TurnPhase.MainPhase && p.PlayerIndex == CurrentTurnPlayerIndex)
            {
                MainPhaseActionsRemaining++;
                _kaiserRecruitTrained = -1;
                Log($"{p.DisplayName} cancelled the Recruit: nothing was trained, so no action was used.");
            }
        }

        // ---------------- Fortress upgrades ----------------
        /// <summary>Upgrades earned and not yet used, per Fortress tier (1 and 2).</summary>
        void KaiserEarnCredit(PlayerState p, int tier, string why)
        {
            if (tier < 1 || tier >= FortressMaxTier) return;
            if (tier == 1) p.KaiserCreditsTier1++; else p.KaiserCreditsTier2++;
            Log($"{p.DisplayName}: a tier {tier} Fortress has earned an upgrade ({why}).");
        }

        int KaiserCredits(PlayerState p, int tier) => tier == 1 ? p.KaiserCreditsTier1 : tier == 2 ? p.KaiserCreditsTier2 : 0;

        /// <summary>Fortress upgrade progress: HP dealt or enemy units removed by units of a tier add up over any number of
        /// turns; every time a tier's total reaches that tier (1 for a tier 1 Fortress, 2 for tier 2) it earns one upgrade.</summary>
        void KaiserAddProgress(PlayerState p, int tier, int amount, string why)
        {
            if (tier < 1 || tier >= FortressMaxTier || amount <= 0) return;
            if (tier == 1) p.KaiserProgressTier1 += amount; else p.KaiserProgressTier2 += amount;
            while ((tier == 1 ? p.KaiserProgressTier1 : p.KaiserProgressTier2) >= tier)
            {
                if (tier == 1) p.KaiserProgressTier1 -= 1; else p.KaiserProgressTier2 -= 2;
                KaiserEarnCredit(p, tier, why);
            }
        }

        public int KaiserProgress(PlayerState p, int tier) => tier == 1 ? p.KaiserProgressTier1 : tier == 2 ? p.KaiserProgressTier2 : 0;

        /// <summary>After a battle: upgrade progress for every tier that fought, and Martial Law.</summary>
        void KaiserAfterBattle(PendingBattleState pb)
        {
            KaiserVeteransAfterBattle(pb);
            var report = pb.Report;
            foreach (var k in new[] { pb.Attacker, pb.Defender }.Where(IsKaiser).Distinct())
            {
                bool atk = k == pb.Attacker;
                var mineUnits = atk ? pb.AttackerUnits : pb.DefenderUnits;
                var foes = atk ? pb.DefenderUnits : pb.AttackerUnits;
                int dealt = atk ? pb.DamageToDefender : pb.DamageToAttacker;
                int removed = foes.Count(u => !pb.Tile.Units.Contains(u));
                int amount = Mathf.Max(dealt, removed);
                for (int tier = 1; tier < FortressMaxTier; tier++)
                    if (mineUnits.Any(u => u.OwnerPlayerIndex == k.PlayerIndex && KaiserUnitTier(u.Definition.Id) == tier))
                        KaiserAddProgress(k, tier, amount, $"tier {tier} units dealt {dealt} HP and removed {removed} units in a battle");
            }
            if (report.IsTie) return;
            var winner = pb.AttackerWon ? pb.Attacker : pb.Defender;
            if (!IsKaiser(winner)) return;
            var winnerUnits = pb.AttackerWon ? pb.AttackerUnits : pb.DefenderUnits;
            var loserUnits = pb.AttackerWon ? pb.DefenderUnits : pb.AttackerUnits;

            // Martial Law: the Consul's side won: 1 extra HP to one enemy unit in the battle (no cap), then a turn of rest
            if (winner.KaiserMartialLawCooldown == 0 && winnerUnits.Any(u => u.Definition.Id == "consul" && u.CurrentHP > 0 && pb.Tile.Units.Contains(u)))
            {
                var victims = loserUnits.Where(u => pb.Tile.Units.Contains(u) && u.CurrentHP > 0).OrderBy(u => u.CurrentHP).ThenByDescending(u => u.Definition.IsSpecialUnit ? 0 : 1).ToList();
                if (victims.Count > 0)
                {
                    var v = victims[0];
                    v.CurrentHP -= 1;
                    winner.KaiserMartialLawCooldown = 1;
                    Log($"Martial Law: the Praetor dealt 1 extra HP to {Players[v.OwnerPlayerIndex].DisplayName}'s {v.Definition.Name} ({Mathf.Max(0, v.CurrentHP)}/{v.MaxHP} HP).");
                    Reaction(winner, "Martial Law", $"The Praetor dealt 1 extra HP to {Players[v.OwnerPlayerIndex].DisplayName}'s {v.Definition.Name}.");
                    if (v.CurrentHP <= 0) RemoveUnitFromBoard(pb.Tile, v, winner.PlayerIndex);
                }
            }
        }

        void KaiserStartOfTurn(PlayerState p)
        {
            foreach (var k in Players.Where(IsKaiser))
            {
                if (k == p && k.KaiserMartialLawCooldown == 1) k.KaiserMartialLawCooldown = 2;        // resting this turn
                else if (k != p && k.KaiserMartialLawCooldown == 2) k.KaiserMartialLawCooldown = 0;   // the resting turn is over
            }
        }

        /// <summary>(Earned upgrades no longer expire at the end of the Excavation phase since 0.8.17.)</summary>
        void KaiserEndOfExcavation(PlayerState p) { }

        /// <summary>(Tribute, the 1 Authority per tier 2+ Fortress each End phase, was removed in 0.8.16.)</summary>
        void KaiserEndPhase(PlayerState p) { }

        // ---------------- Veterans ----------------
        /// <summary>A Chicken Consul unit that has used its ability twice or fought in two battles becomes a Veteran (once):
        /// +1 Attack, +1 Defense and +1 HP, and the Consul's player gains 1 Authority.</summary>
        void KaiserExperience(UnitInstance u, bool battle)
        {
            if (u == null || u.Veteran) return;
            var p = Players[u.OwnerPlayerIndex];
            if (!IsKaiser(p) || u.Contracted || IsHired(u)) return;
            if (battle) u.VetBattles++; else u.VetAbilities++;
            if (u.VetBattles < 2 && u.VetAbilities < 2) return;
            if (FindUnitTile(u) == null || u.CurrentHP <= 0) return;
            u.Veteran = true;
            u.BonusAttack += 1; u.BonusDefense += 1; u.MaxHP += 1; u.CurrentHP += 1;
            AwardAuthority(p.PlayerIndex, 1, $"A {u.Definition.Name} became a Veteran");
            Log($"{p.DisplayName}'s {u.Definition.Name} became a Veteran: +1 Attack, +1 Defense and +1 HP.");
        }

        /// <summary>After a battle: every Chicken Consul unit that fought (and is still standing) gains a battle of experience.</summary>
        void KaiserVeteransAfterBattle(PendingBattleState pb)
        {
            foreach (var u in pb.AttackerUnits.Concat(pb.DefenderUnits).Where(x => FindUnitTile(x) != null && x.CurrentHP > 0).ToList())
                KaiserExperience(u, true);
        }

        /// <summary>Volley damage (Archers are tier 2), counted toward a tier 2 Fortress upgrade.</summary>
        void KaiserVolleyDamage(PlayerState p, int hp) => KaiserAddProgress(p, 2, hp, "Archers dealt HP with Volley");

        // ---------------- comeback (wiped out) ----------------
        bool KaiserComebackTile(PlayerState p, HexTileState t, out string reason)
        {
            reason = null;
            bool anyRuin = Board.Values.Any(x => x.EffectiveTerrain == TileTerrainType.Ruin && x.Building == null && !HasEnemyUnits(x, p.PlayerIndex));
            if (anyRuin)
            {
                if (t.EffectiveTerrain != TileTerrainType.Ruin || t.Building != null || HasEnemyUnits(t, p.PlayerIndex))
                { reason = "Comeback: pick a ruin tile with no building and no enemy units."; return false; }
                return true;
            }
            if (t.EffectiveTerrain != TileTerrainType.Forest || HasEnemyUnits(t, p.PlayerIndex) || t.Building != null)
            { reason = "No ruin is free: pick a forest tile with no enemy units (no Fortress this time)."; return false; }
            return true;
        }

        void KaiserComeback(PlayerState p, HexTileState t)
        {
            if (t.EffectiveTerrain == TileTerrainType.Ruin) PlaceBuilding(t.Coord, BuildingType.Fortress, p);
            if (!AllUnits.Any(u => u.OwnerPlayerIndex == p.PlayerIndex && u.Definition.Id == "kaiser_rolls"))
                SpawnUnit(t.Coord, "kaiser_rolls", p, 1);
            SpawnUnit(t.Coord, "legionary", p, 2);
            Log($"{p.DisplayName} made a comeback at {t.Coord}: " + (t.EffectiveTerrain == TileTerrainType.Ruin ? "a tier 1 Fortress, " : "") + "the Consul and 2 Legionaries.");
        }

        // ---------------- abilities ----------------
        void AddKaiser(List<AbilitySpec> L, PlayerState p, int me)
        {
            Func<UnitInstance, bool> mine = u => u.OwnerPlayerIndex == me;

            // Upgrade a Fortress (Excavation, once, doesn't use the Craft action): 1 Stone
            L.Add(new AbilitySpec
            {
                Id = "fortress_upgrade", Name = "Upgrade a Fortress", Phase = TurnPhase.ExcavationPhase, Target = AbilityTarget.Tile,
                Summary = "Once per Excavation phase (not your Craft action): pay 1 Stone to raise a Fortress that has earned it by 1 tier (3 at most) and gain 2 Authority. " +
                          "A tier N Fortress earns its upgrade once units of tier N have dealt N HP or removed N enemy units in all, over any number of turns. " +
                          $"Earned: tier 1 x{KaiserCredits(p, 1)}, tier 2 x{KaiserCredits(p, 2)} (tier 2 progress {KaiserProgress(p, 2)}/2).",
                Prompt1 = "Click a Fortress that has earned its upgrade.",
                Check = pl => Uses("fortress_upgrade") > 0 ? "Already upgraded a Fortress this Excavation phase." :
                              Count(pl, ResourceType.Stone) < 1 ? "Needs 1 Stone." :
                              !FortressesOf(me).Any(t => t.Building.Tier < FortressMaxTier && KaiserCredits(pl, t.Building.Tier) > 0)
                                  ? "No Fortress has earned an upgrade: units of its tier must deal HP or remove enemy units equal to its tier (1 for tier 1, 2 for tier 2), added up over any number of turns." : null,
                Legal1 = (pl, t) => t.Building != null && t.Building.Type == BuildingType.Fortress && t.Building.OwnerPlayerIndex == me &&
                                    t.Building.Tier < FortressMaxTier && KaiserCredits(pl, t.Building.Tier) > 0,
                Run = (pl, a, b, o) =>
                {
                    var f = Board[a].Building;
                    if (f == null || !CanAfford(pl, new ResourceCost(stone: 1))) return false;
                    SpendResources(pl, new ResourceCost(stone: 1));
                    if (f.Tier == 1) pl.KaiserCreditsTier1--; else pl.KaiserCreditsTier2--;
                    f.Tier++;
                    MarkUsed("fortress_upgrade");
                    Log($"{pl.DisplayName} upgraded the Fortress at {a} to tier {f.Tier}.");
                    AwardAuthority(me, 2, $"Fortress upgraded to tier {f.Tier}");
                    return true;
                }
            });

            // Return the Kaiser (Excavation): 2 Gold, at a Fortress
            if (!AllUnits.Any(u => mine(u) && u.Definition.Id == "kaiser_rolls"))
                L.Add(new AbilitySpec
                {
                    Id = "return_kaiser", Name = "Return the Consul", Phase = TurnPhase.ExcavationPhase, Target = AbilityTarget.Tile,
                    Summary = "The Consul isn't on the board: discard 2 Gold to place him at one of your Fortresses.",
                    Prompt1 = "Click one of your Fortresses.",
                    Check = pl => Count(pl, ResourceType.Gold) < 2 ? "Needs 2 Gold." : FortressesOf(me).Any(t => CanAddUnitToTile(t, me)) ? null : "You need a Fortress with room.",
                    Legal1 = (pl, t) => t.Building != null && t.Building.Type == BuildingType.Fortress && t.Building.OwnerPlayerIndex == me && CanAddUnitToTile(t, me),
                    Run = (pl, a, b, o) =>
                    {
                        if (!CanAfford(pl, new ResourceCost(gold: 2))) return false;
                        SpendResources(pl, new ResourceCost(gold: 2));
                        SpawnUnit(a, "kaiser_rolls", pl, 1);
                        Log($"{pl.DisplayName} paid 2 Gold: the Consul returns at the Fortress at {a}.");
                        return true;
                    }
                });

            // Volley (free, once per turn per Archer): 1 HP to an enemy unit on a tile next to an Archer
            // (an Archer can only shoot while another Chicken Consul unit stands on a tile next to it)
            Func<UnitInstance, bool> supported = u =>
            {
                var at = FindUnitTile(u);
                return at != null && at.Coord.GetNeighbors().Any(n => Board.TryGetValue(n, out var nt) && nt.Units.Any(x => mine(x) && x != u));
            };
            Func<HexTileState, List<UnitInstance>> readyArchersNear = t =>
                t.Coord.GetNeighbors().Where(n => Board.ContainsKey(n)).SelectMany(n => Board[n].Units)
                    .Where(u => mine(u) && u.Definition.Id == "archer" && Uses("volley:" + u.InstanceId) == 0 && supported(u)).ToList();
            Func<HexTileState, List<UnitInstance>> volleyTargets = t => t.Units.Where(u => !mine(u) && !IsRooted(u)).ToList();
            L.Add(new AbilitySpec
            {
                Id = "volley", Name = "Volley (Archers)", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Free (no action), once per turn for each Archer: an Archer that has another of your units on a tile next to it deals 1 HP to an enemy unit on a tile next to it (you choose the unit). " +
                          $"Archers ready to shoot: {AllUnits.Count(u => mine(u) && u.Definition.Id == "archer" && Uses("volley:" + u.InstanceId) == 0)}.",
                Prompt1 = "Click a tile next to one of your Archers, with an enemy unit.",
                Check = pl => !AllUnits.Any(u => mine(u) && u.Definition.Id == "archer") ? "You have no Archers on the board." :
                              !AllUnits.Any(u => mine(u) && u.Definition.Id == "archer" && Uses("volley:" + u.InstanceId) == 0) ? "Every Archer has already shot this turn." :
                              Board.Values.Any(t => volleyTargets(t).Count > 0 && readyArchersNear(t).Count > 0) ? null : "No Archer is next to an enemy unit with another of your units on a tile next to it.",
                Legal1 = (pl, t) => volleyTargets(t).Count > 0 && readyArchersNear(t).Count > 0,
                Choices = (pl, a, b) => volleyTargets(Board[a]).Count > 1
                    ? volleyTargets(Board[a]).Select(u => $"Shoot {Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name} ({u.CurrentHP}/{u.MaxHP} HP)").ToList() : null,
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    var targets = volleyTargets(t);
                    var archers = readyArchersNear(t);
                    if (targets.Count == 0 || archers.Count == 0) return false;
                    var v = targets[Mathf.Clamp(o, 0, targets.Count - 1)];
                    MarkUsed("volley:" + archers[0].InstanceId);
                    MarkUsed("volley");
                    BeginRemovalEvent();
                    v.CurrentHP -= 1;
                    Log($"Volley: an Archer hit {Players[v.OwnerPlayerIndex].DisplayName}'s {v.Definition.Name} at {a} ({Mathf.Max(0, v.CurrentHP)}/{v.MaxHP} HP).");
                    Reaction(Players[v.OwnerPlayerIndex], "Volley", $"The Chicken Consul's Archers shot your {v.Definition.Name} at {a} for 1 HP.");
                    KaiserVolleyDamage(pl, 1);
                    if (v.CurrentHP <= 0) RemoveUnitFromBoard(t, v, me);
                    KaiserExperience(archers[0], false);
                    return true;
                }
            });

            // Siege (Bombard, Main action, once per turn per Bombard): a cone of 3 tiles; on each, 1 HP to one enemy unit or
            // knock down an enemy building (1 Authority, even a guarded one)
            // (a Bombard fires only with a crew: another Chicken Consul unit, not a Bombard, on its tile)
            Func<UnitInstance, bool> crewed = u => { var at = FindUnitTile(u); return at != null && at.Units.Any(x => mine(x) && x.Definition.Id != "bombard"); };
            Func<HexTileState, List<UnitInstance>> readyBombardsNear = t =>
                t.Coord.GetNeighbors().Where(n => Board.ContainsKey(n)).SelectMany(n => Board[n].Units)
                    .Where(u => mine(u) && u.Definition.Id == "bombard" && Uses("siege:" + u.InstanceId) == 0 && crewed(u)).ToList();
            Func<HexTileState, bool> coneTarget = x => x.Units.Any(u => !mine(u)) || (x.Building != null && x.Building.OwnerPlayerIndex != me);
            L.Add(new AbilitySpec
            {
                Id = "siege", Name = "Siege (Bombards)", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Free (no action), once per turn per Bombard, with another of your units (not a Bombard) on the Bombard's tile: pick a tile next to the Bombard to aim its cone (that tile and the 2 tiles next to both it and the Bombard). " +
                          "On each tile of the cone, hit 1 enemy unit for 1 HP or knock down 1 enemy building, even a guarded one (1 Authority). You choose on each tile.",
                Prompt1 = "Click a tile next to one of your Bombards to aim its cone.",
                Check = pl => !AllUnits.Any(u => mine(u) && u.Definition.Id == "bombard") ? "You have no Bombards on the board." :
                              Board.Values.Any(t => readyBombardsNear(t).Count > 0 && ArcTiles(t, readyBombardsNear(t)).Any(coneTarget)) ? null : "No ready Bombard (one with another of your non-Bombard units on its tile) has an enemy unit or building in its cone.",
                Legal1 = (pl, t) => readyBombardsNear(t).Count > 0 && ArcTiles(t, readyBombardsNear(t)).Any(coneTarget),
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    var bombards = readyBombardsNear(t);
                    if (bombards.Count == 0) return false;
                    var cone = ArcTiles(t, bombards).Where(coneTarget).ToList();
                    if (cone.Count == 0) return false;
                    MarkUsed("siege:" + bombards[0].InstanceId);
                    MarkUsed("siege");
                    KaiserExperience(bombards[0], false);
                    BeginRemovalEvent();
                    _siegeQueue.Clear();
                    _siegeQueue.AddRange(cone.Select(x => x.Coord));
                    Log($"Siege: the Bombard fires on the cone around {a}.");
                    AskNextSiegeHit(pl);
                    return true;
                }
            });
        }

        /// <summary>The arc centred on tile <paramref name="mid"/>: it and the two tiles next to both it and the Bombard.</summary>
        List<HexTileState> ArcTiles(HexTileState mid, List<UnitInstance> bombards)
        {
            var bomb = bombards.Select(FindUnitTile).FirstOrDefault(x => x != null && HexCoord.Distance(x.Coord, mid.Coord) == 1);
            var arc = new List<HexTileState> { mid };
            if (bomb == null) return arc;
            foreach (var n in bomb.Coord.GetNeighbors())
                if (Board.TryGetValue(n, out var nt) && HexCoord.Distance(n, mid.Coord) == 1) arc.Add(nt);
            return arc;
        }

        private readonly List<HexCoord> _siegeQueue = new List<HexCoord>();

        void AskNextSiegeHit(PlayerState p)
        {
            while (_siegeQueue.Count > 0)
            {
                var at = _siegeQueue[0];
                _siegeQueue.RemoveAt(0);
                var t = Board[at];
                var enemies = t.Units.Where(u => u.OwnerPlayerIndex != p.PlayerIndex).ToList();
                bool building = t.Building != null && t.Building.OwnerPlayerIndex != p.PlayerIndex;
                if (enemies.Count == 0 && !building) continue;
                if (!building && enemies.Select(u => u.Definition.Id + u.OwnerPlayerIndex + u.CurrentHP).Distinct().Count() == 1)
                {
                    SiegeHit(p, t, enemies[0]);
                    continue;
                }
                if (building && enemies.Count == 0)
                {
                    SiegeKnockDown(p, t);
                    continue;
                }
                var c = NewChoice("siege_hit", p.PlayerIndex, "Siege", $"Choose what the Bombard hits at {at}: 1 HP to a unit, or knock down the building.");
                c.Coord = at;
                foreach (var u in enemies)
                {
                    c.UnitIds.Add(u.InstanceId);
                    AddOption(c, $"{Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name} ({u.CurrentHP}/{u.MaxHP} HP)", true);
                }
                if (building)
                {
                    c.UnitIds.Add("building");
                    AddOption(c, $"Knock down {Players[t.Building.OwnerPlayerIndex].DisplayName}'s {BuildingNames.Of(t.Building.Type)} (1 Authority)", true);
                }
                c.CanSkip = false;
                return;
            }
        }

        void SiegeKnockDown(PlayerState p, HexTileState t)
        {
            if (t.Building == null) return;
            var owner = Players[t.Building.OwnerPlayerIndex];
            Log($"Siege: the Bombard knocked down {owner.DisplayName}'s {BuildingNames.Of(t.Building.Type)} at {t.Coord}.");
            if (t.Building.Type == BuildingType.Wallow) EndGuestStatus(t.Units.Where(u => u.OwnerPlayerIndex == p.PlayerIndex), "destroyed a Wallow");
            NoteBuildingDestroyed(t);
            t.Building = null;
            AwardAuthority(p.PlayerIndex, 1, "Siege removed an enemy building");
            Reaction(owner, "Siege", $"The Chicken Consul's Bombard knocked down your building at {t.Coord}.");
        }

        void SiegeHit(PlayerState p, HexTileState t, UnitInstance v)
        {
            v.CurrentHP -= 1;
            Log($"Siege hit {Players[v.OwnerPlayerIndex].DisplayName}'s {v.Definition.Name} at {t.Coord} ({Mathf.Max(0, v.CurrentHP)}/{v.MaxHP} HP).");
            Reaction(Players[v.OwnerPlayerIndex], "Siege", $"The Chicken Consul's Bombard hit your {v.Definition.Name} at {t.Coord} for 1 HP.");
            if (v.CurrentHP <= 0) RemoveUnitFromBoard(t, v, p.PlayerIndex);
        }

        bool ResolveKaiserChoice(PendingChoiceState c, PlayerState p, int option, HexCoord tile, bool skip)
        {
            switch (c.Kind)
            {
                case "kaiser_recruit":
                    if (!skip && option >= 0 && option < c.UnitIds.Count && Board.TryGetValue(c.Coord, out var ft) && CanAddUnitToTile(ft, p.PlayerIndex) && UnitSupplyLeft(p, c.UnitIds[option]) > 0)
                    {
                        SpawnUnit(c.Coord, c.UnitIds[option], p, 1);
                        _kaiserRecruitTrained++;
                        Log($"The Fortress at {c.Coord} trained a {p.Faction.Units.First(u => u.Id == c.UnitIds[option]).Name}.");
                    }
                    AskNextKaiserRecruit(p);
                    return true;
                case "siege_hit":
                {
                    var t = Board[c.Coord];
                    if (option >= 0 && option < c.UnitIds.Count && c.UnitIds[option] == "building") SiegeKnockDown(p, t);
                    else
                    {
                        var v = option >= 0 && option < c.UnitIds.Count ? t.Units.FirstOrDefault(u => u.InstanceId == c.UnitIds[option]) : null;
                        if (v != null) SiegeHit(p, t, v);
                    }
                    AskNextSiegeHit(p);
                    return true;
                }
            }
            return false;
        }
    }
}
