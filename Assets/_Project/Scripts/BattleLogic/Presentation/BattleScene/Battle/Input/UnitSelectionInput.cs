using System.Collections.Generic;
using DesertFighters.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>Selecting a setup unit, player or enemy: a press and release on it without dragging springs it up and opens its ability window, showing the unit's own ability descriptions. A press anywhere else closes it. LineupDragInput turns it on and off with the setup. It listens to the project-wide input actions (InputSystem_Actions: UI/Click for the press and release, UI/Point for where), so it defines no input of its own and nothing runs between presses.</summary>
    public sealed class UnitSelectionInput : MonoBehaviour
    {
        private const string CLICK_ACTION = "UI/Click";
        private const string POINT_ACTION = "UI/Point";

        [Header("References")]
        [SerializeField] private BattleBoard board;
        [SerializeField] private Camera worldCamera;

        private readonly List<RaycastResult> raycastResults = new List<RaycastResult>();
        private PointerEventData raycastPointer;
        private PointerSlotFinder hits;
        private InputAction clickAction;
        private InputAction pointAction;
        private bool pointerDown;
        private UnitView selectedView;
        private TeamTypeEnum selectedTeam;
        private int selectedSlot = -1;
        private Vector2 pressPosition;
        private bool pressOverUi;
        private bool pressDragged;

        private void Awake()
        {
            hits = new PointerSlotFinder(board, worldCamera);
            clickAction = InputSystem.actions?.FindAction(CLICK_ACTION);
            pointAction = InputSystem.actions?.FindAction(POINT_ACTION);

            if (clickAction == null || pointAction == null)
            {
                Debug.LogError($"UnitSelectionInput: the project-wide input actions need {CLICK_ACTION} and {POINT_ACTION}.", this);
            }
        }

        private void OnEnable()
        {
            if (clickAction == null)
            {
                return;
            }

            pointerDown = false;
            clickAction.performed += OnClick;
            clickAction.Enable();
            pointAction.Enable();
        }

        /// <summary>Only unsubscribes: the shared actions stay enabled for everyone else.</summary>
        private void OnDisable()
        {
            if (clickAction != null)
            {
                clickAction.performed -= OnClick;
            }

            Deselect();
        }

        /// <summary>UI/Click passes every change through: down is a press, up is a release.</summary>
        private void OnClick(InputAction.CallbackContext context)
        {
            var down = context.ReadValueAsButton();

            if (down && !pointerDown)
            {
                pointerDown = true;
                OnPressed();
            }
            else if (!down && pointerDown)
            {
                pointerDown = false;
                OnReleased();
            }
        }

        /// <summary>A press anywhere but on the selected unit closes it. Presses on the UI never select.</summary>
        private void OnPressed()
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
        private void OnReleased()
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

        /// <summary>Where the pointer is, in screen pixels.</summary>
        private Vector2 GetPointerPosition()
        {
            return pointAction.ReadValue<Vector2>();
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
