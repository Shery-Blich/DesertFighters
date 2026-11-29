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
        private readonly InventoryOwnedCharacters ownedCharacters;
        private int?[] shown = new int?[SavedCharacters.SLOT_COUNT];

        public InventorySlotsPanel(ExpeditionSlotView[] views, TMP_Text counter, GameObject area, Button goButton, string counterFormat, InventoryOwnedCharacters ownedCharacters)
        {
            this.views = views;
            this.counter = counter;
            this.area = area;
            this.goButton = goButton;
            this.counterFormat = counterFormat;
            this.ownedCharacters = ownedCharacters;

            for (var i = 0; i < views.Length; i++)
            {
                views[i].SetSlotNumber(i + 1);
                views[i].DragStarted += OnDragStarted;
                views[i].Dragged += OnDragged;
                views[i].DragEnded += OnDragEnded;
                views[i].Clicked += OnClicked;
            }
        }

        /// <summary>A filled slot's drag began: the slot and the owned character index in it.</summary>
        public event Action<int, int, PointerEventData> DragStarted;

        public event Action<PointerEventData> Dragged;

        public event Action<PointerEventData> DragEnded;

        /// <summary>A filled slot was tapped: the owned character index in it.</summary>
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

        public void ShowSlots(IReadOnlyList<int?> slots, int selectedOwnedCharacterIndex, bool selectMode)
        {
            shown = slots.ToArray();

            for (var i = 0; i < views.Length; i++)
            {
                ShowSlot(i, selectedOwnedCharacterIndex);
            }

            counter.text = string.Format(counterFormat, shown.Count(ownedCharacterIndex => ownedCharacterIndex.HasValue), SavedCharacters.SLOT_COUNT);
            SetGoInteractable(selectMode, true);
        }

        /// <summary>Go works in select mode with something in slots 1-3, unless all input is stopped.</summary>
        public void SetGoInteractable(bool selectMode, bool inputAllowed)
        {
            goButton.interactable = inputAllowed && selectMode && InventorySlotEdits.CanStartExpedition(shown);
        }

        public void SetDragged(int slotIndex, bool dragged)
        {
            views[slotIndex].SetDragged(dragged);
        }

        /// <summary>The slot under the screen point, or -1.</summary>
        public int FindSlotIndexAt(Vector2 screenPosition)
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

        public void HighlightSlot(int slotIndex)
        {
            for (var i = 0; i < views.Length; i++)
            {
                views[i].SetHighlighted(i == slotIndex);
            }
        }

        private void ShowSlot(int index, int selectedOwnedCharacterIndex)
        {
            var view = views[index];
            view.SetHighlighted(false);

            if (!shown[index].HasValue)
            {
                view.ClearCharacter();
                return;
            }

            var ownedCharacterIndex = shown[index].Value;
            var info = ownedCharacters.GetCardInfo(ownedCharacterIndex);
            view.ShowCharacter(info.DisplayName, info.Hp, info.Atk, info.Sprite);
            view.SetSelected(ownedCharacterIndex == selectedOwnedCharacterIndex);
        }

        private void OnDragStarted(ExpeditionSlotView view, PointerEventData eventData)
        {
            var slotIndex = Array.IndexOf(views, view);

            if (shown[slotIndex].HasValue)
            {
                DragStarted?.Invoke(slotIndex, shown[slotIndex].Value, eventData);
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
            var slotIndex = Array.IndexOf(views, view);

            if (shown[slotIndex].HasValue)
            {
                Clicked?.Invoke(shown[slotIndex].Value);
            }
        }
    }
}
