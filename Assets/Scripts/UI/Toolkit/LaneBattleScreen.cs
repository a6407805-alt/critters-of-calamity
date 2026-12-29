using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Multiplayer;
using CrittersOfCalamity.Visuals;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>
    /// All At Once (since 0.9.2): the three-lane battle. The attacker's fighters face the defender's across the lanes, with
    /// each side's reserve on the outside, this clash's bonuses in the middle of each lane, what struck whom, and the decision
    /// the battle is waiting on at the bottom (place a fighter, spend, stay or retreat). It stays up with the result until closed.
    /// Every answer is a BattleDecision command (option index), so it works the same online, in a local game and in a replay.
    /// </summary>
    internal class LaneBattleScreen
    {
        readonly ToolkitUI _ui;
        readonly VisualElement _root;
        PendingBattleState _pb;
        BattleReport _result;
        string _selected;      // the reserve unit picked for placing
        int _strikeSeen = -1;  // which clash's strikes have been shown
        int _lineSeen;
        static readonly Dictionary<string, Texture2D> _tex = new Dictionary<string, Texture2D>();

        public bool IsOpen { get; private set; }
        /// <summary>The battle is over and its result is still on screen (choices that follow it wait).</summary>
        public bool ShowingResult => IsOpen && _result != null;

        /// <summary>Whether a seat fought in the battle whose result is showing.</summary>
        public bool ResultInvolves(int seat) => _result != null && (_result.AttackerPlayerIndex == seat || _result.DefenderPlayerIndex == seat);

        public LaneBattleScreen(ToolkitUI ui, VisualElement container)
        {
            _ui = ui;
            _root = container.Q("lane-screen");
            _root.pickingMode = PickingMode.Position;
            _root.style.backgroundColor = new Color(0.03f, 0.06f, 0.04f, 1f);   // nothing of the table or the HUD shows through
        }

        /// <summary>Keeps the screen in step with the battle in progress (called on every refresh).</summary>
        public void Sync()
        {
            var e = _ui.Engine;
            var pb = e != null ? e.PendingBattle : null;
            if (pb != null && pb.Lanes != null)
            {
                if (pb != _pb) { _pb = pb; _result = null; _selected = null; _strikeSeen = -1; _lineSeen = 0; }
                IsOpen = true;
                Ui.Hide(_root, false);
                Build();
                return;
            }
            if (IsOpen && _result == null) Close();   // the battle went away without a result (taken back, say)
        }

        /// <summary>A lane battle finished: show its result over the final lanes.</summary>
        public void ShowResult(BattleReport r)
        {
            if (r == null || !r.Lanes) return;
            _result = r;
            IsOpen = true;
            Ui.Hide(_root, false);
            Build();
        }

        public void Close()
        {
            IsOpen = false;
            _result = null;
            _pb = null;
            _selected = null;
            Ui.Hide(_root, true);
            _ui.Hud.RefreshChoicesAfterBattle();
            _ui.MarkDirty();
        }

        bool Controls(int seat)
        {
            var s = _ui.Session;
            return s != null && (!s.OneSeat || s.MySeat == seat);
        }

        static Texture2D Tex(string name)
        {
            if (_tex.TryGetValue(name, out var t) && t != null) return t;
            t = Resources.Load<Texture2D>("UIToolkit/Textures/" + name);
            _tex[name] = t;
            return t;
        }

        static VisualElement Icon(string name, string cls)
        {
            var i = Ui.El(cls);
            var t = Tex(name);
            if (t != null) i.style.backgroundImage = new StyleBackground(t);
            i.pickingMode = PickingMode.Ignore;
            return i;
        }

        void Submit(int option)
        {
            _selected = null;
            _ui.Session.Submit(GameCommand.BattleOption(option));
        }

        // ------------------------------------------------------------------ building
        void Build()
        {
            var e = _ui.Engine;
            var pb = _pb;
            if (e == null || pb == null || pb.Lanes == null) { Close(); return; }
            var L = pb.Lanes;
            var d = _result == null ? pb.CurrentDecision : null;
            _root.Clear();

            // header: what and where, the clash pips, the two sides with the damage they've dealt
            var head = Ui.El("lanes__head");
            var titles = Ui.El("lanes__titles");
            string terrain = pb.Tile.EffectiveTerrain == TileTerrainType.Stream ? "Stream: only 2 lanes"
                           : pb.Tile.EffectiveTerrain == TileTerrainType.Ruin ? "Ruin: the defender has cover (+1 Defense in one lane)"
                           : pb.Tile.EffectiveTerrain.ToString();
            titles.Add(Ui.Text("Battle", "lanes__title"));
            titles.Add(Ui.Text($"Tile {pb.Tile.Coord} · {terrain}", "lanes__sub"));
            head.Add(titles);
            head.Add(SideBadge(pb.Attacker, "Attacker", L.DamageByAtk, false));
            head.Add(Ui.Text("vs", "lanes__vs"));
            head.Add(SideBadge(pb.Defender, "Defender", L.DamageByDef, true));
            var clash = Ui.El("lanes__clash");
            for (int i = 1; i <= L.MaxClashes; i++)
            {
                var pip = Ui.El("lanes__pip");
                pip.EnableInClassList("is-done", i < L.Clash || _result != null);
                pip.EnableInClassList("is-now", i == L.Clash && _result == null);
                clash.Add(pip);
            }
            clash.Add(Ui.Text(_result != null ? "Over" : $"Clash {L.Clash} of {L.MaxClashes}", "lanes__clash-label"));
            head.Add(clash);
            _root.Add(head);

            // placing: which of this player's cards can be clicked
            bool placing = d != null && d.Kind == BattleDecisionKind.LanePlace && Controls(d.PlayerIndex);
            bool placingAtk = placing && d.PlayerIndex == pb.Attacker.PlayerIndex;

            var field = Ui.El("lanes__field");
            field.Add(Reserve(pb, true, placing && placingAtk ? d : null));
            var rows = Ui.El("lanes__rows");
            for (int i = 0; i < L.LaneCount; i++) rows.Add(LaneRow(pb, i, placing ? d : null, placingAtk));
            field.Add(rows);
            field.Add(Reserve(pb, false, placing && !placingAtk ? d : null));
            _root.Add(field);

            var bottom = Ui.El("lanes__bottom");
            bottom.Add(_result != null ? ResultPrompt() : Prompt(pb, d));
            bottom.Add(Log(L));
            _root.Add(bottom);

            if (_result != null) _root.Add(ResultCard(pb));
            _strikeSeen = L.StrikeSerial;
        }

        VisualElement SideBadge(PlayerState p, string role, int dmg, bool def)
        {
            var b = Ui.El("lane-side", def ? "lane-side--def" : null);
            b.style.borderLeftColor = b.style.borderRightColor = b.style.borderTopColor = b.style.borderBottomColor = p.Faction.AccentColor;
            var crest = new FactionCrest(); crest.SetSize("md"); crest.SetFaction(p.Faction);
            b.Add(crest);
            var names = Ui.El("lane-side__names");
            names.Add(Ui.Text(p.DisplayName, "lane-side__name"));
            names.Add(Ui.Text($"{role} · {p.Faction.Name}", "lane-side__role"));
            b.Add(names);
            var dm = Ui.El();
            dm.Add(Ui.Text(dmg.ToString(), "lane-side__dmg"));
            dm.Add(Ui.Text("damage dealt", "lane-side__dmg-label"));
            b.Add(dm);
            return b;
        }

        VisualElement Reserve(PendingBattleState pb, bool atk, BattleDecision placeDecision)
        {
            var e = _ui.Engine;
            var box = Ui.El("lane-reserve");
            var units = e.LaneReserve(pb, atk);
            box.Add(Ui.Text($"{(atk ? "Attacker" : "Defender")}'s reserve ({units.Count})", "lane-reserve__title"));
            var list = Ui.El("lane-reserve__list");
            var owner = atk ? pb.Attacker : pb.Defender;
            foreach (var u in units)
            {
                var c = Ui.El("lane-mini");
                c.style.borderLeftColor = c.style.borderRightColor = c.style.borderTopColor = c.style.borderBottomColor = owner.Faction.AccentColor;
                var art = Ui.El("lane-mini__art");
                var still = UnitPortraits.Still(u.Definition, owner.Faction, 148, 128);
                if (still != null) art.style.backgroundImage = new StyleBackground(still);
                art.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
                c.Add(art);
                var info = Ui.El("lane-mini__info");
                info.Add(Ui.Text(u.Definition.Name, "lane-mini__name"));
                var role = CrittersGameEngine.RoleOf(u);
                info.Add(Ui.Text($"{e.LaneAttack(pb, u, atk, -1)} Atk  {e.LaneDefense(pb, u, atk, -1)} Def  {u.CurrentHP} HP", "lane-mini__stats"));
                info.Add(Ui.Text($"{role} · speed {CrittersGameEngine.SpeedOf(u)}", "lane-mini__stats"));
                c.Add(info);
                c.tooltip = $"{u.Definition.Name}: {role}. {CrittersGameEngine.RoleBlurb(role)}";
                if (placeDecision != null)
                {
                    bool can = placeDecision.UnitIds.Contains(u.InstanceId);
                    c.EnableInClassList("is-pickable", can);
                    c.EnableInClassList("is-selected", _selected == u.InstanceId);
                    if (can)
                    {
                        string id = u.InstanceId;
                        c.RegisterCallback<ClickEvent>(_ =>
                        {
                            // only one empty lane: place straight away
                            var lanes = Enumerable.Range(0, placeDecision.Codes.Count)
                                .Where(i => placeDecision.Codes[i] == LaneOption.Place && placeDecision.UnitIds[i] == id).ToList();
                            if (lanes.Count == 1) { Submit(lanes[0]); return; }
                            _selected = _selected == id ? null : id;
                            Build();
                        });
                    }
                }
                list.Add(c);
            }
            if (units.Count == 0) list.Add(Ui.Text("Nobody waiting.", "lane-log__line"));
            box.Add(list);
            return box;
        }

        VisualElement LaneRow(PendingBattleState pb, int lane, BattleDecision placeDecision, bool placingAtk)
        {
            var e = _ui.Engine;
            var L = pb.Lanes;
            var row = Ui.El("lane-row");
            row.Add(Fighter(pb, true, lane, placeDecision != null && placingAtk ? placeDecision : null));

            var mid = Ui.El("lane-row__mid");
            mid.Add(Ui.Text(CrittersGameEngine.LaneName(lane, L.LaneCount).ToUpperInvariant() + " LANE", "lane-row__name"));
            var bonus = Ui.El("lane-row__bonus");
            void Chip(string text, string cls = null) => bonus.Add(Ui.Text(text, "lane-chip", cls));
            if (L.AtkAtk[lane] != 0) Chip($"◀ {(L.AtkAtk[lane] > 0 ? "+" : "")}{L.AtkAtk[lane]} Atk", L.AtkAtk[lane] < 0 ? "lane-chip--bad" : null);
            if (L.AtkDef[lane] != 0) Chip($"◀ +{L.AtkDef[lane]} Def", "lane-chip--def");
            if (L.AtkShield[lane] != 0) Chip($"◀ blocks {L.AtkShield[lane]}", "lane-chip--shield");
            if (L.SupportLaneAtk == lane) Chip("◀ Support +1 Atk");
            if (L.DefAtk[lane] != 0) Chip($"{(L.DefAtk[lane] > 0 ? "+" : "")}{L.DefAtk[lane]} Atk ▶", L.DefAtk[lane] < 0 ? "lane-chip--bad" : null);
            if (L.DefDef[lane] != 0) Chip($"+{L.DefDef[lane]} Def ▶", "lane-chip--def");
            if (L.DefShield[lane] != 0) Chip($"blocks {L.DefShield[lane]} ▶", "lane-chip--shield");
            if (L.SupportLaneDef == lane) Chip("Support +1 Atk ▶");
            if (L.CoverLane == lane) Chip("Cover +1 Def ▶", "lane-chip--def");
            mid.Add(bonus);
            // what happened here in the last clash
            var strikes = L.LastStrikes.Where(s => s.Lane == lane || (s.Flank && s.Lane == lane)).ToList();
            if (strikes.Count == 0) mid.Add(Ui.Text("vs", "lane-row__vs"));
            foreach (var s in L.LastStrikes.Where(s => s.Lane == lane))
            {
                string arrow = s.ByAttacker ? "▶" : "◀";
                string txt = s.Damage > 0
                    ? $"{s.StrikerName} {arrow} {s.TargetName}: {s.Damage}{(s.Flank ? " (flank)" : "")}{(s.Killed ? ", removed" : "")}"
                    : $"{s.StrikerName} {arrow} {s.TargetName}: no damage";
                mid.Add(Ui.Text(txt, "lane-row__strike", s.Damage > 0 ? "lane-row__strike--hit" : null));
            }
            row.Add(mid);
            row.Add(Fighter(pb, false, lane, placeDecision != null && !placingAtk ? placeDecision : null));
            return row;
        }

        VisualElement Fighter(PendingBattleState pb, bool atk, int lane, BattleDecision placeDecision)
        {
            var e = _ui.Engine;
            var L = pb.Lanes;
            var u = (atk ? L.Atk : L.Def)[lane];
            var owner = atk ? pb.Attacker : pb.Defender;
            if (u == null)
            {
                var empty = Ui.El("lane-card", "lane-card--empty");
                string hint = "Empty";
                if (placeDecision != null)
                {
                    var opts = Enumerable.Range(0, placeDecision.Codes.Count).Where(i => placeDecision.Codes[i] == LaneOption.Place && placeDecision.Lanes[i] == lane).ToList();
                    if (opts.Count > 0)
                    {
                        empty.AddToClassList("is-target");
                        hint = _selected != null ? "Click to place here" : "Pick a unit from your reserve, then click here";
                        empty.RegisterCallback<ClickEvent>(_ =>
                        {
                            if (_selected == null)
                            {
                                // one unit to choose from: it goes here
                                var ids = opts.Select(i => placeDecision.UnitIds[i]).Distinct().ToList();
                                if (ids.Count == 1) Submit(opts[0]);
                                return;
                            }
                            int pick = opts.FirstOrDefault(i => placeDecision.UnitIds[i] == _selected);
                            if (placeDecision.UnitIds[pick] == _selected) Submit(pick);
                        });
                    }
                }
                empty.Add(Ui.Text(hint, "lane-card__hint"));
                return empty;
            }
            var card = Ui.El("lane-card");
            card.style.borderLeftColor = card.style.borderRightColor = card.style.borderTopColor = card.style.borderBottomColor = owner.Faction.AccentColor;
            var art = Ui.El("lane-card__art");
            var still = UnitPortraits.Still(u.Definition, owner.Faction, 220, 180);
            if (still != null) art.style.backgroundImage = new StyleBackground(still);
            art.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
            card.Add(art);
            var info = Ui.El("lane-card__info");
            info.Add(Ui.Text(u.Definition.Name, "lane-card__name"));
            var role = CrittersGameEngine.RoleOf(u);
            info.Add(Ui.Text($"{role} · speed {CrittersGameEngine.SpeedOf(u)}{(CrittersGameEngine.LaneCanStrike(u) ? "" : " · never strikes")}", "lane-card__role"));
            var stats = Ui.El("lane-stats");
            int baseA = e.LaneAttack(pb, u, atk, -1), a = e.LaneAttack(pb, u, atk, lane);
            int baseD = e.LaneDefense(pb, u, atk, -1), df = e.LaneDefense(pb, u, atk, lane);
            stats.Add(Stat("kit_icon_sword", a, a > baseA ? 1 : a < baseA ? -1 : 0));
            stats.Add(Stat("kit_icon_shield", df, df > baseD ? 1 : df < baseD ? -1 : 0));
            stats.Add(Stat("kit_icon_heart", u.CurrentHP, 0, $"/{u.MaxHP}"));
            info.Add(stats);
            card.Add(info);
            card.tooltip = $"{u.Definition.Name}: {role}. {CrittersGameEngine.RoleBlurb(role)}";
            card.Add(Ui.Text(atk ? "ATK" : "DEF", "lane-card__tag"));
            // the damage it took in the clash that just struck, rising and fading once
            if (L.StrikeSerial != _strikeSeen)
            {
                int took = L.LastStrikes.Where(s => s.TargetId == u.InstanceId).Sum(s => s.Damage);
                if (took > 0)
                {
                    var hit = Ui.Text($"-{took}", "lane-card__hit");
                    hit.pickingMode = PickingMode.Ignore;
                    card.Add(hit);
                    hit.schedule.Execute(() => hit.AddToClassList("is-gone")).StartingIn(500);
                }
            }
            return card;
        }

        static VisualElement Stat(string icon, int n, int change, string suffix = "")
        {
            var s = Ui.El("lane-stat");
            s.Add(Icon(icon, "lane-stat__icon"));
            var num = Ui.Text(n + suffix, "lane-stat__num");
            num.EnableInClassList("is-up", change > 0);
            num.EnableInClassList("is-down", change < 0);
            s.Add(num);
            return s;
        }

        VisualElement Prompt(PendingBattleState pb, BattleDecision d)
        {
            var e = _ui.Engine;
            var box = Ui.El("lane-prompt");
            if (d == null)
            {
                box.Add(Ui.Text("Striking...", "lane-prompt__who"));
                return box;
            }
            var p = e.Players[d.PlayerIndex];
            bool mine = Controls(d.PlayerIndex);
            box.EnableInClassList("is-mine", mine);
            string role = p == pb.Attacker ? "attacker" : "defender";
            string what = d.Kind == BattleDecisionKind.LanePlace ? "place a fighter" : d.Kind == BattleDecisionKind.LaneSpend ? "spend or pass" : "stay or retreat";
            box.Add(Ui.Text(mine ? $"{p.DisplayName} ({role}): {what}" : $"Waiting for {p.DisplayName} ({role}) to {what}", "lane-prompt__who"));
            if (!mine) return box;
            string text = d.Prompt;
            if (d.Kind == BattleDecisionKind.LanePlace) text += " Click a unit in your reserve, then an empty lane on your side.";
            box.Add(Ui.Text(text, "lane-prompt__text"));
            var opts = Ui.El("lane-prompt__opts");
            for (int i = 0; i < d.Options.Count; i++)
            {
                var code = d.Codes[i];
                if (code == LaneOption.Place) continue;   // placing is done on the field
                int idx = i;
                var b = Ui.Btn("", () => Submit(idx), "lane-opt", OptClass(code));
                string icon = OptIcon(code);
                if (icon != null) b.Add(Icon(icon, "lane-opt__icon"));
                b.Add(Ui.Text(d.Options[i]));
                opts.Add(b);
            }
            box.Add(opts);
            return box;
        }

        static string OptClass(LaneOption c)
        {
            switch (c)
            {
                case LaneOption.Retreat: case LaneOption.RetreatWood: return "btn--ember";
                case LaneOption.Stay: case LaneOption.AutoPlace: return "btn--moss";
                case LaneOption.Pass: case LaneOption.Stop: return "btn--stone";
                default: return "btn--gold";
            }
        }

        static string OptIcon(LaneOption c)
        {
            switch (c)
            {
                case LaneOption.Gold: return "icon_gold";
                case LaneOption.Stone: return "icon_stone";
                case LaneOption.RetreatWood: return "icon_wood";
                case LaneOption.Halberd: case LaneOption.Treatise: case LaneOption.Wall: case LaneOption.Brass: case LaneOption.Helmet: return "icon_relic";
                case LaneOption.Retreat: return "kit_icon_boot";
                case LaneOption.Stay: return "kit_icon_shield";
                default: return null;
            }
        }

        VisualElement ResultPrompt()
        {
            var box = Ui.El("lane-prompt", "is-mine");
            box.Add(Ui.Text("The battle is over", "lane-prompt__who"));
            box.Add(Ui.Text("Close this to go back to the board.", "lane-prompt__text"));
            return box;
        }

        VisualElement ResultCard(PendingBattleState pb)
        {
            var e = _ui.Engine;
            var r = _result;
            var card = Ui.El("lane-result");
            string title = r.IsTie ? "Nobody wins" : $"{e.Players[r.WinnerPlayerIndex].DisplayName} wins";
            card.Add(Ui.Text(title, "lane-result__title"));
            card.Add(Ui.Text($"{pb.Attacker.DisplayName} dealt {r.AttackerTotal} damage, {pb.Defender.DisplayName} dealt {r.DefenderTotal}, over {r.Clashes} clash{(r.Clashes == 1 ? "" : "es")}.", "lane-result__line"));
            if (r.Retreated >= 0) card.Add(Ui.Text($"{(r.Retreated == 0 ? pb.Attacker : pb.Defender).DisplayName} retreated.", "lane-result__line"));
            card.Add(Ui.Text(r.DestroyedUnitNames.Count > 0 ? "Removed: " + string.Join(", ", r.DestroyedUnitNames) : "No units were removed.", "lane-result__line"));
            card.Add(Ui.Btn("Close", Close, "lane-result__btn", "btn--gold"));
            return card;
        }

        VisualElement Log(LaneBattleState L)
        {
            var box = Ui.El("lane-log");
            var lines = (_result != null ? _result.LaneLines : L.Lines);
            int from = Mathf.Max(0, lines.Count - 9);
            for (int i = from; i < lines.Count; i++)
            {
                var l = Ui.Text(lines[i], "lane-log__line");
                l.EnableInClassList("is-new", i >= _lineSeen);
                box.Add(l);
            }
            _lineSeen = lines.Count;
            return box;
        }
    }
}
