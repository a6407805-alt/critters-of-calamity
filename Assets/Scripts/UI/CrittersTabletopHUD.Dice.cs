using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Visuals;

namespace CrittersOfCalamity.UI
{
    /// <summary>
    /// The battle dice: once both sides have clicked Roll, both dice tumble on screen for 3 seconds and then land.
    /// Popups that the battle raises meanwhile (decisions, the result, choices) wait until the dice have landed.
    /// </summary>
    public partial class CrittersTabletopHUD
    {
        private const float DiceTumbleSeconds = 3f;
        private GameObject _diceOverlay;
        private Text _diceTitle, _diceAtkFace, _diceDefFace, _diceAtkName, _diceDefName;
        private bool _diceRolling;
        private readonly List<Action> _afterDice = new List<Action>();

        private void BuildDiceOverlay(Transform canvasParent)
        {
            var panel = CreatePanel(canvasParent, "DiceOverlay", new Vector2(0.33f, 0.40f), new Vector2(0.67f, 0.68f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.08f, 0.07f, 0.12f, 0.97f));
            _diceOverlay = panel.gameObject;
            _diceTitle = CreateText(panel, "Title", "BATTLE DICE", 22, TextAnchor.MiddleCenter,
                new Vector2(0.03f, 0.80f), new Vector2(0.97f, 0.97f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            _diceAtkFace = DieFace(panel, "AtkDie", 0.12f);
            _diceDefFace = DieFace(panel, "DefDie", 0.58f);
            _diceAtkName = CreateText(panel, "AtkName", "", 15, TextAnchor.MiddleCenter,
                new Vector2(0.04f, 0.05f), new Vector2(0.48f, 0.22f), Vector2.zero, Vector2.zero, Color.white);
            _diceDefName = CreateText(panel, "DefName", "", 15, TextAnchor.MiddleCenter,
                new Vector2(0.52f, 0.05f), new Vector2(0.96f, 0.22f), Vector2.zero, Vector2.zero, Color.white);
            _diceOverlay.SetActive(false);
        }

        private Text DieFace(RectTransform parent, string name, float x)
        {
            var box = CreatePanel(parent, name, new Vector2(x, 0.27f), new Vector2(x + 0.30f, 0.76f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, Palette.FromHex("#F4ECD8"));
            return CreateText(box, "Face", "?", 48, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.FromHex("#2A2030"));
        }

        // ---- Single dice rolled for effects (looting, relic cards, Greed...) ----
        private const float EffectRollSeconds = 1.6f;
        private readonly Queue<(int seat, string what, int sides, int result)> _effectRolls = new Queue<(int, string, int, int)>();
        private bool _effectRollRunning;

        /// <summary>Every die an effect rolls is shown on screen: one die tumbles and lands, with what it was for.
        /// Rolls made while the battle dice are on screen wait their turn.</summary>
        private void QueueEffectRoll(int seat, string what, int sides, int result)
        {
            if (_diceOverlay == null || InTutorial) return;
            if (what != null && what.StartsWith("Looting")) return;   // looting shows on the board instead (the dig or the fishing)
            _effectRolls.Enqueue((seat, what, sides, result));
            if (!_effectRollRunning) StartCoroutine(RunEffectRolls());
        }

        private IEnumerator RunEffectRolls()
        {
            _effectRollRunning = true;
            while (_effectRolls.Count > 0)
            {
                while (_diceRolling) yield return null;   // let the battle dice finish first
                var roll = _effectRolls.Dequeue();
                _diceRolling = true;
                var atkBox = _diceAtkFace.transform.parent as RectTransform;
                var defBox = _diceDefFace.transform.parent.gameObject;
                var oldMin = atkBox.anchorMin; var oldMax = atkBox.anchorMax;
                atkBox.anchorMin = new Vector2(0.35f, oldMin.y); atkBox.anchorMax = new Vector2(0.65f, oldMax.y);
                defBox.SetActive(false);
                _diceDefName.text = "";
                string who = roll.seat >= 0 && roll.seat < _engine.Players.Count ? _engine.Players[roll.seat].DisplayName : "";
                _diceAtkName.rectTransform.anchorMax = new Vector2(0.96f, 0.22f);
                _diceAtkName.text = roll.what;
                _diceTitle.text = (who.Length > 0 ? who + " rolls" : "Rolling") + (roll.sides == 3 ? " (1 to 3)..." : roll.sides == 4 ? " (0 to 3)..." : " a die...");
                _diceOverlay.transform.SetAsLastSibling();
                _diceOverlay.SetActive(true);
                float t = 0f, nextFace = 0f;
                while (t < EffectRollSeconds - 0.5f)
                {
                    if (t >= nextFace)
                    {
                        _diceAtkFace.text = (UnityEngine.Random.Range(1, roll.sides + 1) - (roll.sides == 4 ? 1 : 0)).ToString();   // the 4-sided Knockoff die reads 0 to 3
                        nextFace = t + Mathf.Lerp(0.06f, 0.25f, t / EffectRollSeconds);
                    }
                    atkBox.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 22f) * 14f * (1f - t / EffectRollSeconds));
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
                atkBox.localRotation = Quaternion.identity;
                int shown = roll.sides == 4 ? roll.result - 1 : roll.result;
                _diceAtkFace.text = shown.ToString();
                _diceTitle.text = (who.Length > 0 ? who + " rolled " : "Rolled ") + shown;
                yield return new WaitForSecondsRealtime(0.9f);
                _diceOverlay.SetActive(false);
                atkBox.anchorMin = oldMin; atkBox.anchorMax = oldMax;
                _diceAtkName.rectTransform.anchorMax = new Vector2(0.48f, 0.22f);
                defBox.SetActive(true);
                _diceRolling = false;
                var queued = new List<Action>(_afterDice);
                _afterDice.Clear();
                foreach (var a in queued) a();
                if (_announcements.Count > 0 && _announcePopup != null && !_announcePopup.activeSelf) NextAnnouncement();
                RefreshChoicePopup();
            }
            _effectRollRunning = false;
        }

        private void StartDiceTumble(BattleReport r)
        {
            if (_diceOverlay == null || r == null) return;
            _diceRolling = true;
            if (_battleDecisionModal != null) _battleDecisionModal.SetActive(false);
            StartCoroutine(DiceTumble(r));
        }

        private IEnumerator DiceTumble(BattleReport r)
        {
            var atk = _engine.Players[r.AttackerPlayerIndex];
            var def = _engine.Players[r.DefenderPlayerIndex];
            _diceAtkName.text = $"<b>Attacker</b>\n{atk.DisplayName} ({atk.Faction.Name})";
            _diceDefName.text = $"<b>Defender</b>\n{def.DisplayName} ({def.Faction.Name})";
            _diceTitle.text = "ROLLING...";
            _diceOverlay.transform.SetAsLastSibling();
            _diceOverlay.SetActive(true);
            var atkBox = _diceAtkFace.transform.parent;
            var defBox = _diceDefFace.transform.parent;
            float t = 0f, nextFace = 0f;
            int atkFinal = r.AttackerDice1, defFinal = r.DefenderDice1;
            // Tumble for most of the 3 seconds, slowing down, then land for the last half second
            while (t < DiceTumbleSeconds - 0.5f)
            {
                if (t >= nextFace)
                {
                    _diceAtkFace.text = UnityEngine.Random.Range(1, 4).ToString();
                    _diceDefFace.text = UnityEngine.Random.Range(1, 4).ToString();
                    nextFace = t + Mathf.Lerp(0.06f, 0.28f, t / DiceTumbleSeconds);
                }
                float wob = Mathf.Sin(t * 22f) * 14f * (1f - t / DiceTumbleSeconds);
                atkBox.localRotation = Quaternion.Euler(0f, 0f, wob);
                defBox.localRotation = Quaternion.Euler(0f, 0f, -wob);
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            atkBox.localRotation = defBox.localRotation = Quaternion.identity;
            _diceAtkFace.text = atkFinal.ToString();
            _diceDefFace.text = defFinal.ToString();
            _diceTitle.text = $"Attacker rolled {atkFinal}   |   Defender rolled {defFinal}";
            yield return new WaitForSecondsRealtime(0.5f);
            // The dice stay on screen, moved up out of the way, while the units fight on the board; then the battle math
            // and any effects that change the roll are offered, and the HP is dealt (the fallen tip over then).
            var rt = (RectTransform)_diceOverlay.transform;
            Vector2 min0 = rt.anchorMin, max0 = rt.anchorMax;
            Vector2 min1 = new Vector2(0.38f, 0.70f), max1 = new Vector2(0.62f, 0.86f);
            if (BoardAnim.Enabled && _boardRenderer != null)
            {
                for (float k = 0f; k < 1f; k += Time.unscaledDeltaTime / 0.25f)
                {
                    float e = Mathf.SmoothStep(0f, 1f, k);
                    rt.anchorMin = Vector2.Lerp(min0, min1, e); rt.anchorMax = Vector2.Lerp(max0, max1, e);
                    yield return null;
                }
                rt.anchorMin = min1; rt.anchorMax = max1;
                _boardRenderer.StartPendingFights();
                yield return null;
                float waited = 0f;
                while (_boardRenderer.FightRunning && waited < 5f) { waited += Time.unscaledDeltaTime; yield return null; }
            }
            _diceOverlay.SetActive(false);
            rt.anchorMin = min0; rt.anchorMax = max0;
            _diceRolling = false;
            var queued = new List<Action>(_afterDice);
            _afterDice.Clear();
            foreach (var a in queued) a();
            // table popups (Forage cards and the like) that arrived while the dice were rolling
            if (_announcements.Count > 0 && _announcePopup != null && !_announcePopup.activeSelf) NextAnnouncement();
            RefreshChoicePopup();
        }
    }
}
