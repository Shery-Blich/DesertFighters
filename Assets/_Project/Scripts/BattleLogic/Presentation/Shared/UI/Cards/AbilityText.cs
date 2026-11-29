using System.Collections.Generic;
using System.Text;
using DesertFighters.Data;

namespace DesertFighters.Presentation
{
    /// <summary>The ability descriptions of a character as written in its data, for the battle's ability window and the inventory's ability box. An ability without a description has no text.</summary>
    public static class AbilityText
    {
        public static bool HasText(AbilityDefinition ability)
        {
            return !string.IsNullOrWhiteSpace(ability.Description);
        }

        /// <summary>The descriptions of the abilities that have one, in order, empty when none does.</summary>
        public static string Join(IReadOnlyList<AbilityDefinition> abilities, string separator)
        {
            if (abilities == null)
            {
                return string.Empty;
            }

            var builder = new StringBuilder();

            foreach (var ability in abilities)
            {
                if (HasText(ability))
                {
                    builder.Append(builder.Length > 0 ? separator : string.Empty).Append(ability.Description);
                }
            }

            return builder.ToString();
        }
    }
}
