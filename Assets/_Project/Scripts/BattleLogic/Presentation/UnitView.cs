using DesertFighters.Simulation;
using TMPro;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>The form of one unit: labels, stats, the sprite and its fit, popups and the unit id. Shows what commands say; owns no game state. Movement and recolouring are in UnitAnimation. Views are reused, so Initialize resets everything.</summary>
    public sealed class UnitView : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Animation: everything that moves or recolours the unit. It sits on the Visual object.")]
        [SerializeField] private UnitAnimation unitAnimation;
        [Tooltip("Body: sprite, colour, flip and transform are set by code. Artists may change its material and sorting order only.")]
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private TMP_Text hpLabel;
        [SerializeField] private TMP_Text atkLabel;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private TMP_Text classLabel;
        [SerializeField] private PopupLabel[] popups;

        private Sprite placeholderSprite;
        private Vector3 placeholderPosition;
        private Vector3 placeholderScale;
        private bool placeholderKnown;
        private int nextPopup;

        public int UnitId { get; private set; }

        /// <summary>The art this view was filled with, or null for the placeholder square.</summary>
        public CharacterArtCatalog.Entry Art { get; private set; }

        public string DisplayName => nameLabel.text;

        /// <summary>The class shown under the name, empty when the character has none.</summary>
        public string ClassName => classLabel.text;

        public int Hp { get; private set; }

        public int Atk { get; private set; }

        /// <summary>The animations of this unit: slide, lunge, flash, pulse, death, drag lift.</summary>
        public UnitAnimation Animation => unitAnimation;

        /// <summary>True once the death animation has played and no popup is still showing, so the view can be reused.</summary>
        public bool IsFinished
        {
            get
            {
                if (!unitAnimation.DeathFinished)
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

        /// <summary>Fills the view like a form with a new unit, clearing everything left from its previous use. With a sprite in the art entry the body shows it, fitted to unitHeight, untinted and facing right (left for enemies); without one the body is the placeholder square in the team color.</summary>
        public void Initialize(int unitId, string displayName, string className, TeamTypeEnum team, Color teamColor, CharacterArtCatalog.Entry art, float unitHeight, int hp, int atk)
        {
            UnitId = unitId;
            nameLabel.text = displayName;
            classLabel.text = className;
            nameLabel.color = teamColor;
            classLabel.color = teamColor;
            var bodyColor = ApplyArt(team, teamColor, art, unitHeight);
            SetStats(hp, atk);

            unitAnimation.ResetAnimations(bodyColor);
            nextPopup = 0;
            SetPreview(1f);

            for (var i = 0; i < popups.Length; i++)
            {
                popups[i].Hide();
            }
        }

        /// <summary>Puts the sprite and its fit on the body, or restores the placeholder square, so nothing of the previous unit is left. Returns the colour of an untouched body: the team colour for the placeholder, white for a sprite.</summary>
        private Color ApplyArt(TeamTypeEnum team, Color teamColor, CharacterArtCatalog.Entry art, float unitHeight)
        {
            if (!placeholderKnown)
            {
                placeholderKnown = true;
                placeholderSprite = body.sprite;
                placeholderPosition = body.transform.localPosition;
                placeholderScale = body.transform.localScale;
            }

            Art = art;
            var sprite = art?.Sprite;

            if (sprite == null)
            {
                body.sprite = placeholderSprite;
                body.flipX = false;
                body.transform.localPosition = placeholderPosition;
                body.transform.localScale = placeholderScale;
                return teamColor;
            }

            var fit = art.AutoFit ? unitHeight / Mathf.Max(sprite.bounds.size.y, 0.0001f) : 1f;
            var scale = fit * art.Scale;
            body.sprite = sprite;
            body.flipX = team == TeamTypeEnum.Enemy;
            body.transform.localPosition = new Vector3(art.Offset.x, art.Offset.y - unitHeight * 0.5f, placeholderPosition.z);
            body.transform.localScale = new Vector3(scale, scale, placeholderScale.z);
            return Color.white;
        }

        /// <summary>Gives the unit already shown its battle id and stats, without touching its look or animations.</summary>
        public void Bind(int unitId, int hp, int atk)
        {
            UnitId = unitId;
            SetStats(hp, atk);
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
            hpLabel.alpha = alpha;
            atkLabel.alpha = alpha;
            nameLabel.alpha = alpha;
            classLabel.alpha = alpha;
            unitAnimation.SetPreview(alpha);
        }

        /// <summary>Floats a short text above the unit. The pre-placed labels take turns, so a burst of hits overwrites the oldest.</summary>
        public void ShowPopup(string text, Color color, float duration)
        {
            popups[nextPopup].Show(text, color, duration);
            nextPopup = (nextPopup + 1) % popups.Length;
        }

        /// <summary>Advances the animation and the popups of this unit.</summary>
        public void Tick(float deltaTime)
        {
            unitAnimation.Tick(deltaTime);
            TickPopups(deltaTime);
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
