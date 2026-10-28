using System;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    /// <summary>Writes characters back to JSON in the shape CharacterLoader reads (indented, LF line endings, trailing newline).</summary>
    public static class CharacterWriter
    {
        private const int INDENTATION = 4;

        private static readonly JsonSerializer SERIALIZER = new JsonSerializer();

        /// <summary>The JSON in the shape the loader reads. The shape itself is declared on the definition classes.</summary>
        public static string ToJson(CharacterDefinition character)
        {
            return Write(writer => SERIALIZER.Serialize(writer, character));
        }

        private static string Write(Action<JsonWriter> write)
        {
            var text = new StringWriter(CultureInfo.InvariantCulture) { NewLine = "\n" };

            using (var writer = new JsonTextWriter(text) { Formatting = Formatting.Indented, Indentation = INDENTATION })
            {
                write(writer);
            }

            return text + "\n";
        }
    }
}
