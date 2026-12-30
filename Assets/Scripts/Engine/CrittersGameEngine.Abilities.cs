using System;
using System.Collections.Generic;
using System.Linq;
using CrittersOfCalamity.Model;
using UnityEngine;

namespace CrittersOfCalamity.Engine
{
    /// <summary>What an ability needs the player to click before it runs.</summary>
    public enum AbilityTarget
    {
        None,      // no tile
        Tile,      // one tile
        TwoTiles   // a tile, then a second tile (Catapult, Flameweaver)
    }

    /// <summary>One faction ability (or a general one such as the Catapult), as the Turn Guide shows it.</summary>
    public class FactionAbility
    {
        public string Id;
        public string Name;
        public string Summary;
        public TurnPhase Phase;
        public TurnPhase? Phase2;   // a second phase it can also be used in
        public AbilityTarget Target;
        public string Prompt1;
        public string Prompt2;
        public bool Available;
        public string Blocked;
        public bool IsGeneral;
    }

    /// <summary>
    /// Part 15 faction abilities, rebuilt rule by rule from the Eight Factions rulebook. Each ability knows its phase,
    /// its once-per-turn limits, its cost, the tiles it can target and any choice the player makes. The Turn Guide
    /// lists them; FactionAction commands run them.
    /// </summary>
    public partial class CrittersGameEngine
    {
        /// <summary>How many times each ability (or ability group) has been used this turn. Cleared in BeginTurn.</summary>
        public Dictionary<string, int> AbilityUses = new Dictionary<string, int>();

        /// <summary>An ability was used: seat, ability id and the tiles clicked (default when it needs none). Visual only.</summary>
        public event Action<int, string, HexCoord, HexCoord> OnAbilityUsed;

        /// <summary>Relic cards burned by Disruption (they leave the game).</summary>
        public List<RelicCardDef> BurnedRelics = new List<RelicCardDef>();

        /// <summary>Necromancy gives this much Authority whatever it summons.</summary>
        public const int NecromancyAuthority = 1;

        private int Uses(string key) => AbilityUses.TryGetValue(key, out var n) ? n : 0;
        private void MarkUsed(string key, int n = 1) => AbilityUses[key] = Uses(key) + n;

        private class AbilitySpec
        {
            public string Id, Name, Summary, Prompt1, Prompt2;
            public TurnPhase Phase;
            public TurnPhase? Phase2;
            public AbilityTarget Target;
            public bool General;
            public Func<PlayerState, string> Check;                                   // null = usable now
            public Func<PlayerState, HexTileState, bool> Legal1;
            public Func<PlayerState, HexTileState, HexTileState, bool> Legal2;
            public Func<PlayerState, HexCoord, HexCoord, List<string>> Choices;        // optional
            public Func<PlayerState, HexCoord, HexCoord, int, bool> Run;
        }

        // ------------------------------------------------------------------
        // PUBLIC API
        // ------------------------------------------------------------------

        /// <summary>Every ability the player has, with whether it can be used right now and why not.</summary>
        public List<FactionAbility> GetFactionAbilities(PlayerState p)
        {
            var list = new List<FactionAbility>();
            if (p == null || p.Faction == null) return list;
            foreach (var s in BuildAbilitySpecs(p))
            {
                string blocked = AbilityBlockedReason(p, s);
                list.Add(new FactionAbility
                {
                    Id = s.Id, Name = s.Name, Summary = s.Summary, Phase = s.Phase, Phase2 = s.Phase2, Target = s.Target,
                    Prompt1 = s.Prompt1, Prompt2 = s.Prompt2, IsGeneral = s.General,
                    Available = blocked == null, Blocked = blocked
                });
            }
            return list;
        }

        /// <summary>Legal tiles for an ability: the first tile when first is null, otherwise the second.</summary>
        public List<HexCoord> AbilityTargets(PlayerState p, string id, HexCoord? first)
        {
            var s = FindSpec(p, id);
            var result = new List<HexCoord>();
            if (s == null || AbilityBlockedReason(p, s) != null) return result;
            if (first == null)
            {
                if (s.Legal1 == null) return result;
                foreach (var t in Board.Values) if (s.Legal1(p, t)) result.Add(t.Coord);
            }
            else
            {
                if (s.Legal2 == null || !Board.TryGetValue(first.Value, out var t1)) return result;
                foreach (var t in Board.Values) if (s.Legal2(p, t1, t)) result.Add(t.Coord);
            }
            return result;
        }

        /// <summary>The options the player picks from after choosing tiles (one entry or none means no choice is needed).</summary>
        public List<string> AbilityChoices(PlayerState p, string id, HexCoord t1, HexCoord t2)
        {
            var s = FindSpec(p, id);
            if (s == null || s.Choices == null) return new List<string>();
            return s.Choices(p, t1, t2) ?? new List<string>();
        }

        /// <summary>Runs an ability for the turn player. Returns false (and changes nothing) when it isn't legal.</summary>
        public bool UseFactionAbility(string id, HexCoord t1, HexCoord t2, int option)
        {
            if (PendingBattle != null || PendingChoice != null || WinnerPlayerIndex >= 0) return Nope("finish the battle or choice in progress first.");
            var p = Players[CurrentTurnPlayerIndex];
            var s = FindSpec(p, id);
            if (s == null) return Nope("your faction doesn't have that ability.");
            string blocked = AbilityBlockedReason(p, s);
            if (blocked != null) return Nope($"{s.Name}: {blocked}");

            if (s.Target != AbilityTarget.None)
            {
                if (!Board.TryGetValue(t1, out var tile1) || !s.Legal1(p, tile1)) return Nope($"{s.Name}: that tile isn't a legal target for it.");
                if (s.Target == AbilityTarget.TwoTiles &&
                    (!Board.TryGetValue(t2, out var tile2) || !s.Legal2(p, tile1, tile2))) return Nope($"{s.Name}: that second tile isn't a legal target for it.");
            }
            if (s.Choices != null)
            {
                var opts = s.Choices(p, t1, t2);   // null = no choice needed here (one Bloat on the tile, say)
                if (opts != null && opts.Count == 0) return Nope($"{s.Name}: there's nothing it can be used on right now.");
                if (opts != null && (option < 0 || option >= opts.Count)) option = 0;
            }

            int actsBefore = MainPhaseActionsRemaining;
            bool aaoUse = AaoStrategyAbility(s);
            bool ok = s.Run(p, t1, t2, option);
            if (ok) { TidyChrysalides(); }
            // All At Once: an ability in the Strategy phase uses 1 of the round's 3 ability uses (never a movement), once each
            if (ok && aaoUse)
            {
                if (MainPhaseActionsRemaining < actsBefore) MainPhaseActionsRemaining = actsBefore;
                _aaoAbilitiesLeft = Mathf.Max(0, _aaoAbilitiesLeft - 1);
                _aaoUsedAbilities.Add(s.Id);
                _aaoGoAbility = true;
            }
            if (ok)
            {
                // an ability that asks its user to pay a cost in a popup animates once the cost is paid
                if (PendingChoice != null && PendingChoice.PlayerIndex == p.PlayerIndex && IsCostChoice(PendingChoice.Kind))
                    _deferredAbilityAnim = new DeferredAnim { Seat = p.PlayerIndex, Id = id, A = t1, B = t2 };
                else OnAbilityUsed?.Invoke(p.PlayerIndex, id, t1, t2);   // for the board's ability animations (raised before the redraw)
            }
            if (ok) OnStateChanged?.Invoke();
            return ok;
        }

        private class DeferredAnim { public int Seat; public string Id; public HexCoord A, B; }
        private DeferredAnim _deferredAbilityAnim;

        /// <summary>Popups that pay an ability's cost (the ability's animation waits for them).</summary>
        private static bool IsCostChoice(string kind) =>
            kind != null && (kind.EndsWith("_pay") || kind.StartsWith("disruption_burn") || kind == "flameweaver_burn");

        /// <summary>Plays an ability animation that was waiting for its cost popup, once that popup is done.</summary>
        private void FlushDeferredAbilityAnim()
        {
            var d = _deferredAbilityAnim;
            if (d == null) return;
            if (PendingChoice != null && PendingChoice.PlayerIndex == d.Seat && IsCostChoice(PendingChoice.Kind)) return;
            _deferredAbilityAnim = null;
            OnAbilityUsed?.Invoke(d.Seat, d.Id, d.A, d.B);
        }

        /// <summary>Whether the player has anything to do in their Draw phase (otherwise it passes automatically).</summary>
        public bool HasDrawPhaseOptions(PlayerState p) =>
            BuildAbilitySpecs(p).Any(s => s.Phase == TurnPhase.DrawPhase && AbilityBlockedReason(p, s, ignorePhase: true) == null);

        // ------------------------------------------------------------------
        // INTERNALS
        // ------------------------------------------------------------------

        /// <summary>All At Once: every ability used in the Strategy phase takes 1 of the round's 3 ability uses (each ability at
        /// most once a round). Abilities used in the other phases stay free.</summary>
        private bool AaoStrategyAbility(AbilitySpec s) =>
            AllAtOnce && CurrentPhase == TurnPhase.MainPhase && AaoStep == AllAtOnceStep.Maneuver;

        private AbilitySpec FindSpec(PlayerState p, string id) => BuildAbilitySpecs(p).FirstOrDefault(s => s.Id == id);

        private string AbilityBlockedReason(PlayerState p, AbilitySpec s, bool ignorePhase = false)
        {
            if (p.PlayerIndex != CurrentTurnPlayerIndex) return "Only on your turn.";
            if (!ignorePhase && CurrentPhase != s.Phase && s.Phase2 != CurrentPhase)
                return s.Phase2.HasValue ? $"Only in your {PhaseLabel(s.Phase)} or {PhaseLabel(s.Phase2.Value)}." : $"Only in your {PhaseLabel(s.Phase)}.";
            if (PendingBattle != null) return "Finish the battle first.";
            if (PendingChoice != null) return "Finish the current choice first.";
            if (!ignorePhase && AaoStrategyAbility(s))
            {
                if (_aaoAbilitiesLeft <= 0) return $"Rapidfire: you've used your {AaoAbilitiesPerTurn} abilities this round.";
                if (_aaoUsedAbilities.Contains(s.Id)) return "Rapidfire: each ability can be used once a round.";
                if (_aaoGoAbility) return "Rapidfire: one ability a go. Move (or end your go) first.";
            }
            string why = s.Check?.Invoke(p);
            if (why != null) return why;
            if (s.Target != AbilityTarget.None && s.Legal1 != null && !Board.Values.Any(t => s.Legal1(p, t)))
            {
                string need = s.Prompt1 ?? "";
                if (need.StartsWith("Click ")) need = need.Substring(6);
                need = need.TrimEnd('.');
                return need.Length > 0 ? $"No tile on the board fits right now. It needs {need}." : "No tile on the board fits right now.";
            }
            return null;
        }

        private static string PhaseLabel(TurnPhase ph)
        {
            switch (ph)
            {
                case TurnPhase.DrawPhase: return "Draw phase";
                case TurnPhase.ExcavationPhase: return "Excavation phase";
                case TurnPhase.MainPhase: return "Main phase";
                case TurnPhase.EndPhase: return "End phase";
            }
            return ph.ToString();
        }

        // ---- board helpers ----

        public IEnumerable<UnitInstance> AllUnits => Board.Values.SelectMany(t => t.Units);
        private bool OnBoard(PlayerState p, string unitId) => AllUnits.Any(u => u.OwnerPlayerIndex == p.PlayerIndex && u.Definition.Id == unitId);
        private HexTileState TileOf(PlayerState p, string unitId) =>
            Board.Values.FirstOrDefault(t => t.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex && u.Definition.Id == unitId));
        // A frozen unit can't use its abilities (Glacier Kingdom), so it doesn't count as being there for them
        private static bool Has(HexTileState t, PlayerState p, string unitId) => t.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex && u.Definition.Id == unitId && !u.Frozen);
        private static bool HasEnemyUnits(HexTileState t, int seat) => t.Units.Any(u => u.OwnerPlayerIndex != seat);

        /// <summary>Enemy units that stop looting and building. The Capybaras' guests don't count for the Capybara player:
        /// if guests are the only other units on a tile with Capybara units, the Capybaras can still loot it and build a Wallow there.</summary>
        public bool HasBlockingEnemyUnits(HexTileState t, PlayerState p) =>
            t.Units.Any(u => u.OwnerPlayerIndex != p.PlayerIndex && !(p.Faction != null && p.Faction.Id == FactionId.CapybaraCaravan && u.IsGuest) &&
                             u.Definition.Id != "capybara_trader" &&   // Passing Through: the Trader never stops anyone looting or building

                             !(IsGuestOn(t, p) && Players[u.OwnerPlayerIndex].Faction?.Id == FactionId.CapybaraCaravan));
        /// <summary>A player with a Guest on this tile: the Capybaras there (and their Wallow) never stop that player looting or building.</summary>
        public bool IsGuestOn(HexTileState t, PlayerState p) => t.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex && u.IsGuest);
        /// <summary>Whether this building stops the player looting the tile (a Guest's host Wallow doesn't).</summary>
        bool BuildingBlocksLoot(HexTileState t, PlayerState p) =>
            t.Building != null && t.Building.OwnerPlayerIndex != p.PlayerIndex &&
            !(IsGuestOn(t, p) && t.Building.Type == BuildingType.Wallow);
        private IEnumerable<HexTileState> Neighbors(HexTileState t) =>
            t.Coord.GetNeighbors().Where(n => Board.ContainsKey(n)).Select(n => Board[n]);
        private int Count(PlayerState p, ResourceType r) => p.ResourcePile.Count(x => x == r);
        public int UnitSupplyLeft(PlayerState p, string unitId)
        {
            var def = p.Faction.Units.FirstOrDefault(u => u.Id == unitId);
            if (def == null) return 0;
            return Mathf.Max(0, def.SupplyCount - AllUnits.Count(u => !u.BountyCopy && (u.OwnerPlayerIndex == p.PlayerIndex || u.HiredFromSeat == p.PlayerIndex || u.ContractedFromSeat == p.PlayerIndex) && u.Definition.ModelId == unitId)
                                 - (unitId == "goat" ? p.GoatPurged : 0));
        }
        private static bool IsMiasma(HexTileState t) => t.Overlay == FactionOverlayTileType.Miasma_Hidden || t.Overlay == FactionOverlayTileType.Miasma_Revealed;
        private static bool IsLeaves(HexTileState t) => t.Overlay == FactionOverlayTileType.FallenLeaf_Unflipped ||
                                                        t.Overlay == FactionOverlayTileType.FallenLeaf_Trap || t.Overlay == FactionOverlayTileType.FallenLeaf_Prank;

        /// <summary>Fire, Fallen Leaves: "can only replace a forest tile" and can't go on another unique faction tile (Part 4).</summary>
        private static bool CanTakeForestOverlay(HexTileState t) =>
            t.Overlay == FactionOverlayTileType.None && t.BaseTerrain == TileTerrainType.Forest;

        /// <summary>
        /// A Fire Tile goes on a forest tile (even over Fallen Leaves), or on ANY tile that holds an Oil Token: ruins, streams and
        /// any faction's unique tile included (that tile waits under the fire and comes back when it burns out).
        /// </summary>
        private static bool CanTakeFireTile(HexTileState t) =>
            (t.BaseTerrain == TileTerrainType.Forest && (t.Overlay == FactionOverlayTileType.None || IsLeaves(t))) ||
            (t.Overlay != FactionOverlayTileType.Fire && t.Tokens.Any(k => k.Type == TokenType.Oil));

        /// <summary>How many of a faction's unique tiles of a kind are on the board.</summary>
        private int OverlaysOnBoard(int ownerSeat, Func<HexTileState, bool> kind) =>
            Board.Values.Count(t => t.OverlayOwnerPlayerIndex == ownerSeat && kind(t));

        /// <summary>For the Turn Guide: how many tiles an ability can still place, or how many of the units it summons are
        /// still in your supply. Null when the ability places no tiles and summons no units.</summary>
        public string AbilityStockNote(PlayerState p, string abilityId)
        {
            if (p == null || p.Faction == null || abilityId == null) return null;
            Func<string, string> units = uid =>
            {
                var def = p.Faction.Units.FirstOrDefault(u => u.Id == uid);
                return def == null ? null : $"{def.Name} in your supply: {UnitSupplyLeft(p, uid)} of {def.SupplyCount}";
            };
            if (abilityId.StartsWith("summon:")) return units(abilityId.Substring(7));
            switch (abilityId)
            {
                case "ice_age": return $"Glacier Tiles left: {GlacierTilesLeft(p)} of {GlacierTileSupply}";
                case "iceberg_wall": return $"Iceberg Walls left: {WallsLeft(p)} of {IcebergWallSupply}";
                case "bad_news": return $"Miasma Tiles left: {MiasmaTilesLeft(p)} of {MiasmaSupply}";
                case "firestarter": case "pyromancy": return $"Fire Tiles left: {FireTilesLeft(p)} of 6";
                case "scampering": case "belly_drums": return $"Fallen Leaves tiles left: {p.FallenLeavesStack.Count}";
                case "propagation": case "wither": return $"Thorn Seed Tokens left: {TokenSupplyLeft(p, TokenType.ThornSeed)} of 6";
                case "arise": return units("skeleton");
                case "summon_band": return units("band_of_troublemakers");
                case "summon_emperor": return units("emperor_penguin");
                case "summon_king": return units("king_of_the_millions");
                case "summon_pyromaniac": return units("pyromaniac");
                case "summon_riverkeeper": return units("riverkeeper");
                case "trader_return": return units("capybara_trader");
                case "swarm": case "swarm_eggs": return units("larvae") + $"; Egg Tokens left: {TokenSupplyLeft(p, TokenType.Egg)} of 8";
                case "rabbit_hill": return units("millions");
                case "convert": return units("pilgrim");
                case "barrage": return units("thorned_seed");
                case "half_bloom": case "bloom_forth": return units("blooming_briar");
                case "darwinism": return units("carnivorous_queen");
                case "ensnare": return units("ensnared");
                case "canto_inferno":
                {
                    var free = p.Faction.Units.Where(u => DemonIds.Contains(u.Id) && UnitSupplyLeft(p, u.Id) > 0)
                                              .Select(u => u.Name).ToList();
                    return "Demons in your supply: " + (free.Count == 0 ? "none" : string.Join(", ", free));
                }
            }
            return null;
        }

        /// <summary>For the Turn Guide's Recruit button: what Recruit places and how many are left in your supply.</summary>
        public string RecruitStockNote(PlayerState p)
        {
            if (p == null || p.Faction == null) return null;
            if (p.Faction.Id == FactionId.CarnivorousQueen) return $"Egg Tokens left: {TokenSupplyLeft(p, TokenType.Egg)} of 8";
            if (p.Faction.Id == FactionId.Kaiser) return "Each Fortress trains 1 unit of its tier or lower (you choose).";
            if (p.Faction.Id == FactionId.Cockatrice) return CockatriceUnit(p) != null ? "The Cockatrice is on the board: nothing to hatch." :
                Board.Values.Any(t => t.Building != null && t.Building.Type == BuildingType.CockatriceEgg && t.Building.OwnerPlayerIndex == p.PlayerIndex) ? "Your Egg is ready to hatch." : "No Egg yet: lay one in your Excavation phase.";
            var ids = p.Faction.Id == FactionId.PlatypusPapacy ? new[] { "pilgrim", "crusader" }
                    : p.Faction.Units.Where(u => !u.IsSpecialUnit).Take(1).Select(u => u.Id).ToArray();
            var parts = ids.Select(id => { var d = p.Faction.Units.First(u => u.Id == id); return $"{d.Name}: {UnitSupplyLeft(p, id)} of {d.SupplyCount}"; });
            return "In your supply: " + string.Join(", ", parts);
        }

        public int FireTilesLeft(PlayerState p) => Math.Max(0, 6 - OverlaysOnBoard(p.PlayerIndex, t => t.Overlay == FactionOverlayTileType.Fire));
        public const int MiasmaSupply = 9;
        public const int SupplyLineSupply = 8;
        // A tile waiting under a Fire Tile is still out of its owner's supply (it comes back when the fire burns out).
        int UnderFire(int seat, Func<FactionOverlayTileType, bool> kind) => Board.Values.Count(t => t.Overlay == FactionOverlayTileType.Fire && t.UnderFireOwner == seat && kind(t.UnderFireOverlay));
        public int SupplyLineTilesLeft(PlayerState p) => Math.Max(0, SupplyLineSupply - OverlaysOnBoard(p.PlayerIndex, t => t.Overlay == FactionOverlayTileType.SupplyLine)
                                                                    - UnderFire(p.PlayerIndex, o => o == FactionOverlayTileType.SupplyLine));
        public int MiasmaTilesLeft(PlayerState p) => Math.Max(0, MiasmaSupply - OverlaysOnBoard(p.PlayerIndex, IsMiasma)
                                                             - UnderFire(p.PlayerIndex, o => o == FactionOverlayTileType.Miasma_Revealed || o == FactionOverlayTileType.Miasma_Hidden));

        public int TokensOnBoard(TokenType type, int ownerSeat = -1) =>
            Board.Values.Sum(t => t.Tokens.Count(k => k.Type == type && (ownerSeat < 0 || k.OwnerPlayerIndex == ownerSeat)));

        /// <summary>Tokens left in a faction's supply (Catapults are shared: 2 in the whole game).</summary>
        public int TokenSupplyLeft(PlayerState p, TokenType type)
        {
            if (type == TokenType.Catapult) return Mathf.Max(0, 2 - TokensOnBoard(TokenType.Catapult));
            var entry = RulebookDatabase.TokenSupply(p.Faction.Id).FirstOrDefault(kv => kv.Key == type);
            return Mathf.Max(0, entry.Value - TokensOnBoard(type, p.PlayerIndex));
        }

        public int BuildingSupplyLeft(PlayerState p, BuildingType type) =>
            Mathf.Max(0, RulebookDatabase.BuildingSupply(type) -
                         Board.Values.Count(t => t.Building != null && t.Building.Type == type && t.Building.OwnerPlayerIndex == p.PlayerIndex));

        /// <summary>Part 4 token rules: 2 tokens per tile, not on streams (Coin and Holy Relic with the Citadel excepted), only Oil Tokens on Fire.</summary>
        public bool CanPlaceTokenOn(HexTileState t, TokenType type)
        {
            if (t.Tokens.Count >= 2) return false;
            if (t.Overlay == FactionOverlayTileType.Fire && type != TokenType.Oil) return false;
            if (t.Overlay == FactionOverlayTileType.Glacier) return true;   // tokens may go on a Glacier Tile, even over a stream
            if (t.EffectiveTerrain == TileTerrainType.Stream)
            {
                if (type == TokenType.Coin || type == TokenType.Oil) return true;   // Oil Tokens can go on streams
                if (type == TokenType.HolyRelic && t.Building != null && t.Building.Type == BuildingType.TheCitadel) return true;
                return false;
            }
            return true;
        }

        /// <summary>Discards resources of the player's choosing, cheapest first (Charcoal, Wood, Stone, Gold).</summary>
        private List<ResourceType> DiscardCheapest(PlayerState p, int n, bool burn = false)
        {
            var order = new[] { ResourceType.Charcoal, ResourceType.Wood, ResourceType.Stone, ResourceType.Gold };
            var gone = new List<ResourceType>();
            for (int i = 0; i < n && p.SpendableCount > 0; i++)
            {
                foreach (var r in order)
                {
                    int idx = p.ResourcePile.IndexOf(r);
                    if (idx < 0) continue;
                    gone.Add(r);
                    if (burn) { p.ResourcePile.RemoveAt(idx); BurnedResources.Add(r); }
                    else ReturnResourceToDeck(p.ResourcePile, idx);
                    break;
                }
            }
            return gone;
        }

        /// <summary>Applies "entering a Fire Tile" damage (Faction 6): 1 of the entering non-Squirrel units takes 1 HP.</summary>
        private void ApplyFireEntryDamage(HexTileState tile, List<UnitInstance> entered, int moverSeat, bool pushed = false)
        {
            if (tile.Overlay != FactionOverlayTileType.Fire) return;
            var hurtable = entered.Where(u => u.Faction != FactionId.FirestartingSquirrels && u.Definition.Id != "pyromaniac" && tile.Units.Contains(u)).ToList();
            if (hurtable.Count == 0) return;
            var owner = Players[hurtable[0].OwnerPlayerIndex];
            bool canPay = owner.ResourcePile.Contains(ResourceType.Stone);
            if (!canPay && hurtable.Count == 1) { FireEntryHurt(tile, hurtable[0]); return; }
            // the entering player may smother the fire with 1 Stone, or chooses which one of the units takes the 1 HP
            var c = NewChoice("fire_entry", owner.PlayerIndex, "Fire Tile",
                $"Your units {(pushed ? "were pushed" : "moved")} onto the Fire Tile at {tile.Coord}. " + (canPay ? "Pay 1 Stone to put the fire out, or choose which unit takes 1 HP." : "Choose which unit takes 1 HP."));
            if (canPay) AddOption(c, "Pay 1 Stone: put the fire out (no damage, +1 Authority)");
            c.Number = canPay ? 1 : 0;   // where the unit options start
            foreach (var u in hurtable)
            {
                AddOption(c, $"1 HP to {u.Definition.Name} ({u.CurrentHP}/{u.MaxHP} HP)");
                c.UnitIds.Add(u.InstanceId);
            }
            c.Coord = tile.Coord;
            c.CanSkip = false;
        }

        /// <summary>The Fire Tile's 1 HP to a unit that moved onto it.</summary>
        private void FireEntryHurt(HexTileState tile, UnitInstance victim)
        {
            victim.CurrentHP -= 1;
            Log($"{victim.Definition.Name} took 1 HP entering the Fire Tile at {tile.Coord}.");
            if (tile.OverlayOwnerPlayerIndex >= 0)
                Reaction(Players[tile.OverlayOwnerPlayerIndex], "Fire Tile", $"{Players[victim.OwnerPlayerIndex].DisplayName}'s {victim.Definition.Name} took 1 HP moving onto the Fire Tile at {tile.Coord}.");
            if (victim.CurrentHP <= 0) RemoveUnitFromBoard(tile, victim, tile.OverlayOwnerPlayerIndex);
        }

        /// <summary>The fire_entry choice: (with Stone) 0 = pay 1 Stone and put the Fire Tile out; otherwise the unit picked takes the 1 HP.</summary>
        private void ResolveFireEntry(PlayerState p, PendingChoiceState c, int option)
        {
            if (!Board.TryGetValue(c.Coord, out var tile)) return;
            int pick = option - c.Number;
            string id = pick >= 0 && pick < c.UnitIds.Count ? c.UnitIds[pick] : c.UnitIds.FirstOrDefault();
            var victim = tile.Units.FirstOrDefault(u => u.InstanceId == id) ?? tile.Units.FirstOrDefault(u => c.UnitIds.Contains(u.InstanceId));
            if (tile.Overlay != FactionOverlayTileType.Fire || victim == null) return;
            if (c.Number == 1 && option == 0 && p.ResourcePile.Contains(ResourceType.Stone))
            {
                RemoveResources(p, ResourceType.Stone, 1);
                int sq = tile.OverlayOwnerPlayerIndex;
                RemoveFireTile(tile);   // whatever the fire was covering comes back
                Log($"{p.DisplayName} paid 1 Stone to put out the Fire Tile at {tile.Coord}.");   // no Authority for it since 0.8.22
                if (sq >= 0 && sq < Players.Count)
                    Reaction(Players[sq], "Fire Tile", $"{p.DisplayName} smothered your Fire Tile at {tile.Coord} with 1 Stone instead of taking the damage.");
                return;
            }
            FireEntryHurt(tile, victim);
        }

        /// <summary>Moves units by an effect (not a Move action), keeping guest status and Tanuki coins right.</summary>
        private void RelocateUnits(HexTileState from, HexTileState to, List<UnitInstance> units, TravelKind kind = TravelKind.Walk)
        {
            // The Briar's plants can't be moved onto anything but a forest or Fallen Leaves tile: they stay where they are
            if (!IsBriarGround(to) && units.Any(IsPlant))
                units = units.Where(u => !IsPlant(u)).ToList();
            foreach (var u in units)
            {
                from.Units.Remove(u);
                to.Units.Add(u);
                u.IsGuest = BecomesGuestOnArrival(to, u.OwnerPlayerIndex, u.Definition.Id);
                NoteTravel(u, from.Coord, to.Coord, kind);
            }
            if (units.Any(u => u.Definition.Id == "riverkeeper")) WelcomeGuestsAtRiverkeeper(to);
            var tanukiMover = units.FirstOrDefault(u => u.Faction == FactionId.TroubleMakingTanukis);
            if (tanukiMover != null && !from.Units.Any(u => u.OwnerPlayerIndex == tanukiMover.OwnerPlayerIndex))
                MoveAndScoreTanukiCoin(from, to, tanukiMover.OwnerPlayerIndex);
            // pushed: another player's units moved onto a tile by an effect set off what's there, as if they had walked in
            // (a hidden Fallen Leaves tile flips, a Shiny Token is picked up, a Fire Tile burns them)
            foreach (var seat in units.Where(u => to.Units.Contains(u) && u.OwnerPlayerIndex != CurrentTurnPlayerIndex).Select(u => u.OwnerPlayerIndex).Distinct().ToList())
            {
                FlipFallenLeaves(to, seat, true);
                ShinyPickUp(Players[seat], to, units.Where(u => u.OwnerPlayerIndex == seat).ToList());
                if (Players[seat].Faction.Id != FactionId.FirestartingSquirrels)
                    ApplyFireEntryDamage(to, units.Where(u => u.OwnerPlayerIndex == seat).ToList(), CurrentTurnPlayerIndex, true);
            }
        }

        /// <summary>Whether an effect may move this unit (Platy-Pope, Trap Leaves, War Axe Curly Tail).</summary>
        private bool CanBeMovedByEnemyEffect(UnitInstance u)
        {
            if (u.Definition.Id == "platy_pope") return false;
            if (u.TrapLeafTurnsRemaining > 0 || (u.CannotMoveThisTurn && u.IsTrapped)) return false;
            if (u.Definition.Id == "curly_tail" && u.EquippedItems.Any(e => e.Id == "golden_war_axe")) return false;
            return true;
        }

        /// <summary>Removes an isolated building or token by an ability and scores it (Part 7 and Part 13).</summary>
        private void RemoveStructureForAuthority(HexTileState tile, TokenInstance token, bool building, PlayerState remover)
        {
            int crusade = remover.Faction.Id == FactionId.PlatypusPapacy && remover.CrusadeActive ? 1 : 0;
            if (building && tile.Building != null)
            {
                Log($"{remover.DisplayName} removed {Players[tile.Building.OwnerPlayerIndex].DisplayName}'s {tile.Building.Type} at {tile.Coord}.");
                if (tile.Building.Type == BuildingType.Wallow)
                    EndGuestStatus(tile.Units.Where(u => u.OwnerPlayerIndex == remover.PlayerIndex), "destroyed a Wallow");
                int worth = BuildingWorth(tile.Building);
                NoteBuildingDestroyed(tile);
                tile.Building = null;
                AwardAuthority(remover.PlayerIndex, worth + crusade, "Removed an enemy building");
            }
            else if (token != null && token.Type != TokenType.Coin)   // Coin Tokens are never destroyed
            {
                tile.Tokens.Remove(token);
                AwardAuthority(remover.PlayerIndex, 1 + crusade, $"Removed an enemy {TokenNames.Of(token.Type)} Token");
            }
        }

        /// <summary>Equips an equipment card to a unit (Curly Tail's Forge, Necro-mouser equipment).</summary>
        private void EquipUnit(PlayerState p, UnitInstance target, EquipmentDef eq)
        {
            SpendResources(p, eq.Cost);
            target.EquippedItems.Add(eq);
            if (eq.BonusHP > 0)
            {
                target.MaxHP += eq.BonusHP;
                target.CurrentHP = eq.Id == "tyrants_crown" ? target.MaxHP   // Tyrant's Crown heals Curly Tail to full
                                 : Mathf.Min(target.MaxHP, target.CurrentHP + eq.BonusHP);
                if (eq.Id == "tyrants_crown") Log($"Tyrant's Crown: Curly Tail is healed to {target.CurrentHP}/{target.MaxHP} HP.");
            }
            if (eq.AuthorityOnCraft > 0 && !p.CraftedGoldenItemIds.Contains(eq.Id))
            {
                p.CraftedGoldenItemIds.Add(eq.Id);
                AwardAuthority(p.PlayerIndex, eq.AuthorityOnCraft, $"Forged {eq.Name}");
            }
            Log($"{p.DisplayName} crafted {eq.Name} and equipped it to {target.Definition.Name}.");
        }

        private int EquippedOnBoard(PlayerState p, string eqId) =>
            AllUnits.Where(u => u.OwnerPlayerIndex == p.PlayerIndex).Sum(u => u.EquippedItems.Count(e => e.Id == eqId));

        private bool CanTakeEquipment(UnitInstance u, EquipmentDef eq)
        {
            if (u.Definition.Id != eq.TargetUnitId) return false;
            if (u.EquippedItems.Count(e => e.Id == eq.Id) >= eq.MaxPerUnit) return false;
            // Vanguard: only one Helmet or Shield per turn
            if (u.Definition.Id == "the_vanguard" && Uses("vanguard_equip:" + u.InstanceId) > 0) return false;
            return true;
        }

        // Thistle Barrage scores 1 Authority for every 2 HP it deals in a turn
        private void ScoreThistleDamage(PlayerState p, int newHits)
        {
            // Rapidfire rounds up (the 1st, 3rd, 5th HP of a round each score)
            int up = AllAtOnce ? 1 : 0;
            int before = (Uses("barrage_hp") + up) / 2;
            MarkUsed("barrage_hp", newHits);
            int gain = (Uses("barrage_hp") + up) / 2 - before;
            if (gain > 0) AwardAuthority(p.PlayerIndex, gain, "Thistle Barrage (every 2 HP dealt)");
        }

        private static readonly string[] ResName = { "Wood", "Stone", "Gold", "Charcoal" };

        // ------------------------------------------------------------------
        // THE ABILITIES
        // ------------------------------------------------------------------

        private List<AbilitySpec> BuildAbilitySpecs(PlayerState p)
        {
            var L = new List<AbilitySpec>();
            int me = p.PlayerIndex;
            switch (p.Faction.Id)
            {
                case FactionId.CurlyTail: AddCurlyTail(L, p, me); break;
                case FactionId.HordeOfTheMillions: AddHorde(L, p, me); break;
                case FactionId.PlatypusPapacy: AddPapacy(L, p, me); break;
                case FactionId.TroubleMakingTanukis: AddTanukis(L, p, me); break;
                case FactionId.Necromouser: AddNecromouser(L, p, me); break;
                case FactionId.FirestartingSquirrels: AddSquirrels(L, p, me); break;
                case FactionId.CapybaraCaravan: AddCapybara(L, p, me); AddRiverkeeperPact(L, p, me); break;
                case FactionId.BriaredFlower: AddBriar(L, p, me); break;
                case FactionId.GoatCabal: AddGoat(L, p, me); break;
                case FactionId.CarnivorousQueen: AddQueen(L, p, me); break;
                case FactionId.GlacierKingdom: AddGlacier(L, p, me); break;
                case FactionId.Kaiser: AddKaiser(L, p, me); break;
                case FactionId.Cockatrice: AddCockatrice(L, p, me); break;
                case FactionId.ToadstoolApothecaries: AddApothecary(L, p, me); break;
                case FactionId.ShrewdNegotiators: AddNegotiators(L, p, me); break;
            }
            AddBorrowedAbilities(L, p, me);
            AddGeneral(L, p, me);
            AddRoadRemoval(L, p, me);
            AddShinyPassing(L, p, me);
            AddShrewdDeals(L, p, me);
            AddSappers(L, p, me);
            AddBandits(L, p, me);
            AddStallPurchase(L, p, me);
            AddWallAttack(L, p, me);
            AddTradedGoods(L, p, me);
            return L;
        }

        // ---------------- stolen units' own abilities ----------------
        /// <summary>The abilities a unit carries with it when another player owns it (a Contracted unit from the stall).</summary>
        public static readonly Dictionary<string, string[]> UnitAbilityIds = new Dictionary<string, string[]>
        {
            { "warband", new[] { "loyalty" } }, { "curly_tail", new[] { "taunt", "war_axe_battle" } },
            { "millions", new[] { "gluttony" } }, { "king_of_the_millions", new[] { "rabbit_hill" } },
            { "crusader", new[] { "holy_relic" } },
            { "tanuki", new[] { "scampering", "switcheroo" } }, { "band_of_troublemakers", new[] { "belly_drums", "taiko_drum", "switcheroo" } },
            { "skeleton", new[] { "bad_news" } }, { "the_bloat", new[] { "necrosis" } },
            { "squirrel", new[] { "craft_firestarter", "firestarter" } }, { "pyromaniac", new[] { "flameweaver", "pyromancy" } },
            { "capybara", new[] { "capy_forage" } }, { "capybara_trader", new[] { "peddling", "dredge" } },
            { "riverkeeper", new[] { "riverkeeper_rejuvenate", "riverkeeper_pact", "rk_deluge", "rk_gracious_host", "rk_retribution" } },
            { "thorned_seed", new[] { "bloom", "half_bloom" } }, { "blooming_briar", new[] { "barrage", "barrage_clear", "lashing", "wither" } },
            { "goat", new[] { "invocation", "canto_inferno" } }, { "faust", new[] { "bargain" } }, { "the_midian", new[] { "all_turns_to_gold" } },
            { "serpentine_sovereign", new[] { "royal_decree" } }, { "lord_of_war", new[] { "onslaught" } },
            { "carnivorous_queen", new[] { "ensnare" } },
            { "penguin", new[] { "slide" } }, { "emperor_penguin", new[] { "deep_sea_fishing" } },
            { "archer", new[] { "volley" } }, { "bombard", new[] { "siege" } },
            { "cockatrice", new[] { "oh_shiny" } }, { "toad_alchemist", new[] { "croak" } },
            { "mole", new[] { "abduction" } }, { "shrew", new[] { "bounty" } },
        };

        /// <summary>The live abilities this unit gives its owner right now (name, what it does, and whether it can be used now).</summary>
        public List<FactionAbility> AbilitiesOfUnit(UnitInstance u)
        {
            var res = new List<FactionAbility>();
            if (u == null || u.OwnerPlayerIndex < 0 || u.OwnerPlayerIndex >= Players.Count) return res;
            if (!UnitAbilityIds.TryGetValue(u.Definition.Id, out var ids)) return res;
            try { res.AddRange(GetFactionAbilities(Players[u.OwnerPlayerIndex]).Where(a => ids.Any(i => a.Id == i))); } catch { }
            return res;
        }

        /// <summary>A Contracted unit (bought from the stall) keeps its own abilities. Its old faction's abilities are built for
        /// its new owner and only that unit's ones are kept; each still checks every requirement (its own pieces, tiles, costs),
        /// so it works only when the new owner meets them.</summary>
        private void AddBorrowedAbilities(List<AbilitySpec> L, PlayerState p, int me)
        {
            var mine = AllUnits.Where(u => u.OwnerPlayerIndex == me && u.Contracted && u.Definition.Faction != p.Faction.Id).ToList();
            if (mine.Count == 0) return;
            foreach (var grp in mine.GroupBy(u => u.Definition.Faction))
            {
                var want = new HashSet<string>(grp.SelectMany(u => UnitAbilityIds.TryGetValue(u.Definition.Id, out var ids) ? ids : new string[0]));
                if (want.Count == 0) continue;
                var tmp = new List<AbilitySpec>();
                try
                {
                    switch (grp.Key)
                    {
                        case FactionId.CurlyTail: AddCurlyTail(tmp, p, me); break;
                        case FactionId.HordeOfTheMillions: AddHorde(tmp, p, me); break;
                        case FactionId.PlatypusPapacy: AddPapacy(tmp, p, me); break;
                        case FactionId.TroubleMakingTanukis: AddTanukis(tmp, p, me); break;
                        case FactionId.Necromouser: AddNecromouser(tmp, p, me); break;
                        case FactionId.FirestartingSquirrels: AddSquirrels(tmp, p, me); break;
                        case FactionId.CapybaraCaravan: AddCapybara(tmp, p, me); AddRiverkeeperPact(tmp, p, me); break;
                        case FactionId.BriaredFlower: AddBriar(tmp, p, me); break;
                        case FactionId.GoatCabal: AddGoat(tmp, p, me); break;
                        case FactionId.CarnivorousQueen: AddQueen(tmp, p, me); break;
                        case FactionId.GlacierKingdom: AddGlacier(tmp, p, me); break;
                        case FactionId.Kaiser: AddKaiser(tmp, p, me); break;
                        case FactionId.Cockatrice: AddCockatrice(tmp, p, me); break;
                        case FactionId.ToadstoolApothecaries: AddApothecary(tmp, p, me); break;
                        case FactionId.ShrewdNegotiators: AddNegotiators(tmp, p, me); break;
                    }
                }
                catch (Exception e) { Debug.LogWarning($"[Abilities] Couldn't build a stolen unit's abilities: {e.Message}"); continue; }
                foreach (var s in tmp)
                {
                    if (!want.Contains(s.Id) || L.Any(x => x.Id == s.Id)) continue;
                    var check = s.Check;
                    s.Check = pl => { try { return check?.Invoke(pl); } catch { return "This stolen unit can't use that right now."; } };
                    s.Name += " (stolen)";
                    L.Add(s);
                }
            }
        }

        // ---------------- Curly Tail's Warband ----------------
        private void AddCurlyTail(List<AbilitySpec> L, PlayerState p, int me)
        {
            // Golden War Axe: once per turn, a free Battle that includes Curly Tail
            var ctUnit = AllUnits.FirstOrDefault(u => u.OwnerPlayerIndex == me && u.Definition.Id == "curly_tail");
            if (ctUnit != null && ctUnit.EquippedItems.Any(e => e.Id == "golden_war_axe"))
                L.Add(new AbilitySpec
                {
                    Id = "war_axe_battle", Name = "Golden War Axe: free Battle", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                    Summary = "Once per turn: start a Battle on Curly Tail's tile (it costs no action). Curly Tail fights in it.",
                    Check = pl =>
                    {
                        if (Uses("war_axe_battle") > 0) return "Already used this turn.";
                        var t = TileOf(pl, "curly_tail");
                        return t != null && Players.Any(x => x.PlayerIndex != me && HasDefenderOn(t, x.PlayerIndex)) ? null : "No enemy to battle on Curly Tail's tile.";
                    },
                    Choices = (pl, a, b) =>
                    {
                        var t = TileOf(pl, "curly_tail");
                        return Players.Where(x => x.PlayerIndex != me && HasDefenderOn(t, x.PlayerIndex)).Select(x => $"Attack {x.DisplayName}").ToList();
                    },
                    Run = (pl, a, b, o) =>
                    {
                        var t = TileOf(pl, "curly_tail");
                        var foes = Players.Where(x => x.PlayerIndex != me && HasDefenderOn(t, x.PlayerIndex)).ToList();
                        if (foes.Count == 0) return false;
                        MarkUsed("war_axe_battle");
                        TryBattleOnTile(t.Coord, foes[Mathf.Clamp(o, 0, foes.Count - 1)].PlayerIndex, consumesMainPhaseAction: false);
                        return true;
                    }
                });

            // (Supply Line was removed from Curly Tail's Warband; War Parties still link to each other.)

            foreach (var eq in p.Faction.Equipment)
            {
                var e = eq;
                L.Add(new AbilitySpec
                {
                    Id = "forge:" + e.Id, Name = "Forge " + e.Name, Phase = TurnPhase.ExcavationPhase, Target = AbilityTarget.None,
                    Summary = $"Free craft, once per Excavation phase while Curly Tail is on the board: pay {e.Cost} and equip it to Curly Tail. {e.EffectText}",
                    Check = pl =>
                    {
                        if (Uses("forge") > 0) return "You already forged this Excavation phase.";
                        var ct = AllUnits.FirstOrDefault(u => u.OwnerPlayerIndex == me && u.Definition.Id == "curly_tail");
                        if (ct == null) return "Curly Tail isn't on the board.";
                        if (ct.EquippedItems.Any(x => x.Id == e.Id)) return "Curly Tail already has one.";
                        return CanAfford(pl, e.Cost) ? null : $"Costs {e.Cost}.";
                    },
                    Run = (pl, a, b, o) =>
                    {
                        var ct = AllUnits.First(u => u.OwnerPlayerIndex == me && u.Definition.Id == "curly_tail");
                        EquipUnit(pl, ct, e);
                        MarkUsed("forge");
                        return true;
                    }
                });
            }

            L.Add(new AbilitySpec
            {
                Id = "taunt", Name = "Taunt", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Thirst for Glory 3+, once per Main phase: move 1 enemy basic unit within 2 tiles of Curly Tail 1 tile closer. If it lands on his tile, start a free battle against its faction.",
                Prompt1 = "Click a tile within 2 of Curly Tail that has an enemy basic unit.",
                Check = pl => pl.CurlyTailThirstForGlory < 3 ? "Needs Thirst for Glory level 3." :
                              Uses("taunt") > 0 ? "Already used this Main phase." :
                              !OnBoard(pl, "curly_tail") ? "Curly Tail isn't on the board." : null,
                Legal1 = (pl, t) =>
                {
                    var ct = TileOf(pl, "curly_tail");
                    if (ct == null) return false;
                    int d = HexCoord.Distance(ct.Coord, t.Coord);
                    return d >= 1 && d <= 2 && t.Units.Any(u => u.OwnerPlayerIndex != me && !u.Definition.IsSpecialUnit && CanBeMovedByEnemyEffect(u));
                },
                Choices = (pl, a, b) => Board.TryGetValue(a, out var t)
                    ? t.Units.Where(u => u.OwnerPlayerIndex != me && !u.Definition.IsSpecialUnit && CanBeMovedByEnemyEffect(u))
                             .Select(u => $"{u.Definition.Name} ({Players[u.OwnerPlayerIndex].DisplayName}, {u.CurrentHP} HP)").ToList()
                    : new List<string>(),
                Run = (pl, a, b, o) =>
                {
                    var from = Board[a];
                    var ct = TileOf(pl, "curly_tail");
                    var targets = from.Units.Where(u => u.OwnerPlayerIndex != me && !u.Definition.IsSpecialUnit && CanBeMovedByEnemyEffect(u)).ToList();
                    var victim = targets[Mathf.Clamp(o, 0, targets.Count - 1)];
                    HexTileState dest = HexCoord.Distance(a, ct.Coord) == 1 ? ct
                        : Neighbors(from).FirstOrDefault(n => HexCoord.Distance(n.Coord, ct.Coord) == 1 && CanAddUnitToTile(n, victim.OwnerPlayerIndex));
                    if (dest == null || !CanAddUnitToTile(dest, victim.OwnerPlayerIndex)) { Log("Taunt: no room to pull that unit closer."); return false; }
                    MarkUsed("taunt");
                    RelocateUnits(from, dest, new List<UnitInstance> { victim });   // a Fire Tile there burns it (pushed)
                    Log($"Curly Tail taunted {victim.Definition.Name} to {dest.Coord}.");
                    if (dest == ct && dest.Units.Contains(victim))
                        TryBattleOnTile(ct.Coord, victim.OwnerPlayerIndex, consumesMainPhaseAction: false);
                    return true;
                }
            });

            // Loyalty (Warbands, free, once per Main phase): every Warband on one tile steps 1 tile closer to Curly Tail
            Func<HexTileState> curlyTile = () => TileOf(p, "curly_tail");
            Func<HexTileState, List<HexTileState>> loyalSteps = t =>
            {
                var ct = curlyTile();
                if (ct == null || t == ct) return new List<HexTileState>();
                int d = HexCoord.Distance(t.Coord, ct.Coord);
                return t.Coord.GetNeighbors().Where(n => Board.ContainsKey(n) && HexCoord.Distance(n, ct.Coord) < d && WallBetween(t.Coord, n) == null &&
                                                         CanAddUnitToTile(Board[n], me))
                                             .Select(n => Board[n]).ToList();
            };
            Func<HexTileState, List<UnitInstance>> loyalWarbands = t => t.Units.Where(u => u.OwnerPlayerIndex == me && u.Definition.Id == "warband" && !u.IsTrapped && !u.CannotMoveThisTurn && u.StimTurns != 1).ToList();
            L.Add(new AbilitySpec
            {
                Id = "loyalty", Name = "Loyalty (Warbands)", Phase = TurnPhase.MainPhase, Target = AbilityTarget.TwoTiles,
                Summary = "Free (no action), once per Main phase: every Warband on one tile moves 1 tile closer to Curly Tail (never onto an illegal tile or past the stacking limit).",
                Prompt1 = "Click a tile with Warbands.",
                Prompt2 = "Click the tile 1 step closer to Curly Tail.",
                Check = pl => Uses("loyalty") > 0 ? "Already used this Main phase." : curlyTile() == null ? "Curly Tail isn't on the board." :
                              Board.Values.Any(t => loyalWarbands(t).Count > 0 && loyalSteps(t).Count > 0) ? null : "No Warband can step closer to Curly Tail.",
                Legal1 = (pl, t) => loyalWarbands(t).Count > 0 && loyalSteps(t).Count > 0,
                Legal2 = (pl, t1, t2) => loyalSteps(t1).Contains(t2),
                Run = (pl, a, b, o) =>
                {
                    var from = Board[a]; var to = Board[b];
                    if (!loyalSteps(from).Contains(to)) return false;
                    var go = loyalWarbands(from).Take(Mathf.Max(0, RoomOnTile(to, me))).ToList();
                    if (go.Count == 0) return false;
                    MarkUsed("loyalty");
                    foreach (var u in go) { from.Units.Remove(u); to.Units.Add(u); NoteTravel(u, a, b); }
                    ApplyFireEntryDamage(to, go, me);
                    Log($"Loyalty: {go.Count} Warband unit(s) closed ranks from {a} toward Curly Tail ({b}).");
                    return true;
                }
            });
        }

        // ---------------- Horde of Millions ----------------
        /// <summary>Disruption, after the player picked its 2 resources: burn the chosen Excavation card and 1 random card from each other player.</summary>
        private void FinishDisruption(PlayerState pl, int o, bool burnedGold)
        {
            int me = pl.PlayerIndex;
            bool gold = burnedGold;
            if (AllAtOnce && RelicDeck.Count > 0)
            {
                // Rapidfire has no Excavation Area: Disruption burns the top card of the relic deck instead
                var top = DrawRelicCard();
                if (top != null)
                {
                    BurnedRelics.Add(top);
                    Log($"Disruption burned {top.Name} from the top of the relic deck.");
                    SquirrelsBurnedRelic(pl, top);
                }
            }
            else if (ExcavationArea.Count > 0)
            {
                var card = ExcavationArea[Mathf.Clamp(o, 0, ExcavationArea.Count - 1)];
                ExcavationArea.Remove(card);
                BurnedRelics.Add(card);
                Log($"Disruption burned {card.Name} from the Excavation Area.");
                SquirrelsBurnedRelic(pl, card);
            }
            if (gold) AwardAuthority(me, 1, "Disruption burned Gold");
        }

        /// <summary>The Squirrels burned a relic card: 1 Authority if it costs Gold to craft.</summary>
        private void SquirrelsBurnedRelic(PlayerState pl, RelicCardDef card)
        {
            if (pl.Faction.Id == FactionId.FirestartingSquirrels && card != null && card.Cost.Gold > 0)
                AwardAuthority(pl.PlayerIndex, 1, $"Burned {card.Name}, a relic that costs Gold");
        }

        private static readonly ResourceType[] ResourceChoiceOrder = { ResourceType.Wood, ResourceType.Stone, ResourceType.Gold, ResourceType.Charcoal };

        /// <summary>One option per resource kind (Wood, Stone, Gold, Charcoal), enabled where the player has one.</summary>
        private void AddResourceOptions(PendingChoiceState c, PlayerState p)
        {
            foreach (var r in ResourceChoiceOrder)
            {
                int n = p.ResourcePile.Count(x => x == r);
                AddOption(c, $"{r} (you have {n})", n > 0);
            }
        }

        private static ResourceType ResourceForOption(int option) => ResourceChoiceOrder[Mathf.Clamp(option, 0, ResourceChoiceOrder.Length - 1)];

        private void AddHorde(List<AbilitySpec> L, PlayerState p, int me)
        {
            L.Add(new AbilitySpec
            {
                Id = "gluttony", Name = "Other People's Gluttony", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Free craft during your Main phase: discard 1 Gold to place a Gluttony Token on a tile with a Millions unit. Once per turn in your End phase, a Gluttony Token lures 1 enemy unit from an adjacent tile onto it, and that unit fights your Millions there in a free battle.",
                Prompt1 = "Click a tile with your Millions units.",
                Check = pl => Count(pl, ResourceType.Gold) < 1 ? "Needs 1 Gold." :
                              TokenSupplyLeft(pl, TokenType.Gluttony) <= 0 ? "No Gluttony Tokens left in your supply." : null,
                Legal1 = (pl, t) => Has(t, pl, "millions") && CanPlaceTokenOn(t, TokenType.Gluttony),
                Run = (pl, a, b, o) =>
                {
                    RemoveResources(pl, ResourceType.Gold, 1);
                    PlaceToken(a, TokenType.Gluttony, pl);
                    Log($"{pl.DisplayName} placed a Gluttony Token at {a}.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "summon_king", Name = "Summon King of the Millions", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "When the King isn't on the board: discard 1 Gold, 1 Stone and 1 Wood to place the King on a tile with a Burrow. Spread the Fun: every other player draws 1 Forage card.",
                Prompt1 = "Click one of your Burrow tiles.",
                Check = pl => OnBoard(pl, "king_of_the_millions") ? "The King is already on the board." :
                              !CanAfford(pl, new ResourceCost(wood: 1, stone: 1, gold: 1)) ? "Needs 1 Gold, 1 Stone and 1 Wood." : null,
                Legal1 = (pl, t) => t.Building != null && t.Building.Type == BuildingType.Burrow && t.Building.OwnerPlayerIndex == me && CanAddUnitToTile(t, me),
                Run = (pl, a, b, o) =>
                {
                    SpendResources(pl, new ResourceCost(wood: 1, stone: 1, gold: 1));
                    pl.KingOfTheMillionsSummonedOnce = true;
                    SpawnUnit(a, "king_of_the_millions", pl, 1);
                    Log($"{pl.DisplayName} summoned the King of the Millions at {a}. Spread the Fun!");
                    foreach (var op in Players.Where(x => x.PlayerIndex != me)) DrawAndResolveForageCard(op, "the King of the Millions was summoned (Spread the Fun: every other player draws 1 Forage card).");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "rabbit_hill", Name = "Multiply", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Once per Main phase, with the King on the board: place 1 Millions unit on any tile.",
                Prompt1 = "Click any tile with room for a Millions unit.",
                Check = pl => Uses("rabbit_hill") > 0 ? "Already used this Main phase." :
                              !OnBoard(pl, "king_of_the_millions") ? "The King isn't on the board." :
                              UnitSupplyLeft(pl, "millions") <= 0 ? "No Millions units left in your supply." : null,
                Legal1 = (pl, t) => CanAddUnitToTile(t, me),
                Run = (pl, a, b, o) =>
                {
                    SpawnUnit(a, "millions", pl, 1);
                    MarkUsed("rabbit_hill");
                    Log($"Multiply: 1 Millions unit appeared at {a}.");
                    return true;
                }
            });
        }

        // ---------------- Platypus Papacy ----------------
        private void AddPapacy(List<AbilitySpec> L, PlayerState p, int me)
        {
            L.Add(new AbilitySpec
            {
                Id = "alms", Name = "Alms", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = "Once per Main phase, with the Platy-Pope on the board and 5 Faith: raise the Platy-Pope 1 level, gain 3 Authority, reset Faith to 0 and enter a Crusade for your next 2 turns.",
                Check = pl => Uses("alms") > 0 ? "Already used this Main phase." :
                              !OnBoard(pl, "platy_pope") ? "Platy-Pope isn't on the board." :
                              pl.PlatypusFaith < 5 ? $"Needs 5 Faith (you have {pl.PlatypusFaith})." :
                              pl.PlatyPopeLevel >= 5 ? "Platy-Pope is already level 5." : null,
                Run = (pl, a, b, o) =>
                {
                    MarkUsed("alms");
                    pl.PlatypusFaith = 0;
                    pl.PlatyPopeLevel = Mathf.Min(5, pl.PlatyPopeLevel + 1);
                    pl.CrusadeTurnsRemaining += 2; // Crusades stack
                    AwardAuthority(me, 3, $"Alms (Platy-Pope now level {pl.PlatyPopeLevel})");
                    Log($"{pl.DisplayName} enters a Crusade for their next 2 turns ({pl.CrusadeTurnsRemaining} Crusade turns banked).");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "indulgences", Name = "Indulgences", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = "Discard 1 Gold to gain 2 Faith (Faith above 5 is lost).",
                Check = pl => Count(pl, ResourceType.Gold) < 1 ? "Needs 1 Gold." : pl.PlatypusFaith >= 5 ? "Your Faith is already 5." : null,
                Run = (pl, a, b, o) =>
                {
                    RemoveResources(pl, ResourceType.Gold, 1);
                    pl.PlatypusFaith = Mathf.Min(5, pl.PlatypusFaith + 2);
                    Log($"{pl.DisplayName} sold Indulgences: Faith {pl.PlatypusFaith}/5.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "holy_relic", Name = "Holy Relic Token", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = "Once per Main phase with a Crusader on the board: discard 1 Wood, 1 Stone and 1 Gold to place a Holy Relic Token on the Citadel's tile and gain 1 Authority. Each gives 1 Faith in your End phase.",
                Check = pl =>
                {
                    if (Uses("holy_relic") > 0) return "Already used this Main phase.";
                    if (!OnBoard(pl, "crusader")) return "Needs a Crusader on the board.";
                    var cit = Board.Values.FirstOrDefault(t => t.Building != null && t.Building.Type == BuildingType.TheCitadel && t.Building.OwnerPlayerIndex == me);
                    if (cit == null) return "The Citadel isn't on the board.";
                    if (!CanPlaceTokenOn(cit, TokenType.HolyRelic)) return "The Citadel's tile already has 2 tokens.";
                    if (TokenSupplyLeft(pl, TokenType.HolyRelic) <= 0) return "Both Holy Relic Tokens are on the board.";
                    return CanAfford(pl, new ResourceCost(wood: 1, stone: 1, gold: 1)) ? null : "Needs 1 Wood, 1 Stone and 1 Gold.";
                },
                Run = (pl, a, b, o) =>
                {
                    var cit = Board.Values.First(t => t.Building != null && t.Building.Type == BuildingType.TheCitadel && t.Building.OwnerPlayerIndex == me);
                    SpendResources(pl, new ResourceCost(wood: 1, stone: 1, gold: 1));
                    PlaceToken(cit.Coord, TokenType.HolyRelic, pl);
                    MarkUsed("holy_relic");
                    AwardAuthority(me, 1, "Enshrined a Holy Relic Token");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "crucifixion", Name = "Crucifixion (Level 3)", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Platy-Pope level 3+, once per turn: remove 1 of your Pilgrims from the board to gain 1 Faith (Faith above 5 is lost).",
                Prompt1 = "Click a tile with your Pilgrim.",
                Check = pl => pl.PlatyPopeLevel < 3 ? "Needs Platy-Pope level 3." : Uses("crucifixion") > 0 ? "Crucifixion is once per turn and you already used it." : pl.PlatypusFaith >= 5 ? "Your Faith is already 5." :
                              !OnBoard(pl, "pilgrim") ? "No Pilgrim on the board." : null,
                Legal1 = (pl, t) => Has(t, pl, "pilgrim"),
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    var pil = t.Units.First(u => u.OwnerPlayerIndex == me && u.Definition.Id == "pilgrim");
                    t.Units.Remove(pil);   // returned to the supply, not removed by an enemy
                    MarkUsed("crucifixion");
                    pl.PlatypusFaith = Mathf.Min(5, pl.PlatypusFaith + 1);
                    Log($"{pl.DisplayName} used Crucifixion on a Pilgrim at {a}: Faith {pl.PlatypusFaith}/5.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "convert", Name = "Conversion (Level 4)", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Platy-Pope level 4+: spend 2 Faith to remove 1 enemy basic unit on a tile with a Crusader, then place a Pilgrim there.",
                Prompt1 = "Click a tile with your Crusader and an enemy basic unit.",
                Check = pl => pl.PlatyPopeLevel < 4 ? "Needs Platy-Pope level 4." : pl.PlatypusFaith < 2 ? "Needs 2 Faith." : null,
                Legal1 = (pl, t) => Has(t, pl, "crusader") && t.Units.Any(u => u.OwnerPlayerIndex != me && !u.Definition.IsSpecialUnit),
                Choices = (pl, a, b) => Board.TryGetValue(a, out var t)
                    ? t.Units.Where(u => u.OwnerPlayerIndex != me && !u.Definition.IsSpecialUnit).Select(u => u.OwnerPlayerIndex).Distinct()
                           .Select(s => $"Convert a {t.Units.First(u => u.OwnerPlayerIndex == s && !u.Definition.IsSpecialUnit).Definition.Name} ({Players[s].DisplayName})").ToList()
                    : new List<string>(),
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    var owners = t.Units.Where(u => u.OwnerPlayerIndex != me && !u.Definition.IsSpecialUnit).Select(u => u.OwnerPlayerIndex).Distinct().ToList();
                    int seat = owners[Mathf.Clamp(o, 0, owners.Count - 1)];
                    var victim = t.Units.First(u => u.OwnerPlayerIndex == seat && !u.Definition.IsSpecialUnit);
                    pl.PlatypusFaith -= 2;
                    RemoveUnitFromBoard(t, victim, me);
                    SpawnUnit(a, "pilgrim", pl, 1);
                    Log($"{pl.DisplayName} converted {Players[seat].DisplayName}'s {victim.Definition.Name} at {a} into a Pilgrim.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "faith_authority", Name = "Faith to Authority (Level 5)", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = "Platy-Pope level 5, once per turn: remove 5 Faith to gain 1 Authority.",
                Check = pl => pl.PlatyPopeLevel < 5 ? "Needs Platy-Pope level 5." : Uses("faith_authority") > 0 ? "Already used this turn." :
                              pl.PlatypusFaith < 5 ? "Needs 5 Faith." : null,
                Run = (pl, a, b, o) =>
                {
                    pl.PlatypusFaith -= 5;
                    MarkUsed("faith_authority");
                    AwardAuthority(me, 1, "Level 5: 5 Faith");
                    return true;
                }
            });
        }

        // ---------------- Trouble Making Tanukis ----------------
        private void AddTanukis(List<AbilitySpec> L, PlayerState p, int me)
        {
            Func<HexTileState, bool> ownShrine = t => t.Building != null && t.Building.Type == BuildingType.Shrine && t.Building.OwnerPlayerIndex == me;

            L.Add(new AbilitySpec
            {
                Id = "scampering", Name = "Scampering", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Once per Main phase: place a random Fallen Leaves tile on a forest tile with a Tanuki unit or the Band of Troublemakers.",
                Prompt1 = "Click a forest tile with your Tanuki units or the Band.",
                Check = pl => Uses("scampering") > 0 ? "Already used this Main phase." :
                              pl.FallenLeavesStack.Count == 0 ? "No Fallen Leaves tiles left in your supply." : null,
                Legal1 = (pl, t) => CanTakeForestOverlay(t) && (Has(t, pl, "tanuki") || Has(t, pl, "band_of_troublemakers")),
                Run = (pl, a, b, o) =>
                {
                    PlaceOverlayTile(a, FactionOverlayTileType.FallenLeaf_Unflipped, me);
                    MarkUsed("scampering");
                    Log($"{pl.DisplayName} placed a Fallen Leaves tile at {a} (Scampering).");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "belly_drums", Name = "Belly Drums", Phase = TurnPhase.DrawPhase, Target = AbilityTarget.Tile,
                Summary = "Once per Draw phase with the Band on the board: place a Fallen Leaves tile on up to 2 forest tiles that have a Coin Token and no enemy units (click them one at a time).",
                Prompt1 = "Click a forest tile with a Coin Token and no enemy units.",
                Check = pl => !OnBoard(pl, "band_of_troublemakers") ? "The Band isn't on the board." :
                              Uses("belly_drums") >= 2 ? "Already placed 2 tiles this Draw phase." :
                              pl.FallenLeavesStack.Count == 0 ? "No Fallen Leaves tiles left in your supply." : null,
                Legal1 = (pl, t) => CanTakeForestOverlay(t) && !HasEnemyUnits(t, me) && t.Tokens.Any(k => k.Type == TokenType.Coin),
                Run = (pl, a, b, o) =>
                {
                    PlaceOverlayTile(a, FactionOverlayTileType.FallenLeaf_Unflipped, me);
                    MarkUsed("belly_drums");
                    Log($"{pl.DisplayName} placed a Fallen Leaves tile at {a} (Belly Drums, {Uses("belly_drums")}/2).");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "summon_band", Name = "Summon A Band of Troublemakers", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "With 3+ Tanukis on one tile: remove 3 of them and discard 1 Gold to place the Band there. You can only have one Band at a time.",
                Prompt1 = "Click a tile with 3 or more of your Tanukis.",
                Check = pl => OnBoard(pl, "band_of_troublemakers") ? "You can only have one Band at a time." :
                              Count(pl, ResourceType.Gold) < 1 ? "Needs 1 Gold." : null,
                Legal1 = (pl, t) => t.Units.Count(u => u.OwnerPlayerIndex == me && u.Definition.Id == "tanuki") >= 3,
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    RemoveResources(pl, ResourceType.Gold, 1);
                    for (int i = 0; i < 3; i++) t.Units.Remove(t.Units.First(u => u.OwnerPlayerIndex == me && u.Definition.Id == "tanuki"));
                    SpawnUnit(a, "band_of_troublemakers", pl, 1);
                    Log($"{pl.DisplayName} formed A Band of Troublemakers at {a}.");
                    return true;
                }
            });

            // Taiko Drum (the Band, free, once per Main phase): a Tanuki within 3 tiles joins the Band's tile
            Func<HexTileState, bool> taikoFrom = t =>
            {
                var bt = TileOf(p, "band_of_troublemakers");
                if (bt == null || t == bt) return false;
                int d = HexCoord.Distance(t.Coord, bt.Coord);
                return d >= 1 && d <= 3 && t.Units.Any(u => u.OwnerPlayerIndex == me && u.Definition.Id == "tanuki" && !u.IsTrapped && !u.CannotMoveThisTurn) &&
                       CanAddUnitToTile(bt, me);
            };
            // Taiko Drum (an action again since 0.8.21) and Switcheroo
            AddTanukiDrum(L, p, me);
        }

        /// <summary>Bursting Into Bloom's 1 HP hit; removing the unit scores 1 Authority (once per turn).</summary>
        internal void BloomHit(HexTileState t, UnitInstance victim, int briar)
        {
            victim.CurrentHP -= 1;
            Log($"A Thorned Sapling burst at {t.Coord}: {victim.Definition.Name} took 1 HP.");
            if (victim.CurrentHP <= 0)
            {
                RemoveUnitFromBoard(t, victim, briar);
                if (Uses("bloom_scored") == 0) { MarkUsed("bloom_scored"); AwardAuthority(briar, 1, "Bursting Into Bloom removed an enemy unit"); }
            }
        }

        // ---------------- Necro-mouser ----------------
        private void AddNecromouser(List<AbilitySpec> L, PlayerState p, int me)
        {
            L.Add(new AbilitySpec
            {
                Id = "necrosis", Name = "Necrosis (explode a Bloat)", Phase = TurnPhase.DrawPhase, Target = AbilityTarget.Tile,
                Summary = "Draw phase only: explode a Bloat. It deals 1 HP to every enemy unit on its tile. Locket of Memory: also the adjacent tiles. Ring of Favor: +1 Authority and a Miasma Tile there, replacing any tile already there. A Bloat on a Glacier Tile can still explode." +
                          BloatGearNote(p),
                Prompt1 = "Click a tile with your Bloat. Red tiles show where its explosion hits.",
                // a Bloat frozen on a Glacier Tile can still explode (Necrosis works on Glacier Tiles)
                Check = pl => !OnBoard(pl, "the_bloat") ? "You don't control a Bloat right now. Summon the Bloat with Necromancy before you can explode it." : null,
                Legal1 = (pl, t) => t.Units.Any(u => u.OwnerPlayerIndex == me && u.Definition.Id == "the_bloat"),
                // more than one Bloat on the tile: the Necromouser player picks which one explodes
                Choices = (pl, a, b) => Board.TryGetValue(a, out var bt) && bt.Units.Count(u => u.OwnerPlayerIndex == me && u.Definition.Id == "the_bloat") > 1
                    ? bt.Units.Where(u => u.OwnerPlayerIndex == me && u.Definition.Id == "the_bloat").Select(u => "Explode the Bloat " + BloatGearLabel(u)).ToList()
                    : null,
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    var bloats = t.Units.Where(u => u.OwnerPlayerIndex == me && u.Definition.Id == "the_bloat").ToList();
                    var bloat = bloats[Mathf.Clamp(o, 0, bloats.Count - 1)];
                    bool locket = bloat.EquippedItems.Any(e => e.Id == "locket_of_memory");
                    bool ring = bloat.EquippedItems.Any(e => e.Id == "ring_of_favor");
                    t.Units.Remove(bloat); // exploding is not being removed by an enemy
                    var area = new List<HexTileState> { t };
                    if (locket) area.AddRange(Neighbors(t));
                    int hits = 0;
                    foreach (var at in area)
                        foreach (var enemy in at.Units.Where(u => u.OwnerPlayerIndex != me).ToList())
                        {
                            enemy.CurrentHP -= 1;
                            hits++;
                            if (enemy.CurrentHP <= 0) RemoveUnitFromBoard(at, enemy, me);
                        }
                    if (ring)
                    {
                        AwardAuthority(me, 1, "Ring of Favor explosion");
                        // the Miasma Tile replaces whatever tile is there, even another faction's unique tile
                        if (!IsMiasma(t) && MiasmaTilesLeft(pl) > 0)
                        {
                            if (t.Overlay != FactionOverlayTileType.None)
                            {
                                Log($"The Miasma swallowed the {t.Overlay} tile at {a}.");
                                t.Overlay = FactionOverlayTileType.None;
                                t.OverlayOwnerPlayerIndex = -1;
                            }
                            PlaceOverlayTile(a, FactionOverlayTileType.Miasma_Revealed, me);
                        }
                    }
                    Log($"Bloat exploded at {a}, hitting {hits} enemy unit(s) for 1 HP.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "arise", Name = "Arise", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Once per turn: spend 1 Dead from the Cauldron to summon 1 Skeleton on a Miasma Tile or on the Necromouser's tile.",
                Prompt1 = "Click a Miasma Tile or the Necromouser's tile.",
                Check = pl => Uses("arise") >= 1 ? "Already used this turn." : pl.NecromouserCauldronDeadCount < 1 ? "The Cauldron is empty." :
                              UnitSupplyLeft(pl, "skeleton") <= 0 ? "No Skeletons left in your supply." : null,
                Legal1 = (pl, t) => (IsMiasma(t) || t.Units.Any(u => u.OwnerPlayerIndex == me && u.Definition.Id == "necromouser")) && CanAddUnitToTile(t, me),
                Run = (pl, a, b, o) =>
                {
                    pl.NecromouserCauldronDeadCount--;
                    SpawnUnit(a, "skeleton", pl, 1);
                    MarkUsed("arise");
                    Log($"{pl.DisplayName} raised a Skeleton at {a} (Arise).");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "bad_news", Name = "Spread the Bad News", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Once per Main phase: remove 1 Skeleton from the board (not to the Cauldron) to place a Miasma Tile where it stood.",
                Prompt1 = "Click a tile with your Skeleton (and no other unique faction tile).",
                Check = pl => Uses("bad_news") > 0 ? "Already used this Main phase." : MiasmaTilesLeft(pl) <= 0 ? $"All {MiasmaSupply} Miasma Tiles are on the board." : null,
                Legal1 = (pl, t) => Has(t, pl, "skeleton") && t.Overlay == FactionOverlayTileType.None,
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    t.Units.Remove(t.Units.First(u => u.OwnerPlayerIndex == me && u.Definition.Id == "skeleton"));
                    PlaceOverlayTile(a, FactionOverlayTileType.Miasma_Revealed, me);
                    MarkUsed("bad_news");
                    Log($"{pl.DisplayName} spread a Miasma Tile to {a}.");
                    return true;
                }
            });

            foreach (var entry in new[] { ("the_bloat", "Bloat", 1), ("the_vanguard", "Vanguard", 3), ("the_brute", "Brute", 3) })
            {
                string uid = entry.Item1, uname = entry.Item2; int cost = entry.Item3;
                L.Add(new AbilitySpec
                {
                    Id = "summon:" + uid, Name = "Necromancy: " + uname, Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                    Summary = $"With the Necromouser on the board, one summon per turn: remove {cost} Dead from the Cauldron, gain {NecromancyAuthority} Authority and summon {uname} on his tile.",
                    Check = pl =>
                    {
                        var nt = TileOf(pl, "necromouser");
                        if (nt == null) return "Necromouser isn't on the board.";
                        if (Uses("necromancy") > 0) return "You already summoned this turn.";
                        if (pl.NecromouserCauldronDeadCount < cost) return $"Needs {cost} Dead in the Cauldron.";
                        if (UnitSupplyLeft(pl, uid) <= 0) return $"No {uname} left in your supply.";
                        return CanAddUnitToTile(nt, me) ? null : "Necromouser's tile is full (6 units).";
                    },
                    Run = (pl, a, b, o) =>
                    {
                        var nt = TileOf(pl, "necromouser");
                        pl.NecromouserCauldronDeadCount -= cost;
                        pl.NecromouserSpecialSummonsUsed++;
                        MarkUsed("necromancy");
                        SpawnUnit(nt.Coord, uid, pl, 1);
                        AwardAuthority(me, NecromancyAuthority, $"Necromancy: summoned {uname}");   // always 1 since 0.8.22
                        return true;
                    }
                });
            }

            foreach (var eq in p.Faction.Equipment)
            {
                var e = eq;
                L.Add(new AbilitySpec
                {
                    Id = "equip:" + e.Id, Name = "Equip " + e.Name, Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                    Summary = $"Main phase: pay {e.Cost} to craft and equip it. {e.EffectText}" + (e.Cost.Gold > 0 ? " Plague: spending Gold lets you place a Miasma Tile next to a Miasma Tile." : ""),
                    Prompt1 = $"Click a tile with a unit that can take the {e.Name}.",
                    Check = pl => !CanAfford(pl, e.Cost) ? $"Costs {e.Cost}." :
                                  EquippedOnBoard(pl, e.Id) >= e.SupplyCount ? $"All {e.SupplyCount} {e.Name} cards are in use." : null,
                    Legal1 = (pl, t) => t.Units.Any(u => u.OwnerPlayerIndex == me && CanTakeEquipment(u, e)),
                    Run = (pl, a, b, o) =>
                    {
                        var target = Board[a].Units.First(u => u.OwnerPlayerIndex == me && CanTakeEquipment(u, e));
                        EquipUnit(pl, target, e);
                        if (target.Definition.Id == "the_vanguard") MarkUsed("vanguard_equip:" + target.InstanceId);
                        if (e.Cost.Gold > 0) OfferPlagueMiasma(pl);
                        return true;
                    }
                });
            }
        }

        // ---------------- Firestarting Squirrels ----------------
        private void AddSquirrels(List<AbilitySpec> L, PlayerState p, int me)
        {
            Func<HexTileState, bool> fire = t => t.Overlay == FactionOverlayTileType.Fire;

            L.Add(new AbilitySpec
            {
                Id = "craft_firestarter", Name = "Craft Acorn Firestarter", Phase = TurnPhase.ExcavationPhase, Target = AbilityTarget.None,
                Summary = "Excavation phase, uses your Craft action: discard 1 Charcoal and 1 Wood to craft an Acorn Firestarter (you have 3 cards). It sits with your crafted cards. " +
                          "It takes your whole Excavation phase: you can't also unearth, assemble or craft a Bunker that turn.",
                Check = pl => UsedFactionCraftThisTurn && !QualifiesForComeback(pl) ? "You already used your Craft action." :
                              (UsedUnearthThisTurn && !AllAtOnce) || UsedAssembleThisTurn ? "You already unearthed or assembled this turn." :   // Rapidfire has no Unearth (it always counts as used)
                              pl.SquirrelsCraftedFirestarters >= 3 ? "All 3 Acorn Firestarters are crafted." :
                              !CanAfford(pl, new ResourceCost(wood: 1, charcoal: 1)) ? "Needs 1 Charcoal and 1 Wood." : null,
                Run = (pl, a, b, o) =>
                {
                    SpendResources(pl, new ResourceCost(wood: 1, charcoal: 1));
                    pl.SquirrelsCraftedFirestarters++;
                    UsedFactionCraftThisTurn = true;
                    UsedUnearthThisTurn = true;     // a Firestarter takes the whole Excavation phase: no unearthing,
                    UsedAssembleThisTurn = true;    // assembling or Bunker this turn
                    Log($"{pl.DisplayName} crafted an Acorn Firestarter ({pl.SquirrelsCraftedFirestarters} ready); no unearthing, assembling or Bunker this turn.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "firestarter", Name = "Light an Acorn Firestarter", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Once per Main phase: discard a crafted Acorn Firestarter to place a Fire Tile on a tile with a Squirrel or the Pyromaniac: a forest tile, or any tile (stream included) with an Oil Token.",
                Prompt1 = "Click a forest tile, or a tile with an Oil Token, that has your Squirrel or Pyromaniac.",
                Check = pl => Uses("firestarter") > 0 ? "Already used this Main phase." :
                              pl.SquirrelsCraftedFirestarters < 1 ? "No crafted Acorn Firestarter." :
                              FireTilesLeft(pl) <= 0 ? "All 6 Fire Tiles are on the board." : null,
                Legal1 = (pl, t) => CanTakeFireTile(t) && (Has(t, pl, "squirrel") || Has(t, pl, "pyromaniac")),
                Run = (pl, a, b, o) =>
                {
                    pl.SquirrelsCraftedFirestarters--;
                    PlaceFireTile(Board[a], me);
                    MarkUsed("firestarter");
                    Log($"{pl.DisplayName} lit a Fire Tile at {a}.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "unquenchable", Name = "Unquenchable Spirit", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Once per Main phase, uses 1 Main Phase action: a Squirrel or the Pyromaniac on a Fire Tile loots it for 1 Charcoal. (Only the Squirrels can loot Fire Tiles, and only for Charcoal.)",
                Prompt1 = "Click a Fire Tile with your Squirrel or the Pyromaniac on it.",
                Check = pl => Uses("unquenchable") > 0 ? "Already used this Main phase." :
                              MainPhaseActionsRemaining < 1 ? "No Main Phase actions left." :
                              Count(pl, ResourceType.Charcoal) >= 6 ? "You already hold all 6 Charcoal cards." : null,
                Legal1 = (pl, t) => fire(t) && (Has(t, pl, "squirrel") || Has(t, pl, "pyromaniac")),
                Run = (pl, a, b, o) =>
                {
                    MainPhaseActionsRemaining--;
                    pl.ResourcePile.Add(ResourceType.Charcoal);
                    MarkUsed("unquenchable");
                    Log($"{pl.DisplayName} looted the Fire Tile at {a} for 1 Charcoal.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "disruption", Name = "Disruption", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = $"Once per Main phase, at most 3 times per game: burn 1 of your resources and {(AllAtOnce ? "the top card of the relic deck" : "1 card from the Excavation Area")}. Burning Gold gains 1 Authority, and burning a relic that costs Gold to craft gains 1 Authority.",
                Check = pl => pl.DisruptionsUsed >= 3 ? "Disruption can only be used 3 times per game, and you've used all 3." :
                              Uses("disruption") > 0 ? "Already used this Main phase." : pl.SpendableCount < 1 ? "Needs 1 resource." : null,
                Choices = (pl, a, b) => AllAtOnce ? new List<string> { "Burn the top card of the relic deck" }   // Rapidfire has no Excavation Area
                    : ExcavationArea.Count == 0
                    ? new List<string> { "Burn (Excavation Area is empty)" }
                    : ExcavationArea.Select(c => $"Burn {c.Name} from the Excavation Area" + (c.Cost.Gold > 0 ? " (costs Gold: +1 Authority)" : "")).ToList(),
                Run = (pl, a, b, o) =>
                {
                    MarkUsed("disruption");
                    pl.DisruptionsUsed++;
                    Log($"Disruption: {pl.DisplayName} has used {pl.DisruptionsUsed} of 3 this game.");
                    // The player picks the resource to burn; then the Excavation card burns.
                    var c = NewChoice("disruption_burn2", me, "Disruption", "Choose the resource to burn.");
                    AddResourceOptions(c, pl);
                    c.Number = o * 2;
                    return true;
                }
            });


            L.Add(new AbilitySpec
            {
                Id = "summon_pyromaniac", Name = "Summon the Pyromaniac", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "When the Pyromaniac isn't on the board and there are 2 or more Fire Tiles on the board: summon the Pyromaniac on a Fire Tile (no cost).",
                Prompt1 = "Click a Fire Tile.",
                Check = pl => OnBoard(pl, "pyromaniac") ? "The Pyromaniac is already on the board." :
                              Board.Values.Count(t => t.Overlay == FactionOverlayTileType.Fire) < 2 ? "Needs 2 or more Fire Tiles on the board." : null,
                Legal1 = (pl, t) => fire(t) && CanAddUnitToTile(t, me),
                Run = (pl, a, b, o) =>
                {
                    pl.PyromaniacSummonedOnce = true;
                    SpawnUnit(a, "pyromaniac", pl, 1);
                    Log($"{pl.DisplayName} summoned the Pyromaniac at {a}.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "flameweaver", Name = "Flameweaver", Phase = TurnPhase.MainPhase, Target = AbilityTarget.TwoTiles,
                Summary = "Pyromaniac, once per Main phase: burn 1 relic card of your choice from your Hand to move 1 Fire Tile to an adjacent tile that can take one (not counted as units entering it).",
                Prompt1 = "Click the Fire Tile to move.", Prompt2 = "Click the adjacent tile it moves to.",
                Check = pl => !OnBoard(pl, "pyromaniac") ? "The Pyromaniac isn't on the board." : Uses("flameweaver") > 0 ? "Already used this Main phase." :
                              pl.RelicHand.Count < 1 ? "Needs 1 card in your Hand." : null,
                Legal1 = (pl, t) => fire(t) && t.OverlayOwnerPlayerIndex == me && Neighbors(t).Any(CanTakeFireTile),
                Legal2 = (pl, t1, t2) => HexCoord.Distance(t1.Coord, t2.Coord) == 1 && CanTakeFireTile(t2),
                Run = (pl, a, b, o) =>
                {
                    RemoveFireTile(Board[a]);
                    PlaceFireTile(Board[b], me);
                    MarkUsed("flameweaver");
                    Log($"Flameweaver moved the Fire Tile from {a} to {b}.");
                    var c = NewChoice("flameweaver_burn", me, "Flameweaver", "Choose the relic card from your Hand to burn.");
                    c.Cards = pl.RelicHand.ToList();
                    foreach (var card in c.Cards) AddOption(c, card.Name);
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "pyromancy", Name = "Pyromancy", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = "Burn any 1 resource to place a Fire Tile on the Pyromaniac's tile.",
                Check = pl =>
                {
                    var t = TileOf(pl, "pyromaniac");
                    if (t == null) return "The Pyromaniac isn't on the board.";
                    if (!CanTakeFireTile(t)) return "The Pyromaniac's tile can't take a Fire Tile.";
                    if (FireTilesLeft(pl) <= 0) return "All 6 Fire Tiles are on the board.";
                    return PyromancyFuel(pl).Count > 0 ? null : "Needs 1 resource to burn.";
                },
                Choices = (pl, a, b) => PyromancyFuel(pl).Select(r => $"Burn 1 {r}").ToList(),
                Run = (pl, a, b, o) =>
                {
                    var t = TileOf(pl, "pyromaniac");
                    var fuel = PyromancyFuel(pl);
                    if (t == null || fuel.Count == 0) return false;
                    var r = fuel[Mathf.Clamp(o, 0, fuel.Count - 1)];
                    pl.ResourcePile.Remove(r); BurnedResources.Add(r);
                    PlaceFireTile(t, me);
                    Log($"Pyromancy burned 1 {r} and set the Pyromaniac's tile {t.Coord} on fire.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "oil_spill", Name = "Oil Spill", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Pyromaniac: burn 1 Charcoal to place an Oil Token on a tile next to the Pyromaniac, even one with other factions' units, a stream, a ruin or a faction's unique tile. " +
                          "A tile with an Oil Token can become a Fire Tile whatever it is (Flameweaver, an Acorn Firestarter, or a fire spreading onto it).",
                Prompt1 = "Click a tile next to the Pyromaniac.",
                Check = pl => !OnBoard(pl, "pyromaniac") ? "The Pyromaniac isn't on the board." : Count(pl, ResourceType.Charcoal) < 1 ? "Needs 1 Charcoal." :
                              TokenSupplyLeft(pl, TokenType.Oil) <= 0 ? "All 3 Oil Tokens are on the board." : null,
                Legal1 = (pl, t) => CanPlaceTokenOn(t, TokenType.Oil) && Neighbors(t).Any(n => Has(n, pl, "pyromaniac")),
                Run = (pl, a, b, o) =>
                {
                    pl.ResourcePile.Remove(ResourceType.Charcoal);   // spent Charcoal goes back to the Charcoal supply
                    PlaceToken(a, TokenType.Oil, pl);
                    Log($"Oil Spill placed an Oil Token at {a}.");
                    return true;
                }
            });
        }

        // ---------------- Capybara Caravan ----------------
        private void AddCapybara(List<AbilitySpec> L, PlayerState p, int me)
        {
            Func<HexTileState, bool> ownWallow = t => t.Building != null && t.Building.Type == BuildingType.Wallow && t.Building.OwnerPlayerIndex == me;

            L.Add(new AbilitySpec
            {
                Id = "trader_return", Name = "Bring Back the Capybara Trader", Phase = TurnPhase.ExcavationPhase, Target = AbilityTarget.Tile,
                Summary = "If the Trader isn't on the board: discard 2 relic cards of your choice from your Hand to place the Trader at a Wallow.",
                Prompt1 = "Click one of your Wallows.",
                Check = pl => OnBoard(pl, "capybara_trader") ? "The Trader is already on the board." : pl.RelicHand.Count < 2 ? "Needs 2 relic cards in your Hand." : null,
                Legal1 = (pl, t) => ownWallow(t) && CanAddUnitToTile(t, me),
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
                    SpawnUnit(a, "capybara_trader", pl, 1);
                    Log($"{pl.DisplayName} brought the Capybara Trader back at {a}.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "dredge", Name = "Dredge (Capybara Trader)", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = "Discard 1 relic card from your Hand to remove 1 card from the Trader's stall, then replace it with any other Traded Good card from the Traded Goods deck.",
                Check = pl => !OnBoard(pl, "capybara_trader") ? "The Capybara Trader isn't on the board." : pl.RelicHand.Count < 1 ? "Needs 1 relic card in your Hand." :
                              TradedGoodsStall.Count == 0 ? "The stall is empty." : TradedGoodsDeck.Count == 0 ? "The Traded Goods deck is empty." : null,
                Choices = (pl, a, b) => TradedGoodsStall.Select(g => $"Swap out {g.Title}").ToList(),
                Run = (pl, a, b, o) =>
                {
                    if (TradedGoodsStall.Count == 0 || pl.RelicHand.Count == 0) return false;
                    var c = NewChoice("dredge_relic", me, "Dredge", "Choose the relic card to discard.");
                    c.Number = Mathf.Clamp(o, 0, TradedGoodsStall.Count - 1);
                    c.Cards = pl.RelicHand.ToList();
                    foreach (var card in c.Cards) AddOption(c, card.Name);
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "capy_forage", Name = "Capybara Forage", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = "Once per Main phase with a Capybara on a stream tile: draw 1 relic deck card.",
                Check = pl => Uses("capy_forage") > 0 ? "Already used this Main phase." :
                              !Board.Values.Any(t => t.EffectiveTerrain == TileTerrainType.Stream && Has(t, pl, "capybara")) ? "Needs a Capybara on a stream tile." : null,
                Run = (pl, a, b, o) =>
                {
                    var d = DrawRelicCard();
                    if (d != null) pl.RelicHand.Add(d);
                    MarkUsed("capy_forage");
                    Log($"{pl.DisplayName} foraged the stream bed and drew a relic card.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "peddling", Name = "Peddling", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Once per turn, free: move the Capybara Trader up to 2 land tiles, or up to 3 tiles along streams.",
                Prompt1 = "Click where the Trader goes.",
                Check = pl =>
                {
                    if (Uses("peddling") > 0) return "The Trader already peddled this turn.";
                    var tr = AllUnits.FirstOrDefault(u => u.OwnerPlayerIndex == me && u.Definition.Id == "capybara_trader");
                    if (tr == null) return "The Trader isn't on the board.";
                    return tr.CannotMoveThisTurn ? "The Trader can't move this turn." : null;
                },
                Legal1 = (pl, t) => TraderReachable(pl).Contains(t.Coord) && CanAddUnitToTile(t, me),
                Run = (pl, a, b, o) =>
                {
                    var from = TileOf(pl, "capybara_trader");
                    var tr = from.Units.First(u => u.OwnerPlayerIndex == me && u.Definition.Id == "capybara_trader");
                    RelocateUnits(from, Board[a], new List<UnitInstance> { tr });
                    tr.HasMovedThisTurn = true;
                    MarkUsed("peddling");
                    Log($"The Capybara Trader peddled from {from.Coord} to {a}.");
                    // Arriving on a tile with other players' units opens the stall to them (same as a Move action)
                    if (Board[a].Units.Any(u => u.OwnerPlayerIndex != me)) OfferTraderVisit(pl, Board[a]);
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "summon_riverkeeper", Name = "Summon the Riverkeeper", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "With 2+ Wallows on the board: discard 1 Stone and 2 Gold to summon the Riverkeeper on a Wallow.",
                Prompt1 = "Click one of your Wallows.",
                Check = pl => OnBoard(pl, "riverkeeper") ? "Riverkeeper is already on the board." :
                              Board.Values.Count(ownWallow) < 2 ? "Needs 2 Wallows on the board." :
                              !CanAfford(pl, new ResourceCost(stone: 1, gold: 2)) ? "Needs 1 Stone and 2 Gold." : null,
                Legal1 = (pl, t) => ownWallow(t) && CanAddUnitToTile(t, me),
                Run = (pl, a, b, o) =>
                {
                    RemoveResources(pl, ResourceType.Stone, 1);
                    RemoveResources(pl, ResourceType.Gold, 2);
                    SpawnUnit(a, "riverkeeper", pl, 1);
                    pl.RiverkeeperGear.Clear();   // a returning Riverkeeper starts without his gear
                    WelcomeGuestsAtRiverkeeper(Board[a]);   // Watering Hole case 4
                    Log($"{pl.DisplayName} summoned the Riverkeeper at {a}.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "riverkeeper_rejuvenate", Name = "Rejuvenate", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = "Riverkeeper, any number of times in your Main phase: discard 1 Gold to heal the Riverkeeper 1 HP.",
                Check = pl =>
                {
                    var rk = AllUnits.FirstOrDefault(u => u.OwnerPlayerIndex == me && u.Definition.Id == "riverkeeper");
                    if (rk == null) return "Riverkeeper isn't on the board.";
                    if (rk.CurrentHP >= rk.MaxHP) return "Riverkeeper is at full HP.";
                    return Count(pl, ResourceType.Gold) < 1 ? "Needs 1 Gold." : null;
                },
                Run = (pl, a, b, o) =>
                {
                    var rk = AllUnits.First(u => u.OwnerPlayerIndex == me && u.Definition.Id == "riverkeeper");
                    RemoveResources(pl, ResourceType.Gold, 1);
                    rk.CurrentHP = Mathf.Min(rk.MaxHP, rk.CurrentHP + 1);
                    Log($"{pl.DisplayName} paid 1 Gold: the Riverkeeper healed to {rk.CurrentHP} HP (Rejuvenate).");
                    return true;
                }
            });
        }

        /// <summary>The Riverkeeper's Pact: three pieces of gear only the Riverkeeper can wear (a faction deck of their own,
        /// not in the relic deck or the Traded Goods, and no one else can buy them).</summary>
        public static readonly (string Id, string Name, ResourceCost Cost, string Text)[] RiverkeeperGearCards =
        {
            ("deluge", "Deluge", new ResourceCost(stone: 1), "Free action, once per Main phase: turn the Riverkeeper's tile into a river tile (any tile, even one with another faction's unique tile)."),
            ("gracious_host", "Gracious Host", new ResourceCost(wood: 1), "Free, once per turn: choose a player who has no Guest and whom you haven't invited yet this game (each player once per game). They place 1 of their basic units at one of your Wallows (their choice), and it becomes a Guest."),
            ("retribution", "Retribution", new ResourceCost(gold: 1), "Free, once per turn, while the Riverkeeper stands on a stream tile: drown 1 basic Deceiver on his tile (it loses 1 HP) and gain 1 Authority."),
        };
        public static string RiverkeeperGearName(string id) => RiverkeeperGearCards.FirstOrDefault(g => g.Id == id).Name ?? id;

        /// <summary>The resources Pyromancy can burn: any 1 the player holds (Rotten cards can't be spent).</summary>
        List<ResourceType> PyromancyFuel(PlayerState pl) =>
            new[] { ResourceType.Wood, ResourceType.Stone, ResourceType.Gold, ResourceType.Charcoal }.Where(r => pl.ResourcePile.Contains(r)).ToList();

        /// <summary>The basic unit a player sends as a Gracious Host guest (null for a faction without one).</summary>
        internal string GuestBasicId(PlayerState x) =>
            x.Faction.Id == FactionId.CarnivorousQueen ? "larvae" : x.Faction.Units.FirstOrDefault(u => !u.IsSpecialUnit)?.Id;

        /// <summary>The Capybaras' Wallows where this player's basic unit would fit.</summary>
        internal List<HexCoord> HostWallows(PlayerState guest) =>
            Board.Values.Where(t => t.Building != null && t.Building.Type == BuildingType.Wallow && Players[t.Building.OwnerPlayerIndex].Faction.Id == FactionId.CapybaraCaravan &&
                                    CanAddUnitToTile(t, guest.PlayerIndex)).Select(t => t.Coord).ToList();

        private void AddRiverkeeperPact(List<AbilitySpec> L, PlayerState p, int me)
        {
            Func<HexTileState> rkTile = () => Board.Values.FirstOrDefault(t => t.Units.Any(u => u.OwnerPlayerIndex == me && u.Definition.Id == "riverkeeper"));
            Func<string, bool> hasGear = id => p.RiverkeeperGear.Contains(id) && rkTile() != null;

            L.Add(new AbilitySpec
            {
                Id = "riverkeeper_pact", Name = "The Riverkeeper's Pact", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = "Once per turn while the Riverkeeper is on the board: buy 1 of his 3 gear cards (Deluge 1 Stone, Gracious Host 1 Wood, Retribution 1 Gold). Only the Riverkeeper can wear them, and he loses them if he leaves the board.",
                Check = pl =>
                {
                    if (rkTile() == null) return "The Riverkeeper isn't on the board.";
                    if (Uses("riverkeeper_pact") > 0) return "Already bought gear this turn.";
                    var left = RiverkeeperGearCards.Where(g => !pl.RiverkeeperGear.Contains(g.Id)).ToList();
                    if (left.Count == 0) return "The Riverkeeper already wears all 3.";
                    return left.Any(g => CanAfford(pl, g.Cost)) ? null : "Can't afford any of the gear left.";
                },
                Choices = (pl, a, b) => RiverkeeperGearCards.Where(g => !pl.RiverkeeperGear.Contains(g.Id))
                                                            .Select(g => $"{g.Name} ({g.Cost}): {g.Text}").ToList(),
                Run = (pl, a, b, o) =>
                {
                    var left = RiverkeeperGearCards.Where(x => !pl.RiverkeeperGear.Contains(x.Id)).ToList();
                    if (left.Count == 0) return false;
                    var gear = left[Mathf.Clamp(o, 0, left.Count - 1)];
                    if (!CanAfford(pl, gear.Cost)) { Log($"{pl.DisplayName} can't afford {gear.Name}."); return false; }
                    SpendResources(pl, gear.Cost);
                    pl.RiverkeeperGear.Add(gear.Id);
                    MarkUsed("riverkeeper_pact");
                    Log($"{pl.DisplayName} bought {gear.Name} for the Riverkeeper.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "rk_deluge", Name = "Deluge (Riverkeeper)", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = "Free, once per Main phase: the Riverkeeper's tile becomes a river tile (any tile, even another faction's unique tile).",
                Check = pl => !hasGear("deluge") ? "The Riverkeeper isn't wearing Deluge." : Uses("rk_deluge") > 0 ? "Already used this Main phase." :
                              rkTile().BaseTerrain == TileTerrainType.Stream && rkTile().Overlay == FactionOverlayTileType.None ? "The Riverkeeper is already on a river." : null,
                Run = (pl, a, b, o) =>
                {
                    var t = rkTile();
                    int owner = t.OverlayOwnerPlayerIndex; string what = t.Overlay != FactionOverlayTileType.None ? OverlayLabel(t) : null;
                    ConvertToRiver(t);
                    MarkUsed("rk_deluge");
                    Log($"Deluge: {pl.DisplayName}'s Riverkeeper flooded {t.Coord} into a river.");
                    if (owner >= 0 && owner != me && what != null) Reaction(Players[owner], "Deluge", $"{pl.DisplayName}'s Riverkeeper flooded your {what} at {t.Coord}; it is a river now.");
                    return true;
                }
            });

            // Gracious Host: invite a player with no Guest to send 1 basic unit to a Wallow, as a Guest
            Func<List<PlayerState>> hostable = () => Players.Where(x => x != p && x.Faction != null && !p.GraciousHostInvited.Contains(x.PlayerIndex) && !AllUnits.Any(u => u.OwnerPlayerIndex == x.PlayerIndex && u.IsGuest) &&
                                                                    GuestBasicId(x) != null && UnitSupplyLeft(x, GuestBasicId(x)) > 0 && HostWallows(x).Count > 0).ToList();
            L.Add(new AbilitySpec
            {
                Id = "rk_gracious_host", Name = "Gracious Host (Riverkeeper)", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = "Free, once per turn: choose a player who has no Guest and whom you haven't invited yet this game (each player once per game). They place 1 of their basic units from their supply at one of your Wallows (their choice), and it becomes a Guest.",
                Check = pl => !hasGear("gracious_host") ? "The Riverkeeper isn't wearing Gracious Host." : Uses("rk_gracious_host") > 0 ? "Already used this turn." :
                              hostable().Count == 0 ? "No player you haven't invited yet this game, and with no Guest, can send a basic unit to one of your Wallows." : null,
                Choices = (pl, a, b) => hostable().Select(x => $"Invite {x.DisplayName}").ToList(),
                Run = (pl, a, b, o) =>
                {
                    var list = hostable();
                    if (o < 0 || o >= list.Count) return false;
                    var guest = list[o];
                    MarkUsed("rk_gracious_host");
                    pl.GraciousHostInvited.Add(guest.PlayerIndex);
                    var c = NewChoice("gracious_host", guest.PlayerIndex, "Gracious Host",
                        $"{pl.DisplayName}'s Riverkeeper invites you in: click one of their Wallows. 1 of your basic units comes out there as a Guest (+1 Defense while it stays one).");
                    c.Tiles = HostWallows(guest); c.CanSkip = false; c.OtherPlayer = me;
                    Log($"Gracious Host: {pl.DisplayName} invited {guest.DisplayName} to send a Guest to one of their Wallows.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "rk_retribution", Name = "Retribution (Riverkeeper)", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                Summary = "Free, once per turn, with the Riverkeeper on a stream tile: drown 1 basic Deceiver on his tile. It loses 1 HP and you gain 1 Authority.",
                Check = pl => !hasGear("retribution") ? "The Riverkeeper isn't wearing Retribution." : Uses("rk_retribution") > 0 ? "Already used this turn." :
                              rkTile().EffectiveTerrain != TileTerrainType.Stream ? "Retribution only works with the Riverkeeper on a stream tile." :
                              !rkTile().Units.Any(u => u.IsDeceiver && !u.Definition.IsSpecialUnit && u.OwnerPlayerIndex != me) ? "No basic Deceiver on the Riverkeeper's tile." : null,
                Choices = (pl, a, b) => rkTile().Units.Where(u => u.IsDeceiver && !u.Definition.IsSpecialUnit && u.OwnerPlayerIndex != me)
                                                .Select(u => $"Drown {Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name} ({u.CurrentHP}/{u.MaxHP} HP)").ToList(),
                Run = (pl, a, b, o) =>
                {
                    var t = rkTile();
                    var ds = t.Units.Where(u => u.IsDeceiver && !u.Definition.IsSpecialUnit && u.OwnerPlayerIndex != me).ToList();
                    if (ds.Count == 0) return false;
                    var d = ds[Mathf.Clamp(o, 0, ds.Count - 1)];
                    MarkUsed("rk_retribution");
                    LastDrownedUnitId = d.InstanceId;
                    d.CurrentHP -= 1;
                    Log($"Retribution: the Riverkeeper dragged {Players[d.OwnerPlayerIndex].DisplayName}'s {d.Definition.Name} under the water at {t.Coord} (1 HP).");
                    Reaction(Players[d.OwnerPlayerIndex], "Retribution", $"The Riverkeeper drowned your Deceiver {d.Definition.Name} at {t.Coord} for 1 HP.");
                    AwardAuthority(me, 1, "Retribution on a stream");
                    if (d.CurrentHP <= 0) RemoveUnitFromBoard(t, d, me);
                    return true;
                }
            });
        }

        private class StompTarget { public string Label; public TokenInstance Token; }
        private List<StompTarget> StompTargets(HexTileState t, int me)
        {
            var l = new List<StompTarget>();
            if (t == null) return l;
            if (t.EffectiveTerrain != TileTerrainType.Stream) return l;   // Stomp: tokens on stream tiles only
            foreach (var k in t.Tokens.Where(k => k.OwnerPlayerIndex >= 0 && k.OwnerPlayerIndex != me && k.Type != TokenType.Coin))
                l.Add(new StompTarget { Label = $"{Players[k.OwnerPlayerIndex].DisplayName}'s {TokenNames.Of(k.Type)} Token", Token = k });
            return l;
        }

        private static string BloatGearLabel(UnitInstance u)
        {
            bool locket = u.EquippedItems.Any(e => e.Id == "locket_of_memory"), ring = u.EquippedItems.Any(e => e.Id == "ring_of_favor");
            return locket && ring ? "(Locket of Memory and Ring of Favor)" : locket ? "(Locket of Memory)" : ring ? "(Ring of Favor)" : "(no equipment)";
        }

        /// <summary>The Turn Guide's Necrosis note: each Bloat on the board and the equipment it would explode with.</summary>
        private string BloatGearNote(PlayerState p)
        {
            var bloats = Board.Values.SelectMany(t => t.Units.Where(u => u.OwnerPlayerIndex == p.PlayerIndex && u.Definition.Id == "the_bloat").Select(u => (Coord: t.Coord, u: u))).ToList();
            if (bloats.Count == 0) return "";
            return "\nYour Bloats: " + string.Join("; ", bloats.Select(x => $"at {x.Coord} {BloatGearLabel(x.u)}")) + ".";
        }

        /// <summary>Peddling: up to 2 tiles over any terrain, or up to 3 steps along stream tiles.</summary>
        private HashSet<HexCoord> TraderReachable(PlayerState p)
        {
            var result = new HashSet<HexCoord>();
            var from = TileOf(p, "capybara_trader");
            if (from == null) return result;
            foreach (var t in Board.Values)
            {
                int d = HexCoord.Distance(t.Coord, from.Coord);
                if (d >= 1 && d <= 2) result.Add(t.Coord);
            }
            if (from.EffectiveTerrain == TileTerrainType.Stream)
            {
                var frontier = new List<HexCoord> { from.Coord };
                var seen = new HashSet<HexCoord> { from.Coord };
                for (int step = 0; step < 3; step++)
                {
                    var next = new List<HexCoord>();
                    foreach (var c in frontier)
                        foreach (var n in c.GetNeighbors())
                            if (!seen.Contains(n) && Board.TryGetValue(n, out var nt) && nt.EffectiveTerrain == TileTerrainType.Stream)
                            { seen.Add(n); next.Add(n); result.Add(n); }
                    frontier = next;
                }
            }
            result.Remove(from.Coord);
            return result;
        }

        // ---------------- Briared Flower ----------------
        /// <summary>The player's Blooming Briars on the board (up to 2), in a stable order.</summary>
        public List<UnitInstance> BriarsOf(PlayerState p) =>
            Board.Values.OrderBy(t => t.Coord.q).ThenBy(t => t.Coord.r).SelectMany(t => t.Units)
                 .Where(u => u.OwnerPlayerIndex == p.PlayerIndex && u.Definition.Id == "blooming_briar").ToList();

        private void AddBriar(List<AbilitySpec> L, PlayerState p, int me)
        {
            Func<HexTileState, bool> ownThicket = t => t.Building != null && t.Building.Type == BuildingType.PricklyThicket && t.Building.OwnerPlayerIndex == me;
            // base 3, +1 while that Briar is on your Prickly Thicket
            Func<UnitInstance, int> rangeOf = br => { var bt = FindUnitTile(br); return bt == null ? 0 : 3 + (ownThicket(bt) ? 1 : 0); };
            Func<UnitInstance, HexTileState, int> dist = (br, t) => { var bt = FindUnitTile(br); return bt == null ? 99 : HexCoord.Distance(bt.Coord, t.Coord); };
            // The Briar that acts on a tile: the one in range with the most Thorns
            Func<HexTileState, int, int, UnitInstance> actingBriar = (t, range, minThorns) =>
                BriarsOf(p).Where(br => br.Thorns >= minThorns && dist(br, t) <= (range < 0 ? rangeOf(br) : range))
                           .OrderByDescending(br => br.Thorns).FirstOrDefault();
            Func<HexTileState, UnitInstance> briarOn = t => t.Units.Where(u => u.OwnerPlayerIndex == me && u.Definition.Id == "blooming_briar").OrderByDescending(u => u.Thorns).FirstOrDefault();
            Func<HexTileState, int> saplingsNear = bt => bt.Units.Count(u => u.OwnerPlayerIndex == me && u.Definition.Id == "thorned_seed") +
                                                          Neighbors(bt).Sum(n => n.Units.Count(u => u.OwnerPlayerIndex == me && u.Definition.Id == "thorned_seed"));

            L.Add(new AbilitySpec
            {
                Id = "barrage", Name = "Thistle Barrage", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Up to twice per Main phase (shared with the structure option), with 1+ Thorns: pick a tile with enemy units within 3 tiles of a Briar (4 while it is on your Prickly Thicket). Spend 1 of that Briar's Thorns and 1 resource per unit to deal 1 HP each (the owner chooses which of their units are hit), then place that many Thorned Saplings on a forest tile next to it. 1 Authority per 2 HP dealt.",
                Prompt1 = "Click a tile with enemy units in range of a Blooming Briar.",
                Check = pl => BriarsOf(pl).Count == 0 ? "The Blooming Briar isn't on the board." : !BriarsOf(pl).Any(br => br.Thorns >= 1) ? "Needs 1 Thorn." :
                              Uses("barrage") >= 2 ? "Thistle Barrage was already used twice this Main phase." : pl.SpendableCount < 1 ? "Needs 1 resource per target." : null,
                Legal1 = (pl, t) => HasEnemyUnits(t, me) && actingBriar(t, -1, 1) != null,
                Choices = (pl, a, b) =>
                {
                    if (!Board.TryGetValue(a, out var t)) return new List<string>();
                    var br = actingBriar(t, -1, 1);
                    if (br == null) return new List<string>();
                    int max = Mathf.Min(t.Units.Count(u => u.OwnerPlayerIndex != me), Mathf.Min(br.Thorns, pl.ResourcePile.Count));
                    var opts = new List<string>();
                    for (int k = max; k >= 1; k--) opts.Add(k == 1 ? "Hit 1 unit (1 Thorn, 1 resource)" : $"Hit {k} units ({k} Thorns, {k} resources)");
                    return opts;
                },
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    var br = actingBriar(t, -1, 1);
                    if (br == null) return false;
                    var enemies = t.Units.Where(u => u.OwnerPlayerIndex != me).OrderBy(u => u.CurrentHP).ThenBy(u => u.Definition.IsSpecialUnit ? 0 : 1).ToList();
                    int max = Mathf.Min(enemies.Count, Mathf.Min(br.Thorns, pl.SpendableCount));
                    if (max < 1) return false;
                    int k = Mathf.Clamp(max - o, 1, max);
                    MarkUsed("barrage");
                    br.Thorns -= k;
                    // The Briar player picks which resources pay for the barrage.
                    var pay = NewChoice("barrage_pay", me, "Thistle Barrage", k == 1 ? "Choose the resource to spend." : $"Choose resource 1 of {k} to spend.");
                    AddResourceOptions(pay, pl);
                    pay.Number = k;
                    // Each hit player picks which of their units take the hits (each on a different unit).
                    int left = k;
                    foreach (var grp in enemies.GroupBy(u => u.OwnerPlayerIndex).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).ToList())
                    {
                        if (left <= 0) break;
                        int n = Mathf.Min(left, grp.Count());
                        OfferBarrageTarget(Players[grp.Key], t, me, n, grp.Select(u => u.InstanceId).ToList());
                        left -= n;
                    }
                    var seedTile = Neighbors(t).FirstOrDefault(n => IsBriarGround(n) && CanAddUnitToTile(n, me));
                    if (seedTile != null) SpawnUnit(seedTile.Coord, "thorned_seed", pl, k);
                    Log($"Thistle Barrage hit {k} unit(s) at {a}" + (seedTile != null ? $"; Thorned Saplings sprouted at {seedTile.Coord}." : "."));
                    ScoreThistleDamage(pl, k);
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "barrage_clear", Name = "Thistle Barrage: clear structures", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Counts as a Thistle Barrage use: spend 1 of a Briar's Thorns and 1 resource to remove all enemy buildings and tokens on a tile within 3 tiles of it when that faction has no units there (1 Authority each), plus 1 extra Authority for clearing.",
                Prompt1 = "Click a tile within 3 tiles of a Briar with unguarded enemy buildings or tokens.",
                Check = pl => BriarsOf(pl).Count == 0 ? "The Blooming Briar isn't on the board." : !BriarsOf(pl).Any(br => br.Thorns >= 1) ? "Needs 1 Thorn." :
                              Uses("barrage") >= 2 ? "Thistle Barrage was already used twice this Main phase." :
                              pl.SpendableCount < 1 ? "Needs 1 resource." : null,
                Legal1 = (pl, t) =>
                {
                    if (actingBriar(t, 3, 1) == null) return false;
                    return UnguardedStructures(t, me).Any() || (t.Building != null && t.Building.OwnerPlayerIndex != me && !t.Units.Any(u => u.OwnerPlayerIndex == t.Building.OwnerPlayerIndex));
                },
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    var br = actingBriar(t, 3, 1);
                    if (br == null) return false;
                    MarkUsed("barrage");
                    br.Thorns--;
                    if (t.Building != null && t.Building.OwnerPlayerIndex != me && !t.Units.Any(u => u.OwnerPlayerIndex == t.Building.OwnerPlayerIndex))
                        RemoveStructureForAuthority(t, null, true, pl);
                    foreach (var tk in UnguardedStructures(t, me).ToList())
                        RemoveStructureForAuthority(t, tk, false, pl);
                    AwardAuthority(me, 1, "Thistle Barrage: cleared structures");
                    // the Briar player picks which resource pays for it
                    var pay = NewChoice("barrage_pay", me, "Thistle Barrage", "Choose the resource to spend on clearing the structures.");
                    AddResourceOptions(pay, pl);
                    pay.Number = 1;
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "consume_thicket", Name = "Consume Prickly Thicket", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Once per Main phase, if a Blooming Briar is on a tile with your Prickly Thicket: remove the Thicket to give that Briar 1 Thorn.",
                Prompt1 = "Click a Blooming Briar standing on your Prickly Thicket.",
                Check = pl =>
                {
                    if (Uses("consume_thicket") > 0) return "Already used this Main phase.";
                    if (BriarsOf(pl).Count == 0) return "The Blooming Briar isn't on the board.";
                    return !BriarsOf(pl).Any(br => br.Thorns < 6 && ownThicket(FindUnitTile(br))) ? "No Briar with room for a Thorn is on a Prickly Thicket." : null;
                },
                Legal1 = (pl, t) => ownThicket(t) && t.Units.Any(u => u.OwnerPlayerIndex == me && u.Definition.Id == "blooming_briar" && u.Thorns < 6),
                Run = (pl, a, b, o) =>
                {
                    var bt = Board[a];
                    var br = bt.Units.Where(u => u.OwnerPlayerIndex == me && u.Definition.Id == "blooming_briar" && u.Thorns < 6).OrderBy(u => u.Thorns).FirstOrDefault();
                    if (br == null) return false;
                    bt.Building = null;
                    br.Thorns = Mathf.Min(6, br.Thorns + 1);
                    MarkUsed("consume_thicket");
                    Log($"The Blooming Briar consumed its Prickly Thicket: {br.Thorns}/6 Thorns.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "sun_eater", Name = "Sun Eater", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Once per turn, for a Briar with 1 to 5 Thorns: remove 2 Thorned Saplings on or next to its tile and 2 resources (your choice) to give it 2 Thorns.",
                Prompt1 = "Click a Blooming Briar.",
                Check = pl =>
                {
                    if (Uses("sun_eater") > 0) return "Already used this turn.";
                    var briars = BriarsOf(pl);
                    if (briars.Count == 0) return "The Blooming Briar isn't on the board.";
                    if (!briars.Any(br => br.Thorns >= 1)) return "Needs 1 Thorn (at 0 Thorns the Briar is in Frenzied Bloom).";
                    if (!briars.Any(br => br.Thorns >= 1 && br.Thorns < 6)) return "The Briar already has 6 Thorns.";
                    if (pl.SpendableCount < 2) return "Needs 2 resources.";
                    return !briars.Any(br => br.Thorns >= 1 && br.Thorns < 6 && saplingsNear(FindUnitTile(br)) >= 2) ? "Needs 2 Thorned Saplings on or next to the Briar's tile." : null;
                },
                Legal1 = (pl, t) => t.Units.Any(u => u.OwnerPlayerIndex == me && u.Definition.Id == "blooming_briar" && u.Thorns >= 1 && u.Thorns < 6) && saplingsNear(t) >= 2,
                Run = (pl, a, b, o) =>
                {
                    var bt = Board[a];
                    var br = bt.Units.Where(u => u.OwnerPlayerIndex == me && u.Definition.Id == "blooming_briar" && u.Thorns >= 1 && u.Thorns < 6).OrderBy(u => u.Thorns).FirstOrDefault();
                    if (br == null) return false;
                    int removed = 0;
                    foreach (var t in new[] { bt }.Concat(Neighbors(bt)))
                        while (removed < 2 && Has(t, pl, "thorned_seed"))
                        { t.Units.Remove(t.Units.First(u => u.OwnerPlayerIndex == me && u.Definition.Id == "thorned_seed")); removed++; }
                    var pay = NewChoice("barrage_pay", me, "Sun Eater", "Choose resource 1 of 2 to spend.");
                    AddResourceOptions(pay, pl);
                    pay.Number = 2;
                    br.Thorns = Mathf.Min(6, br.Thorns + 2);
                    MarkUsed("sun_eater");
                    Log($"Sun Eater: the Briar at {a} regrew to {br.Thorns}/6 Thorns.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "bloom", Name = "Bursting Into Bloom", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Once per turn, uses 1 Main phase action: remove 1 Thorned Sapling to deal 1 HP to 1 enemy unit on its tile. Gain 1 Authority if that removes the enemy unit.",
                Prompt1 = "Click a tile with your Thorned Sapling and an enemy unit.",
                Check = pl => Uses("bloom") >= 1 ? "Already used this turn." : MainPhaseActionsRemaining <= 0 ? "You have no Main phase actions left." :
                              !Board.Values.Any(t => Has(t, pl, "thorned_seed") && HasEnemyUnits(t, me)) ? "Needs a Thorned Sapling on a tile with an enemy unit." : null,
                Legal1 = (pl, t) => Has(t, pl, "thorned_seed") && HasEnemyUnits(t, me),
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    t.Units.Remove(t.Units.First(u => u.OwnerPlayerIndex == me && u.Definition.Id == "thorned_seed"));
                    MarkUsed("bloom");
                    MainPhaseActionsRemaining--;
                    // the hit player chooses which of their units takes the 1 HP
                    var first = t.Units.Where(u => u.OwnerPlayerIndex != me).OrderBy(u => u.CurrentHP).FirstOrDefault();
                    if (first == null) { Log($"A Thorned Sapling burst at {a} (no enemy units there)."); return true; }
                    var theirs = t.Units.Where(u => u.OwnerPlayerIndex == first.OwnerPlayerIndex).ToList();
                    if (theirs.Count == 1) { BloomHit(t, theirs[0], me); return true; }
                    var c = NewChoice("bloom_target", first.OwnerPlayerIndex, "Bursting Into Bloom",
                        $"A Thorned Sapling burst at {a}. Choose which of your units takes 1 HP of damage.");
                    c.Coord = a; c.OtherPlayer = me;
                    foreach (var u in theirs) { c.UnitIds.Add(u.InstanceId); c.Options.Add($"{u.Definition.Name} ({u.CurrentHP}/{u.MaxHP} HP)"); c.OptionEnabled.Add(true); }
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "lashing", Name = "Furious Lashing", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Frenzied Bloom (a Briar at 0 Thorns), once per Main phase: deal 1 HP to 1 enemy unit on or next to that Briar (within 1 tile). If that unit is removed, gain 1 Authority.",
                Prompt1 = "Click a tile with an enemy unit within 1 tile of a Briar at 0 Thorns.",
                Check = pl => BriarsOf(pl).Count == 0 ? "The Blooming Briar isn't on the board." : !BriarsOf(pl).Any(br => br.Thorns == 0) ? "Only at 0 Thorns (Frenzied Bloom)." :
                              Uses("lashing") > 0 ? "Already used this Main phase." : null,
                Legal1 = (pl, t) => HasEnemyUnits(t, me) && BriarsOf(pl).Any(br => br.Thorns == 0 && dist(br, t) <= 1),
                Choices = (pl, a, b) =>
                {
                    if (!Board.TryGetValue(a, out var t)) return new List<string>();
                    return t.Units.Where(u => u.OwnerPlayerIndex != me)
                        .Select(u => $"Hit {Players[u.OwnerPlayerIndex].DisplayName}'s {u.Definition.Name} ({u.CurrentHP} HP)").ToList();
                },
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    var enemies = t.Units.Where(u => u.OwnerPlayerIndex != me).ToList();
                    if (enemies.Count == 0) return false;
                    var enemy = enemies[Mathf.Clamp(o, 0, enemies.Count - 1)];
                    enemy.CurrentHP -= 1;
                    MarkUsed("lashing");
                    if (enemy.CurrentHP <= 0)
                    {
                        RemoveUnitFromBoard(t, enemy, me);
                        AwardAuthority(me, 1, "Furious Lashing");
                    }
                    Log($"Furious Lashing dealt 1 HP to {enemy.Definition.Name} at {a}.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "half_bloom", Name = "In Half Bloom", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "If no Blooming Briar is on the board: remove 2 resources and 3 Thorned Saplings to place a Blooming Briar with 2 Thorns on a Prickly Thicket.",
                Prompt1 = "Click one of your Prickly Thickets.",
                Check = pl => BriarsOf(pl).Count > 0 ? "A Blooming Briar is already on the board." : pl.SpendableCount < 2 ? "Needs 2 resources." :
                              AllUnits.Count(u => u.OwnerPlayerIndex == me && u.Definition.Id == "thorned_seed") < 3 ? "Needs 3 Thorned Saplings on the board." : null,
                Legal1 = (pl, t) => ownThicket(t) && CanAddUnitToTile(t, me),
                Run = (pl, a, b, o) =>
                {
                    int removed = 0;
                    foreach (var t in Board.Values.OrderBy(t => t.Coord.Equals(a) ? 1 : 0))
                        while (removed < 3 && Has(t, pl, "thorned_seed"))
                        { t.Units.Remove(t.Units.First(u => u.OwnerPlayerIndex == me && u.Definition.Id == "thorned_seed")); removed++; }
                    DiscardCheapest(pl, 2);
                    foreach (var br in SpawnUnit(a, "blooming_briar", pl, 1)) br.Thorns = 2;
                    Log($"In Half Bloom: the Blooming Briar rose again at {a} with 2 Thorns.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "propagation", Name = "Propagation", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Uses 1 Main Phase action (a recruitment action) and 1 Wood: place a Thorn Seed Token on a forest or Fallen Leaves tile up to 3 tiles from a Blooming Briar.",
                Prompt1 = "Click a forest or Fallen Leaves tile up to 3 tiles from a Blooming Briar.",
                Check = pl => MainPhaseActionsRemaining < 1 ? "No Main Phase actions left." :
                              !pl.ResourcePile.Contains(ResourceType.Wood) ? "Needs 1 Wood." :
                              BriarsOf(pl).Count == 0 ? "The Blooming Briar isn't on the board." :
                              TokenSupplyLeft(pl, TokenType.ThornSeed) <= 0 ? "All 6 Thorn Seed Tokens are on the board." : null,
                Legal1 = (pl, t) => IsBriarGround(t) && CanPlaceTokenOn(t, TokenType.ThornSeed) &&
                                    !t.Units.Any(u => u.OwnerPlayerIndex != me) &&
                                    BriarsOf(pl).Any(br => dist(br, t) <= 3),
                Run = (pl, a, b, o) =>
                {
                    MainPhaseActionsRemaining--;
                    RemoveResources(pl, ResourceType.Wood, 1);
                    PlaceToken(a, TokenType.ThornSeed, pl);
                    Log($"Propagation: {pl.DisplayName} planted a Thorn Seed Token at {a}.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "wither", Name = "Wither", Phase = TurnPhase.MainPhase, Target = AbilityTarget.TwoTiles,
                Summary = "Once per Main phase: a Blooming Briar removes itself from the board. You gain 1 Wood and place 2 Thorn Seed Tokens on a forest or Fallen Leaves tile up to 3 tiles from where it stood.",
                Prompt1 = "Click the Blooming Briar that withers.", Prompt2 = "Click a forest or Fallen Leaves tile up to 3 tiles away for the 2 Thorn Seed Tokens.",
                Check = pl => Uses("wither") > 0 ? "Already used this Main phase." :
                              BriarsOf(pl).Count == 0 ? "No Blooming Briar is on the board." : null,
                Legal1 = (pl, t) => t.Units.Any(u => u.OwnerPlayerIndex == me && u.Definition.Id == "blooming_briar"),
                Legal2 = (pl, t1, t2) => HexCoord.Distance(t1.Coord, t2.Coord) <= 3 && IsBriarGround(t2) &&
                                         !t2.Units.Any(u => u.OwnerPlayerIndex != me) &&
                                         (TokenSupplyLeft(pl, TokenType.ThornSeed) == 0 || CanPlaceTokenOn(t2, TokenType.ThornSeed)),
                Run = (pl, a, b, o) =>
                {
                    var from = Board[a];
                    var briar = from.Units.FirstOrDefault(u => u.OwnerPlayerIndex == me && u.Definition.Id == "blooming_briar");
                    if (briar == null) return false;
                    from.Units.Remove(briar);   // it withers away by choice: no Last Gasp, no Authority for anyone
                    MarkUsed("wither");
                    pl.ResourcePile.Add(ResourceType.Wood);
                    int seeds = 0;
                    for (int i = 0; i < 2 && TokenSupplyLeft(pl, TokenType.ThornSeed) > 0 && CanPlaceTokenOn(Board[b], TokenType.ThornSeed); i++)
                    {
                        PlaceToken(b, TokenType.ThornSeed, pl);
                        seeds++;
                    }
                    Log($"Wither: {pl.DisplayName}'s Blooming Briar at {a} withered away. They gained 1 Wood and planted {seeds} Thorn Seed Token{(seeds == 1 ? "" : "s")} at {b}.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "bloom_forth", Name = "Bloom Forth", Phase = TurnPhase.ExcavationPhase, Target = AbilityTarget.Tile,
                Summary = "Takes your whole Excavation phase: remove 2 of your Thorn Seed Tokens on a forest or Fallen Leaves tile to summon a Blooming Briar there with 3 Thorns. Your second Blooming Briar can only be summoned this way.",
                Prompt1 = "Click a forest or Fallen Leaves tile with 2 of your Thorn Seed Tokens.",
                Check = pl => (UsedUnearthThisTurn && !AllAtOnce) || UsedAssembleThisTurn || UsedDisassembleThisTurn || UsedFactionCraftThisTurn ? "Bloom Forth takes your whole Excavation phase, and you already used part of it." :
                              BriarsOf(pl).Count >= 2 ? "Both Blooming Briars are on the board." :
                              !Board.Values.Any(t => t.Tokens.Count(k => k.Type == TokenType.ThornSeed && k.OwnerPlayerIndex == me) >= 2) ? "Needs 2 of your Thorn Seed Tokens on one forest tile." : null,
                Legal1 = (pl, t) => IsBriarGround(t) && t.Tokens.Count(k => k.Type == TokenType.ThornSeed && k.OwnerPlayerIndex == me) >= 2 && CanAddUnitToTile(t, me),
                Run = (pl, a, b, o) =>
                {
                    var t = Board[a];
                    for (int i = 0; i < 2; i++) t.Tokens.Remove(t.Tokens.First(k => k.Type == TokenType.ThornSeed && k.OwnerPlayerIndex == me));
                    var spawned = SpawnUnit(a, "blooming_briar", pl, 1);
                    if (spawned.Count == 0) return false;
                    foreach (var br in spawned) br.Thorns = 3;
                    UsedUnearthThisTurn = UsedAssembleThisTurn = UsedDisassembleThisTurn = UsedFactionCraftThisTurn = true;   // the whole Excavation phase
                    Log($"Bloom Forth: a Blooming Briar burst from the Thorn Seeds at {a} with 3 Thorns.");
                    return true;
                }
            });
        }

        private static IEnumerable<TokenInstance> UnguardedStructures(HexTileState t, int me) =>
            t.Tokens.Where(k => k.OwnerPlayerIndex != me && k.Type != TokenType.Coin && !t.Units.Any(u => u.OwnerPlayerIndex == k.OwnerPlayerIndex));

        // ---------------- Abilities any player can use ----------------
        private void AddGeneral(List<AbilitySpec> L, PlayerState p, int me)
        {
            // The Capybara Trader's stall: any other player with a unit on his tile may buy 1 Traded Good per turn
            var capyOwner = Players.FirstOrDefault(x => x.Faction != null && x.Faction.Id == FactionId.CapybaraCaravan);
            if (capyOwner != null && capyOwner.PlayerIndex != me)
                L.Add(new AbilitySpec
                {
                    Id = "buy_from_trader", Name = "Buy from the Capybara Trader", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None, General = true,
                    Summary = "Free, once per turn, with one of your units on the Capybara Trader's tile: buy 1 Traded Good from his stall. The Capybaras gain 1 Authority and 1 of your basic units visits a Wallow as a guest.",
                    Check = pl =>
                    {
                        if (BoughtFromTraderThisTurn(pl)) return "You already bought from the Trader this turn.";
                        var tt = Board.Values.FirstOrDefault(t => t.Units.Any(u => u.OwnerPlayerIndex == capyOwner.PlayerIndex && u.Definition.Id == "capybara_trader"));
                        if (tt == null) return "The Capybara Trader isn't on the board.";
                        if (!tt.Units.Any(u => u.OwnerPlayerIndex == me)) return "You need a unit on the Capybara Trader's tile.";
                        if (TradedGoodsStall.Count == 0) return "The Trader's stall is empty.";
                        return TradedGoodsStall.Any(g => CanAfford(pl, g.Cost)) ? null : "You can't afford anything in the stall.";
                    },
                    Choices = (pl, a, b) => TradedGoodsStall.Select(g => $"Buy {g.Title} (cost {g.Cost})").ToList(),
                    Run = (pl, a, b, o) =>
                    {
                        if (!CanBuyTradedGood(pl, o, out var why)) return Nope(why);
                        BuyTradedGood(pl, o);
                        return true;
                    }
                });

            // War Horn (crafted relic): discard it in your Main phase for 1 free Move action this turn
            if (HasTableRelic(p, "war_horn"))
                L.Add(new AbilitySpec
                {
                    Id = "war_horn", Name = "Sound the War Horn", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None, General = true,
                    Summary = "Discard your crafted War Horn to gain 1 extra Move this turn (it works even with no Main phase actions left).",
                    Check = pl => HasTableRelic(pl, "war_horn") ? null : "You have no crafted War Horn.",
                    Run = (pl, a, b, o) =>
                    {
                        if (!DiscardTableRelic(pl, "war_horn")) return false;
                        FreeMoveActions++;
                        Log($"{pl.DisplayName} sounded the War Horn: 1 free Move action this turn.");
                        return true;
                    }
                });

            var horde = Players.FirstOrDefault(x => x.Faction != null && x.Faction.Id == FactionId.HordeOfTheMillions);
            if (horde != null)
            {
                int hs = horde.PlayerIndex;
                Func<HexTileState, bool> hordeLaunchable = t => t.Units.Any(u => u.OwnerPlayerIndex == hs && (u.Definition.Id == "millions" || u.Definition.Id == "king_of_the_millions"));

                L.Add(new AbilitySpec
                {
                    Id = "catapult_craft", Name = "Craft a Catapult", Phase = TurnPhase.ExcavationPhase, Target = AbilityTarget.Tile, General = true,
                    Summary = "Any player, free craft while one is in the supply (2 in the game): discard 1 Stone and 1 Wood to place a Catapult Token on a tile with a Millions unit and at least one of your units. It has 2 uses, once per turn.",
                    Prompt1 = "Click a tile with a Millions unit and your unit.",
                    Check = pl => TokenSupplyLeft(pl, TokenType.Catapult) <= 0 ? "Both Catapults are on the board." :
                                  !CanAfford(pl, new ResourceCost(wood: 1, stone: 1)) ? "Needs 1 Stone and 1 Wood." : null,
                    Legal1 = (pl, t) => t.Units.Any(u => u.OwnerPlayerIndex == hs && u.Definition.Id == "millions") &&
                                        t.Units.Any(u => u.OwnerPlayerIndex == me) && CanPlaceTokenOn(t, TokenType.Catapult),
                    Run = (pl, a, b, o) =>
                    {
                        SpendResources(pl, new ResourceCost(wood: 1, stone: 1));
                        PlaceToken(a, TokenType.Catapult, pl);
                        Log($"{pl.DisplayName} built a Catapult at {a}.");
                        return true;
                    }
                });

                // What a Catapult can launch: you pick 1 to 3 units (the King counts as one). Encoded king*10 + Millions.
                Func<HexTileState, List<int>> catapultLoads = t =>
                {
                    int mil = t.Units.Count(u => u.OwnerPlayerIndex == hs && u.Definition.Id == "millions");
                    bool king = t.Units.Any(u => u.OwnerPlayerIndex == hs && u.Definition.Id == "king_of_the_millions");
                    var loads = new List<int>();
                    for (int n = 1; n <= Mathf.Min(3, mil); n++) loads.Add(n);
                    if (king) for (int n = 0; n <= Mathf.Min(2, mil); n++) loads.Add(10 + n);
                    return loads;
                };
                L.Add(new AbilitySpec
                {
                    Id = "catapult_fire", Name = "Fire your Catapult", Phase = TurnPhase.MainPhase, Target = AbilityTarget.TwoTiles, General = true,
                    Summary = "Once per turn per Catapult: launch 1 to 3 Millions units (and/or the King; you choose how many) from the Catapult's tile to any tile within 3 tiles (no straight line needed). Everyone except the Horde with a piece where they land draws a Forage card. Non-Horde owners gain 1 Authority.",
                    Prompt1 = "Click your Catapult's tile.", Prompt2 = "Click the landing tile (any tile within 3 tiles).",
                    Check = pl => !Board.Values.Any(t => t.Tokens.Any(k => k.Type == TokenType.Catapult && k.OwnerPlayerIndex == me)) ? "You don't own a Catapult on the board." : null,
                    Legal1 = (pl, t) => t.Tokens.Any(k => k.Type == TokenType.Catapult && k.OwnerPlayerIndex == me) &&
                                        Uses($"catapult@{t.Coord.q},{t.Coord.r}") == 0 && hordeLaunchable(t),
                    Legal2 = (pl, t1, t2) =>
                    {
                        if (!CanAddUnitToTile(t2, hs)) return false;
                        int d = HexCoord.Distance(t1.Coord, t2.Coord);   // any tile within 3, not only straight lines
                        if (d >= 1 && d <= 3) return true;
                        return false;
                    },
                    Choices = (pl, a, b) =>
                    {
                        if (!Board.TryGetValue(a, out var t)) return new List<string>();
                        return catapultLoads(t).Select(code =>
                        {
                            int n = code % 10;
                            string mil = n == 0 ? "" : $"{n} Millions unit{(n == 1 ? "" : "s")}";
                            return code >= 10 ? (n == 0 ? "Launch the King" : $"Launch the King and {mil}") : $"Launch {mil}";
                        }).ToList();
                    },
                    Run = (pl, a, b, o) =>
                    {
                        var from = Board[a];
                        var to = Board[b];
                        var loads = catapultLoads(from);
                        if (loads.Count == 0) return false;
                        int load = loads[Mathf.Clamp(o, 0, loads.Count - 1)];
                        int room = RoomOnTile(to, hs);
                        var group = new List<UnitInstance>();
                        if (load >= 10) group.AddRange(from.Units.Where(u => u.OwnerPlayerIndex == hs && u.Definition.Id == "king_of_the_millions").Take(1));
                        group.AddRange(from.Units.Where(u => u.OwnerPlayerIndex == hs && u.Definition.Id == "millions").Take(load % 10));
                        group = group.Take(Mathf.Min(3, room)).ToList();
                        if (group.Count == 0) return false;
                        RelocateUnits(from, to, group, TravelKind.Leap);   // flung through the air
                        ApplyFireEntryDamage(to, group, hs);
                        var cat = from.Tokens.First(k => k.Type == TokenType.Catapult && k.OwnerPlayerIndex == me);
                        cat.RemainingUses--;
                        MarkUsed($"catapult@{a.q},{a.r}");
                        Log($"{pl.DisplayName}'s Catapult launched {group.Count} unit(s) from {a} to {b}.");
                        if (cat.RemainingUses <= 0) { from.Tokens.Remove(cat); Log("The Catapult is used up and goes back to the supply."); }
                        foreach (var op in Players.Where(x => x.PlayerIndex != hs))
                        {
                            bool piece = to.Units.Any(u => u.OwnerPlayerIndex == op.PlayerIndex) ||
                                         (to.Building != null && to.Building.OwnerPlayerIndex == op.PlayerIndex) ||
                                         to.Tokens.Any(k => k.OwnerPlayerIndex == op.PlayerIndex);
                            if (piece) DrawAndResolveForageCard(op, $"a Horde Catapult launched Millions onto {to.Coord}, a tile with your pieces.");
                        }
                        if (me != hs) AwardAuthority(me, 1, "Used a Catapult");
                        return true;
                    }
                });
            }

            var squirrels = Players.FirstOrDefault(x => x.Faction != null && x.Faction.Id == FactionId.FirestartingSquirrels);
            if (squirrels != null && squirrels.PlayerIndex != me)
            {
                L.Add(new AbilitySpec
                {
                    Id = "extinguish", Name = "Put out a Fire Tile", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile, General = true,
                    Summary = "With your unit on a Fire Tile: discard 1 Stone to remove that Fire Tile.",
                    Prompt1 = "Click a Fire Tile with your unit on it.",
                    Check = pl => Count(pl, ResourceType.Stone) < 1 ? "Needs 1 Stone." : null,
                    Legal1 = (pl, t) => t.Overlay == FactionOverlayTileType.Fire && t.Units.Any(u => u.OwnerPlayerIndex == me),
                    Run = (pl, a, b, o) =>
                    {
                        RemoveResources(pl, ResourceType.Stone, 1);
                        RemoveFireTile(Board[a]);   // no Authority for it since 0.8.22
                        return true;
                    }
                });
            }
        }

        // ---------------- Traded Goods bought from the Capybara Trader ----------------
        private void AddTradedGoods(List<AbilitySpec> L, PlayerState p, int me)
        {
            Func<string, bool> has = id => p.PurchasedTradedGoods.Any(g => g.Id == id);
            Action<string> spend = id =>
            {
                var g = p.PurchasedTradedGoods.First(x => x.Id == id);
                p.PurchasedTradedGoods.Remove(g);
                TradedGoodsDiscard.Add(g);
                TradedGoodUsed(p, g);
            };
            var capy = Players.FirstOrDefault(x => x.Faction != null && x.Faction.Id == FactionId.CapybaraCaravan);

            if (has("tg_prayer_beads"))
                L.Add(new AbilitySpec
                {
                    Id = "tg_prayer_beads", Name = "Prayer Beads (Traded Good)", Phase = TurnPhase.ExcavationPhase, Target = AbilityTarget.None, General = true,
                    Summary = "Draw the top 2 cards of the relic deck, then discard this card.",
                    Run = (pl, a, b, o) =>
                    {
                        for (int i = 0; i < 2; i++) { var d = DrawRelicCard(); if (d != null) pl.RelicHand.Add(d); }
                        spend("tg_prayer_beads");
                        Log($"{pl.DisplayName} used Prayer Beads and drew 2 relic cards.");
                        return true;
                    }
                });

            if (has("tg_silver_spoon"))
                L.Add(new AbilitySpec
                {
                    Id = "tg_silver_spoon", Name = "Silver Spoon (Traded Good)", Phase = TurnPhase.ExcavationPhase, Target = AbilityTarget.None, General = true,
                    Summary = "Add 2 relic cards from the Discard Area to your Hand.",
                    Check = pl => RelicDiscardPile.Count == 0 ? "The Discard Area is empty." : null,
                    Run = (pl, a, b, o) =>
                    {
                        for (int i = 0; i < 2 && RelicDiscardPile.Count > 0; i++)
                        {
                            pl.RelicHand.Add(RelicDiscardPile[RelicDiscardPile.Count - 1]);
                            RelicDiscardPile.RemoveAt(RelicDiscardPile.Count - 1);
                        }
                        spend("tg_silver_spoon");
                        Log($"{pl.DisplayName} used the Silver Spoon: 2 relic cards from the Discard Area.");
                        return true;
                    }
                });

            if (has("tg_broken_pickaxe"))
                L.Add(new AbilitySpec
                {
                    Id = "tg_broken_pickaxe", Name = "Broken Pickaxe (Traded Good)", Phase = TurnPhase.ExcavationPhase,
                    Target = AbilityTarget.None, General = true,
                    Summary = "Excavation phase only (it stays in your hand until you use it): search the relic deck and add any 1 relic card of your choice to your Hand, then discard this card. The relic deck is shuffled after.",
                    Check = pl => RelicDeck.Count == 0 ? "The relic deck is empty, so there is nothing to search for." : null,
                    Choices = (pl, a, b) => RelicDeck.Select(r => r.Name).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList(),
                    Run = (pl, a, b, o) =>
                    {
                        var names = RelicDeck.Select(r => r.Name).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
                        if (names.Count == 0) return false;
                        string pick = names[Mathf.Clamp(o, 0, names.Count - 1)];
                        int i = RelicDeck.FindIndex(r => r.Name == pick);
                        var card = RelicDeck[i];
                        RelicDeck.RemoveAt(i);
                        pl.RelicHand.Add(card);
                        Shuffle(RelicDeck);
                        spend("tg_broken_pickaxe");
                        Log($"{pl.DisplayName} used the Broken Pickaxe to search the relic deck and took a relic card.");
                        return true;
                    }
                });

            if (has("tg_salve"))
                L.Add(new AbilitySpec
                {
                    Id = "tg_salve", Name = "Salve (Traded Good)", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile, General = true,
                    Summary = "Equip to one of your units: it gains +1 maximum HP and heals 1 HP, then discard this card.",
                    Prompt1 = "Click a tile with your unit.",
                    Legal1 = (pl, t) => t.Units.Any(u => u.OwnerPlayerIndex == me),
                    Choices = (pl, a, b) => Board[a].Units.Where(x => x.OwnerPlayerIndex == me).Select(x => $"{x.Definition.Name} ({x.CurrentHP}/{x.MaxHP} HP)").ToList(),
                    Run = (pl, a, b, o) =>
                    {
                        var mine = Board[a].Units.Where(x => x.OwnerPlayerIndex == me).ToList();
                        if (mine.Count == 0) return false;
                        var u = mine[Mathf.Clamp(o, 0, mine.Count - 1)];
                        u.MaxHP++;
                        u.CurrentHP = Mathf.Min(u.MaxHP, u.CurrentHP + 1);
                        spend("tg_salve");
                        Log($"{pl.DisplayName} used the Salve: {u.Definition.Name} is now {u.CurrentHP}/{u.MaxHP} HP.");
                        return true;
                    }
                });

            if (has("tg_horse_hair_brush"))
                L.Add(new AbilitySpec
                {
                    Id = "tg_horse_hair_brush", Name = "Horse Hair Brush (Traded Good)", Phase = TurnPhase.ExcavationPhase, Target = AbilityTarget.None, General = true,
                    Summary = "In your Excavation phase, discard this card: your next unearth or assemble is free.",
                    Check = pl => pl.HorseHairBrushReady ? "A free unearth or assemble is already waiting." : null,
                    Run = (pl, a, b, o) =>
                    {
                        spend("tg_horse_hair_brush");
                        pl.HorseHairBrushReady = true;
                        Log($"{pl.DisplayName} used the Horse Hair Brush: their next unearth or assemble is free.");
                        return true;
                    }
                });

            if (has("tg_clay_edict"))
                L.Add(new AbilitySpec
                {
                    Id = "tg_clay_edict", Name = "Clay Edict (Traded Good)", Phase = TurnPhase.MainPhase,
                    Target = AbilityTarget.Tile, General = true,
                    Summary = "Pick a tile with your units: every one of your units on it gets +1 tile movement this turn, then discard this card.",
                    Prompt1 = "Click a tile with your units.",
                    Legal1 = (pl, t) => t.Units.Any(u => u.OwnerPlayerIndex == me && u.ClayEdictTurns == 0),
                    Run = (pl, a, b, o) =>
                    {
                        var units = Board[a].Units.Where(x => x.OwnerPlayerIndex == me).ToList();
                        foreach (var u in units) u.ClayEdictTurns = 1;   // counts down at your next turn's start, so it lasts this turn
                        spend("tg_clay_edict");
                        Log($"{pl.DisplayName} used the Clay Edict on {units.Count} unit(s) at {a} (+1 movement this turn).");
                        return true;
                    }
                });
        }

        private void PlaceFireTile(HexTileState t, int ownerSeat)
        {
            if (t.Overlay != FactionOverlayTileType.Fire && ownerSeat >= 0 && ownerSeat < Players.Count && FireTilesLeft(Players[ownerSeat]) <= 0)
            {
                Log($"{Players[ownerSeat].DisplayName} has no Fire Tiles left in supply.");   // a supply never goes below 0
                return;
            }
            if (t.Overlay != FactionOverlayTileType.Fire)
            {
                t.UnderFireOverlay = t.Overlay;            // Fallen Leaves (or a Capybara stream) wait under the fire
                t.UnderFireOwner = t.OverlayOwnerPlayerIndex;
            }
            t.Overlay = FactionOverlayTileType.Fire;
            t.OverlayOwnerPlayerIndex = ownerSeat;
            t.FireBurns = 0;
            t.FireSpread = false;
        }

        /// <summary>Puts out a Fire Tile: the tile goes back to what it was before the fire.</summary>
        public void RemoveFireTile(HexTileState t)
        {
            if (t.Overlay != FactionOverlayTileType.Fire) return;
            t.Overlay = t.UnderFireOverlay;
            t.OverlayOwnerPlayerIndex = t.UnderFireOverlay == FactionOverlayTileType.None ? -1 : t.UnderFireOwner;
            t.UnderFireOverlay = FactionOverlayTileType.None;
            t.UnderFireOwner = -1;
            t.FireBurns = 0;
            t.FireSpread = false;
        }
    }
}
