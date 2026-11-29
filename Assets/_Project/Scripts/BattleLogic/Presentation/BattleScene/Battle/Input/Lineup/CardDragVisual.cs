using DesertFighters.Data;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>What follows the pointer during a sidebar card drag: inside the sidebar a lifted copy of the card, past it the character itself (the board's lift view), held above the pointer and swaying like a dragged unit, never left of the sidebar's right edge.</summary>
    public sealed class CardDragVisual
    {
        private readonly BattleBoard board;
        private readonly LineupChangeApplier changes;
        private readonly BenchSidebar sidebar;
        private readonly PointerSlotFinder hits;

        private UnitView liftView;

        public CardDragVisual(BattleBoard battleBoard, LineupChangeApplier setupChanges, BenchSidebar inventorySidebar, PointerSlotFinder slotHits)
        {
            board = battleBoard;
            changes = setupChanges;
            sidebar = inventorySidebar;
            hits = slotHits;
        }

        /// <summary>liftOffset and liftScale are the unit drag's; edgeMargin keeps the character's centre that far right of the sidebar edge, in world units.</summary>
        public void Follow(OwnedCharacter entry, Vector2 screenPosition, bool overSidebar, float liftOffset, float liftScale, float edgeMargin)
        {
            if (overSidebar)
            {
                HideCharacter();

                sidebar.ShowDraggedCard(entry, screenPosition);
                return;
            }

            sidebar.HideDraggedCard();
            var position = hits.ToWorld(screenPosition) + Vector3.up * liftOffset;
            position.x = Mathf.Max(position.x, hits.GetViewLeftEdge(screenPosition.y) + edgeMargin);

            if (liftView != null)
            {
                liftView.Animation.SetPosition(position);
                return;
            }

            liftView = board.ShowLifted(changes.Describe(entry), position);
            liftView.Animation.SetLifted(true, liftScale);
        }

        public void Hide()
        {
            HideCharacter();
            sidebar.HideDraggedCard();
        }

        private void HideCharacter()
        {
            if (liftView != null)
            {
                board.HideLifted();
                liftView = null;
            }
        }
    }
}
