using DG.Tweening;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>The hit-stop of a killing blow: Time.timeScale 0 for a moment, which also holds every battle tween and delay. Timed by a DOTween delay on unscaled time, so it ends while the game is stopped; no Update loop.</summary>
    public sealed class FreezeFrameOnImpact
    {
        private Tween timer;
        private float timeScaleBefore = 1f;
        private bool frozen;

        /// <summary>Real seconds. A new freeze during one restarts the timer and keeps the original time scale.</summary>
        public void Start(float seconds)
        {
            if (seconds <= 0f)
            {
                return;
            }

            if (!frozen)
            {
                timeScaleBefore = Time.timeScale;
            }

            frozen = true;
            Time.timeScale = 0f;
            timer?.Kill();
            timer = DOVirtual.DelayedCall(seconds, () =>
            {
                timer = null;
                End();
            }, true);
        }

        /// <summary>Puts the time scale back. Safe to call when not frozen.</summary>
        public void End()
        {
            timer?.Kill();
            timer = null;

            if (!frozen)
            {
                return;
            }

            frozen = false;
            Time.timeScale = timeScaleBefore;
        }
    }
}
