using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>The combat result: both sides' dice, Attack/Defense points and totals, the winner and the losses.</summary>
    internal class CombatScreen
    {
        const long AutoCloseMs = 14000;
        readonly ToolkitUI _ui;
        readonly VisualElement _root, _attacker, _defender;
        readonly Label _title, _where, _result, _losses;
        IVisualElementScheduledItem _autoClose;

        public bool IsOpen { get; private set; }

        public CombatScreen(ToolkitUI ui, VisualElement root)
        {
            _ui = ui;
            _root = root.Q("combat-screen");
            _attacker = root.Q("combat-attacker");
            _defender = root.Q("combat-defender");
            _title = root.Q<Label>("combat-title");
            _where = root.Q<Label>("combat-where");
            _result = root.Q<Label>("combat-result");
            _losses = root.Q<Label>("combat-losses");
            root.Q<Button>("combat-ok").clicked += Close;
            Ui.Hide(_root, true);
        }

        public void Show(BattleReport r, CrittersGameEngine e)
        {
            if (r == null || e == null || r.AttackerPlayerIndex < 0 || r.DefenderPlayerIndex < 0) return;
            var atk = e.Players[r.AttackerPlayerIndex];
            var def = e.Players[r.DefenderPlayerIndex];
            _title.text = r.IsTie ? "A bloody draw" : "Battle";
            _where.text = $"at tile {r.TileCoord}";
            Side(_attacker, atk, "Attacker", r.AttackerDice1, r.AttackerDice2, r.AttackerDiceBonus, r.AttackerUnitAttackSum, "Attack", r.AttackerTotal,
                 !r.IsTie && r.WinnerPlayerIndex == r.AttackerPlayerIndex);
            Side(_defender, def, "Defender", r.DefenderDice1, r.DefenderDice2, r.DefenderDiceBonus, r.DefenderUnitDefenseSum, "Defense", r.DefenderTotal,
                 !r.IsTie && r.WinnerPlayerIndex == r.DefenderPlayerIndex);
            if (r.IsTie) _result.text = "Tie: each side takes 1 HP.";
            else
            {
                var w = e.Players[r.WinnerPlayerIndex];
                _result.text = $"{w.DisplayName} wins and deals {r.WinnerDamageDealt} HP.";
            }
            _losses.text = r.DestroyedUnitNames.Count > 0 ? "Destroyed: " + string.Join(", ", r.DestroyedUnitNames) : "No units were destroyed.";

            IsOpen = true;
            Ui.Hide(_root, false);
            _root.AddToClassList("is-prep");
            _root.schedule.Execute(() => _root.RemoveFromClassList("is-prep")).StartingIn(20);
            _autoClose?.Pause();
            _autoClose = _root.schedule.Execute(Close).StartingIn(AutoCloseMs);
        }

        static void Side(VisualElement box, PlayerState p, string role, int d1, int d2, int bonus, int points, string pointsName, int total, bool winner)
        {
            box.Clear();
            box.EnableInClassList("is-winner", winner);
            var crest = new FactionCrest();
            crest.SetSize("lg");
            crest.SetFaction(p.Faction);
            box.Add(crest);
            box.Add(Ui.Text(p.DisplayName, "combat__name", "t-strong"));
            box.Add(Ui.Text($"{role} · {p.Faction?.Name}", "combat__role"));
            var dice = Ui.El("combat__dice");
            dice.Add(Ui.Text(d1.ToString(), "die", "t-number"));
            if (d2 > 0) dice.Add(Ui.Text(d2.ToString(), "die", "t-number"));
            box.Add(dice);
            string bonusText = bonus == 0 ? "" : (bonus > 0 ? $" +{bonus}" : $" {bonus}");
            box.Add(Ui.Text($"roll{bonusText} + {points} {pointsName}", "combat__math"));
            box.Add(Ui.Text(total.ToString(), "combat__total", "t-number"));
        }

        public void Close()
        {
            IsOpen = false;
            _autoClose?.Pause();
            Ui.Hide(_root, true);
        }
    }

    /// <summary>The end of the game: every player ranked by Authority, the winner in gold.</summary>
    internal class ScoreboardScreen
    {
        readonly ToolkitUI _ui;
        readonly VisualElement _root, _rows;
        readonly Label _winner, _sub;

        public ScoreboardScreen(ToolkitUI ui, VisualElement root)
        {
            _ui = ui;
            _root = root.Q("score-screen");
            _rows = root.Q("score-rows");
            _winner = root.Q<Label>("score-winner");
            _sub = root.Q<Label>("score-sub");
            root.Q<Button>("score-look").clicked += Close;
            root.Q<Button>("score-menu").clicked += () => { Close(); _ = _ui.Session.LeaveAsync(); };
            Ui.Hide(_root, true);
        }

        public void Show(CrittersGameEngine e)
        {
            if (e == null || e.Players.Count == 0) return;
            var w = e.WinnerPlayerIndex >= 0 ? e.Players[e.WinnerPlayerIndex] : e.Players.OrderByDescending(p => p.Authority).First();
            _winner.text = $"{w.DisplayName} wins";
            _sub.text = $"{w.Faction?.Name} reached {w.Authority} Authority in round {e.RoundNumber}.";
            _rows.Clear();
            int rank = 0;
            foreach (var p in e.Players.Where(p => p.Faction != null).OrderByDescending(p => p.Authority))
            {
                rank++;
                var row = Ui.El("score-row", "faction--" + Ui.FactionSlug(p.Faction.Id), p == w ? "is-winner" : "");
                row.Add(Ui.Text(rank.ToString(), "score-row__rank", "t-display-heavy"));
                var crest = new FactionCrest();
                crest.SetFaction(p.Faction);
                row.Add(crest);
                var names = Ui.El("score-row__names");
                names.Add(Ui.Text(p.DisplayName, "score-row__player", "t-strong"));
                names.Add(Ui.Text(p.Faction.Name, "score-row__faction"));
                row.Add(names);
                var bar = Ui.El("score-row__bar");
                bar.Add(Ui.El("score-row__fill", "fill--" + Mathf.Clamp(p.Authority, 0, AuthorityTrack.Goal)));
                row.Add(bar);
                row.Add(Ui.Text(p.Authority.ToString(), "score-row__points", "t-number"));
                _rows.Add(row);
            }
            Ui.Hide(_root, false);
            _root.AddToClassList("is-prep");
            _root.schedule.Execute(() => _root.RemoveFromClassList("is-prep")).StartingIn(20);
        }

        public void Close() => Ui.Hide(_root, true);
    }
}
