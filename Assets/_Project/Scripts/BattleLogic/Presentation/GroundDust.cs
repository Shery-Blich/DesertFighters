using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>The dust kicked up behind a lunging unit: a sprite sheet played once on a pooled sprite. The frames are drawn for a unit lunging right (the dust flies left); a unit lunging left gets them mirrored. It runs on the board's clock, so it pauses with the battle.</summary>
    [Serializable]
    public sealed class GroundDust
    {
        [field: Tooltip("The frames in order, drawn for a unit lunging right. Empty plays nothing.")]
        [field: SerializeField]
        public Sprite[] Frames { get; private set; }

        [field: Tooltip("Length of the whole sheet at x1 speed.")]
        [field: SerializeField, Min(0.01f)]
        public float Seconds { get; private set; } = 0.5f;

        [field: SerializeField, Min(0.01f)]
        public float Scale { get; private set; } = 0.5f;

        [field: Tooltip("From the unit's centre to the ground under its back foot, for a unit lunging right (x is mirrored when it lunges left). The sheet's bottom front corner sits there.")]
        [field: SerializeField]
        public Vector2 FootOffset { get; private set; } = new Vector2(-0.3f, -1f);

        [field: Tooltip("Draw order: below 0 is behind the units.")]
        [field: SerializeField]
        public int SortingOrder { get; private set; } = -1;

        [field: SerializeField, Min(1)]
        public int PoolSize { get; private set; } = 3;

        private readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>();
        private int next;

        public void CreatePool(Transform parent)
        {
            if (Frames == null || Frames.Length == 0 || renderers.Count > 0)
            {
                return;
            }

            for (var i = 0; i < PoolSize; i++)
            {
                var renderer = new GameObject("GroundDust").AddComponent<SpriteRenderer>();
                renderer.transform.SetParent(parent, false);
                renderer.transform.localScale = Vector3.one * Scale;
                renderer.sortingOrder = SortingOrder;
                renderer.gameObject.SetActive(false);
                renderers.Add(renderer);
            }
        }

        /// <summary>unitPosition is the unit's centre as it starts the lunge. secondsScale shortens it at higher speeds.</summary>
        public void Play(Vector3 unitPosition, bool lungingRight, float secondsScale, object owner)
        {
            if (renderers.Count == 0)
            {
                return;
            }

            var renderer = renderers[next];
            next = (next + 1) % renderers.Count;
            DOTween.Kill(renderer);

            // Pivots are centred: the corner is half a frame from the centre.
            var side = lungingRight ? 1f : -1f;
            var half = Frames[0].bounds.extents * Scale;
            var foot = unitPosition + new Vector3(FootOffset.x * side, FootOffset.y, 0f);
            renderer.transform.position = foot + new Vector3(-half.x * side, half.y, 0f);
            renderer.flipX = !lungingRight;
            renderer.sprite = Frames[0];
            renderer.gameObject.SetActive(true);

            var last = Frames.Length - 1;
            DOVirtual.Float(0f, Frames.Length, Seconds * secondsScale, value => renderer.sprite = Frames[Mathf.Min((int)value, last)])
                .SetEase(Ease.Linear)
                .OnComplete(() => renderer.gameObject.SetActive(false))
                .OnBoardClock(owner)
                .SetId(renderer);
        }

        public void Stop()
        {
            foreach (var renderer in renderers)
            {
                renderer.gameObject.SetActive(false);
            }
        }
    }
}
