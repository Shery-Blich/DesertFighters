using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace DesertFighters.Data
{
    /// <summary>Reads and writes an enum by name. An unknown name (such as a removed target type) is reported in plain words with its field path, "path: 'value' is not a valid kind.", instead of a raw serializer error.</summary>
    internal sealed class NamedEnumConverter : StringEnumConverter
    {
        private readonly string kind;

        /// <summary>kind is what the field is called in messages, such as "trigger" or "target type".</summary>
        public NamedEnumConverter(string kind)
        {
            this.kind = kind;
        }

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            try
            {
                return base.ReadJson(reader, objectType, existingValue, serializer);
            }
            catch (JsonSerializationException)
            {
                throw new JsonSerializationException($"{reader.Path}: '{reader.Value}' is not a valid {kind}.");
            }
        }
    }
}
