using System;
using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>The nine expedition slots with their counter and the Go button's enabled state. It shows the slots it is given and reports the slot inputs; it never edits them.</summary>
    public sealed class InventorySlotsPanel
    {
        private readonly ExpeditionSlotView[] views;
        private readonly TMP_Text counter;
        private readonly GameObject area;
        private readonly Button goButton;
        private readonly string counterFormat;
        private readonly InventoryParty party;
        private int?[] shown = new int?[ExpeditionSlots.SLOT_COUNT];

        public InventorySlotsPanel(ExpeditionSlotView[] views, TMP_Text counter, GameObject area, Button goButton, string counterFormat, InventoryParty party)
        {
            this.views = views;
            this.counter = counter;
            this.area = area;
            this.goButton = goButton;
            this.counterFormat = counterFormat;
            this.party = party;

            for (var i = 0; i < views.Length; i++)
            {
                views[i].SetSlotNumber(i + 1);
                views[i].DragStarted += OnDragStarted;
                views[i].Dragged += OnDragged;
                views[i].DragEnded += OnDragEnded;
                views[i].Clicked += OnClicked;
            }
        }

        /// <summary>A filled slot's drag began: the slot and the party position in it.</summary>
        public event Action<int, int, PointerEventData> DragStarted;

        public event Action<PointerEventData> Dragged;

        public event Action<PointerEventData> DragEnded;

        /// <summary>A filled slot was tapped: the party position in it.</summary>
        public event Action<int> Clicked;

        public void Dispose()
        {
            foreach (var view in views)
            {
                view.DragStarted -= OnDragStarted;
                view.Dragged -= OnDragged;
                view.DragEnded -= OnDragEnded;
                view.Clicked -= OnClicked;
            }
        }

        /// <summary>The slots and Go only exist in select mode.</summary>
        public void SetVisible(bool visible)
        {
            area.SetActive(visible);
            goButton.gameObject.SetActive(visible);
        }

        public void Show(IReadOnlyList<int?> slots, int selectedPosition, bool selectMode)
        {
            shown = slots.ToArray();

            for (var i = 0; i < views.Length; i++)
            {
                ShowSlot(i, selectedPosition);
            }

            counter.text = string.Format(counterFormat, shown.Count(position => position.HasValue), ExpeditionSlots.SLOT_COUNT);
            SetGoInteractable(selectMode, true);
        }

        /// <summary>Go works in select mode with something in slots 1-3, unless all input is stopped.</summary>
        public void SetGoInteractable(bool selectMode, bool inputAllowed)
        {
            goButton.interactable = inputAllowed && selectMode && ExpeditionSlots.HasLineup(shown);
        }

        public void SetDragged(int slot, bool dragged)
        {
            views[slot].SetDragged(dragged);
        }

        /// <summary>The slot under the screen point, or -1.</summary>
        public int FindSlot(Vector2 screenPosition)
        {
            for (var i = 0; i < views.Length; i++)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(views[i].Rect, screenPosition, null))
                {
                    return i;
                }
            }

            return -1;
        }

        public void Highlight(int slot)
        {
            for (var i = 0; i < views.Length; i++)
            {
                views[i].SetHighlighted(i == slot);
            }
        }

        private void ShowSlot(int index, int selectedPosition)
        {
            var view = views[index];
            view.SetHighlighted(false);

            if (!shown[index].HasValue)
            {
                view.Clear();
                return;
            }

            var position = shown[index].Value;
            var info = party.Describe(position);
            view.SetCharacter(info.DisplayName, info.Hp, info.Atk, info.Sprite);
            view.SetSelected(position == selectedPosition);
        }

        private void OnDragStarted(ExpeditionSlotView view, PointerEventData eventData)
        {
            var slot = Array.IndexOf(views, view);

            if (shown[slot].HasValue)
            {
                DragStarted?.Invoke(slot, shown[slot].Value, eventData);
            }
        }

        private void OnDragged(ExpeditionSlotView view, PointerEventData eventData)
        {
            Dragged?.Invoke(eventData);
        }

        private void OnDragEnded(ExpeditionSlotView view, PointerEventData eventData)
        {
            DragEnded?.Invoke(eventData);
        }

        private void OnClicked(ExpeditionSlotView view, PointerEventData eventData)
        {
            var slot = Array.IndexOf(views, view);

            if (shown[slot].HasValue)
            {
                Clicked?.Invoke(shown[slot].Value);
            }
        }
    }
}
