using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace DesertFighters.Data
{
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
