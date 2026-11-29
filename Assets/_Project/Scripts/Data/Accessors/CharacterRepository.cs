using System;
using System.Collections.Generic;

namespace DesertFighters.Data
{
    public sealed class CharacterRepository
    {
        private readonly Dictionary<string, CharacterDefinition> byId = new Dictionary<string, CharacterDefinition>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> ids = new List<string>();

        public IReadOnlyList<string> Errors { get; }

        public bool IsValid => Errors.Count == 0;

        public IReadOnlyList<string> Ids => ids;

        internal CharacterRepository(IEnumerable<CharacterDefinition> characters, IReadOnlyList<string> errors)
        {
            Errors = errors;

            foreach (var character in characters)
            {
                byId[character.Id] = character;
                ids.Add(character.Id);
            }
        }

        public bool Contains(string id)
        {
            return id != null && byId.ContainsKey(id);
        }

        public CharacterDefinition Get(string id)
        {
            return byId[id];
        }

        /// <summary>The definition, or for an id with no character file the id as the name with zero stats.</summary>
        public CharacterDefinition GetDefinitionOrPlaceholder(string characterId)
        {
            return Contains(characterId) ? Get(characterId) : new CharacterDefinition { Id = characterId, DisplayName = characterId };
        }

        /// <summary>The non-blank ability descriptions of a character, in order.</summary>
        public IReadOnlyList<string> GetAbilityDescriptions(string characterId)
        {
            return GetAbilityDescriptions(Get(characterId));
        }

        public static IReadOnlyList<string> GetAbilityDescriptions(CharacterDefinition definition)
        {
            var descriptions = new List<string>();

            if (definition.Abilities == null)
            {
                return descriptions;
            }

            foreach (var ability in definition.Abilities)
            {
                if (!string.IsNullOrWhiteSpace(ability.Description))
                {
                    descriptions.Add(ability.Description);
                }
            }

            return descriptions;
        }
    }
}
