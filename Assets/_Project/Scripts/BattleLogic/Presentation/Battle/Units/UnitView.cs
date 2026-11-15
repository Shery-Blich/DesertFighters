using System.Collections.Generic;
using DesertFighters.Data;
using DesertFighters.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;

namespace DesertFighters.Presentation
{
    public sealed class UnitView : MonoBehaviour
    {
        [field: Header("References")]
        [field: Tooltip("Animation: everything that moves or recolours the unit (slide, lunge, flash, pulse, death, drag lift). It sits on the Visual object.")]
        [field: SerializeField, FormerlySerializedAs("unitAnimation")]
        public UnitAnimation Animation { get; private set; }

        [field: Tooltip("Trail left during the clash lunge. It sits under GFX and emits over distance.")]
        [field: SerializeField]
        public ParticleSystem ClashTrail { get; private set; }

        [field: Tooltip("The unit's ability window: a world-space canvas under the root, above the unit, so it does not sway with it.")]
        [field: SerializeField]
        public UnitAbilityWindow AbilityWindow { get; private set; }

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
        private readonly List<string> abilityDescriptions = new List<string>();
        private readonly List<TriggerType> abilityTriggers = new List<TriggerType>();

        public int UnitId { get; private set; }

        public TeamTypeEnum Team { get; private set; }

        public CharacterArtCatalog.Entry Art { get; private set; }

        public string DisplayName => nameLabel.text;

        public string ClassName => classLabel.text;

        public int Hp { get; private set; }

        public int Atk { get; private set; }

        /// <summary>The designer-written texts of the unit's abilities that have one, in order, shown in its ability window when it is selected.</summary>
        public IReadOnlyList<string> AbilityDescriptions => abilityDescriptions;

        /// <summary>Clears everything left from its previous use. Without a sprite the body is the placeholder square in the team color; with one it is untinted and faces right (left for enemies).</summary>
        public void Initialize(int unitId, string displayName, string className, TeamTypeEnum team, CharacterArtCatalog.Entry art, float unitHeight, int hp, int atk, IReadOnlyList<AbilityDefinition> abilities)
        {
            UnitId = unitId;
            Team = team;
            var teamColor = TeamColors.Get(team);
            SetAbilities(abilities);
            ClashTrail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            nameLabel.text = displayName;
            classLabel.text = className;
            nameLabel.color = teamColor;
            classLabel.color = teamColor;
            var bodyColor = ApplyArt(team, art, unitHeight);
            SetStats(hp, atk);

            Animation.ResetAnimations(bodyColor);
            nextPopup = 0;
            SetPreview(1f);

            HideAbilities();

            for (var i = 0; i < popups.Length; i++)
            {
                popups[i].Hide();
            }
        }

        /// <summary>Opens the window with all of the unit's descriptions until HideAbilities (a selected unit). A unit without any shows none.</summary>
        public void ShowAbilities()
        {
            if (abilityDescriptions.Count > 0)
            {
                AbilityWindow.ShowHeld(string.Join("\n", abilityDescriptions));
            }
        }

        public void HideAbilities()
        {
            AbilityWindow.Hide();
        }

        /// <summary>The descriptions of the unit's abilities with this trigger, one per line, or null when none has one. The battle shows it when the unit's ability fires.</summary>
        public string GetAbilityDescription(TriggerType trigger)
        {
            string text = null;

            for (var i = 0; i < abilityDescriptions.Count; i++)
            {
                if (abilityTriggers[i] == trigger)
                {
                    text = text == null ? abilityDescriptions[i] : text + "\n" + abilityDescriptions[i];
                }
            }

            return text;
        }

        /// <summary>Keeps the text of each ability that has one, with its trigger. The descriptions are presentation only: the simulation never sees them.</summary>
        private void SetAbilities(IReadOnlyList<AbilityDefinition> abilities)
        {
            abilityDescriptions.Clear();
            abilityTriggers.Clear();

            if (abilities == null)
            {
                return;
            }

            foreach (var ability in abilities)
            {
                if (!string.IsNullOrEmpty(ability.Description))
                {
                    abilityDescriptions.Add(ability.Description);
                    abilityTriggers.Add(ability.Trigger);
                }
            }
        }

        /// <summary>Returns the colour of an untouched body: the team colour for the placeholder, white for a sprite.</summary>
        private Color ApplyArt(TeamTypeEnum team, CharacterArtCatalog.Entry art, float unitHeight)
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
                return TeamColors.Get(team);
            }

            var fit = art.AutoFit ? unitHeight / Mathf.Max(sprite.bounds.size.y, 0.0001f) : 1f;
            var scale = fit * art.Scale;
            body.sprite = sprite;
            body.flipX = team == TeamTypeEnum.Enemy;
            body.transform.localPosition = new Vector3(art.Offset.x, art.Offset.y - unitHeight * 0.5f, placeholderPosition.z);
            body.transform.localScale = new Vector3(scale, scale, placeholderScale.z);
            return Color.white;
        }

        public void SetStats(int hp, int atk)
        {
            Hp = hp;
            Atk = atk;
            hpLabel.text = hp.ToString();
            atkLabel.text = atk.ToString();
        }

        /// <summary>Covers body and labels, not popups. Pass 1 for a normal unit.</summary>
        public void SetPreview(float alpha)
        {
            SetLabelsAlpha(alpha);
            Animation.SetPreview(alpha);
        }

        /// <summary>A fallen unit stays on the board without its stats and name.</summary>
        public void HideLabels()
        {
            SetLabelsAlpha(0f);
        }

        private void SetLabelsAlpha(float alpha)
        {
            hpLabel.alpha = alpha;
            atkLabel.alpha = alpha;
            nameLabel.alpha = alpha;
            classLabel.alpha = alpha;
        }

        /// <summary>The pre-placed labels take turns, so a burst of hits overwrites the oldest.</summary>
        public void ShowPopup(string text, Color color, float duration)
        {
            popups[nextPopup].Show(text, color, duration);
            nextPopup = (nextPopup + 1) % popups.Length;
        }

        /// <summary>Called after the board advanced the tweens (popups included).</summary>
        public void Tick(float deltaTime)
        {
            Animation.Tick(deltaTime);
        }
    }
}
