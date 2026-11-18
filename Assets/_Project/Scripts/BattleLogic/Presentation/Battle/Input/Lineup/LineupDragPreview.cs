using DesertFighters.Data;

namespace DesertFighters.Presentation
{
    /// <summary>What a setup drag shows before the drop: the semi-transparent copy at the target slot, the other units sliding to make room, and the ghost card in the sidebar. It only redraws when the target or the area under the pointer changes, so slides are not restarted on every drag event.</summary>
    public sealed class LineupDragPreview
    {
        private const float SETUP_SLIDE_SECONDS = 0.15f;

        private readonly BattleBoard board;
        private readonly LineupChangeApplier changes;
        private readonly InventorySidebar sidebar;
        private readonly float copyAlpha;

        private OwnedCharacter entry;
        private int originSlot;
        private UnitView copyView;
        private bool copyShown;
        private int appliedTarget;
        private bool appliedOverSidebar;
        private bool appliedOverBoard;

        public LineupDragPreview(BattleBoard battleBoard, LineupChangeApplier setupChanges, InventorySidebar inventorySidebar, float alpha)
        {
            board = battleBoard;
            changes = setupChanges;
            sidebar = inventorySidebar;
            copyAlpha = alpha;
        }

        /// <summary>originSlot is the dragged unit's slot, or -1 for a sidebar card.</summary>
        public void Begin(OwnedCharacter draggedEntry, int dragOriginSlot)
        {
            entry = draggedEntry;
            originSlot = dragOriginSlot;
            appliedTarget = -2;
            appliedOverSidebar = false;
            appliedOverBoard = false;
        }

        /// <summary>targetSlot is -1 when there is none. overBoard only matters for a card.</summary>
        public void Show(int targetSlot, bool overSidebar, bool overBoard)
        {
            if (appliedTarget == targetSlot && appliedOverSidebar == overSidebar && appliedOverBoard == overBoard)
            {
                return;
            }

            appliedTarget = targetSlot;
            appliedOverSidebar = overSidebar;
            appliedOverBoard = overBoard;

            if (originSlot < 0)
            {
                ShowCard(targetSlot);
            }
            else
            {
                ShowUnit(targetSlot, overSidebar);
            }
        }

        /// <summary>Puts every unit back in its slot (a cancelled drag).</summary>
        public void SnapBack()
        {
            for (var slot = 0; slot < board.PlayerSetupViews.Count; slot++)
            {
                board.PreviewHidden(slot, false);
                board.PlayerSetupViews[slot].Animation.MoveTo(board.GetPlayerSlotPosition(slot), SETUP_SLIDE_SECONDS);
            }
        }

        /// <summary>Removes the copy and the ghost card.</summary>
        public void End()
        {
            HideCopy();
            sidebar.HideGhost();
            entry = null;
        }

        private void ShowUnit(int targetSlot, bool overSidebar)
        {
            if (overSidebar)
            {
                HideCopy();

                // The units behind the origin slot slide forward, as if the unit had left.
                for (var i = 0; i < board.PlayerSetupViews.Count; i++)
                {
                    if (i != originSlot)
                    {
                        board.PlayerSetupViews[i].Animation.MoveTo(board.GetPlayerSlotPosition(i > originSlot ? i - 1 : i), SETUP_SLIDE_SECONDS);
                    }
                }

                sidebar.ShowGhost(entry);
                return;
            }

            sidebar.HideGhost();
            ShowCopyAt(targetSlot);
            ShiftOthers(targetSlot);
        }

        /// <summary>The unit in the target slot hides while the card hovers it, and shows as a ghost card where it would land on the bench.</summary>
        private void ShowCard(int targetSlot)
        {
            var count = board.PlayerSetupViews.Count;
            var displaced = targetSlot >= 0 && targetSlot < count ? changes.Lineup[targetSlot] : null;

            for (var slot = 0; slot < count; slot++)
            {
                board.PreviewHidden(slot, slot == targetSlot);
            }

            if (targetSlot < 0)
            {
                HideCopy();
            }
            else
            {
                ShowCopyAt(targetSlot);
            }

            if (displaced != null)
            {
                sidebar.ShowGhost(displaced);
            }
            else
            {
                sidebar.HideGhost();
            }
        }

        /// <summary>Views between the origin and the target slot slide one slot toward the origin; the rest stay.</summary>
        private void ShiftOthers(int targetSlot)
        {
            var views = board.PlayerSetupViews;

            for (var i = 0; i < views.Count; i++)
            {
                if (i == originSlot)
                {
                    continue;
                }

                var slot = i;

                if (originSlot < targetSlot && i > originSlot && i <= targetSlot)
                {
                    slot = i - 1;
                }
                else if (originSlot > targetSlot && i >= targetSlot && i < originSlot)
                {
                    slot = i + 1;
                }

                views[i].Animation.MoveTo(board.GetPlayerSlotPosition(slot), SETUP_SLIDE_SECONDS);
            }
        }

        private void ShowCopyAt(int slot)
        {
            if (copyShown)
            {
                copyView.Animation.MoveTo(board.GetPlayerSlotPosition(slot), SETUP_SLIDE_SECONDS);
                return;
            }

            copyView = board.ShowCopy(changes.Describe(entry), slot, copyAlpha);
            copyShown = true;
        }

        private void HideCopy()
        {
            board.HideCopy();
            copyShown = false;
        }
    }
}
