using System.Collections.Generic;
using DesertFighters.Simulation;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>Which setup unit is under the pointer: screen to board, nearest slot, and the touch area around each unit. Shared by the drags (LineupDragInput) and the selection (UnitSelectionInput).</summary>
    public sealed class PointerSlotFinder
    {
        private const float TOUCH_RADIUS_FRACTION = 0.5f;
        private const float SINGLE_UNIT_TOUCH_RADIUS = 1f;

        private readonly BattleBoard board;
        private readonly Camera worldCamera;

        public PointerSlotFinder(BattleBoard battleBoard, Camera camera)
        {
            board = battleBoard;
            worldCamera = camera;
        }

        /// <summary>The point on the board (z = 0) under a screen position.</summary>
        public Vector3 ToWorld(Vector2 screenPosition)
        {
            var point = worldCamera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, -worldCamera.transform.position.z));
            point.z = 0f;
            return point;
        }

        /// <summary>The left edge of the board camera's view, in world x: the sidebar's right edge while it is open.</summary>
        public float GetViewLeftEdge(float screenY)
        {
            return ToWorld(new Vector2(worldCamera.pixelRect.xMin, screenY)).x;
        }

        public IReadOnlyList<UnitView> GetSetupViews(TeamTypeEnum team)
        {
            return team == TeamTypeEnum.Player ? board.PlayerSetupViews : board.EnemySetupViews;
        }

        /// <summary>The team's setup unit under the world point, or -1.</summary>
        public int FindTouchedSlot(TeamTypeEnum team, Vector2 point)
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
        public bool FindTouchedUnit(Vector2 screenPosition, out TeamTypeEnum team, out int slot)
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

        /// <summary>The nearest of the team's first slotCount slots to the world point.</summary>
        public int NearestSlot(TeamTypeEnum team, Vector2 point, int slotCount)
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

        /// <summary>The player slot a drag targets: the nearest of the first slotCount, but it only switches from current once another slot is margin closer (world units), so it does not flicker between two. current is -1 when there is none yet.</summary>
        public int NextTarget(int current, Vector2 point, int slotCount, float margin)
        {
            var nearest = NearestSlot(TeamTypeEnum.Player, point, slotCount);

            if (current < 0 || current >= slotCount || nearest == current)
            {
                return nearest;
            }

            var currentDistance = Vector2.Distance(point, board.GetPlayerSlotPosition(current));
            var nearestDistance = Vector2.Distance(point, board.GetPlayerSlotPosition(nearest));

            return currentDistance - nearestDistance < margin ? current : nearest;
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
    }
}
