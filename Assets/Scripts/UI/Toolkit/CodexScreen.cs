using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Visuals;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>
    /// The faction book (since 0.9.1), opened from the open-book button in the top bar (and the Rulebook in the menus).
    /// Tabs: your own faction sheet (in a game), a page for each faction (every faction from the menus), the relic deck,
    /// and the rules. A faction page shows its units as a strip of miniatures with one turnable 3D preview, the
    /// selected unit's stats and abilities, panels for how the faction plays, its turn phase by phase, its words to know,
    /// and its cards (gear, sub-decks and building).
    /// </summary>
    internal class CodexScreen
    {
        readonly ToolkitUI _ui;
        readonly VisualElement _root;
        readonly VisualElement _tabs;
        readonly ScrollView _body;
        readonly Label _title, _subtitle;
        string _tab = "rules";
        int _unit;
        int _chapter;
        Image _stage;
        bool _dragging;
        Vector2 _dragLast;

        public bool IsOpen { get; private set; }

        public CodexScreen(ToolkitUI ui, VisualElement container)
        {
            _ui = ui;
            _root = container.Q("codex");
            _root.style.backgroundColor = new Color(0.035f, 0.065f, 0.04f, 1f);   // solid: nothing of the table shows through
            _root.pickingMode = PickingMode.Position;
            var head = Ui.El("codex__head");
            _title = Ui.Text("Faction book", "codex__title");
            _subtitle = Ui.Text("", "codex__subtitle");
            head.Add(_title);
            head.Add(_subtitle);
            var close = Ui.Btn("Close", Close, "codex__close", "btn--ember");
            head.Add(close);
            _root.Add(head);
            _tabs = Ui.El("codex__tabs");
            _root.Add(_tabs);
            _body = new ScrollView(ScrollViewMode.Vertical);
            _body.AddToClassList("codex__body");
            _root.Add(_body);
            _root.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Escape) Close(); });
        }

        bool InGame
        {
            get
            {
                var e = _ui.Engine;
                return e != null && _ui.Session != null && (_ui.Session.InMatch || _ui.Previewing) && e.Players.Count > 0 && e.Players.Any(p => p.Faction != null);
            }
        }

        /// <summary>Opens the book: your own sheet in a game, the rules from the menus (or a given tab).</summary>
        public void Open(string tab = null)
        {
            IsOpen = true;
            Ui.Hide(_root, false);
            _tab = tab ?? (InGame ? "sheet" : "rules");
            _unit = 0;
            Rebuild();
        }

        public void Toggle(string tab = null) { if (IsOpen) Close(); else Open(tab); }

        public void Close()
        {
            IsOpen = false;
            Ui.Hide(_root, true);
            UnitPortraits.HideLive();
            _stage = null;
        }

        /// <summary>Every frame while open: the 3D preview turns and redraws.</summary>
        public void Tick()
        {
            if (!IsOpen || _stage == null) return;
            UnitPortraits.TickLive(_dragging);
            _stage.MarkDirtyRepaint();
        }

        /// <summary>The game changed: keep the sheet's numbers current.</summary>
        public void Refresh()
        {
            if (IsOpen && _tab == "sheet") Rebuild();
        }

        // ------------------------------------------------------------------ tabs
        void Rebuild()
        {
            var e = _ui.Engine;
            bool inGame = InGame;
            _title.text = inGame ? "Faction book" : "Rulebook";
            _subtitle.text = inGame ? "Your faction, every faction at the table, the relics and the rules" : "Every faction, the relic deck and the rules";
            _tabs.Clear();
            if (inGame)
            {
                var me = e.Players[Mathf.Clamp(_ui.Viewer, 0, e.Players.Count - 1)];
                AddTab("sheet", "Your faction sheet", me.Faction, null);
                foreach (var p in e.Players.Where(x => x.Faction != null))
                    AddTab("f:" + (int)p.Faction.Id, p.Faction.Name, p.Faction, p.DisplayName);
            }
            else
                foreach (var f in RulebookDatabase.GetAllFactions())
                    AddTab("f:" + (int)f.Id, f.Name, f, null);
            AddTab("relics", "Relics", null, null, "icon_relic");
            AddTab("rules", "Rules", null, null, "icon_book");

            _body.Clear();
            UnitPortraits.HideLive();
            _stage = null;
            _body.scrollOffset = Vector2.zero;
            if (_tab == "sheet" && inGame) BuildSheet(e);
            else if (_tab == "relics") BuildRelics();
            else if (_tab.StartsWith("f:"))
            {
                var id = (FactionId)int.Parse(_tab.Substring(2));
                var f = RulebookDatabase.GetAllFactions().FirstOrDefault(x => x.Id == id);
                var p = inGame ? e.Players.FirstOrDefault(x => x.Faction != null && x.Faction.Id == id) : null;
                if (f != null) BuildFaction(f, p);
            }
            else { _tab = "rules"; BuildRules(); }
        }

        void AddTab(string key, string label, FactionDef f, string sub, string icon = null)
        {
            var b = new Button(() => { _tab = key; _unit = 0; _chapter = 0; Rebuild(); });
            b.AddToClassList("codex-tab");
            b.EnableInClassList("is-selected", _tab == key);
            if (f != null)
            {
                var crest = new FactionCrest();
                crest.SetSize("sm");
                crest.SetFaction(f);
                crest.pickingMode = PickingMode.Ignore;
                b.Add(crest);
            }
            else if (icon != null) b.Add(Icon(icon, "codex-tab__icon"));
            b.Add(Ui.Text(label, "codex-tab__label"));
            if (!string.IsNullOrEmpty(sub)) b.Add(Ui.Text(sub, "codex-tab__sub"));
            _tabs.Add(b);
        }

        // ------------------------------------------------------------------ helpers
        static readonly Dictionary<string, Texture2D> _tex = new Dictionary<string, Texture2D>();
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

        static VisualElement Panel(string title, string icon, string extra = null)
        {
            var p = Ui.El("codex-panel", extra);
            var h = Ui.El("codex-panel__head");
            if (icon != null) h.Add(Icon(icon, "codex-panel__icon"));
            h.Add(Ui.Text(title, "codex-panel__title"));
            p.Add(h);
            return p;
        }

        static VisualElement Bullet(string text)
        {
            var r = Ui.El("codex-bullet");
            r.Add(Ui.El("codex-bullet__dot"));
            r.Add(Ui.Text(text, "codex-bullet__text"));
            return r;
        }

        /// <summary>Sentences that start "Name (when): ..." get their name in bold, one ability per line.</summary>
        static List<string> AbilityLines(string text)
        {
            var res = new List<string>();
            if (string.IsNullOrEmpty(text)) return res;
            var parts = Regex.Split(text.Trim(), @"(?<=[.!])\s+(?=[A-Z][A-Za-z'’ \-]{1,40}(?:\([^)]*\))?\s*:)");
            foreach (var raw in parts)
            {
                string s = raw.Trim();
                if (s.Length == 0) continue;
                var m = Regex.Match(s, @"^([A-Z][A-Za-z'’ \-]{1,40}(?:\([^)]*\))?)\s*:\s*(.*)$");
                res.Add(m.Success ? $"<b><color=#F4DFA2>{m.Groups[1].Value.Trim()}.</color></b> {m.Groups[2].Value}" : s);
            }
            return res;
        }

        static VisualElement CostRow(ResourceCost c, string cls = "codex-card__cost")
        {
            var row = Ui.El(cls);
            if (c == null) return row;
            void Chip(int n, string icon, string word = null)
            {
                if (n <= 0) return;
                var chip = Ui.El("codex-cost__chip");
                chip.Add(Ui.Text(n.ToString(), "codex-cost__num"));
                if (word != null) chip.Add(Ui.Text(word, "codex-cost__num"));
                else chip.Add(Icon(icon, "codex-cost__icon"));
                row.Add(chip);
            }
            Chip(c.Wood, "icon_wood"); Chip(c.Stone, "icon_stone"); Chip(c.Gold, "icon_gold"); Chip(c.Charcoal, "icon_charcoal");
            Chip(c.AnyResource, null, c.WoodOrStone ? "Wood or Stone" : "any");
            if (row.childCount == 0) row.Add(Ui.Text("Free", "codex-cost__num"));
            return row;
        }

        static Texture2D CrestPortrait(FactionDef f) => f == null ? null : Resources.Load<Texture2D>("UIToolkit/Portraits/" + Ui.FactionSlug(f.Id));

        /// <summary>A card in the style of the relic cards: art on top with its cost, a parchment plate with the text.</summary>
        static VisualElement Card(string name, string type, string text, ResourceCost cost, Texture2D art, Color frame)
        {
            var card = Ui.El("codex-card");
            card.style.borderTopColor = card.style.borderBottomColor = card.style.borderLeftColor = card.style.borderRightColor = frame;
            var artBox = Ui.El("codex-card__art");
            if (art != null) artBox.Add(new Image { image = art, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore, name = "art" });
            var img = artBox.Q<Image>("art");
            if (img != null) img.AddToClassList("codex-card__artimg");
            if (cost != null) artBox.Add(CostRow(cost));
            card.Add(artBox);
            var body = Ui.El("codex-card__body");
            body.Add(Ui.Text(name, "codex-card__name"));
            if (!string.IsNullOrEmpty(type)) body.Add(Ui.Text(type, "codex-card__type"));
            body.Add(Ui.Text(text ?? "", "codex-card__text"));
            card.Add(body);
            return card;
        }

        // ------------------------------------------------------------------ a faction's page
        void BuildFaction(FactionDef f, PlayerState p)
        {
            var units = f.Units.Where(u => u != null).ToList();
            _unit = Mathf.Clamp(_unit, 0, Mathf.Max(0, units.Count - 1));
            var hero = Ui.El("codex-hero");
            var left = Ui.El("codex-hero__left");
            var strip = Ui.El("codex-strip");
            for (int i = 0; i < units.Count; i++)
            {
                int idx = i;
                var u = units[i];
                var t = Ui.El("codex-thumb");
                t.EnableInClassList("is-selected", i == _unit);
                t.tooltip = u.Name;
                var still = UnitPortraits.Still(u, f);
                if (still != null) { var img = new Image { image = still, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore }; img.AddToClassList("codex-thumb__img"); t.Add(img); }
                else t.Add(Ui.Text(u.Name, "codex-thumb__badge"));
                if (u.IsSpecialUnit) t.Add(Ui.Text("special", "codex-thumb__badge"));
                t.RegisterCallback<ClickEvent>(_ => { _unit = idx; float y = _body.scrollOffset.y; Rebuild(); _body.scrollOffset = new Vector2(0f, y); });
                strip.Add(t);
            }
            left.Add(strip);

            var sel = units.Count > 0 ? units[_unit] : null;
            var stage = Ui.El("codex-stage");
            var fc = f.AccentColor;
            var deep = new Color(0.11f, 0.31f, 0.22f);
            stage.style.backgroundColor = Color.Lerp(deep, fc, 0.12f);
            stage.style.borderTopColor = stage.style.borderBottomColor = stage.style.borderLeftColor = stage.style.borderRightColor = Color.Lerp(new Color(0.25f, 0.54f, 0.39f), fc, 0.35f);
            stage.Add(Ui.El("codex-stage__glow"));
            if (sel != null && UnitPortraits.Ready)
            {
                UnitPortraits.ShowLive(sel, f);
                _stage = new Image { image = UnitPortraits.LiveTexture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                _stage.AddToClassList("codex-stage__img");
                stage.Add(_stage);
                stage.RegisterCallback<PointerDownEvent>(ev => { _dragging = true; _dragLast = ev.position; stage.CapturePointer(ev.pointerId); });
                stage.RegisterCallback<PointerMoveEvent>(ev =>
                {
                    if (!_dragging) return;
                    var d = (Vector2)ev.position - _dragLast;
                    _dragLast = ev.position;
                    UnitPortraits.LiveYaw += d.x * 0.5f;
                });
                stage.RegisterCallback<PointerUpEvent>(ev => { _dragging = false; stage.ReleasePointer(ev.pointerId); });
                stage.RegisterCallback<WheelEvent>(ev => { UnitPortraits.LiveZoom = Mathf.Clamp(UnitPortraits.LiveZoom * (ev.delta.y > 0 ? 0.9f : 1.1f), 0.6f, 2.6f); ev.StopPropagation(); });
            }
            else if (sel != null)
            {
                var crest = CrestPortrait(f);
                if (crest != null) { var img = new Image { image = crest, scaleMode = ScaleMode.ScaleToFit }; img.AddToClassList("codex-stage__img"); stage.Add(img); }
            }
            left.Add(stage);
            left.Add(Ui.Text("Drag to turn, scroll to zoom", "codex-stage__hint"));
            hero.Add(left);

            var right = Ui.El("codex-hero__right");
            if (sel != null)
            {
                right.Add(Ui.Text(sel.Name, "codex-unit__name"));
                string kind = (sel.IsSpecialUnit ? "Special unit" : "Basic unit") + $" of the {f.Name}" + (sel.SupplyCount > 0 ? $" · {sel.SupplyCount} in the supply" : "");
                right.Add(Ui.Text(kind, "codex-unit__kind"));
                var stats = Ui.El("codex-stats");
                void Stat(string icon, int n, string label)
                {
                    var s = Ui.El("codex-stat");
                    s.Add(Icon(icon, "codex-stat__icon"));
                    s.Add(Ui.Text(n.ToString(), "codex-stat__num"));
                    s.Add(Ui.Text(label, "codex-stat__label"));
                    stats.Add(s);
                }
                Stat("kit_icon_sword", sel.BaseAttack, "Attack");
                Stat("kit_icon_shield", sel.BaseDefense, "Defense");
                Stat("kit_icon_heart", sel.BaseMaxHP, "HP");
                right.Add(stats);
                var role = CrittersGameEngine.RoleOf(sel);
                right.Add(Ui.Text($"<b>Rapidfire:</b> {role}, speed {CrittersGameEngine.SpeedOf(sel)}, energy {CrittersGameEngine.EnergyOf(sel)} (moves a round). {CrittersGameEngine.RoleBlurb(role).Substring(CrittersGameEngine.RoleBlurb(role).IndexOf('.') + 1).Trim()}" +
                                  (CrittersGameEngine.LaneNeverStrikes(sel) ? " Never strikes." : ""), "codex-para", "codex-para--muted"));
                if (!string.IsNullOrEmpty(sel.SummoningCondition)) right.Add(Ui.Text($"<b>How it arrives:</b> {sel.SummoningCondition}", "codex-para", "codex-para--muted"));
                foreach (var line in AbilityLines(sel.AbilitiesText)) right.Add(Ui.Text(line, "codex-para"));
            }
            right.Add(Ui.El("codex-gap"));
            if (p != null) right.Add(Ui.Text($"<b>{p.DisplayName}</b> plays them: <color=#F4DFA2>{p.Authority} of 30 Authority</color>", "codex-para"));
            if (!string.IsNullOrEmpty(f.LoreDescription)) right.Add(Ui.Text(f.LoreDescription, "codex-para", "codex-para--lore"));
            right.Add(Ui.Text($"Difficulty {f.DifficultyRatingOutOf10} of 10", "codex-para", "codex-para--muted"));
            hero.Add(right);
            _body.Add(hero);

            var g = FactionGuides.For(f.Id);
            _body.Add(Ui.Text($"Playing the {f.Name}", "codex-section"));
            var grid = Ui.El("codex-grid");
            var obj = Panel("How it wins", "icon_authority", "codex-panel--gold");
            obj.Add(Ui.Text(g != null ? $"Reach 30 Authority first. {g.Objective}" : f.HowToScoreAuthority, "codex-para"));
            grid.Add(obj);
            if (g != null && !string.IsNullOrEmpty(g.Engine))
            {
                var eng = Panel("How it fits together", "kit_icon_bolt");
                eng.Add(Ui.Text(g.Engine, "codex-para"));
                grid.Add(eng);
            }
            if (!string.IsNullOrEmpty(f.SetupInstructions))
            {
                var setup = Panel("Setup", "kit_icon_boot");
                setup.Add(Ui.Text(f.SetupInstructions, "codex-para"));
                grid.Add(setup);
            }
            if (g != null && !string.IsNullOrEmpty(g.Watch))
            {
                var watch = Panel("Watch out", "kit_icon_hourglass", "codex-panel--ember");
                watch.Add(Ui.Text(g.Watch, "codex-para"));
                grid.Add(watch);
            }
            _body.Add(grid);

            if (g != null)
            {
                _body.Add(Ui.Text("A turn, phase by phase", "codex-section"));
                var phases = Ui.El("codex-phases");
                void Phase(int n, string title, string common, FactionGuides.Step[] steps)
                {
                    var ph = Ui.El("codex-phase");
                    var h = Ui.El("codex-phase__head");
                    h.Add(Ui.Text(n.ToString(), "codex-phase__num"));
                    h.Add(Ui.Text(title, "codex-phase__title"));
                    ph.Add(h);
                    ph.Add(Ui.Text(common, "codex-phase__common"));
                    if (steps != null) foreach (var s in steps) ph.Add(Bullet($"<b>{s.Name}:</b> {s.When}"));
                    phases.Add(ph);
                }
                bool aao = _ui.Engine != null && _ui.Engine.AllAtOnce && InGame;
                if (aao)
                {
                    // All At Once's five phases: the faction's Draw abilities work in Excavation, its Excavation ones in Preparation
                    Phase(1, "Excavation", "Loot up to 4 tiles, then pick 1 of 3 relic cards.", g.Draw);
                    Phase(2, "Preparation", "Recruit once (pick a basic unit for each building, at most 3), then Craft your building, Assemble, Disassemble: each once.", g.Excavation);
                    Phase(3, "Strategy", "One go at a time: use 1 ability if you like, then move 1 group. 5 movements and 3 abilities a round; energy limits each unit's moves.", g.Main);
                    Phase(4, "Battle", "At the war table everyone chooses Truce or Battle for each enemy and shared tile; then each tile with a Battle is fought once, in the Tide marker's order.", null);
                    Phase(5, "End", FactionGuides.EndCleanup, g.End);
                }
                else
                {
                    Phase(1, "Draw", "You always draw 1 relic card first.", g.Draw);
                    Phase(2, "Excavation", "Unearth, Craft your building, Assemble, Disassemble: each once, any order.", g.Excavation);
                    Phase(3, "Main", "3 actions: Move, Battle, Loot or Recruit. Free abilities use none.", g.Main);
                    Phase(4, "End", FactionGuides.EndCleanup, g.End);
                }
                _body.Add(phases);

                var grid2 = Ui.El("codex-grid");
                if (g.OffTurn != null && g.OffTurn.Length > 0)
                {
                    var off = Panel("On other players' turns", "kit_icon_hourglass");
                    foreach (var o in g.OffTurn) off.Add(Bullet($"<b>{o.Name}:</b> {o.When}"));
                    grid2.Add(off);
                }
                if (f.EnemyAuthorityScoring.Count > 0)
                {
                    var vs = Panel("How others score against them", "kit_icon_sword");
                    foreach (var w in f.EnemyAuthorityScoring) vs.Add(Bullet(w));
                    grid2.Add(vs);
                }
                if (grid2.childCount > 0) { _body.Add(Ui.El("codex-gap")); _body.Add(grid2); }

                if (g.Mechanics != null && g.Mechanics.Length > 0)
                {
                    _body.Add(Ui.Text("Words to know", "codex-section"));
                    var chips = Ui.El("codex-chips");
                    foreach (var m in g.Mechanics)
                    {
                        var c = Ui.El("codex-chip");
                        c.style.borderLeftColor = f.AccentColor;
                        c.Add(Ui.Text(m.Name, "codex-chip__name"));
                        c.Add(Ui.Text(m.When, "codex-chip__text"));
                        chips.Add(c);
                    }
                    _body.Add(chips);
                }
            }

            // cards: the building, the faction's gear and its sub-deck cards
            _body.Add(Ui.Text($"The {f.Name} cards", "codex-section"));
            var cards = Ui.El("codex-cards");
            var frame = Color.Lerp(f.AccentColor, new Color(0.83f, 0.66f, 0.26f), 0.55f);
            cards.Add(Card(BuildingName(f.PrimaryBuilding), "Building", f.BuildingRules, f.PrimaryBuildingCost, CrestPortrait(f), frame));
            foreach (var eq in f.Equipment)
            {
                var target = units.FirstOrDefault(u => u.Id == eq.TargetUnitId);
                var art = target != null ? UnitPortraits.Still(target, f) : CrestPortrait(f);
                string bonus = string.Join(", ", new[] {
                    eq.BonusAttack != 0 ? $"+{eq.BonusAttack} Attack" : null, eq.BonusDefense != 0 ? $"+{eq.BonusDefense} Defense" : null,
                    eq.BonusHP != 0 ? $"+{eq.BonusHP} HP" : null, eq.BonusMove != 0 ? $"+{eq.BonusMove} move" : null }.Where(x => x != null));
                string type = "Gear" + (target != null ? $" for {target.Name}" : "") + (eq.AuthorityOnCraft > 0 ? $" · {eq.AuthorityOnCraft} Authority" : "");
                cards.Add(Card(eq.Name, type, (bonus.Length > 0 ? bonus + ". " : "") + eq.EffectText, eq.Cost, art, frame));
            }
            foreach (var sc in f.SubDeckCards.GroupBy(x => x.Title).Select(gr => gr.First()))
            {
                int copies = f.SubDeckCards.Where(x => x.Title == sc.Title).Sum(x => Mathf.Max(1, x.Copies));
                cards.Add(Card(sc.Title, $"{sc.DeckName}{(copies > 1 ? $" · {copies} copies" : "")}", sc.EffectText, null, CrestPortrait(f), frame));
            }
            _body.Add(cards);
        }

        static string BuildingName(BuildingType t) => Regex.Replace(t.ToString(), "(?<=[a-z])(?=[A-Z])", " ");

        // ------------------------------------------------------------------ your sheet
        void BuildSheet(CrittersGameEngine e)
        {
            var p = e.Players[Mathf.Clamp(_ui.Viewer, 0, e.Players.Count - 1)];
            if (p.Faction == null) return;
            var head = Ui.El("codex-hero");
            var crest = new FactionCrest(); crest.SetSize("lg"); crest.SetFaction(p.Faction);
            head.Add(crest);
            var names = Ui.El("codex-hero__right");
            names.Add(Ui.Text(p.Faction.Name, "codex-unit__name"));
            names.Add(Ui.Text($"{p.DisplayName} · {p.Authority} of 30 Authority", "codex-unit__kind"));
            head.Add(names);
            _body.Add(head);

            // your units on the board right now, as a strip of miniatures with how many are out
            var strip = Ui.El("codex-strip");
            foreach (var u in p.Faction.Units)
            {
                int onBoard = e.Board.Values.Sum(t => t.Units.Count(x => x.OwnerPlayerIndex == p.PlayerIndex && x.Definition.Id == u.Id));
                var t = Ui.El("codex-thumb");
                t.tooltip = u.Name;
                var still = UnitPortraits.Still(u, p.Faction);
                if (still != null) { var img = new Image { image = still, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore }; img.AddToClassList("codex-thumb__img"); t.Add(img); }
                t.Add(Ui.Text(onBoard > 0 ? $"{onBoard} out" : "none out", "codex-thumb__badge"));
                strip.Add(t);
            }
            _body.Add(strip);

            var grid = Ui.El("codex-grid");
            var tracks = Panel("Tracks", "icon_authority", "codex-panel--gold");
            var tBox = Ui.El(); tracks.Add(tBox);
            var supply = Panel("Supply", "kit_icon_boot");
            var sBox = Ui.El(); supply.Add(sBox);
            var actions = Panel("Faction actions", "kit_icon_bolt", "codex-panel--wide");
            var aBox = Ui.El(); actions.Add(aBox);
            FactionBoardScreen.Fill(_ui, e, p, tBox, aBox, sBox);
            grid.Add(tracks); grid.Add(supply); grid.Add(actions);
            _body.Add(grid);
        }

        // ------------------------------------------------------------------ relics
        void BuildRelics()
        {
            _body.Add(Ui.Text("The relic deck", "codex-section"));
            _body.Add(Ui.Text("Relic cards are crafted from the Excavation Area (Unearth) or from your hand (Assemble). " +
                              "Cards that say When Crafted work once; cards that say Effect stay with you until you use them. " +
                              "Disassemble scraps a card from your hand for the resources at its bottom.", "codex-para"));
            var grid = Ui.El("codex-cards");
            foreach (var r in RulebookDatabase.GetAllRelicCardDefs())
            {
                var box = Ui.El("codex-relic");
                var card = new RelicCard();
                card.Bind(r, true, Ui.CostText(r.Cost), catalog: true);
                box.Add(card);
                box.Add(Ui.Text(r.Name, "codex-relic__name"));                       // readable at a glance: the card art is small
                if (!string.IsNullOrEmpty(r.EffectText)) box.Add(Ui.Text(r.EffectText, "codex-relic__fx"));
                string dis = r.DisassembleGain != null ? Ui.CostText(r.DisassembleGain) : "nothing";
                box.Add(Ui.Text($"{r.CopiesInDeck} in the deck · disassembles for {dis}", "codex-relic__meta"));
                grid.Add(box);
            }
            _body.Add(grid);
        }

        // ------------------------------------------------------------------ rules
        static string ChapterIcon(string title)
        {
            string t = title.ToLowerInvariant();
            if (t.Contains("win")) return "icon_authority";
            if (t.Contains("battle")) return "kit_icon_sword";
            if (t.Contains("mov")) return "kit_icon_boot";
            if (t.Contains("loot")) return "icon_wood";
            if (t.Contains("relic") || t.Contains("resource")) return "icon_relic";
            if (t.Contains("turn")) return "kit_icon_hourglass";
            if (t.Contains("remov")) return "kit_icon_shield";
            if (t.Contains("choos") || t.Contains("faction")) return "icon_book";
            if (t.Contains("wiped")) return "kit_icon_heart";
            return "kit_icon_coin";
        }

        void BuildRules()
        {
            var sections = CoreRules.Sections;
            _chapter = Mathf.Clamp(_chapter, 0, Mathf.Max(0, sections.Count - 1));
            var wrap = Ui.El("codex-rules");
            var nav = Ui.El("codex-rules__nav");
            for (int i = 0; i < sections.Count; i++)
            {
                int idx = i;
                var b = new Button(() => { _chapter = idx; Rebuild(); });
                b.AddToClassList("codex-chapter");
                b.EnableInClassList("is-selected", i == _chapter);
                b.Add(Icon(ChapterIcon(sections[i].Title), "codex-chapter__icon"));
                b.Add(Ui.Text(sections[i].Title, "codex-chapter__label"));
                nav.Add(b);
            }
            wrap.Add(nav);

            var page = Ui.El("codex-page");
            if (sections.Count > 0)
            {
                var s = sections[_chapter];
                var head = Ui.El("codex-page__head");
                var medal = Ui.El("codex-page__medal");
                medal.Add(Icon(ChapterIcon(s.Title), "codex-page__medalicon"));
                head.Add(medal);
                head.Add(Ui.Text(s.Title, "codex-page__title"));
                page.Add(head);
                foreach (var block in s.Body.Replace("\r", "").Split('\n'))
                {
                    string line = block.TrimEnd();
                    if (line.Trim().Length == 0) continue;
                    line = line.Replace("#C9A85C", "#8A6A2E").Replace("#C8B89A", "#5E4E3A");
                    string trimmed = line.TrimStart();
                    if (trimmed.StartsWith("•") || trimmed.StartsWith("- "))
                    {
                        var r = Ui.El("codex-page__bullet");
                        r.Add(Ui.El("codex-page__dot"));
                        r.Add(Ui.Text(trimmed.TrimStart('•', '-', ' '), "codex-page__btext"));
                        page.Add(r);
                    }
                    else page.Add(Ui.Text(line, "codex-page__para"));
                }
                if (s.Title.ToLowerInvariant().Contains("turn"))
                    page.Add(Ui.Text("<b>Rapidfire (experimental mode):</b> each round has five phases. Excavation: loot up to 4 tiles (the best are ticked for you), then pick 1 of 3 relic cards. Preparation: Recruit once (pick a basic unit for each building, at most 3), craft and build. Relic cards cost 1 more than printed. Strategy: everyone takes one go at a time, using 1 ability if they like and then moving 1 group (5 movements and 3 abilities a round; each unit's energy limits how many times it moves, and a group that moves onto enemy units stops there). Battle: at the war table everyone chooses Truce or Battle for each enemy and shared tile, and each tile with a Battle is fought once, in the order the Tide marker's holder picks. End: every End phase runs.", "codex-page__para"));
                if (s.Title.ToLowerInvariant().Contains("battle"))
                    page.Add(Ui.Text("<b>Rapidfire (experimental mode):</b> battles are fought in lanes, as in Seas of Calamity. Up to 3 clashes; each clash both sides place fighters in 3 lanes (2 on a stream), spend Gold (+2 Attack) or Stone (+1 Defense) on a lane, strike by speed (Attack minus Defense, or a 1 damage flank with no enemy in the lane), then stay or retreat. More damage dealt wins after the last clash; a tie goes to the defender. Every unit's role and speed are on its faction page. Battles happen in the Battle phase: at the war table everyone chooses Truce or Battle for each enemy and shared tile; where anyone chose Battle, the side that arrived last among them attacks; a defender that chose Truce and whose units all have energy left may withdraw without damage; each tile has at most one battle a round.", "codex-page__para"));
            }
            wrap.Add(page);
            _body.Add(wrap);
        }
    }
}
