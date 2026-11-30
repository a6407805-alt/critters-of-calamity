using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using CrittersOfCalamity.Engine;
using CrittersOfCalamity.Visuals;

namespace CrittersOfCalamity.UI
{
    /// <summary>
    /// The tutorial popup: one page per step of TutorialScript. Each page runs its step on the board when it opens;
    /// the player reads it and clicks Next at their own pace.
    /// </summary>
    public partial class CrittersTabletopHUD
    {
        private GameObject _tutorialPanel;
        private Text _tutorialCounter, _tutorialTitle, _tutorialBody;
        private Button _tutorialNext;
        private List<TutorialStep> _tutorialSteps;
        private int _tutorialIndex;

        private bool InTutorial => _mpManager != null && _mpManager.IsTutorial;

        private void BuildTutorialPanel(Transform canvasParent)
        {
            // Left column (where the drawers open), so the dice, battle results and End phase popups in the middle stay visible
            var panel = CreatePanel(canvasParent, "TutorialPanel", new Vector2(0.005f, 0.355f), new Vector2(0.265f, 0.935f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.09f, 0.11f, 0.16f, 0.97f));
            _tutorialPanel = panel.gameObject;
            _tutorialCounter = CreateText(panel, "Counter", "", 13, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0.94f), new Vector2(0.96f, 0.99f), Vector2.zero, Vector2.zero, Palette.UITextMuted);
            _tutorialTitle = CreateText(panel, "Title", "", 22, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0.86f), new Vector2(0.96f, 0.94f), Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            _tutorialBody = CreateScrollingText(panel, "TutorialBody", new Vector2(0.02f, 0.11f), new Vector2(0.98f, 0.85f), 15, Palette.ParchmentMap);
            CreateButton(panel, "BtnTutorialExit", "Exit tutorial", new Vector2(0.03f, 0.02f), new Vector2(0.40f, 0.095f),
                Palette.FromHex("#5A2A2A"), async () => { _tutorialPanel.SetActive(false); await _mpManager.LeaveAsync(); });
            _tutorialNext = CreateButton(panel, "BtnTutorialNext", "Next", new Vector2(0.50f, 0.02f), new Vector2(0.97f, 0.095f),
                Palette.FromHex("#B86B28"), NextTutorialStep);
            _tutorialPanel.SetActive(false);
        }

        private void StartTutorialUI()
        {
            _tutorialSteps = TutorialScript.Steps();
            _tutorialIndex = -1;
            _tutorialPanel.SetActive(true);
            NextTutorialStep();
        }

        private void NextTutorialStep()
        {
            if (_tutorialSteps == null) return;
            if (_tutorialIndex >= _tutorialSteps.Count - 1)
            {
                _tutorialPanel.SetActive(false);
                _ = _mpManager.LeaveAsync();
                return;
            }
            _tutorialIndex++;
            var step = _tutorialSteps[_tutorialIndex];
            _tutorialCounter.text = $"Step {_tutorialIndex + 1} of {_tutorialSteps.Count}";
            _tutorialTitle.text = step.Title;
            _tutorialBody.text = step.Body;
            ((RectTransform)_tutorialBody.transform.parent).GetComponent<ScrollRect>().verticalNormalizedPosition = 1f;
            _tutorialNext.GetComponentInChildren<Text>().text = _tutorialIndex == _tutorialSteps.Count - 1 ? "Finish" : "Next";
            if (step.Do != null && _engine != null)
            {
                step.Do(_engine);
                _boardRenderer.RebuildPieces();
            }
            if (step.Focus.HasValue) _boardRenderer.FocusCameraOnCoord(step.Focus.Value, 15f);
            if (_leftPanelRt != null) _leftPanelRt.gameObject.SetActive(false);    // the drawers share this spot
            if (_burnedPanelRt != null) _burnedPanelRt.gameObject.SetActive(false);
            if (_rightPanelRt != null) _rightPanelRt.gameObject.SetActive(false);
            RefreshHUD();
        }
    }
}
