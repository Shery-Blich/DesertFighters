using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    public static class CharacterLoader
    {
        private static readonly JsonSerializerSettings SETTINGS = new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Error
        };

        private static readonly Regex UNKNOWN_FIELD = new Regex("^Could not find member '([^']*)' on object of type");

        /// <summary>Any error leaves the repository empty; the errors are on the repository.</summary>
        public static CharacterRepository Load(IEnumerable<(string Name, string Json)> sources)
        {
            var errors = new List<string>();
            var characters = new List<CharacterDefinition>();
            var fileById = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (name, json) in sources)
            {
                if (!TryRead(json, out var character, out var readError))
                {
                    errors.Add($"{name}: {readError}");
                    continue;
                }

                character.Id = Path.GetFileNameWithoutExtension(name);
                var problems = new List<string>();
                CharacterValidator.Validate(character, problems);
                errors.AddRange(problems.Select(problem => $"{name}: {problem}"));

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

        /// <summary>Parses and validates one character's JSON the way Load does, and returns the messages without a file name. Empty when the character is fine. The duplicate-name check is not part of it.</summary>
        public static List<string> ValidateJson(string json)
        {
            var errors = new List<string>();

            if (TryRead(json, out var character, out var readError))
            {
                CharacterValidator.Validate(character, errors);
            }
            else
            {
                errors.Add(readError);
            }

            return errors;
        }

        /// <summary>Does not run the game rules, so a file that is merely invalid can still be opened.</summary>
        public static bool TryParse(string name, string json, out CharacterDefinition character, out string error)
        {
            if (!TryRead(json, out character, out var readError))
            {
                error = $"{name}: {readError}";
                return false;
            }

            character.Id = Path.GetFileNameWithoutExtension(name);
            error = string.Empty;
            return true;
        }

        private static bool TryRead(string json, out CharacterDefinition character, out string error)
        {
            try
            {
                character = JsonConvert.DeserializeObject<CharacterDefinition>(json, SETTINGS);
            }
            catch (JsonException exception)
            {
                character = null;
                error = PlainMessage(exception);
                return false;
            }

            error = "the file does not contain a character.";
            return character != null;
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
