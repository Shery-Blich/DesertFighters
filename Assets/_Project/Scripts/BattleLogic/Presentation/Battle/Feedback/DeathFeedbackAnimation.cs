using System;
using DesertFighters.Simulation;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DesertFighters.Presentation
{
    /// <summary>A unit's death: it tumbles up and over to its place at the back of its team and stays there on its side. Part of BattleFeedbackController. Its random choices are looks only.</summary>
    [Serializable]
    public sealed class DeathFeedbackAnimation
    {
        [Tooltip("The flight from the slot to its place at the back, in seconds at x1 speed. The next step waits for it.")]
        [SerializeField, Min(0.01f)] private float seconds = 0.45f;
        [Tooltip("How high the flight arcs, picked at random between x and y.")]
        [SerializeField] private Vector2 arcHeight = new Vector2(1.5f, 3f);
        [Tooltip("Extra full spins on the way, picked at random between x and y.")]
        [SerializeField] private Vector2Int turns = new Vector2Int(1, 2);
        [Tooltip("Degrees it rests at, on its side. Player units use it as is; enemies are mirrored.")]
        [SerializeField] private float restTilt = -90f;
        [Tooltip("Mirror the unit during the flight, so it lands flipped.")]
        [SerializeField] private bool flip = true;
        [Tooltip("Added to the slot position where it lies, so a unit on its side sits on the ground.")]
        [SerializeField] private Vector3 restOffset = new Vector3(0f, 0.4f, 0f);

        /// <summary>speedScale is the share of the x1 time that plays. Returns the flight's length in seconds.</summary>
        public float Play(UnitView view, TeamTypeEnum team, Vector3 slotPosition, float speedScale)
        {
            var flight = seconds * speedScale;
            var tilt = team == TeamTypeEnum.Player ? restTilt : -restTilt;
            var spins = Random.Range(turns.x, turns.y + 1);
            view.HideLabels();
            view.Animation.PlayDeath(slotPosition + restOffset, Random.Range(arcHeight.x, arcHeight.y), spins, tilt, flip, flight);
            return flight;
        }

        /// <summary>Where a fallen unit lies at a slot.</summary>
        public Vector3 GetDeadPosition(Vector3 slotPosition)
        {
            return slotPosition + restOffset;
        }
    }
}
