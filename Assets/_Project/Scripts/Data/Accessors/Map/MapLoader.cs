using System;
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    public static class MapLoader
    {
        private static readonly JsonSerializerSettings SETTINGS = new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Error
        };

        private static readonly Regex UNKNOWN_FIELD = new Regex("^Could not find member '([^']*)' on object of type");

        /// <summary>Does not run the map rules (see MapValidator). The id is the file name without its extension.</summary>
        public static bool TryParse(string name, string json, out MapDefinition map, out string error)
        {
            try
            {
                map = JsonConvert.DeserializeObject<MapDefinition>(json, SETTINGS);
            }
            catch (JsonException exception)
            {
                map = null;
                error = $"{name}: {PlainMessage(exception)}";
                return false;
            }

            if (map == null)
            {
                error = $"{name}: the file does not contain a map.";
                return false;
            }

            map.Id = Path.GetFileNameWithoutExtension(name);
            error = string.Empty;
            return true;
        }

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
