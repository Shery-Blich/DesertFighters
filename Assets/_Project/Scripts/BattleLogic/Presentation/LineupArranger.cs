using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DesertFighters.Presentation
{
    /// <summary>Lets the player drag their own units to reorder the lineup during setup. Sits on the collider covering the player's half of the board and receives the EventSystem drag events (mouse and touch). The dragged unit follows the pointer, a semi-transparent copy marks the target slot, and the units in between slide to make room. Contains no battle rules; it only reports the new order to the controller. Enabled only during setup.</summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class LineupArranger : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private const float TOUCH_RADIUS_FRACTION = 0.5f;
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
            var slot = NearestSlot(press.x);
            var touchRadius = Vector3.Distance(board.GetPlayerSlotPosition(0), board.GetPlayerSlotPosition(1)) * TOUCH_RADIUS_FRACTION;

            if (Vector2.Distance(press, board.GetPlayerSlotPosition(slot)) > touchRadius)
            {
                return;
            }

            dragPointerId = eventData.pointerId;
            originSlot = slot;
            targetSlot = slot;
            dragView = board.PlayerSetupViews[slot];
            copyView = board.ShowCopy(dragView, slot, copyAlpha);
            dragView.SetLifted(true, liftScale);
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
            UpdateTarget(point.x);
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

        /// <summary>Ends a drag in progress by sliding everything back to where it was. Does nothing when no unit is being dragged.</summary>
        private void CancelDrag()
        {
            if (dragView == null)
            {
                return;
            }

            var views = board.PlayerSetupViews;

            for (var slot = 0; slot < views.Count; slot++)
            {
                views[slot].MoveTo(board.GetPlayerSlotPosition(slot), SETUP_SLIDE_SECONDS);
            }

            EndDrag();
        }

        /// <summary>Scales the EventSystem's drag threshold by the screen density, once, so a touch drag feels the same on high-DPI phones. A dpi of 0 (unknown) leaves the threshold as it is.</summary>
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

        /// <summary>The occupied player slot nearest the given world x.</summary>
        private int NearestSlot(float x)
        {
            return Enumerable.Range(0, board.PlayerSetupViews.Count).OrderBy(slot => SlotDistance(slot, x)).First();
        }

        private float SlotDistance(int slot, float x)
        {
            return Mathf.Abs(x - board.GetPlayerSlotPosition(slot).x);
        }

        private void FollowPointer(Vector3 point)
        {
            dragView.SetPosition(point + Vector3.up * liftOffset);
        }

        /// <summary>Moves the target to the occupied slot nearest the pointer, but only once that slot is clearly closer than the current target.</summary>
        private void UpdateTarget(float pointerX)
        {
            var nearest = NearestSlot(pointerX);

            if (nearest == targetSlot || SlotDistance(targetSlot, pointerX) - SlotDistance(nearest, pointerX) < hysteresisMargin)
            {
                return;
            }

            targetSlot = nearest;

            if (copyView != null)
            {
                copyView.MoveTo(board.GetPlayerSlotPosition(targetSlot), SETUP_SLIDE_SECONDS);
            }

            ShiftOthers();
        }

        /// <summary>Slides every other unit to where it would end up if the dragged unit were dropped on the target slot.</summary>
        private void ShiftOthers()
        {
            var order = board.PlayerSetupViews.ToList();
            order.RemoveAt(originSlot);
            order.Insert(targetSlot, dragView);

            for (var slot = 0; slot < order.Count; slot++)
            {
                if (order[slot] != dragView)
                {
                    order[slot].MoveTo(board.GetPlayerSlotPosition(slot), SETUP_SLIDE_SECONDS);
                }
            }
        }

        private void Commit()
        {
            if (originSlot != targetSlot)
            {
                controller.MovePlayerUnit(originSlot, targetSlot);
            }

            dragView.MoveTo(board.GetPlayerSlotPosition(targetSlot), SETUP_SLIDE_SECONDS);
            EndDrag();
        }

        private void EndDrag()
        {
            dragView.SetLifted(false, 1f);
            board.HideCopy(copyView);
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
