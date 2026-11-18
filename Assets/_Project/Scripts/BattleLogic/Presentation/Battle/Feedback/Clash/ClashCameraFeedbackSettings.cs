using System;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>How strongly the camera reacts to one clash. ClashFeedbackAnimation has one for killing blows and one for the rest.</summary>
    [Serializable]
    public sealed class ClashCameraFeedbackSettings
    {
        [field: Tooltip("Multiplies the camera size at the end of the wind-up. Above 1 is zoomed out.")]
        [field: SerializeField]
        public float ZoomOut { get; private set; } = 1.08f;

        [field: Tooltip("Multiplies the camera size at the end of the shake; the zoom in starts as the wind-up ends. Below 1 is zoomed in.")]
        [field: SerializeField]
        public float ZoomIn { get; private set; } = 0.94f;

        [field: Tooltip("Degrees around z.")]
        [field: SerializeField]
        public float ShakeDegrees { get; private set; } = 1.5f;

        [field: Tooltip("Full swings during the shake, so it keeps its shape at any speed.")]
        [field: SerializeField]
        public float ShakeCycles { get; private set; } = 3f;

        [field: Tooltip("Hit-stop at the impact, in real seconds. 0 for none.")]
        [field: SerializeField, Min(0f)]
        public float FreezeSeconds { get; private set; }

        [field: Tooltip("Extra wait after the clash before the next step, picked at random between x and y each time.")]
        [field: SerializeField]
        public Vector2 PauseAfterSeconds { get; private set; }

        public ClashCameraFeedbackSettings()
        {
        }

        public ClashCameraFeedbackSettings(float zoomOut, float zoomIn, float shakeDegrees, float freezeSeconds, Vector2 pauseAfterSeconds)
        {
            ZoomOut = zoomOut;
            ZoomIn = zoomIn;
            ShakeDegrees = shakeDegrees;
            FreezeSeconds = freezeSeconds;
            PauseAfterSeconds = pauseAfterSeconds;
        }
    }
}
