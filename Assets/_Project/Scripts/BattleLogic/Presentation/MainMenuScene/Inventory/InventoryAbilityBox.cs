using System.Text;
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
        private readonly StringBuilder builder = new StringBuilder();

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
            Finish(false);
        }

        /// <summary>The definition is null for an id the character files do not know.</summary>
        public void Show(string id, CharacterDefinition definition)
        {
            nameLabel.text = definition != null ? definition.DisplayName : id;
            statsLabel.text = definition != null ? $"HP {definition.Hp} / ATK {definition.Atk}" : string.Empty;
            textLabel.text = Descriptions(definition);
            Finish(true);
        }

        private string Descriptions(CharacterDefinition definition)
        {
            builder.Clear();

            if (definition != null)
            {
                foreach (var ability in definition.Abilities)
                {
                    if (!string.IsNullOrWhiteSpace(ability.Description))
                    {
                        builder.Append(builder.Length > 0 ? "\n\n" : string.Empty).Append(ability.Description);
                    }
                }
            }

            return builder.Length > 0 ? builder.ToString() : noAbility;
        }

        private void Finish(bool showTitle)
        {
            nameLabel.gameObject.SetActive(showTitle);
            statsLabel.gameObject.SetActive(showTitle);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            layout.preferredHeight = Mathf.Max(minHeight, content.rect.height);
        }
    }
}
