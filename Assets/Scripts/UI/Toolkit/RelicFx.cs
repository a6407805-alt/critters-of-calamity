using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using CrittersOfCalamity.Model;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>
    /// The card animation when a relic is crafted or disassembled. Crafting: the card rises in the middle of the screen
    /// with its cracks and moss, a light green wash fades in over it with a flash, then it drops away into the player's hand or
    /// table. Disassembling: the card shakes, crumbles away, and the resources it gave fly up to the resource counters.
    /// </summary>
    public class RelicFx
    {
        readonly VisualElement _layer;
        readonly Func<ResourceType, Rect?> _counterRect;
        int _running;

        public RelicFx(VisualElement root, Func<ResourceType, Rect?> counterRect)
        {
            _counterRect = counterRect;
            _layer = new VisualElement();
            _layer.AddToClassList("relic-fx");
            _layer.pickingMode = PickingMode.Ignore;
            _layer.style.position = Position.Absolute;
            _layer.style.left = 0; _layer.style.right = 0; _layer.style.top = 0; _layer.style.bottom = 0;
            // the layer sits on the panel root, outside the screens, so it brings the screens' style sheets itself
            foreach (var name in new[] { "Theme", "Components", "Screens" })
            {
                var sheet = Resources.Load<StyleSheet>("UIToolkit/" + name);
                if (sheet != null) _layer.styleSheets.Add(sheet);
            }
            _layer.AddToClassList("ccu-root");
            root.Add(_layer);
        }

        static void Tween(VisualElement owner, int ms, Action<float> step, Action done = null)
        {
            float start = Time.realtimeSinceStartup;
            IVisualElementScheduledItem item = null;
            item = owner.schedule.Execute(() =>
            {
                float t = Mathf.Clamp01((Time.realtimeSinceStartup - start) * 1000f / ms);
                step(t);
                if (t >= 1f) { item.Pause(); done?.Invoke(); }
            }).Every(16);
        }

        static float EaseOut(float t) => 1f - (1f - t) * (1f - t);
        static float EaseIn(float t) => t * t;

        public void Play(RelicCardDef card, bool disassemble, List<ResourceType> gain, string who)
        {
            if (card == null || _running > 2) return;
            _running++;
            _layer.BringToFront();
            float w = 240f, h = 336f;
            float cx = _layer.layout.width > 0 ? _layer.layout.width * 0.5f : 960f;
            float cy = _layer.layout.height > 0 ? _layer.layout.height * 0.45f : 486f;

            var holder = new VisualElement();
            holder.AddToClassList("relic-fx__holder");
            holder.pickingMode = PickingMode.Ignore;
            holder.style.position = Position.Absolute;
            holder.style.left = cx - w * 0.5f; holder.style.top = cy - h * 0.5f;
            holder.style.width = w; holder.style.height = h;
            var rc = new RelicCard();
            rc.pickingMode = PickingMode.Ignore;
            rc.Bind(card, false, "");
            rc.style.width = w; rc.style.height = h;
            rc.style.marginLeft = 0;
            holder.Add(rc);
            var glow = new VisualElement();
            glow.AddToClassList("relic-fx__glow");
            glow.pickingMode = PickingMode.Ignore;
            holder.Add(glow);
            var caption = Ui.Text(disassemble ? $"{who} disassembled {card.Name}" : $"{who} crafted {card.Name}", "relic-fx__caption", "t-strong");
            caption.pickingMode = PickingMode.Ignore;
            holder.Add(caption);
            holder.style.opacity = 0f;
            _layer.Add(holder);

            void Finish() { holder.RemoveFromHierarchy(); _running--; }

            // appear: grow from 60% and fade in
            Tween(holder, 220, t =>
            {
                float e = EaseOut(t);
                holder.style.opacity = e;
                holder.style.scale = new Scale(Vector3.one * (0.6f + 0.4f * e));
            }, () =>
            {
                if (!disassemble)
                {
                    // repaired: the green wash fades in with a flash
                    holder.schedule.Execute(() =>
                    {
                        rc.Bind(card, true, "");
                        Tween(holder, 520, t =>
                        {
                            glow.style.opacity = t < 0.35f ? t / 0.35f : 1f - (t - 0.35f) / 0.65f;
                            holder.style.scale = new Scale(Vector3.one * (1f + 0.06f * Mathf.Sin(t * Mathf.PI)));
                        }, () =>
                        {
                            // drop away toward the bottom of the screen (the hand and the table)
                            holder.schedule.Execute(() =>
                                Tween(holder, 380, t =>
                                {
                                    float e = EaseIn(t);
                                    holder.style.translate = new Translate(0, 380f * e);
                                    holder.style.scale = new Scale(Vector3.one * (1f - 0.65f * e));
                                    holder.style.opacity = 1f - e;
                                }, Finish)).ExecuteLater(450);
                        });
                    }).ExecuteLater(250);
                }
                else
                {
                    // shake, then crumble while its resources fly to the counters
                    Tween(holder, 360, t =>
                    {
                        holder.style.rotate = new Rotate(new Angle(Mathf.Sin(t * Mathf.PI * 7f) * 5f * (1f - t)));
                    }, () =>
                    {
                        Tween(holder, 420, t =>
                        {
                            float e = EaseIn(t);
                            holder.style.opacity = 1f - e;
                            holder.style.scale = new Scale(new Vector3(1f + 0.15f * e, 1f - 0.5f * e, 1f));
                        }, Finish);
                        for (int i = 0; i < gain.Count; i++) FlyResource(gain[i], new Vector2(cx, cy), i);
                    });
                }
            });
        }

        void FlyResource(ResourceType r, Vector2 from, int i)
        {
            var chip = new VisualElement();
            chip.AddToClassList("relic-fx__res");
            chip.AddToClassList("relic-fx__res--" + r.ToString().ToLowerInvariant());
            chip.pickingMode = PickingMode.Ignore;
            chip.style.position = Position.Absolute;
            float s = 56f;
            chip.style.width = s; chip.style.height = s;
            Vector2 start = from + new Vector2((i - 0.5f) * 70f, 0f);
            chip.style.left = start.x - s * 0.5f; chip.style.top = start.y - s * 0.5f;
            _layer.Add(chip);
            var target = _counterRect(r);
            Vector2 end = start + new Vector2(0, -400f);
            if (target.HasValue)
            {
                var local = _layer.WorldToLocal(target.Value.center);
                end = local;
            }
            chip.schedule.Execute(() =>
                Tween(chip, 600, t =>
                {
                    float e = EaseOut(t);
                    var p = Vector2.Lerp(start, end, e) + new Vector2(0, -90f * Mathf.Sin(t * Mathf.PI));
                    chip.style.left = p.x - s * 0.5f; chip.style.top = p.y - s * 0.5f;
                    chip.style.scale = new Scale(Vector3.one * (1.2f - 0.7f * e));
                    chip.style.opacity = t > 0.85f ? (1f - t) / 0.15f : 1f;
                }, () => chip.RemoveFromHierarchy())).ExecuteLater(i * 120);
        }
    }
}
