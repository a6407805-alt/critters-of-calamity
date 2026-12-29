using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CrittersOfCalamity.Model;
using CrittersOfCalamity.Engine;

namespace CrittersOfCalamity.Visuals
{
    /// <summary>
    /// Ability and summoning animations (every faction):
    ///  - when a faction ability is used, the units that use it turn and cast (the rigged "Cast" clip), and an effect
    ///    made for that ability plays on the board (fire bolts, thorn volleys, miasma, ice, holy light, hellfire...),
    ///  - when a special unit is summoned, its own summoning effect plays and the unit rises out of the ground.
    /// Effects are built from a few simple timed pieces (bursts, rising motes, rings, pillars, bolts, spirals, falling
    /// shards and sprouting spikes) in the same chunky primitive style as the rest of the board. Everything is visual
    /// only and runs on BoardAnim's speed setting (off when animations are off).
    /// </summary>
    public partial class Tabletop3DBoardRenderer
    {
        // ------------------------------------------------------------------ hooks
        private void OnAbilityAnim(int seat, string id, HexCoord a, HexCoord b)
        {
            if (!BoardAnim.Enabled || _engine == null || id == null) return;
            if (seat < 0 || seat >= _engine.Players.Count) return;
            var p = _engine.Players[seat];
            if (p.Faction == null) return;
            StartCoroutine(AbilitySequence(seat, id, a, b));
        }

        private IEnumerator AbilitySequence(int seat, string id, HexCoord a, HexCoord b)
        {
            yield return null;   // after the board has been redrawn with the ability's result
            float waited = 0f;
            while (HoldRemovals() && waited < 8f) { waited += Time.deltaTime; yield return null; }
            if (id == "capy_forage") { ForageFx(seat); yield break; }
            if (id == "quarry") { yield return QuarrySequence(seat, a); yield break; }
            var ctx = MakeCtx(seat, id, a, b);
            // the units using it turn toward the target and cast
            int i = 0;
            var who = CasterUnitsFor(id);
            foreach (var m in UnitMotionsOn(ctx.CasterTile).Where(m => OwnerOf(m) == seat && (who == null || who.Contains(UnitIdOf(m)))).Take(4))
            {
                Vector3 dir = ctx.HasA && !ctx.A.Equals(ctx.CasterTile) ? TileTop(ctx.A) - m.Home : Vector3.zero;
                m.Cast(dir, 0.06f * i++);
            }
            PlayAbilityFx(ctx);
        }

        /// <summary>Quarry: the player's units on the ruin hack at it three times, and stone chips fly with each strike.</summary>
        private IEnumerator QuarrySequence(int seat, HexCoord at)
        {
            if (!_engine.Board.ContainsKey(at)) yield break;
            var miners = UnitMotionsOn(at).Where(m => OwnerOf(m) == seat).Take(4).ToList();
            var top = TileTop(at);
            for (int strike = 0; strike < 3; strike++)
            {
                int i = 0;
                foreach (var m in miners) if (m != null) m.Cast(top - m.Home, 0.05f * i++);   // a miner can be removed mid-swing
                Fx(Burst(top + Vector3.up * 0.15f * K, Palette.RuinStoneLight, 8, 0.45f, 0.35f, 0.5f, 0.05f, cube: true), 0.18f);
                Fx(Ring(top, Palette.RuinStoneDark, 0.6f, 0.35f), 0.18f);
                for (float w = 0f; w < 0.5f; w += Time.deltaTime) yield return null;
            }
            Fx(Rise(top, Palette.RuinStoneLight, 5, 0.4f, 0.7f, 0.06f), 0.1f);
        }

        private class FxCtx
        {
            public int Seat;
            public string Id;
            public HexCoord A, B, CasterTile;
            public bool HasA, HasB;
            public Color Own;
            public Vector3 Caster => _r.TileTop(CasterTile) + Vector3.up * 0.35f * _r.K;
            public Vector3 At => _r.TileTop(HasA ? A : CasterTile);
            public Vector3 At2 => _r.TileTop(HasB ? B : (HasA ? A : CasterTile));
            public Tabletop3DBoardRenderer _r;
        }

        private FxCtx MakeCtx(int seat, string id, HexCoord a, HexCoord b)
        {
            var p = _engine.Players[seat];
            var ab = _engine.GetFactionAbilities(p).FirstOrDefault(x => x.Id == id);
            bool noTarget = ab != null ? ab.Target == AbilityTarget.None : a.Equals(default(HexCoord));
            bool hasA = !noTarget && _engine.Board.ContainsKey(a);
            bool hasB = hasA && (ab == null || ab.Target == AbilityTarget.TwoTiles) && _engine.Board.ContainsKey(b) && !b.Equals(a);
            var ctx = new FxCtx { Seat = seat, Id = id, A = a, B = b, HasA = hasA, HasB = hasB, Own = p.Faction.UiColor, _r = this };
            ctx.CasterTile = FindCaster(seat, hasA ? a : (HexCoord?)null, id);
            return ctx;
        }

        /// <summary>The units that perform each ability, so its animation plays on them (the Riverkeeper's gear on the
        /// Riverkeeper, the Trader's Dredge on the Trader, a Volley on the Archers...). Null: no particular unit.</summary>
        private static string[] CasterUnitsFor(string id)
        {
            if (id.StartsWith("forge:")) return new[] { "curly_tail" };
            if (id.StartsWith("potion:")) return new[] { "toad_alchemist" };
            switch (id)
            {
                case "rk_deluge": case "rk_gracious_host": case "rk_retribution": case "riverkeeper_pact": case "riverkeeper_rejuvenate": return new[] { "riverkeeper" };
                case "dredge": case "peddling": return new[] { "capybara_trader" };
                case "capy_forage": return new[] { "capybara" };
                case "taiko_drum": case "belly_drums": return new[] { "band_of_troublemakers" };
                case "scampering": case "switcheroo": return new[] { "tanuki", "band_of_troublemakers" };
                case "oh_shiny": case "gizzard": case "gizzard_digest": case "pass_shiny": return new[] { "cockatrice" };
                case "croak": return new[] { "toad_alchemist" };
                case "taunt": case "war_axe_battle": return new[] { "curly_tail" };
                case "loyalty": return new[] { "warband" };
                case "volley": return new[] { "archer" };
                case "siege": return new[] { "bombard" };
                case "return_kaiser": return new[] { "kaiser_rolls" };
                case "pyromancy": case "flameweaver": case "oil_spill": return new[] { "pyromaniac" };
                case "firestarter": case "unquenchable": return new[] { "squirrel", "pyromaniac" };
                case "alms": case "indulgences": case "faith_authority": return new[] { "platy_pope" };
                case "crucifixion": return new[] { "pilgrim" };
                case "convert": return new[] { "crusader" };
                case "ensnare": case "evolve": case "hinges_egg": case "law_of_nature": case "scaphism": case "verdant_voracity": return new[] { "carnivorous_queen" };
                case "deep_sea_fishing": case "cascade": return new[] { "emperor_penguin" };
                case "slide": return new[] { "penguin" };
                case "abduction": return new[] { "mole_and_shrew", "mole" };
                case "bounty": return new[] { "mole_and_shrew", "shrew" };
                case "sapper": return new[] { "sapper" };
                case "barrage": case "barrage_clear": case "bloom": case "lashing": case "propagation": case "consume_thicket": case "sun_eater": return new[] { "blooming_briar" };
                case "necrosis": case "arise": case "bad_news": return new[] { "necromouser" };
                case "gluttony": case "rabbit_hill": return new[] { "king_of_the_millions", "millions" };
                case "sparagmos": return new[] { "goat" };
                case "royal_decree": case "onslaught": case "bargain": case "all_turns_to_gold": return new[] { "faust", "the_midian", "serpentine_sovereign", "lord_of_war", "horned_beast" };
            }
            return null;
        }

        /// <summary>Where the ability comes from: the player's special unit nearest the target (the Briar, the Pyromaniac,
        /// a demon...), else their units on the target tile, else their unit nearest to it.</summary>
        private HexCoord FindCaster(int seat, HexCoord? target, string id = null)
        {
            var mine = _engine.Board.Values.Where(t => t.Units.Any(u => u.OwnerPlayerIndex == seat)).ToList();
            if (mine.Count == 0) return target ?? default(HexCoord);
            Func<HexTileState, int> dist = t => target.HasValue ? HexCoord.Distance(t.Coord, target.Value) : 0;
            var who = id != null ? CasterUnitsFor(id) : null;
            if (who != null)
            {
                var own = mine.Where(t => t.Units.Any(u => u.OwnerPlayerIndex == seat && who.Contains(u.Definition.Id))).OrderBy(dist).FirstOrDefault();
                if (own != null) return own.Coord;
            }
            var special = mine.Where(t => t.Units.Any(u => u.OwnerPlayerIndex == seat && u.Definition.IsSpecialUnit))
                              .OrderBy(dist).FirstOrDefault();
            if (special != null && (!target.HasValue || dist(special) <= 4)) return special.Coord;
            if (target.HasValue && mine.Any(t => t.Coord.Equals(target.Value))) return target.Value;
            return mine.OrderBy(dist).First().Coord;
        }

        // ------------------------------------------------------------------ the recipes, one per ability
        private void PlayAbilityFx(FxCtx c)
        {
            Color own = c.Own;
            Color fire = Palette.FireGround, ember = Palette.EmberYellow, holy = Palette.HolyWhite, gold = Palette.AuthorityGold;
            Color purple = Palette.MiasmaTile, mist = Palette.MiasmaMist, bone = Palette.BoneWhite, ice = Palette.IceBlue, snow = Palette.SnowWhite;
            Color leaf = Palette.LilyPad, thorn = Palette.LeafRust, wood = Palette.WoodPlank, stone = Palette.RuinStoneLight, hell = new Color(0.49f, 0.12f, 0.13f);
            Color pink = new Color(1f, 0.30f, 0.46f), silk = Palette.SilkWhite, water = Palette.RiverTile, ink = Palette.InkAccent;
            string id = c.Id;
            if (id.StartsWith("forge:"))   { Fx(Work(c.CasterTile)); Fx(Burst(c.Caster, ember, 10, 0.5f, 0.5f, 0.6f, 0.05f), 0.15f); Fx(Pillar(c.Caster, gold, 0.5f, 0.8f, 0.10f), 0.45f); return; }
            if (id.StartsWith("equip:"))   { Fx(Throw(c.At + Vector3.up * 1.1f * K, c.At + Vector3.up * 0.35f * K, 0.1f, 0.4f, r => Prop(r, PrimitiveType.Cube, Vector3.zero, new Vector3(0.10f, 0.16f, 0.04f) * K, Vector3.zero, Palette.RuinStoneLight, 0.85f), 360f)); Fx(Glint(c.At + Vector3.up * 0.4f * K, gold, 0.5f, 0.45f), 0.4f); Fx(Ring(c.At, gold, 0.6f, 0.5f), 0.4f); return; }
            if (id.StartsWith("summon:"))  { var g = TileTop(c.CasterTile); Fx(Crack(g, purple, 7, 0.55f, 1.4f)); Fx(Hand(g, bone, 0.9f, 1.2f), 0.15f); Fx(Rise(g, mist, 8, 0.7f, 1.1f, 0.09f), 0.4f); Fx(Pillar(g, purple, 0.9f, 0.8f, 0.12f), 0.7f); return; }   // the raised unit also gets its own rising-in
            if (id.StartsWith("tg_"))      { TradedGoodFx(c); return; }
            Color venom = new Color(0.55f, 0.85f, 0.20f), potion = new Color(0.69f, 0.44f, 1f), toadstool = new Color(0.76f, 0.15f, 0.18f);
            if (id.StartsWith("potion:"))
            {
                // a flask arcs from the Apothecaries to the target and bursts in the potion's color
                Color pc = id.EndsWith("venom") ? venom : id.EndsWith("antidote") ? water : id.EndsWith("vigor") ? Palette.CarrotOrange : Palette.LilyPad;
                Fx(Bolt(c.Caster, c.At, potion, 1.0f, 0.55f, 0.08f, capsule: true));
                Fx(Burst(c.At, pc, 12, 0.5f, 0.5f, 0.6f, 0.05f), 0.55f);
                Fx(id.EndsWith("venom") ? Rise(c.At, venom, 6, 0.5f, 0.8f, 0.07f) : Sparkle(c.At, pc), 0.6f);
                return;
            }
            switch (id)
            {
                // ---- Curly Tail's Warband
                case "supply_line":   Fx(Drop(c.At, wood, 5, 0.6f, 0.07f, true)); Fx(Ring(c.At, wood, 0.7f, 0.6f), 0.5f); break;
                case "taunt":         Fx(Ring(c.Caster, own, 1.2f, 0.7f)); Fx(Ring(c.Caster, gold, 1.0f, 0.7f), 0.25f); Fx(Bolt(c.Caster, c.At, Palette.TrapLeafRed, 0.3f, 0.45f, 0.06f), 0.2f); break;
                case "war_axe_battle":Fx(Flash(c.Caster, gold, 0.9f, 0.4f)); Fx(Burst(c.Caster, gold, 8, 0.5f, 0.3f, 0.5f, 0.05f), 0.1f); break;
                // ---- Horde of Millions
                case "gluttony":      Fx(Bolt(c.Caster, c.At, Palette.CarrotOrange, 0.6f, 0.55f, 0.08f, capsule: true)); Fx(Burst(c.At, Palette.CarrotOrange, 7, 0.4f, 0.3f, 0.5f, 0.05f), 0.55f); break;
                case "rabbit_hill":   Fx(Sprout(c.At, Palette.CharredGround, 4, 0.25f, 0.6f, true)); Fx(Burst(c.At, Palette.BoneWhite, 10, 0.5f, 0.4f, 0.6f, 0.06f), 0.3f); break;
                case "summon_king":   Fx(Spiral(c.At, gold, 8, 0.35f, 0.8f, 0.9f)); break;
                // ---- Platypus Papacy
                case "alms":          for (int k = 0; k < 5; k++) Fx(Throw(c.Caster + Jitter(k) * 1.6f + Vector3.up * 0.2f * K, c.Caster - Vector3.up * 0.2f * K, 0.45f, 0.45f, r => MakeCoin(r, 0.08f)), 0.1f * k); Fx(Pillar(TileTop(c.CasterTile), holy, 0.9f, 0.8f, 0.1f), 0.6f); Fx(Glint(c.Caster + Vector3.up * 0.3f * K, holy, 0.5f, 0.5f), 0.7f); break;
                case "indulgences":   Fx(Burst(c.Caster, Palette.ParchmentMap, 6, 0.4f, 0.7f, 0.8f, 0.07f, cube: true)); Fx(Rise(c.Caster, gold, 5, 0.8f, 0.9f, 0.05f), 0.2f); break;
                case "holy_relic":    Fx(Pillar(c.At, holy, 1.4f, 1.0f, 0.18f)); Fx(Ring(c.At, gold, 0.9f, 0.7f), 0.3f); break;
                case "crucifixion":   Fx(Pillar(c.At, holy, 1.6f, 1.0f, 0.14f)); Fx(Rise(c.At, gold, 8, 1.0f, 1.0f, 0.05f), 0.3f); break;
                case "convert":       Fx(Bolt(c.Caster, c.At, holy, 0.4f, 0.6f, 0.08f)); Fx(Ring(c.At, holy, 0.8f, 0.6f), 0.6f); Fx(Sparkle(c.At, gold), 0.65f); break;
                case "faith_authority":Fx(Spiral(c.Caster, gold, 10, 0.4f, 1.1f, 1.0f)); Fx(Flash(c.Caster, holy, 0.8f, 0.4f), 0.9f); break;
                // ---- Trouble Making Tanukis
                case "scampering":    Fx(Burst(c.At, Palette.FallenLeafTile, 12, 0.7f, 0.5f, 0.7f, 0.06f, leafy: true)); Fx(Rise(c.At, Palette.RuinStoneLight, 5, 0.4f, 0.6f, 0.07f), 0.1f); break;
                case "switcheroo":    Fx(Burst(c.At, Palette.FallenLeafTile, 10, 0.6f, 0.5f, 0.6f, 0.06f, leafy: true)); if (c.HasB) Fx(Burst(c.At2, Palette.FallenLeafTile, 10, 0.6f, 0.5f, 0.6f, 0.06f, leafy: true), 0.15f); break;
                case "belly_drums":   for (int k = 0; k < 4; k++) Fx(Shockwave(c.HasA ? c.A : c.CasterTile, Palette.TableOak, 0.9f, 0.35f, 0.07f), 0.28f * k); Fx(Burst(c.At, Palette.FallenLeafTile, 8, 0.6f, 0.3f, 0.5f, 0.05f, leafy: true), 0.9f); break;
                case "summon_band":   Fx(Rise(c.At, Palette.RuinStoneLight, 8, 0.6f, 0.8f, 0.09f)); break;
                case "taiko_drum":    for (int k = 0; k < 3; k++) { Fx(Shockwave(c.CasterTile, Palette.TableOak, 1.1f, 0.4f), 0.32f * k); Fx(Cone(c.Caster, c.At, Palette.EmberYellow, 1, 1.5f, 0.5f), 0.32f * k); } break;
                case "loyalty":       Fx(Banner(c.At, own, 1.4f)); Fx(Shockwave(c.HasA ? c.A : c.CasterTile, own, 0.9f, 0.6f, 0.05f), 0.3f); Fx(Glint(c.At + Vector3.up * 0.9f * K, gold, 0.4f, 0.4f), 0.45f); break;
                case "compost":       Fx(Burst(c.Caster, new Color(0.45f, 0.32f, 0.20f), 10, 0.5f, 0.4f, 0.6f, 0.06f)); Fx(Sprout(c.Caster, new Color(0.76f, 0.15f, 0.18f), 3, 0.15f, 0.5f, false), 0.3f); break;
                case "bounty":        Fx(Poster(c.At, Palette.TrapLeafRed, 1.5f)); for (int k = 0; k < 4; k++) Fx(Throw(c.At + Vector3.up * 1.0f * K + Jitter(k), c.At + Jitter(k + 2) * 0.5f, 0.05f, 0.35f, r => MakeCoin(r, 0.09f)), 0.4f + 0.1f * k); break;
                case "sapper":        Fx(Mound(TileTop(c.CasterTile), Palette.CharredGround, 0.4f, 0.6f)); Fx(Trail(TileTop(c.CasterTile), c.At, Palette.CharredGround, 0.6f), 0.3f); Fx(Crack(c.At, Palette.InkAccent, 8, 0.6f, 1.2f), 0.8f); Fx(Burst(c.At, stone, 12, 0.6f, 0.6f, 0.6f, 0.06f, cube: true), 0.85f); Fx(Rise(c.At, Palette.CharredGround, 6, 0.6f, 0.9f, 0.09f), 0.9f); break;
                case "buy_stall":    Fx(Awning(TileTop(c.CasterTile), own, Palette.ParchmentMap, 1.2f)); for (int k = 0; k < 3; k++) Fx(Throw(c.Caster + Vector3.up * 0.8f * K + Jitter(k), c.Caster, 0.05f, 0.3f, r => MakeCoin(r, 0.08f)), 0.2f + 0.1f * k); break;
                // ---- Necromouser
                case "necrosis":      Fx(Burst(c.At, new Color(0.55f, 0.75f, 0.25f), 16, 1.0f, 0.5f, 0.7f, 0.09f)); Fx(Ring(c.At, purple, 1.5f, 0.6f)); Fx(Rise(c.At, mist, 8, 0.7f, 1.0f, 0.10f), 0.2f); break;
                case "arise":         Fx(Ring(c.At, purple, 0.7f, 0.6f)); Fx(Sprout(c.At, bone, 5, 0.25f, 0.7f, false)); Fx(Rise(c.At, mist, 6, 0.7f, 0.9f, 0.08f), 0.2f); break;
                case "bad_news":      Fx(Rise(c.At, mist, 10, 0.7f, 1.1f, 0.11f)); Fx(Ring(c.At, purple, 0.9f, 0.8f), 0.2f); break;
                // ---- Firestarting Squirrels
                case "craft_firestarter": Fx(Work(c.CasterTile)); Fx(Burst(c.Caster, ember, 10, 0.4f, 0.5f, 0.5f, 0.04f), 0.3f); break;
                case "firestarter":   Fx(Bolt(c.Caster, c.At, fire, 0.7f, 0.55f, 0.09f)); Fx(Pillar(c.At, fire, 0.9f, 0.8f, 0.20f), 0.55f); Fx(Burst(c.At, ember, 12, 0.6f, 0.7f, 0.7f, 0.06f), 0.55f); break;
                case "unquenchable":  Fx(Rise(c.At, ember, 8, 0.8f, 0.9f, 0.05f)); Fx(Flash(c.At, fire, 0.7f, 0.4f)); break;
                case "disruption":    Fx(Burst(c.Caster, fire, 12, 0.8f, 0.6f, 0.7f, 0.06f)); Fx(Rise(c.Caster, Palette.CharredGround, 6, 0.8f, 1.0f, 0.10f), 0.2f); break;
                case "flameweaver":   Fx(Bolt(c.At, c.At2, fire, 0.5f, 0.6f, 0.12f)); Fx(Pillar(c.At2, fire, 0.8f, 0.7f, 0.18f), 0.6f); break;
                case "pyromancy":     Fx(Spiral(c.Caster, fire, 10, 0.45f, 1.0f, 1.0f)); Fx(Burst(c.Caster, ember, 10, 0.6f, 0.6f, 0.6f, 0.05f), 0.8f); break;
                case "oil_spill":     Fx(Bolt(c.Caster, c.At, Palette.TarBlack, 0.4f, 0.5f, 0.08f)); Fx(Flash(c.At, Palette.TarBlack, 0.8f, 0.5f), 0.5f); Fx(Burst(c.At, Palette.TarBlack, 6, 0.4f, 0.2f, 0.4f, 0.05f), 0.5f); break;
                case "summon_pyromaniac": Fx(Burst(c.At, ember, 10, 0.6f, 0.6f, 0.6f, 0.05f)); break;
                case "extinguish":    Fx(Drop(c.At, water, 10, 0.7f, 0.05f, false)); Fx(Rise(c.At, snow, 8, 0.7f, 1.0f, 0.09f), 0.5f); break;
                // ---- Briared Flower
                case "barrage":       for (int k = 0; k < 4; k++) Fx(Bolt(c.Caster, c.At + Jitter(k), thorn, 0.9f, 0.55f, 0.05f, cone: true), 0.1f * k); Fx(Burst(c.At, leaf, 10, 0.5f, 0.3f, 0.5f, 0.05f), 0.65f); break;
                case "barrage_clear": for (int k = 0; k < 4; k++) Fx(Bolt(c.Caster, c.At + Jitter(k), thorn, 0.9f, 0.55f, 0.05f, cone: true), 0.1f * k); Fx(Burst(c.At, stone, 10, 0.6f, 0.4f, 0.6f, 0.07f, cube: true), 0.65f); break;
                case "consume_thicket": Fx(Burst(c.At, thorn, 10, 0.5f, 0.4f, 0.5f, 0.05f)); Fx(Bolt(c.At, c.Caster, leaf, 0.4f, 0.6f, 0.08f), 0.3f); Fx(Flash(c.Caster, leaf, 0.7f, 0.4f), 0.9f); break;
                case "sun_eater":     Fx(Pillar(c.At, ember, 1.8f, 1.0f, 0.16f)); Fx(Rise(c.At, ember, 6, 0.8f, 0.8f, 0.05f), 0.3f); Fx(Bolt(c.At, c.Caster, ember, 0.3f, 0.5f, 0.07f), 0.8f); break;
                case "bloom":         Fx(Unfurl(TileTop(c.CasterTile), pink, 10, 1.1f, 1.5f)); Fx(Burst(c.Caster, pink, 12, 0.9f, 0.5f, 0.8f, 0.06f, leafy: true), 0.9f); break;
                case "lashing":       Fx(Whip(c.Caster, c.At, leaf, 0.6f, thorn)); Fx(Burst(c.At, Palette.TrapLeafRed, 8, 0.4f, 0.3f, 0.4f, 0.05f), 0.28f); Fx(Slash(c.At, thorn, 0.4f, 0.5f), 0.28f); break;
                case "propagation":   for (int k = 0; k < 2; k++) Fx(Bolt(c.Caster, c.At + Jitter(k), wood, 0.8f, 0.6f, 0.05f), 0.15f * k); Fx(Sprout(c.At, leaf, 3, 0.2f, 0.5f, false), 0.7f); break;
                case "wither":        Fx(Burst(c.At, Palette.LeafRust, 12, 0.6f, 0.3f, 0.7f, 0.06f, leafy: true)); for (int k = 0; k < 2; k++) Fx(Bolt(c.At, c.At2 + Jitter(k), wood, 0.8f, 0.6f, 0.05f), 0.3f + 0.15f * k); break;
                case "half_bloom": case "bloom_forth": Fx(Burst(c.At, pink, 10, 0.6f, 0.5f, 0.6f, 0.06f, leafy: true)); break;
                // ---- Goat Cabal
                case "sparagmos":     Fx(Burst(c.At, hell, 12, 0.6f, 0.5f, 0.6f, 0.06f)); Fx(Rise(c.At, Palette.CharredGround, 6, 0.6f, 0.9f, 0.09f), 0.2f); break;
                case "invocation":    Fx(Ring(c.At, hell, 0.9f, 0.8f)); Fx(Sprout(c.At, ink, 5, 0.32f, 0.6f, false), 0.2f); Fx(Rise(c.At, ember, 5, 0.6f, 0.8f, 0.04f), 0.5f); break;
                case "canto_inferno": Fx(Ring(c.At, hell, 1.0f, 0.8f)); Fx(Pillar(c.At, fire, 1.6f, 1.0f, 0.2f), 0.2f); break;
                case "effigy":        Fx(Sprout(c.At, wood, 3, 0.15f, 0.5f, false)); Fx(Rise(c.At, Palette.CharredGround, 5, 0.6f, 0.8f, 0.08f), 0.3f); break;
                case "effigy_offering": Fx(Pillar(c.At, fire, 1.2f, 0.9f, 0.2f)); Fx(Rise(c.At, ember, 10, 1.0f, 1.0f, 0.05f), 0.2f); break;
                case "bargain":       Fx(Spiral(c.Caster, gold, 8, 0.4f, 0.8f, 0.9f)); Fx(Flash(c.Caster, hell, 0.6f, 0.4f), 0.8f); break;
                case "all_turns_to_gold": Fx(Rise(c.Caster, gold, 10, 0.9f, 1.0f, 0.06f, coin: true)); Fx(Flash(c.Caster, gold, 0.8f, 0.4f)); break;
                case "royal_decree":  Fx(Bolt(c.Caster, c.At, ink, 0.6f, 0.7f, 0.1f)); Fx(Flash(c.At, ink, 1.0f, 0.6f), 0.7f); Fx(Ring(c.At, hell, 1.0f, 0.6f), 0.7f); break;
                case "onslaught":     Fx(Ring(c.Caster, hell, 1.3f, 0.6f)); Fx(Ring(c.Caster, Palette.RuinStoneLight, 1.1f, 0.6f), 0.2f); Fx(Burst(c.Caster, hell, 8, 0.6f, 0.3f, 0.5f, 0.05f), 0.1f); break;
                // ---- Carnivorous Queen
                case "evolve":        Fx(Shell(TileTop(c.CasterTile), new Color(0.48f, 0.58f, 0.28f), own, 0.75f, 1.7f)); Fx(Burst(c.Caster, leaf, 10, 0.6f, 0.5f, 0.6f, 0.06f, leafy: true), 1.2f); break;
                case "swarm": case "swarm_eggs": Fx(Burst(c.At, silk, 10, 0.5f, 0.4f, 0.5f, 0.06f)); Fx(Sprout(c.At, leaf, 3, 0.2f, 0.4f, true), 0.2f); break;
                case "ensnare":       Fx(Whip(c.Caster, c.At, silk, 0.55f)); Fx(Wrap(c.At, silk, 0.6f, 1.3f), 0.35f); break;
                case "verdant_voracity": Fx(Sprout(c.At, leaf, 6, 0.32f, 0.7f, false)); Fx(Burst(c.At, own, 6, 0.4f, 0.3f, 0.5f, 0.05f), 0.4f); break;
                case "law_of_nature": Fx(Shadow(TileTop(c.CasterTile) + new Vector3(-1.2f, 0f, 0.6f) * K, TileTop(c.CasterTile) + new Vector3(1.2f, 0f, -0.6f) * K, 1.1f, 1.0f)); Fx(Ring(c.Caster, leaf, 1.3f, 0.8f), 0.6f); Fx(Slash(c.Caster, own, 0.5f, 0.6f), 0.5f); break;
                case "darwinism":     Fx(Shadow(c.At + new Vector3(-0.9f, 0f, -0.5f) * K, c.At + new Vector3(0.9f, 0f, 0.5f) * K, 0.8f, 0.8f)); Fx(Slash(c.At, Palette.TrapLeafRed, 0.5f, 0.6f), 0.5f); break;
                case "hinges_egg": case "fervor": Fx(Sprout(c.At, silk, 4, 0.25f, 0.5f, true)); Fx(Ring(c.At, leaf, 0.7f, 0.6f), 0.2f); break;
                case "scaphism":      Fx(Rise(c.At, purple, 8, 0.7f, 0.9f, 0.08f)); Fx(Bolt(c.At, c.Caster, own, 0.4f, 0.6f, 0.07f), 0.5f); break;
                // ---- Glacier Kingdom
                case "ice_age":       Fx(Flash(c.At, ice, 1.0f, 0.5f)); Fx(Sprout(c.At, ice, 6, 0.35f, 0.7f, false), 0.1f); Fx(Drop(c.At, snow, 6, 0.6f, 0.05f, false), 0.2f); break;
                case "snowfall":      Fx(Drop(c.At, snow, 14, 1.0f, 0.06f, false)); break;
                case "cascade":       Fx(Drop(c.At, snow, 16, 0.9f, 0.08f, false)); Fx(Ring(c.At, snow, 3.6f, 1.0f, 18), 0.5f); Fx(Ring(c.At, ice, 2.6f, 0.9f, 16), 0.65f); break;
                case "iceberg_wall":  Fx(Sprout(Vector3.Lerp(c.At, c.At2, 0.5f), ice, 5, 0.25f, 0.6f, false)); Fx(Drop(Vector3.Lerp(c.At, c.At2, 0.5f), snow, 6, 0.5f, 0.05f, false), 0.2f); break;
                case "frozen_harbor": Fx(Sprout(c.At, ice, 6, 0.4f, 0.8f, false)); Fx(Ring(c.At, water, 1.0f, 0.7f), 0.3f); break;
                case "deep_sea_fishing": Fx(Line(c.Caster, c.At, silk, MakeFish, 1.5f)); break;
                case "slide":        Fx(Trail(c.At, c.At2, ice, 0.8f)); for (int k = 1; k <= 4; k++) Fx(Burst(Vector3.Lerp(c.At, c.At2, k / 4f), snow, 6, 0.35f, 0.25f, 0.4f, 0.04f), 0.15f * k); Fx(Drop(c.At2, snow, 8, 0.6f, 0.05f, false), 0.6f); break;
                case "summon_emperor":Fx(Drop(c.At, snow, 10, 0.8f, 0.06f, false)); break;
                case "attack_wall":   Fx(Burst(c.At2, ice, 12, 0.6f, 0.4f, 0.5f, 0.06f, cube: true)); break;
                // ---- general (relic) abilities
                case "catapult_craft":Fx(Work(c.CasterTile)); Fx(Burst(c.At, wood, 8, 0.4f, 0.4f, 0.5f, 0.05f, cube: true), 0.3f); break;
                case "catapult_fire": Fx(Bolt(c.At, c.At2, stone, 1.4f, 0.8f, 0.10f)); Fx(Burst(c.At2, stone, 10, 0.6f, 0.4f, 0.5f, 0.06f, cube: true), 0.8f); break;
                // Capybara Caravan
                case "trader_return": Fx(Rise(c.At, water, 8, 0.6f, 0.8f, 0.07f)); Fx(Ring(c.At, water, 0.8f, 0.7f), 0.2f); break;
                case "dredge":        Fx(Ring(c.Caster, water, 0.8f, 0.6f)); Fx(Rise(c.Caster, Palette.CharredGround, 6, 0.5f, 0.7f, 0.08f), 0.15f); Fx(Burst(c.Caster, gold, 6, 0.4f, 0.6f, 0.6f, 0.05f, cube: true), 0.5f); break;
                case "capy_forage":   ForageFx(c.Seat); break;
                case "peddling":      Fx(Trail(c.Caster, c.At, Palette.WoodPlank, 0.7f)); Fx(Sparkle(c.At, gold), 0.6f); break;
                case "summon_riverkeeper": Fx(Ring(c.At, water, 1.0f, 0.8f)); Fx(Drop(c.At, water, 12, 0.9f, 0.05f, false), 0.1f); break;
                case "riverkeeper_rejuvenate": Fx(Rise(c.Caster, gold, 6, 0.6f, 0.8f, 0.05f, coin: true)); Fx(Flash(c.Caster, water, 0.6f, 0.4f), 0.3f); break;
                case "riverkeeper_pact": Fx(Spiral(c.Caster, water, 8, 0.35f, 0.8f, 0.9f)); Fx(Sparkle(c.Caster, gold), 0.8f); break;
                case "rk_deluge":     Fx(Drop(c.Caster, water, 18, 1.0f, 0.07f, false)); Fx(Ring(c.Caster, water, 1.3f, 0.9f), 0.4f); Fx(Ring(c.Caster, Palette.SnowWhite, 1.0f, 0.7f), 0.6f); break;
                case "rk_gracious_host": Fx(WaterArch(TileTop(c.CasterTile), water, 1.4f)); Fx(Glint(c.Caster + Vector3.up * 0.3f * K, gold, 0.4f, 0.4f), 0.8f); break;
                case "rk_retribution": DrownFx(c.Caster, water); break;
                // ---- Kaiser
                case "volley":
                {
                    var from = NeighbourWith(c.A, c.Seat, "archer");
                    Vector3 src = from.HasValue ? TileTop(from.Value) + Vector3.up * 0.35f * K : c.Caster;
                    for (int k = 0; k < 3; k++) Fx(Bolt(src, c.At + new Vector3((k - 1) * 0.12f, 0f, 0f) * K, Palette.WoodPlank, 0.7f, 0.5f, 0.03f, cone: true), 0.08f * k);
                    Fx(Burst(c.At, Palette.RuinStoneLight, 5, 0.3f, 0.2f, 0.4f, 0.03f), 0.5f);
                    break;
                }
                case "siege":
                {
                    var from = NeighbourWith(c.A, c.Seat, "bombard");
                    Vector3 src = from.HasValue ? TileTop(from.Value) + Vector3.up * 0.25f * K : c.Caster;
                    Fx(Flash(src, ember, 0.5f, 0.3f));
                    Fx(Rise(src, Palette.RuinStoneLight, 6, 0.6f, 0.9f, 0.07f), 0.05f);
                    Fx(Bolt(src, c.At, ink, 1.0f, 0.6f, 0.08f), 0.05f);
                    Fx(Burst(c.At, fire, 10, 0.6f, 0.5f, 0.6f, 0.06f, cube: true), 0.65f);
                    Fx(Ring(c.At, Palette.RuinStoneLight, 0.9f, 0.6f), 0.65f);
                    break;
                }
                // ---- Cockatrice
                case "oh_shiny":     Fx(Glint(c.At + Vector3.up * 0.45f * K, gold, 0.7f, 0.6f)); Fx(Flash(c.Caster, gold, 0.4f, 0.25f), 0.15f); Fx(Burst(c.At, Palette.FallenLeafTile, 10, 0.6f, 0.4f, 0.6f, 0.05f, leafy: true), 0.5f); break;   // the charge itself kicks up dust along its real route
                case "gizzard":      Fx(Grind(c.Caster, new[] { new Color(0.86f, 0.12f, 0.20f), new Color(0.16f, 0.32f, 0.85f), new Color(0.12f, 0.75f, 0.40f) }, 1.1f)); Fx(Throw(c.Caster + Vector3.up * 0.4f * K, c.Caster + Vector3.up * 0.9f * K, 0.1f, 0.35f, r => MakeGem(r, gold, 0.12f), 180f, 0.4f), 1.05f); Fx(Glint(c.Caster + Vector3.up * 0.9f * K, gold, 0.6f, 0.5f), 1.35f); break;
                case "gizzard_digest": Fx(Grind(c.Caster, new[] { new Color(0.12f, 0.75f, 0.40f) }, 0.8f)); Fx(Sparkle(c.Caster, new Color(0.45f, 0.95f, 0.55f)), 0.7f); break;
                case "pass_shiny":   Fx(Throw(c.Caster, c.At + Vector3.up * 0.35f * K, 0.9f, 0.6f, r => MakeGem(r, gold, 0.11f), 720f, 0.2f)); Fx(Glint(c.At + Vector3.up * 0.4f * K, gold, 0.5f, 0.45f), 0.6f); break;
                case "fortress_upgrade": Fx(Pillar(c.At, gold, 1.2f, 0.9f, 0.20f)); Fx(Burst(c.At, stone, 8, 0.5f, 0.6f, 0.7f, 0.06f, cube: true), 0.2f); Fx(Sparkle(c.At, gold), 0.6f); break;
                case "return_kaiser": Fx(Spiral(c.At, gold, 10, 0.4f, 1.0f, 0.9f)); Fx(Flash(c.At, own, 0.7f, 0.4f), 0.8f); break;
                // ---- Shrewd Negotiators
                case "abduction":     Fx(Mound(TileTop(c.CasterTile), Palette.CharredGround, 0.35f, 0.5f)); Fx(Hand(c.At, Palette.CharredGround, 1.0f, 1.2f), 0.3f); Fx(Cave(c.At, 0.35f, 1.2f), 0.6f); Fx(Ring(c.At, own, 0.9f, 0.6f), 1.2f); break;
                case "tunnel_network": Fx(Cave(c.At, 0.35f, 0.9f)); Fx(Crack(c.At, Palette.InkAccent, 6, 0.4f, 0.9f)); Fx(Mound(c.At2, Palette.CharredGround, 0.45f, 0.7f), 0.5f); Fx(Cave(c.At2, 0.3f, 0.7f), 1.1f); break;
                case "back_in_business": Fx(Awning(c.At, own, Palette.ParchmentMap, 1.5f)); Fx(Rise(c.At, gold, 6, 0.5f, 0.9f, 0.05f, coin: true), 0.35f); break;
                case "shrewd_deal":   if (c.HasA && !c.A.Equals(c.CasterTile)) { Fx(Throw(c.Caster, c.At + Vector3.up * 0.3f * K, 0.5f, 0.5f, r => MakeCoin(r, 0.1f))); Fx(Throw(c.At + Vector3.up * 0.3f * K, c.Caster, 0.5f, 0.5f, r => MakeCrate(r, 0.12f)), 0.1f); } else { for (int k = 0; k < 3; k++) Fx(Throw(c.Caster, c.Caster + Jitter(k) * 0.6f, 0.5f, 0.4f, r => MakeCoin(r, 0.09f)), 0.12f * k); } Fx(Flash(c.Caster, own, 0.5f, 0.3f), 0.5f); Fx(Glint(c.Caster + Vector3.up * 0.2f * K, gold, 0.4f, 0.4f), 0.55f); break;
                // ---- Toadstool Apothecaries
                case "plant":         Fx(Sprout(c.At, leaf, 3, 0.18f, 0.4f, false)); Fx(Burst(c.At, Palette.CharredGround, 6, 0.3f, 0.3f, 0.4f, 0.04f), 0.1f); break;
                case "mushroom_hat":  Fx(Rise(c.At, toadstool, 4, 0.3f, 0.6f, 0.07f)); Fx(Sparkle(c.At, bone), 0.4f); break;
                case "harvest":       Fx(Work(c.CasterTile)); Fx(Rise(c.At, toadstool, 6, 0.5f, 0.9f, 0.08f), 0.2f); Fx(Rise(c.At, venom, 4, 0.5f, 1.0f, 0.05f), 0.5f); break;
                case "brew": case "field_kit": Fx(Spiral(c.Caster, potion, 10, 0.35f, 0.9f, 0.9f)); Fx(Rise(c.Caster, venom, 6, 0.4f, 0.8f, 0.05f), 0.4f); Fx(Flash(c.Caster, potion, 0.6f, 0.4f), 0.9f); break;
                case "summon_toad":   Fx(Ring(c.At, venom, 0.9f, 0.7f)); Fx(Rise(c.At, potion, 8, 0.6f, 1.0f, 0.07f), 0.1f); Fx(Flash(c.At, own, 0.8f, 0.4f), 0.7f); break;
                case "croak":
                    for (int k = 0; k < 3; k++) Fx(Ring(c.Caster, venom, 0.9f + 0.2f * k, 0.45f), 0.15f * k);
                    for (int k = 0; k < 2; k++) Fx(Bolt(c.Caster, c.At + Jitter(k), own, 0.9f, 0.5f, 0.09f, capsule: true), 0.25f + 0.1f * k);
                    Fx(Burst(c.At, venom, 16, 0.8f, 0.5f, 0.7f, 0.07f), 0.8f);
                    Fx(Rise(c.At, venom, 8, 0.6f, 0.9f, 0.08f), 0.9f);
                    break;
                case "war_horn":      Fx(Cone(c.Caster, c.HasA ? c.At : c.Caster + Vector3.back, gold, 3, 1.8f, 0.7f)); Fx(Shockwave(c.CasterTile, gold, 0.7f, 0.4f, 0.03f)); break;
                case "buy_from_trader":
                {
                    var tr = _engine.Board.Values.FirstOrDefault(t => t.Units.Any(u => u.Definition.Id == "capybara_trader"));
                    Vector3 stall = tr != null ? TileTop(tr.Coord) + Vector3.up * 0.3f * K : c.Caster + Vector3.forward * 0.5f * K;
                    for (int k = 0; k < 3; k++) Fx(Throw(c.Caster, stall + Jitter(k) * 0.4f, 0.7f, 0.5f, r => MakeCoin(r, 0.08f)), 0.1f * k);
                    Fx(Throw(stall, c.Caster, 0.8f, 0.6f, r => MakeCrate(r, 0.13f), 360f, 0.3f), 0.5f);
                    Fx(Glint(c.Caster + Vector3.up * 0.2f * K, gold, 0.4f, 0.4f), 1.1f);
                    break;
                }
                case "mend_chrysalis": Fx(Wrap(c.At, silk, 0.5f, 1.1f)); Fx(Sparkle(c.At, leaf), 0.9f); break;
                case "nesting":       Fx(Nest(c.At, 1.4f)); Fx(Throw(c.Caster, c.At + Vector3.up * 0.08f * K, 0.6f, 0.5f, r => Prop(r, PrimitiveType.Cube, Vector3.zero, new Vector3(0.16f, 0.01f, 0.22f) * K, Vector3.zero, Palette.ParchmentMap, 0.3f), 180f, 0.5f), 0.4f); break;
                case "remove_road":   Fx(Burst(c.At, wood, 12, 0.6f, 0.6f, 0.6f, 0.06f, cube: true)); Fx(Crack(c.At, Palette.InkAccent, 5, 0.5f, 0.8f)); Fx(Rise(c.At, Palette.CharredGround, 6, 0.5f, 0.8f, 0.09f), 0.2f); break;
                case "rotten_relic":  Fx(Rise(c.HasA ? c.At : c.Caster, new Color(0.45f, 0.55f, 0.20f), 10, 0.6f, 1.1f, 0.09f)); Fx(Spiral(c.HasA ? c.At : c.Caster, new Color(0.12f, 0.10f, 0.08f), 8, 0.3f, 0.6f, 1.0f), 0.2f); break;   // a green stink and buzzing flies
                case "swipe":         Fx(Trail(c.Caster + new Vector3(-0.5f, -0.3f, 0f) * K, c.Caster + new Vector3(0.5f, -0.3f, 0f) * K, Palette.InkAccent, 0.3f)); Fx(Throw(c.Caster + new Vector3(0.5f, 0f, 0.2f) * K, c.Caster, 0.4f, 0.35f, r => MakeCoin(r, 0.09f)), 0.2f); Fx(Glint(c.Caster + Vector3.up * 0.2f * K, gold, 0.35f, 0.35f), 0.55f); break;
                default:              Fx(Sparkle(c.HasA ? c.At : c.Caster, own)); break;
            }
        }

        /// <summary>A Traded Good being used: each one has its own little moment.</summary>
        private void TradedGoodFx(FxCtx c)
        {
            Color gold = Palette.AuthorityGold, holy = Palette.HolyWhite;
            var at = c.HasA ? c.At : c.Caster;
            switch (c.Id)
            {
                case "tg_prayer_beads": Fx(Spiral(c.Caster, new Color(0.55f, 0.30f, 0.20f), 10, 0.3f, 0.6f, 1.0f)); Fx(Pillar(TileTop(c.CasterTile), holy, 0.8f, 0.8f, 0.09f), 0.5f); break;
                case "tg_silver_spoon": Fx(Throw(c.Caster, c.Caster + Vector3.up * 0.5f * K, 0.3f, 0.4f, r => Prop(r, PrimitiveType.Capsule, Vector3.zero, new Vector3(0.04f, 0.12f, 0.04f) * K, Vector3.zero, new Color(0.80f, 0.82f, 0.86f), 0.95f), 720f, 0.3f)); Fx(Glint(c.Caster + Vector3.up * 0.5f * K, Color.white, 0.5f, 0.45f), 0.4f); break;
                case "tg_broken_pickaxe": Fx(Burst(at, Palette.RuinStoneLight, 10, 0.5f, 0.4f, 0.5f, 0.05f, cube: true)); Fx(Crack(at, Palette.InkAccent, 5, 0.45f, 0.8f)); break;
                case "tg_salve": Fx(Drop(at, Palette.LilyPad, 8, 0.6f, 0.04f, false)); Fx(Rise(at, new Color(0.55f, 0.90f, 0.55f), 6, 0.6f, 0.9f, 0.05f), 0.4f); Fx(Glint(at + Vector3.up * 0.4f * K, Palette.LilyPad, 0.4f, 0.4f), 0.7f); break;
                case "tg_horse_hair_brush": for (int k = 0; k < 3; k++) Fx(Trail(at + new Vector3(-0.4f, 0f, (k - 1) * 0.15f) * K, at + new Vector3(0.4f, 0f, (k - 1) * 0.15f) * K, new Color(0.35f, 0.22f, 0.12f), 0.35f), 0.15f * k); Fx(Sparkle(at, gold), 0.5f); break;
                case "tg_clay_edict": Fx(Tablet(at, c.Own, 1.4f)); break;
                default: Fx(Glint(c.Caster + Vector3.up * 0.2f * K, c.Own, 0.4f, 0.4f)); Fx(Sparkle(c.Caster, c.Own), 0.2f); break;
            }
        }

        /// <summary>Forage: a Capybara on a stream tile dips its head into the water and fishes a dripping relic card off
        /// the stream bed, which rises, turns over and floats up toward the Capybara player's hand.</summary>
        private void ForageFx(int seat)
        {
            var tile = _engine.Board.Values.FirstOrDefault(t => t.EffectiveTerrain == TileTerrainType.Stream &&
                                                                t.Units.Any(u => u.OwnerPlayerIndex == seat && u.Definition.Id == "capybara"));
            if (tile == null) return;
            var capy = UnitMotionsOn(tile.Coord).FirstOrDefault(m => { var r = m.GetComponent<PieceRef>(); return r != null && r.Unit != null && r.Unit.Definition.Id == "capybara" && r.Unit.OwnerPlayerIndex == seat; });
            Vector3 top = TileTop(tile.Coord);
            Vector3 front = capy != null ? capy.Home + (top - capy.Home).normalized * 0.32f * K : top;
            if (capy != null) capy.Cast(top - capy.Home, 0f);   // the dip
            front.y = top.y;
            Fx(Ring(front, Palette.RiverTile, 0.45f, 0.6f));
            Fx(Ring(front, Palette.SnowWhite, 0.3f, 0.5f), 0.35f);
            Fx(FishCard(front), 0.3f);
        }

        private IEnumerator FishCard(Vector3 at)
        {
            var root = FxNode("ForageCard", at);
            float w = 0.30f * K, l = 0.42f * K;
            var card = Prop(root, PrimitiveType.Cube, Vector3.zero, new Vector3(w, 0.012f * K, l), Vector3.zero, new Color(0.36f, 0.24f, 0.13f), 0.6f);
            var face = Prop(card, PrimitiveType.Cube, new Vector3(0f, 0.6f, 0f), new Vector3(0.86f, 0.4f, 0.88f), Vector3.zero, Palette.ParchmentMap, 0.6f);
            var drips = new List<Transform>();
            for (int i = 0; i < 5; i++) drips.Add(Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.035f * K, Vector3.zero, Palette.RiverTile, 0.9f));
            // 1. pulled up out of the water, tilted and dripping
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / 0.9f)
            {
                float e = 1f - (1f - t) * (1f - t);
                card.localPosition = Vector3.up * Mathf.Lerp(-0.12f, 0.45f, e) * K;
                card.localRotation = Quaternion.Euler(Mathf.Lerp(80f, 15f, e), t * 40f, Mathf.Sin(t * 9f) * 8f);
                for (int i = 0; i < drips.Count; i++)
                {
                    float u = Mathf.Repeat(t * 2.2f + i * 0.2f, 1f);
                    drips[i].localPosition = card.localPosition + new Vector3((i - 2) * 0.05f * K, -u * card.localPosition.y, 0f);
                    drips[i].localScale = Vector3.one * 0.035f * K * (1f - u);
                }
                yield return null;
            }
            foreach (var d in drips) Destroy(d.gameObject);
            // 2. a little hover and turn to show it, then it floats away up to the hand
            var start = card.localPosition;
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / 1.0f)
            {
                card.localRotation = Quaternion.Euler(Mathf.Lerp(15f, -70f, t), 40f + t * 180f, 0f);
                card.localPosition = start + new Vector3(0f, Mathf.Sin(t * Mathf.PI) * 0.1f * K + t * t * 1.4f * K, 0f);
                root.localScale = Vector3.one * Mathf.Lerp(1f, 0.2f, Mathf.Clamp01((t - 0.6f) / 0.4f));
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>A tile next to <paramref name="c"/> holding one of the player's units of this kind (an Archer, a Bombard).</summary>
        private HexCoord? NeighbourWith(HexCoord c, int seat, string unitId)
        {
            foreach (var n in c.GetNeighbors())
                if (_engine.Board.TryGetValue(n, out var t) && t.Units.Any(u => u.OwnerPlayerIndex == seat && u.Definition.Id == unitId)) return n;
            return null;
        }

        /// <summary>Retribution: the water churns, the drowned Deceiver is dragged under and (if it lives) bobs back up.</summary>
        private void DrownFx(Vector3 at, Color water)
        {
            Fx(Ring(at, water, 0.9f, 0.9f));
            Fx(Ring(at, Palette.SnowWhite, 0.6f, 0.7f), 0.3f);
            Fx(Drop(at, water, 10, 0.6f, 0.05f, false), 0.2f);
            Fx(Rise(at, Palette.SnowWhite, 8, 0.4f, 1.2f, 0.04f), 0.6f);   // bubbles
            string id = _engine != null ? _engine.LastDrownedUnitId : null;
            if (_piecesRoot == null || id == null) return;
            foreach (var m in _piecesRoot.GetComponentsInChildren<PieceMotion>())
            {
                var tag = m.GetComponent<PieceRef>();
                if (tag != null && tag.Unit != null && tag.Unit.InstanceId == id) m.Sink(0.15f);
            }
        }

        /// <summary>Title art: every unit on the given tiles freezes mid-strike (attacks and casts, each at its own moment),
        /// turned part-way toward the nearest enemy group but still showing its face, and the factions' powers fly
        /// between them (fire, thorns, soul-fire and a gold war cry).</summary>
        public void TitleBattlePose(IList<HexCoord> tiles, bool newCast = false)
        {
            var centers = tiles.Select(TileTop).ToList();
            int k = 0;
            for (int i = 0; i < tiles.Count; i++)
            {
                // the enemy group it fights: the next tile toward the middle of the row
                int foe = i < tiles.Count / 2 ? i + 1 : i - 1;
                Vector3 dir = centers[foe] - centers[i]; dir.y = 0f;
                float turn = dir.x > 0 ? -32f : 32f;   // models face -Z; a quarter turn toward the foe keeps the face in view
                foreach (var m in UnitMotionsOn(tiles[i]))
                {
                    string clip = (k % 3 == 1) ? "Cast" : "Attack";
                    float t = 0.30f + 0.12f * (k % 4);
                    m.FreezePose(clip, t, turn + ((k * 37) % 11 - 5), dir.normalized * 0.05f * K * ((k % 2) + 1));
                    k++;
                }
            }
            if (tiles.Count < 4) return;
            Vector3 lift = Vector3.up * 0.35f * K;
            if (newCast)
            {
                // the Negotiators' Thief swipes at Curly Tail, Curly Tail's golden war cry, the Queen spits silk at the
                // Goat Cabal, and the Midian's gold and Faust's runes fly back at her
                Fx(Bolt(centers[0] + lift, centers[1] + lift, Palette.AuthorityGold, 0.10f, 0.9f, 0.06f));
                Fx(Sparkle(centers[0] + lift, Palette.AuthorityGold), 0.2f);
                Fx(Ring(centers[1], Palette.AuthorityGold, 1.0f, 0.9f));
                Fx(Burst(centers[1] + lift, Palette.EmberYellow, 12, 0.5f, 0.5f, 0.9f, 0.05f), 0.35f);
                Fx(Bolt(centers[2] + lift, centers[3] + lift, new Color(0.93f, 0.92f, 0.85f), 0.12f, 0.9f, 0.08f));
                Fx(Burst(centers[3] + lift, new Color(0.55f, 0.72f, 0.30f), 10, 0.5f, 0.4f, 0.9f, 0.06f, leafy: true), 0.3f);
                for (int j = 0; j < 4; j++) Fx(Bolt(centers[3] + lift, centers[2] + lift + Jitter(j), Palette.AuthorityGold, 0.2f, 0.9f, 0.05f), 0.05f * j);
                Fx(Rise(centers[3], new Color(0.97f, 0.79f, 0.28f), 8, 0.7f, 1.0f, 0.08f));
                return;
            }
            // the Squirrels' fire at Curly Tail's Warband, Curly Tail's war cry, the Necromouser's soul-fire at the Briar,
            // and the Briar's thorns at the Necromouser
            Fx(Bolt(centers[1] + lift, centers[0] + lift, Palette.FireGround, 0.12f, 0.9f, 0.10f));
            Fx(Burst(centers[0] + lift, Palette.EmberYellow, 12, 0.5f, 0.5f, 0.9f, 0.05f), 0.35f);
            Fx(Ring(centers[0], Palette.AuthorityGold, 1.0f, 0.9f));
            Fx(Bolt(centers[2] + lift, centers[3] + lift, new Color(0.69f, 0.45f, 1f), 0.12f, 0.9f, 0.10f));
            Fx(Rise(centers[2], Palette.MiasmaMist, 8, 0.7f, 1.0f, 0.10f));
            for (int j = 0; j < 4; j++) Fx(Bolt(centers[3] + lift, centers[2] + lift + Jitter(j), Palette.LeafRust, 0.2f, 0.9f, 0.05f, cone: true), 0.05f * j);
            Fx(Burst(centers[2] + lift, new Color(1f, 0.30f, 0.46f), 10, 0.5f, 0.4f, 0.9f, 0.06f, leafy: true), 0.3f);
        }

        private Vector3 Jitter(int k) => new Vector3(((k * 37) % 5 - 2) * 0.12f * K, 0f, ((k * 53) % 5 - 2) * 0.10f * K);

        // ------------------------------------------------------------------ summoning: one effect per special unit
        /// <summary>A special unit has just been summoned: its effect, then it rises in.</summary>
        private void SummonFx(PieceMotion m, UnitInstance u, HexCoord tile)
        {
            var at = TileTop(tile);
            var p = _engine.Players[u.OwnerPlayerIndex];
            Color own = p.Faction != null ? p.Faction.UiColor : Color.white;
            Color hell = new Color(0.49f, 0.12f, 0.13f), pink = new Color(1f, 0.30f, 0.46f);
            switch (u.Definition.Id)
            {
                case "curly_tail":
                    Fx(Ring(at, Palette.AuthorityGold, 1.2f, 0.7f)); Fx(Burst(at, Palette.AuthorityGold, 12, 0.7f, 0.7f, 0.8f, 0.06f), 0.3f); break;
                case "king_of_the_millions":
                    Fx(Burst(at, Palette.BoneWhite, 14, 0.8f, 0.5f, 0.7f, 0.08f)); Fx(Spiral(at, Palette.AuthorityGold, 8, 0.35f, 0.9f, 0.9f), 0.1f); break;
                case "platy_pope":
                    Fx(Pillar(at, Palette.HolyWhite, 1.8f, 1.1f, 0.2f)); Fx(Rise(at, Palette.AuthorityGold, 8, 1.0f, 1.0f, 0.05f), 0.2f); break;
                case "band_of_troublemakers":
                    Fx(Rise(at, Palette.RuinStoneLight, 10, 0.6f, 0.8f, 0.10f)); Fx(Burst(at, Palette.FallenLeafTile, 14, 0.8f, 0.6f, 0.7f, 0.06f, leafy: true), 0.1f); break;
                case "necromouser": case "the_bloat": case "the_vanguard": case "the_brute":
                    Fx(Ring(at, Palette.MiasmaTile, 1.0f, 0.8f)); Fx(Sprout(at, Palette.BoneWhite, 5, 0.3f, 0.6f, false), 0.1f);
                    Fx(Rise(at, Palette.MiasmaMist, 10, 0.8f, 1.1f, 0.10f), 0.2f); break;
                case "pyromaniac":
                    Fx(Pillar(at, Palette.FireGround, 1.6f, 1.0f, 0.22f)); Fx(Burst(at, Palette.EmberYellow, 14, 0.8f, 0.8f, 0.8f, 0.06f), 0.3f); break;
                case "blooming_briar":
                    Fx(Sprout(at, Palette.LilyPad, 7, 0.4f, 0.8f, false)); Fx(Burst(at, pink, 16, 0.9f, 0.8f, 0.9f, 0.07f, leafy: true), 0.4f); break;
                case "faust": case "the_midian": case "serpentine_sovereign": case "lord_of_war": case "horned_beast":
                    Fx(Ring(at, hell, 1.2f, 0.9f)); Fx(Ring(at, Palette.FireGround, 0.9f, 0.9f), 0.15f);
                    Fx(Pillar(at, Palette.FireGround, 2.0f, 1.1f, 0.24f), 0.2f); Fx(Rise(at, Palette.CharredGround, 10, 1.0f, 1.2f, 0.10f), 0.35f); break;
                case "carnivorous_queen":
                    Fx(Spiral(at, Palette.LilyPad, 12, 0.5f, 1.0f, 1.0f)); Fx(Burst(at, own, 12, 0.8f, 0.6f, 0.7f, 0.07f), 0.6f); break;
                case "riverkeeper":
                    Fx(Ring(at, Palette.RiverTile, 1.1f, 0.8f)); Fx(Drop(at, Palette.RiverTile, 14, 1.0f, 0.06f, false), 0.1f);
                    Fx(Rise(at, Palette.SnowWhite, 6, 0.6f, 0.8f, 0.06f), 0.4f); break;
                case "capybara_trader":
                    Fx(Ring(at, Palette.RiverTile, 0.8f, 0.7f)); Fx(Sparkle(at, Palette.AuthorityGold), 0.3f); break;
                case "emperor_penguin":
                    Fx(Sprout(at, Palette.IceBlue, 6, 0.4f, 0.7f, false)); Fx(Drop(at, Palette.SnowWhite, 14, 1.0f, 0.06f, false), 0.1f); break;
                default:
                    Fx(Sparkle(at, own)); break;
            }
            m.SummonIn(0.35f);
        }

        // ------------------------------------------------------------------ the building blocks
        private void Fx(IEnumerator routine, float delay = 0f) => StartCoroutine(Delayed(routine, delay));

        private IEnumerator Delayed(IEnumerator routine, float delay)
        {
            for (float w = 0f; w < delay; w += BoardAnim.Dt) yield return null;
            yield return routine;
        }

        private Transform FxNode(string name, Vector3 at)
        {
            var t = new GameObject("Fx_" + name).transform;
            t.SetParent(FxRoot, false);
            t.localPosition = at;
            return t;
        }

        private Transform Bit(Transform root, Color c, float size, bool cube = false, bool leafy = false, bool cone = false, bool capsule = false, bool coin = false)
        {
            if (coin) return Prop(root, PrimitiveType.Cylinder, Vector3.zero, new Vector3(size * 2.2f, size * 0.3f, size * 2.2f), new Vector3(90f, 0f, 0f), c, 0.8f);
            if (cube) return Prop(root, PrimitiveType.Cube, Vector3.zero, Vector3.one * size * 1.6f, new Vector3(20f, 35f, 10f), c);
            if (leafy) return Prop(root, PrimitiveType.Sphere, Vector3.zero, new Vector3(size * 2.2f, size * 0.5f, size * 1.4f), new Vector3(0f, 0f, 30f), c);
            if (cone || capsule) return Prop(root, PrimitiveType.Capsule, Vector3.zero, new Vector3(size, size * 2.2f, size), Vector3.zero, c);
            return Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.one * size * 2f, Vector3.zero, c);
        }

        /// <summary>Bits fly out and up from a point, then fall and shrink.</summary>
        private IEnumerator Burst(Vector3 at, Color c, int n, float radius, float height, float dur, float size, bool cube = false, bool leafy = false, bool cone = false)
        {
            var root = FxNode("Burst", at + Vector3.up * 0.15f * K);
            var bits = new List<(Transform t, Vector3 dir, float spin, Vector3 s0)>();
            for (int i = 0; i < n; i++)
            {
                float ang = (i + 0.37f * (i % 3)) / n * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(ang), 0.6f + 0.5f * ((i * 7) % 5) / 5f, Mathf.Sin(ang));
                var bt = Bit(root, c, size * K, cube, leafy, cone);
                bits.Add((bt, dir, 200f + 90f * (i % 4), bt.localScale));
            }
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                foreach (var b in bits)
                {
                    var p = new Vector3(b.dir.x * radius * t, b.dir.y * height * (4f * t * (1f - t)) * 1.4f, b.dir.z * radius * t) * K;
                    b.t.localPosition = p;
                    b.t.localRotation = Quaternion.Euler(t * b.spin, t * b.spin * 0.7f, 0f);
                    b.t.localScale = b.s0 * Mathf.Lerp(1f, 0.1f, Mathf.Clamp01((t - 0.55f) / 0.45f));
                }
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>Motes (smoke, mist, embers, coins, holy light) drift up from the tile and fade.</summary>
        private IEnumerator Rise(Vector3 at, Color c, int n, float height, float dur, float size, bool coin = false)
        {
            var root = FxNode("Rise", at);
            var bits = new List<(Transform t, Vector3 off, float delay, Vector3 s0)>();
            for (int i = 0; i < n; i++)
            {
                float ang = i * 2.399f;
                float rad = 0.15f + 0.35f * ((i * 5) % 7) / 7f;
                var bt = Bit(root, c, size * K, coin: coin);
                bits.Add((bt, new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad) * K, 0.35f * i / n, bt.localScale));
                bt.localScale = Vector3.zero;
            }
            for (float t = 0f; t < 1f + 0.35f; t += BoardAnim.Dt / dur)
            {
                foreach (var b in bits)
                {
                    float u = Mathf.Clamp01((t - b.delay) / 1f);
                    b.t.localPosition = b.off + Vector3.up * (0.1f + height * u) * K + new Vector3(Mathf.Sin(u * 6f + b.delay * 9f) * 0.05f * K, 0f, 0f);
                    b.t.localScale = b.s0 * Mathf.Sin(u * Mathf.PI);
                    if (coin) b.t.localRotation = Quaternion.Euler(90f, u * 720f, 0f);
                }
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>A ring of beads that spreads out across the ground (a shockwave, a summoning circle, a ripple).</summary>
        private IEnumerator Ring(Vector3 at, Color c, float radius, float dur, int n = 12)
        {
            var root = FxNode("Ring", at + Vector3.up * 0.04f * K);
            var beads = new List<Transform>();
            for (int i = 0; i < n; i++) beads.Add(Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.1f * K, Vector3.zero, c, 0.5f));
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float r = Mathf.Lerp(0.15f, radius, Mathf.SmoothStep(0f, 1f, t)) * K;
                for (int i = 0; i < n; i++)
                {
                    float ang = i / (float)n * Mathf.PI * 2f + t * 0.8f;
                    beads[i].localPosition = new Vector3(Mathf.Cos(ang) * r, 0.03f * K, Mathf.Sin(ang) * r);
                    beads[i].localScale = new Vector3(0.16f, 0.06f, 0.16f) * K * (1f - t * 0.85f);
                }
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>A column (fire, holy light, a sunbeam, hellfire) that shoots up from the tile and dies down.</summary>
        private IEnumerator Pillar(Vector3 at, Color c, float height, float dur, float width)
        {
            var root = FxNode("Pillar", at);
            var col = Prop(root, PrimitiveType.Cylinder, Vector3.zero, Vector3.zero, Vector3.zero, c, 0.6f);
            var core = Prop(root, PrimitiveType.Cylinder, Vector3.zero, Vector3.zero, Vector3.zero, Color.Lerp(c, Color.white, 0.55f), 0.7f);
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float grow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.3f));
                float fade = 1f - Mathf.Clamp01((t - 0.6f) / 0.4f);
                float h = height * grow * K, w = width * K * fade * (1f + 0.08f * Mathf.Sin(t * 40f));
                col.localScale = new Vector3(w * 2f, h * 0.5f, w * 2f); col.localPosition = Vector3.up * h * 0.5f;
                core.localScale = new Vector3(w, h * 0.52f, w); core.localPosition = Vector3.up * h * 0.5f;
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>A shot (a fireball, a thorn, a seed, a stone, holy light) that arcs from one point to another,
        /// leaving a short trail.</summary>
        private IEnumerator Bolt(Vector3 from, Vector3 to, Color c, float arc, float dur, float size, bool cone = false, bool capsule = false)
        {
            var root = FxNode("Bolt", from);
            var head = Bit(root, c, size * K, cone: cone, capsule: capsule);
            var trail = new List<Transform>();
            for (int i = 0; i < 4; i++) trail.Add(Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.one * size * K * (1.4f - 0.25f * i), Vector3.zero, Color.Lerp(c, Color.white, 0.3f), 0.5f));
            to += Vector3.up * 0.2f * K;
            Func<float, Vector3> path = u => Vector3.Lerp(from, to, u) + Vector3.up * arc * K * 4f * u * (1f - u) - from;
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                var p = path(t);
                head.localPosition = p;
                var ahead = path(Mathf.Min(1f, t + 0.02f)) - p;
                if (ahead.sqrMagnitude > 1e-6f) head.localRotation = Quaternion.FromToRotation(Vector3.up, ahead);
                for (int i = 0; i < trail.Count; i++) trail[i].localPosition = path(Mathf.Max(0f, t - 0.05f * (i + 1)));
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>A ground trail between two tiles (sliding Penguins leave an icy streak).</summary>
        private IEnumerator Trail(Vector3 from, Vector3 to, Color c, float dur)
        {
            var root = FxNode("Trail", Vector3.zero);
            var bits = new List<Transform>();
            int n = Mathf.Clamp(Mathf.RoundToInt(Vector3.Distance(from, to) / (0.25f * K)), 4, 30);
            for (int i = 0; i < n; i++) bits.Add(Prop(root, PrimitiveType.Sphere, Vector3.Lerp(from, to, i / (float)(n - 1)) + Vector3.up * 0.03f * K, Vector3.zero, Vector3.zero, c, 0.85f));
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                for (int i = 0; i < n; i++)
                {
                    float u = Mathf.Clamp01(t * 2f - i / (float)n);
                    bits[i].localScale = new Vector3(0.22f, 0.03f, 0.22f) * K * Mathf.Sin(u * Mathf.PI);
                }
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>Bits orbit the tile while climbing (gathering power, silk, gold), then pop.</summary>
        private IEnumerator Spiral(Vector3 at, Color c, int n, float radius, float height, float dur)
        {
            var root = FxNode("Spiral", at);
            var bits = new List<Transform>();
            for (int i = 0; i < n; i++) bits.Add(Prop(root, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.08f * K, Vector3.zero, c, 0.6f));
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                for (int i = 0; i < n; i++)
                {
                    float ang = i / (float)n * Mathf.PI * 2f + t * 9f;
                    float r = radius * (1f - 0.6f * t) * K;
                    bits[i].localPosition = new Vector3(Mathf.Cos(ang) * r, (0.1f + height * t) * K + 0.05f * K * Mathf.Sin(i), Mathf.Sin(ang) * r);
                    bits[i].localScale = Vector3.one * 0.1f * K * (t < 0.85f ? 1f : (1f - t) / 0.15f);
                }
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>Things fall onto the tile from above (snow, rain, crates).</summary>
        private IEnumerator Drop(Vector3 at, Color c, int n, float dur, float size, bool cube)
        {
            var root = FxNode("Drop", at);
            var bits = new List<(Transform t, Vector3 off, float delay, Vector3 s0)>();
            for (int i = 0; i < n; i++)
            {
                float ang = i * 2.399f, rad = 0.65f * ((i * 3) % 7) / 7f;
                var bt = Bit(root, c, size * K, cube: cube);
                bits.Add((bt, new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad) * K, 0.4f * i / n, bt.localScale));
                bt.localScale = Vector3.zero;
            }
            for (float t = 0f; t < 1.4f; t += BoardAnim.Dt / dur)
            {
                foreach (var b in bits)
                {
                    float u = Mathf.Clamp01((t - b.delay) / 1f);
                    b.t.localPosition = b.off + Vector3.up * Mathf.Lerp(1.4f, 0.05f, u * u) * K;
                    b.t.localScale = b.s0 * (u <= 0f ? 0f : u < 0.9f ? 1f : (1f - u) / 0.1f);
                }
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>Spikes (ice, thorns, bones, vines, candles) push up out of the tile and sink back.</summary>
        private IEnumerator Sprout(Vector3 at, Color c, int n, float height, float dur, bool round)
        {
            var root = FxNode("Sprout", at);
            var bits = new List<(Transform t, float h)>();
            for (int i = 0; i < n; i++)
            {
                float ang = i * 2.399f, rad = 0.2f + 0.45f * ((i * 5) % 7) / 7f;
                var b = Prop(root, round ? PrimitiveType.Sphere : PrimitiveType.Capsule, new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad) * K,
                             Vector3.zero, new Vector3(((i * 13) % 21) - 10f, 0f, ((i * 7) % 21) - 10f), c, 0.5f);
                bits.Add((b, height * (0.7f + 0.3f * ((i * 3) % 4) / 4f)));
            }
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float up = t < 0.3f ? Mathf.SmoothStep(0f, 1f, t / 0.3f) : t > 0.75f ? 1f - (t - 0.75f) / 0.25f : 1f;
                foreach (var b in bits)
                {
                    float h = b.h * up * K;
                    b.t.localScale = round ? Vector3.one * h * 0.8f : new Vector3(0.09f * K * up, h * 0.5f, 0.09f * K * up);
                    var p = b.t.localPosition; p.y = round ? h * 0.3f : h * 0.5f; b.t.localPosition = p;
                }
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>A quick glow across the tile's surface.</summary>
        private IEnumerator Flash(Vector3 at, Color c, float radius, float dur)
        {
            var root = FxNode("Flash", at + Vector3.up * 0.02f * K);
            var disc = Prop(root, PrimitiveType.Cylinder, Vector3.zero, Vector3.zero, Vector3.zero, c, 0.7f);
            for (float t = 0f; t < 1f; t += BoardAnim.Dt / dur)
            {
                float r = radius * K * Mathf.Sin(Mathf.Min(1f, t * 1.4f) * Mathf.PI * 0.5f) * (1f - Mathf.Clamp01((t - 0.6f) / 0.4f));
                disc.localScale = new Vector3(r * 2f, 0.01f, r * 2f);
                yield return null;
            }
            Destroy(root.gameObject);
        }

        /// <summary>The fallback: a little twinkle of the faction's color.</summary>
        private IEnumerator Sparkle(Vector3 at, Color c)
        {
            Fx(Burst(at, c, 8, 0.4f, 0.6f, 0.6f, 0.04f));
            yield return Spiral(at, Color.Lerp(c, Color.white, 0.4f), 6, 0.3f, 0.6f, 0.7f);
        }

        /// <summary>The units on a tile work at something (forging, crafting) while the effect plays.</summary>
        private IEnumerator Work(HexCoord tile)
        {
            foreach (var m in UnitMotionsOn(tile).Take(3)) m.Work(Vector3.back, BoardAnim.Clock + 0.9f);
            yield break;
        }
    }
}
