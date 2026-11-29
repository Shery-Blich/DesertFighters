using System;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>The drag sway of a lifted unit: a damped spring toward a lean set by its sideways speed, as if held from a point above it. Moving right, the bottom trails left. Put down, it swings to rest. Part of UnitAnimation.</summary>
    [Serializable]
    public sealed class UnitDragSwayAnimation
    {
        [Tooltip("Height of the point the dragged unit hangs from, above the unit's centre, in world units.")]
        [SerializeField] private float pivotHeight = 1.5f;
        [Tooltip("Degrees of lean per world unit per second of sideways drag speed, at slow speeds; faster drags ease toward the limit.")]
        [SerializeField] private float degreesPerSpeed = 4f;
        [SerializeField, Min(0f)] private float maxDegrees = 25f;
        [Tooltip("How hard the lean pulls toward its target. Higher is snappier.")]
        [SerializeField, Min(0f)] private float stiffness = 120f;
        [Tooltip("How fast the swinging dies down. Lower wobbles longer.")]
        [SerializeField, Min(0f)] private float damping = 9f;

        private bool lifted;
        private bool baselinePending;
        private Vector3 lastPosition;
        private float velocity;

        /// <summary>The lean, in degrees around z.</summary>
        public float Angle { get; private set; }

        public void Reset()
        {
            lifted = false;
            Angle = 0f;
            velocity = 0f;
        }

        public void SetLifted(bool value)
        {
            lifted = value;
            baselinePending = value;
        }

        /// <summary>The offset that makes the lean turn around the pivot above the unit, not its centre.</summary>
        public Vector3 GetPivotShift()
        {
            var pivot = Vector3.up * pivotHeight;
            return pivot - Quaternion.Euler(0f, 0f, Angle) * pivot;
        }

        /// <summary>position is the unit's, this tick.</summary>
        public void Tick(Vector3 position, float deltaTime)
        {
            // The first drag frame jumps from the slot to the pointer; that jump is not a swing.
            if (baselinePending || deltaTime <= 0f)
            {
                baselinePending = false;
                lastPosition = position;
                return;
            }

            var speed = (position.x - lastPosition.x) / deltaTime;
            lastPosition = position;

            if (!lifted && Angle == 0f && velocity == 0f)
            {
                return;
            }

            // Eases into the limit instead of pinning at it on fast drags.
            var target = lifted && maxDegrees > 0f ? maxDegrees * (float)Math.Tanh(-speed * degreesPerSpeed / maxDegrees) : 0f;
            velocity += ((target - Angle) * stiffness - velocity * damping) * deltaTime;
            Angle = Mathf.Clamp(Angle + velocity * deltaTime, -maxDegrees, maxDegrees);

            if (!lifted && Mathf.Abs(Angle) < 0.05f && Mathf.Abs(velocity) < 0.5f)
            {
                Angle = 0f;
                velocity = 0f;
            }
        }
    }
}
