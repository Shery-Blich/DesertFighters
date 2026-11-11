using System.Collections.Generic;
using DesertFighters.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>Selecting a setup unit, player or enemy: a press and release on it without dragging springs it up and opens its ability window, showing the unit's own ability descriptions. A press anywhere else closes it. LineupArranger turns it on and off with the setup.</summary>
    public sealed class UnitSelection : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private BattleBoard board;
        [SerializeField] private Camera worldCamera;

        private readonly List<RaycastResult> raycastResults = new List<RaycastResult>();
        private PointerEventData raycastPointer;
        private SlotHits hits;
        private UnitView selectedView;
        private TeamTypeEnum selectedTeam;
        private int selectedSlot = -1;
        private Vector2 pressPosition;
        private bool pressOverUi;
        private bool pressDragged;

        private void Awake()
        {
            hits = new SlotHits(board, worldCamera);
        }

        private void OnDisable()
        {
            Deselect();
        }

        /// <summary>A press anywhere but on the selected unit closes it; a press and release on a unit without dragging selects it (or closes it when it is the selected one). Presses on the UI never select.</summary>
        private void Update()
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

                if (selectedView != null && (pressOverUi || !IsSelected(position)))
                {
                    Deselect();
                }
            }

            if (!pointer.press.wasReleasedThisFrame || pressDragged || pressOverUi)
            {
                return;
            }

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
            board.HideSlotAbilities(selectedTeam, selectedSlot);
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
            var descriptions = selectedView.AbilityDescriptions;

            if (descriptions != null && descriptions.Count > 0)
            {
                board.ShowSlotAbilities(team, slot, string.Join("\n", descriptions));
            }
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
