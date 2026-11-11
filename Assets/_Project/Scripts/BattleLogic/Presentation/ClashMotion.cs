using DG.Tweening;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>The lunge of a unit at a contact point: a wind-up away from it (tilting), a lunge along a sideways arc, then either a hold and a spring back, or a knockback and a return. It writes an offset and a tilt that UnitAnimation adds to the unit. Its tweens are on the board's clock and belong to the animation.</summary>
    public sealed class ClashMotion
    {
        private Tween tween;

        public Vector3 Offset { get; private set; }

        /// <summary>Degrees around z.</summary>
        public float Tilt { get; private set; }

        public void Reset()
        {
            tween = null;
            Offset = Vector3.zero;
            Tilt = 0f;
        }

        /// <summary>Lunges from unitPosition to the contact point, holds there and springs back. arc is how far the lunge bows (its sign picks the side). Times are in seconds.</summary>
        public void Play(object owner, Vector3 unitPosition, Vector3 contactPoint, float windupDistance, float tilt, float arc, float windupSeconds, float lungeSeconds, float holdSeconds, float returnSeconds, Ease lungeEase, Ease returnEase)
        {
            tween = StartLunge(unitPosition, contactPoint, windupDistance, tilt, arc, windupSeconds, lungeSeconds, lungeEase, out _)
                .AppendInterval(holdSeconds)
                .Append(DOTween.To(() => Offset, value => Offset = value, Vector3.zero, returnSeconds).SetEase(returnEase))
                .OnBoardClock(owner);
        }

        /// <summary>Like Play, but with no hold: the impact knocks the unit back knockbackDistance against the way it arrived (the end of its arc), rotating it back by knockbackTilt degrees (leaning away from the hit), then it returns upright to its slot.</summary>
        public void PlayKnockback(object owner, Vector3 unitPosition, Vector3 contactPoint, float windupDistance, float tilt, float arc, float windupSeconds, float lungeSeconds, Ease lungeEase, float knockbackDistance, float knockbackTilt, float knockbackSeconds, Ease knockbackEase, float returnSeconds)
        {
            var sequence = StartLunge(unitPosition, contactPoint, windupDistance, tilt, arc, windupSeconds, lungeSeconds, lungeEase, out var arrival);
            var knockedBack = (contactPoint - unitPosition) - arrival * knockbackDistance;

            tween = sequence
                .Append(DOTween.To(() => Offset, value => Offset = value, knockedBack, knockbackSeconds).SetEase(knockbackEase))
                .Join(DOTween.To(() => Tilt, value => Tilt = value, knockbackTilt, knockbackSeconds).SetEase(knockbackEase))
                .Append(DOTween.To(() => Offset, value => Offset = value, Vector3.zero, returnSeconds).SetEase(Ease.OutExpo))
                .Join(DOTween.To(() => Tilt, value => Tilt = value, 0f, returnSeconds).SetEase(Ease.OutExpo))
                .OnBoardClock(owner);
        }

        /// <summary>The wind-up and the lunge to the contact point; ends with the unit at contact. arrival is the direction it is moving as it gets there.</summary>
        private Sequence StartLunge(Vector3 unitPosition, Vector3 contactPoint, float windupDistance, float tilt, float arc, float windupSeconds, float lungeSeconds, Ease lungeEase, out Vector3 arrival)
        {
            var contact = contactPoint - unitPosition;
            var windup = -contact.normalized * windupDistance;
            var lungeDirection = (contact - windup).normalized;
            var bow = new Vector3(-lungeDirection.y, lungeDirection.x, 0f) * arc;

            // The path is lerp(windup, contact, t) + bow * sin(pi t); at t = 1 its slope is (contact - windup) - pi * bow.
            arrival = ((contact - windup) - Mathf.PI * bow).normalized;

            tween?.Kill();
            Offset = Vector3.zero;
            Tilt = 0f;
            return DOTween.Sequence()
                .Append(DOTween.To(() => Offset, value => Offset = value, windup, windupSeconds).SetEase(Ease.OutCubic))
                .Join(DOTween.To(() => Tilt, value => Tilt = value, tilt, windupSeconds).SetEase(Ease.OutCubic))
                .Append(DOVirtual.Float(0f, 1f, lungeSeconds, eased => Offset = Vector3.LerpUnclamped(windup, contact, eased) + bow * Mathf.Sin(Mathf.PI * Mathf.Clamp01(eased))).SetEase(lungeEase))
                .Join(DOTween.To(() => Tilt, value => Tilt = value, 0f, lungeSeconds).SetEase(Ease.OutCubic))
                .AppendCallback(() => Offset = contact);
        }
    }
}
