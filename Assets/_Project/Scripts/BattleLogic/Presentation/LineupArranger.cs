using UnityEngine;
using UnityEngine.EventSystems;

namespace DesertFighters.Presentation
{
    [RequireComponent(typeof(Collider2D))]
    public sealed class LineupArranger : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private const float TOUCH_RADIUS_FRACTION = 0.5f;
        private const float SINGLE_UNIT_TOUCH_RADIUS = 1f;
        private const float REFERENCE_DPI = 160f;
        private const float SETUP_SLIDE_SECONDS = 0.15f;

        [Header("References")]
        [SerializeField] private BattleBoard board;
        [SerializeField] private BattleController controller;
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
        private bool dragThresholdScaled;
        private int dragPointerId;
        private int originSlot;
        private int targetSlot;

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
            if (board != null)
            {
                CancelDrag();
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (dragView != null || board.PlayerSetupViews.Count == 0)
            {
                return;
            }

            var press = ToWorld(eventData.pressPosition);
            var slot = NearestSlot(press);
            var touchRadius = GetTouchRadius();

            if (Vector2.Distance(press, board.GetPlayerSlotPosition(slot)) > touchRadius)
            {
                return;
            }

            dragPointerId = eventData.pointerId;
            originSlot = slot;
            targetSlot = slot;
            dragView = board.PlayerSetupViews[slot];
            copyView = board.ShowCopy(dragView, slot, copyAlpha);
            dragView.Animation.SetLifted(true, liftScale);
            FollowPointer(ToWorld(eventData.position));
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!IsDragPointer(eventData))
            {
                return;
            }

            var point = ToWorld(eventData.position);
            FollowPointer(point);
            UpdateTarget(point);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!IsDragPointer(eventData))
            {
                return;
            }

            if (dropArea.OverlapPoint(ToWorld(eventData.position)))
            {
                Commit();
            }
            else
            {
                CancelDrag();
            }
        }

        private void CancelDrag()
        {
            if (dragView == null)
            {
                return;
            }

            var views = board.PlayerSetupViews;

            for (var slot = 0; slot < views.Count; slot++)
            {
                views[slot].Animation.MoveTo(board.GetPlayerSlotPosition(slot), SETUP_SLIDE_SECONDS);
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
            return dragView != null && eventData.pointerId == dragPointerId;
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

        private int NearestSlot(Vector2 point)
        {
            var nearest = 0;
            var nearestDistance = float.MaxValue;

            for (var slot = 0; slot < board.PlayerSetupViews.Count; slot++)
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

        /// <summary>Switches only once the other slot is clearly closer than the current target.</summary>
        private void UpdateTarget(Vector2 pointer)
        {
            var nearest = NearestSlot(pointer);

            if (nearest == targetSlot || SlotDistance(targetSlot, pointer) - SlotDistance(nearest, pointer) < hysteresisMargin)
            {
                return;
            }

            targetSlot = nearest;

            if (copyView != null)
            {
                copyView.Animation.MoveTo(board.GetPlayerSlotPosition(targetSlot), SETUP_SLIDE_SECONDS);
            }

            ShiftOthers();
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

                // Views between the origin and the target slide one slot toward the origin; the rest stay.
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

        private void Commit()
        {
            if (originSlot != targetSlot)
            {
                controller.MovePlayerUnit(originSlot, targetSlot);
            }

            dragView.Animation.MoveTo(board.GetPlayerSlotPosition(targetSlot), SETUP_SLIDE_SECONDS);
            EndDrag();
        }

        private void EndDrag()
        {
            dragView.Animation.SetLifted(false, 1f);
            board.HideCopy();
            dragView = null;
            copyView = null;
        }

        private Vector3 ToWorld(Vector2 screenPosition)
        {
            var point = worldCamera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, -worldCamera.transform.position.z));
            point.z = 0f;
            return point;
        }
    }
}
