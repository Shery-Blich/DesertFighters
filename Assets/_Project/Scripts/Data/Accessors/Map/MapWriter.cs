using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    public static class MapWriter
    {
        private const int INDENTATION = 4;

        private static readonly JsonSerializer SERIALIZER = new JsonSerializer();

        public static string ToJson(MapDefinition map)
        {
            var text = new StringWriter(CultureInfo.InvariantCulture) { NewLine = "\n" };

            using (var writer = new JsonTextWriter(text) { Formatting = Formatting.Indented, Indentation = INDENTATION })
            {
                SERIALIZER.Serialize(writer, map);
            }

            return text + "\n";
        }
    }
}
