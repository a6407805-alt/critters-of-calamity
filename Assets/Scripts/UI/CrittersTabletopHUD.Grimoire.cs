using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using CrittersOfCalamity.Visuals;

namespace CrittersOfCalamity.UI
{
    /// <summary>
    /// Reading the Grimoire: the book appears in the middle of the screen, falls open, its pages riffle to a random
    /// page, and that page shows the card. The page glows as the effect takes hold, then the book closes and fades.
    /// Click anywhere to skip. Several reads in a row play one after the other, each after any open popup is closed.
    /// </summary>
    public partial class CrittersTabletopHUD
    {
        private struct GrimoireRead { public string Who, Title, Effect; public bool Paid; }
        private readonly Queue<GrimoireRead> _grimoireQueue = new Queue<GrimoireRead>();
        private bool _grimoirePlaying, _grimoireSkip;
        private static Sprite _grCover, _grLeft, _grRight, _grFlip;

        private void OnEngineGrimoireRead(int seat, string title, string effect, bool paid)
        {
            string who = _engine != null && seat >= 0 && seat < _engine.Players.Count ? _engine.Players[seat].DisplayName : "The Goat Cabal";
            _grimoireQueue.Enqueue(new GrimoireRead { Who = who, Title = title, Effect = effect, Paid = paid });
            if (!_grimoirePlaying) StartCoroutine(PlayGrimoireQueue());
        }

        private static Sprite GrSprite(string name)
        {
            var tex = Resources.Load<Texture2D>("Grimoire/" + name);
            if (tex == null) return null;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }

        private IEnumerator PlayGrimoireQueue()
        {
            _grimoirePlaying = true;
            if (_grCover == null) { _grCover = GrSprite("grimoire_cover"); _grLeft = GrSprite("grimoire_left"); _grRight = GrSprite("grimoire_right"); _grFlip = GrSprite("grimoire_flip"); }
            while (_grimoireQueue.Count > 0)
            {
                // the book opens once the End phase popup (and any other table-wide popup or dice roll) has been closed
                yield return null;
                while ((_announcePopup != null && _announcePopup.activeSelf) || _announcements.Count > 0 || _diceRolling) yield return null;
                yield return PlayGrimoire(_grimoireQueue.Dequeue());
            }
            _grimoirePlaying = false;
        }

        private static float EaseOut(float t) => 1f - (1f - t) * (1f - t) * (1f - t);

        private Image GrImage(Transform parent, string name, Sprite sp, Color fallback, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = sp; img.color = sp != null ? Color.white : fallback; img.raycastTarget = false;
            return img;
        }

        private IEnumerator PlayGrimoire(GrimoireRead r)
        {
            _grimoireSkip = false;
            // dimmed table, clickable to skip
            var root = CreatePanel(_canvas.transform, "GrimoireRead", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.04f, 0.01f, 0.02f, 0f));
            root.SetAsLastSibling();
            var dim = root.GetComponent<Image>();
            dim.raycastTarget = true;
            var skip = root.gameObject.AddComponent<Button>();
            skip.transition = Selectable.Transition.None;
            skip.onClick.AddListener(() => _grimoireSkip = true);

            var book = new GameObject("Book", typeof(RectTransform)).GetComponent<RectTransform>();
            book.SetParent(root, false);
            book.anchorMin = book.anchorMax = new Vector2(0.5f, 0.5f);
            book.sizeDelta = Vector2.zero;
            var cg = book.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            Vector2 page = new Vector2(400, 520);
            var paper = new Color(0.91f, 0.84f, 0.68f);

            // the open spread (hidden until the cover swings open), the cover on top
            var left = GrImage(book, "Left", _grLeft, paper, new Vector2(1f, 0.5f), Vector2.zero, page);
            var right = GrImage(book, "Right", _grRight, paper, new Vector2(0f, 0.5f), Vector2.zero, page);
            var title = CreateText(right.transform, "Title", r.Title, 30, TextAnchor.UpperCenter, new Vector2(0.10f, 0.66f), new Vector2(0.90f, 0.90f), Vector2.zero, Vector2.zero, new Color(0.42f, 0.07f, 0.06f));
            title.font = RuinTheme.Heading; title.resizeTextForBestFit = true; title.resizeTextMaxSize = 30; title.resizeTextMinSize = 16;
            var body = CreateText(right.transform, "Effect", r.Effect, 22, TextAnchor.UpperCenter, new Vector2(0.11f, 0.18f), new Vector2(0.89f, 0.64f), Vector2.zero, Vector2.zero, new Color(0.20f, 0.10f, 0.06f));
            body.font = RuinTheme.Body; body.resizeTextForBestFit = true; body.resizeTextMaxSize = 22; body.resizeTextMinSize = 12;
            var foot = CreateText(right.transform, "Result", r.Paid ? "" : "The price could not be paid. The page crumbles to ash.", 16, TextAnchor.LowerCenter,
                new Vector2(0.10f, 0.06f), new Vector2(0.90f, 0.17f), Vector2.zero, Vector2.zero, new Color(0.45f, 0.10f, 0.08f, 0f));
            foot.font = RuinTheme.Heading;
            var cardGroup = right.gameObject.AddComponent<CanvasGroup>();
            cardGroup.alpha = 0f;
            var glow = GrImage(right.transform, "Glow", null, new Color(1f, 0.72f, 0.25f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, page);
            glow.rectTransform.anchorMin = Vector2.zero; glow.rectTransform.anchorMax = Vector2.one; glow.rectTransform.sizeDelta = Vector2.zero;
            left.gameObject.SetActive(false); right.gameObject.SetActive(false);
            var cover = GrImage(book, "Cover", _grCover, new Color(0.35f, 0.06f, 0.07f), new Vector2(0f, 0.5f), new Vector2(-10f, 0f), page + new Vector2(20, 20));
            var caption = CreateText(root, "Who", $"{r.Who} reads the Grimoire", 26, TextAnchor.MiddleCenter, new Vector2(0.2f, 0.86f), new Vector2(0.8f, 0.94f), Vector2.zero, Vector2.zero, new Color(1f, 0.86f, 0.55f, 0f));
            caption.font = RuinTheme.Heading;
            var hint = CreateText(root, "Hint", "Click to continue", 14, TextAnchor.MiddleCenter, new Vector2(0.3f, 0.04f), new Vector2(0.7f, 0.08f), Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0f));

            float t;
            // 1. the closed book rises into view (the cover is centred on the spine side while closed)
            book.anchoredPosition = new Vector2(-page.x / 2f, 0f);
            for (t = 0; t < 1f && !_grimoireSkip; t += Time.unscaledDeltaTime / 0.45f)
            {
                float k = EaseOut(t);
                cg.alpha = k; book.localScale = Vector3.one * Mathf.Lerp(0.55f, 1f, k);
                book.anchoredPosition = new Vector2(-page.x / 2f, Mathf.Lerp(-120f, 0f, k));
                dim.color = new Color(0.04f, 0.01f, 0.02f, 0.72f * k);
                caption.color = new Color(1f, 0.86f, 0.55f, k);
                yield return null;
            }
            // 2. the cover swings open and the book slides to centre
            left.gameObject.SetActive(true); right.gameObject.SetActive(true);
            for (t = 0; t < 1f && !_grimoireSkip; t += Time.unscaledDeltaTime / 0.5f)
            {
                float k = EaseOut(t);
                cover.rectTransform.localScale = new Vector3(Mathf.Cos(k * Mathf.PI), 1f, 1f);
                if (k > 0.5f) cover.sprite = _grLeft;
                book.anchoredPosition = new Vector2(Mathf.Lerp(-page.x / 2f, 0f, k), 0f);
                book.localScale = Vector3.one;
                yield return null;
            }
            Destroy(cover.gameObject);
            book.anchoredPosition = Vector2.zero;
            // 3. pages riffle, slowing down, to a random page
            int flips = Random.Range(6, 10);
            for (int i = 0; i < flips && !_grimoireSkip; i++)
            {
                var leaf = GrImage(book, "Leaf", _grFlip, paper, new Vector2(0f, 0.5f), Vector2.zero, page);
                float dur = Mathf.Lerp(0.09f, 0.32f, i / (float)Mathf.Max(1, flips - 1));
                for (t = 0; t < 1f && !_grimoireSkip; t += Time.unscaledDeltaTime / dur)
                {
                    float c = Mathf.Cos(t * Mathf.PI);
                    leaf.rectTransform.localScale = new Vector3(c, 1f, 1f);
                    float shade = 0.75f + 0.25f * Mathf.Abs(c);
                    leaf.color = new Color(shade, shade, shade);
                    if (t > 0.5f && leaf.sprite != _grLeft) leaf.sprite = _grLeft;
                    yield return null;
                }
                Destroy(leaf.gameObject);
            }
            // 4. the page writes itself in
            for (t = 0; t < 1f && !_grimoireSkip; t += Time.unscaledDeltaTime / 0.45f) { cardGroup.alpha = t; yield return null; }
            cardGroup.alpha = 1f;
            // 5. the effect takes hold: the page flares (or crumbles if it fizzled)
            for (t = 0; t < 1f && !_grimoireSkip; t += Time.unscaledDeltaTime / 0.7f)
            {
                float pulse = Mathf.Sin(t * Mathf.PI);
                glow.color = r.Paid ? new Color(1f, 0.72f, 0.25f, 0.45f * pulse) : new Color(0.15f, 0.08f, 0.05f, 0.35f * pulse);
                if (r.Paid) right.rectTransform.localScale = Vector3.one * (1f + 0.04f * pulse);
                foot.color = new Color(0.45f, 0.10f, 0.08f, r.Paid ? 0f : t);
                yield return null;
            }
            glow.color = new Color(0, 0, 0, 0);
            right.rectTransform.localScale = Vector3.one;
            if (!r.Paid) foot.color = new Color(0.45f, 0.10f, 0.08f, 1f);
            // 6. hold so the table can read it (click to move on)
            _grimoireSkip = false;
            for (t = 0; t < 3.2f && !_grimoireSkip; t += Time.unscaledDeltaTime)
            {
                hint.color = new Color(1f, 1f, 1f, Mathf.Clamp01((t - 0.6f) * 2f) * 0.6f);
                yield return null;
            }
            // 7. fade away
            for (t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.35f)
            {
                cg.alpha = 1f - t; dim.color = new Color(0.04f, 0.01f, 0.02f, 0.72f * (1f - t));
                caption.color = new Color(1f, 0.86f, 0.55f, 1f - t); hint.color = new Color(1f, 1f, 1f, 0f);
                book.localScale = Vector3.one * Mathf.Lerp(1f, 0.9f, t);
                yield return null;
            }
            Destroy(root.gameObject);
        }
    }
}
