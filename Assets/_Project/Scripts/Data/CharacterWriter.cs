using System;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    public static class CharacterWriter
    {
        private const int INDENTATION = 4;

        private static readonly JsonSerializer SERIALIZER = new JsonSerializer();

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
