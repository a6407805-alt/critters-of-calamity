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
    /// Table-wide popups: announcements everyone sees (Grimoire reads, Forage cards, Fire Tile resolution),
    /// the Crusade side panel, and a confirm dialog (for leaving the game).
    /// </summary>
    public partial class CrittersTabletopHUD
    {
        private GameObject _announcePopup;
        private Text _announceTitle;
        private Text _announceBody;
        private Text _announceCount;
        private readonly Queue<KeyValuePair<string, string>> _announcements = new Queue<KeyValuePair<string, string>>();

        private GameObject _crusadePanel;
        private Text _crusadeText;
        private bool _crusadeMinimized;
        private bool _debugCrusadeAny;   // F1 debug: show the Crusade panel even without a Papacy player
        private RectTransform _crusadeRt;
        private Text _crusadeToggleLabel;

        private GameObject _confirmPopup;
        private Text _confirmTitle;
        private Text _confirmBody;
        private System.Action _confirmYes;

        private void BuildPopups(Transform canvasParent)
        {
            // Announcement popup (top middle, under the top bar)
            var ann = CreatePanel(canvasParent, "AnnouncementPopup", new Vector2(0.30f, 0.56f), new Vector2(0.70f, 0.90f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.09f, 0.08f, 0.12f, 0.97f));
            _announcePopup = ann.gameObject;
            var outline = _announcePopup.AddComponent<Outline>();
            outline.effectColor = Palette.AuthorityGold;
            outline.effectDistance = new Vector2(2f, -2f);
            _announceTitle = CreateText(ann, "Title", "", 20, TextAnchor.MiddleLeft, new Vector2(0.04f, 0.84f), new Vector2(0.80f, 0.98f),
                Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            _announceCount = CreateText(ann, "Count", "", 13, TextAnchor.MiddleRight, new Vector2(0.80f, 0.84f), new Vector2(0.96f, 0.98f),
                Vector2.zero, Vector2.zero, Palette.UITextMuted);
            _announceBody = CreateText(ann, "Body", "", 16, TextAnchor.UpperLeft, new Vector2(0.04f, 0.17f), new Vector2(0.96f, 0.83f),
                Vector2.zero, Vector2.zero, Palette.ParchmentMap);
            _announceBody.resizeTextMinSize = 10;
            CreateButton(ann, "BtnOk", "OK", new Vector2(0.38f, 0.03f), new Vector2(0.62f, 0.14f), Palette.FromHex("#2F7A3E"), NextAnnouncement);
            _announcePopup.SetActive(false);

            // Crusade side panel (right edge, above the Turn Guide area)
            var cru = CreatePanel(canvasParent, "CrusadePanel", new Vector2(0.62f, 0.62f), new Vector2(0.785f, 0.835f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.12f, 0.14f, 0.10f, 0.97f));
            _crusadePanel = cru.gameObject;
            RuinTheme.MakeWindow(cru, moss: false, draggable: false);   // the carved frame the other on-screen panels have
            _crusadeText = CreateText(cru, "Text", "", 14, TextAnchor.UpperLeft, new Vector2(0.05f, 0.04f), new Vector2(0.95f, 0.96f),
                Vector2.zero, Vector2.zero, Color.white);
            _crusadeText.resizeTextForBestFit = true; _crusadeText.resizeTextMaxSize = 14;
            _crusadeText.resizeTextMinSize = 9;
            _crusadeText.raycastTarget = false;
            cru.GetComponent<Image>().raycastTarget = false;
            _crusadeRt = cru;
            // Each player can shrink the panel to a one-line "Crusade X turns" strip (local view only).
            var tog = CreateButton(cru, "BtnMinimize", "-", new Vector2(0.84f, 0.80f), new Vector2(0.96f, 0.96f), RuinTheme.PanelRaised, () =>
            {
                _crusadeMinimized = !_crusadeMinimized;
                RefreshCrusadePanel();
            });
            _crusadeToggleLabel = tog.GetComponentInChildren<Text>();
            _crusadePanel.SetActive(false);

            // Confirm dialog
            var conf = CreatePanel(canvasParent, "ConfirmPopup", new Vector2(0.36f, 0.40f), new Vector2(0.64f, 0.60f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.10f, 0.08f, 0.10f, 0.99f));
            _confirmPopup = conf.gameObject;
            _confirmTitle = CreateText(conf, "Title", "", 20, TextAnchor.MiddleCenter, new Vector2(0.04f, 0.70f), new Vector2(0.96f, 0.96f),
                Vector2.zero, Vector2.zero, Palette.AuthorityGold);
            _confirmBody = CreateText(conf, "Body", "", 15, TextAnchor.MiddleCenter, new Vector2(0.06f, 0.36f), new Vector2(0.94f, 0.70f),
                Vector2.zero, Vector2.zero, Palette.ParchmentMap);
            _confirmYesLabel = CreateButton(conf, "BtnYes", "Yes, leave", new Vector2(0.08f, 0.07f), new Vector2(0.46f, 0.30f), RuinTheme.Ember, () =>
            {
                _confirmPopup.SetActive(false);
                var yes = _confirmYes;
                _confirmYes = null;
                yes?.Invoke();
            });
            _confirmNoLabel = CreateButton(conf, "BtnNo", "Stay", new Vector2(0.54f, 0.07f), new Vector2(0.92f, 0.30f), Palette.UIPanelMid, () =>
            {
                _confirmPopup.SetActive(false);
                _confirmYes = null;
            });
            _confirmPopup.SetActive(false);
        }

        private Button _confirmYesLabel, _confirmNoLabel;

        /// <summary>A confirmation popup is open (the toolkit windows drop under it).</summary>
        public bool ConfirmOpen => _confirmPopup != null && _confirmPopup.activeSelf;

        /// <summary>Actions that don't need a board click ask first, so an accidental double click can't take one.</summary>
        public void ConfirmAction(string what, System.Action act) =>
            ShowConfirm("Confirm", what, act, "Yes, do it", "Cancel");

        private void ShowConfirm(string title, string body, System.Action onYes, string yesLabel = "Yes, leave", string noLabel = "Stay")
        {
            if (_confirmPopup == null) { onYes?.Invoke(); return; }
            if (_confirmYesLabel != null) _confirmYesLabel.GetComponentInChildren<Text>().text = yesLabel;
            if (_confirmNoLabel != null) _confirmNoLabel.GetComponentInChildren<Text>().text = noLabel;
            _confirmTitle.text = title;
            _confirmBody.text = body;
            _confirmYes = onYes;
            _confirmPopup.SetActive(true);
            _confirmPopup.transform.SetAsLastSibling();
        }

        private void OnEngineAnnouncement(string title, string body)
        {
            _announcements.Enqueue(new KeyValuePair<string, string>(title, body));
            if (_diceRolling) return;   // shown once the battle dice have landed
            if (_announcePopup != null && !_announcePopup.activeSelf) NextAnnouncement();
            else UpdateAnnouncementCount();
        }

        /// <summary>Only the player at this seat sees it (online), or the human seats in a local game.</summary>
        private void OnEnginePrivateNotice(int seat, string title, string body)
        {
            if (InTutorial) return;   // the tutorial explains the draws itself
            if (!ControlsSeat(seat)) return;
            OnEngineAnnouncement(title, body);
        }

        private void NextAnnouncement()
        {
            if (_announcePopup == null) return;
            if (_announcements.Count == 0) { _announcePopup.SetActive(false); RefreshChoicePopup(); return; }
            var a = _announcements.Dequeue();
            _announceTitle.text = a.Key;
            _announceBody.text = a.Value;
            UpdateAnnouncementCount();
            _announcePopup.SetActive(true);
            _announcePopup.transform.SetAsLastSibling();
        }

        private void UpdateAnnouncementCount()
        {
            if (_announceCount != null) _announceCount.text = _announcements.Count > 0 ? $"{_announcements.Count} more" : "";
        }

        /// <summary>While the Platypus Papacy is on Crusade, a side panel says so, with the buffs and how long it lasts.</summary>
        private void RefreshCrusadePanel()
        {
            if (_crusadePanel == null) return;
            var pope = _engine != null && !_engine.IsPreGame
                ? _engine.Players.FirstOrDefault(p => p.Faction != null && (p.Faction.Id == FactionId.PlatypusPapacy || _debugCrusadeAny) && (p.CrusadeActive || p.CrusadeTurnsRemaining > 0))
                : null;
            // with the UI Toolkit HUD the Crusade shows as a box beside Purgatory and the Cauldron instead
            if (ToolkitOn) pope = null;
            _crusadePanel.SetActive(pope != null);
            if (pope == null) return;
            int crusadeTurns = pope.CrusadeActive ? pope.CrusadeTurnsRemaining + 1 : pope.CrusadeTurnsRemaining;
            if (_crusadeRt != null)
            {
                // under the UI Toolkit phase tracker
                // kept below the phase tracker's boxes (which end at about 0.834) so its border never cuts the text
                _crusadeRt.anchorMin = _crusadeMinimized ? new Vector2(0.585f, 0.75f) : new Vector2(0.585f, 0.62f);
                _crusadeRt.anchorMax = new Vector2(0.745f, 0.822f);
                var tr = _crusadeToggleLabel != null ? _crusadeToggleLabel.transform.parent as RectTransform : null;
                if (tr != null) { tr.anchorMin = _crusadeMinimized ? new Vector2(0.84f, 0.18f) : new Vector2(0.84f, 0.82f); tr.anchorMax = new Vector2(0.95f, _crusadeMinimized ? 0.82f : 0.95f); }
                // inset past the carved frame so no line runs under it
                _crusadeText.rectTransform.anchorMin = new Vector2(0.08f, _crusadeMinimized ? 0.14f : 0.07f);
                _crusadeText.rectTransform.anchorMax = new Vector2(_crusadeMinimized ? 0.82f : 0.83f, _crusadeMinimized ? 0.86f : 0.93f);
            }
            if (_crusadeToggleLabel != null) _crusadeToggleLabel.text = _crusadeMinimized ? "+" : "-";
            if (_crusadeMinimized)
            {
                _crusadeText.alignment = TextAnchor.MiddleLeft;
                _crusadeText.text = $"<b><color=#F2B83B>Crusade {crusadeTurns} turn{(crusadeTurns == 1 ? "" : "s")}</color></b>";
                return;
            }
            _crusadeText.alignment = TextAnchor.UpperLeft;
            var lines = new List<string>
            {
                $"<size=16><b><color=#F2B83B>Crusade!</color></b></size>  <color=#B9AE92>{pope.DisplayName}'s Platypus Papacy</color>",
                pope.CrusadeActive
                    ? $"Lasts until the start of their turn after next ({pope.CrusadeTurnsRemaining} more Crusade turn(s) after this one)."
                    : $"Starts at the beginning of their next turn ({pope.CrusadeTurnsRemaining} Crusade turn(s)).",
                "<b><color=#E2C27E>During the Crusade:</color></b>",
                " • Crusaders gain +1 Attack.",
                " • +1 extra Authority for removing an enemy building, token or special unit.",
                " • Winning a battle gives 1 Faith."
            };
            if (pope.PlatyPopeLevel >= 2)
                lines.Add(" • Level 2+: each enemy unit Crusaders remove gives 1 Authority (and enemies gain 1 per Crusader they remove).");
            _crusadeText.text = string.Join("\n", lines);
        }
    }
}
