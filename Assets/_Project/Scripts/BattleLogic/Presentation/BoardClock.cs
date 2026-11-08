using DG.Tweening;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>The battle's DOTween clock. Board tweens use manual update, and only BattleBoard advances them, once a frame: a paused battle freezes them, and the hit-stop (Time.timeScale 0) stops them too.</summary>
    internal static class BoardClock
    {
        /// <summary>Puts a tween on the board's clock and ties it to its owner, so DOTween.Kill(owner) drops it. Use it on top-level tweens only; tweens nested in a sequence follow the sequence.</summary>
        public static T OnBoardClock<T>(this T tween, object owner) where T : Tween
        {
            return tween.SetTarget(owner).SetUpdate(UpdateType.Manual, false);
        }

        public static void Advance(float deltaTime)
        {
            DOTween.ManualUpdate(deltaTime, Time.unscaledDeltaTime);
        }

        /// <summary>True while the tween still has time to run (a paused battle keeps it alive).</summary>
        public static bool IsRunning(Tween tween)
        {
            return tween != null && tween.IsActive() && !tween.IsComplete();
        }

        /// <summary>Calls action after seconds on the board's clock.</summary>
        public static Tween After(float seconds, TweenCallback action, object owner)
        {
            return DOVirtual.DelayedCall(seconds, action, false).OnBoardClock(owner);
        }
    }
}
