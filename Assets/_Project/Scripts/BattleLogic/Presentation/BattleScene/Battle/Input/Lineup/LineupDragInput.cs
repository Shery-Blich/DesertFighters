using DesertFighters.Data;
using DesertFighters.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DesertFighters.Presentation
{
    /// <summary>The single owner of every setup drag: a unit to another slot (reorder) or to the sidebar (bench), a sidebar card to a slot (replace) or past the last unit (append). The preview is drawn by LineupDragPreview, a card's floating copy or character by CardDragVisual; selecting a unit is UnitSelectionInput's, which this turns on and off with the setup.</summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class LineupDragInput : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private const float REFERENCE_DPI = 160f;
        private const float SETUP_SLIDE_SECONDS = 0.15f;

        [Header("References")]
        [SerializeField] private BattleBoard board;
        [SerializeField] private LineupChangeApplier changes;
        [SerializeField] private BenchSidebar sidebar;
        [SerializeField] private Camera worldCamera;
        [Tooltip("Selecting units to read their abilities. On only while the setup is.")]
        [SerializeField] private UnitSelectionInput selection;

        [Header("Lift")]
        [Tooltip("How far above the pointer the dragged unit is held, in world units, so the finger does not hide it.")]
        [SerializeField, Min(0f)] private float liftOffset = 1f;
        [SerializeField, Min(1f)] private float liftScale = 1.2f;

        [Header("Targeting")]
        [Tooltip("The target slot only changes once another slot is this much closer to the pointer than the current one, in world units.")]
        [SerializeField, Min(0f)] private float hysteresisMargin = 0.3f;

        [Header("Copy")]
        [SerializeField, Range(0f, 1f)] private float copyAlpha = 0.5f;

        [Header("Card drag")]
        [Tooltip("The character held over the board stays at least this far right of the sidebar's right edge, in world units, so it never covers the sidebar.")]
        [SerializeField, Min(0f)] private float sidebarEdgeMargin = 0.75f;

        private Collider2D dropArea;
        private PointerSlotFinder hits;
        private LineupDragPreview preview;
        private CardDragVisual cardLift;
        private UnitView dragView;
        private OwnedCharacter dragEntry;
        private bool dragging;
        private bool isCardDrag;
        private bool dragThresholdScaled;
        private int dragPointerId;
        private int originSlot;
        private int targetSlot;
        private bool overSidebar;
        private bool overBoard;

        private void Awake()
        {
            dropArea = GetComponent<Collider2D>();
            hits = new PointerSlotFinder(board, worldCamera);
            preview = new LineupDragPreview(board, changes, sidebar, copyAlpha);
            cardLift = new CardDragVisual(board, changes, sidebar, hits);
        }

        private void OnEnable()
        {
            ScaleDragThreshold();

            if (selection != null)
            {
                selection.enabled = true;
            }
        }

        private void OnDisable()
        {
            if (selection != null)
            {
                selection.enabled = false;
            }

            if (board != null && sidebar != null && preview != null)
            {
                CancelDrag();
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            selection.OnDragStarted();

            if (dragging)
            {
                return;
            }

            var slot = hits.FindTouchedSlot(TeamTypeEnum.Player, hits.ToWorld(eventData.pressPosition));

            if (slot < 0)
            {
                return;
            }

            dragging = true;
            isCardDrag = false;
            dragPointerId = eventData.pointerId;
            originSlot = slot;
            targetSlot = slot;
            dragEntry = changes.Lineup[slot];
            dragView = board.PlayerSetupViews[slot];
            dragView.Animation.SetLifted(true, liftScale);
            StartPreview();
            UpdatePointer(eventData.position);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (IsDragPointer(eventData))
            {
                UpdatePointer(eventData.position);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!IsDragPointer(eventData))
            {
                return;
            }

            UpdatePointer(eventData.position);

            if (overSidebar)
            {
                changes.Bench(originSlot);
            }
            else if (dropArea.OverlapPoint(hits.ToWorld(eventData.position)))
            {
                CommitMove();
            }
            else
            {
                CancelDrag();
                return;
            }

            EndDrag();
        }

        /// <summary>Called by a card in the sidebar. Over the board the character replaces the unit in the target slot, or goes past the last unit. Dropped anywhere else, nothing changes.</summary>
        public void BeginSidebarCardDrag(OwnedCharacter ownedCharacter, PointerEventData eventData)
        {
            if (!enabled || dragging)
            {
                return;
            }

            selection.OnDragStarted();
            dragging = true;
            isCardDrag = true;
            dragPointerId = eventData.pointerId;
            dragEntry = ownedCharacter;
            originSlot = -1;
            targetSlot = -1;
            sidebar.SetDragged(dragEntry.InstanceId);
            StartPreview();
            UpdatePointer(eventData.position);
        }

        public void DragCard(PointerEventData eventData)
        {
            OnDrag(eventData);
        }

        public void EndCardDrag(PointerEventData eventData)
        {
            if (!IsDragPointer(eventData))
            {
                return;
            }

            UpdatePointer(eventData.position);

            if (!overBoard || targetSlot < 0)
            {
                CancelDrag();
                return;
            }

            if (targetSlot < changes.Lineup.Count)
            {
                changes.Replace(dragEntry.InstanceId, targetSlot);
            }
            else
            {
                changes.Append(dragEntry.InstanceId);
            }

            EndDrag();
        }

        /// <summary>Puts every unit back in its slot and removes every preview.</summary>
        private void CancelDrag()
        {
            if (!dragging)
            {
                return;
            }

            preview.SnapBack();
            EndDrag();
        }

        /// <summary>Scaled by screen density, once, so a touch drag feels the same on high-DPI phones. A dpi of 0 (unknown) leaves it as it is.</summary>
        private void ScaleDragThreshold()
        {
            if (dragThresholdScaled || EventSystem.current == null)
            {
                return;
            }

            var dpi = Screen.dpi > 0f ? Screen.dpi : REFERENCE_DPI;
            EventSystem.current.pixelDragThreshold = Mathf.Max(1, Mathf.RoundToInt(EventSystem.current.pixelDragThreshold * dpi / REFERENCE_DPI));
            dragThresholdScaled = true;
        }

        private bool IsDragPointer(PointerEventData eventData)
        {
            return dragging && eventData.pointerId == dragPointerId;
        }

        private void UpdatePointer(Vector2 screenPosition)
        {
            var point = hits.ToWorld(screenPosition);
            overSidebar = sidebar.IsPointerOverSidebar(screenPosition);

            if (isCardDrag)
            {
                overBoard = !overSidebar && dropArea.OverlapPoint(point);
                cardLift.Follow(dragEntry, screenPosition, overSidebar, liftOffset, liftScale, sidebarEdgeMargin);

                targetSlot = overBoard ? hits.NextTarget(targetSlot, point, GetCardSlotCount(), hysteresisMargin) : -1;
            }
            else
            {
                dragView.Animation.SetPosition(point + Vector3.up * liftOffset);
                targetSlot = hits.NextTarget(targetSlot, point, board.PlayerSetupViews.Count, hysteresisMargin);
            }

            preview.Show(targetSlot, overSidebar, overBoard);
        }

        /// <summary>A card can also go to the next free slot, while the lineup is under capacity.</summary>
        private int GetCardSlotCount()
        {
            var count = changes.Lineup.Count;

            return count < changes.Capacity ? count + 1 : count;
        }

        private void StartPreview()
        {
            overSidebar = false;
            overBoard = false;
            preview.Begin(dragEntry, originSlot);
        }

        private void CommitMove()
        {
            if (originSlot != targetSlot)
            {
                changes.Reorder(originSlot, targetSlot);
            }

            dragView.Animation.MoveTo(board.GetPlayerSlotPosition(targetSlot), SETUP_SLIDE_SECONDS);
        }

        private void EndDrag()
        {
            if (dragView != null)
            {
                dragView.Animation.SetLifted(false, 1f);
            }

            preview.End();
            cardLift.Hide();
            sidebar.ClearDragged();
            dragging = false;
            dragView = null;
            dragEntry = null;
        }
    }
}
