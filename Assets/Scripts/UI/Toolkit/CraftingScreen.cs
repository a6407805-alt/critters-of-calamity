using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Multiplayer;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>
    /// Relic crafting: Unearth from the Excavation Area, Assemble from the hand, Disassemble from the hand or the
    /// table. Buttons send GameCommands; whether an action is possible comes from the engine (costs, once-per-phase
    /// flags, Subservience, the Queen's Lack of Humanity, Marble Aqueduct's discard check).
    /// </summary>
    internal class CraftingScreen
    {
        readonly ToolkitUI _ui;
        readonly VisualElement _root;
        readonly VisualElement _excavation, _hand, _disassemble;
        readonly Label _status;
        readonly VisualElement _preview, _previewArt, _window;
        readonly Label _previewName, _previewMeta, _previewText, _previewHint;

        public bool IsOpen { get; private set; }

        public CraftingScreen(ToolkitUI ui, VisualElement root)
        {
            _ui = ui;
            _root = root.Q("crafting-screen");
            _excavation = root.Q("craft-excavation");
            _hand = root.Q("craft-hand");
            _disassemble = root.Q("craft-disassemble");
            _status = root.Q<Label>("craft-status");
            _preview = root.Q("card-preview");
            _previewArt = root.Q("card-preview-art");
            _previewName = root.Q<Label>("card-preview-name");
            _previewMeta = root.Q<Label>("card-preview-meta");
            _previewText = root.Q<Label>("card-preview-text");
            _previewHint = root.Q<Label>("card-preview-hint");
            _window = root.Q(className: "window");
            root.Q<Button>("craft-close").clicked += Close;
            _root.RegisterCallback<PointerDownEvent>(ev => { if (ev.target == _root) Close(); });   // click outside the window
            Ui.Hide(_root, true);
        }

        public void Open()
        {
            var e = _ui.Engine;
            if (e == null || e.Players.Count == 0) return;
            var p = e.Players[Mathf.Clamp(_ui.Viewer, 0, e.Players.Count - 1)];
            if (p.Faction == null) return;
            IsOpen = true;
            Ui.Hide(_root, false);
            _root.AddToClassList("is-prep");
            _root.schedule.Execute(() => _root.RemoveFromClassList("is-prep")).StartingIn(20);
            Refresh(e, p);
        }

        public void Close()
        {
            IsOpen = false;
            HidePreview();
            Ui.Hide(_root, true);
        }

        public void Refresh(CrittersGameEngine e, PlayerState p)
        {
            bool myTurn = _ui.CanAct;
            bool excavation = e.CurrentPhase == TurnPhase.ExcavationPhase;
            bool blocked = e.RelicActionsBlocked(p);
            bool extra = e.HarborExtraFree(p);
            bool queen = p.Faction.Id == FactionId.CarnivorousQueen;
            bool can = myTurn && excavation && !blocked;

            if (_ui.Previewing) _status.text = "Preview: placeholder cards. Actions are off.";
            else if (!myTurn) _status.text = $"It's {e.Players[e.CurrentTurnPlayerIndex].DisplayName}'s turn. You can look, but relic actions wait for your Excavation phase.";
            else if (!excavation) _status.text = "Relic actions happen in your Excavation phase.";
            else if (blocked) _status.text = "Subservience: you can't Unearth, Assemble or Disassemble this turn.";
            else _status.text = extra ? "The Frozen Harbor lets you take one of these a second time." : "Each of these can be done once this Excavation phase.";

            HidePreview();   // the cards are rebuilt below, so a hovered card's preview would go stale

            // a used category's title says so and greys out
            void Title(string name, string text, bool used)
            {
                if (!(_window.Q<Label>(name) is Label l)) return;
                l.text = text + (used ? " (used)" : "");
                l.EnableInClassList("is-used", used);
            }
            Title("craft-title-unearth", e.AllAtOnce ? "Excavation Area (not in Rapidfire)" : "Excavation Area · Unearth", e.UsedUnearthThisTurn && !extra && !e.AllAtOnce);
            Title("craft-title-assemble", "Your hand · Assemble", e.UsedAssembleThisTurn && !extra);
            Title("craft-title-dis", "Hand and crafted · Disassemble", e.UsedDisassembleThisTurn && !extra);

            // Unearth
            _excavation.Clear();
            if (e.AllAtOnce) _excavation.Add(Ui.Text("Rapidfire has no Excavation Area: you pick 1 of 3 relic cards in your Excavation phase.", "craft__empty"));
            else if (queen) _excavation.Add(Ui.Text("Lack of Humanity: the Carnivorous Queen can't Unearth relics.", "craft__empty"));
            else if (e.ExcavationArea.Count == 0) _excavation.Add(Ui.Text("The Excavation Area is empty.", "craft__empty"));
            else
                for (int i = 0; i < e.ExcavationArea.Count; i++)
                {
                    int slot = i;
                    var card = e.ExcavationArea[i];
                    var cost = e.RelicCostFor(p, card);
                    string why = !can ? null : (e.UsedUnearthThisTurn && !extra) ? "Already unearthed this turn." :
                                 !e.CanAfford(p, cost) ? "You can't pay this yet." : Cap(e.CraftEffectProblem(p, card, false));
                    _excavation.Add(Item(card, false, Ui.CostText(cost), new[] { new Act("Unearth", () => Confirm($"Unearth {card.Name} for {Ui.CostText(cost)}?", GameCommand.Make(GameCommandType.Unearth, slot))) },
                                         can && why == null, why));
                }

            // Assemble
            _hand.Clear();
            if (queen) _hand.Add(Ui.Text("Lack of Humanity: the Carnivorous Queen can't Assemble relics.", "craft__empty"));
            else if (p.RelicHand.Count == 0) _hand.Add(Ui.Text("No relic cards in your hand.", "craft__empty"));
            else
                for (int i = 0; i < p.RelicHand.Count; i++)
                {
                    int idx = i;
                    var card = p.RelicHand[i];
                    var cost = e.RelicCostFor(p, card);
                    string why = !can ? null : (e.UsedAssembleThisTurn && !extra) ? "Already assembled this turn." :
                                 !e.CanAfford(p, cost) ? "You can't pay this yet." : Cap(e.CraftEffectProblem(p, card, true));
                    _hand.Add(Item(card, false, Ui.CostText(cost), new[] { new Act("Assemble", () => Confirm($"Assemble {card.Name} for {Ui.CostText(cost)}?", GameCommand.Make(GameCommandType.Assemble, idx))) },
                                   can && why == null, why));
                }

            // Disassemble (hand and table)
            _disassemble.Clear();
            bool usedDis = e.UsedDisassembleThisTurn && !extra;
            string disWhy = !can ? null : usedDis ? "Already disassembled this turn." : null;
            if (p.RelicHand.Count == 0 && p.TableRelics.Count == 0)
                _disassemble.Add(Ui.Text("No relic cards in your hand or on your table.", "craft__empty"));
            foreach (bool table in new[] { false, true })
            {
                var pile = table ? p.TableRelics : p.RelicHand;
                for (int i = 0; i < pile.Count; i++)
                {
                    int idx = i;
                    bool fromTable = table;
                    var card = pile[i];
                    var actions = new List<Act>();
                    if (card.DisassembleChoiceWoodOrStone)
                    {
                        actions.Add(new Act("For 1 Wood", () => Confirm($"Disassemble {card.Name} for 1 Wood?", GameCommand.Disassemble(idx, fromTable, 0))));
                        actions.Add(new Act("For 1 Stone", () => Confirm($"Disassemble {card.Name} for 1 Stone?", GameCommand.Disassemble(idx, fromTable, 1))));
                    }
                    else actions.Add(new Act($"For {Ui.CostText(card.DisassembleGain)}", () => Confirm($"Disassemble {card.Name} for {Ui.CostText(card.DisassembleGain)}?", GameCommand.Disassemble(idx, fromTable, 0))));
                    _disassemble.Add(Item(card, table, "", actions.ToArray(), can && disWhy == null, disWhy));
                }
            }
        }

        string _previewArtClass;

        /// <summary>Shows the hovered card large, with its name, cost and full text, in the pane on the right of the window.</summary>
        void ShowPreview(VisualElement over, RelicCardDef card, bool crafted, string cost)
        {
            if (_preview == null || card == null) return;
            if (_previewArtClass != null) _previewArt.RemoveFromClassList(_previewArtClass);
            _previewArtClass = "relic--" + card.Id;
            _previewArt.AddToClassList(_previewArtClass);
            _previewArt.EnableInClassList("is-repaired", crafted);
            _previewName.text = card.Name;
            var meta = new List<string>();
            if (!string.IsNullOrEmpty(cost)) meta.Add("Cost: " + cost);
            if (card.DisassembleChoiceWoodOrStone) meta.Add("Disassemble: 1 Wood or 1 Stone");
            else if (card.DisassembleGain != null) meta.Add("Disassemble: " + Ui.CostText(card.DisassembleGain));
            meta.Add(card.KeepOnTableWhenCrafted ? "Stays on your table when crafted" : "Used up when crafted");
            _previewMeta.text = string.Join("\n", meta);
            _previewText.text = card.EffectText ?? "";
            if (_previewHint != null) Ui.Hide(_previewHint, true);
            Ui.Hide(_preview, false);
        }

        void HidePreview()
        {
            if (_preview != null) Ui.Hide(_preview, true);
            if (_previewHint != null) Ui.Hide(_previewHint, false);
        }

        VisualElement Item(RelicCardDef card, bool crafted, string cost, Act[] actions, bool enabled, string why)
        {
            var box = Ui.El("craft-item");
            var rc = new RelicCard();
            rc.Bind(card, crafted, cost);
            rc.RegisterCallback<PointerEnterEvent>(_ => ShowPreview(rc, card, crafted, cost));
            rc.RegisterCallback<PointerLeaveEvent>(_ => HidePreview());
            box.Add(rc);
            foreach (var a in actions)
            {
                var b = Ui.Btn(a.Label, a.Run, crafted ? "btn--gold" : "btn--moss", "btn--small");
                b.SetEnabled(enabled);
                box.Add(b);
            }
            if (!string.IsNullOrEmpty(why)) box.Add(Ui.Text(why, "craft-item__note"));
            return box;
        }

        void Confirm(string what, GameCommand c)
        {
            if (!_ui.CanAct) return;
            _ui.Hud.ConfirmAction(what, () => Send(c));
        }

        void Send(GameCommand c)
        {
            if (!_ui.CanAct) return;
            _ui.Session.Submit(c);
        }

        /// <summary>A button under a card: its label and what it sends.</summary>
        struct Act
        {
            public readonly string Label;
            public readonly System.Action Run;
            public Act(string label, System.Action run) { Label = label; Run = run; }
        }

        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);
    }
}
