using System.Collections.Generic;
using System.Linq;
using CrittersOfCalamity.Model;
using UnityEngine;

namespace CrittersOfCalamity.Engine
{
    /// <summary>
    /// A decision the game is waiting on: pick one of the buttons, click one of the highlighted tiles, or skip.
    /// While a choice is pending nothing else can happen.
    /// </summary>
    public class PendingChoiceState
    {
        public string Kind;
        public int PlayerIndex;
        public string Title;
        public string Prompt;
        public List<string> Options = new List<string>();
        public List<bool> OptionEnabled = new List<bool>();
        public List<HexCoord> Tiles = new List<HexCoord>();
        public bool CanSkip;
        public string SkipLabel = "Skip";

        // working data for the choice
        public HexCoord Coord;
        public HexCoord Coord2;              // slide_count: where the Penguins slide to
        public int Number;
        public List<RelicCardDef> Cards = new List<RelicCardDef>();
        public List<string> UnitIds = new List<string>();
        public List<ResourceType> Resources = new List<ResourceType>();
        public FactionSubDeckCardDef Good;   // a Traded Good being paid for
        public bool Flag;                    // hunger_pay: the Hunger effect is paid in full
        public int OtherPlayer = -1;         // barrage_target: the Briar player dealing the damage
    }

    public partial class CrittersGameEngine
    {
        public PendingChoiceState PendingChoice;
        public bool IsChoicePending => PendingChoice != null;

        /// <summary>Choice answers: option >= 0 picks a button; ChooseTile with a tile; ChooseSkip to skip.</summary>
        public const int ChooseTile = -1;
        public const int ChooseSkip = -2;

        private bool _endPhaseIgniteAsked;
        private bool _endPhaseFiresResolved;
        private int _hordeUpkeepLeft = -1;

        /// <summary>Choices waiting their turn (one opened while a battle or another choice was in progress).</summary>
        public List<PendingChoiceState> QueuedChoices = new List<PendingChoiceState>();

        private PendingChoiceState NewChoice(string kind, int seat, string title, string prompt)
        {
            var c = new PendingChoiceState { Kind = kind, PlayerIndex = seat, Title = title, Prompt = prompt };
            if (PendingChoice != null || PendingBattle != null) QueuedChoices.Add(c);
            else PendingChoice = c;
            return c;
        }

        /// <summary>Forest Clearing: pay 1 Wood or 1 Stone to gain 1 Wood and 1 Stone (or skip).</summary>
        private void OfferForestClearingChoice(PlayerState p)
        {
            var c = NewChoice("forest_clearing", p.PlayerIndex, "Forest Clearing", "Pay Forest Clearing's cost with 1 Wood or 1 Stone, then gain 1 Wood and 1 Stone.");
            AddOption(c, "Pay 1 Wood", p.ResourcePile.Contains(ResourceType.Wood));
            AddOption(c, "Pay 1 Stone", p.ResourcePile.Contains(ResourceType.Stone));
            c.CanSkip = false;
        }

        /// <summary>Thistle Barrage: the hit player chooses which of their units on the tile takes the next 1 HP hit.</summary>
        private void OfferBarrageTarget(PlayerState victim, HexTileState t, int briarPlayer, int hits, List<string> candidates)
        {
            var units = t.Units.Where(u => u.OwnerPlayerIndex == victim.PlayerIndex && candidates.Contains(u.InstanceId)).ToList();
            if (units.Count == 0 || hits <= 0) return;
            if (units.Count <= hits)
            {
                foreach (var u in units)
                {
                    u.CurrentHP -= 1;
                    Log($"Thistle Barrage hit {victim.DisplayName}'s {u.Definition.Name} ({Mathf.Max(0, u.CurrentHP)}/{u.MaxHP} HP).");
                    if (u.CurrentHP <= 0) RemoveUnitFromBoard(t, u, briarPlayer);
                }
                return;
            }
            var c = NewChoice("barrage_target", victim.PlayerIndex, "Thistle Barrage",
                hits == 1 ? "Choose which of your units takes 1 HP of damage." : $"Choose which of your units takes 1 HP of damage ({hits} hits left, each on a different unit).");
            c.Coord = t.Coord; c.Number = hits; c.OtherPlayer = briarPlayer;
            foreach (var u in units)
            {
                c.UnitIds.Add(u.InstanceId);
                AddOption(c, $"{u.Definition.Name} ({u.CurrentHP}/{u.MaxHP} HP)", true);
            }
        }

        /// <summary>Move 1 random resource from one player to another. Only the Firestarting Squirrels ever hold Charcoal,
        /// so another faction can't take a Charcoal card. Returns false if there was nothing to take.</summary>
        internal bool StealRandomResource(PlayerState from, PlayerState to)
        {
            var idxs = Enumerable.Range(0, from.ResourcePile.Count)
                .Where(i => from.ResourcePile[i] != ResourceType.Charcoal || to.Faction.Id == FactionId.FirestartingSquirrels).ToList();
            if (idxs.Count == 0) return false;
            int idx = idxs[_rng.Next(idxs.Count)];
            to.ResourcePile.Add(from.ResourcePile[idx]);
            from.ResourcePile.RemoveAt(idx);
            return true;
        }

        private void OpenNextQueuedChoice()
        {
            if (PendingChoice != null || PendingBattle != null || QueuedChoices.Count == 0) return;
            PendingChoice = QueuedChoices[0];
            QueuedChoices.RemoveAt(0);
        }

        // Necro-mouser Miasma: each removal event puts at most 1 unit per faction in the Cauldron
        private readonly HashSet<int> _cauldronCountedThisEvent = new HashSet<int>();

        /// <summary>Starts a new "removal event" (one battle, one ability, one command) for the Cauldron rule.</summary>
        public void BeginRemovalEvent() => _cauldronCountedThisEvent.Clear();

        private static void AddOption(PendingChoiceState c, string label, bool enabled = true)
        {
            c.Options.Add(label);
            c.OptionEnabled.Add(enabled);
        }

        public bool CanResolveChoice(int seat, int option, HexCoord tile, out string reason)
        {
            reason = null;
            var c = PendingChoice;
            if (c == null) { reason = "There's nothing to decide right now."; return false; }
            if (seat != c.PlayerIndex) { reason = $"Waiting on {Players[c.PlayerIndex].DisplayName} to decide."; return false; }
            if (option == ChooseSkip) { if (c.CanSkip) return true; reason = "You have to choose."; return false; }
            if (option == ChooseTile) { if (c.Tiles.Contains(tile)) return true; reason = "That tile isn't one of the choices."; return false; }
            if (option >= 99 && (c.Kind == "aao_recruit" || c.Kind == "aao_council")) return true;   // Rapidfire popups: a setting change (checked when applied)
            if (option < 0 || option >= c.Options.Count) { reason = "That isn't one of the choices."; return false; }
            if (!c.OptionEnabled[option]) { reason = "That choice isn't available."; return false; }
            return true;
        }

        public bool ResolveChoice(int seat, int option, HexCoord tile)
        {
            bool ok = ResolveChoiceCore(seat, option, tile);
            // the Horde's End phase carries on once a lured unit's battle and everything after it is done
            if (ok && _lureBattleResumesEndPhase && PendingBattle == null && PendingChoice == null && CurrentPhase == TurnPhase.EndPhase)
            {
                _lureBattleResumesEndPhase = false;
                ContinueEndPhase();
            }
            if (ok && _deferredAbilityAnim != null) { FlushDeferredAbilityAnim(); if (_deferredAbilityAnim == null) OnStateChanged?.Invoke(); }
            return ok;
        }

        private bool ResolveChoiceCore(int seat, int option, HexCoord tile)
        {
            if (!CanResolveChoice(seat, option, tile, out var why)) { if (why != null) Log(why); return false; }
            var c = PendingChoice;
            PendingChoice = null;
            var p = Players[c.PlayerIndex];
            bool skip = option == ChooseSkip;

            if (ResolveAaoChoice(c, p, option, tile, skip) || ResolveGoatChoice(c, p, option, tile, skip) || ResolveQueenChoice(c, p, option, tile, skip) || ResolveGlacierChoice(c, p, option, tile, skip) || ResolveRoadChoice(c, p, option, tile, skip) || ResolveKaiserChoice(c, p, option, tile, skip) || ResolveCockatriceChoice(c, p, option, tile, skip) || ResolveTanukiDrumChoice(c, p, option, tile, skip) || ResolveNegotiatorChoice(c, p, option, tile, skip) || ResolveQuarryChoice(c, p, option))
            { OpenNextQueuedChoice(); OnStateChanged?.Invoke(); return true; }

            switch (c.Kind)
            {
                case "chariot_pick":
                    {
                        string id = c.UnitIds.Count > 0 ? c.UnitIds[Mathf.Clamp(option < 0 ? 0 : option, 0, c.UnitIds.Count - 1)] : null;
                        if (id != null && Board.ContainsKey(c.Coord) && UnitSupplyLeft(p, id) > 0)
                        {
                            SpawnUnit(c.Coord, id, p, 1);
                            Log($"Damaged Anankian Chariot: a {p.Faction.Units.First(u => u.Id == id).Name} joined {p.DisplayName} at {c.Coord}.");
                        }
                    }
                    break;
                case "prophetic_vision":
                    if (skip)
                    {
                        for (int i = c.Cards.Count - 1; i >= 0; i--) RelicDeck.Add(c.Cards[i]); // back on top, same order
                        Log($"{p.DisplayName} looked at the top of the relic deck and left it as it was.");
                    }
                    else
                    {
                        var keep = c.Cards[option];
                        p.RelicHand.Add(keep);
                        foreach (var other in c.Cards.Where(x => x != keep)) RelicDeck.Insert(0, other); // bottom of the deck
                        Log($"{p.DisplayName} used Prophetic Vision: kept 1 card and put {c.Cards.Count - 1} on the bottom of the relic deck.");
                    }
                    FinishDrawPhaseDraw(p);
                    break;

                case "gracious_host":
                {
                    var at = c.Tiles.Contains(tile) ? tile : c.Tiles[0];
                    var id = GuestBasicId(p);
                    var made = id == null ? null : SpawnUnit(at, id, p, 1);
                    if (made != null && made.Count > 0)
                    {
                        made[0].IsGuest = true;
                        Log($"Gracious Host: {p.DisplayName}'s {made[0].Definition.Name} arrived at the Wallow at {at} as a Guest.");
                    }
                    break;
                }

                case "martyrdom":
                {
                    var t = Board[c.Coord];
                    int n = skip ? 0 : c.Number - option;
                    for (int i = 0; i < n; i++)
                    {
                        var pil = t.Units.FirstOrDefault(u => u.OwnerPlayerIndex == p.PlayerIndex && u.Definition.Id == "pilgrim");
                        if (pil == null) break;
                        t.Units.Remove(pil);
                        p.PlatypusFaith = Mathf.Min(5, p.PlatypusFaith + 1);   // (Martyrdom scores no Authority since 0.8.16: Alms does)
                        Log($"Martyrdom: a Pilgrim gave its life (+1 Faith).");
                    }
                    if (n == 0) Log($"{p.DisplayName}'s Pilgrims chose to live another day.");
                    break;
                }

                case "statue":
                    if (!skip && Board.TryGetValue(tile, out var st))
                    {
                        st.HasStatueOfGoddessBuff = true;
                        Log($"Statue of the Goddess: {p.DisplayName}'s units at {tile} gain +1 Attack in their next battle.");
                    }
                    break;

                case "aqueduct":
                    if (option == 0)
                    {
                        // pick which Hand card to discard
                        var pick = NewChoice("aqueduct_card", p.PlayerIndex, "Marble Aqueduct", "Choose the card from your Hand to discard (then draw 2 resources).");
                        pick.Cards = new List<RelicCardDef>(p.RelicHand);
                        foreach (var hc in p.RelicHand) AddOption(pick, $"Discard {hc.Name}");
                    }
                    else
                    {
                        // pick which 2 burned resources come back
                        var pick = NewChoice("aqueduct_burned", p.PlayerIndex, "Marble Aqueduct", "Choose the first burned resource to take back.");
                        AddBurnedResourceOptions(pick);
                        pick.Number = 0;
                    }
                    break;

                case "passage":
                {
                    var others = Players.Where(o => o.PlayerIndex != p.PlayerIndex).ToList();
                    var target = others[Mathf.Clamp(option, 0, others.Count - 1)];
                    int take = target.ResourcePile.Count >= 5 ? 2 : 1;
                    int took = 0;
                    for (int i = 0; i < take; i++)
                    {
                        if (!StealRandomResource(target, p)) break;
                        took++;
                    }
                    Log($"Underground Passage: {p.DisplayName} took {took} random resource(s) from {target.DisplayName}.");
                    break;
                }

                case "hallowed":
                {
                    var t = Board[tile];
                    var owners = t.Units.Where(u => !u.Definition.IsSpecialUnit && u.OwnerPlayerIndex != p.PlayerIndex).Select(u => u.OwnerPlayerIndex).Distinct().ToList();
                    if (owners.Count == 0) break;
                    if (owners.Count == 1) RemoveHallowed(p, t, owners[0]);
                    else
                    {
                        var next = NewChoice("hallowed_owner", p.PlayerIndex, "Hallowed Ground", $"Whose basic unit at {tile} is removed?");
                        next.Coord = tile;
                        foreach (var s in owners)
                            AddOption(next, $"{Players[s].DisplayName}'s {t.Units.First(u => u.OwnerPlayerIndex == s && !u.Definition.IsSpecialUnit).Definition.Name}");
                        next.UnitIds = owners.Select(s => s.ToString()).ToList();
                    }
                    break;
                }

                case "hallowed_owner":
                    RemoveHallowed(p, Board[c.Coord], int.Parse(c.UnitIds[option]));
                    break;

                case "forbidden_jar":
                    ResolveForbiddenJar(p, tile);
                    break;
                case "round1_rebuild":
                    ResolveRoundOneRebuild(p, c.Tiles.Contains(tile) ? tile : c.Tiles[0]);
                    break;
                case "windmill":
                    if (!skip) ResolveWindmill(p, tile);
                    break;
                case "necro_cowardice":
                    ResolveCowardice(p, tile);
                    break;
                case "cowardice_place":
                    ResolveCowardicePlace(p, c, tile);
                    break;
                case "cowardice_miasma":
                    if (!skip) ResolveCowardiceMiasma(p, c, tile);
                    break;

                case "fire_entry":
                    ResolveFireEntry(p, c, option);
                    break;

                case "plague":
                    if (!skip && MiasmaTilesLeft(p) > 0)
                    {
                        PlaceOverlayTile(tile, FactionOverlayTileType.Miasma_Revealed, p.PlayerIndex);
                        Log($"Plague: {p.DisplayName} spread a Miasma Tile to {tile}.");
                    }
                    break;

                case "ignite_card":
                    if (skip) { ContinueEndPhase(); break; }
                    c.Cards = new List<RelicCardDef> { p.RelicHand[option] };
                    {
                        var next = NewChoice("ignite_remove", p.PlayerIndex, "Ignite", "Click the Fire Tile to remove.");
                        next.Cards = c.Cards;
                        next.Tiles = Board.Values.Where(t => t.Overlay == FactionOverlayTileType.Fire && t.OverlayOwnerPlayerIndex == p.PlayerIndex).Select(t => t.Coord).ToList();
                        next.CanSkip = true; next.SkipLabel = "Don't Ignite";
                    }
                    break;

                case "ignite_remove":
                {
                    if (skip) { ContinueEndPhase(); break; }
                    var legal = IgnitePlacementTiles(p, tile);
                    if (legal.Count == 0) { Log("Ignite: no legal tile for the new Fire Tile, so nothing happened."); ContinueEndPhase(); break; }
                    var next = NewChoice("ignite_place", p.PlayerIndex, "Ignite", "Click the forest tile for the new Fire Tile (next to an enemy unit).");
                    next.Cards = c.Cards;
                    next.Coord = tile;
                    next.Tiles = legal;
                    break;
                }

                case "necro_loot":
                {
                    if (skip) break;
                    var r = (ResourceType)int.Parse(c.UnitIds[option]);
                    GainSpecificResourceFromDeck(p, r);
                    var necro = Players[c.Number];
                    necro.NecromouserCauldronDeadCount++;
                    Log($"{p.DisplayName} looted 1 {r} from the fallen unit's equipment; {necro.DisplayName} adds a Skeleton to the Cauldron.");
                    break;
                }

                case "demon_relic":
                {
                    int i = (!skip && option >= 0 && option < c.Cards.Count) ? option : 0;
                    var card = c.Cards.Count > i ? c.Cards[i] : null;
                    if (card == null || !p.RelicHand.Contains(card)) card = p.RelicHand.FirstOrDefault();
                    if (card == null) break;
                    p.RelicHand.Remove(card); RelicDiscardPile.Add(card);
                    Log($"Canto Inferno: {p.DisplayName} discarded {card.Name} for {c.Title}.");
                    break;
                }

                case "vault_disassemble":
                    VaultDisassemble(p, skip ? 0 : option);
                    break;

                case "necro_awaken":
                    NecroAwaken(p, c.Tiles.Contains(tile) ? tile : c.Tiles[0]);
                    break;

                case "plague_summon":
                    if (skip) break;
                    SpawnUnit(tile, "millions", p, 1);
                    Log($"Plague: Sickness: {p.DisplayName} summoned 1 Millions at {tile}.");
                    break;

                case "slide_count":
                    if (option >= 0) DoSlide(p, c.Coord, c.Coord2, option + 1);
                    break;

                case "resource_limit":
                {
                    var t = (option >= 0 && option < c.Resources.Count) ? c.Resources[option] : c.Resources.FirstOrDefault();
                    int i = p.ResourcePile.IndexOf(t);
                    if (i < 0 && p.ResourcePile.Count > 0) i = p.ResourcePile.Count - 1;
                    if (i >= 0)
                    {
                        var gone = p.ResourcePile[i];
                        ReturnResourceToDeck(p.ResourcePile, i);
                        Log($"Resource limit: {p.DisplayName} put 1 {gone} back in the resource deck.");
                    }
                    ContinueEndPhase();
                    break;
                }

                case "hand_limit":
                {
                    int potionAt = option - p.RelicHand.Count - p.TableRelics.Count;
                    if (potionAt >= 0 && potionAt < p.Potions.Count)
                    {
                        Log($"Hand limit: {p.DisplayName} discarded a {PotionName(p.Potions[potionAt])}.");
                        p.Potions.RemoveAt(potionAt);
                        ContinueEndPhase();
                        break;
                    }
                    bool fromHand = option < p.RelicHand.Count;
                    var gone = fromHand ? p.RelicHand[option] : p.TableRelics[option - p.RelicHand.Count];
                    if (fromHand) p.RelicHand.RemoveAt(option); else p.TableRelics.RemoveAt(option - p.RelicHand.Count);
                    RelicDiscardPile.Add(gone);
                    Log($"Hand limit: {p.DisplayName} discarded {gone.Name} ({(fromHand ? "uncrafted" : "crafted")}).");
                    ContinueEndPhase();
                    break;
                }

                case "gluttony_lure":
                    ResolveGluttonyLure(p, option);
                    break;

                case "horde_upkeep":
                {
                    var pay = option == 1 ? ResourceType.Stone : ResourceType.Wood;
                    if (!p.ResourcePile.Contains(pay)) pay = pay == ResourceType.Wood ? ResourceType.Stone : ResourceType.Wood;
                    RemoveResources(p, pay, 1);
                    _hordeUpkeepLeft--;
                    Log($"{p.DisplayName} paid Burrow Upkeep with 1 {pay}.");
                    ContinueEndPhase();
                    break;
                }

                case "forest_clearing":
                {
                    var payWith = option == 1 ? ResourceType.Stone : ResourceType.Wood;
                    int idx = p.ResourcePile.IndexOf(payWith);
                    if (idx < 0) { payWith = payWith == ResourceType.Wood ? ResourceType.Stone : ResourceType.Wood; idx = p.ResourcePile.IndexOf(payWith); }
                    if (idx < 0) break;
                    ReturnResourceToDeck(p.ResourcePile, idx);
                    GainSpecificResourceFromDeck(p, ResourceType.Wood);
                    GainSpecificResourceFromDeck(p, ResourceType.Stone);
                    Log($"Forest Clearing: {p.DisplayName} paid 1 {payWith} and gained 1 Wood and 1 Stone.");
                    break;
                }

                case "hunger_pay":
                {
                    var r = skip ? p.ResourcePile.FirstOrDefault(x => x != ResourceType.Rotten) : ResourceForOption(option);
                    int ri = p.ResourcePile.IndexOf(r);
                    if (ri < 0) ri = Mathf.Max(0, p.ResourcePile.FindIndex(x => x != ResourceType.Rotten));
                    if (p.SpendableCount > 0)
                    {
                        var eaten = p.ResourcePile[ri];
                        ReturnResourceToDeck(p.ResourcePile, ri);
                        Log($"Curly Tail ate 1 {eaten}.");
                    }
                    if (c.Number > 1 && p.SpendableCount > 0)
                    {
                        var next = NewChoice("hunger_pay", p.PlayerIndex, "Curly Tail is hungry", "Choose the next resource for Curly Tail to eat.");
                        AddResourceOptions(next, p);
                        next.Number = c.Number - 1;
                        next.Flag = c.Flag;
                    }
                    else
                    {
                        FinishCurlyTailHunger(p, c.Flag);
                        if (CurrentPhase == TurnPhase.MainPhase && Players[CurrentTurnPlayerIndex] == p) ExecuteEndPhase();
                    }
                    break;
                }

                case "tg_pay":
                {
                    if (c.Good == null) break;
                    var r = skip ? p.ResourcePile.FirstOrDefault() : ResourceForOption(option);
                    int ri = p.ResourcePile.IndexOf(r);
                    if (ri < 0 && p.SpendableCount > 0) ri = p.ResourcePile.FindIndex(x => x != ResourceType.Rotten);
                    if (ri >= 0) { r = p.ResourcePile[ri]; ReturnResourceToDeck(p.ResourcePile, ri); Log($"{p.DisplayName} paid 1 {r} for {c.Good.Title}."); }
                    PayTradedGoodRest(p, c.Good, c.Number - 1);
                    break;
                }

                case "barrage_pay":
                {
                    var r = skip ? (p.ResourcePile.Count > 0 ? p.ResourcePile[0] : ResourceType.Wood) : ResourceForOption(option);
                    int ri = p.ResourcePile.IndexOf(r);
                    if (ri < 0 && p.SpendableCount > 0) ri = p.ResourcePile.FindIndex(x => x != ResourceType.Rotten);
                    if (ri >= 0) { r = p.ResourcePile[ri]; ReturnResourceToDeck(p.ResourcePile, ri); Log($"{c.Title}: {p.DisplayName} spent 1 {r}."); }
                    if (c.Number > 1 && p.SpendableCount > 0)
                    {
                        var next = NewChoice("barrage_pay", p.PlayerIndex, c.Title, "Choose the next resource to spend.");
                        AddResourceOptions(next, p);
                        next.Number = c.Number - 1;
                    }
                    break;
                }

                case "barrage_target":
                {
                    // The player hit by Thistle Barrage picks which of their units take the 1 HP hits (different units).
                    if (!Board.TryGetValue(c.Coord, out var bt)) break;
                    var mine = bt.Units.Where(u => u.OwnerPlayerIndex == p.PlayerIndex && c.UnitIds.Contains(u.InstanceId)).ToList();
                    if (mine.Count == 0) break;
                    var hit = (!skip && option >= 0 && option < c.UnitIds.Count) ? mine.FirstOrDefault(u => u.InstanceId == c.UnitIds[option]) : null;
                    if (hit == null) hit = mine.OrderBy(u => u.CurrentHP).First();
                    hit.CurrentHP -= 1;
                    Log($"Thistle Barrage: {p.DisplayName} took the hit on {hit.Definition.Name} ({Mathf.Max(0, hit.CurrentHP)}/{hit.MaxHP} HP).");
                    if (hit.CurrentHP <= 0) RemoveUnitFromBoard(bt, hit, c.OtherPlayer);
                    if (c.Number > 1) OfferBarrageTarget(p, bt, c.OtherPlayer, c.Number - 1, c.UnitIds.Where(id => id != hit.InstanceId).ToList());
                    break;
                }

                case "bloom_target":
                {
                    if (!Board.TryGetValue(c.Coord, out var bt2)) break;
                    var mine = bt2.Units.Where(u => u.OwnerPlayerIndex == p.PlayerIndex && c.UnitIds.Contains(u.InstanceId)).ToList();
                    if (mine.Count == 0) break;
                    var hit = (!skip && option >= 0 && option < c.UnitIds.Count) ? mine.FirstOrDefault(u => u.InstanceId == c.UnitIds[option]) : null;
                    BloomHit(bt2, hit ?? mine.OrderBy(u => u.CurrentHP).First(), c.OtherPlayer);
                    break;
                }

                case "greed":
                    if (option == 1) { GainSpecificResourceFromDeck(p, ResourceType.Gold); Log($"Greed: {p.DisplayName} took 1 Gold."); }
                    else AwardAuthority(p.PlayerIndex, 1, "Greed (Lord of War won a battle)");
                    break;

                case "spoils":
                    GainSpecificResourceFromDeck(p, option == 1 ? ResourceType.Stone : ResourceType.Wood);
                    Log($"Spoils of War: {p.DisplayName} gained 1 {(option == 1 ? "Stone" : "Wood")}.");
                    break;

                case "flameweaver_burn":
                {
                    var card = c.Cards[Mathf.Clamp(option, 0, c.Cards.Count - 1)];
                    if (p.RelicHand.Remove(card)) { BurnedRelics.Add(card); SquirrelsBurnedRelic(p, card); }
                    Log($"Flameweaver: {p.DisplayName} burned {card.Name}.");
                    break;
                }
                case "dredge_relic":
                {
                    var card = c.Cards[Mathf.Clamp(option, 0, c.Cards.Count - 1)];
                    if (p.RelicHand.Remove(card)) RelicDiscardPile.Add(card);
                    int slot = c.Number;
                    if (slot < 0 || slot >= TradedGoodsStall.Count) break;
                    var gone = TradedGoodsStall[slot];
                    TradedGoodsStall.RemoveAt(slot);
                    TradedGoodsDiscard.Add(gone);
                    Log($"Dredge: {p.DisplayName} discarded {card.Name} and took {gone.Title} out of the Trader's stall.");
                    var pick = NewChoice("dredge_pick", p.PlayerIndex, "Dredge", $"Choose the Traded Good that replaces {gone.Title} in the stall.");
                    foreach (var g in TradedGoodsDeck.GroupBy(g => g.Id).Select(x => x.First()))
                    { AddOption(pick, $"<b>{g.Title}</b> (cost {g.Cost})\n{g.EffectText}"); pick.UnitIds.Add(g.Id); }
                    pick.Number = slot;
                    break;
                }
                case "dredge_pick":
                {
                    string id = c.UnitIds[Mathf.Clamp(option, 0, c.UnitIds.Count - 1)];
                    var g = TradedGoodsDeck.First(x => x.Id == id);
                    TradedGoodsDeck.Remove(g);
                    TradedGoodsStall.Insert(Mathf.Clamp(c.Number, 0, TradedGoodsStall.Count), g);
                    Shuffle(TradedGoodsDeck);
                    Log($"Dredge: {p.DisplayName} put {g.Title} in the Trader's stall.");
                    break;
                }

                case "grimoire_res_purged":
                {
                    var r = ResourceForOption(option);
                    int idx = p.ResourcePile.IndexOf(r);
                    if (idx < 0) idx = Mathf.Max(0, p.ResourcePile.FindIndex(x => x != ResourceType.Rotten));
                    if (p.ResourcePile.Count > 0) { r = p.ResourcePile[idx]; ReturnResourceToDeck(p.ResourcePile, idx); Log($"Grimoire: {p.DisplayName} discarded 1 {r}."); }
                    if (c.Number > 1 && p.SpendableCount > 0)
                    {
                        var next = NewChoice("grimoire_res_purged", p.PlayerIndex, "Grimoire", "Choose the second resource to discard.");
                        AddResourceOptions(next, p);
                        next.Number = 1;
                    }
                    else { GainPurged(p, 2); Log($"Grimoire: {p.DisplayName} gained 2 Purged."); }
                    break;
                }

                case "disruption_burn":
                case "disruption_burn2":
                {
                    var r = ResourceForOption(option);
                    int idx = p.ResourcePile.IndexOf(r);
                    if (idx < 0) idx = Mathf.Max(0, p.ResourcePile.FindIndex(x => x != ResourceType.Rotten));
                    if (p.SpendableCount > 0)
                    {
                        r = p.ResourcePile[idx];
                        p.ResourcePile.RemoveAt(idx);
                        BurnedResources.Add(r);
                        Log($"Disruption: {p.DisplayName} burned 1 {r}.");
                    }
                    if (c.Kind == "disruption_burn")
                    {
                        var next = NewChoice("disruption_burn2", p.PlayerIndex, "Disruption", "Choose the second resource to burn.");
                        AddResourceOptions(next, p);
                        next.Number = c.Number * 2 + (r == ResourceType.Gold ? 1 : 0);
                    }
                    else FinishDisruption(p, c.Number / 2, (c.Number & 1) == 1 || r == ResourceType.Gold);
                    break;
                }

                case "aqueduct_card":
                {
                    int i = Mathf.Clamp(option, 0, p.RelicHand.Count - 1);
                    if (p.RelicHand.Count > 0)
                    {
                        var gone = p.RelicHand[i];
                        p.RelicHand.RemoveAt(i);
                        RelicDiscardPile.Add(gone);
                        p.ResourcePile.Add(DrawRandomResourceCard());
                        p.ResourcePile.Add(DrawRandomResourceCard());
                        Log($"Marble Aqueduct: {p.DisplayName} discarded {gone.Name} to draw 2 resources.");
                    }
                    break;
                }

                case "aqueduct_burned":
                {
                    var want = ResourceForOption(option);
                    if (BurnedResources.Remove(want)) { p.ResourcePile.Add(want); Log($"Marble Aqueduct: {p.DisplayName} took back 1 burned {want}."); }
                    if (c.Number == 0 && BurnedResources.Count > 0)
                    {
                        var next = NewChoice("aqueduct_burned", p.PlayerIndex, "Marble Aqueduct", "Choose the second burned resource to take back.");
                        AddBurnedResourceOptions(next);
                        next.Number = 1;
                    }
                    break;
                }

                case "trader_visit":
                    if (!skip && option >= 0 && option < TradedGoodsStall.Count && CanAfford(p, TradedGoodsStall[option].Cost) && !BoughtFromTraderThisTurn(p))
                        BuyTradedGood(p, option);
                    else Log($"{p.DisplayName} didn't buy from the Capybara Trader.");
                    break;

                case "guest_unit":
                {
                    // The buyer has more than one basic unit to choose from: now pick the Wallow
                    if (skip || option < 0 || option >= c.UnitIds.Count) { Log($"{p.DisplayName} didn't place a unit at a Wallow."); break; }
                    var capyP = Players.FirstOrDefault(pl => pl.Faction != null && pl.Faction.Id == FactionId.CapybaraCaravan);
                    if (capyP != null) OfferGuestWallow(p, capyP, c.UnitIds[option]);
                    break;
                }

                case "guest_wallow":
                {
                    var basic = p.Faction.Units.FirstOrDefault(u => u.Id == (c.UnitIds.Count > 0 ? c.UnitIds[0] : null)) ?? p.Faction.Units.FirstOrDefault(u => !u.IsSpecialUnit);
                    if (basic == null) break;
                    var spawned = SpawnUnit(tile, basic.Id, p, 1);
                    foreach (var u in spawned) u.IsGuest = true;
                    Log(spawned.Count > 0 ? $"{p.DisplayName} placed a {basic.Name} as a guest at the Wallow {tile}." : $"{p.DisplayName} had no {basic.Name} to place as a guest.");
                    break;
                }

                case "ignite_place":
                {
                    var card = c.Cards[0];
                    if (p.RelicHand.Remove(card)) { BurnedRelics.Add(card); SquirrelsBurnedRelic(p, card); }
                    RemoveFireTile(Board[c.Coord]);
                    PlaceFireTile(Board[tile], p.PlayerIndex);
                    Log($"Ignite: {p.DisplayName} burned {card.Name} and moved a Fire Tile from {c.Coord} to {tile}.");
                    ContinueEndPhase();
                    break;
                }
            }

            OpenNextQueuedChoice();
            OnStateChanged?.Invoke();
            return true;
        }

        /// <summary>Hallowed Ground: tiles with another player's basic unit (never your own).</summary>
        public List<HexCoord> HallowedTiles(PlayerState p) =>
            Board.Values.Where(t => t.Units.Any(u => !u.Definition.IsSpecialUnit && u.OwnerPlayerIndex != p.PlayerIndex)).Select(t => t.Coord).ToList();

        private void RemoveHallowed(PlayerState p, HexTileState t, int ownerSeat)
        {
            if (ownerSeat == p.PlayerIndex) return;
            var victim = t.Units.FirstOrDefault(u => u.OwnerPlayerIndex == ownerSeat && !u.Definition.IsSpecialUnit);
            if (victim == null) return;
            RemoveUnitFromBoard(t, victim, p.PlayerIndex);
            Log($"Hallowed Ground removed {Players[ownerSeat].DisplayName}'s {victim.Definition.Name} at {t.Coord}.");
        }

        // ------------------------------------------------------------------
        // Choice openers
        // ------------------------------------------------------------------

        /// <summary>Part 14 "When Crafted" effects that need a choice. Returns true when a choice was opened.</summary>
        /// <summary>One option per resource kind in the burned area, enabled where there is one.</summary>
        private void AddBurnedResourceOptions(PendingChoiceState c)
        {
            foreach (var r in ResourceChoiceOrder)
            {
                int n = BurnedResources.Count(x => x == r);
                AddOption(c, $"{r} ({n} burned)", n > 0);
            }
        }

        private bool OfferCraftedRelicChoice(PlayerState p, RelicCardDef card)
        {
            switch (card.Id)
            {
                case "statue_of_the_goddess":
                {
                    var tiles = Board.Values.Where(t => t.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex)).Select(t => t.Coord).ToList();
                    if (tiles.Count == 0) return false;
                    var c = NewChoice("statue", p.PlayerIndex, "Statue of the Goddess", "Click a tile with your units. They gain +1 Attack in their next battle.");
                    c.Tiles = tiles;
                    return true;
                }
                case "marble_aqueduct":
                {
                    // Crafting it never depends on being able to discard: with an empty Hand and nothing burned it is simply crafted with no effect
                    if (p.RelicHand.Count == 0 && BurnedResources.Count == 0)
                    {
                        Log("Marble Aqueduct was crafted, but it had no effect: your Hand is empty (nothing to discard for A) and no resources are burned (nothing for B).");
                        Announce("Marble Aqueduct", $"{p.DisplayName} crafted the Marble Aqueduct. With no card in Hand to discard and no burned resources, it had no effect.");
                        return false;
                    }
                    var c = NewChoice("aqueduct", p.PlayerIndex, "Marble Aqueduct", "Choose one effect.");
                    AddOption(c, p.RelicHand.Count > 0 ? "A: discard 1 card from your Hand to draw 2 resources" : "A: discard 1 card from your Hand to draw 2 resources (your Hand is empty)", p.RelicHand.Count > 0);
                    AddOption(c, $"B: return 2 burned resources to your Resource Pile ({BurnedResources.Count} burned)", BurnedResources.Count > 0);
                    return true;
                }
                case "underground_passage":
                {
                    var c = NewChoice("passage", p.PlayerIndex, "Underground Passage", "Choose another player. Take 1 random resource from them (2 if they have 5 or more).");
                    foreach (var o in Players.Where(o => o.PlayerIndex != p.PlayerIndex))
                        AddOption(c, $"{o.DisplayName} ({o.ResourcePile.Count} resources)");
                    return true;
                }
                case "hallow_ground":
                {
                    var tiles = HallowedTiles(p);
                    if (tiles.Count == 0) return false;
                    var c = NewChoice("hallowed", p.PlayerIndex, "Hallowed Ground", "Click a tile to remove 1 enemy basic unit from it.");
                    c.Tiles = tiles;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Prophetic Vision (Papacy, start of the Draw phase): look at the top 3 relic cards, keep 1, bottom the rest.</summary>
        private bool OfferPropheticVision(PlayerState p)
        {
            if (p.Faction.Id != FactionId.PlatypusPapacy) return false;
            var cards = new List<RelicCardDef>();
            for (int i = 0; i < 3; i++) { var d = DrawRelicCard(); if (d != null) cards.Add(d); }
            if (cards.Count == 0) return false;
            var c = NewChoice("prophetic_vision", p.PlayerIndex, "Prophetic Vision",
                "The top cards of the relic deck. Add 1 to your Hand; the others go to the bottom. (Then you draw as normal.)");
            c.Cards = cards;
            foreach (var card in cards) AddOption(c, $"Keep {card.Name}");
            c.CanSkip = true;
            c.SkipLabel = "Don't take one (leave them on top)";
            return true;
        }

        /// <summary>Martyrdom: Pilgrims that end a Move action on a tile with enemy units may be removed for 1 Faith each.</summary>
        private void OfferMartyrdom(PlayerState p, HexTileState t)
        {
            int n = t.Units.Count(u => u.OwnerPlayerIndex == p.PlayerIndex && u.Definition.Id == "pilgrim");
            if (n == 0) return;
            var c = NewChoice("martyrdom", p.PlayerIndex, "Martyrdom",
                $"{n} Pilgrim(s) reached enemy units at {t.Coord}. Each one you remove gives 1 Faith.");
            c.Coord = t.Coord;
            c.Number = n;
            for (int k = n; k >= 1; k--) AddOption(c, $"Martyr {k} Pilgrim{(k > 1 ? "s" : "")}");
            c.CanSkip = true;
            c.SkipLabel = "Keep them";
        }

        /// <summary>Plague (Necro-mouser): after spending Gold on equipment, may place a Miasma Tile next to a Miasma Tile.</summary>
        private void OfferPlagueMiasma(PlayerState p)
        {
            if (MiasmaTilesLeft(p) <= 0) return;
            var tiles = Board.Values.Where(t => t.Overlay == FactionOverlayTileType.None && Neighbors(t).Any(IsMiasma)).Select(t => t.Coord).ToList();
            if (tiles.Count == 0) return;
            var c = NewChoice("plague", p.PlayerIndex, "Plague", "You spent Gold on equipment, so Miasma must spread: click a tile next to a Miasma Tile.");
            c.Tiles = tiles;
            c.CanSkip = false;   // Plague is mandatory
        }

        /// <summary>Ignite (Squirrels' End phase): legal tiles for the new Fire Tile after removing one.</summary>
        private List<HexCoord> IgnitePlacementTiles(PlayerState p, HexCoord removing)
        {
            // Ignite no longer needs a Squirrel nearby: any forest tile next to an enemy unit.
            return Board.Values.Where(t =>
                    (CanTakeFireTile(t) || t.Coord.Equals(removing)) &&
                    Neighbors(t).Any(n => HasEnemyUnits(n, p.PlayerIndex)))
                .Select(t => t.Coord).ToList();
        }

        /// <summary>Necro-mouser: loot 1 material used by the removed special unit's equipment (Necro adds a Skeleton to the Cauldron).</summary>
        private void OfferNecroEquipmentLoot(PlayerState looter, PlayerState necro, UnitInstance fallen)
        {
            var mats = new List<ResourceType>();
            foreach (var e in fallen.EquippedItems)
            {
                if (e.Cost.Wood > 0 && !mats.Contains(ResourceType.Wood)) mats.Add(ResourceType.Wood);
                if (e.Cost.Stone > 0 && !mats.Contains(ResourceType.Stone)) mats.Add(ResourceType.Stone);
                if (e.Cost.Gold > 0 && !mats.Contains(ResourceType.Gold)) mats.Add(ResourceType.Gold);
            }
            if (mats.Count == 0) return;
            var c = NewChoice("necro_loot", looter.PlayerIndex, "Loot the equipment",
                $"You removed {fallen.Definition.Name}. Take 1 of the materials from its equipment? ({necro.DisplayName} then adds a Skeleton to the Cauldron.)");
            c.Number = necro.PlayerIndex;
            foreach (var r in mats) { AddOption(c, $"Take 1 {r}"); c.UnitIds.Add(((int)r).ToString()); }
            c.CanSkip = true;
            c.SkipLabel = "Don't loot";
        }

        /// <summary>Traveling Caravan: the buyer places 1 basic unit from their supply on a Wallow of their choice as a guest.</summary>
        private void OfferGuestPlacement(PlayerState buyer, PlayerState capy)
        {
            // Any of the buyer's basic units with one left in their supply (a Papacy player can send a Pilgrim or a Crusader).
            var basics = buyer.Faction.Units.Where(u => !u.IsSpecialUnit && u.Id != "ensnared" && u.Id != "chrysalis" && UnitSupplyLeft(buyer, u.Id) > 0).ToList();
            if (basics.Count == 0)
            {
                GuestPlacementNotice(buyer, "You have no basic units left in your supply, so you couldn't place a guest at a Wallow.");
                return;
            }
            bool anyRoom = Board.Values.Any(t => t.Building != null && t.Building.Type == BuildingType.Wallow &&
                                                 t.Building.OwnerPlayerIndex == capy.PlayerIndex && CanAddUnitToTile(t, buyer.PlayerIndex));
            if (!anyRoom)
            {
                GuestPlacementNotice(buyer, "No Wallow has room for your unit, so you couldn't place a guest (a tile holds up to 6 units per faction, 4 factions and 12 units).");
                return;
            }
            if (basics.Count == 1) { OfferGuestWallow(buyer, capy, basics[0].Id); return; }
            var pick = NewChoice("guest_unit", buyer.PlayerIndex, "Visit a Wallow",
                "Your purchase lets you place 1 basic unit at a Wallow. It gains guest status there. Which unit?");
            foreach (var b in basics) { AddOption(pick, $"{b.Name} ({UnitSupplyLeft(buyer, b.Id)} in supply)"); pick.UnitIds.Add(b.Id); }
            pick.CanSkip = true;
            pick.SkipLabel = "Don't place a unit";
        }

        private void OfferGuestWallow(PlayerState buyer, PlayerState capy, string unitId)
        {
            var basic = buyer.Faction.Units.FirstOrDefault(u => u.Id == unitId);
            if (basic == null) return;
            var wallows = Board.Values.Where(t => t.Building != null && t.Building.Type == BuildingType.Wallow &&
                                                  t.Building.OwnerPlayerIndex == capy.PlayerIndex && CanAddUnitToTile(t, buyer.PlayerIndex))
                                      .Select(t => t.Coord).ToList();
            if (wallows.Count == 0)
            {
                GuestPlacementNotice(buyer, $"No Wallow has room for your {basic.Name}, so you couldn't place a guest (a tile holds up to 6 units per faction, 4 factions and 12 units).");
                return;
            }
            var c = NewChoice("guest_wallow", buyer.PlayerIndex, "Visit a Wallow",
                $"You bought a Traded Good, so you place 1 {basic.Name} from your supply on a Wallow. It gains guest status. Click a green Wallow.");
            c.Tiles = wallows;
            c.UnitIds.Add(unitId);
        }

        private void GuestPlacementNotice(PlayerState buyer, string why)
        {
            Log($"{buyer.DisplayName}: {why}");
            _privateNotices++;
            OnPrivateNotice?.Invoke(buyer.PlayerIndex, "Visit a Wallow", why);
        }

        /// <summary>A relic card's cost: free once the Horse Hair Brush has been used (its next unearth or assemble costs nothing).</summary>
        public ResourceCost RelicCostFor(PlayerState p, RelicCardDef card)
        {
            if (p.HorseHairBrushReady) return new ResourceCost();
            var c = new ResourceCost(card.Cost.Wood, card.Cost.Stone, card.Cost.Gold, card.Cost.AnyResource, card.Cost.Charcoal) { WoodOrStone = card.Cost.WoodOrStone };
            if (AllAtOnce) RapidfireMarkup(c);
            return c;
        }

        /// <summary>Rapidfire: every relic card costs 1 more of a resource it already uses (Wood first, then Stone, Gold, then any).</summary>
        public static void RapidfireMarkup(ResourceCost c)
        {
            if (c.Wood > 0) c.Wood++;
            else if (c.Stone > 0) c.Stone++;
            else if (c.Gold > 0) c.Gold++;
            else c.AnyResource++;
        }

        /// <summary>What a relic card costs to craft in this game (Rapidfire adds 1), before anyone's discounts.</summary>
        public ResourceCost RelicListCost(RelicCardDef card)
        {
            var c = new ResourceCost(card.Cost.Wood, card.Cost.Stone, card.Cost.Gold, card.Cost.AnyResource, card.Cost.Charcoal) { WoodOrStone = card.Cost.WoodOrStone };
            if (AllAtOnce) RapidfireMarkup(c);
            return c;
        }

        private void UseHorseHairBrushIfDiscounted(PlayerState p, RelicCardDef card)
        {
            if (!p.HorseHairBrushReady) return;
            var full = card.Cost;
            if (full.Wood + full.Stone + full.Gold + full.AnyResource + full.Charcoal == 0) return;
            p.HorseHairBrushReady = false;
            Log($"{p.DisplayName}'s Horse Hair Brush: {card.Name} cost nothing.");
        }

        private bool OfferIgnite(PlayerState p)
        {
            if (p.Faction.Id != FactionId.FirestartingSquirrels || p.RelicHand.Count == 0) return false;
            var fires = Board.Values.Where(t => t.Overlay == FactionOverlayTileType.Fire && t.OverlayOwnerPlayerIndex == p.PlayerIndex).ToList();
            if (!fires.Any(f => IgnitePlacementTiles(p, f.Coord).Any(x => !x.Equals(f.Coord)))) return false;
            var c = NewChoice("ignite_card", p.PlayerIndex, "Ignite",
                "End phase: burn 1 card from your Hand to move a Fire Tile onto a forest tile next to an enemy unit. Pick the card to burn.");
            foreach (var card in p.RelicHand) AddOption(c, $"Burn {card.Name}");
            c.CanSkip = true;
            c.SkipLabel = "Don't Ignite";
            return true;
        }
    }
}
