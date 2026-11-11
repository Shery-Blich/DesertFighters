using System;
using DG.Tweening;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>The select spring of a unit: up to the selected scale with a wobble, or back down to 1. Part of UnitAnimation; its tween is on the board's clock and belongs to the animation.</summary>
    [Serializable]
    public sealed class SelectSpring
    {
        [Tooltip("Scale a selected unit settles at.")]
        [SerializeField, Min(1f)] private float selectedScale = 1.15f;
        [Tooltip("How long the select and deselect springs take, in seconds.")]
        [SerializeField, Min(0.01f)] private float seconds = 0.5f;
        [Tooltip("Largest swing of the select wobble, in degrees.")]
        [SerializeField, Min(0f)] private float wobbleDegrees = 10f;
        [Tooltip("Full swings of the select wobble before it settles.")]
        [SerializeField, Min(0f)] private float wobbleSwings = 2f;

        private Tween tween;

        public float Scale { get; private set; } = 1f;

        /// <summary>Degrees around z.</summary>
        public float Tilt { get; private set; }

        public void Reset()
        {
            tween = null;
            Scale = 1f;
            Tilt = 0f;
        }

        public void Play(bool selected, object owner)
        {
            tween?.Kill();
            var wobble = selected ? wobbleDegrees : wobbleDegrees * 0.5f;
            var swings = wobbleSwings;
            var startTilt = Tilt;

            tween = DOTween.Sequence()
                .Insert(0f, DOTween.To(() => Scale, value => Scale = value, selected ? selectedScale : 1f, seconds).SetEase(selected ? Ease.OutElastic : Ease.OutBack))
                .Insert(0f, DOVirtual.Float(0f, 1f, seconds, t =>
                {
                    var decay = (1f - t) * (1f - t);
                    Tilt = startTilt * decay + wobble * Mathf.Sin(t * swings * 2f * Mathf.PI) * decay;
                }).SetEase(Ease.Linear))
                .OnBoardClock(owner);
        }
    }
}
