using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Multiplayer;
using CrittersOfCalamity.Visuals;

namespace CrittersOfCalamity.UI
{
    /// <summary>
    /// Learning aids: the turn tracker under the top bar (whose turn, which phase, actions left), the start-of-game
    /// goal popup, relic cards drawn as real cards (hand and crafted row), and the physical Excavation Area,
    /// Relic Deck and Burned Area on the table.
    /// </summary>
    public partial class CrittersTabletopHUD
    {
        // ---------------- TURN TRACKER ----------------
        private GameObject _trackerRoot;
        private Text _trackerHeadline;
        private readonly Image[] _trackerPhaseBoxes = new Image[4];
        private readonly Text[] _trackerPhaseTexts = new Text[4];
        private static readonly TurnPhase[] TrackerPhases = { TurnPhase.DrawPhase, TurnPhase.ExcavationPhase, TurnPhase.MainPhase, TurnPhase.EndPhase };
        private static readonly string[] TrackerPhaseNames = { "1. Draw", "2. Excavation", "3. Main", "4. End" };

        private void BuildTurnTracker(Transform canvasParent)
        {
            var root = CreatePanel(canvasParent, "TurnTracker", new Vector2(0.215f, 1f), new Vector2(0.785f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -78f), new Vector2(0f, 92f), Palette.UIPanelDark);
            RuinTheme.MakeWindow(root, moss: false, draggable: false);
            // sizeDelta.y is the height; anchors stretch horizontally
            root.offsetMin = new Vector2(0f, -170f);
            root.offsetMax = new Vector2(0f, -78f);
            _trackerRoot = root.gameObject;
            _trackerHeadline = CreateText(root, "Headline", "", 21, TextAnchor.MiddleCenter, new Vector2(0.01f, 0.56f), new Vector2(0.99f, 0.98f),
                Vector2.zero, Vector2.zero, Color.white);
            for (int i = 0; i < 4; i++)
            {
                float x0 = 0.01f + i * 0.2475f;
                var box = CreatePanel(root, $"Phase{i}", new Vector2(x0, 0.06f), new Vector2(x0 + 0.24f, 0.54f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, RuinTheme.Stone);
                _trackerPhaseBoxes[i] = box.GetComponent<Image>();
                _trackerPhaseTexts[i] = CreateText(box, "Label", TrackerPhaseNames[i], 17, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one,
                    new Vector2(4f, 2f), new Vector2(-4f, -2f), RuinTheme.Parchment);
            }
            _trackerRoot.SetActive(false);
        }

        private void RefreshTurnTracker()
        {
            if (_trackerRoot == null) return;
            bool show = _engine != null && _engine.Players.Count > 0 && !_engine.IsPreGame && _engine.WinnerPlayerIndex < 0 &&
                        _engine.CurrentTurnPlayerIndex >= 0 && _engine.CurrentTurnPlayerIndex < _engine.Players.Count;
            _trackerRoot.SetActive(show);
            if (!show) return;
            var p = _engine.Players[_engine.CurrentTurnPlayerIndex];
            bool mine = !_mpManager.IsOnline || _mpManager.LocalSeat == _engine.CurrentTurnPlayerIndex;
            var fc = p.Faction.UiColor;
            fc = Color.Lerp(fc, RuinTheme.Parchment, 0.40f);
            string who = _mpManager.IsOnline && mine ? "<color=#9BC46A>Your turn</color>" : $"<b>{p.DisplayName}</b>'s turn";
            _trackerHeadline.text = $"{who}  ·  <color=#{ColorUtility.ToHtmlStringRGB(fc)}>{p.Faction.Name}</color>   <size=16><color=#C8B89A>Round {_engine.RoundNumber}, turn {_engine.TurnNumber}  ·  first to 30 Authority wins</color></size>";

            int current = System.Array.IndexOf(TrackerPhases, _engine.CurrentPhase);
            int excLeft = (_engine.UsedUnearthThisTurn ? 0 : 1) + (_engine.UsedFactionCraftThisTurn ? 0 : 1) +
                          (_engine.UsedAssembleThisTurn ? 0 : 1) + (_engine.UsedDisassembleThisTurn ? 0 : 1);
            for (int i = 0; i < 4; i++)
            {
                bool now = i == current, done = current >= 0 && i < current;
                // now: moss green (you are here); done: dark walnut; still to come: weathered stone
                _trackerPhaseBoxes[i].color = now ? new Color(0.52f, 0.74f, 0.34f, 1f) : done ? new Color(0.30f, 0.22f, 0.14f, 1f) : new Color(0.62f, 0.57f, 0.50f, 1f);
                string label = TrackerPhaseNames[i] + (done ? "  (done)" : "");
                if (now && TrackerPhases[i] == TurnPhase.MainPhase)
                {
                    int left = Mathf.Max(0, _engine.MainPhaseActionsRemaining);
                    label = $"<b>3. Main</b>   <b>{left}</b> of 3 action{(left == 1 ? "" : "s")} left";
                }
                else if (now && TrackerPhases[i] == TurnPhase.ExcavationPhase)
                    label = $"<b>2. Excavation</b>   {excLeft} of 4 left";
                else if (now) label = $"<b>{TrackerPhaseNames[i]}</b>  (now)";
                _trackerPhaseTexts[i].text = label;
                _trackerPhaseTexts[i].color = now ? RuinTheme.Ink : done ? new Color(0.62f, 0.56f, 0.46f) : RuinTheme.Parchment;
            }
        }

        // ---------------- START-OF-GAME GOAL POPUP ----------------
        private bool _goalIntroShown;
        private GameObject _goalIntro;

        private void MaybeShowGoalIntro()
        {
            if (_goalIntroShown || _engine == null || _engine.Players.Count == 0) return;
            if (_engine.CurrentPhase != TurnPhase.PreGame_ReverseFactionSetup && _engine.IsPreGame) return;
            if (_engine.Players.Any(pl => pl.Faction == null)) return;
            _goalIntroShown = true;
            if (_goalIntro != null) Destroy(_goalIntro);
            var shade = CreatePanel(_canvas.transform, "GoalIntro", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.7f));
            _goalIntro = shade.gameObject;
            // Own sorting layer so setup hints and other panels never draw on top of it
            var ownCanvas = _goalIntro.AddComponent<Canvas>();
            ownCanvas.overrideSorting = true; ownCanvas.sortingOrder = 500;
            _goalIntro.AddComponent<GraphicRaycaster>();
            var win = CreatePanel(shade, "Window", new Vector2(0.22f, 0.1f), new Vector2(0.78f, 0.9f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.09f, 0.11f, 0.15f, 1f));
            var outline = win.gameObject.AddComponent<Outline>();
            outline.effectColor = Palette.AuthorityGold; outline.effectDistance = new Vector2(3f, -3f);
            var title = CreateText(win, "Title", "THE GOAL: FIRST TO 30 AUTHORITY", 30, TextAnchor.MiddleCenter, new Vector2(0.04f, 0.89f), new Vector2(0.96f, 0.98f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            title.fontStyle = FontStyle.Bold;
            var sb = new StringBuilder();
            sb.AppendLine("Authority is the score. Every faction earns it in a different way (battles, buildings, cards, special abilities). The game ends the moment any player reaches <b>30 Authority</b>, and that player wins.");
            sb.AppendLine();
            sb.AppendLine("<b>Turn order</b> (setup runs in reverse, so the last player places pieces first):");
            for (int i = 0; i < _engine.TurnOrder.Count; i++)
            {
                var pl = _engine.Players[_engine.TurnOrder[i]];
                sb.AppendLine($"   {CrittersGameEngine.Ordinal(i + 1)}:  <b>{pl.DisplayName}</b>  playing  {pl.Faction.Name}");
            }
            sb.AppendLine();
            if (_mpManager.IsOnline)
            {
                int seat = Mathf.Clamp(_mpManager.ViewingSeat, 0, _engine.Players.Count - 1);
                var me = _engine.Players[seat];
                var guide = FactionGuides.For(me.Faction.Id);
                sb.AppendLine($"<b><color=#9BE07A>YOUR FACTION: {me.Faction.Name.ToUpperInvariant()}</color></b>");
                if (guide != null) sb.AppendLine(guide.Plan);
            }
            else
            {
                // Everyone shares this screen, so give each player the headline of their plan
                sb.AppendLine("<b><color=#9BE07A>HOW EACH FACTION SCORES</color></b>");
                foreach (int idx in _engine.TurnOrder)
                {
                    var pl = _engine.Players[idx];
                    var guide = FactionGuides.For(pl.Faction.Id);
                    string plan = guide != null ? guide.Plan : "";
                    sb.AppendLine($"<b>{pl.DisplayName} ({pl.Faction.Name}):</b> {plan}");
                }
            }
            sb.AppendLine();
            sb.AppendLine("<b>Each turn has 4 phases</b>, shown in the tracker at the top of the screen: <b>Draw</b> (take a relic card), <b>Excavation</b> (craft and build), <b>Main</b> (3 actions: Move, Battle, Loot, Recruit) and <b>End</b> (scoring and cleanup).");
            sb.AppendLine("The <b>Turn Guide</b> on the left always lists what you can do right now, and green tiles show where an action can go. The <b>Objective</b> box on the right sums up how you win, <b>Factions</b> in the top bar walks through every faction at the table turn by turn, and the red <b>End Turn</b> button finishes your turn.");
            var t = CreateText(win, "Text", sb.ToString(), 19, TextAnchor.UpperLeft, new Vector2(0.05f, 0.13f), new Vector2(0.95f, 0.88f), Vector2.zero, Vector2.zero, Color.white);
            t.resizeTextMinSize = 12;
            CreateButton(win, "BtnGotIt", "Got it, let's play", new Vector2(0.33f, 0.025f), new Vector2(0.67f, 0.105f), Palette.FromHex("#2F7A3E"),
                () => { Destroy(_goalIntro); _goalIntro = null; });
            _goalIntro.transform.SetAsLastSibling();
        }

        // ---------------- HAND AND CRAFTED CARDS ----------------
        private Transform _handCardsRoot;
        private Transform _craftedRowRoot;
        private GameObject _craftedRowLabel;
        private const float HandCardW = 132f, HandCardH = 184f;
        private const float CraftedCardW = 170f, CraftedCardH = 78f;
        private const float CraftedArtW = 109f;   // an illustrated crafted card: the 750x1050 art turned sideways at 78 tall

        private const float CraftedRaise = 16f;   // crafted cards sit a little higher than uncrafted ones

        private void BuildCardRows(Transform canvasParent)
        {
            // The hand: every relic card you hold, uncrafted first, then crafted (raised, bronze-framed, with a moss
            // "Crafted" band). It stands on top of the resource bar, between the two side columns.
            var hand = new GameObject("HandCards", typeof(RectTransform));
            hand.transform.SetParent(canvasParent, false);
            var hrt = hand.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0.215f, 0f); hrt.anchorMax = new Vector2(0.785f, 0f); hrt.pivot = new Vector2(0.5f, 0f);
            hrt.offsetMin = new Vector2(0f, 70f); hrt.offsetMax = new Vector2(0f, 70f + HandCardH + CraftedRaise);
            var hl = hand.AddComponent<HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.LowerCenter; hl.spacing = 8f;
            hl.childControlWidth = false; hl.childControlHeight = false; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            _handCardsRoot = hand.transform;
            _handButtonsRoot = _handCardsRoot;   // older code still clears this root

            // (kept so older code that hides it still works; crafted cards now live in the hand)
            var crafted = new GameObject("CraftedCards", typeof(RectTransform));
            crafted.transform.SetParent(canvasParent, false);
            _craftedRowRoot = crafted.transform;
            crafted.SetActive(false);
        }

        private void RefreshCardRows(PlayerState viewer)
        {
            if (_handCardsRoot == null) return;
            foreach (Transform c in _handCardsRoot) Destroy(c.gameObject);
            HideCardPreview();
            var crafted = viewer.TableRelics.ToList();
            for (int f = 0; f < viewer.SquirrelsCraftedFirestarters; f++) crafted.Add(AcornFirestarterCard);
            // Overlap the cards a little when the hand is big, so they always fit
            var hl = _handCardsRoot.GetComponent<HorizontalLayoutGroup>();
            float width = ((RectTransform)_handCardsRoot).rect.width;
            int n = viewer.RelicHand.Count + crafted.Count;
            hl.spacing = n <= 1 || width <= 0f ? 8f : Mathf.Min(8f, (width - n * HandCardW) / (n - 1));
            foreach (var card in viewer.RelicHand) MakeHandCard(card, false);
            foreach (var card in crafted) MakeHandCard(card, true);
        }

        /// <summary>A RawImage showing a card's illustrated art, filling its parent (null when the card has no art).</summary>
        private RawImage AddCardArt(Transform parent, RelicCardDef card, string name = "Art")
        {
            var tex = RelicArt.Get(card.Id);
            if (tex == null) return null;
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<RawImage>();
            img.texture = tex; img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// One card in the hand. Uncrafted: the card art standing at the bottom. Crafted: the same art raised a little, in a
        /// thick bronze frame with a moss "Crafted" band across the bottom, so the two can't be mixed up at a glance.
        /// </summary>
        private void MakeHandCard(RelicCardDef card, bool crafted)
        {
            var slot = new GameObject($"Slot_{card.Id}", typeof(RectTransform));
            slot.transform.SetParent(_handCardsRoot, false);
            ((RectTransform)slot.transform).sizeDelta = new Vector2(HandCardW, HandCardH + CraftedRaise);

            bool hasArt = RelicArt.Get(card.Id) != null;
            var go = CreatePanel(slot.transform, $"Hand_{card.Id}", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, crafted ? CraftedRaise : 0f), new Vector2(0f, HandCardH),
                hasArt ? new Color(0.16f, 0.10f, 0.05f, 1f) : new Color(0.92f, 0.85f, 0.68f, 1f));
            go.offsetMin = new Vector2(0f, crafted ? CraftedRaise : 0f);
            go.offsetMax = new Vector2(0f, (crafted ? CraftedRaise : 0f) + HandCardH);
            var ol = go.gameObject.AddComponent<Outline>();
            ol.effectColor = crafted ? RuinTheme.Bronze : new Color(0f, 0f, 0f, 0.6f);
            ol.effectDistance = crafted ? new Vector2(4f, -4f) : new Vector2(2f, -2f);
            if (crafted)
            {
                var ol2 = go.gameObject.AddComponent<Outline>();
                ol2.effectColor = RuinTheme.Bronze; ol2.effectDistance = new Vector2(-4f, 4f);
            }

            if (hasArt) AddCardArt(go, card);
            else
            {
                var head = CreatePanel(go, "Header", new Vector2(0f, 0.74f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, RuinTheme.Walnut);
                head.GetComponent<Image>().raycastTarget = false;
                var name = CreateText(head, "Name", $"<b>{card.Name}</b>", 14, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(4f, 2f), new Vector2(-4f, -2f), RuinTheme.Parchment);
                name.raycastTarget = false;
                var cost = CreateText(go, "Cost", $"<b>Cost: {card.Cost}</b>", 12, TextAnchor.MiddleCenter, new Vector2(0f, 0.62f), new Vector2(1f, 0.74f), new Vector2(4f, 0f), new Vector2(-4f, 0f), new Color(0.48f, 0.23f, 0.07f));
                cost.raycastTarget = false;
                var eff = CreateText(go, "Effect", card.EffectText, 10, TextAnchor.UpperLeft, new Vector2(0f, 0.14f), new Vector2(1f, 0.62f), new Vector2(7f, 0f), new Vector2(-7f, -2f), RuinTheme.Ink);
                eff.resizeTextMinSize = 8; eff.verticalOverflow = VerticalWrapMode.Truncate; eff.raycastTarget = false;
            }

            if (crafted)
            {
                var band = CreatePanel(go, "CraftedBand", new Vector2(0f, 0f), new Vector2(1f, 0.15f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, RuinTheme.DeepForest);
                band.GetComponent<Image>().raycastTarget = false;
                var bt = CreateText(band, "T", "Crafted", 12, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, RuinTheme.Parchment);
                bt.font = RuinTheme.Heading; bt.raycastTarget = false;
            }
            else if (!hasArt)
            {
                var foot = CreateText(go, "Foot", "In hand, not crafted", 9, TextAnchor.MiddleCenter, new Vector2(0f, 0.01f), new Vector2(1f, 0.13f), Vector2.zero, Vector2.zero, new Color(0.40f, 0.30f, 0.20f));
                foot.raycastTarget = false;
            }
            AddCardHoverLift(go.gameObject, card, crafted, lift: crafted ? 18f : 26f);
        }

        /// <summary>Hovering a card lifts it and shows the full card text.</summary>
        private void AddCardHoverLift(GameObject go, RelicCardDef card, bool crafted, float lift)
        {
            var rt = go.GetComponent<RectTransform>();
            var trig = go.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ =>
            {
                rt.localScale = Vector3.one * (1f + lift / 250f);   // grows up from its bottom edge
                ShowCardPreview(card, rt, crafted);
            });
            trig.triggers.Add(enter);
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ =>
            {
                rt.localScale = Vector3.one;
                HideCardPreview();
            });
            trig.triggers.Add(exit);
        }

        // ---------------- TABLE: EXCAVATION AREA, RELIC DECK, BURNED AREA ----------------
        private GameObject _cardModal;

        private void HandleTableObjectClicked(TableObjectRef obj)
        {
            if (obj == null || _engine == null || _engine.Players.Count == 0 || _engine.IsPreGame) return;
            switch (obj.Kind)
            {
                case TableZoneKind.ExcavationCard:
                    if (obj.Index >= 0 && obj.Index < _engine.ExcavationArea.Count) ShowExcavationCardModal(obj.Index);
                    break;
                case TableZoneKind.RelicDeck:
                    ShowInfoCard("RELIC DECK", $"<b>{_engine.RelicDeck.Count}</b> relic cards are left in the deck, and <b>{_engine.RelicDiscardPile.Count}</b> are in the discard pile.\n\n" +
                        "Every player draws 1 relic card in their Draw phase. When the deck runs out, the discard pile is shuffled into a new deck.\n\n" +
                        "The 5 cards faceup next to the deck are the <b>Excavation Area</b>. In your Excavation phase you can <b>Unearth</b> one of them: pay its cost and it is crafted right away. The empty slot refills at the end of the turn.");
                    break;
                case TableZoneKind.BurnedArea:
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("Cards burned by the Firestarting Squirrels leave the game for good.\n");
                    sb.AppendLine($"<b>Burned resource cards ({_engine.BurnedResources.Count})</b>");
                    foreach (var g in _engine.BurnedResources.GroupBy(r => r).OrderBy(g => g.Key.ToString()))
                        sb.AppendLine($" • {g.Key}: {g.Count()}");
                    sb.AppendLine();
                    sb.AppendLine($"<b>Burned relic cards ({_engine.BurnedRelics.Count})</b>");
                    foreach (var g in _engine.BurnedRelics.GroupBy(r => r.Name).OrderBy(g => g.Key))
                        sb.AppendLine($" • {g.Key}" + (g.Count() > 1 ? $" x{g.Count()}" : ""));
                    ShowInfoCard("Burned Area", sb.ToString());
                    break;
                }
                case TableZoneKind.DiscardPile:
                    ShowInfoCard("Discarded relics", DiscardPileText());
                    break;
            }
        }

        /// <summary>Every discarded relic card, grouped, with how many copies exist, so players can count cards.</summary>
        private string DiscardPileText()
        {
            var sb = new StringBuilder();
            var pile = _engine.RelicDiscardPile;
            if (pile.Count == 0) return "No relic cards have been discarded yet.\n\nUsed When Crafted cards, used Effect cards and hand-limit discards all land here. When the Relic Deck runs out, this pile is shuffled into a new deck.";
            sb.AppendLine($"<b>{pile.Count}</b> cards are in the discard pile and <b>{_engine.RelicDeck.Count}</b> are still in the deck.\n");
            var copies = RulebookDatabase.GetAllRelicCardDefs().GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First().CopiesInDeck);
            foreach (var g in pile.GroupBy(c => c.Id).OrderByDescending(g => g.Count()).ThenBy(g => g.First().Name))
            {
                int of = copies.TryGetValue(g.Key, out var n) ? n : 0;
                sb.AppendLine($" • <b>{g.First().Name}</b>: {g.Count()}" + (of > 0 ? $" of {of}" : ""));
            }
            sb.AppendLine($"\nLast discarded: <b>{pile[pile.Count - 1].Name}</b>.");
            return sb.ToString();
        }

        private string TableObjectTooltip(TableObjectRef obj)
        {
            switch (obj.Kind)
            {
                case TableZoneKind.ExcavationCard:
                    if (obj.Index < 0 || obj.Index >= _engine.ExcavationArea.Count) return "";
                    var c = _engine.ExcavationArea[obj.Index];
                    return $"<b>{c.Name}</b>  <color=#F2B83B>Unearth cost: {c.Cost}</color>\n{c.EffectText}\n<i>Click to read it in full or Unearth it.</i>";
                case TableZoneKind.RelicDeck:
                    return $"<b>Relic Deck</b>: {_engine.RelicDeck.Count} cards left ({_engine.RelicDiscardPile.Count} in the discard pile). Click for how it works.";
                case TableZoneKind.BurnedArea:
                    return $"<b>Burned Area</b>: {_engine.BurnedResources.Count} resource cards and {_engine.BurnedRelics.Count} relic cards burned by the Squirrels. Burned cards leave the game. Click for the list.";
                case TableZoneKind.DiscardPile:
                    return $"<b>Discarded relics</b>: {_engine.RelicDiscardPile.Count} cards" + (_engine.RelicDiscardPile.Count > 0 ? $", last: {_engine.RelicDiscardPile[_engine.RelicDiscardPile.Count - 1].Name}" : "") + ". Click for the full list.";
            }
            return "";
        }

        private void ShowExcavationCardModal(int index)
        {
            var card = _engine.ExcavationArea[index];
            int seat = _engine.CurrentTurnPlayerIndex;
            bool mine = !_mpManager.IsOnline || _mpManager.LocalSeat == seat;
            var p = _engine.Players[seat];
            var ucost = _engine.RelicCostFor(p, card);
            bool usedUp = _engine.UsedUnearthThisTurn && !_engine.HarborExtraFree(p);
            bool afford = _engine.CanAfford(p, ucost);
            string effectWhy = _engine.CraftEffectProblem(p, card, false);
            bool canTry = mine && _engine.CurrentPhase == TurnPhase.ExcavationPhase && !usedUp && afford && effectWhy == null;
            string why = !mine ? "It isn't your turn." : _engine.CurrentPhase != TurnPhase.ExcavationPhase ? "You can only Unearth in your Excavation phase."
                       : usedUp ? "You already Unearthed a card this turn."
                       : effectWhy != null ? char.ToUpper(effectWhy[0]) + effectWhy.Substring(1)
                       : !afford ? $"You can't afford it yet: it costs {ucost} and you have {p.ResourcePile.Count(r => r == ResourceType.Wood)} Wood, {p.ResourcePile.Count(r => r == ResourceType.Stone)} Stone and {p.ResourcePile.Count(r => r == ResourceType.Gold)} Gold." : null;
            var sb = new StringBuilder();
            sb.AppendLine($"<size=28><b>{card.Name}</b></size>");
            sb.AppendLine($"<color=#F2B83B><b>Unearth cost: {ucost}</b></color>   (pay this to craft it straight from the Excavation Area onto your Table)");
            sb.AppendLine();
            sb.AppendLine(card.EffectText);
            sb.AppendLine();
            sb.AppendLine(card.DisassembleChoiceWoodOrStone ? "<b>Disassemble</b> (if it ends up in a hand): gain 1 Wood or 1 Stone." : $"<b>Disassemble</b> (if it ends up in a hand): gain {card.DisassembleGain}.");
            if (why != null) sb.AppendLine($"\n<color=#E0A060>{why}</color>");
            ShowInfoCard("EXCAVATION AREA", sb.ToString(), canTry ? "Unearth this card" : null, () =>
            {
                _mpManager.Submit(GameCommand.Make(GameCommandType.Unearth, index));
                RefreshHUD();
            }, RelicArt.Get(card.Id));
        }

        /// <summary>A centered card-style window with a title, body text and an optional action button.</summary>
        private void ShowInfoCard(string title, string body, string actionLabel = null, System.Action action = null, Texture2D art = null)
        {
            if (_cardModal != null) Destroy(_cardModal);
            var shade = CreatePanel(_canvas.transform, "CardModal", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.55f));
            _cardModal = shade.gameObject;
            var win = CreatePanel(shade, "Card", new Vector2(art != null ? 0.24f : 0.34f, 0.14f), new Vector2(art != null ? 0.76f : 0.66f, 0.86f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.93f, 0.86f, 0.70f, 1f));
            var ol = win.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(0.35f, 0.2f, 0.08f); ol.effectDistance = new Vector2(4f, -4f);
            var head = CreatePanel(win, "Head", new Vector2(0f, 0.91f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.42f, 0.22f, 0.12f, 1f));
            CreateText(head, "Title", $"<b>{title}</b>", 18, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(1f, 0.93f, 0.78f));
            float textLeft = 0.06f;
            if (art != null)
            {
                // the illustrated card on the left, at its true shape; the explanation sits to its right
                var holder = new GameObject("Art", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
                holder.transform.SetParent(win, false);
                var hrt = holder.GetComponent<RectTransform>();
                hrt.anchorMin = new Vector2(0.03f, 0.03f); hrt.anchorMax = new Vector2(0.03f, 0.89f); hrt.pivot = new Vector2(0f, 0.5f);
                hrt.offsetMin = Vector2.zero; hrt.offsetMax = Vector2.zero;
                var fit = holder.GetComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth; fit.aspectRatio = RelicArt.Aspect;
                var img = holder.GetComponent<RawImage>(); img.texture = art; img.raycastTarget = false;
                textLeft = 0.50f;
            }
            var t = CreateText(win, "Body", body, 18, TextAnchor.UpperLeft, new Vector2(textLeft, 0.16f), new Vector2(0.96f, 0.88f), Vector2.zero, Vector2.zero, new Color(0.15f, 0.10f, 0.06f));
            t.resizeTextMinSize = 12;
            float bl = art != null ? 0.50f : 0.06f, bw = 0.96f - bl;
            if (actionLabel != null)
            {
                CreateButton(win, "BtnAction", actionLabel, new Vector2(bl, 0.03f), new Vector2(bl + bw * 0.56f, 0.12f), Palette.FromHex("#2F7A3E"),
                    () => { Destroy(_cardModal); _cardModal = null; action?.Invoke(); });
                CreateButton(win, "BtnClose", "Close", new Vector2(bl + bw * 0.62f, 0.03f), new Vector2(0.96f, 0.12f), Palette.FromHex("#5A4632"),
                    () => { Destroy(_cardModal); _cardModal = null; });
            }
            else
                CreateButton(win, "BtnClose", "Close", new Vector2(bl + bw * 0.25f, 0.03f), new Vector2(bl + bw * 0.75f, 0.12f), Palette.FromHex("#5A4632"),
                    () => { Destroy(_cardModal); _cardModal = null; });
            _cardModal.transform.SetAsLastSibling();
        }
    }
}
