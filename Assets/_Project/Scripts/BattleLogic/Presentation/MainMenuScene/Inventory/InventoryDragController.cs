using System;
using DesertFighters.Data;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DesertFighters.Presentation
{
    /// <summary>Every inventory drag: a sidebar card or a slot's character follows the pointer as a card copy, the slot under it is highlighted, and a slot's character shows a ghost in the sidebar when held over it. It only reports where the drag ended; the owner edits the slots.</summary>
    public sealed class InventoryDragController
    {
        private readonly InventorySlotsPanel slotsPanel;
        private readonly InventorySidebar sidebar;
        private readonly DraggedCard draggedCard;
        private readonly InventoryOwnedCharacters ownedCharacters;
        private float cardScale = 1f;
        private bool dragging;
        private int dragOwnedCharacterIndex;
        private int dragSlotIndex;
        private CharacterDefinition dragDefinition;

        public InventoryDragController(InventorySlotsPanel slotsPanel, InventorySidebar sidebar, DraggedCard draggedCard, InventoryOwnedCharacters ownedCharacters)
        {
            this.slotsPanel = slotsPanel;
            this.sidebar = sidebar;
            this.draggedCard = draggedCard;
            this.ownedCharacters = ownedCharacters;
            sidebar.DragStarted += OnSidebarDragStarted;
            sidebar.Dragged += MoveDrag;
            sidebar.DragEnded += EndDrag;
            slotsPanel.DragStarted += OnSlotDragStarted;
            slotsPanel.Dragged += MoveDrag;
            slotsPanel.DragEnded += EndDrag;
        }

        /// <summary>The character at an owned character index was dropped on a slot. fromSlotIndex is the slot it came from, or -1 when it came from the sidebar.</summary>
        public event Action<int, int, int> DroppedOnSlot;

        /// <summary>A slot's character was dropped on the sidebar: the slot it came from.</summary>
        public event Action<int> DroppedOnSidebar;

        /// <summary>The drag ended somewhere else.</summary>
        public event Action DragCancelled;

        public void Dispose()
        {
            sidebar.DragStarted -= OnSidebarDragStarted;
            sidebar.Dragged -= MoveDrag;
            sidebar.DragEnded -= EndDrag;
            slotsPanel.DragStarted -= OnSlotDragStarted;
            slotsPanel.Dragged -= MoveDrag;
            slotsPanel.DragEnded -= EndDrag;
        }

        public void SetScale(float scale)
        {
            cardScale = scale;
            draggedCard.SetScale(scale);
        }

        /// <summary>Drops the copy and the ghost without reporting a drop.</summary>
        public void CancelDrag()
        {
            draggedCard.Hide();
            dragging = false;
            sidebar.SetGhost(-1);
        }

        private void OnSidebarDragStarted(int ownedCharacterIndex, PointerEventData eventData)
        {
            BeginDrag(ownedCharacterIndex, -1, eventData);
            sidebar.SetDragged(ownedCharacterIndex);
        }

        private void OnSlotDragStarted(int slotIndex, int ownedCharacterIndex, PointerEventData eventData)
        {
            BeginDrag(ownedCharacterIndex, slotIndex, eventData);
            slotsPanel.SetDragged(slotIndex, true);
        }

        private void BeginDrag(int ownedCharacterIndex, int fromSlotIndex, PointerEventData eventData)
        {
            dragging = true;
            dragOwnedCharacterIndex = ownedCharacterIndex;
            dragSlotIndex = fromSlotIndex;
            dragDefinition = ownedCharacters.GetCardDefinition(ownedCharacterIndex);
            MoveDrag(eventData);
        }

        private void MoveDrag(PointerEventData eventData)
        {
            if (!dragging)
            {
                return;
            }

            draggedCard.FollowPointer(dragDefinition, eventData.position, cardScale);
            var target = slotsPanel.FindSlotIndexAt(eventData.position);
            slotsPanel.HighlightSlot(target);
            sidebar.SetGhost(target < 0 && dragSlotIndex >= 0 && sidebar.Contains(eventData.position) ? dragOwnedCharacterIndex : -1);
        }

        private void EndDrag(PointerEventData eventData)
        {
            if (!dragging)
            {
                return;
            }

            var target = slotsPanel.FindSlotIndexAt(eventData.position);
            var overSidebar = target < 0 && sidebar.Contains(eventData.position);
            CancelDrag();

            if (target >= 0)
            {
                DroppedOnSlot?.Invoke(dragOwnedCharacterIndex, dragSlotIndex, target);
            }
            else if (overSidebar && dragSlotIndex >= 0)
            {
                DroppedOnSidebar?.Invoke(dragSlotIndex);
            }
            else
            {
                DragCancelled?.Invoke();
            }
        }
    }
}
