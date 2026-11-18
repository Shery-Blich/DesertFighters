using System;
using DG.Tweening;
using DesertFighters.Simulation;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DesertFighters.Presentation
{
    /// <summary>A unit whose ability reaches other units lunges at each in turn; each one's hit shows as its lunge lands. Part of BattleFeedbackController. Its random choices are looks only.</summary>
    [Serializable]
    public sealed class AbilityLungeFeedbackAnimation
    {
        [Tooltip("Seconds at x1 speed.")]
        [SerializeField, Min(0.01f)] private float windupSeconds = 0.12f;
        [Tooltip("Seconds at x1 speed.")]
        [SerializeField, Min(0.01f)] private float lungeSeconds = 0.1f;
        [Tooltip("Held at the target while the hit shows, in seconds at x1 speed.")]
        [SerializeField, Min(0f)] private float holdSeconds = 0.05f;
        [Tooltip("Seconds at x1 speed.")]
        [SerializeField, Min(0.01f)] private float returnSeconds = 0.15f;
        [SerializeField] private float windupDistance = 0.5f;
        [Tooltip("Degrees. Player units tilt to +z, enemies to -z.")]
        [SerializeField] private float windupTilt = 8f;
        [Tooltip("How far from the target's centre the lunge stops.")]
        [SerializeField, Min(0f)] private float standOff = 1.2f;
        [Tooltip("How far the lunge bows sideways, picked at random between x and y, to either side.")]
        [SerializeField] private Vector2 arcHeight = new Vector2(0.2f, 0.6f);
        [Tooltip("Ease of a lunge that gives hp or atk to an ally, on the way to it.")]
        [SerializeField] private Ease buffLungeEase = Ease.OutExpo;
        [Tooltip("Ease of a lunge that gives hp or atk to an ally, on the way back.")]
        [SerializeField] private Ease buffReturnEase = Ease.OutBack;

        /// <summary>The source's lunge number order (0 first) at the target, starting after delay (seconds already scaled): lunges play one after another, and hit runs as this one lands, with the hit effects of changed. A lunge that only gives hp or atk is a buff and eases differently. Returns when the source is back, in seconds from now.</summary>
        public float Play(BattleFeedbackController owner, UnitView source, TeamTypeEnum sourceTeam, UnitView target, int order, StatChangedCommand changed, float delay, float speedScale, Action hit)
        {
            var windup = windupSeconds * speedScale;
            var lunge = lungeSeconds * speedScale;
            var hold = holdSeconds * speedScale;
            var back = returnSeconds * speedScale;
            var start = delay + order * (windup + lunge + hold + back);
            var buff = changed.HpAmount >= 0 && changed.AtkAmount >= 0;

            DOVirtual.DelayedCall(start, () => StartLunge(owner, source, sourceTeam, target, windup, lunge, hold, back, buff, speedScale), false).SetTarget(owner);
            DOVirtual.DelayedCall(start + windup + lunge, () =>
            {
                owner.PlayHitEffects(target, changed, speedScale);
                hit();
            }, false).SetTarget(owner);

            return start + windup + lunge + hold + back;
        }

        /// <summary>Aims from where both units are when this lunge starts. A buff eases to the ally and bounces back; the dust kicks up as the lunge leaves.</summary>
        private void StartLunge(BattleFeedbackController owner, UnitView source, TeamTypeEnum sourceTeam, UnitView target, float windup, float lunge, float hold, float back, bool buff, float speedScale)
        {
            var from = source.transform.position;
            var to = target.transform.position;
            var toTarget = to - from;
            var contact = toTarget.magnitude > standOff ? to - toTarget.normalized * standOff : from;
            var tilt = sourceTeam == TeamTypeEnum.Player ? windupTilt : -windupTilt;
            var arc = Random.Range(arcHeight.x, arcHeight.y) * (Random.value < 0.5f ? -1f : 1f);

            if (buff)
            {
                source.Animation.PlayClash(contact, windupDistance, tilt, arc, windup, lunge, hold, back, buffLungeEase, buffReturnEase);
            }
            else
            {
                source.Animation.PlayClash(contact, windupDistance, tilt, arc, windup, lunge, hold, back);
            }

            DOVirtual.DelayedCall(windup, () => owner.KickDust(source, toTarget.x >= 0f, speedScale), false).SetTarget(owner);
        }
    }
}
