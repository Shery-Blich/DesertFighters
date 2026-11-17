using System.Collections.Generic;
using DesertFighters.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>Selecting a setup unit, player or enemy: a press and release on it without dragging springs it up and opens its ability window, showing the unit's own ability descriptions. A press anywhere else closes it. LineupDragInput turns it on and off with the setup. It reacts to the pointer's press and release events (an Input System action), so nothing runs between presses.</summary>
    public sealed class UnitSelectionInput : MonoBehaviour
    {
        private const string PRESS_BINDING = "<Pointer>/press";

        [Header("References")]
        [SerializeField] private BattleBoard board;
        [SerializeField] private Camera worldCamera;

        private readonly List<RaycastResult> raycastResults = new List<RaycastResult>();
        private PointerEventData raycastPointer;
        private PointerSlotFinder hits;
        private InputAction pressAction;
        private UnitView selectedView;
        private TeamTypeEnum selectedTeam;
        private int selectedSlot = -1;
        private Vector2 pressPosition;
        private bool pressOverUi;
        private bool pressDragged;

        private void Awake()
        {
            hits = new PointerSlotFinder(board, worldCamera);
            pressAction = new InputAction(nameof(UnitSelectionInput), InputActionType.Button, PRESS_BINDING);
            pressAction.performed += OnPressed;
            pressAction.canceled += OnReleased;
        }

        private void OnEnable()
        {
            pressAction.Enable();
        }

        private void OnDisable()
        {
            pressAction.Disable();
            Deselect();
        }

        private void OnDestroy()
        {
            pressAction.performed -= OnPressed;
            pressAction.canceled -= OnReleased;
            pressAction.Dispose();
        }

        /// <summary>A press anywhere but on the selected unit closes it. Presses on the UI never select.</summary>
        private void OnPressed(InputAction.CallbackContext context)
        {
            var position = GetPointerPosition();
            pressPosition = position;
            pressDragged = false;
            pressOverUi = IsOverUi(position);

            if (selectedView != null && (pressOverUi || !IsSelected(position)))
            {
                Deselect();
            }
        }

        /// <summary>A press and release on a unit without dragging selects it, or closes it when it is the selected one.</summary>
        private void OnReleased(InputAction.CallbackContext context)
        {
            if (pressDragged || pressOverUi)
            {
                return;
            }

            var position = GetPointerPosition();
            var threshold = EventSystem.current != null ? EventSystem.current.pixelDragThreshold : 0;

            if ((position - pressPosition).sqrMagnitude > threshold * threshold || !hits.FindTouchedUnit(position, out var team, out var slot))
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

        /// <summary>Called when a drag starts: the press becomes a drag, so its release selects nothing, and the open window closes.</summary>
        public void OnDragStarted()
        {
            pressDragged = true;
            Deselect();
        }

        public void Deselect()
        {
            if (selectedView == null)
            {
                return;
            }

            selectedView.Animation.SetSelected(false);
            selectedView.HideAbilities();
            selectedView = null;
            selectedSlot = -1;
        }

        /// <summary>Springs the unit up and opens its ability window, when it has any ability descriptions.</summary>
        private void Select(TeamTypeEnum team, int slot)
        {
            Deselect();
            selectedTeam = team;
            selectedSlot = slot;
            selectedView = hits.GetSetupViews(team)[slot];
            selectedView.Animation.SetSelected(true);
            selectedView.ShowAbilities();
        }

        /// <summary>Where the pointer that pressed is now, in screen pixels.</summary>
        private static Vector2 GetPointerPosition()
        {
            return Pointer.current != null ? Pointer.current.position.ReadValue() : Vector2.zero;
        }

        private bool IsSelected(Vector2 screenPosition)
        {
            return hits.FindTouchedUnit(screenPosition, out var team, out var slot) && team == selectedTeam && slot == selectedSlot;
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
    }
}
