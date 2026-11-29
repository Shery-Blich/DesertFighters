using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DesertFighters.Presentation
{
    /// <summary>Every inventory drag: a sidebar card or a slot's character follows the pointer as a card copy, the slot under it is highlighted, and a slot's character shows a ghost in the sidebar when held over it. It only reports where the drag ended; the owner edits the slots.</summary>
    public sealed class InventoryDragController
    {
        private readonly InventorySlotsPanel slotsPanel;
        private readonly SidebarCardList sidebar;
        private readonly CardProxy proxy;
        private readonly InventoryParty party;
        private float cardScale = 1f;
        private bool dragging;
        private int dragPosition;
        private int dragSlot;

        public InventoryDragController(InventorySlotsPanel slotsPanel, SidebarCardList sidebar, CardProxy proxy, InventoryParty party)
        {
            this.slotsPanel = slotsPanel;
            this.sidebar = sidebar;
            this.proxy = proxy;
            this.party = party;
            sidebar.DragStarted += OnSidebarDragStarted;
            sidebar.Dragged += Move;
            sidebar.DragEnded += End;
            slotsPanel.DragStarted += OnSlotDragStarted;
            slotsPanel.Dragged += Move;
            slotsPanel.DragEnded += End;
        }

        /// <summary>The character at a party position was dropped on a slot. fromSlot is the slot it came from, or -1 when it came from the sidebar.</summary>
        public event Action<int, int, int> DroppedOnSlot;

        /// <summary>A slot's character was dropped on the sidebar: the slot it came from.</summary>
        public event Action<int> DroppedOnSidebar;

        /// <summary>The drag ended somewhere else.</summary>
        public event Action DragCancelled;

        public void Dispose()
        {
            sidebar.DragStarted -= OnSidebarDragStarted;
            sidebar.Dragged -= Move;
            sidebar.DragEnded -= End;
            slotsPanel.DragStarted -= OnSlotDragStarted;
            slotsPanel.Dragged -= Move;
            slotsPanel.DragEnded -= End;
        }

        public void SetScale(float scale)
        {
            cardScale = scale;
            proxy.SetScale(scale);
        }

        /// <summary>Drops the copy and the ghost without reporting a drop.</summary>
        public void Cancel()
        {
            proxy.Hide();
            dragging = false;
            sidebar.SetGhost(-1);
        }

        private void OnSidebarDragStarted(int position, PointerEventData eventData)
        {
            Begin(position, -1, eventData);
            sidebar.SetDragged(position);
        }

        private void OnSlotDragStarted(int slot, int position, PointerEventData eventData)
        {
            Begin(position, slot, eventData);
            slotsPanel.SetDragged(slot, true);
        }

        private void Begin(int position, int fromSlot, PointerEventData eventData)
        {
            dragging = true;
            dragPosition = position;
            dragSlot = fromSlot;
            var info = party.Describe(position);
            proxy.Show(info.DisplayName, info.Hp, info.Atk, cardScale);
            Move(eventData);
        }

        private void Move(PointerEventData eventData)
        {
            if (!dragging)
            {
                return;
            }

            proxy.MoveTo(eventData.position);
            var target = slotsPanel.FindSlot(eventData.position);
            slotsPanel.Highlight(target);
            sidebar.SetGhost(target < 0 && dragSlot >= 0 && sidebar.Contains(eventData.position) ? dragPosition : -1);
        }

        private void End(PointerEventData eventData)
        {
            if (!dragging)
            {
                return;
            }

            var target = slotsPanel.FindSlot(eventData.position);
            var overSidebar = target < 0 && sidebar.Contains(eventData.position);
            Cancel();

            if (target >= 0)
            {
                DroppedOnSlot?.Invoke(dragPosition, dragSlot, target);
            }
            else if (overSidebar && dragSlot >= 0)
            {
                DroppedOnSidebar?.Invoke(dragSlot);
            }
            else
            {
                DragCancelled?.Invoke();
            }
        }
    }
}
