using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>The trail each unit leaves during a clash lunge (UnitView.ClashTrail): start, stop, pause and speed. A null view is ignored.</summary>
    public static class ClashTrails
    {
        public static void SetEmitting(UnitView view, bool emitting)
        {
            if (view == null)
            {
                return;
            }

            if (emitting)
            {
                view.ClashTrail.Play(true);
            }
            else
            {
                view.ClashTrail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        /// <summary>afterImpact: resuming restarts emission, which a trail past the impact must not do.</summary>
        public static void SetPaused(UnitView view, bool paused, bool afterImpact)
        {
            if (view == null)
            {
                return;
            }

            var system = view.ClashTrail;

            if (paused && system.isPlaying)
            {
                system.Pause(false);
            }
            else if (!paused && system.isPaused)
            {
                system.Play(false);
            }

            if (!paused && afterImpact)
            {
                SetEmitting(view, false);
            }
        }

        /// <summary>The impact effects take their speed when they play; trails need it set.</summary>
        public static void SetSpeed(UnitView view, float speed)
        {
            if (view == null)
            {
                return;
            }

            var main = view.ClashTrail.main;
            main.simulationSpeed = speed;
        }
    }
}
