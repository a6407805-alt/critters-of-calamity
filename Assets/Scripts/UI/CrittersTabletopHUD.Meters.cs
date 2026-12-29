using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Visuals;

namespace CrittersOfCalamity.UI
{
    /// <summary>
    /// Units with meters (Curly Tail, the Carnivorous Queen, the Platy-Pope, the Blooming Briar, the Necromouser, the
    /// Cockatrice, hired mercenaries) drawn as meters: a level ladder or a bar with marks, what the current level does and
    /// what the next one brings. Shown in the piece's full details and, small, above the hover box.
    /// </summary>
    public partial class CrittersTabletopHUD
    {
        /// <summary>One meter of a unit.</summary>
        class MeterSpec
        {
            public string Name;           // "Thirst for Glory"
            public string When;           // how it moves: "rises at the end of your Main phase"
            public int Value, Max;
            public int Min;               // the first level (the Queen's stages start at 1)
            public Color Color = new Color(0.95f, 0.72f, 0.23f);
            public string[] Levels;       // what each level does (Levels[i] is level Min + i); null for a plain bar
            public List<(int at, string label)> Marks;   // points along a bar where something happens
            public List<string> Uses;     // abilities that spend or need it
            public string Note;           // anything else worth knowing
            public bool Pips;             // draw as pips instead of a bar (small counters)
        }

        static readonly Color MeterGold = new Color(0.95f, 0.72f, 0.23f);
        static readonly Color MeterRed = new Color(0.86f, 0.36f, 0.30f);
        static readonly Color MeterGreen = new Color(0.45f, 0.74f, 0.32f);
        static readonly Color MeterBlue = new Color(0.40f, 0.62f, 0.86f);
        static readonly Color MeterViolet = new Color(0.64f, 0.48f, 0.86f);

        /// <summary>The abilities of this unit whose text mentions the word (what a meter is spent on).</summary>
        List<string> AbilitiesMentioning(UnitInstance u, params string[] words)
        {
            var list = new List<string>();
            foreach (var a in _engine.AbilitiesOfUnit(u))
            {
                string s = a.Summary ?? "";
                if (words.Any(w => s.IndexOf(w, System.StringComparison.OrdinalIgnoreCase) >= 0))
                    list.Add($"<b>{a.Name}</b> ({PhaseWord(a.Phase)}): {s}");
            }
            return list;
        }

        List<MeterSpec> UnitMeters(UnitInstance u)
        {
            var m = new List<MeterSpec>();
            if (u == null || u.OwnerPlayerIndex < 0 || u.OwnerPlayerIndex >= _engine.Players.Count) return m;
            var p = _engine.Players[u.OwnerPlayerIndex];
            switch (u.Definition.Id)
            {
                case "curly_tail":
                    m.Add(new MeterSpec { Name = "Thirst for Glory", When = "rises by 1 at the end of your Main phase", Value = p.CurlyTailThirstForGlory, Max = 4, Color = MeterGold,
                        Levels = new[] { "No effect.", "Curly Tail +1 Attack.", "Curly Tail +1 Attack and moves 2 tiles (Warbands moving with him too).",
                            "Curly Tail +1 Attack, +1 Defense, moves 2 tiles, and can Taunt (once per Main phase: pull an enemy basic unit within 2 tiles 1 tile closer; a free battle if it lands on him).",
                            "As Level 3." } });
                    m.Add(new MeterSpec { Name = "Hunger", When = "he eats at the end of your Main phase, then it rises by 1", Value = p.CurlyTailHunger, Max = 4, Color = MeterRed,
                        Levels = new[] { "Eats nothing.", "Eats 1 resource.", "Eats 1 resource.", "Eats 2 resources.", "Eats 2 resources." },
                        Note = "Can't feed him: pay what you can, lose 2 Momentum and 2 Thirst for Glory, and Hunger drops to 0." +
                               (ControlsSeat(u.OwnerPlayerIndex) ? $" You have {p.SpendableCount} resource(s) to spend." : "") });
                    m.Add(new MeterSpec { Name = "Momentum", When = "a battle you win as attacker: +1; a loss drops it and Hunger to 0", Value = p.CurlyTailMomentum, Max = 4, Color = MeterGreen,
                        Levels = new[] { "No effect.", "Pillage: draw 1 random resource after every battle you win.",
                            "Pillage; your units +1 Attack; +1 Authority every time you win a battle.",
                            "As Level 2, and Curly Tail +1 maximum HP.", "As Level 3, and your units +1 more Attack." },
                        Note = "Spoils of War: your first win each turn gives 1 Wood or Stone. Losing Curly Tail (Strategic Retreat) drops all three meters to 0." });
                    break;
                case "carnivorous_queen":
                {
                    int st = Mathf.Clamp(p.QueenStage, 1, CrittersGameEngine.QueenTopStage);
                    var marks = new List<(int, string)>();
                    for (int s = 2; s <= CrittersGameEngine.QueenTopStage; s++) marks.Add((CrittersGameEngine.QueenEvolveAt[s], $"{s}. {CrittersGameEngine.QueenStageNames[s]}"));
                    var levels = new string[CrittersGameEngine.QueenTopStage];
                    for (int s = 1; s <= CrittersGameEngine.QueenTopStage; s++)
                        levels[s - 1] = $"{CrittersGameEngine.QueenStageNames[s]}: {CrittersGameEngine.QueenStageAtk[s]}/{CrittersGameEngine.QueenStageDef[s]}/{CrittersGameEngine.QueenStageHp[s]} (Attack/Defense/HP), {s - 1} Mutation{(s - 1 == 1 ? "" : "s")}.";
                    m.Add(new MeterSpec { Name = "Stage", When = "Survival of the Fittest: in your Draw phase, with the Queen on the board and enough Feeding", Value = st, Min = 1, Max = CrittersGameEngine.QueenTopStage,
                        Color = MeterViolet, Levels = levels, Note = $"Each evolution: +{CrittersGameEngine.QueenVoracityPerEvolution} Voracity, +{CrittersGameEngine.EvolveAuthority} Authority and 1 Mutation card." });
                    m.Add(new MeterSpec { Name = "Feeding", When = "+1 for each basic unit she removes or Ensnares, +2 for a special unit", Value = p.QueenFeeding, Max = CrittersGameEngine.QueenFeedingMax,
                        Color = MeterRed, Marks = marks,
                        Note = st < CrittersGameEngine.QueenTopStage ? $"She evolves to {CrittersGameEngine.QueenStageNames[st + 1]} at {CrittersGameEngine.QueenEvolveAt[st + 1]} Feeding." : "Fully evolved." });
                    m.Add(new MeterSpec { Name = "Voracity", When = $"spent on her abilities; +{CrittersGameEngine.QueenVoracityPerEvolution} each evolution", Value = p.QueenVoracity, Max = CrittersGameEngine.QueenVoracityMax,
                        Color = MeterGold, Uses = AbilitiesMentioning(u, "Voracity") });
                    break;
                }
                case "platy_pope":
                    m.Add(new MeterSpec { Name = "Platy-Pope Level", When = "Alms at 5 Faith raises it and starts a Crusade", Value = p.PlatyPopeLevel, Max = 5, Color = MeterGold,
                        Levels = new[] { "Recruit places 1 Pilgrim.", "Recruit also places 1 Crusader; gain Crusade.", "Crusaders +1 Attack.",
                            "Recruit places 2 more Crusaders; Crucifixion (remove 1 Pilgrim for 1 Faith); Crusader moves go 2 tiles.",
                            "Conversion (2 Faith turns an enemy basic unit into a Pilgrim); Crusade removals score Authority.", "Once per turn, 5 Faith gives 1 Authority." } });
                    m.Add(new MeterSpec { Name = "Faith", When = "gained from Pilgrims, Holy Relics and Crusade wins", Value = p.PlatypusFaith, Max = 5, Color = MeterBlue, Pips = true,
                        Uses = AbilitiesMentioning(u, "Faith"),
                        Note = p.CrusadeActive || p.CrusadeTurnsRemaining > 0
                            ? $"Crusade: {(p.CrusadeActive ? "on this round" : "starts next turn")}, {p.CrusadeTurnsRemaining} more Crusade turn(s) to come."
                            : "Crusade: not active." });
                    break;
                case "blooming_briar":
                    m.Add(new MeterSpec { Name = "Thorns", When = "spent on her abilities", Value = u.Thorns, Max = 6, Color = MeterGreen, Pips = true,
                        Marks = new List<(int, string)> { (0, "Frenzied Bloom") },
                        Uses = AbilitiesMentioning(u, "Thorn", "Frenzied"),
                        Note = u.Thorns == 0 ? "<b>Frenzied Bloom now:</b> +3 Attack and 2 HP of damage bypass." : "At 0 Thorns she goes into Frenzied Bloom: +3 Attack and 2 HP of damage bypass." });
                    break;
                case "necromouser":
                    m.Add(new MeterSpec { Name = "Cauldron", When = "each unit removed near the Necromouser adds 1 Dead", Value = p.NecromouserCauldronDeadCount, Max = Mathf.Max(8, p.NecromouserCauldronDeadCount), Color = MeterViolet,
                        Uses = AbilitiesMentioning(u, "Dead", "Cauldron") });
                    break;
                case "cockatrice":
                {
                    var gz = p.Gizzard.Select(x => (GemType)x).ToList();
                    m.Add(new MeterSpec { Name = "Gizzard", When = "each shiny the Cockatrice eats goes in (4 gems at most)", Value = gz.Count, Max = 4, Color = MeterGold, Pips = true,
                        Note = gz.Count == 0 ? "Empty." : "Holding: " + string.Join(", ", gz.Select(g => $"{CrittersGameEngine.GemName(g)} ({GizzardBonus(g)})")) + ".",
                        Uses = AbilitiesMentioning(u, "Gizzard", "gem") });
                    break;
                }
            }
            if (u.HiredFromSeat >= 0)
                m.Add(new MeterSpec { Name = "Contract", When = $"counts down at the end of each of {p.DisplayName}'s turns", Value = Mathf.Max(0, u.HireTurnsLeft), Max = Mathf.Max(2, u.HireTurnsLeft),
                    Color = MeterGold, Pips = true,
                    Note = $"{u.HireTurnsLeft} turn{(u.HireTurnsLeft == 1 ? "" : "s")} left. At 0 it goes home to the Shrewd Negotiators (Fine Print). Extended Contract adds 2." });
            return m;
        }

        /// <summary>The meter's level text for a level, or null.</summary>
        static string LevelText(MeterSpec m, int level)
        {
            if (m.Levels == null) return null;
            int i = level - m.Min;
            return i >= 0 && i < m.Levels.Length ? m.Levels[i] : null;
        }

        /// <summary>Builds one meter block into a vertical layout; full shows every level's effect, otherwise only now and next.</summary>
        void BuildMeterBlock(Transform list, MeterSpec m, bool full)
        {
            var block = new GameObject("Meter_" + m.Name, typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            block.transform.SetParent(list, false);
            var bimg = block.GetComponent<Image>(); bimg.sprite = Kit("kit_slab", 28f); bimg.type = Image.Type.Sliced; bimg.pixelsPerUnitMultiplier = 1.8f; bimg.raycastTarget = false;
            var vl = block.GetComponent<VerticalLayoutGroup>(); vl.padding = new RectOffset(14, 14, 10, 12); vl.spacing = 6f;
            vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;

            // title line: name, how it moves, and the value
            var head = Row(block.transform, 28f);
            var nm = CreateText(head, "Name", $"<b>{m.Name}</b>", 17, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(0.45f, 1f), Vector2.zero, Vector2.zero, RuinTheme.Bronze);
            nm.font = RuinTheme.Heading; nm.raycastTarget = false;
            var val = CreateText(head, "Val", m.Levels != null ? $"Level {m.Value}" : $"{m.Value} / {m.Max}", 16, TextAnchor.MiddleRight, new Vector2(0.70f, 0f), Vector2.one, Vector2.zero, Vector2.zero, RuinTheme.Cream);
            val.font = RuinTheme.Bold; val.raycastTarget = false;
            if (!string.IsNullOrEmpty(m.When))
            {
                var w = CreateText(head, "When", m.When, 12, TextAnchor.MiddleLeft, new Vector2(0.30f, 0f), new Vector2(0.72f, 1f), Vector2.zero, Vector2.zero, RuinTheme.Muted);
                w.raycastTarget = false; w.resizeTextMinSize = 9;
            }

            // the gauge
            if (m.Levels != null)
            {
                // a ladder: one step per level, filled up to the current one
                var steps = Row(block.transform, 34f);
                var hl = steps.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 4f; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
                for (int lv = m.Min; lv <= m.Max; lv++)
                {
                    bool now = lv == m.Value, reached = lv <= m.Value;
                    var st = new GameObject("Step" + lv, typeof(RectTransform), typeof(Image));
                    st.transform.SetParent(steps, false);
                    var si = st.GetComponent<Image>(); si.sprite = Kit(reached ? "kit_meter_fill" : "kit_meter_track", 13f); si.type = Image.Type.Sliced; si.pixelsPerUnitMultiplier = 1.2f; si.raycastTarget = false;
                    si.color = reached ? (now ? m.Color : Color.Lerp(m.Color, Color.black, 0.35f)) : Color.white;
                    var t = CreateText(st.transform, "Lv", $"Lv {lv}", 13, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, reached ? new Color(0.1f, 0.07f, 0.04f) : RuinTheme.Muted);
                    t.font = RuinTheme.Bold; t.raycastTarget = false;
                    if (now) { var ol = st.AddComponent<Outline>(); ol.effectColor = Color.white; ol.effectDistance = new Vector2(2f, -2f); }
                }
                if (full)
                {
                    for (int lv = m.Min; lv <= m.Max; lv++)
                    {
                        bool now = lv == m.Value;
                        string txt = LevelText(m, lv);
                        var line = Row(block.transform, 0f);
                        var le = line.GetComponent<LayoutElement>(); le.minHeight = 24f;
                        if (now) { var li = line.gameObject.AddComponent<Image>(); li.sprite = Kit("kit_plate", 26f); li.type = Image.Type.Sliced; li.pixelsPerUnitMultiplier = 2.4f; li.raycastTarget = false; }
                        var lt = CreateText(line, "T", $"<b>Lv {lv}</b>  {txt}" + (now ? "  <b>(now)</b>" : ""), 13, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(10f, 2f), new Vector2(-10f, -2f),
                            now ? InkText : (lv < m.Value ? RuinTheme.Muted : RuinTheme.Cream));
                        lt.raycastTarget = false; lt.resizeTextForBestFit = false; lt.horizontalOverflow = HorizontalWrapMode.Wrap;
                        le.preferredHeight = Mathf.Max(24f, PreferredHeight(lt, 0.80f) + 8f);
                    }
                }
                else
                {
                    string now = LevelText(m, m.Value), next = m.Value < m.Max ? LevelText(m, m.Value + 1) : null;
                    AddLine(block.transform, $"<b>Now:</b> {now}" + (next != null ? $"\n<color=#B9AE92><b>Next (Lv {m.Value + 1}):</b> {next}</color>" : ""), RuinTheme.Cream, 13);
                }
            }
            else
            {
                var bar = Row(block.transform, m.Marks != null && m.Marks.Count > 0 && !m.Pips ? 50f : 26f);
                if (m.Pips) KitPips(bar, "Pips", m.Value, m.Max, m.Color, Vector2.zero, Vector2.one);
                else KitMeter(bar, "Bar", m.Value, m.Max, m.Color, Vector2.zero, Vector2.one, m.Marks, "");
            }
            if (!string.IsNullOrEmpty(m.Note)) AddLine(block.transform, m.Note, RuinTheme.Cream, 13);
            if (m.Uses != null && m.Uses.Count > 0)
            {
                if (full) AddLine(block.transform, "<color=#E2C27E><b>What uses it</b></color>\n" + string.Join("\n", m.Uses.Select(x => " • " + x)), RuinTheme.Cream, 13);
                else AddLine(block.transform, "<color=#B9AE92>Used by: " + string.Join(", ", _engineAbilityNames(m.Uses)) + "</color>", RuinTheme.Cream, 12);
            }
            // the block's height is the sum of its rows
            float h = vl.padding.top + vl.padding.bottom;
            int rows = 0;
            foreach (Transform c in block.transform) { var le2 = c.GetComponent<LayoutElement>(); if (le2 != null) { h += le2.preferredHeight; rows++; } }
            h += vl.spacing * Mathf.Max(0, rows - 1);
            block.GetComponent<LayoutElement>().preferredHeight = h;
        }

        static IEnumerable<string> _engineAbilityNames(List<string> uses) =>
            uses.Select(x => { int a = x.IndexOf("<b>"), b = x.IndexOf("</b>"); return a >= 0 && b > a ? x.Substring(a + 3, b - a - 3) : x; });

        RectTransform Row(Transform parent, float height)
        {
            var go = new GameObject("Row", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = height;
            return go.GetComponent<RectTransform>();
        }

        void AddLine(Transform parent, string text, Color color, int size)
        {
            var row = Row(parent, 0f);
            var t = CreateText(row, "T", text, size, TextAnchor.UpperLeft, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, color);
            t.raycastTarget = false; t.resizeTextForBestFit = false; t.horizontalOverflow = HorizontalWrapMode.Wrap;
            row.GetComponent<LayoutElement>().preferredHeight = PreferredHeight(t, 0.92f) + 4f;
        }

        /// <summary>A text's height when wrapped at a share of the meter block's width (the layout hasn't run yet, so the
        /// width comes from the panel the block sits in).</summary>
        float PreferredHeight(Text t, float share)
        {
            float width = _meterListWidth * share;
            var settings = t.GetGenerationSettings(new Vector2(width, 0f));
            settings.generateOutOfBounds = true; settings.verticalOverflow = VerticalWrapMode.Overflow; settings.resizeTextForBestFit = false;
            return t.cachedTextGeneratorForLayout.GetPreferredHeight(t.text, settings) / Mathf.Max(0.01f, t.pixelsPerUnit);
        }

        float _meterListWidth = 600f;

        // ---------------- the small meter strip over the hover box ----------------
        GameObject _meterHover;
        UnitInstance _meterHoverUnit;
        string _meterHoverKey;

        /// <summary>Shows the hovered unit's meters (now and next level) just above the hover box, or hides it.</summary>
        void RefreshMeterHover(UnitInstance u)
        {
            var meters = u != null ? UnitMeters(u) : null;
            if (meters == null || meters.Count == 0 || _tooltipRoot == null || !_tooltipRoot.activeSelf)
            {
                if (_meterHover != null) Destroy(_meterHover);
                _meterHover = null; _meterHoverUnit = null; _meterHoverKey = null;
                return;
            }
            string key = u.InstanceId + "|" + string.Join(",", meters.Select(x => x.Value));
            if (_meterHover != null && _meterHoverKey == key) { PlaceMeterHover(); return; }
            if (_meterHover != null) Destroy(_meterHover);
            _meterHoverUnit = u; _meterHoverKey = key;
            var rt = KitRect(_canvas.transform, "MeterHover", new Vector2(0.215f, 0.27f), new Vector2(0.60f, 0.27f));
            _meterHover = rt.gameObject;
            var list = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            list.spacing = 6f; list.childControlWidth = true; list.childControlHeight = true; list.childForceExpandWidth = true; list.childForceExpandHeight = false;
            list.childAlignment = TextAnchor.LowerCenter;
            _meterListWidth = Screen.width * 0.385f / Mathf.Max(0.01f, _canvas.scaleFactor) - 28f;
            float total = 0f;
            foreach (var m in meters) BuildMeterBlock(rt, m, false);
            foreach (Transform c in rt) total += c.GetComponent<LayoutElement>().preferredHeight + list.spacing;
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(0f, total);
            PlaceMeterHover();
        }

        void PlaceMeterHover()
        {
            if (_meterHover == null || _tooltipRoot == null) return;
            var trt = (RectTransform)_tooltipRoot.transform;
            var rt = (RectTransform)_meterHover.transform;
            rt.anchorMin = new Vector2(trt.anchorMin.x, trt.anchorMin.y); rt.anchorMax = new Vector2(trt.anchorMax.x, trt.anchorMin.y);
            rt.anchoredPosition = new Vector2(0f, trt.sizeDelta.y + 6f);
            _meterHover.transform.SetAsLastSibling();
        }

        /// <summary>The full-details window's left column (name, owner, stat chips, contract and status chips) and the
        /// drawn meters at the top of its right column.</summary>
        void FillPieceDetails(PieceRef piece)
        {
            if (_pieceHeadRoot == null || _pieceContent == null) return;
            foreach (Transform c in _pieceHeadRoot) Destroy(c.gameObject);
            foreach (Transform c in _pieceContent) if (c != _pieceModalText.transform) Destroy(c.gameObject);
            string name = "", sub = "", kind = "";
            UnitInstance u = piece.Kind == PieceKind.Unit ? piece.Unit : null;
            if (u != null)
            {
                name = u.Definition.Name; sub = OwnerLabel(u.OwnerPlayerIndex);
                kind = u.Definition.IsSpecialUnit ? "Special unit" : "Basic unit";
            }
            else if (piece.Kind == PieceKind.Building && piece.Building != null)
            {
                name = SplitWords(piece.Building.Type.ToString()); sub = OwnerLabel(piece.Building.OwnerPlayerIndex); kind = "Building";
            }
            else if (piece.Token != null) { name = SplitWords(piece.Token.Type.ToString()); kind = "Token"; }
            else name = "Piece";
            var nm = CreateText(_pieceHeadRoot, "Name", name, 26, TextAnchor.UpperLeft, new Vector2(0f, 0.84f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, RuinTheme.Cream);
            nm.font = RuinTheme.Display; nm.raycastTarget = false;
            var ow = CreateText(_pieceHeadRoot, "Owner", sub + (kind != "" ? (sub != "" ? "  |  " : "") + kind : "") + $"  |  tile {piece.Coord}", 13, TextAnchor.UpperLeft,
                new Vector2(0f, 0.72f), new Vector2(1f, 0.84f), Vector2.zero, Vector2.zero, RuinTheme.Muted);
            ow.raycastTarget = false;
            if (u != null)
            {
                var def = u.Definition;
                int atk = _engine.DisplayAttack(u), dfn = _engine.DisplayDefense(u);
                string An(int now, int b) => now == b ? null : (now > b ? $" +{now - b}" : $" {now - b}");
                KitStatRow(_pieceHeadRoot, atk, dfn, u.CurrentHP, new Vector2(0f, 0.57f), new Vector2(1f, 0.69f), An(atk, def.BaseAttack), An(dfn, def.BaseDefense));
                CreateText(_pieceHeadRoot, "HpNote", $"HP {u.CurrentHP} of {u.MaxHP}" + (u.MaxHP != def.BaseMaxHP ? $" (base {def.BaseMaxHP})" : "") + $"   |   base {def.BaseAttack}/{def.BaseDefense}/{def.BaseMaxHP}" +
                    (_engine.AllAtOnce ? $"   |   energy {_engine.EnergyLeft(u)}/{CrittersGameEngine.EnergyOf(def)}" : ""),
                    12, TextAnchor.UpperLeft, new Vector2(0f, 0.49f), new Vector2(1f, 0.56f), Vector2.zero, Vector2.zero, RuinTheme.Muted).raycastTarget = false;
                // status chips: the contract first, so its countdown is the first thing read
                var chips = new List<(string icon, string text, Color col)>();
                if (u.HiredFromSeat >= 0) chips.Add(("hourglass", $"Contract: {u.HireTurnsLeft} turn{(u.HireTurnsLeft == 1 ? "" : "s")} left", Palette.AuthorityGold));
                if (u.Contracted) chips.Add(("hourglass", "Contracted: no time limit", new Color(0.66f, 0.51f, 0.37f)));
                if (u.Bounty) chips.Add(("coin", "Bounty on it", Palette.AuthorityGold));
                if (u.WeakPoint) chips.Add(("bolt", "Weak Point", AttackRed));
                if (u.Veteran) chips.Add(("sword", "Veteran", Palette.AuthorityGold));
                if (u.Poison > 0) chips.Add(("bolt", $"{u.Poison} poison", MeterGreen));
                if (u.TrapLeafTurnsRemaining > 0 || u.CannotMoveThisTurn) chips.Add(("boot", "Can't move this turn", DefenseBlue));
                for (int i = 0; i < chips.Count && i < 6; i++)
                {
                    float y1 = 0.47f - i * 0.078f, y0 = y1 - 0.068f;
                    var chip = KitChip(_pieceHeadRoot, chips[i].icon, chips[i].text, chips[i].col, new Vector2(0f, y0), new Vector2(1f, y1));
                    var vt = chip.Find("Value")?.GetComponent<Text>(); if (vt != null) { SetFontSize(vt, 12); vt.alignment = TextAnchor.MiddleLeft; }
                }
                // the meters, drawn, above the text
                var meters = UnitMeters(u);
                if (meters.Count > 0)
                {
                    _meterListWidth = Screen.width * 0.76f * 0.675f / Mathf.Max(0.01f, _canvas.scaleFactor) - 64f;
                    var head = new GameObject("MetersHead", typeof(RectTransform), typeof(LayoutElement));
                    head.transform.SetParent(_pieceContent, false);
                    head.GetComponent<LayoutElement>().preferredHeight = 30f;
                    var ht = CreateText(head.transform, "T", "Meters", 20, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, RuinTheme.Bronze);
                    ht.font = RuinTheme.Heading; ht.raycastTarget = false;
                    foreach (var m in meters) BuildMeterBlock(_pieceContent, m, true);
                    var rest = new GameObject("RestHead", typeof(RectTransform), typeof(LayoutElement));
                    rest.transform.SetParent(_pieceContent, false);
                    rest.GetComponent<LayoutElement>().preferredHeight = 30f;
                    var rt2 = CreateText(rest.transform, "T", "Everything about it", 20, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, RuinTheme.Bronze);
                    rt2.font = RuinTheme.Heading; rt2.raycastTarget = false;
                }
            }
            _pieceModalText.transform.SetAsLastSibling();
            if (_pieceScroll != null) _pieceScroll.verticalNormalizedPosition = 1f;
        }
    }
}
