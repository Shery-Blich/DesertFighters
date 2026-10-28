using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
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

        private static readonly Regex UNKNOWN_FIELD = new Regex("^Could not find member '([^']*)' on object of type");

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

                CharacterValidator.Validate(name, character, errors);

                if (fileById.TryGetValue(character.Id, out var firstFile))
                {
                    errors.Add($"{name}: the name '{character.Id}' is already used by {firstFile} (names ignore upper/lower case).");
                    continue;
                }

                fileById.Add(character.Id, name);
                characters.Add(character);
            }

            return new CharacterRepository(errors.Count == 0 ? characters : new List<CharacterDefinition>(), errors);
        }

        /// <summary>Reads one file's JSON without running the game rules, so a file that is merely invalid can still be opened. The id is set from the file name. Returns false with the reason when the JSON cannot be read at all.</summary>
        public static bool TryParse(string name, string json, out CharacterDefinition character, out string error)
        {
            var errors = new List<string>();
            var parsed = TryParse(name, json, errors, out character);
            error = string.Join("\n", errors);
            return parsed;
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
                errors.Add($"{name}: {PlainMessage(exception)}");
                return false;
            }

            if (character == null)
            {
                errors.Add($"{name}: the file does not contain a character.");
                return false;
            }

            character.Id = Path.GetFileNameWithoutExtension(name);
            return true;
        }

        /// <summary>Newtonsoft's unknown-field error names the C# type; this names the field and where it is instead, e.g. "abilities[0]: 'atack' is not a known field.". Every other message passes through.</summary>
        private static string PlainMessage(JsonException exception)
        {
            var match = UNKNOWN_FIELD.Match(exception.Message);

            if (!match.Success || exception is not JsonSerializationException serialization)
            {
                return exception.Message;
            }

            var field = match.Groups[1].Value;
            var path = serialization.Path ?? string.Empty;
            var parent = path.EndsWith(field, StringComparison.Ordinal) ? path.Substring(0, path.Length - field.Length).TrimEnd('.') : path;

            return parent.Length > 0 ? $"{parent}: '{field}' is not a known field." : $"'{field}' is not a known field.";
        }
    }
}
