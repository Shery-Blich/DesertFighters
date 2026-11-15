using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>The trail each unit leaves during a clash lunge (UnitView.ClashTrail): start, stop and speed. A null view is ignored.</summary>
    public static class ClashTrailVFX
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
