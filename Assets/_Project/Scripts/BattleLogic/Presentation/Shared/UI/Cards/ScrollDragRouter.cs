using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>Decides on the first move of a card drag whether it scrolls a list (mostly vertical) or is a drag of the card itself, and forwards the scroll drags to the ScrollRect. Each call returns true when the scroll took the event.</summary>
    public sealed class ScrollDragRouter
    {
        private bool scrolling;

        public bool Begin(ScrollRect scroll, PointerEventData eventData, bool alwaysScroll = false)
        {
            scrolling = alwaysScroll || Mathf.Abs(eventData.delta.y) > Mathf.Abs(eventData.delta.x);

            if (scrolling)
            {
                scroll.OnBeginDrag(eventData);
            }

            return scrolling;
        }

        public bool Drag(ScrollRect scroll, PointerEventData eventData)
        {
            if (scrolling)
            {
                scroll.OnDrag(eventData);
            }

            return scrolling;
        }

        public bool End(ScrollRect scroll, PointerEventData eventData)
        {
            if (!scrolling)
            {
                return false;
            }

            scrolling = false;
            scroll.OnEndDrag(eventData);
            return true;
        }
    }
}
