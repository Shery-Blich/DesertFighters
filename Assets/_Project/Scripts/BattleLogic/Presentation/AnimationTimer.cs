using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>A countdown the owner advances manually, so pausing the game freezes it.</summary>
    internal struct AnimationTimer
    {
        public float Elapsed;
        public float Duration;
        public bool Active;

        public float Progress => Duration <= 0f ? 1f : Mathf.Clamp01(Elapsed / Duration);

        public void Start(float duration)
        {
            Elapsed = 0f;
            Duration = duration;
            Active = true;
        }

        public void Advance(float deltaTime)
        {
            if (!Active)
            {
                return;
            }

            Elapsed += deltaTime;

            if (Elapsed >= Duration)
            {
                Active = false;
            }
        }
    }
}
