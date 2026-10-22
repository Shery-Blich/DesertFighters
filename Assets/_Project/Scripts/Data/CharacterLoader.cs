using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    /// <summary>Parses and validates character JSON files into a repository.</summary>
    public static class CharacterLoader
    {
        private static readonly JsonSerializerSettings SETTINGS = new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Error
        };

        /// <summary>Loads every (file name, json) pair; each character's id is its file name without extension. Any error leaves the repository empty; the errors are on the repository.</summary>
        public static CharacterRepository Load(IEnumerable<(string Name, string Json)> sources)
        {
            var errors = new List<string>();
            var characters = new List<CharacterDefinition>();
            var fileById = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (name, json) in sources)
            {
                if (!TryParse(name, json, errors, out var character))
                {
                    continue;
                }

                character.Id = Path.GetFileNameWithoutExtension(name);
                CharacterValidator.Validate(name, character, errors);

                if (fileById.TryGetValue(character.Id, out var firstFile))
                {
                    errors.Add($"{name}: the name '{character.Id}' is already used by {firstFile} (names ignore upper/lower case).");
                    continue;
                }

                fileById.Add(character.Id, name);
                characters.Add(character);
            }

            ValidateSummonReferences(characters, fileById, errors);

            return new CharacterRepository(errors.Count == 0 ? characters : new List<CharacterDefinition>(), errors);
        }

        private static bool TryParse(string name, string json, List<string> errors, out CharacterDefinition character)
        {
            try
            {
                character = JsonConvert.DeserializeObject<CharacterDefinition>(json, SETTINGS);
            }
            catch (JsonException exception)
            {
                character = null;
                errors.Add($"{name}: {exception.Message}");
                return false;
            }

            if (character == null)
            {
                errors.Add($"{name}: the file does not contain a character.");
                return false;
            }

            return true;
        }

        private static void ValidateSummonReferences(
            List<CharacterDefinition> characters,
            Dictionary<string, string> fileById,
            List<string> errors)
        {
            foreach (var character in characters)
            {
                for (var i = 0; i < character.Abilities.Count; i++)
                {
                    var effect = character.Abilities[i]?.Effect;

                    if (effect?.Type == EffectType.Summon && !string.IsNullOrWhiteSpace(effect.SummonId) && !fileById.ContainsKey(effect.SummonId))
                    {
                        errors.Add($"{fileById[character.Id]}: abilities[{i}].effect: summonId '{effect.SummonId}' does not match any character file name.");
                    }
                }
            }
        }
    }
}
