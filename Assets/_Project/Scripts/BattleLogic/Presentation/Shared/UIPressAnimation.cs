using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DesertFighters.Presentation
{
    /// <summary>A UI press spring: on pointer down the object springs to Pressed Scale with a wobble, on pointer up it springs back. Runs on unscaled time, so it works during the hit-stop and while the battle is paused. It only animates; whatever the press does is up to the Button or the script beside it.</summary>
    public sealed class UIPressAnimation : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [Header("Spring")]
        [Tooltip("Scale while held. Below 1 pushes in (a button), above 1 lifts (a card).")]
        [SerializeField, Min(0.1f)] private float pressedScale = 0.9f;
        [Tooltip("How long each spring takes, in seconds.")]
        [SerializeField, Min(0.01f)] private float springSeconds = 0.4f;
        [Tooltip("Largest swing of the wobble, in degrees. 0 for no rotation.")]
        [SerializeField, Min(0f)] private float wobbleDegrees = 0f;
        [Tooltip("Full swings of the wobble before it settles.")]
        [SerializeField, Min(0f)] private float wobbleSwings = 2f;

        private Tween tween;
        private bool pressed;

        private void OnDestroy()
        {
            DOTween.Kill(this);
        }

        private void OnDisable()
        {
            tween?.Kill();
            tween = null;
            pressed = false;
            transform.localScale = Vector3.one;
            transform.localRotation = Quaternion.identity;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                Press();
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                Release();
            }
        }

        public void Press()
        {
            if (pressed)
            {
                return;
            }

            pressed = true;
            Spring(pressedScale, wobbleDegrees);
        }

        /// <summary>Springs back to rest. Nothing happens when it is not pressed.</summary>
        public void Release()
        {
            if (!pressed)
            {
                return;
            }

            pressed = false;
            Spring(1f, wobbleDegrees * 0.5f);
        }

        private void Spring(float scale, float wobble)
        {
            tween?.Kill();
            var startTilt = transform.localEulerAngles.z;
            startTilt = startTilt > 180f ? startTilt - 360f : startTilt;
            var swings = wobbleSwings;

            tween = DOTween.Sequence()
                .Insert(0f, transform.DOScale(scale, springSeconds).SetEase(Ease.OutElastic))
                .Insert(0f, DOVirtual.Float(0f, 1f, springSeconds, t =>
                {
                    var decay = (1f - t) * (1f - t);
                    transform.localRotation = Quaternion.Euler(0f, 0f, (startTilt + wobble * Mathf.Sin(t * swings * 2f * Mathf.PI)) * decay);
                }).SetEase(Ease.Linear))
                .SetTarget(this)
                .SetUpdate(true);
        }
    }
}
