using DG.Tweening;

namespace DesertFighters.Presentation
{
    /// <summary>The battle's tweens: DOTween's normal update (scaled time, so the hit-stop's Time.timeScale 0 freezes them), grouped under one id so pausing the battle pauses them all at once.</summary>
    internal static class BoardClock
    {
        private const string BOARD_TWEENS = "DesertFighters.Board";

        /// <summary>Puts a tween in the board's group and ties it to its owner, so DOTween.Kill(owner) drops it. Use it on top-level tweens only; tweens nested in a sequence follow the sequence.</summary>
        public static T OnBoardClock<T>(this T tween, object owner) where T : Tween
        {
            return tween.SetTarget(owner).SetId(BOARD_TWEENS);
        }

        /// <summary>Pauses or resumes every board tween. Tweens made while paused would run, so nothing should start one then.</summary>
        public static void SetPaused(bool paused)
        {
            if (paused)
            {
                DOTween.Pause(BOARD_TWEENS);
            }
            else
            {
                DOTween.Play(BOARD_TWEENS);
            }
        }

        /// <summary>True while the tween still has time to run (a paused battle keeps it alive).</summary>
        public static bool IsRunning(Tween tween)
        {
            return tween != null && tween.IsActive() && !tween.IsComplete();
        }

        /// <summary>Calls action after seconds on the board's clock.</summary>
        public static Tween After(float seconds, TweenCallback action, object owner)
        {
            return DOVirtual.DelayedCall(seconds, action).OnBoardClock(owner);
        }
    }
}
