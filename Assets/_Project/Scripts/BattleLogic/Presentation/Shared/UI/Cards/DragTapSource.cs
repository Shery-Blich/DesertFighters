using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DesertFighters.Presentation
{
    /// <summary>The drag and tap events of a UI piece, declared once. A subclass says when it takes input; listeners get the subclass itself as the sender. Drag and end events only follow a drag that began.</summary>
    public abstract class DragTapSource<TSelf> : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler where TSelf : DragTapSource<TSelf>
    {
        private bool dragging;

        public event Action<TSelf, PointerEventData> DragStarted;
        public event Action<TSelf, PointerEventData> Dragged;
        public event Action<TSelf, PointerEventData> DragEnded;
        public event Action<TSelf, PointerEventData> Clicked;

        protected abstract bool AcceptsInput { get; }

        /// <summary>Called when a drag begins, before listeners hear of it.</summary>
        protected virtual void OnDragAccepted()
        {
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!AcceptsInput)
            {
                return;
            }

            dragging = true;
            OnDragAccepted();
            DragStarted?.Invoke((TSelf)this, eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (dragging)
            {
                Dragged?.Invoke((TSelf)this, eventData);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!dragging)
            {
                return;
            }

            dragging = false;
            DragEnded?.Invoke((TSelf)this, eventData);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (AcceptsInput)
            {
                Clicked?.Invoke((TSelf)this, eventData);
            }
        }
    }
}
