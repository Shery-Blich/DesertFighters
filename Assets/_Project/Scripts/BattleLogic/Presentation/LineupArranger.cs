using DesertFighters.Data;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DesertFighters.Presentation
{
    /// <summary>The single owner of every setup drag: a unit to another slot (reorder) or to the sidebar (bench), a sidebar card to a slot (replace) or past the last unit (append).</summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class LineupArranger : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private const float TOUCH_RADIUS_FRACTION = 0.5f;
        private const float SINGLE_UNIT_TOUCH_RADIUS = 1f;
        private const float REFERENCE_DPI = 160f;
        private const float SETUP_SLIDE_SECONDS = 0.15f;

        [Header("References")]
        [SerializeField] private BattleBoard board;
        [SerializeField] private SetupChanges changes;
        [SerializeField] private InventorySidebar sidebar;
        [SerializeField] private Camera worldCamera;

        [Header("Lift")]
        [Tooltip("How far above the pointer the dragged unit is held, in world units, so the finger does not hide it.")]
        [SerializeField, Min(0f)] private float liftOffset = 1f;
        [SerializeField, Min(1f)] private float liftScale = 1.2f;

        [Header("Targeting")]
        [Tooltip("The target slot only changes once another slot is this much closer to the pointer than the current one, in world units.")]
        [SerializeField, Min(0f)] private float hysteresisMargin = 0.3f;

        [Header("Copy")]
        [SerializeField, Range(0f, 1f)] private float copyAlpha = 0.5f;

        private Collider2D dropArea;
        private UnitView dragView;
        private UnitView copyView;
        private OwnedCharacter dragEntry;
        private bool dragging;
        private bool isCardDrag;
        private bool dragThresholdScaled;
        private int dragPointerId;
        private int originSlot;
        private int targetSlot;
        private bool overSidebar;
        private bool overBoard;
        private bool copyShown;
        private int appliedTarget;
        private bool appliedOverSidebar;
        private bool appliedOverBoard;

        private void Awake()
        {
            dropArea = GetComponent<Collider2D>();
        }

        private void OnEnable()
        {
            ScaleDragThreshold();
        }

        private void OnDisable()
        {
            if (board != null && sidebar != null)
            {
                CancelDrag();
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (dragging || board.PlayerSetupViews.Count == 0)
            {
                return;
            }

            var press = ToWorld(eventData.pressPosition);
            var slot = NearestSlot(press, board.PlayerSetupViews.Count);
            var touchRadius = GetTouchRadius();

            if (Vector2.Distance(press, board.GetPlayerSlotPosition(slot)) > touchRadius)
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
            else if (dropArea.OverlapPoint(ToWorld(eventData.position)))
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

        /// <summary>Called by a card in the sidebar. Replaces the unit in the target slot, or appends past the last unit.</summary>
        public void BeginCardDrag(CharacterCard card, PointerEventData eventData)
        {
            if (!enabled || dragging)
            {
                return;
            }

            dragging = true;
            isCardDrag = true;
            dragPointerId = eventData.pointerId;
            dragEntry = card.Entry;
            targetSlot = -1;
            sidebar.SetDragged(dragEntry.InstanceId);
            sidebar.BeginProxy(dragEntry, eventData.position);
            StartPreview();
            UpdatePointer(eventData.position);
        }

        public void DragCard(PointerEventData eventData)
        {
            if (IsDragPointer(eventData))
            {
                UpdatePointer(eventData.position);
            }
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

            for (var slot = 0; slot < board.PlayerSetupViews.Count; slot++)
            {
                board.PreviewHidden(slot, false);
                board.PlayerSetupViews[slot].Animation.MoveTo(board.GetPlayerSlotPosition(slot), SETUP_SLIDE_SECONDS);
            }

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

        /// <summary>Half the smallest distance between neighbouring occupied slots, so uneven spacing never makes two touch areas overlap. A single unit uses a fixed radius.</summary>
        private float GetTouchRadius()
        {
            var count = board.PlayerSetupViews.Count;

            if (count < 2)
            {
                return SINGLE_UNIT_TOUCH_RADIUS;
            }

            var smallest = float.MaxValue;

            for (var slot = 0; slot < count - 1; slot++)
            {
                smallest = Mathf.Min(smallest, Vector2.Distance(board.GetPlayerSlotPosition(slot), board.GetPlayerSlotPosition(slot + 1)));
            }

            return smallest * TOUCH_RADIUS_FRACTION;
        }

        private int NearestSlot(Vector2 point, int slotCount)
        {
            var nearest = 0;
            var nearestDistance = float.MaxValue;

            for (var slot = 0; slot < slotCount; slot++)
            {
                var distance = SlotDistance(slot, point);

                if (distance < nearestDistance)
                {
                    nearest = slot;
                    nearestDistance = distance;
                }
            }

            return nearest;
        }

        private float SlotDistance(int slot, Vector2 point)
        {
            return Vector2.Distance(point, board.GetPlayerSlotPosition(slot));
        }

        private void FollowPointer(Vector3 point)
        {
            dragView.Animation.SetPosition(point + Vector3.up * liftOffset);
        }

        private void UpdatePointer(Vector2 screenPosition)
        {
            var point = ToWorld(screenPosition);
            overSidebar = sidebar.IsOver(screenPosition);

            if (isCardDrag)
            {
                sidebar.MoveProxy(screenPosition);
                overBoard = !overSidebar && dropArea.OverlapPoint(point);

                if (overBoard)
                {
                    UpdateTarget(point, GetCardSlotCount());
                }
                else
                {
                    targetSlot = -1;
                }
            }
            else
            {
                FollowPointer(point);
                UpdateTarget(point, board.PlayerSetupViews.Count);
            }

            ApplyPreview();
        }

        /// <summary>A card can also go to the next free slot, while the lineup is under capacity.</summary>
        private int GetCardSlotCount()
        {
            var count = changes.Lineup.Count;

            return count < changes.Capacity ? count + 1 : count;
        }

        /// <summary>Switches only once another slot is clearly closer than the current target.</summary>
        private void UpdateTarget(Vector2 pointer, int slotCount)
        {
            var nearest = NearestSlot(pointer, slotCount);

            if (targetSlot < 0)
            {
                targetSlot = nearest;
                return;
            }

            if (nearest == targetSlot || SlotDistance(targetSlot, pointer) - SlotDistance(nearest, pointer) < hysteresisMargin)
            {
                return;
            }

            targetSlot = nearest;
        }

        private void StartPreview()
        {
            appliedTarget = -2;
            appliedOverSidebar = false;
            appliedOverBoard = false;
            overSidebar = false;
            overBoard = false;
        }

        /// <summary>Runs only when the target or the area under the pointer changed, so slides are not restarted on every drag event.</summary>
        private void ApplyPreview()
        {
            if (appliedTarget == targetSlot && appliedOverSidebar == overSidebar && appliedOverBoard == overBoard)
            {
                return;
            }

            appliedTarget = targetSlot;
            appliedOverSidebar = overSidebar;
            appliedOverBoard = overBoard;

            if (isCardDrag)
            {
                PreviewCard();
            }
            else
            {
                PreviewUnit();
            }
        }

        private void PreviewUnit()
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

                sidebar.ShowGhost(dragEntry);
                return;
            }

            sidebar.HideGhost();
            ShowCopyAt(targetSlot);
            ShiftOthers();
        }

        private void PreviewCard()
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

        private void ShowCopyAt(int slot)
        {
            if (copyShown)
            {
                copyView.Animation.MoveTo(board.GetPlayerSlotPosition(slot), SETUP_SLIDE_SECONDS);
                return;
            }

            copyView = board.ShowCopy(changes.Describe(dragEntry), slot, copyAlpha);
            copyShown = true;
        }

        private void HideCopy()
        {
            board.HideCopy();
            copyShown = false;
        }

        private void ShiftOthers()
        {
            var views = board.PlayerSetupViews;

            for (var i = 0; i < views.Count; i++)
            {
                if (i == originSlot)
                {
                    continue;
                }

                // Views between the origin and the target slot slide one slot toward the origin; the rest stay.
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

            HideCopy();
            sidebar.HideGhost();
            sidebar.ClearDragged();
            sidebar.EndProxy();
            dragging = false;
            dragView = null;
            dragEntry = null;
        }

        private Vector3 ToWorld(Vector2 screenPosition)
        {
            var point = worldCamera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, -worldCamera.transform.position.z));
            point.z = 0f;
            return point;
        }
    }
}
