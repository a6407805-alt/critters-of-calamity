using System;
using UnityEngine.UIElements;

namespace CrittersOfCalamity.UI.Toolkit
{
    /// <summary>
    /// One entry in the notification stack (a relic unearthed, a battle result, an opponent's action). Click the cross
    /// to dismiss it; the stack also retires old ones on its own.
    /// </summary>
    [UxmlElement]
    public partial class NotificationItem : VisualElement
    {
        readonly Label _title;
        readonly Label _body;
        string _kind;
        bool _leaving;

        public event Action<NotificationItem> Dismissed;

        public NotificationItem() : this("event", "", "") { }

        public NotificationItem(string kind, string title, string body)
        {
            AddToClassList("notification");
            var icon = Ui.El("notification__icon");
            var col = Ui.El("notification__col");
            _title = Ui.Text(title, "notification__title", "t-strong");
            _body = Ui.Text(body, "notification__body");
            col.Add(_title);
            col.Add(_body);
            var close = Ui.Btn("×", Dismiss, "notification__close");
            Add(icon);
            Add(col);
            Add(close);
            Kind = kind;
        }

        [UxmlAttribute]
        public string Kind
        {
            get => _kind;
            set
            {
                if (_kind != null) RemoveFromClassList("notification--" + _kind);
                _kind = value;
                if (_kind != null) AddToClassList("notification--" + _kind);
            }
        }

        /// <summary>Slides in from the right (the transition is in USS).</summary>
        public void Enter()
        {
            AddToClassList("is-prep");
            schedule.Execute(() => RemoveFromClassList("is-prep")).StartingIn(30);
        }

        public void Dismiss()
        {
            if (_leaving) return;
            _leaving = true;
            AddToClassList("is-leaving");
            schedule.Execute(() =>
            {
                RemoveFromHierarchy();
                Dismissed?.Invoke(this);
            }).StartingIn(260);
        }
    }
}
