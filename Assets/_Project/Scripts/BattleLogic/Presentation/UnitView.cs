using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace DesertFighters.Presentation
{
    /// <summary>Visual of one unit. Shows what commands say; owns no game state. Animations advance only through Tick so pausing freezes them. Instances are pooled, so Initialize resets everything.</summary>
    public sealed class UnitView : MonoBehaviour
    {
        private const float LUNGE_DISTANCE = 0.7f;
        private const float PULSE_SCALE = 0.25f;
        private const int LIFTED_SORTING_ORDER = 10;

        [Header("References")]
        [SerializeField] private Transform visual;
        [SerializeField] private SortingGroup sortingGroup;
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private TMP_Text hpLabel;
        [SerializeField] private TMP_Text atkLabel;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private PopupLabel[] popups;

        private Color baseColor = Color.white;
        private Color flashColor = Color.white;
        private Vector3 moveFrom;
        private Vector3 moveTo;
        private Vector3 lungeDirection;
        private AnimationTimer moveTimer;
        private AnimationTimer lungeTimer;
        private AnimationTimer flashTimer;
        private AnimationTimer pulseTimer;
        private AnimationTimer spawnTimer;
        private AnimationTimer deathTimer;
        private float previewAlpha = 1f;
        private float liftScale = 1f;
        private int nextPopup;
        private bool dead;

        public int UnitId { get; private set; }

        public string DisplayName => nameLabel.text;

        public int Hp { get; private set; }

        public int Atk { get; private set; }

        /// <summary>True once the death animation has played and no popup is still showing, so the view can be reused.</summary>
        public bool IsFinished
        {
            get
            {
                if (!dead || deathTimer.Active)
                {
                    return false;
                }

                for (var i = 0; i < popups.Length; i++)
                {
                    if (popups[i].IsActive)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>Prepares the view for a new unit at its position, clearing everything left from its previous use.</summary>
        public void Initialize(int unitId, string displayName, Color teamColor, int hp, int atk)
        {
            UnitId = unitId;
            baseColor = teamColor;
            nameLabel.text = displayName;
            SetStats(hp, atk);

            dead = false;
            moveTimer = default;
            lungeTimer = default;
            flashTimer = default;
            pulseTimer = default;
            spawnTimer = default;
            deathTimer = default;

            nextPopup = 0;
            SetPreview(1f);
            SetLifted(false, 1f);

            for (var i = 0; i < popups.Length; i++)
            {
                popups[i].Hide();
            }

            moveTo = transform.position;
            moveFrom = moveTo;
            ApplyVisual();
        }

        /// <summary>Shows the given hp and atk.</summary>
        public void SetStats(int hp, int atk)
        {
            Hp = hp;
            Atk = atk;
            hpLabel.text = hp.ToString();
            atkLabel.text = atk.ToString();
        }

        /// <summary>Makes the whole unit (body and labels, not popups) semi-transparent for use as a placeholder copy. Pass 1 for a normal unit.</summary>
        public void SetPreview(float alpha)
        {
            previewAlpha = alpha;
            hpLabel.alpha = alpha;
            atkLabel.alpha = alpha;
            nameLabel.alpha = alpha;
            ApplyVisual();
        }

        /// <summary>Lifts the unit while it is dragged: enlarged by scale and drawn above every other unit. Pass false to put it back.</summary>
        public void SetLifted(bool lifted, float scale)
        {
            liftScale = lifted ? scale : 1f;
            sortingGroup.sortingOrder = lifted ? LIFTED_SORTING_ORDER : 0;
            ApplyVisual();
        }

        /// <summary>Puts the unit at a position immediately, dropping any slide in progress. Used while it follows the pointer.</summary>
        public void SetPosition(Vector3 position)
        {
            moveTimer = default;
            moveFrom = position;
            moveTo = position;
            transform.position = position;
        }

        /// <summary>Slides the unit to a new position.</summary>
        public void MoveTo(Vector3 position, float duration)
        {
            moveFrom = transform.position;
            moveTo = position;
            moveTimer.Start(duration);
        }

        /// <summary>Lunges towards a point and back.</summary>
        public void PlayLunge(Vector3 towards, float duration)
        {
            lungeDirection = (towards - transform.position).normalized;
            lungeTimer.Start(duration);
        }

        /// <summary>Tints the body with a color that fades back to the team color.</summary>
        public void PlayFlash(Color color, float duration)
        {
            flashColor = color;
            flashTimer.Start(duration);
        }

        /// <summary>Briefly grows and shrinks the unit.</summary>
        public void PlayPulse(float duration)
        {
            pulseTimer.Start(duration);
        }

        /// <summary>Grows the unit in from nothing.</summary>
        public void PlaySpawn(float duration)
        {
            spawnTimer.Start(duration);
            ApplyVisual();
        }

        /// <summary>Shrinks and fades the unit out.</summary>
        public void PlayDeath(float duration)
        {
            dead = true;
            deathTimer.Start(duration);
        }

        /// <summary>Floats a short text above the unit. The pre-placed labels take turns, so a burst of hits overwrites the oldest.</summary>
        public void ShowPopup(string text, Color color, float duration)
        {
            popups[nextPopup].Show(text, color, duration);
            nextPopup = (nextPopup + 1) % popups.Length;
        }

        /// <summary>Advances every animation of this unit.</summary>
        public void Tick(float deltaTime)
        {
            moveTimer.Advance(deltaTime);
            lungeTimer.Advance(deltaTime);
            flashTimer.Advance(deltaTime);
            pulseTimer.Advance(deltaTime);
            spawnTimer.Advance(deltaTime);
            deathTimer.Advance(deltaTime);

            ApplyMovement();
            ApplyVisual();
            TickPopups(deltaTime);
        }

        private void ApplyMovement()
        {
            if (moveTimer.Active || moveTimer.Duration > 0f)
            {
                transform.position = Vector3.Lerp(moveFrom, moveTo, Mathf.SmoothStep(0f, 1f, moveTimer.Progress));
            }
        }

        private void ApplyVisual()
        {
            var offset = lungeTimer.Active ? lungeDirection * (Mathf.Sin(Mathf.PI * lungeTimer.Progress) * LUNGE_DISTANCE) : Vector3.zero;
            visual.localPosition = offset;
            visual.localScale = Vector3.one * (CalculateSpawnScale() * CalculatePulseScale() * CalculateDeathScale() * liftScale);
            body.color = CalculateColor();
        }

        private float CalculateSpawnScale()
        {
            return spawnTimer.Active ? Mathf.SmoothStep(0f, 1f, spawnTimer.Progress) : 1f;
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

        private void TickPopups(float deltaTime)
        {
            for (var i = 0; i < popups.Length; i++)
            {
                if (popups[i].IsActive)
                {
                    popups[i].Tick(deltaTime);
                }
            }
        }
    }
}
