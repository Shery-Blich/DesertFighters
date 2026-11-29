using DesertFighters.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>The ability box of the inventory: a hint while nothing is selected, else the character's name, stats and ability descriptions. The box grows with its text.</summary>
    public sealed class InventoryAbilityBox
    {
        private readonly LayoutElement layout;
        private readonly RectTransform content;
        private readonly TMP_Text nameLabel;
        private readonly TMP_Text statsLabel;
        private readonly TMP_Text textLabel;
        private readonly string hint;
        private readonly string noAbility;
        private readonly float minHeight;

        public InventoryAbilityBox(LayoutElement layout, RectTransform content, TMP_Text nameLabel, TMP_Text statsLabel, TMP_Text textLabel, string hint, string noAbility, float minHeight)
        {
            this.layout = layout;
            this.content = content;
            this.nameLabel = nameLabel;
            this.statsLabel = statsLabel;
            this.textLabel = textLabel;
            this.hint = hint;
            this.noAbility = noAbility;
            this.minHeight = minHeight;
        }

        public void ShowHint()
        {
            nameLabel.text = string.Empty;
            statsLabel.text = string.Empty;
            textLabel.text = hint;
            ApplyLayout(false);
        }

        /// <summary>The definition is null for an id the character files do not know.</summary>
        public void ShowAbilities(string characterId, CharacterDefinition definition)
        {
            nameLabel.text = definition != null ? definition.DisplayName : characterId;
            statsLabel.text = definition != null ? $"HP {definition.Hp} / ATK {definition.Atk}" : string.Empty;
            var text = definition != null ? string.Join("\n\n", CharacterRepository.GetAbilityDescriptions(definition)) : string.Empty;
            textLabel.text = text.Length > 0 ? text : noAbility;
            ApplyLayout(true);
        }

        private void ApplyLayout(bool showTitle)
        {
            nameLabel.gameObject.SetActive(showTitle);
            statsLabel.gameObject.SetActive(showTitle);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            layout.preferredHeight = Mathf.Max(minHeight, content.rect.height);
        }
    }
}
