using UnityEngine;
using UnityEngine.Rendering;

namespace DesertFighters.Presentation
{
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

        private Color baseColor = Color.white;
        private Color flashColor = Color.white;
        private Vector3 moveFrom;
        private Vector3 moveTo;
        private Vector3 clashWindup;
        private Vector3 clashContact;
        private float clashTilt;
        private Vector3 clashArc;
        private float clashWindupEnd;
        private float clashLungeEnd;
        private float clashImpactEnd;
        private AnimationTimer moveTimer;
        private AnimationTimer clashTimer;
        private AnimationTimer flashTimer;
        private AnimationTimer hitFlashTimer;
        private AnimationTimer pulseTimer;
        private AnimationTimer deathTimer;
        private Vector3 deathFrom;
        private Vector3 deathTo;
        private float deathArc;
        private float deathTurn;
        private float deathRestTilt;
        private bool deathFlip;
        private float previewAlpha = 1f;
        private float liftScale = 1f;
        private bool dead;
        private MaterialPropertyBlock flashBlock;
        private float appliedFlashAmount = -1f;
        private bool isLifted;
        private bool swayBaselinePending;
        private Vector3 swayLastPosition;
        private float swayAngle;
        private float swayVelocity;

        private Transform Unit => transform.parent;

        /// <summary>bodyColor is the colour of an untouched body: the team colour for the placeholder, white for a sprite.</summary>
        public void ResetAnimations(Color bodyColor)
        {
            baseColor = bodyColor;
            dead = false;
            moveTimer = default;
            clashTimer = default;
            flashTimer = default;
            hitFlashTimer = default;
            pulseTimer = default;
            deathTimer = default;
            previewAlpha = 1f;
            liftScale = 1f;
            isLifted = false;
            swayAngle = 0f;
            swayVelocity = 0f;
            sortingGroup.sortingOrder = 0;
            moveTo = Unit.position;
            moveFrom = moveTo;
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

        /// <summary>Drops any slide in progress.</summary>
        public void SetPosition(Vector3 position)
        {
            moveTimer = default;
            deathTimer = default;
            moveFrom = position;
            moveTo = position;
            Unit.position = position;
        }

        /// <summary>A unit still in its death flight is sent straight on to the new place.</summary>
        public void MoveTo(Vector3 position, float duration)
        {
            if (deathTimer.Active)
            {
                deathTo = position;
                return;
            }

            moveFrom = Unit.position;
            moveTo = position;
            moveTimer.Start(duration);
        }

        /// <summary>Winds up away from the contact point, lunges to it along a sideways arc, holds, and returns. arc is how far the lunge bows (its sign picks the side). The three ends are 0 to 1 shares of duration.</summary>
        public void PlayClash(Vector3 contactPoint, float windupDistance, float tilt, float arc, float windupEnd, float lungeEnd, float impactEnd, float duration)
        {
            clashContact = contactPoint - Unit.position;
            clashWindup = -clashContact.normalized * windupDistance;
            clashTilt = tilt;
            var lungeDirection = (clashContact - clashWindup).normalized;
            clashArc = new Vector3(-lungeDirection.y, lungeDirection.x, 0f) * arc;
            clashWindupEnd = windupEnd;
            clashLungeEnd = lungeEnd;
            clashImpactEnd = impactEnd;
            clashTimer.Start(duration);
        }

        public void PlayFlash(Color color, float duration)
        {
            flashColor = color;
            flashTimer.Start(duration);
        }

        /// <summary>Fills the whole sprite with the colour, then fades back. PlayFlash only tints it.</summary>
        public void PlayHitFlash(Color color, float duration)
        {
            flashBlock ??= new MaterialPropertyBlock();
            body.GetPropertyBlock(flashBlock);
            flashBlock.SetColor(FLASH_COLOR, color);
            body.SetPropertyBlock(flashBlock);
            hitFlashTimer.Start(duration);
        }

        public void PlayPulse(float duration)
        {
            pulseTimer.Start(duration);
        }

        /// <summary>Flies along an upward arc of the given height to restPosition, spinning fast and easing into restTilt (degrees), where it stays on its side. turns are extra full spins on the way; flip mirrors it on the way.</summary>
        public void PlayDeath(Vector3 restPosition, float arcHeight, int turns, float restTilt, bool flip, float duration)
        {
            dead = true;
            moveTimer = default;
            deathFrom = Unit.position;
            deathTo = restPosition;
            deathArc = arcHeight;
            deathRestTilt = restTilt;
            deathTurn = restTilt + 360f * turns * (restTilt < 0f ? -1f : 1f);
            deathFlip = flip;
            deathTimer.Start(duration);
        }

        public void Tick(float deltaTime)
        {
            var wasMoving = moveTimer.Active;

            moveTimer.Advance(deltaTime);
            clashTimer.Advance(deltaTime);
            flashTimer.Advance(deltaTime);
            hitFlashTimer.Advance(deltaTime);
            pulseTimer.Advance(deltaTime);
            deathTimer.Advance(deltaTime);

            ApplyMovement(wasMoving);
            ApplyDeathFlight();
            UpdateSway(deltaTime);
            Apply();
        }

        private void ApplyMovement(bool wasMoving)
        {
            if (wasMoving)
            {
                Unit.position = Vector3.Lerp(moveFrom, moveTo, Mathf.SmoothStep(0f, 1f, moveTimer.Progress));
            }
        }

        private void ApplyDeathFlight()
        {
            if (!deathTimer.Active)
            {
                return;
            }

            var progress = deathTimer.Progress;
            Unit.position = Vector3.Lerp(deathFrom, deathTo, Easing.OutCubic(progress)) + Vector3.up * (deathArc * 4f * progress * (1f - progress));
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
            CalculateClash(out var offset, out var tilt);
            tilt += CalculateDeathTilt();
            var sway = Quaternion.Euler(0f, 0f, swayAngle);
            var pivot = Vector3.up * swayPivotHeight;
            transform.localPosition = offset + pivot - sway * pivot;
            transform.localRotation = Quaternion.Euler(0f, 0f, tilt + swayAngle);
            var scale = Vector3.one * (CalculatePulseScale() * liftScale);
            scale.x *= CalculateDeathFlip();
            transform.localScale = scale;
            body.color = CalculateColor();
            ApplyHitFlash();
        }

        private void ApplyHitFlash()
        {
            var amount = hitFlashTimer.Active ? 1f - Easing.InCubic(hitFlashTimer.Progress) : 0f;

            if (Mathf.Approximately(amount, appliedFlashAmount))
            {
                return;
            }

            appliedFlashAmount = amount;
            flashBlock ??= new MaterialPropertyBlock();
            body.GetPropertyBlock(flashBlock);
            flashBlock.SetFloat(FLASH_AMOUNT, amount);
            body.SetPropertyBlock(flashBlock);
        }

        private void CalculateClash(out Vector3 offset, out float tilt)
        {
            offset = Vector3.zero;
            tilt = 0f;

            if (!clashTimer.Active)
            {
                return;
            }

            var progress = clashTimer.Progress;

            if (progress < clashWindupEnd)
            {
                var windup = Easing.OutCubic(progress / clashWindupEnd);
                offset = clashWindup * windup;
                tilt = clashTilt * windup;
            }
            else if (progress < clashLungeEnd)
            {
                var lunge = (progress - clashWindupEnd) / (clashLungeEnd - clashWindupEnd);
                var eased = Easing.InOutElastic(lunge);
                offset = Vector3.LerpUnclamped(clashWindup, clashContact, eased) + clashArc * Mathf.Sin(Mathf.PI * Mathf.Clamp01(eased));
                tilt = clashTilt * (1f - Easing.OutCubic(lunge));
            }
            else if (progress < clashImpactEnd)
            {
                offset = clashContact;
            }
            else
            {
                offset = clashContact * (1f - Easing.OutExpo((progress - clashImpactEnd) / (1f - clashImpactEnd)));
            }
        }

        private float CalculatePulseScale()
        {
            return pulseTimer.Active ? 1f + PULSE_SCALE * Mathf.Sin(Mathf.PI * pulseTimer.Progress) : 1f;
        }

        /// <summary>Fast at first, settling into the rest tilt.</summary>
        private float CalculateDeathTilt()
        {
            if (!dead)
            {
                return 0f;
            }

            return deathTimer.Active ? deathTurn * Easing.OutCubic(deathTimer.Progress) : deathRestTilt;
        }

        /// <summary>1, or a turn over to -1 during the flight when the death flips.</summary>
        private float CalculateDeathFlip()
        {
            if (!dead || !deathFlip)
            {
                return 1f;
            }

            return deathTimer.Active ? Mathf.Cos(Mathf.PI * Easing.OutCubic(deathTimer.Progress)) : -1f;
        }

        private Color CalculateColor()
        {
            var color = flashTimer.Active ? Color.Lerp(flashColor, baseColor, flashTimer.Progress) : baseColor;
            color.a = previewAlpha;
            return color;
        }
    }
}
