using System.Collections.Generic;
using DesertFighters.Data;
using DesertFighters.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>The single owner of every setup drag: a unit to another slot (reorder) or to the sidebar (bench), a sidebar card to a slot (replace) or past the last unit (append). A click on any unit, player or enemy, selects it and opens its ability window; a press anywhere else closes it.</summary>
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

        [Header("Card drag")]
        [Tooltip("The character held over the board stays at least this far right of the sidebar's right edge, in world units, so it never covers the sidebar.")]
        [SerializeField, Min(0f)] private float sidebarEdgeMargin = 0.75f;

        private readonly List<RaycastResult> raycastResults = new List<RaycastResult>();
        private PointerEventData raycastPointer;
        private Collider2D dropArea;
        private UnitView liftView;
        private UnitView selectedView;
        private TeamTypeEnum selectedTeam;
        private int selectedSlot = -1;
        private Vector2 pressPosition;
        private bool pressOverUi;
        private bool pressDragged;
        private bool proxyShown;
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
                Deselect();
                CancelDrag();
            }
        }

        private void Update()
        {
            UpdateSelection();
        }

        /// <summary>A press anywhere but on the selected unit closes it; a press and release on a unit without dragging selects it (or closes it when it is the selected one). Presses on the UI never select.</summary>
        private void UpdateSelection()
        {
            var pointer = Pointer.current;

            if (pointer == null)
            {
                return;
            }

            var position = pointer.position.ReadValue();

            if (pointer.press.wasPressedThisFrame)
            {
                pressPosition = position;
                pressDragged = false;
                pressOverUi = IsOverUi(position);

                if (selectedView != null && (pressOverUi || !IsTouched(position, selectedTeam, selectedSlot)))
                {
                    Deselect();
                }
            }

            if (!pointer.press.wasReleasedThisFrame || pressDragged || dragging || pressOverUi)
            {
                return;
            }

            var threshold = EventSystem.current != null ? EventSystem.current.pixelDragThreshold : 0;

            if ((position - pressPosition).sqrMagnitude > threshold * threshold || !FindTouchedUnit(position, out var team, out var slot))
            {
                return;
            }

            if (selectedView != null && team == selectedTeam && slot == selectedSlot)
            {
                Deselect();
            }
            else
            {
                Select(team, slot);
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            pressDragged = true;
            Deselect();

            if (dragging)
            {
                return;
            }

            var slot = FindTouchedSlot(TeamTypeEnum.Player, ToWorld(eventData.pressPosition));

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

        /// <summary>Called by a card in the sidebar. Inside the sidebar a copy of the card follows the pointer; over the board the character does, and replaces the unit in the target slot, or goes past the last unit. Dropped anywhere else, nothing changes.</summary>
        public void BeginCardDrag(CharacterCard card, PointerEventData eventData)
        {
            if (!enabled || dragging)
            {
                return;
            }

            pressDragged = true;
            Deselect();
            dragging = true;
            isCardDrag = true;
            dragPointerId = eventData.pointerId;
            dragEntry = card.Entry;
            targetSlot = -1;
            sidebar.SetDragged(dragEntry.InstanceId);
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

        /// <summary>True when the topmost thing under the point is UI (the sidebar, a button, a panel).</summary>
        private bool IsOverUi(Vector2 screenPosition)
        {
            var eventSystem = EventSystem.current;

            if (eventSystem == null)
            {
                return false;
            }

            raycastPointer ??= new PointerEventData(eventSystem);
            raycastPointer.position = screenPosition;
            raycastResults.Clear();
            eventSystem.RaycastAll(raycastPointer, raycastResults);
            return raycastResults.Count > 0 && raycastResults[0].module is GraphicRaycaster;
        }

        private IReadOnlyList<UnitView> GetSetupViews(TeamTypeEnum team)
        {
            return team == TeamTypeEnum.Player ? board.PlayerSetupViews : board.EnemySetupViews;
        }

        /// <summary>Half the smallest distance between neighbouring occupied slots, so uneven spacing never makes two touch areas overlap. A single unit uses a fixed radius.</summary>
        private float GetTouchRadius(TeamTypeEnum team)
        {
            var count = GetSetupViews(team).Count;

            if (count < 2)
            {
                return SINGLE_UNIT_TOUCH_RADIUS;
            }

            var smallest = float.MaxValue;

            for (var slot = 0; slot < count - 1; slot++)
            {
                smallest = Mathf.Min(smallest, Vector2.Distance(board.GetSlotPosition(team, slot), board.GetSlotPosition(team, slot + 1)));
            }

            return smallest * TOUCH_RADIUS_FRACTION;
        }

        /// <summary>The team's setup unit under the world point, or -1.</summary>
        private int FindTouchedSlot(TeamTypeEnum team, Vector2 point)
        {
            var count = GetSetupViews(team).Count;

            if (count == 0)
            {
                return -1;
            }

            var slot = NearestSlot(team, point, count);

            return Vector2.Distance(point, board.GetSlotPosition(team, slot)) <= GetTouchRadius(team) ? slot : -1;
        }

        /// <summary>The setup unit of either team under the screen point; the nearer one when both are in reach.</summary>
        private bool FindTouchedUnit(Vector2 screenPosition, out TeamTypeEnum team, out int slot)
        {
            var point = ToWorld(screenPosition);
            var playerSlot = FindTouchedSlot(TeamTypeEnum.Player, point);
            var enemySlot = FindTouchedSlot(TeamTypeEnum.Enemy, point);

            if (playerSlot >= 0 && (enemySlot < 0 || Vector2.Distance(point, board.GetSlotPosition(TeamTypeEnum.Player, playerSlot)) <= Vector2.Distance(point, board.GetSlotPosition(TeamTypeEnum.Enemy, enemySlot))))
            {
                team = TeamTypeEnum.Player;
                slot = playerSlot;
                return true;
            }

            team = TeamTypeEnum.Enemy;
            slot = enemySlot;
            return enemySlot >= 0;
        }

        private bool IsTouched(Vector2 screenPosition, TeamTypeEnum team, int slot)
        {
            return FindTouchedUnit(screenPosition, out var touchedTeam, out var touchedSlot) && touchedTeam == team && touchedSlot == slot;
        }

        /// <summary>Springs the unit up and opens its ability window, when it has any ability descriptions.</summary>
        private void Select(TeamTypeEnum team, int slot)
        {
            Deselect();
            selectedTeam = team;
            selectedSlot = slot;
            selectedView = GetSetupViews(team)[slot];
            selectedView.Animation.SetSelected(true);
            var descriptions = selectedView.AbilityDescriptions;

            if (descriptions != null && descriptions.Count > 0)
            {
                board.ShowSlotAbilities(team, slot, string.Join("\n", descriptions));
            }
        }

        private void Deselect()
        {
            if (selectedView == null)
            {
                return;
            }

            selectedView.Animation.SetSelected(false);
            board.HideSlotAbilities(selectedTeam, selectedSlot);
            selectedView = null;
            selectedSlot = -1;
        }

        /// <summary>Above the pointer, like a lifted unit, but never left of the sidebar's right edge (the left edge of the board camera's view).</summary>
        private Vector3 GetCardLiftPosition(Vector2 screenPosition)
        {
            var point = ToWorld(screenPosition) + Vector3.up * liftOffset;
            var edge = ToWorld(new Vector2(worldCamera.pixelRect.xMin, screenPosition.y)).x;
            point.x = Mathf.Max(point.x, edge + sidebarEdgeMargin);
            return point;
        }

        private void ShowLift(Vector2 screenPosition)
        {
            var position = GetCardLiftPosition(screenPosition);

            if (liftView != null)
            {
                liftView.Animation.SetPosition(position);
                return;
            }

            liftView = board.ShowLifted(changes.Describe(dragEntry), position);
            liftView.Animation.SetLifted(true, liftScale);
        }

        private void HideLift()
        {
            if (liftView != null)
            {
                board.HideLifted();
                liftView = null;
            }
        }

        private void HideProxy()
        {
            if (proxyShown)
            {
                sidebar.EndProxy();
                proxyShown = false;
            }
        }

        private int NearestSlot(TeamTypeEnum team, Vector2 point, int slotCount)
        {
            var nearest = 0;
            var nearestDistance = float.MaxValue;

            for (var slot = 0; slot < slotCount; slot++)
            {
                var distance = Vector2.Distance(point, board.GetSlotPosition(team, slot));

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
            var wasOverSidebar = overSidebar;
            overSidebar = sidebar.IsOver(screenPosition);

            if (isCardDrag)
            {
                overBoard = !overSidebar && dropArea.OverlapPoint(point);

                // Inside the sidebar a copy of the card follows the pointer; past it, the character takes its place.
                if (overSidebar)
                {
                    HideLift();

                    if (wasOverSidebar && proxyShown)
                    {
                        sidebar.MoveProxy(screenPosition);
                    }
                    else
                    {
                        sidebar.BeginProxy(dragEntry, screenPosition);
                        proxyShown = true;
                    }

                    targetSlot = -1;
                }
                else
                {
                    HideProxy();
                    ShowLift(screenPosition);

                    if (overBoard)
                    {
                        UpdateTarget(point, GetCardSlotCount());
                    }
                    else
                    {
                        targetSlot = -1;
                    }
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
            var nearest = NearestSlot(TeamTypeEnum.Player, pointer, slotCount);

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
            HideLift();
            HideProxy();
            sidebar.HideGhost();
            sidebar.ClearDragged();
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
