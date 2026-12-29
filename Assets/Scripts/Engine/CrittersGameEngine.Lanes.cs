using System.Collections.Generic;
using System.Linq;
using CrittersOfCalamity.Model;
using UnityEngine;

namespace CrittersOfCalamity.Engine
{
    /// <summary>The job a unit does in an All At Once lane battle (from Seas of Calamity). It sets the unit's speed.</summary>
    public enum LaneRole { Follower, Vanguard, Guardian, Scout, Support }

    /// <summary>Where a lane battle's clash is.</summary>
    public enum LaneStep { Place, Spend, Strike, Retreat, Done }

    /// <summary>What a lane decision's option does.</summary>
    public enum LaneOption
    {
        Place, Stop, AutoPlace,
        Pass, Stone, Gold, Halberd, Treatise, Wall, Brass, Helmet,
        Stay, Retreat, RetreatWood
    }

    /// <summary>One strike in a clash, for the battle screen.</summary>
    public class LaneStrike
    {
        public string StrikerId, TargetId, StrikerName, TargetName;
        public bool ByAttacker;
        public int Lane, Damage, Speed;
        public bool Flank, Killed;
    }

    /// <summary>
    /// An All At Once battle (since 0.9.2), after the battle system of Seas of Calamity. The two armies slide into three lanes
    /// (two on a stream). Each lane holds one fighter per side and everyone else waits in reserve. A battle lasts up to 3 clashes
    /// (1 if either side starts with a single unit). Each clash:
    /// 1. Place: starting with the defender, take turns putting a fighter from reserve into an empty lane. Once you have a fighter
    ///    in a lane you may stop. After the first clash survivors stay in their lanes and you only fill gaps.
    /// 2. Spend: starting with the defender, take turns using one thing or passing, until both pass in a row: 1 Stone for +1 Defense
    ///    in one of your lanes, 1 Gold for +2 Attack in one (at most 3 resources a battle), or a battle relic.
    /// 3. Strike: speed 3 first, then 2, then 1; equal speeds strike together. A fighter facing an enemy deals its Attack minus the
    ///    enemy's Defense. With no enemy in its lane it flanks: exactly 1 damage to an enemy fighter, ignoring Defense (Guardians
    ///    must be hit first).
    /// 4. Stay or retreat: the defender decides first, then the attacker. Retreating moves your units 1 tile toward your nearest
    ///    building, onto a tile with no enemy units, and costs a parting hit (1 damage on one of your units) unless you pay 1 Wood.
    /// You win if the enemy retreats or has no units left. After the last clash, whoever dealt more damage wins (a tie goes to the
    /// defender) and the loser retreats with a parting hit. A loser with nowhere to go is trapped: every unit takes 1 damage and
    /// goes back to its nearest building. Terrain: a stream has only 2 lanes; a defender on a ruin has cover (+1 Defense in one
    /// lane each clash).
    /// </summary>
    public class LaneBattleState
    {
        public int LaneCount = 3;
        public UnitInstance[] Atk = new UnitInstance[3], Def = new UnitInstance[3];
        public int Clash = 1, MaxClashes = 3;
        public LaneStep Step = LaneStep.Place;
        public bool AtkStopped, DefStopped, AtkAuto, DefAuto, PlaceDefenderTurn = true;
        public bool SpendDefenderTurn = true;
        public int SpendPassesInRow;
        public int[] AtkAtk = new int[3], AtkDef = new int[3], AtkShield = new int[3];
        public int[] DefAtk = new int[3], DefDef = new int[3], DefShield = new int[3];
        /// <summary>Resources each side has spent in this battle (at most 3).</summary>
        public int AtkSpent, DefSpent;
        public int DamageByAtk, DamageByDef;
        /// <summary>-1 undecided, 0 the attacker won, 1 the defender won, 2 nobody (both wiped out).</summary>
        public int Winner = -1;
        /// <summary>-1 nobody, 0 the attacker retreated, 1 the defender retreated.</summary>
        public int Retreated = -1;
        /// <summary>Retreat step: 0 the defender decides next, 1 the attacker, 2 both have decided.</summary>
        public int RetreatStage;
        /// <summary>The last clash is over and the loser has to leave (it only chooses whether to pay Wood).</summary>
        public bool ForcedRetreat;
        public bool Cover;
        public int SupportLaneAtk = -1, SupportLaneDef = -1, CoverLane = -1;
        public List<LaneStrike> LastStrikes = new List<LaneStrike>();
        public List<string> Lines = new List<string>();
        public List<UnitInstance> AtkLosses = new List<UnitInstance>(), DefLosses = new List<UnitInstance>();
        public Dictionary<UnitInstance, int> HpAtStart = new Dictionary<UnitInstance, int>();
        /// <summary>The clash the strikes in LastStrikes belong to (the screen animates each new set once).</summary>
        public int StrikeSerial;
    }

    public partial class CrittersGameEngine
    {
        public const int LaneSpendCap = 3;

        /// <summary>A lane battle's clash just struck (for the board's damage numbers and the battle screen).</summary>
        public event System.Action<PendingBattleState> OnLaneClash;

        static readonly Dictionary<string, LaneRole> LaneRoles = new Dictionary<string, LaneRole>
        {
            // Curly Tail's Warband
            { "warband", LaneRole.Follower }, { "curly_tail", LaneRole.Vanguard },
            // Horde of Millions
            { "millions", LaneRole.Follower }, { "king_of_the_millions", LaneRole.Support },
            // Platypus Papacy
            { "pilgrim", LaneRole.Follower }, { "crusader", LaneRole.Vanguard }, { "platy_pope", LaneRole.Guardian },
            // Trouble Making Tanukis
            { "tanuki", LaneRole.Follower }, { "band_of_troublemakers", LaneRole.Support },
            // Necro-mouser
            { "skeleton", LaneRole.Follower }, { "necromouser", LaneRole.Support }, { "the_bloat", LaneRole.Guardian },
            { "the_vanguard", LaneRole.Guardian }, { "the_brute", LaneRole.Vanguard },
            // Firestarting Squirrels
            { "squirrel", LaneRole.Follower }, { "pyromaniac", LaneRole.Vanguard },
            // Capybara Caravan
            { "capybara", LaneRole.Follower }, { "capybara_trader", LaneRole.Guardian }, { "riverkeeper", LaneRole.Guardian },
            // Briared Flower
            { "thorned_seed", LaneRole.Follower }, { "blooming_briar", LaneRole.Vanguard },
            // Goat Cabal
            { "goat", LaneRole.Follower }, { "faust", LaneRole.Support }, { "the_midian", LaneRole.Support },
            { "serpentine_sovereign", LaneRole.Guardian }, { "lord_of_war", LaneRole.Vanguard }, { "horned_beast", LaneRole.Guardian },
            // Carnivorous Queen
            { "larvae", LaneRole.Follower }, { "carnivorous_queen", LaneRole.Scout }, { "ensnared", LaneRole.Follower }, { "chrysalis", LaneRole.Guardian },
            // Glacier Kingdom
            { "penguin", LaneRole.Follower }, { "emperor_penguin", LaneRole.Guardian },
            // Chicken Consul
            { "legionary", LaneRole.Guardian }, { "centurion", LaneRole.Vanguard }, { "archer", LaneRole.Scout }, { "cavalry", LaneRole.Vanguard },
            { "bombard", LaneRole.Support }, { "consul", LaneRole.Vanguard }, { "kaiser_rolls", LaneRole.Support },
            // Cockatrice
            { "cockatrice", LaneRole.Vanguard },
            // Toadstool Apothecaries
            { "frog", LaneRole.Follower }, { "toad_alchemist", LaneRole.Support },
            // Shrewd Negotiators
            { "thug", LaneRole.Follower }, { "bandit", LaneRole.Scout }, { "sapper", LaneRole.Scout },
            { "mole_and_shrew", LaneRole.Support }, { "mole", LaneRole.Support }, { "shrew", LaneRole.Scout },
        };

        /// <summary>A unit's lane battle role (a hired or stolen copy keeps its original unit's role).</summary>
        public static LaneRole RoleOf(UnitInstance u) => u == null ? LaneRole.Follower : RoleOf(u.Definition);

        public static LaneRole RoleOf(UnitDef d)
        {
            if (d == null) return LaneRole.Follower;
            if (LaneRoles.TryGetValue(d.ModelId, out var r) || LaneRoles.TryGetValue(d.Id, out r)) return r;
            return d.IsSpecialUnit ? LaneRole.Vanguard : LaneRole.Follower;
        }

        public static int SpeedOf(UnitInstance u) => u == null ? 1 : SpeedOf(u.Definition);

        public static int SpeedOf(UnitDef d)
        {
            switch (RoleOf(d))
            {
                case LaneRole.Scout: return 3;
                case LaneRole.Vanguard: return 2;
                default: return 1;
            }
        }

        public static string RoleBlurb(LaneRole r)
        {
            switch (r)
            {
                case LaneRole.Vanguard: return "Speed 2. Charge: +1 Attack in the first clash of a battle it started.";
                case LaneRole.Guardian: return "Speed 1. Shield: enemies who flank must hit it first.";
                case LaneRole.Scout: return "Speed 3. Strikes first.";
                case LaneRole.Support: return "Speed 1. While one waits in reserve, one of your lanes gets +1 Attack each clash.";
                default: return "Speed 1. Fills a lane.";
            }
        }

        /// <summary>Units that never strike in a lane battle (they can still hold a lane and take hits).</summary>
        static bool LaneNeverStrikes(UnitInstance u) => LaneNeverStrikes(u.Definition);
        public static bool LaneNeverStrikes(UnitDef d) => d != null && (d.Id == "pilgrim" || d.Id == "ensnared" || d.Id == "chrysalis");

        public static bool LaneCanStrike(UnitInstance u) => u != null && !LaneNeverStrikes(u);

        // ------------------------------------------------------------------ sides
        PlayerState LaneSeat(PendingBattleState pb, bool atk) => atk ? pb.Attacker : pb.Defender;
        static UnitInstance[] LaneRow(LaneBattleState L, bool atk) => atk ? L.Atk : L.Def;

        bool LaneAlive(PendingBattleState pb, UnitInstance u, bool atk) =>
            u != null && u.CurrentHP > 0 && u.OwnerPlayerIndex == LaneSeat(pb, atk).PlayerIndex && FindUnitTile(u) != null;

        /// <summary>A side's units still in the battle (in the lanes or in reserve).</summary>
        public List<UnitInstance> LaneSide(PendingBattleState pb, bool atk) =>
            (atk ? pb.AttackerUnits : pb.DefenderUnits).Where(u => LaneAlive(pb, u, atk)).ToList();

        /// <summary>A side's units waiting in reserve.</summary>
        public List<UnitInstance> LaneReserve(PendingBattleState pb, bool atk)
        {
            var row = LaneRow(pb.Lanes, atk);
            return LaneSide(pb, atk).Where(u => !row.Contains(u)).ToList();
        }

        static List<int> LaneEmpty(LaneBattleState L, bool atk)
        {
            var row = LaneRow(L, atk);
            return Enumerable.Range(0, L.LaneCount).Where(i => row[i] == null).ToList();
        }

        static bool LaneHasFighter(LaneBattleState L, bool atk) => LaneRow(L, atk).Take(L.LaneCount).Any(u => u != null);

        void LanePrune(PendingBattleState pb)
        {
            var L = pb.Lanes;
            for (int i = 0; i < 3; i++)
            {
                if (L.Atk[i] != null && (i >= L.LaneCount || !LaneAlive(pb, L.Atk[i], true))) L.Atk[i] = null;
                if (L.Def[i] != null && (i >= L.LaneCount || !LaneAlive(pb, L.Def[i], false))) L.Def[i] = null;
            }
        }

        public static string LaneName(int i, int count) => count == 2 ? (i == 0 ? "left" : "right") : (i == 0 ? "left" : i == 1 ? "middle" : "right");

        /// <summary>A fighter's Attack in its lane this clash (with Charge, Support, spent Gold and relics).</summary>
        public int LaneAttack(PendingBattleState pb, UnitInstance u, bool atk, int lane)
        {
            var L = pb.Lanes;
            var tile = FindUnitTile(u) ?? pb.Tile;
            int a = GetUnitBattleAttack(LaneSeat(pb, atk), tile, u);
            if (lane >= 0)
            {
                a += atk ? L.AtkAtk[lane] : L.DefAtk[lane];
                if ((atk ? L.SupportLaneAtk : L.SupportLaneDef) == lane) a += 1;
            }
            if (atk && L.Clash == 1 && RoleOf(u) == LaneRole.Vanguard) a += 1;   // Charge
            return Mathf.Max(0, a);
        }

        /// <summary>A fighter's Defense in its lane this clash (with cover, spent Stone and relics).</summary>
        public int LaneDefense(PendingBattleState pb, UnitInstance u, bool atk, int lane)
        {
            var L = pb.Lanes;
            var tile = FindUnitTile(u) ?? pb.Tile;
            int d = GetUnitBattleDefense(LaneSeat(pb, atk), tile, u);
            if (lane >= 0)
            {
                d += atk ? L.AtkDef[lane] : L.DefDef[lane];
                if (!atk && L.CoverLane == lane) d += 1;
            }
            return Mathf.Max(0, d);
        }

        // ------------------------------------------------------------------ the battle
        void LaneBegin(PendingBattleState pb)
        {
            var L = new LaneBattleState();
            pb.Lanes = L;
            pb.Report.Lanes = true;
            L.LaneCount = pb.Tile.EffectiveTerrain == TileTerrainType.Stream ? 2 : 3;
            L.Cover = pb.Tile.EffectiveTerrain == TileTerrainType.Ruin;
            L.MaxClashes = pb.AttackerUnits.Count <= 1 || pb.DefenderUnits.Count <= 1 ? 1 : 3;
            foreach (var u in pb.AttackerUnits.Concat(pb.DefenderUnits)) L.HpAtStart[u] = u.CurrentHP;
            BeginRemovalEvent();
            KnockoffBladeRolls(pb);
            string where = L.LaneCount == 2 ? "a stream: only 2 lanes" : L.Cover ? "a ruin: the defender has cover" : "3 lanes";
            LaneLine(pb, $"Battle at {pb.Tile.Coord} ({where}), up to {L.MaxClashes} clash{(L.MaxClashes == 1 ? "" : "es")}.");
            Log($"Lane battle: {pb.Attacker.DisplayName} attacks {pb.Defender.DisplayName} at {pb.Tile.Coord} ({where}).");
        }

        void LaneLine(PendingBattleState pb, string line)
        {
            pb.Lanes.Lines.Add(line);
            if (pb.Lanes.Lines.Count > 60) pb.Lanes.Lines.RemoveAt(0);
        }

        /// <summary>Runs the lane battle until a player has to decide or it is over.</summary>
        void LaneAdvance(PendingBattleState pb)
        {
            var L = pb.Lanes;
            for (int guard = 0; guard < 200 && PendingBattle == pb && pb.CurrentDecision == null; guard++)
            {
                LanePrune(pb);
                switch (L.Step)
                {
                    case LaneStep.Place:
                        if (LanePlaceStep(pb)) return;
                        break;
                    case LaneStep.Spend:
                        if (LaneSpendStep(pb)) return;
                        break;
                    case LaneStep.Strike:
                        LaneStrikeStep(pb);
                        break;
                    case LaneStep.Retreat:
                        if (LaneRetreatStep(pb)) return;
                        break;
                    case LaneStep.Done:
                        LaneFinish(pb);
                        return;
                }
            }
        }

        // ---------- 1. place
        bool LanePlaceStep(PendingBattleState pb)
        {
            var L = pb.Lanes;
            while (true)
            {
                bool atkCan = !L.AtkStopped && LaneReserve(pb, true).Count > 0 && LaneEmpty(L, true).Count > 0;
                bool defCan = !L.DefStopped && LaneReserve(pb, false).Count > 0 && LaneEmpty(L, false).Count > 0;
                if (!atkCan) L.AtkStopped = true;
                if (!defCan) L.DefStopped = true;
                if (L.AtkStopped && L.DefStopped)
                {
                    L.Step = LaneStep.Spend;
                    L.SpendDefenderTurn = true;
                    L.SpendPassesInRow = 0;
                    return false;
                }
                bool def = L.PlaceDefenderTurn;
                if (def && L.DefStopped) def = false;
                if (!def && L.AtkStopped) def = true;
                L.PlaceDefenderTurn = !def;
                bool atk = !def;
                if (atk ? L.AtkAuto : L.DefAuto) { LaneAutoPlaceOne(pb, atk); continue; }
                var d = LanePlaceDecision(pb, atk);
                // nothing to choose: one unit, one lane, and the side has to place
                if (d.Codes.Count(c => c == LaneOption.Place) == 1 && !d.Codes.Contains(LaneOption.Stop))
                {
                    LaneApplyPlace(pb, atk, d.UnitIds[d.Codes.IndexOf(LaneOption.Place)], d.Lanes[d.Codes.IndexOf(LaneOption.Place)]);
                    continue;
                }
                LaneAsk(pb, d);
                return true;
            }
        }

        BattleDecision LanePlaceDecision(PendingBattleState pb, bool atk)
        {
            var L = pb.Lanes;
            var p = LaneSeat(pb, atk);
            var d = new BattleDecision { Kind = BattleDecisionKind.LanePlace, PlayerIndex = p.PlayerIndex, Title = "Place a fighter" };
            var foes = LaneRow(L, !atk);
            var empty = LaneEmpty(L, atk);
            bool canStop = LaneHasFighter(L, atk);
            d.Prompt = $"Clash {L.Clash} of {L.MaxClashes}. You are the {(atk ? "attacker" : "defender")}. Put a fighter from your reserve into an empty lane" +
                       (canStop ? ", or stop and keep the rest in reserve." : ". You need at least one fighter in a lane.");
            foreach (var u in LaneReserve(pb, atk))
                foreach (int i in empty)
                {
                    var foe = foes[i];
                    string vs = foe != null ? $" (facing {foe.Definition.Name})" : "";
                    d.Options.Add($"{u.Definition.Name} ({LaneAttack(pb, u, atk, i)}/{LaneDefense(pb, u, atk, i)}, {u.CurrentHP} HP) into the {LaneName(i, L.LaneCount)} lane{vs}");
                    d.UnitIds.Add(u.InstanceId); d.Lanes.Add(i); d.Codes.Add(LaneOption.Place);
                }
            d.Options.Add("Place the rest for me"); d.UnitIds.Add(""); d.Lanes.Add(-1); d.Codes.Add(LaneOption.AutoPlace);
            if (canStop) { d.Options.Add("Stop placing"); d.UnitIds.Add(""); d.Lanes.Add(-1); d.Codes.Add(LaneOption.Stop); }
            return d;
        }

        void LaneApplyPlace(PendingBattleState pb, bool atk, string unitId, int lane)
        {
            var L = pb.Lanes;
            var u = LaneReserve(pb, atk).FirstOrDefault(x => x.InstanceId == unitId);
            var row = LaneRow(L, atk);
            if (u == null || lane < 0 || lane >= L.LaneCount || row[lane] != null) return;
            row[lane] = u;
            LaneLine(pb, $"{LaneSeat(pb, atk).DisplayName} put {u.Definition.Name} in the {LaneName(lane, L.LaneCount)} lane.");
        }

        /// <summary>The best (unit, lane) for a side to place now: a good match-up against the enemy in that lane.</summary>
        (UnitInstance, int) LaneBestPlacement(PendingBattleState pb, bool atk)
        {
            var L = pb.Lanes;
            var reserve = LaneReserve(pb, atk);
            var empty = LaneEmpty(L, atk);
            if (reserve.Count == 0 || empty.Count == 0) return (null, -1);
            // keep one Support back while others can fight: it lends +1 Attack from reserve
            int supports = reserve.Count(u => RoleOf(u) == LaneRole.Support);
            if (supports > 0 && reserve.Count > supports && !LaneRow(L, atk).Any(u => u != null && RoleOf(u) == LaneRole.Support))
            {
                var keep = reserve.First(u => RoleOf(u) == LaneRole.Support);
                reserve = reserve.Where(u => u != keep).ToList();
            }
            var foes = LaneRow(L, !atk);
            UnitInstance best = null; int bestLane = -1; double bestScore = double.MinValue;
            foreach (var u in reserve)
                foreach (int i in empty)
                {
                    int a = LaneAttack(pb, u, atk, i), df = LaneDefense(pb, u, atk, i);
                    var foe = foes[i];
                    double score;
                    if (foe != null)
                    {
                        int dealt = LaneCanStrike(u) ? Mathf.Max(0, a - LaneDefense(pb, foe, !atk, i)) : 0;
                        int taken = LaneCanStrike(foe) ? Mathf.Max(0, LaneAttack(pb, foe, !atk, i) - df) : 0;
                        score = dealt * 2.0 - taken * (taken >= u.CurrentHP ? 2.0 : 1.0) + (dealt >= foe.CurrentHP ? 2.0 : 0.0) + 1.0;
                    }
                    else score = (LaneCanStrike(u) ? 1.0 : 0.0) + a * 0.5 + df * 0.3;
                    score += u.CurrentHP * 0.2 + SpeedOf(u) * 0.1 + (RoleOf(u) == LaneRole.Guardian ? 0.3 : 0.0) - i * 0.01;
                    if (score > bestScore) { bestScore = score; best = u; bestLane = i; }
                }
            return (best, bestLane);
        }

        void LaneAutoPlaceOne(PendingBattleState pb, bool atk)
        {
            var (u, lane) = LaneBestPlacement(pb, atk);
            if (u == null) { if (atk) pb.Lanes.AtkStopped = true; else pb.Lanes.DefStopped = true; return; }
            LaneApplyPlace(pb, atk, u.InstanceId, lane);
        }

        // ---------- 2. spend
        bool LaneSpendStep(PendingBattleState pb)
        {
            var L = pb.Lanes;
            for (int guard = 0; guard < 40; guard++)
            {
                if (L.SpendPassesInRow >= 2) { L.Step = LaneStep.Strike; return false; }
                bool atk = !L.SpendDefenderTurn;
                L.SpendDefenderTurn = !L.SpendDefenderTurn;
                var d = LaneSpendDecision(pb, atk);
                if (d.Codes.Count <= 1) { L.SpendPassesInRow++; continue; }   // only "Pass": nothing to spend
                LaneAsk(pb, d);
                return true;
            }
            L.Step = LaneStep.Strike;
            return false;
        }

        BattleDecision LaneSpendDecision(PendingBattleState pb, bool atk)
        {
            var L = pb.Lanes;
            var p = LaneSeat(pb, atk);
            var d = new BattleDecision { Kind = BattleDecisionKind.LaneSpend, PlayerIndex = p.PlayerIndex, Title = "Spend" };
            int spent = atk ? L.AtkSpent : L.DefSpent;
            d.Prompt = $"Clash {L.Clash} of {L.MaxClashes}. Use one thing on a lane, or pass. The clash strikes once both of you pass in a row. " +
                       $"Resources spent this battle: {spent} of {LaneSpendCap}.";
            d.Options.Add("Pass"); d.UnitIds.Add(""); d.Lanes.Add(-1); d.Codes.Add(LaneOption.Pass);
            var mine = LaneRow(L, atk);
            var foes = LaneRow(L, !atk);
            bool canRes = spent < LaneSpendCap;
            bool stone = canRes && p.ResourcePile.Contains(ResourceType.Stone);
            bool gold = canRes && p.ResourcePile.Contains(ResourceType.Gold);
            bool halberd = atk && HasTableRelic(p, "iron_halberd");
            bool treatise = !atk && HasTableRelic(p, "political_treatise");
            bool wall = !atk && HasTableRelic(p, "overgrown_wall");
            bool brass = HasTableRelic(p, "brass_shield");
            bool helmet = CanUseHelmet(p, LaneSide(pb, atk));
            System.Action<LaneOption, int, string> add = (code, lane, label) =>
            {
                d.Options.Add($"{label} ({LaneName(lane, L.LaneCount)} lane)");
                d.UnitIds.Add(""); d.Lanes.Add(lane); d.Codes.Add(code);
            };
            for (int i = 0; i < L.LaneCount; i++)
            {
                if (mine[i] == null) continue;
                if (gold) add(LaneOption.Gold, i, $"Pay 1 Gold: {mine[i].Definition.Name} +2 Attack");
                if (stone) add(LaneOption.Stone, i, $"Pay 1 Stone: {mine[i].Definition.Name} +1 Defense");
                if (halberd) add(LaneOption.Halberd, i, $"Iron Halberd: roll a die, half of it (rounded up) is Attack for {mine[i].Definition.Name}");
                if (treatise) add(LaneOption.Treatise, i, $"Political Treatise: roll a die, half of it (rounded up) is Defense for {mine[i].Definition.Name}");
                if (brass) add(LaneOption.Brass, i, $"Brass Shield: {mine[i].Definition.Name} takes 2 less damage this clash");
                if (helmet) add(LaneOption.Helmet, i, $"Anankian Helmet (once a game): {mine[i].Definition.Name} takes 1 less damage this clash");
            }
            if (wall)
                for (int i = 0; i < L.LaneCount; i++)
                    if (foes[i] != null) add(LaneOption.Wall, i, $"Overgrown Wall: roll a die, the enemy {foes[i].Definition.Name} loses half of it (rounded up) in Attack");
            return d;
        }

        void LaneApplySpend(PendingBattleState pb, bool atk, LaneOption code, int lane)
        {
            var L = pb.Lanes;
            var p = LaneSeat(pb, atk);
            var row = LaneRow(L, atk);
            if (lane < 0 || lane >= L.LaneCount) return;
            string who = row[lane] != null ? row[lane].Definition.Name : "the lane";
            string lanes = $"{LaneName(lane, L.LaneCount)} lane";
            switch (code)
            {
                case LaneOption.Gold:
                    if (!p.ResourcePile.Contains(ResourceType.Gold) || (atk ? L.AtkSpent : L.DefSpent) >= LaneSpendCap) return;
                    SpendResources(p, new ResourceCost(gold: 1));
                    if (atk) { L.AtkAtk[lane] += 2; L.AtkSpent++; } else { L.DefAtk[lane] += 2; L.DefSpent++; }
                    LaneLine(pb, $"{p.DisplayName} paid 1 Gold: {who} gets +2 Attack ({lanes}).");
                    break;
                case LaneOption.Stone:
                    if (!p.ResourcePile.Contains(ResourceType.Stone) || (atk ? L.AtkSpent : L.DefSpent) >= LaneSpendCap) return;
                    SpendResources(p, new ResourceCost(stone: 1));
                    if (atk) { L.AtkDef[lane] += 1; L.AtkSpent++; } else { L.DefDef[lane] += 1; L.DefSpent++; }
                    LaneLine(pb, $"{p.DisplayName} paid 1 Stone: {who} gets +1 Defense ({lanes}).");
                    break;
                case LaneOption.Halberd:
                {
                    if (!DiscardTableRelic(p, "iron_halberd")) return;
                    int r = EffectRoll(p.PlayerIndex, "Iron Halberd: half (rounded up) is Attack in one lane"), b = (r + 1) / 2;
                    if (atk) L.AtkAtk[lane] += b; else L.DefAtk[lane] += b;
                    LaneLine(pb, $"{p.DisplayName} used Iron Halberd and rolled {r}: {who} gets +{b} Attack ({lanes}).");
                    break;
                }
                case LaneOption.Treatise:
                {
                    if (!DiscardTableRelic(p, "political_treatise")) return;
                    int r = EffectRoll(p.PlayerIndex, "Political Treatise: half (rounded up) is Defense in one lane"), b = (r + 1) / 2;
                    if (atk) L.AtkDef[lane] += b; else L.DefDef[lane] += b;
                    LaneLine(pb, $"{p.DisplayName} used Political Treatise and rolled {r}: {who} gets +{b} Defense ({lanes}).");
                    break;
                }
                case LaneOption.Wall:
                {
                    var foeRow = LaneRow(L, !atk);
                    if (foeRow[lane] == null || !DiscardTableRelic(p, "overgrown_wall")) return;
                    int r = EffectRoll(p.PlayerIndex, "Overgrown Wall: half (rounded up) comes off an enemy's Attack"), b = (r + 1) / 2;
                    if (atk) L.DefAtk[lane] -= b; else L.AtkAtk[lane] -= b;
                    LaneLine(pb, $"{p.DisplayName} used Overgrown Wall and rolled {r}: the enemy {foeRow[lane].Definition.Name} gets -{b} Attack ({lanes}).");
                    break;
                }
                case LaneOption.Brass:
                    if (!DiscardTableRelic(p, "brass_shield")) return;
                    if (atk) L.AtkShield[lane] += 2; else L.DefShield[lane] += 2;
                    LaneLine(pb, $"{p.DisplayName} used Brass Shield: {who} takes 2 less damage this clash ({lanes}).");
                    break;
                case LaneOption.Helmet:
                    if (!CanUseHelmet(p, LaneSide(pb, atk))) return;
                    p.NecroHelmetUsed = true;
                    if (atk) L.AtkShield[lane] += 1; else L.DefShield[lane] += 1;
                    LaneLine(pb, $"{p.DisplayName} used the Anankian Helmet: {who} takes 1 less damage this clash ({lanes}).");
                    break;
            }
        }

        // ---------- 3. strike
        void LaneStrikeStep(PendingBattleState pb)
        {
            var L = pb.Lanes;
            L.LastStrikes.Clear();
            L.StrikeSerial++;
            LaneClashBonuses(pb);
            for (int speed = 3; speed >= 1; speed--)
            {
                var hits = new List<(UnitInstance striker, bool byAtk, UnitInstance target, int lane, int dmg, bool flank)>();
                foreach (bool atk in new[] { true, false })
                {
                    var row = LaneRow(L, atk);
                    var foes = LaneRow(L, !atk);
                    for (int i = 0; i < L.LaneCount; i++)
                    {
                        var f = row[i];
                        if (f == null || !LaneAlive(pb, f, atk) || SpeedOf(f) != speed || !LaneCanStrike(f)) continue;
                        var foe = foes[i] != null && LaneAlive(pb, foes[i], !atk) ? foes[i] : null;
                        if (foe != null)
                        {
                            int dmg = Mathf.Max(0, LaneAttack(pb, f, atk, i) - LaneDefense(pb, foe, !atk, i));
                            hits.Add((f, atk, foe, i, dmg, false));
                        }
                        else
                        {
                            // flank: exactly 1 damage to an enemy fighter, ignoring Defense; Guardians are hit first
                            var targets = Enumerable.Range(0, L.LaneCount).Where(k => foes[k] != null && LaneAlive(pb, foes[k], !atk)).ToList();
                            if (targets.Count == 0) continue;
                            var guards = targets.Where(k => RoleOf(foes[k]) == LaneRole.Guardian).ToList();
                            if (guards.Count > 0) targets = guards;
                            int pick = targets.OrderBy(k => foes[k].CurrentHP).ThenByDescending(k => LaneAttack(pb, foes[k], !atk, k)).First();
                            hits.Add((f, atk, foes[pick], pick, 1, true));
                        }
                    }
                }
                if (hits.Count == 0) continue;
                // everyone of this speed strikes at the same time; a lane's shield soaks damage up to its value this clash
                var shieldLeft = new Dictionary<(bool, int), int>();
                for (int i = 0; i < L.LaneCount; i++) { shieldLeft[(true, i)] = L.AtkShield[i]; shieldLeft[(false, i)] = L.DefShield[i]; }
                foreach (var h in hits)
                {
                    int dmg = h.dmg;
                    var key = (!h.byAtk, h.lane);
                    int soak = Mathf.Min(dmg, shieldLeft[key]);
                    shieldLeft[key] -= soak; dmg -= soak;
                    var strike = new LaneStrike
                    {
                        StrikerId = h.striker.InstanceId, TargetId = h.target.InstanceId, StrikerName = h.striker.Definition.Name, TargetName = h.target.Definition.Name,
                        ByAttacker = h.byAtk, Lane = h.lane, Damage = dmg, Speed = speed, Flank = h.flank
                    };
                    if (dmg > 0)
                    {
                        bool killed = LaneHurt(pb, h.target, dmg, LaneSeat(pb, h.byAtk).PlayerIndex, h.byAtk ? L.DefLosses : L.AtkLosses);
                        strike.Killed = killed;
                        if (h.byAtk) L.DamageByAtk += dmg; else L.DamageByDef += dmg;
                    }
                    L.LastStrikes.Add(strike);
                    string by = $"{(h.byAtk ? pb.Attacker : pb.Defender).DisplayName}'s {h.striker.Definition.Name}";
                    LaneLine(pb, dmg <= 0
                        ? $"{by} couldn't get through {h.target.Definition.Name}'s Defense{(soak > 0 ? $" ({soak} blocked)" : "")}."
                        : $"{by} {(h.flank ? "flanked" : "struck")} {h.target.Definition.Name} for {dmg}{(soak > 0 ? $" ({soak} blocked)" : "")}{(strike.Killed ? ", removing it" : "")}.");
                }
                // shields soak once per clash: keep what's left for the slower strikes
                for (int i = 0; i < L.LaneCount; i++) { L.AtkShield[i] = shieldLeft[(true, i)]; L.DefShield[i] = shieldLeft[(false, i)]; }
                LanePrune(pb);
            }
            Log($"Clash {L.Clash}: {pb.Attacker.DisplayName} has dealt {L.DamageByAtk} damage, {pb.Defender.DisplayName} {L.DamageByDef}.");
            OnLaneClash?.Invoke(pb);

            bool atkLeft = LaneSide(pb, true).Count > 0, defLeft = LaneSide(pb, false).Count > 0;
            if (!atkLeft || !defLeft)
            {
                L.Winner = !atkLeft && !defLeft ? 2 : atkLeft ? 0 : 1;
                L.Step = LaneStep.Done;
                return;
            }
            if (L.Clash >= L.MaxClashes) { LaneLastClashOver(pb); return; }
            L.Step = LaneStep.Retreat;
            L.RetreatStage = 0;
        }

        /// <summary>This clash's free bonuses: Support from reserve, cover on a ruin.</summary>
        void LaneClashBonuses(PendingBattleState pb)
        {
            var L = pb.Lanes;
            L.SupportLaneAtk = LaneSupportLane(pb, true);
            L.SupportLaneDef = LaneSupportLane(pb, false);
            L.CoverLane = -1;
            if (L.Cover)
            {
                // the defender's cover goes to the lane facing the strongest attacker
                int best = -1, bestA = -1;
                for (int i = 0; i < L.LaneCount; i++)
                    if (L.Def[i] != null)
                    {
                        int a = L.Atk[i] != null ? LaneAttack(pb, L.Atk[i], true, i) : 0;
                        if (a > bestA) { bestA = a; best = i; }
                    }
                L.CoverLane = best;
            }
        }

        int LaneSupportLane(PendingBattleState pb, bool atk)
        {
            var L = pb.Lanes;
            if (!LaneReserve(pb, atk).Any(u => RoleOf(u) == LaneRole.Support)) return -1;
            var row = LaneRow(L, atk);
            var foes = LaneRow(L, !atk);
            int best = -1; double bestScore = double.MinValue;
            for (int i = 0; i < L.LaneCount; i++)
            {
                if (row[i] == null || !LaneCanStrike(row[i])) continue;
                double s = foes[i] != null ? 2 + LaneAttack(pb, row[i], atk, i) - LaneDefense(pb, foes[i], !atk, i) * 0.5 : 1;
                if (s > bestScore) { bestScore = s; best = i; }
            }
            return best;
        }

        /// <summary>Deals lane damage to one unit (Thorn Armor, the Split, removal). True if it was removed.</summary>
        bool LaneHurt(PendingBattleState pb, UnitInstance u, int dmg, int killerSeat, List<UnitInstance> losses)
        {
            var tile = FindUnitTile(u) ?? pb.Tile;
            var owner = Players[u.OwnerPlayerIndex];
            int left = dmg;
            if (owner.Faction.Id == FactionId.BriaredFlower && u.Definition.Id == "blooming_briar")
                while (left > 0 && u.Thorns > 0) { u.Thorns--; left--; Log($"Blooming Briar shed 1 Thorn via Thorn Armor ({u.Thorns} Thorns remaining)."); }
            if (left <= 0) return false;
            int hit = QueenCarapace(u, left);
            u.CurrentHP -= hit;
            if (u.Definition.Id == "mole_and_shrew" && hit > 0) u.CurrentHP = 0;   // any HP damage splits the duo (The Split)
            if (u.CurrentHP > 0) return false;
            pb.Report.DestroyedUnitNames.Add(u.Definition.Name);
            losses.Add(u);
            RemoveUnitFromBoard(tile, u, killerSeat);
            return true;
        }

        // ---------- 4. stay or retreat
        bool LaneRetreatStep(PendingBattleState pb)
        {
            var L = pb.Lanes;
            while (L.RetreatStage < 2)
            {
                bool atk = L.RetreatStage == 1;   // the defender decides first
                L.RetreatStage++;
                if (LaneRetreatTile(pb, atk) == null) continue;   // nowhere to go: it has to stay
                LaneAsk(pb, LaneRetreatDecision(pb, atk, false));
                return true;
            }
            LaneNextClash(pb);
            return false;
        }

        BattleDecision LaneRetreatDecision(PendingBattleState pb, bool atk, bool forced)
        {
            var L = pb.Lanes;
            var p = LaneSeat(pb, atk);
            var dest = LaneRetreatTile(pb, atk);
            var d = new BattleDecision { Kind = BattleDecisionKind.LaneRetreat, PlayerIndex = p.PlayerIndex, Title = forced ? "Retreat" : "Stay or retreat" };
            d.Prompt = forced
                ? $"You lost the battle ({(atk ? L.DamageByAtk : L.DamageByDef)} damage to {(atk ? L.DamageByDef : L.DamageByAtk)}). Your units retreat 1 tile toward your nearest building, and one of them takes a parting hit unless you pay 1 Wood."
                : $"Clash {L.Clash} of {L.MaxClashes} is over. Damage so far: you {(atk ? L.DamageByAtk : L.DamageByDef)}, them {(atk ? L.DamageByDef : L.DamageByAtk)}. " +
                  $"Stay for the next clash, or retreat 1 tile toward your nearest building and give up the battle. Retreating costs a parting hit (1 damage on one of your units) unless you pay 1 Wood.";
            if (!forced) { d.Options.Add("Stay and fight"); d.UnitIds.Add(""); d.Lanes.Add(-1); d.Codes.Add(LaneOption.Stay); }
            d.Options.Add(forced ? "Retreat (parting hit)" : "Retreat (parting hit)"); d.UnitIds.Add(""); d.Lanes.Add(-1); d.Codes.Add(LaneOption.Retreat);
            if (p.ResourcePile.Contains(ResourceType.Wood)) { d.Options.Add("Pay 1 Wood: retreat with no parting hit"); d.UnitIds.Add(""); d.Lanes.Add(-1); d.Codes.Add(LaneOption.RetreatWood); }
            return d;
        }

        void LaneNextClash(PendingBattleState pb)
        {
            var L = pb.Lanes;
            L.Clash++;
            for (int i = 0; i < 3; i++) { L.AtkAtk[i] = L.AtkDef[i] = L.AtkShield[i] = L.DefAtk[i] = L.DefDef[i] = L.DefShield[i] = 0; }
            L.AtkStopped = L.DefStopped = L.AtkAuto = L.DefAuto = false;
            L.PlaceDefenderTurn = true;
            L.Step = LaneStep.Place;
            LaneLine(pb, $"Clash {L.Clash}.");
        }

        /// <summary>After the last clash: whoever dealt more damage wins (a tie goes to the defender), and the loser retreats.</summary>
        void LaneLastClashOver(PendingBattleState pb)
        {
            var L = pb.Lanes;
            L.Winner = L.DamageByAtk > L.DamageByDef ? 0 : 1;
            bool loserAtk = L.Winner == 1;
            LaneLine(pb, $"After {L.Clash} clash{(L.Clash == 1 ? "" : "es")}: {pb.Attacker.DisplayName} dealt {L.DamageByAtk}, {pb.Defender.DisplayName} dealt {L.DamageByDef}. " +
                         $"{LaneSeat(pb, !loserAtk).DisplayName} wins{(L.DamageByAtk == L.DamageByDef ? " (a tie goes to the defender)" : "")}.");
            if (LaneRetreatTile(pb, loserAtk) == null) { LaneTrapped(pb, loserAtk); L.Step = LaneStep.Done; return; }
            if (LaneSeat(pb, loserAtk).ResourcePile.Contains(ResourceType.Wood))
            {
                L.ForcedRetreat = true;
                L.Step = LaneStep.Retreat;
                L.RetreatStage = 2;
                LaneAsk(pb, LaneRetreatDecision(pb, loserAtk, true));
                return;
            }
            LaneDoRetreat(pb, loserAtk, false);
            L.Step = LaneStep.Done;
        }

        /// <summary>Where a side would retreat to: 1 tile closer to its nearest building with no enemy units and room for the movers.</summary>
        public HexTileState LaneRetreatTile(PendingBattleState pb, bool atk)
        {
            var p = LaneSeat(pb, atk);
            var movers = LaneMovers(pb, atk);
            if (movers.Count == 0) return null;
            var homes = Board.Values.Where(t => t.Building != null && t.Building.OwnerPlayerIndex == p.PlayerIndex).Select(t => t.Coord).ToList();
            System.Func<HexCoord, int> dist = c => homes.Count == 0 ? 0 : homes.Min(h => HexCoord.Distance(h, c));
            int here = dist(pb.Tile.Coord);
            HexTileState best = null; int bestD = int.MaxValue;
            foreach (var n in pb.Tile.Coord.GetNeighbors())
            {
                if (!Board.TryGetValue(n, out var t)) continue;
                if (HasEnemyUnits(t, p.PlayerIndex) || RoomOnTile(t, p.PlayerIndex) < movers.Count) continue;
                int dn = dist(n);
                if (homes.Count > 0 && here > 0 && dn >= here) continue;   // must get closer to home (from a home tile, any neighbor)
                if (dn < bestD) { bestD = dn; best = t; }
            }
            return best;
        }

        List<UnitInstance> LaneMovers(PendingBattleState pb, bool atk) =>
            LaneSide(pb, atk).Where(u => pb.Tile.Units.Contains(u) && !IsRooted(u) && !u.Frozen && CanBeMovedByEnemyEffect(u)).ToList();

        /// <summary>A side retreats: parting hit (unless it paid Wood), then its units step back toward home.</summary>
        void LaneDoRetreat(PendingBattleState pb, bool atk, bool wood)
        {
            var L = pb.Lanes;
            var p = LaneSeat(pb, atk);
            var dest = LaneRetreatTile(pb, atk);
            if (wood && p.ResourcePile.Contains(ResourceType.Wood)) { SpendResources(p, new ResourceCost(wood: 1)); LaneLine(pb, $"{p.DisplayName} paid 1 Wood to slip away without a parting hit."); }
            else
            {
                // the parting hit lands where it hurts least: a unit that survives it if there is one, a basic one first
                var side = LaneSide(pb, atk);
                var victim = side.OrderByDescending(u => u.CurrentHP >= 2 ? 1 : 0).ThenBy(u => u.Definition.IsSpecialUnit ? 1 : 0).ThenByDescending(u => u.CurrentHP).FirstOrDefault();
                if (victim != null)
                {
                    bool gone = LaneHurt(pb, victim, 1, LaneSeat(pb, !atk).PlayerIndex, atk ? L.AtkLosses : L.DefLosses);
                    if (atk) L.DamageByDef += 1; else L.DamageByAtk += 1;
                    LaneLine(pb, $"Parting hit: {p.DisplayName}'s {victim.Definition.Name} takes 1 damage{(gone ? " and is removed" : "")}.");
                }
            }
            dest = LaneRetreatTile(pb, atk) ?? dest;
            var movers = LaneMovers(pb, atk);
            if (dest != null && movers.Count > 0)
            {
                RelocateUnits(pb.Tile, dest, movers);
                LaneLine(pb, $"{p.DisplayName} retreated to {dest.Coord}.");
                Log($"{p.DisplayName} retreated from the battle at {pb.Tile.Coord} to {dest.Coord}.");
            }
            var row = LaneRow(L, atk);
            for (int i = 0; i < 3; i++) if (row[i] != null && !pb.Tile.Units.Contains(row[i])) row[i] = null;   // gone from the lanes
            L.Retreated = atk ? 0 : 1;
            if (L.Winner < 0) L.Winner = atk ? 1 : 0;
            L.Step = LaneStep.Done;
        }

        /// <summary>A loser with nowhere to retreat: every unit takes 1 damage and goes back to its nearest building.</summary>
        void LaneTrapped(PendingBattleState pb, bool atk)
        {
            var L = pb.Lanes;
            var p = LaneSeat(pb, atk);
            LaneLine(pb, $"{p.DisplayName} is trapped: every unit takes 1 damage and goes back to its nearest building.");
            foreach (var u in LaneSide(pb, atk).ToList())
            {
                LaneHurt(pb, u, 1, LaneSeat(pb, !atk).PlayerIndex, atk ? L.AtkLosses : L.DefLosses);
                if (atk) L.DamageByDef += 1; else L.DamageByAtk += 1;
            }
            foreach (var u in LaneMovers(pb, atk))
            {
                var home = Board.Values.Where(t => t.Building != null && t.Building.OwnerPlayerIndex == p.PlayerIndex && t != pb.Tile && !HasEnemyUnits(t, p.PlayerIndex) && RoomOnTile(t, p.PlayerIndex) > 0)
                                       .OrderBy(t => HexCoord.Distance(t.Coord, pb.Tile.Coord)).FirstOrDefault();
                if (home != null) RelocateUnits(pb.Tile, home, new List<UnitInstance> { u }, TravelKind.Walk);
            }
            Log($"{p.DisplayName} was trapped at {pb.Tile.Coord}: its units took 1 damage each and went home.");
        }

        // ---------- decisions
        void LaneAsk(PendingBattleState pb, BattleDecision d)
        {
            pb.CurrentDecision = d;
            OnBattleDecisionRequired?.Invoke(d);
            OnStateChanged?.Invoke();
        }

        /// <summary>A lane decision was answered: 2 + option index, or 0 / 1 (pass, stop, stay or the default).</summary>
        void LaneAnswer(PendingBattleState pb, BattleDecision d, int answer)
        {
            var L = pb.Lanes;
            if (L == null) return;
            bool atk = d.PlayerIndex == pb.Attacker.PlayerIndex;
            int idx = answer >= 2 && answer - 2 < d.Codes.Count ? answer - 2 : -1;
            if (idx < 0)
            {
                // a plain "no" picks the do-nothing option; anything else lets the game choose
                var fallback = d.Kind == BattleDecisionKind.LanePlace ? (d.Codes.Contains(LaneOption.Stop) ? LaneOption.Stop : LaneOption.AutoPlace)
                             : d.Kind == BattleDecisionKind.LaneSpend ? LaneOption.Pass
                             : d.Codes.Contains(LaneOption.Stay) ? LaneOption.Stay : LaneOption.Retreat;
                idx = d.Codes.IndexOf(fallback);
                if (idx < 0) idx = 0;
            }
            var code = d.Codes[idx];
            int lane = d.Lanes[idx];
            switch (d.Kind)
            {
                case BattleDecisionKind.LanePlace:
                    if (code == LaneOption.Stop) { if (atk) L.AtkStopped = true; else L.DefStopped = true; LaneLine(pb, $"{Players[d.PlayerIndex].DisplayName} holds the rest in reserve."); }
                    else if (code == LaneOption.AutoPlace) { if (atk) L.AtkAuto = true; else L.DefAuto = true; LaneAutoPlaceOne(pb, atk); }
                    else LaneApplyPlace(pb, atk, d.UnitIds[idx], lane);
                    break;
                case BattleDecisionKind.LaneSpend:
                    if (code == LaneOption.Pass) L.SpendPassesInRow++;
                    else { LaneApplySpend(pb, atk, code, lane); L.SpendPassesInRow = 0; }
                    break;
                case BattleDecisionKind.LaneRetreat:
                    if (code == LaneOption.Stay) { LaneLine(pb, $"{Players[d.PlayerIndex].DisplayName} stays."); break; }
                    LaneDoRetreat(pb, atk, code == LaneOption.RetreatWood);
                    break;
            }
        }

        /// <summary>A sensible answer to a lane decision (the "place the rest for me" choice, the simulator's bots).</summary>
        public int SuggestLaneAnswer(BattleDecision d)
        {
            var pb = PendingBattle;
            if (pb == null || pb.Lanes == null || d == null || d.Codes.Count == 0) return 0;
            var L = pb.Lanes;
            bool atk = d.PlayerIndex == pb.Attacker.PlayerIndex;
            var p = Players[d.PlayerIndex];
            switch (d.Kind)
            {
                case BattleDecisionKind.LanePlace:
                {
                    var (u, lane) = LaneBestPlacement(pb, atk);
                    if (u != null)
                        for (int i = 0; i < d.Codes.Count; i++)
                            if (d.Codes[i] == LaneOption.Place && d.UnitIds[i] == u.InstanceId && d.Lanes[i] == lane) return 2 + i;
                    int stop = d.Codes.IndexOf(LaneOption.Stop);
                    return 2 + (stop >= 0 ? stop : d.Codes.IndexOf(LaneOption.AutoPlace));
                }
                case BattleDecisionKind.LaneSpend:
                {
                    var mine = LaneRow(L, atk); var foes = LaneRow(L, !atk);
                    int best = -1; double bestGain = 0.9;
                    for (int i = 0; i < d.Codes.Count; i++)
                    {
                        int k = d.Lanes[i];
                        if (k < 0 || mine[k] == null) continue;
                        var me = mine[k]; var foe = foes[k];
                        int myA = LaneAttack(pb, me, atk, k), myD = LaneDefense(pb, me, atk, k);
                        int foeA = foe != null && LaneCanStrike(foe) ? LaneAttack(pb, foe, !atk, k) : (foe == null ? 0 : 0);
                        int foeD = foe != null ? LaneDefense(pb, foe, !atk, k) : 0;
                        double gain = 0;
                        switch (d.Codes[i])
                        {
                            case LaneOption.Gold: if (foe != null && LaneCanStrike(me)) gain = Mathf.Min(2, Mathf.Max(0, myA + 2 - foeD) - Mathf.Max(0, myA - foeD)) + (myA + 2 - foeD >= foe.CurrentHP && myA - foeD < foe.CurrentHP ? 2 : 0) - 0.6; break;
                            case LaneOption.Stone: if (foe != null) gain = (foeA - myD > 0 ? 1 : 0) + (foeA - myD >= me.CurrentHP && foeA - myD - 1 < me.CurrentHP ? 2 : 0) - 0.6; break;
                            case LaneOption.Halberd: if (foe != null && LaneCanStrike(me)) gain = 1.5; break;
                            case LaneOption.Treatise: if (foe != null && foeA > myD) gain = 1.5; break;
                            case LaneOption.Wall: if (foe != null && foeA > 0) gain = 1.5; break;
                            case LaneOption.Brass: if (foe != null && foeA - myD >= 2) gain = 1.8; break;
                            case LaneOption.Helmet: if (foe != null && foeA - myD >= me.CurrentHP) gain = 1.6; break;
                        }
                        if (gain > bestGain) { bestGain = gain; best = i; }
                    }
                    return 2 + (best >= 0 ? best : d.Codes.IndexOf(LaneOption.Pass));
                }
                default:
                {
                    // retreat when clearly losing; pay Wood to slip away when there's Wood to spare
                    int wood = d.Codes.IndexOf(LaneOption.RetreatWood), ret = d.Codes.IndexOf(LaneOption.Retreat), stay = d.Codes.IndexOf(LaneOption.Stay);
                    int mineHp = LaneSide(pb, atk).Sum(u => u.CurrentHP), theirHp = LaneSide(pb, !atk).Sum(u => u.CurrentHP);
                    int myDmg = atk ? L.DamageByAtk : L.DamageByDef, theirDmg = atk ? L.DamageByDef : L.DamageByAtk;
                    bool losing = stay < 0 || (theirDmg - myDmg >= 2 && mineHp <= theirHp) || mineHp * 2 < theirHp;
                    if (!losing) return 2 + stay;
                    return 2 + (wood >= 0 ? wood : ret);
                }
            }
        }

        // ---------- the end
        void LaneFinish(PendingBattleState pb)
        {
            var L = pb.Lanes;
            var r = pb.Report;
            var attacker = pb.Attacker; var defender = pb.Defender;
            if (L.Winner < 0) L.Winner = L.DamageByAtk > L.DamageByDef ? 0 : 1;
            r.Clashes = L.Clash;
            r.Retreated = L.Retreated;
            r.AttackerTotal = L.DamageByAtk;
            r.DefenderTotal = L.DamageByDef;
            r.AttackerUnitAttackSum = L.DamageByAtk;
            r.DefenderUnitDefenseSum = L.DamageByDef;
            r.LaneLines = new List<string>(L.Lines);
            pb.DamageToAttacker = L.DamageByDef;
            pb.DamageToDefender = L.DamageByAtk;
            if (L.Winner == 2)
            {
                r.IsTie = true; r.WinnerPlayerIndex = -1; r.LoserPlayerIndex = -1;
                r.WinnerDamageDealt = L.DamageByAtk; r.MandatoryLoserDamageDealt = L.DamageByDef;
            }
            else
            {
                pb.AttackerWon = L.Winner == 0;
                r.WinnerPlayerIndex = (pb.AttackerWon ? attacker : defender).PlayerIndex;
                r.LoserPlayerIndex = (pb.AttackerWon ? defender : attacker).PlayerIndex;
                r.WinnerDamageDealt = pb.AttackerWon ? L.DamageByAtk : L.DamageByDef;
                r.MandatoryLoserDamageDealt = pb.AttackerWon ? L.DamageByDef : L.DamageByAtk;
            }
            LaneLine(pb, L.Winner == 2 ? "Both sides were wiped out: nobody wins." : $"{Players[r.WinnerPlayerIndex].DisplayName} wins the battle.");
            r.LaneLines = new List<string>(L.Lines);

            // what the dice battle did once the damage was dealt
            if (attacker.Faction.Id != FactionId.ToadstoolApothecaries) FrogBattleDeaths(pb.Tile, L.AtkLosses, defender.PlayerIndex);
            FrogBattleDeaths(pb.Tile, L.DefLosses, attacker.PlayerIndex);
            QueenBattleRemovals(attacker, pb.AttackerUnits, L.DefLosses);
            QueenBattleRemovals(defender, pb.DefenderUnits, L.AtkLosses);
            ScoreCrusaderBattleRemovals(attacker, pb.AttackerUnits, defender, L.DefLosses);
            ScoreCrusaderBattleRemovals(defender, pb.DefenderUnits, attacker, L.AtkLosses);
            var toads = L.HpAtStart.Where(kv => kv.Key.Definition.Id == "toad_alchemist").ToDictionary(kv => kv.Key, kv => kv.Value);
            if (toads.Count > 0) ToxicHide(pb, toads);
            NegotiatorAfterDamage(pb);

            // Quick Feet: the Tanukis took damage with 2 or more Tanukis on the tile and are still there
            pb.QuickFeetEligiblePlayerIndex = -1;
            var tanuki = attacker.Faction.Id == FactionId.TroubleMakingTanukis ? attacker : defender.Faction.Id == FactionId.TroubleMakingTanukis ? defender : null;
            if (tanuki != null)
            {
                var tk = L.HpAtStart.Keys.Where(u => u.OwnerPlayerIndex == tanuki.PlayerIndex && u.Definition.Id == "tanuki").ToList();
                bool hurt = tk.Any(u => u.CurrentHP < L.HpAtStart[u]);
                bool still = pb.Tile.Units.Any(u => u.OwnerPlayerIndex == tanuki.PlayerIndex);
                bool safe = pb.Tile.Coord.GetNeighbors().Any(n => Board.ContainsKey(n) && !Board[n].Units.Any(u => u.OwnerPlayerIndex != tanuki.PlayerIndex));
                if (tk.Count >= 2 && hurt && still && safe) pb.QuickFeetEligiblePlayerIndex = tanuki.PlayerIndex;
            }
            L.Step = LaneStep.Done;
            pb.Stage = PendingBattleStage.QuickFeetWindow;
        }
    }
}
