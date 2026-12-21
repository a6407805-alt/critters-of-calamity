using System;
using System.Collections.Generic;
using System.Linq;
using CrittersOfCalamity.Model;
using UnityEngine;

namespace CrittersOfCalamity.Engine
{
    /// <summary>
    /// Part 15 Faction 9: Goat Cabal. Purgatory, the Grimoire, Kleptomancy, Suspicion, the Goat abilities, and the
    /// five demons with their binding requirements and unbound penalties.
    ///
    /// Demon states: Unsummoned (card face down, never summoned), Bound (piece on the board), Unbound (it slipped its
    /// binding: the piece leaves the board and it can be rebound by paying only its Purged cost), Removed (an enemy or
    /// effect removed it from the board: it can't be summoned again).
    /// </summary>
    public partial class CrittersGameEngine
    {
        public const int DemonUnsummoned = 0, DemonBound = 1, DemonUnbound = 2, DemonRemoved = 3;
        public static readonly string[] DemonIds = { "faust", "the_midian", "serpentine_sovereign", "lord_of_war", "horned_beast" };

        public int DemonState(PlayerState p, string id) => p.DemonStates.TryGetValue(id, out var s) ? s : DemonUnsummoned;
        public static int DemonPurgedCost(string id) => id == "faust" || id == "the_midian" ? 2 : id == "horned_beast" ? 5 : 3;
        public static ResourceCost DemonResourceCost(string id) =>
            id == "faust" ? new ResourceCost(wood: 1) : new ResourceCost();
        /// <summary>Midian's summoning cost includes discarding 1 relic card from your Hand.</summary>
        public static int DemonRelicCost(string id) => id == "the_midian" ? 1 : 0;

        /// <summary>What summoning (or rebinding) this demon costs right now, or null if it can't be summoned.</summary>
        public string DemonCostLabel(PlayerState p, string id)
        {
            int st = DemonState(p, id);
            if (st == DemonBound || st == DemonRemoved) return null;
            var rc = DemonResourceCost(id);
            bool rebind = st == DemonUnbound;
            string res = rebind || (rc.Wood + rc.Stone + rc.Gold == 0) ? "" : $" + {rc}";
            if (!rebind && DemonRelicCost(id) > 0) res += $" + {DemonRelicCost(id)} relic card";
            return $"{DemonPurgedCost(id)} Purged{res}{(rebind ? " (rebind)" : "")}";
        }

        public bool CanAffordDemon(PlayerState p, string id)
        {
            int st = DemonState(p, id);
            if (st == DemonBound || st == DemonRemoved) return false;
            if (p.GoatPurged < DemonPurgedCost(id)) return false;
            return st == DemonUnbound || (CanAfford(p, DemonResourceCost(id)) && p.RelicHand.Count >= DemonRelicCost(id));
        }

        private string DemonName(PlayerState p, string id) => p.Faction.Units.First(u => u.Id == id).Name;

        private void LoseAuthority(PlayerState p, int n, string why)
        {
            if (n <= 0 || WinnerPlayerIndex >= 0) return;
            int before = p.Authority;
            p.Authority = Mathf.Max(0, p.Authority - n);
            Log($"{p.DisplayName} lost {before - p.Authority} Authority ({why}) -> Total: {p.Authority}/{VictoryAuthorityThreshold}.");
        }

        // ---------------- Purgatory ----------------

        /// <summary>Purges one of the player's Goats from this tile onto the Purgatory card.</summary>
        private bool PurgeGoatFrom(HexTileState t, PlayerState p)
        {
            var g = t.Units.FirstOrDefault(u => u.OwnerPlayerIndex == p.PlayerIndex && u.Definition.Id == "goat");
            if (g == null) return false;
            t.Units.Remove(g);
            p.GoatPurged++;
            return true;
        }

        /// <summary>"Gain Purged": Goats from the supply go onto the Purgatory card.</summary>
        private void GainPurged(PlayerState p, int n)
        {
            int k = Mathf.Min(n, UnitSupplyLeft(p, "goat"));
            p.GoatPurged += k;
        }

        /// <summary>"Remove Purged and place them into your supply".</summary>
        private void ReturnPurged(PlayerState p, int n) => p.GoatPurged = Mathf.Max(0, p.GoatPurged - n);

        // ---------------- Grimoire (Secrets of the Ancients) ----------------

        private void SetupGrimoire(PlayerState p)
        {
            p.Grimoire = RulebookDatabase.BuildGoatGrimoire14();
            Shuffle(p.Grimoire);
            p.GrimoireDiscard.Clear();
        }

        /// <summary>A Grimoire card was read: seat, card title, effect text, and whether it took effect.</summary>
        public event Action<int, string, string, bool> OnGrimoireRead;

        public void MillGrimoire(PlayerState p, int count)
        {
            for (int i = 0; i < count; i++) MillOneGrimoire(p);
        }

        private void MillOneGrimoire(PlayerState p)
        {
            if (p.Grimoire.Count == 0)
            {
                if (p.GrimoireDiscard.Count == 0) return;
                p.Grimoire.AddRange(p.GrimoireDiscard);
                p.GrimoireDiscard.Clear();
                Shuffle(p.Grimoire);
                Log($"{p.DisplayName} reshuffled the Grimoire.");
            }
            var card = p.Grimoire[p.Grimoire.Count - 1];
            p.Grimoire.RemoveAt(p.Grimoire.Count - 1);
            p.GrimoireDiscard.Add(card);
            bool paid = ApplyGrimoire(p, card.Id);
            p.LastGrimoireText = card.EffectText + (paid ? "" : " (fizzled)");
            Log($"{p.DisplayName} read the Grimoire: {card.EffectText}{(paid ? "" : " -> couldn't pay, the card fizzled.")}");
            // the table sees a Grimoire open and flip to this page (falls back to a popup with no animation listening)
            if (OnGrimoireRead != null) OnGrimoireRead(p.PlayerIndex, card.Title, card.EffectText, paid);
            else Announce($"{p.DisplayName} read the Grimoire", $"<b>{card.Title}</b>\n{card.EffectText}" + (paid ? "" : "\n<i>They couldn't pay its cost, so it fizzled.</i>"));
        }

        /// <summary>Applies one Grimoire card. Returns false (doing nothing) when its cost can't be paid.</summary>
        private bool ApplyGrimoire(PlayerState p, string id)
        {
            switch (id)
            {
                case "gr_purged_1": GainPurged(p, 1); return true;
                case "gr_trade_purged_auth":
                    if (p.GoatPurged < 1) return false;
                    ReturnPurged(p, 1); AwardAuthority(p.PlayerIndex, 1, "Grimoire"); return true;
                case "gr_auth_for_purged":
                    if (p.Authority < 2) return false;
                    LoseAuthority(p, 2, "Grimoire"); GainPurged(p, 2); return true;
                case "gr_hand_for_auth":
                {
                    if (p.RelicHand.Count < 1) return false;
                    var c = NewChoice("grimoire_discard", p.PlayerIndex, "Grimoire", "Discard 1 card from your Hand, then gain 2 Authority.");
                    c.Number = 2;
                    c.Cards = p.RelicHand.ToList();
                    foreach (var card in c.Cards) AddOption(c, card.Name);
                    return true;
                }
                case "gr_draw_for_auth":
                {
                    if (p.Authority < 2) return false;
                    LoseAuthority(p, 2, "Grimoire");
                    var d = DrawRelicCard(); if (d != null) p.RelicHand.Add(d);
                    return true;
                }
                case "gr_res_for_purged":
                {
                    if (p.SpendableCount < 2) return false;
                    var c = NewChoice("grimoire_res_purged", p.PlayerIndex, "Grimoire", "Choose the first resource to discard (you gain 2 Purged after the second).");
                    AddResourceOptions(c, p);
                    c.Number = 2;
                    return true;
                }
                case "gr_gold_2": GainSpecificResourceFromDeck(p, ResourceType.Gold); GainSpecificResourceFromDeck(p, ResourceType.Gold); return true;
                case "gr_gold_for_auth":
                    if (Count(p, ResourceType.Gold) < 1) return false;
                    RemoveResources(p, ResourceType.Gold, 1); AwardAuthority(p.PlayerIndex, 2, "Grimoire"); return true;
                case "gr_draw2_discard1":
                {
                    var drawn = new List<RelicCardDef>();
                    for (int i = 0; i < 2; i++) { var d = DrawRelicCard(); if (d != null) { p.RelicHand.Add(d); drawn.Add(d); } }
                    if (drawn.Count == 0) return true;
                    var c = NewChoice("grimoire_discard", p.PlayerIndex, "Grimoire", "You drew 2 relic cards. Discard 1 of them.");
                    c.Number = 0;
                    c.Cards = drawn;
                    foreach (var card in drawn) AddOption(c, card.Name);
                    return true;
                }
                case "gr_gold_1": GainSpecificResourceFromDeck(p, ResourceType.Gold); return true;
                case "gr_auth_for_gold":
                    if (p.Authority < 2) return false;
                    LoseAuthority(p, 2, "Grimoire"); GainSpecificResourceFromDeck(p, ResourceType.Gold); return true;
                case "gr_auth_3": AwardAuthority(p.PlayerIndex, 3, "Grimoire"); return true;
                case "gr_auth_gold_purged":
                    AwardAuthority(p.PlayerIndex, 1, "Grimoire"); GainSpecificResourceFromDeck(p, ResourceType.Gold); GainPurged(p, 1); return true;
                case "gr_gold_3_cost":
                    if (p.Authority < 1 || p.GoatPurged < 1) return false;
                    for (int i = 0; i < 3; i++) GainSpecificResourceFromDeck(p, ResourceType.Gold);
                    LoseAuthority(p, 1, "Grimoire"); ReturnPurged(p, 1); return true;
            }
            return true;
        }

        // ---------------- Turn hooks ----------------

        /// <summary>Start of a Draw phase: the Serpentine Sovereign's Royal Decree, and the Horned Beast's tribute.</summary>
        private void GoatStartOfDrawPhase(PlayerState p)
        {
            if (p.Faction.Id == FactionId.GoatCabal && p.RoyalDecreeArmed)
            {
                p.RoyalDecreeArmed = false;
                if (OnBoard(p, "serpentine_sovereign") && DemonState(p, "serpentine_sovereign") == DemonBound && Board.TryGetValue(p.RoyalDecreeTile, out var t))
                    ResolveRoyalDecree(p, t);
                else Log("Royal Decree lapsed: the Serpentine Sovereign is no longer bound.");
            }

            // Subservience restriction 3 is paid in the restricted player's Draw phase
            if (p.SubservienceTurnsLeft > 0 && p.SubservienceRestriction == 3)
            {
                var goat = Players.FirstOrDefault(o => o.Faction != null && o.Faction.Id == FactionId.GoatCabal && o.PlayerIndex != p.PlayerIndex);
                if (goat != null)
                {
                    // 3: give the Goat player 1 random resource; if you can't, they gain 1 Authority
                    if (StealRandomResource(p, goat)) Log($"Subservience: {p.DisplayName} gave {goat.DisplayName} 1 random resource.");
                    else AwardAuthority(goat.PlayerIndex, 1, $"Subservience: {p.DisplayName} had no resource to give");
                }
            }
        }

        /// <summary>Royal Decree: remove every unit, token, building and unique faction tile on the marked tile.</summary>
        private void ResolveRoyalDecree(PlayerState p, HexTileState t)
        {
            Log($"ROYAL DECREE: everything on {t.Coord} is removed!");
            foreach (var u in t.Units.ToList())
                if (t.Units.Contains(u)) RemoveUnitFromBoard(t, u, u.OwnerPlayerIndex == p.PlayerIndex ? -1 : p.PlayerIndex);
            if (t.Building != null)
            {
                if (t.Building.OwnerPlayerIndex != p.PlayerIndex) RemoveStructureForAuthority(t, null, true, p);
                else t.Building = null;
            }
            foreach (var tk in t.Tokens.ToList())
            {
                if (tk.Type == TokenType.Coin) continue;   // Coin Tokens can never be destroyed: only a Shrine scores them
                if (tk.OwnerPlayerIndex != p.PlayerIndex) RemoveStructureForAuthority(t, tk, false, p);
                else t.Tokens.Remove(tk);
            }
            // every unique faction tile goes (a Fire Tile and whatever it covered); +1 Authority if another faction's went
            bool destroyedEnemyTile = false;
            for (int guard = 0; guard < 3 && t.Overlay != FactionOverlayTileType.None; guard++)
            {
                if (t.OverlayOwnerPlayerIndex >= 0 && t.OverlayOwnerPlayerIndex != p.PlayerIndex) destroyedEnemyTile = true;
                ClearUniqueTile(t);
            }
            if (t.Overlay != FactionOverlayTileType.None) { t.Overlay = FactionOverlayTileType.None; t.OverlayOwnerPlayerIndex = -1; }
            if (destroyedEnemyTile) AwardAuthority(p.PlayerIndex, 1, "Royal Decree destroyed a unique faction tile");
        }

        /// <summary>Bound demons whose binding has been dealt with in this End phase.</summary>
        private readonly HashSet<string> _bindingsHandled = new HashSet<string>();

        private int GoatCircles(PlayerState p) =>
            Board.Values.Count(t => t.Building != null && t.Building.Type == BuildingType.SummoningCircle && t.Building.OwnerPlayerIndex == p.PlayerIndex);

        /// <summary>Whether a demon's binding can be met with these amounts (used to plan the End phase).</summary>
        private bool CanMeetBinding(PlayerState p, string id, int auth, int gold, int hand, int purged)
        {
            switch (id)
            {
                case "faust": return gold >= 1;
                case "the_midian":
                {
                    var tile = TileOf(p, id);   // Binding: purge 1 Goat on his tile
                    return tile != null && tile.Units.Any(u => u.OwnerPlayerIndex == p.PlayerIndex && u.Definition.Id == "goat");
                }
                case "serpentine_sovereign": return gold >= 1;
                case "lord_of_war": return gold >= 1;
                case "horned_beast": return gold >= 2;
            }
            return true;
        }

        private void PayBinding(PlayerState p, string id)
        {
            switch (id)
            {
                case "faust":
                    RemoveResources(p, ResourceType.Gold, 1);
                    Log($"Binding Faust: {p.DisplayName} lost 1 Gold.");
                    break;
                case "the_midian":
                {
                    var tile = TileOf(p, id);
                    PurgeGoatFrom(tile, p);
                    Log($"Binding Midian: {p.DisplayName} purged a Goat on his tile.");
                    break;
                }
                case "serpentine_sovereign":
                case "lord_of_war":
                    RemoveResources(p, ResourceType.Gold, 1);
                    Log($"Binding {DemonName(p, id)}: {p.DisplayName} lost 1 Gold.");
                    break;
                case "horned_beast":
                    RemoveResources(p, ResourceType.Gold, 2);
                    Log($"Binding {DemonName(p, id)}: {p.DisplayName} lost 2 Gold.");
                    break;
            }
            _bindingsHandled.Add(id);
            Log($"{DemonName(p, id)} stays bound.");
        }

        /// <summary>
        /// Goat Cabal End phase: each bound demon's binding must be met, or it becomes unbound. Bindings are paid one
        /// at a time; when you can't pay them all, you choose which to pay and the rest become unbound.
        /// Returns true when it paused for that choice (the End phase resumes after it).
        /// </summary>
        private bool ResolveDemonBindings(PlayerState p)
        {
            var left = DemonIds.Where(id => DemonState(p, id) == DemonBound && TileOf(p, id) != null && !_bindingsHandled.Contains(id)).ToList();
            if (left.Count == 0) return false;

            // Can every remaining binding be met, paid in order?
            int auth = p.Authority, gold = Count(p, ResourceType.Gold), hand = p.RelicHand.Count, purged = p.GoatPurged;
            bool all = true;
            foreach (var id in left.OrderBy(id => id == "horned_beast" ? 1 : 0))
            {
                if (!CanMeetBinding(p, id, auth, gold, hand, purged)) { all = false; break; }
                if (id == "faust" || id == "serpentine_sovereign" || id == "lord_of_war") gold -= 1;
                if (id == "horned_beast") gold -= 2;
            }
            if (all)
            {
                foreach (var id in left.OrderBy(id => id == "horned_beast" ? 1 : 0)) PayBinding(p, id);
                return false;
            }

            var payable = left.Where(id => CanMeetBinding(p, id, p.Authority, Count(p, ResourceType.Gold), p.RelicHand.Count, p.GoatPurged)).ToList();
            if (payable.Count == 0 || _bindingsGiveUp)
            {
                foreach (var id in left)
                {
                    if (AskAppeasement(p, id)) return true;   // waiting: pay 2 purged Goats to keep it bound?
                    _bindingsHandled.Add(id); UnbindDemon(p, id, TileOf(p, id));
                }
                return false;
            }
            if (payable.Count == 1 && left.Count == 1)
            {
                PayBinding(p, payable[0]);
                return false;
            }
            var c = NewChoice("binding_pick", p.PlayerIndex, "Bindings",
                "You can't meet every demon's binding. Choose a binding to pay; demons whose bindings go unpaid become unbound.");
            foreach (var id in payable) { c.UnitIds.Add(id); AddOption(c, $"Keep {DemonName(p, id)} bound"); }
            c.UnitIds.Add(""); AddOption(c, "Pay no more bindings");
            return true;
        }

        bool _bindingsGiveUp;
        readonly HashSet<string> _appeaseAsked = new HashSet<string>();

        /// <summary>Appeasement: a demon about to become unbound can stay bound if 2 Goats leave Purgatory.</summary>
        bool AskAppeasement(PlayerState p, string id)
        {
            if (p.GoatPurged < 2 || _appeaseAsked.Contains(id)) return false;
            _appeaseAsked.Add(id);
            var c = NewChoice("appeasement", p.PlayerIndex, "Appeasement",
                $"{DemonName(p, id)} is about to become unbound. Remove 2 Goats from Purgatory to keep it bound? (you have {p.GoatPurged} there)");
            AddOption(c, $"Remove 2 Goats from Purgatory: {DemonName(p, id)} stays bound");
            AddOption(c, $"Let {DemonName(p, id)} go");
            c.UnitIds.Add(id); c.CanSkip = false;
            return true;
        }

        /// <summary>The demon slips its binding: its penalty resolves, then it leaves the board and it goes back to unsummoned.</summary>
        private void UnbindDemon(PlayerState p, string id, HexTileState tile)
        {
            var demon = tile.Units.First(u => u.OwnerPlayerIndex == p.PlayerIndex && u.Definition.Id == id);
            tile.Units.Remove(demon);
            p.DemonStates[id] = DemonUnbound;
            Log($"{DemonName(p, id)} became UNBOUND and left the board.");
            switch (id)
            {
                case "faust":
                case "serpentine_sovereign":
                case "lord_of_war":
                case "horned_beast":
                    if (id == "serpentine_sovereign") p.RoyalDecreeArmed = false;
                    LoseAuthority(p, 1, $"Unbound {DemonName(p, id)}");
                    break;
                case "the_midian":
                {
                    int roll = EffectRoll(p.PlayerIndex, "Unbound Midian: 1-3 = lose 1 Gold, 4-6 = lose 1 Authority");
                    if (roll <= 3)
                    {
                        int g = Mathf.Min(1, Count(p, ResourceType.Gold));
                        RemoveResources(p, ResourceType.Gold, g);
                        Log($"Unbound Midian rolled {roll}: {p.DisplayName} lost {g} Gold.");
                    }
                    else { Log($"Unbound Midian rolled {roll}."); LoseAuthority(p, 1, "Unbound Midian"); }
                    break;
                }
            }
        }

        /// <summary>"When summoned" effects (they trigger on every summon, rebinding included).</summary>
        private void OnDemonSummoned(PlayerState p, string id, HexTileState t)
        {
            switch (id)
            {
                case "faust":
                    Log("In the Pursuit of Knowledge: Faust reads 2 Grimoire cards.");
                    MillGrimoire(p, 2);
                    break;
                case "the_midian":
                {
                    int circles = Board.Values.Count(x => x.Building != null && x.Building.Type == BuildingType.SummoningCircle);
                    if (circles > 0) AwardAuthority(p.PlayerIndex, circles, "A Gift (Midian)");
                    break;
                }
                case "horned_beast":
                {
                    var c = NewChoice("subservience", p.PlayerIndex, "Subservience", "Choose a restriction for every other player during their next two turns.");
                    // (the movement restriction was removed in 0.8.16)
                    AddOption(c, "No unearthing, assembling or disassembling relic cards");
                    AddOption(c, "In their Draw phase they give you 1 random resource (if they can't, you gain 1 Authority)");
                    break;
                }
            }
        }

        /// <summary>Choices opened by the Goat Cabal. Returns true when it handled the kind.</summary>
        private bool ResolveGoatChoice(PendingChoiceState c, PlayerState p, int option, HexCoord tile, bool skip)
        {
            switch (c.Kind)
            {
                case "grimoire_discard":
                {
                    var card = c.Cards[Mathf.Clamp(option, 0, c.Cards.Count - 1)];
                    if (p.RelicHand.Remove(card)) RelicDiscardPile.Add(card);
                    Log($"{p.DisplayName} discarded {card.Name} (Grimoire).");
                    if (c.Number > 0) AwardAuthority(p.PlayerIndex, c.Number, "Grimoire");
                    if (CurrentPhase == TurnPhase.DrawPhase && p.PlayerIndex == CurrentTurnPlayerIndex && QueuedChoices.Count == 0 && !HasDrawPhaseOptions(p))
                        EnterExcavationPhase(p);
                    return true;
                }
                case "binding_pick":
                {
                    string id = c.UnitIds[Mathf.Clamp(option, 0, c.UnitIds.Count - 1)];
                    if (id == "") _bindingsGiveUp = true;   // the rest go unpaid (Appeasement can still keep each one)
                    else PayBinding(p, id);
                    ContinueEndPhase();
                    return true;
                }
                case "appeasement":
                {
                    string id = c.UnitIds[0];
                    _bindingsHandled.Add(id);
                    if (option == 0 && p.GoatPurged >= 2)
                    {
                        ReturnPurged(p, 2);
                        Log($"Appeasement: 2 Goats left Purgatory and {DemonName(p, id)} stays bound.");
                    }
                    else if (TileOf(p, id) != null) UnbindDemon(p, id, TileOf(p, id));
                    ContinueEndPhase();
                    return true;
                }
                case "royal_decree":
                    p.RoyalDecreeArmed = true;
                    p.RoyalDecreeTile = tile;
                    Log($"Royal Decree: {tile} is marked. Everything still on it at the start of {p.DisplayName}'s next Draw phase will be removed.");
                    return true;
                case "lord_fear":
                {
                    var from = Board[c.Coord];
                    var to = Board[tile];
                    foreach (var grp in from.Units.Where(u => u.OwnerPlayerIndex != p.PlayerIndex && CanBeMovedByEnemyEffect(u)).GroupBy(u => u.OwnerPlayerIndex).ToList())
                    {
                        int room = RoomOnTile(to, grp.Key);
                        var moving = grp.Take(room).ToList();
                        if (moving.Count > 0) RelocateUnits(from, to, moving);
                    }
                    Log($"Fear: the Lord of War drove the other units from {c.Coord} to {tile}.");
                    return true;
                }
                case "subservience":
                {
                    int r = option + 2;   // restriction 2 or 3
                    foreach (var o in Players.Where(o => o.PlayerIndex != p.PlayerIndex))
                    {
                        o.SubservienceRestriction = r;
                        o.SubservienceTurnsLeft = 2;
                    }
                    Log($"Subservience: every other player suffers restriction {r} for their next two turns.");
                    return true;
                }
            }
            return false;
        }

        // ---------------- Subservience restrictions ----------------

        private bool HasRestriction(PlayerState p, int r) => p.SubservienceTurnsLeft > 0 && p.SubservienceRestriction == r;

        /// <summary>Restriction 2: no unearthing, assembling or disassembling relic cards.</summary>
        public bool RelicActionsBlocked(PlayerState p) => HasRestriction(p, 2);

        /// <summary>Horned Beast's restriction on this player, in words, with the turns it has left (null when none).</summary>
        public static string SubservienceText(PlayerState p)
        {
            if (p == null || p.SubservienceTurnsLeft <= 0) return null;
            string what;
            switch (p.SubservienceRestriction)
            {
                case 1: what = "every Move costs 1 more action"; break;
                case 2: what = "no unearthing, assembling or disassembling"; break;
                case 3: what = "in your Draw phase you give the Goat Cabal 1 random resource (or they gain 1 Authority)"; break;
                default: return null;
            }
            return $"Horned Beast's Subservience: {what} ({p.SubservienceTurnsLeft} turn{(p.SubservienceTurnsLeft == 1 ? "" : "s")} left)";
        }

        // ---------------- Abilities ----------------

        private void AddGoat(List<AbilitySpec> L, PlayerState p, int me)
        {
            Func<HexTileState, bool> ownCircle = t => t.Building != null && t.Building.Type == BuildingType.SummoningCircle && t.Building.OwnerPlayerIndex == me;
            Func<string, bool> bound = id => DemonState(p, id) == DemonBound && OnBoard(p, id);

            L.Add(new AbilitySpec
            {
                Id = "sparagmos", Name = "Sparagmos", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Once per Main phase: Purge 1 Goat from a tile with a Summoning Circle.",
                Prompt1 = "Click a Summoning Circle with a Goat.",
                Check = pl => Uses("sparagmos") > 0 ? "Already used this Main phase." : null,
                Legal1 = (pl, t) => ownCircle(t) && Has(t, pl, "goat"),
                Run = (pl, a, b, o) =>
                {
                    PurgeGoatFrom(Board[a], pl);
                    MarkUsed("sparagmos");
                    Log($"Sparagmos: {pl.DisplayName} purged a Goat at {a} ({pl.GoatPurged} Purged).");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "invocation", Name = "Invocation", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Purge 1 Goat on a Summoning Circle and discard 1 Wood and 1 Stone to place an Invocation Token on that Summoning Circle.",
                Prompt1 = "Click a Summoning Circle with a Goat on it.",
                Check = pl => TokenSupplyLeft(pl, TokenType.InitiationRite) <= 0 ? "Both Invocation Tokens are on the board." :
                              !CanAfford(pl, new ResourceCost(wood: 1, stone: 1)) ? "Needs 1 Wood and 1 Stone." : null,
                Legal1 = (pl, t) => ownCircle(t) && Has(t, pl, "goat") && CanPlaceTokenOn(t, TokenType.InitiationRite),
                Run = (pl, a, b, o) =>
                {
                    PurgeGoatFrom(Board[a], pl);
                    SpendResources(pl, new ResourceCost(wood: 1, stone: 1));
                    PlaceToken(a, TokenType.InitiationRite, pl);
                    Log($"Invocation: {pl.DisplayName} purged a Goat and placed an Invocation Token at {a}.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "canto_inferno", Name = "Canto Inferno", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                Summary = "Once per Main phase: remove an Invocation Token and pay a demon's summoning cost to summon it there (rebinding costs only the Purged). The first time you summon each demon, gain 2 Authority.",
                Prompt1 = "Click your Invocation Token.",
                Check = pl => Uses("canto_inferno") > 0 ? "Already used this Main phase." :
                              !DemonIds.Any(id => CanAffordDemon(pl, id)) ? "You can't pay any demon's summoning cost." : null,
                Legal1 = (pl, t) => t.Tokens.Any(k => k.Type == TokenType.InitiationRite && k.OwnerPlayerIndex == me) && CanAddUnitToTile(t, me),
                Choices = (pl, a, b) => DemonIds.Where(id => CanAffordDemon(pl, id)).Select(id => $"{DemonName(pl, id)} ({DemonCostLabel(pl, id)})" + (pl.DemonsEverSummoned.Contains(id) ? "" : " +2 Authority")).ToList(),
                Run = (pl, a, b, o) =>
                {
                    var ids = DemonIds.Where(d => CanAffordDemon(pl, d)).ToList();
                    if (ids.Count == 0) return false;
                    var demonId = ids[Mathf.Clamp(o, 0, ids.Count - 1)];
                    var t = Board[a];
                    t.Tokens.Remove(t.Tokens.First(k => k.Type == TokenType.InitiationRite && k.OwnerPlayerIndex == me));
                    bool rebind = DemonState(pl, demonId) == DemonUnbound;
                    ReturnPurged(pl, DemonPurgedCost(demonId));
                    if (!rebind) SpendResources(pl, DemonResourceCost(demonId));
                    if (!rebind && DemonRelicCost(demonId) > 0 && pl.RelicHand.Count > 0)
                    {
                        if (pl.RelicHand.Count == 1)
                        {
                            var only = pl.RelicHand[0]; pl.RelicHand.RemoveAt(0); RelicDiscardPile.Add(only);
                            Log($"Canto Inferno: {pl.DisplayName} discarded {only.Name} to summon {DemonName(pl, demonId)}.");
                        }
                        else
                        {
                            var rc = NewChoice("demon_relic", me, DemonName(pl, demonId), $"Discard 1 relic card from your Hand to summon {DemonName(pl, demonId)}.");
                            foreach (var card in pl.RelicHand) { AddOption(rc, card.Name, true); rc.Cards.Add(card); }
                        }
                    }
                    SpawnUnit(a, demonId, pl, 1);
                    pl.DemonStates[demonId] = DemonBound;
                    MarkUsed("canto_inferno");
                    if (!pl.DemonsEverSummoned.Contains(demonId))
                    {
                        pl.DemonsEverSummoned.Add(demonId);
                        AwardAuthority(me, 2, $"First summoning of {DemonName(pl, demonId)}");
                    }
                    Log($"Canto Inferno: {pl.DisplayName} {(rebind ? "rebound" : "summoned")} {DemonName(pl, demonId)} at {a}!");
                    OnDemonSummoned(pl, demonId, t);
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "effigy", Name = "Effigy", Phase = TurnPhase.ExcavationPhase, Target = AbilityTarget.Tile,
                Summary = "Once per Excavation phase: return 1 Purged to your supply to place an Effigy Token on a Summoning Circle (at most 1 Effigy per tile).",
                Prompt1 = "Click a Summoning Circle.",
                Check = pl => Uses("effigy") > 0 ? "Already used this Excavation phase." :
                              pl.GoatPurged < 1 ? "Needs 1 Purged." :
                              TokenSupplyLeft(pl, TokenType.Effigy) <= 0 ? "All 3 Effigy Tokens are on the board." : null,
                Legal1 = (pl, t) => ownCircle(t) && CanPlaceTokenOn(t, TokenType.Effigy) && !t.Tokens.Any(k => k.Type == TokenType.Effigy),
                Run = (pl, a, b, o) =>
                {
                    ReturnPurged(pl, 1);
                    PlaceToken(a, TokenType.Effigy, pl);
                    MarkUsed("effigy");
                    Log($"Effigy: {pl.DisplayName} placed an Effigy Token at {a}.");
                    return true;
                }
            });

            L.Add(new AbilitySpec
            {
                Id = "effigy_offering", Name = "Effigy Offering", Phase = TurnPhase.ExcavationPhase, Target = AbilityTarget.Tile,
                Summary = "Once in your Excavation phase: Purge 1 Goat on a tile with your Effigy Token to gain 1 Gold or 1 Authority.",
                Prompt1 = "Click a tile with your Effigy Token and a Goat.",
                Check = pl => Uses("effigy_offering") > 0 ? "Already used this Excavation phase." :
                              TokensOnBoard(TokenType.Effigy, me) == 0 ? "No Effigy Token on the board." : null,
                Legal1 = (pl, t) => t.Tokens.Any(k => k.Type == TokenType.Effigy && k.OwnerPlayerIndex == me) && Has(t, pl, "goat"),
                Choices = (pl, a, b) => new List<string> { "Gain 1 Gold", "Gain 1 Authority" },
                Run = (pl, a, b, o) =>
                {
                    PurgeGoatFrom(Board[a], pl);
                    if (o == 0) GainSpecificResourceFromDeck(pl, ResourceType.Gold); else AwardAuthority(pl.PlayerIndex, 1, "Effigy");
                    MarkUsed("effigy_offering");
                    Log($"Effigy Offering: {pl.DisplayName} {(o == 0 ? "gained 1 Gold" : "gained 1 Authority")}.");
                    return true;
                }
            });

            if (bound("faust"))
                L.Add(new AbilitySpec
                {
                    Id = "bargain", Name = "Bargain (Faust)", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                    Summary = "Once per turn, in your Main phase: return 1 Purged to your supply to read the top Grimoire card and apply it.",
                    Check = pl => Uses("bargain") > 0 ? "Already used this turn." : pl.GoatPurged < 1 ? "Needs 1 Purged." : null,
                    Run = (pl, a, b, o) =>
                    {
                        ReturnPurged(pl, 1);
                        MarkUsed("bargain");
                        MillGrimoire(pl, 1);
                        return true;
                    }
                });

            if (bound("the_midian"))
                L.Add(new AbilitySpec
                {
                    Id = "all_turns_to_gold", Name = "All Turns to Gold (Midian)", Phase = TurnPhase.MainPhase,
                    Target = AbilityTarget.None,
                    Summary = "Once per Main phase: gain 1 Gold.",
                    Check = pl => Uses("all_turns_to_gold") > 0 ? "Already used this Main phase." : null,
                    Run = (pl, a, b, o) =>
                    {
                        GainSpecificResourceFromDeck(pl, ResourceType.Gold);
                        MarkUsed("all_turns_to_gold");
                        Log($"All Turns to Gold: {pl.DisplayName} gained 1 Gold.");
                        return true;
                    }
                });

            if (bound("serpentine_sovereign"))
                L.Add(new AbilitySpec
                {
                    Id = "royal_decree", Name = "Royal Decree (Serpentine Sovereign)", Phase = TurnPhase.MainPhase, Target = AbilityTarget.Tile,
                    Summary = "Uses 1 Main Phase action: mark a tile up to 4 tiles from the Serpentine Sovereign. At the start of your next Draw phase, everything still on it is removed (+1 Authority if that destroys another faction's unique tile). You can't use it again until that happens.",
                    Prompt1 = "Click a tile up to 4 tiles from the Serpentine Sovereign.",
                    Check = pl => pl.RoyalDecreeArmed ? $"Your Royal Decree on {pl.RoyalDecreeTile} hasn't resolved yet." :
                                  MainPhaseActionsRemaining < 1 ? "No Main Phase actions left." :
                                  TileOf(pl, "serpentine_sovereign") == null ? "The Serpentine Sovereign isn't on the board." : null,
                    Legal1 = (pl, t) => { var st = TileOf(pl, "serpentine_sovereign"); return st != null && HexCoord.Distance(st.Coord, t.Coord) <= 4; },
                    Run = (pl, a, b, o) =>
                    {
                        MainPhaseActionsRemaining--;
                        pl.RoyalDecreeArmed = true;
                        pl.RoyalDecreeTile = a;
                        Log($"Royal Decree: {a} is marked. Everything still on it at the start of {pl.DisplayName}'s next Draw phase will be removed.");
                        return true;
                    }
                });

            if (bound("lord_of_war"))
                L.Add(new AbilitySpec
                {
                    Id = "onslaught", Name = "Onslaught (Lord of War)", Phase = TurnPhase.MainPhase, Target = AbilityTarget.None,
                    Summary = "Up to 3 free battles per Main phase on the Lord of War's tile.",
                    Check = pl =>
                    {
                        if (Uses("onslaught") >= 3) return "All 3 free battles used this Main phase.";
                        var t = TileOf(pl, "lord_of_war");
                        return Players.Any(x => x.PlayerIndex != me && HasDefenderOn(t, x.PlayerIndex)) ? null : "No enemy to battle on its tile.";
                    },
                    Choices = (pl, a, b) =>
                    {
                        var t = TileOf(pl, "lord_of_war");
                        return Players.Where(x => x.PlayerIndex != me && HasDefenderOn(t, x.PlayerIndex)).Select(x => $"Attack {x.DisplayName}").ToList();
                    },
                    Run = (pl, a, b, o) =>
                    {
                        var t = TileOf(pl, "lord_of_war");
                        var foes = Players.Where(x => x.PlayerIndex != me && HasDefenderOn(t, x.PlayerIndex)).ToList();
                        if (foes.Count == 0) return false;
                        MarkUsed("onslaught");
                        TryBattleOnTile(t.Coord, foes[Mathf.Clamp(o, 0, foes.Count - 1)].PlayerIndex, consumesMainPhaseAction: false);
                        return true;
                    }
                });
        }

        private static bool HasDefenderOn(HexTileState t, int seat) =>
            t != null && (t.Units.Any(u => u.OwnerPlayerIndex == seat) || (t.Building != null && t.Building.OwnerPlayerIndex == seat) ||
                          t.Tokens.Any(k => k.OwnerPlayerIndex == seat && k.Type != TokenType.Coin));
    }
}
