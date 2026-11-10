using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;

namespace DesertFighters.Presentation
{
    /// <summary>Code animations on the Visual object. Each one is a DOTween on the board's clock (see BoardClock) that writes a value here; Apply combines them every tick. Only the drag sway is not a tween: it is a spring that follows the pointer.</summary>
    public sealed class UnitAnimation : MonoBehaviour
    {
        private const float PULSE_SCALE = 0.25f;
        private const int LIFTED_SORTING_ORDER = 10;

        private static readonly int FLASH_COLOR = Shader.PropertyToID("_FlashColor");
        private static readonly int FLASH_AMOUNT = Shader.PropertyToID("_FlashAmount");

        [Header("References")]
        [Tooltip("Sorting group on the unit root: raised while the unit is dragged.")]
        [SerializeField] private SortingGroup sortingGroup;
        [Tooltip("Body: its colour is written by code (team colour, flash, fade).")]
        [SerializeField] private SpriteRenderer body;

        [Header("Drag sway")]
        [Tooltip("Height of the point the dragged unit hangs from, above the unit's centre, in world units.")]
        [SerializeField] private float swayPivotHeight = 1.5f;
        [Tooltip("Degrees of lean per world unit per second of sideways drag speed, at slow speeds; faster drags ease toward the limit.")]
        [SerializeField] private float swayDegreesPerSpeed = 4f;
        [SerializeField, Min(0f)] private float swayMaxDegrees = 25f;
        [Tooltip("How hard the lean pulls toward its target. Higher is snappier.")]
        [SerializeField, Min(0f)] private float swayStiffness = 120f;
        [Tooltip("How fast the swinging dies down. Lower wobbles longer.")]
        [SerializeField, Min(0f)] private float swayDamping = 9f;

        [Header("Select")]
        [Tooltip("Scale a selected unit settles at.")]
        [SerializeField, Min(1f)] private float selectedScale = 1.15f;
        [Tooltip("How long the select and deselect springs take, in seconds.")]
        [SerializeField, Min(0.01f)] private float selectSeconds = 0.5f;
        [Tooltip("Largest swing of the select wobble, in degrees.")]
        [SerializeField, Min(0f)] private float selectWobbleDegrees = 10f;
        [Tooltip("Full swings of the select wobble before it settles.")]
        [SerializeField, Min(0f)] private float selectWobbleSwings = 2f;

        private Color baseColor = Color.white;
        private Color tint = Color.white;
        private Vector3 clashOffset;
        private float clashTilt;
        private float hitFlashAmount;
        private float pulse;
        private float deathTilt;
        private float flipScale = 1f;
        private float previewAlpha = 1f;
        private float liftScale = 1f;
        private float selectScale = 1f;
        private float selectTilt;
        private Tween moveTween;
        private Tween selectTween;
        private Tween clashTween;
        private Tween flashTween;
        private Tween hitFlashTween;
        private Tween pulseTween;
        private Tween deathTween;
        private MaterialPropertyBlock flashBlock;
        private float appliedFlashAmount = -1f;
        private bool isLifted;
        private bool swayBaselinePending;
        private Vector3 swayLastPosition;
        private float swayAngle;
        private float swayVelocity;

        private Transform Unit => transform.parent;

        private void OnDestroy()
        {
            DOTween.Kill(this);
        }

        /// <summary>bodyColor is the colour of an untouched body: the team colour for the placeholder, white for a sprite.</summary>
        public void ResetAnimations(Color bodyColor)
        {
            DOTween.Kill(this);
            baseColor = bodyColor;
            tint = bodyColor;
            clashOffset = Vector3.zero;
            clashTilt = 0f;
            hitFlashAmount = 0f;
            pulse = 0f;
            deathTilt = 0f;
            flipScale = 1f;
            previewAlpha = 1f;
            liftScale = 1f;
            selectScale = 1f;
            selectTilt = 0f;
            isLifted = false;
            swayAngle = 0f;
            swayVelocity = 0f;
            sortingGroup.sortingOrder = 0;
            Apply();
        }

        /// <summary>Pass 1 for a normal unit.</summary>
        public void SetPreview(float alpha)
        {
            previewAlpha = alpha;
            Apply();
        }

        /// <summary>Pass false to put it back. A lifted unit sways with its sideways movement, as if held from its top; when put back it swings to rest.</summary>
        public void SetLifted(bool lifted, float scale)
        {
            isLifted = lifted;
            swayBaselinePending = lifted;
            liftScale = lifted ? scale : 1f;
            sortingGroup.sortingOrder = lifted ? LIFTED_SORTING_ORDER : 0;
            Apply();
        }

        /// <summary>Springs up to the selected scale with a wobble, or springs back down to 1.</summary>
        public void SetSelected(bool selected)
        {
            selectTween?.Kill();
            var wobble = selected ? selectWobbleDegrees : selectWobbleDegrees * 0.5f;
            var swings = selectWobbleSwings;
            var startTilt = selectTilt;

            selectTween = DOTween.Sequence()
                .Insert(0f, DOTween.To(() => selectScale, value => selectScale = value, selected ? selectedScale : 1f, selectSeconds).SetEase(selected ? Ease.OutElastic : Ease.OutBack))
                .Insert(0f, DOVirtual.Float(0f, 1f, selectSeconds, t =>
                {
                    var decay = (1f - t) * (1f - t);
                    selectTilt = startTilt * decay + wobble * Mathf.Sin(t * swings * 2f * Mathf.PI) * decay;
                }).SetEase(Ease.Linear))
                .OnBoardClock(this);
        }

        /// <summary>Drops any slide or death flight in progress.</summary>
        public void SetPosition(Vector3 position)
        {
            moveTween?.Kill();
            Unit.position = position;
        }

        /// <summary>Slides there. A unit still in its death flight is sent on to the new place from where it is.</summary>
        public void MoveTo(Vector3 position, float duration)
        {
            moveTween?.Kill();
            moveTween = Unit.DOMove(position, duration).SetEase(Ease.InOutSine).OnBoardClock(this);
        }

        /// <summary>Winds up away from the contact point (tilting), lunges to it along a sideways arc, holds there, and springs back. arc is how far the lunge bows (its sign picks the side). Times are in seconds. The eases default to the attack's: an elastic lunge and an expo return.</summary>
        public void PlayClash(Vector3 contactPoint, float windupDistance, float tilt, float arc, float windupSeconds, float lungeSeconds, float holdSeconds, float returnSeconds, Ease lungeEase = Ease.InOutElastic, Ease returnEase = Ease.OutExpo)
        {
            clashTween = StartLunge(contactPoint, windupDistance, tilt, arc, windupSeconds, lungeSeconds, lungeEase, out _)
                .AppendInterval(holdSeconds)
                .Append(DOTween.To(() => clashOffset, value => clashOffset = value, Vector3.zero, returnSeconds).SetEase(returnEase))
                .OnBoardClock(this);
        }

        /// <summary>Like PlayClash, but with no hold at the contact point: the impact knocks the unit back knockbackDistance against the way it arrived (the end of its arc), rotating it back by knockbackTilt degrees (same sign as tilt: leaning away from the hit), then it returns upright to its slot from there.</summary>
        public void PlayClashKnockback(Vector3 contactPoint, float windupDistance, float tilt, float arc, float windupSeconds, float lungeSeconds, Ease lungeEase, float knockbackDistance, float knockbackTilt, float knockbackSeconds, Ease knockbackEase, float returnSeconds)
        {
            var sequence = StartLunge(contactPoint, windupDistance, tilt, arc, windupSeconds, lungeSeconds, lungeEase, out var arrival);
            var contact = contactPoint - Unit.position;
            var knockedBack = contact - arrival * knockbackDistance;

            clashTween = sequence
                .Append(DOTween.To(() => clashOffset, value => clashOffset = value, knockedBack, knockbackSeconds).SetEase(knockbackEase))
                .Join(DOTween.To(() => clashTilt, value => clashTilt = value, knockbackTilt, knockbackSeconds).SetEase(knockbackEase))
                .Append(DOTween.To(() => clashOffset, value => clashOffset = value, Vector3.zero, returnSeconds).SetEase(Ease.OutExpo))
                .Join(DOTween.To(() => clashTilt, value => clashTilt = value, 0f, returnSeconds).SetEase(Ease.OutExpo))
                .OnBoardClock(this);
        }

        /// <summary>The wind-up and the lunge to the contact point; ends with the unit at contact. arrival is the direction it is moving as it gets there.</summary>
        private Sequence StartLunge(Vector3 contactPoint, float windupDistance, float tilt, float arc, float windupSeconds, float lungeSeconds, Ease lungeEase, out Vector3 arrival)
        {
            var contact = contactPoint - Unit.position;
            var windup = -contact.normalized * windupDistance;
            var lungeDirection = (contact - windup).normalized;
            var bow = new Vector3(-lungeDirection.y, lungeDirection.x, 0f) * arc;

            // The path is lerp(windup, contact, t) + bow * sin(pi t); at t = 1 its slope is (contact - windup) - pi * bow.
            arrival = ((contact - windup) - Mathf.PI * bow).normalized;

            clashTween?.Kill();
            clashOffset = Vector3.zero;
            clashTilt = 0f;
            return DOTween.Sequence()
                .Append(DOTween.To(() => clashOffset, value => clashOffset = value, windup, windupSeconds).SetEase(Ease.OutCubic))
                .Join(DOTween.To(() => clashTilt, value => clashTilt = value, tilt, windupSeconds).SetEase(Ease.OutCubic))
                .Append(DOVirtual.Float(0f, 1f, lungeSeconds, eased => clashOffset = Vector3.LerpUnclamped(windup, contact, eased) + bow * Mathf.Sin(Mathf.PI * Mathf.Clamp01(eased))).SetEase(lungeEase))
                .Join(DOTween.To(() => clashTilt, value => clashTilt = value, 0f, lungeSeconds).SetEase(Ease.OutCubic))
                .AppendCallback(() => clashOffset = contact);
        }

        /// <summary>Tints the body with the colour and fades back. PlayHitFlash fills it instead.</summary>
        public void PlayFlash(Color color, float duration)
        {
            flashTween?.Kill();
            tint = color;
            flashTween = DOTween.To(() => tint, value => tint = value, baseColor, duration).OnBoardClock(this);
        }

        /// <summary>Fills the whole sprite with the colour, then fades back. PlayFlash only tints it.</summary>
        public void PlayHitFlash(Color color, float duration)
        {
            flashBlock ??= new MaterialPropertyBlock();
            body.GetPropertyBlock(flashBlock);
            flashBlock.SetColor(FLASH_COLOR, color);
            body.SetPropertyBlock(flashBlock);

            hitFlashTween?.Kill();
            hitFlashAmount = 1f;
            hitFlashTween = DOTween.To(() => hitFlashAmount, value => hitFlashAmount = value, 0f, duration).SetEase(Ease.InCubic).OnBoardClock(this);
        }

        /// <summary>Swells and settles back.</summary>
        public void PlayPulse(float duration)
        {
            pulseTween?.Kill();
            pulse = 0f;
            pulseTween = DOTween.To(() => pulse, value => pulse = value, PULSE_SCALE, duration * 0.5f)
                .SetEase(Ease.OutSine)
                .SetLoops(2, LoopType.Yoyo)
                .OnBoardClock(this);
        }

        /// <summary>Jumps along an upward arc of the given height to restPosition, spinning fast and easing into restTilt (degrees), where it stays on its side. turns are extra full spins on the way; flip mirrors it on the way.</summary>
        public void PlayDeath(Vector3 restPosition, float arcHeight, int turns, float restTilt, bool flip, float duration)
        {
            var spin = restTilt + 360f * turns * (restTilt < 0f ? -1f : 1f);

            moveTween?.Kill();
            moveTween = Unit.DOJump(restPosition, arcHeight, 1, duration).SetEase(Ease.OutCubic).OnBoardClock(this);

            deathTween?.Kill();
            deathTilt = 0f;
            flipScale = 1f;
            deathTween = DOTween.Sequence()
                .Insert(0f, DOTween.To(() => deathTilt, value => deathTilt = value, spin, duration).SetEase(Ease.OutCubic))
                .Insert(0f, DOTween.To(() => flipScale, value => flipScale = value, flip ? -1f : 1f, duration).SetEase(Ease.OutCubic))
                .AppendCallback(() => deathTilt = restTilt)
                .OnBoardClock(this);
        }

        /// <summary>Called after the board advanced the tweens.</summary>
        public void Tick(float deltaTime)
        {
            UpdateSway(deltaTime);
            Apply();
        }

        /// <summary>A damped spring toward a lean set by the sideways speed: moving right, the bottom trails left.</summary>
        private void UpdateSway(float deltaTime)
        {
            var position = Unit.position;

            // The first drag frame jumps from the slot to the pointer; that jump is not a swing.
            if (swayBaselinePending || deltaTime <= 0f)
            {
                swayBaselinePending = false;
                swayLastPosition = position;
                return;
            }

            var speed = (position.x - swayLastPosition.x) / deltaTime;
            swayLastPosition = position;

            if (!isLifted && swayAngle == 0f && swayVelocity == 0f)
            {
                return;
            }

            // Eases into the limit instead of pinning at it on fast drags.
            var target = isLifted && swayMaxDegrees > 0f ? swayMaxDegrees * (float)System.Math.Tanh(-speed * swayDegreesPerSpeed / swayMaxDegrees) : 0f;
            swayVelocity += ((target - swayAngle) * swayStiffness - swayVelocity * swayDamping) * deltaTime;
            swayAngle = Mathf.Clamp(swayAngle + swayVelocity * deltaTime, -swayMaxDegrees, swayMaxDegrees);

            if (!isLifted && Mathf.Abs(swayAngle) < 0.05f && Mathf.Abs(swayVelocity) < 0.5f)
            {
                swayAngle = 0f;
                swayVelocity = 0f;
            }
        }

        private void Apply()
        {
            var sway = Quaternion.Euler(0f, 0f, swayAngle);
            var pivot = Vector3.up * swayPivotHeight;
            transform.localPosition = clashOffset + pivot - sway * pivot;
            transform.localRotation = Quaternion.Euler(0f, 0f, clashTilt + deathTilt + swayAngle + selectTilt);
            var scale = Vector3.one * ((1f + pulse) * liftScale * selectScale);
            scale.x *= flipScale;
            transform.localScale = scale;

            var color = tint;
            color.a = previewAlpha;
            body.color = color;
            ApplyHitFlash();
        }

        private void ApplyHitFlash()
        {
            if (Mathf.Approximately(hitFlashAmount, appliedFlashAmount))
            {
                return;
            }

            appliedFlashAmount = hitFlashAmount;
            flashBlock ??= new MaterialPropertyBlock();
            body.GetPropertyBlock(flashBlock);
            flashBlock.SetFloat(FLASH_AMOUNT, hitFlashAmount);
            body.SetPropertyBlock(flashBlock);
        }
    }
}
