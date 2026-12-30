using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Multiplayer;
using CrittersOfCalamity.Visuals;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>
    /// Rapidfire (since 0.9.5): two popups of the round.
    ///  - Recruit: each of your buildings with a row of unit choices (or none), at most 3 units in all.
    ///  - The war table: each enemy you share a tile with, shown by its leader, with Truce or Battle for every shared tile.
    /// Only the player whose popup it is sees it (everyone else sees "waiting" in the Turn Guide). Every click is a
    /// command, so the engine keeps the settings and online games stay in step.
    /// </summary>
    internal class RapidfireScreen
    {
        readonly ToolkitUI _ui;
        readonly VisualElement _root;
        string _shownKey;

        public bool IsOpen { get; private set; }

        public RapidfireScreen(ToolkitUI ui, VisualElement container)
        {
            _ui = ui;
            _root = container.Q("rf-panel");
            _root.pickingMode = PickingMode.Position;
        }

        public void Sync()
        {
            var e = _ui.Engine;
            var c = e != null && !_ui.Previewing ? e.PendingChoice : null;
            var s = _ui.Session;
            bool mine = c != null && s != null && (!s.OneSeat || s.MySeat == c.PlayerIndex);
            if (c == null || !mine || (c.Kind != "aao_recruit" && c.Kind != "aao_council")) { if (IsOpen) Close(); return; }
            IsOpen = true;
            Ui.Hide(_root, false);
            string key = c.Kind + "|" + c.GetHashCode() + "|" + c.Number;
            if (key == _shownKey) return;
            _shownKey = key;
            _root.Clear();
            try
            {
                if (c.Kind == "aao_recruit") BuildRecruit(e, c);
                else BuildCouncil(e, c);
            }
            catch (System.Exception ex) { Debug.LogException(ex); }
        }

        void Close()
        {
            IsOpen = false;
            _shownKey = null;
            Ui.Hide(_root, true);
        }

        void Send(int option, HexCoord tile) => _ui.Session.Submit(GameCommand.Choice(option, tile));

        static string Spaced(string s) => Regex.Replace(s ?? "", "(?<=[a-z])(?=[A-Z])", " ");

        static string TileLabel(HexTileState t) =>
            (t.Building != null ? Spaced(t.Building.Type.ToString()) + " on " : "") + Spaced(t.EffectiveTerrain.ToString()).ToLowerInvariant() + $" {t.Coord}";

        static Texture2D LeaderArt(FactionDef f) => f == null ? null : Resources.Load<Texture2D>("UIToolkit/Portraits/" + Ui.FactionSlug(f.Id));

        // ------------------------------------------------------------------ Recruit
        void BuildRecruit(CrittersGameEngine e, PendingChoiceState c)
        {
            var p = e.Players[c.PlayerIndex];
            int picked = e.AaoRecruitPickedUnits(p);
            var panel = Ui.El("rf__panel");
            panel.Add(Ui.Text("Recruit", "rf__title"));
            panel.Add(Ui.Text($"Pick which unit joins each of your buildings, or none. At most {CrittersGameEngine.AaoRecruitCap} units in all: {picked} picked.", "rf__sub"));
            var list = new ScrollView(ScrollViewMode.Vertical);
            list.AddToClassList("rf__list");
            foreach (var at in c.Tiles)
            {
                var tile = e.Board[at];
                var row = Ui.El("rf__row");
                row.Add(Ui.Text(TileLabel(tile), "rf__row-title"));
                var chips = Ui.El("rf__chips");
                string cur = e.AaoRecruitPickAt(at);
                for (int i = 0; i < c.UnitIds.Count; i++)
                {
                    int idx = i;
                    var def = p.Faction.Units.FirstOrDefault(u => u.Id == c.UnitIds[i]);
                    if (def == null) continue;
                    var chip = Ui.Btn("", () => Send(100 + idx, at), "rf__chip");
                    chip.EnableInClassList("is-on", cur == def.Id);
                    var art = UnitPortraits.Ready ? UnitPortraits.Still(def, p.Faction, 120, 100) : null;
                    if (art != null) chip.Add(new Image { image = art, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore });
                    chip.Add(Ui.Text(def.Name, "rf__chip-name"));
                    chip.Add(Ui.Text($"{def.BaseAttack}/{def.BaseDefense}/{def.BaseMaxHP} · energy {CrittersGameEngine.EnergyOf(def)} · {e.UnitSupplyLeft(p, def.Id)} left", "rf__chip-sub"));
                    chips.Add(chip);
                }
                var none = Ui.Btn("None", () => Send(99, at), "rf__chip", "rf__chip--none");
                none.EnableInClassList("is-on", cur == null);
                chips.Add(none);
                row.Add(chips);
                list.Add(row);
            }
            panel.Add(list);
            var foot = Ui.El("rf__foot");
            var go = Ui.Btn(picked == 0 ? "Recruit" : $"Recruit {picked} unit{(picked == 1 ? "" : "s")}", () => Send(0, default(HexCoord)), "btn--gold", "rf__go");
            go.SetEnabled(picked > 0);
            foot.Add(go);
            foot.Add(Ui.Btn("Cancel", () => Send(CrittersGameEngine.ChooseSkip, default(HexCoord)), "rf__cancel"));
            panel.Add(foot);
            _root.Add(panel);
        }

        // ------------------------------------------------------------------ the war table
        void BuildCouncil(CrittersGameEngine e, PendingChoiceState c)
        {
            int me = c.PlayerIndex;
            var panel = Ui.El("rf__panel", "rf__panel--wide");
            panel.Add(Ui.Text("War table", "rf__title"));
            string tide = e.AaoTideSeat >= 0 ? e.Players[e.AaoTideSeat].DisplayName : "the Tide marker's holder";
            panel.Add(Ui.Text("For each enemy you share a tile with, choose Truce or Battle there. Where nobody chooses Battle, nobody fights. " +
                              $"If either side chooses Battle, the side that arrived last among them attacks. Then {tide} (Tide marker) picks the order the battles are fought in.", "rf__sub"));

            // the pairs, grouped by enemy
            var pairs = new List<(int i, HexCoord at, int foe)>();
            for (int i = 0; i < c.UnitIds.Count; i++)
            {
                var q = c.UnitIds[i].Split(',');
                pairs.Add((i, new HexCoord(int.Parse(q[0]), int.Parse(q[1])), int.Parse(q[2])));
            }
            var list = new ScrollView(ScrollViewMode.Vertical);
            list.AddToClassList("rf__list");
            foreach (var g in pairs.GroupBy(x => x.foe))
            {
                var foe = e.Players[g.Key];
                var card = Ui.El("rf__foe");
                if (foe.Faction != null) card.style.borderLeftColor = foe.Faction.AccentColor;
                var head = Ui.El("rf__foe-head");
                var art = LeaderArt(foe.Faction);
                var portrait = Ui.El("rf__portrait");
                if (art != null) portrait.Add(new Image { image = art, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore });
                head.Add(portrait);
                var names = Ui.El("rf__foe-names");
                names.Add(Ui.Text(foe.Faction != null ? foe.Faction.Name : foe.DisplayName, "rf__foe-name"));
                names.Add(Ui.Text($"{foe.DisplayName} · {foe.Authority}/30 Authority", "rf__foe-sub"));
                head.Add(names);
                var all = Ui.El("rf__foe-all");
                var gl = g.ToList();
                all.Add(Ui.Btn("Truce everywhere", () => { foreach (var x in gl) if (e.AaoStanceBattle(me, x.at, x.foe)) Send(100 + x.i, default(HexCoord)); }, "btn--small"));
                all.Add(Ui.Btn("Battle everywhere", () => { foreach (var x in gl) if (!e.AaoStanceBattle(me, x.at, x.foe)) Send(100 + x.i, default(HexCoord)); }, "btn--small", "rf__battle"));
                head.Add(all);
                card.Add(head);
                foreach (var x in gl)
                {
                    var tile = e.Board[x.at];
                    bool battle = e.AaoStanceBattle(me, x.at, x.foe);
                    var row = Ui.El("rf__stance-row");
                    var col = Ui.El("rf__stance-col");
                    col.Add(Ui.Text(TileLabel(tile), "rf__row-title"));
                    col.Add(Ui.Text($"You: {e.AaoSideSummary(tile, me)}   ·   {foe.DisplayName}: {e.AaoSideSummary(tile, x.foe)}", "rf__row-sub"));
                    row.Add(col);
                    int idx = x.i;
                    var truceBtn = Ui.Btn("Truce", () => { if (e.AaoStanceBattle(me, x.at, x.foe)) Send(100 + idx, default(HexCoord)); }, "rf__stance", "rf__truce");
                    var battleBtn = Ui.Btn("Battle", () => { if (!e.AaoStanceBattle(me, x.at, x.foe)) Send(100 + idx, default(HexCoord)); }, "rf__stance", "rf__battle");
                    truceBtn.EnableInClassList("is-on", !battle);
                    battleBtn.EnableInClassList("is-on", battle);
                    row.Add(truceBtn);
                    row.Add(battleBtn);
                    card.Add(row);
                }
                list.Add(card);
            }
            panel.Add(list);
            var foot = Ui.El("rf__foot");
            int battles = pairs.Count(x => e.AaoStanceBattle(me, x.at, x.foe));
            foot.Add(Ui.Btn(battles == 0 ? "Done: keep the peace" : $"Done: {battles} battle{(battles == 1 ? "" : "s")} chosen", () => Send(0, default(HexCoord)), "btn--gold", "rf__go"));
            panel.Add(foot);
            _root.Add(panel);
        }
    }
}
