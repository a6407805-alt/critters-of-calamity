using UnityEngine;
using UnityEngine.UIElements;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>
    /// One resource in the top bar: its icon and a count in JetBrains Mono. Changing the value can tick the number up or
    /// down (used by the turn-start reveal). The icon comes from the resource-counter--{kind} class in Theme.uss.
    /// </summary>
    [UxmlElement]
    public partial class ResourceCounter : VisualElement
    {
        readonly VisualElement _icon;
        readonly Label _value;
        readonly Label _name;
        string _kind;
        int _shown;
        IVisualElementScheduledItem _tick;

        public ResourceCounter() : this("wood", "Wood") { }

        public ResourceCounter(string kind, string displayName)
        {
            AddToClassList("resource-counter");
            _icon = Ui.El("resource-counter__icon");
            var col = Ui.El("resource-counter__col");
            _value = Ui.Text("0", "resource-counter__value", "t-number");
            _name = Ui.Text(displayName, "resource-counter__name");
            col.Add(_value);
            col.Add(_name);
            Add(_icon);
            Add(col);
            Kind = kind;
        }

        [UxmlAttribute]
        public string Kind
        {
            get => _kind;
            set
            {
                if (_kind != null) RemoveFromClassList("resource-counter--" + _kind);
                _kind = value;
                if (_kind != null) AddToClassList("resource-counter--" + _kind);
            }
        }

        /// <summary>The value the counter shows or is ticking toward.</summary>
        public int Value => _target;
        int _target;

        /// <summary>
        /// Shows a new value. animate: count from what's on screen to the new value over about half a second. A new
        /// value that arrives mid-count retargets the count, so quick changes (two loots in a row) are never dropped.
        /// </summary>
        public void SetValue(int v, bool animate)
        {
            _target = v;
            _tick?.Pause();
            if (!animate || v == _shown)
            {
                _shown = v;
                _value.text = v.ToString();
                RemoveFromClassList("is-ticking");
                return;
            }
            int from = _shown, to = v, step = 0;
            const int steps = 12;
            AddToClassList("is-ticking");
            _tick = schedule.Execute(() =>
            {
                step++;
                _shown = Mathf.RoundToInt(Mathf.Lerp(from, to, step / (float)steps));
                _value.text = _shown.ToString();
                if (step >= steps) { _shown = to; _value.text = to.ToString(); RemoveFromClassList("is-ticking"); }
            }).Every(40).Until(() => step >= steps);
        }

        /// <summary>For the reveal: show 0 now, then count up to the value.</summary>
        public void TickFromZero(int v)
        {
            _shown = 0;
            _value.text = "0";
            SetValue(v, true);
        }
    }
}
