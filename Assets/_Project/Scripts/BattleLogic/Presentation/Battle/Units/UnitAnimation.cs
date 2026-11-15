using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;

namespace DesertFighters.Presentation
{
    /// <summary>Code animations on the Visual object. Each one writes a value that Apply combines every tick. The bigger ones are parts of their own: the clash lunge (UnitClashAnimation), the drag sway (UnitDragSwayAnimation, a spring that follows the pointer) and the select spring (UnitSelectedAnimation). Slides, flashes, the pulse and the death flight stay here. Its tweens target this component, so killing it drops them.</summary>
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
        [SerializeField] private UnitDragSwayAnimation sway = new UnitDragSwayAnimation();

        [Header("Select")]
        [SerializeField] private UnitSelectedAnimation selectSpring = new UnitSelectedAnimation();

        private readonly UnitClashAnimation clash = new UnitClashAnimation();
        private Color baseColor = Color.white;
        private Color tint = Color.white;
        private float hitFlashAmount;
        private float pulse;
        private float deathTilt;
        private float flipScale = 1f;
        private float previewAlpha = 1f;
        private float liftScale = 1f;
        private Tween moveTween;
        private Tween flashTween;
        private Tween hitFlashTween;
        private Tween pulseTween;
        private Tween deathTween;
        private MaterialPropertyBlock flashBlock;
        private float appliedFlashAmount = -1f;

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
            clash.Reset();
            sway.Reset();
            selectSpring.Reset();
            hitFlashAmount = 0f;
            pulse = 0f;
            deathTilt = 0f;
            flipScale = 1f;
            previewAlpha = 1f;
            liftScale = 1f;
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
            sway.SetLifted(lifted);
            liftScale = lifted ? scale : 1f;
            sortingGroup.sortingOrder = lifted ? LIFTED_SORTING_ORDER : 0;
            Apply();
        }

        /// <summary>Springs up to the selected scale with a wobble, or springs back down to 1.</summary>
        public void SetSelected(bool selected)
        {
            selectSpring.Play(selected, this);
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
            moveTween = Unit.DOMove(position, duration).SetEase(Ease.InOutSine).SetTarget(this);
        }

        /// <summary>Winds up away from the contact point (tilting), lunges to it along a sideways arc, holds there, and springs back. arc is how far the lunge bows (its sign picks the side). Times are in seconds. The eases default to the attack's: an elastic lunge and an expo return.</summary>
        public void PlayClash(Vector3 contactPoint, float windupDistance, float tilt, float arc, float windupSeconds, float lungeSeconds, float holdSeconds, float returnSeconds, Ease lungeEase = Ease.InOutElastic, Ease returnEase = Ease.OutExpo)
        {
            clash.Play(this, Unit.position, contactPoint, windupDistance, tilt, arc, windupSeconds, lungeSeconds, holdSeconds, returnSeconds, lungeEase, returnEase);
        }

        /// <summary>Like PlayClash, but with no hold at the contact point: the impact knocks the unit back knockbackDistance against the way it arrived, rotating it back by knockbackTilt degrees (same sign as tilt: leaning away from the hit), then it returns upright to its slot from there.</summary>
        public void PlayClashKnockback(Vector3 contactPoint, float windupDistance, float tilt, float arc, float windupSeconds, float lungeSeconds, Ease lungeEase, float knockbackDistance, float knockbackTilt, float knockbackSeconds, Ease knockbackEase, float returnSeconds)
        {
            clash.PlayKnockback(this, Unit.position, contactPoint, windupDistance, tilt, arc, windupSeconds, lungeSeconds, lungeEase, knockbackDistance, knockbackTilt, knockbackSeconds, knockbackEase, returnSeconds);
        }

        /// <summary>Tints the body with the colour and fades back. PlayHitFlash fills it instead.</summary>
        public void PlayFlash(Color color, float duration)
        {
            flashTween?.Kill();
            tint = color;
            flashTween = DOTween.To(() => tint, value => tint = value, baseColor, duration).SetTarget(this);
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
            hitFlashTween = DOTween.To(() => hitFlashAmount, value => hitFlashAmount = value, 0f, duration).SetEase(Ease.InCubic).SetTarget(this);
        }

        /// <summary>Swells and settles back.</summary>
        public void PlayPulse(float duration)
        {
            pulseTween?.Kill();
            pulse = 0f;
            pulseTween = DOTween.To(() => pulse, value => pulse = value, PULSE_SCALE, duration * 0.5f)
                .SetEase(Ease.OutSine)
                .SetLoops(2, LoopType.Yoyo)
                .SetTarget(this);
        }

        /// <summary>Jumps along an upward arc of the given height to restPosition, spinning fast and easing into restTilt (degrees), where it stays on its side. turns are extra full spins on the way; flip mirrors it on the way.</summary>
        public void PlayDeath(Vector3 restPosition, float arcHeight, int turns, float restTilt, bool flip, float duration)
        {
            var spin = restTilt + 360f * turns * (restTilt < 0f ? -1f : 1f);

            moveTween?.Kill();
            moveTween = Unit.DOJump(restPosition, arcHeight, 1, duration).SetEase(Ease.OutCubic).SetTarget(this);

            deathTween?.Kill();
            deathTilt = 0f;
            flipScale = 1f;
            deathTween = DOTween.Sequence()
                .Insert(0f, DOTween.To(() => deathTilt, value => deathTilt = value, spin, duration).SetEase(Ease.OutCubic))
                .Insert(0f, DOTween.To(() => flipScale, value => flipScale = value, flip ? -1f : 1f, duration).SetEase(Ease.OutCubic))
                .AppendCallback(() => deathTilt = restTilt)
                .SetTarget(this);
        }

        /// <summary>Called after the board advanced the tweens.</summary>
        public void Tick(float deltaTime)
        {
            sway.Tick(Unit.position, deltaTime);
            Apply();
        }

        private void Apply()
        {
            transform.localPosition = clash.Offset + sway.GetPivotShift();
            transform.localRotation = Quaternion.Euler(0f, 0f, clash.Tilt + deathTilt + sway.Angle + selectSpring.Tilt);
            var scale = Vector3.one * ((1f + pulse) * liftScale * selectSpring.Scale);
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
