using UnityEngine;
using UnityEngine.Rendering;

namespace DesertFighters.Presentation
{
    public sealed class UnitAnimation : MonoBehaviour
    {
        private const float LUNGE_DISTANCE = 0.7f;
        private const float PULSE_SCALE = 0.25f;
        private const int LIFTED_SORTING_ORDER = 10;

        [Header("References")]
        [Tooltip("Sorting group on the unit root: raised while the unit is dragged.")]
        [SerializeField] private SortingGroup sortingGroup;
        [Tooltip("Body: its colour is written by code (team colour, flash, fade).")]
        [SerializeField] private SpriteRenderer body;

        private Color baseColor = Color.white;
        private Color flashColor = Color.white;
        private Vector3 moveFrom;
        private Vector3 moveTo;
        private Vector3 lungeDirection;
        private AnimationTimer moveTimer;
        private AnimationTimer lungeTimer;
        private AnimationTimer flashTimer;
        private AnimationTimer pulseTimer;
        private AnimationTimer deathTimer;
        private float previewAlpha = 1f;
        private float liftScale = 1f;
        private bool dead;

        private Transform Unit => transform.parent;

        public bool DeathFinished => dead && !deathTimer.Active;

        /// <summary>bodyColor is the colour of an untouched body: the team colour for the placeholder, white for a sprite.</summary>
        public void ResetAnimations(Color bodyColor)
        {
            baseColor = bodyColor;
            dead = false;
            moveTimer = default;
            lungeTimer = default;
            flashTimer = default;
            pulseTimer = default;
            deathTimer = default;
            previewAlpha = 1f;
            liftScale = 1f;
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

        /// <summary>Pass false to put it back.</summary>
        public void SetLifted(bool lifted, float scale)
        {
            liftScale = lifted ? scale : 1f;
            sortingGroup.sortingOrder = lifted ? LIFTED_SORTING_ORDER : 0;
            Apply();
        }

        /// <summary>Drops any slide in progress.</summary>
        public void SetPosition(Vector3 position)
        {
            moveTimer = default;
            moveFrom = position;
            moveTo = position;
            Unit.position = position;
        }

        public void MoveTo(Vector3 position, float duration)
        {
            moveFrom = Unit.position;
            moveTo = position;
            moveTimer.Start(duration);
        }

        public void PlayLunge(Vector3 towards, float duration)
        {
            lungeDirection = (towards - Unit.position).normalized;
            lungeTimer.Start(duration);
        }

        public void PlayFlash(Color color, float duration)
        {
            flashColor = color;
            flashTimer.Start(duration);
        }

        public void PlayPulse(float duration)
        {
            pulseTimer.Start(duration);
        }

        public void PlayDeath(float duration)
        {
            dead = true;
            deathTimer.Start(duration);
        }

        public void Tick(float deltaTime)
        {
            var wasMoving = moveTimer.Active;

            moveTimer.Advance(deltaTime);
            lungeTimer.Advance(deltaTime);
            flashTimer.Advance(deltaTime);
            pulseTimer.Advance(deltaTime);
            deathTimer.Advance(deltaTime);

            ApplyMovement(wasMoving);
            Apply();
        }

        private void ApplyMovement(bool wasMoving)
        {
            if (wasMoving)
            {
                Unit.position = Vector3.Lerp(moveFrom, moveTo, Mathf.SmoothStep(0f, 1f, moveTimer.Progress));
            }
        }

        private void Apply()
        {
            var offset = lungeTimer.Active ? lungeDirection * (Mathf.Sin(Mathf.PI * lungeTimer.Progress) * LUNGE_DISTANCE) : Vector3.zero;
            transform.localPosition = offset;
            transform.localScale = Vector3.one * (CalculatePulseScale() * CalculateDeathScale() * liftScale);
            body.color = CalculateColor();
        }

        private float CalculatePulseScale()
        {
            return pulseTimer.Active ? 1f + PULSE_SCALE * Mathf.Sin(Mathf.PI * pulseTimer.Progress) : 1f;
        }

        private float CalculateDeathScale()
        {
            if (!dead)
            {
                return 1f;
            }

            return deathTimer.Active ? 1f - deathTimer.Progress : 0f;
        }

        private Color CalculateColor()
        {
            var color = flashTimer.Active ? Color.Lerp(flashColor, baseColor, flashTimer.Progress) : baseColor;
            color.a = (dead ? (deathTimer.Active ? 1f - deathTimer.Progress : 0f) : 1f) * previewAlpha;
            return color;
        }
    }
}
