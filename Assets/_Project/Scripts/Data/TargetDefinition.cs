using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace DesertFighters.Data
{
    public sealed class TargetDefinition
    {
        [JsonProperty("type", Required = Required.Always)]
        [JsonConverter(typeof(StringEnumConverter))]
        public TargetType Type { get; private set; }

        /// <summary>How many units a Random* target type picks.</summary>
        [JsonProperty("count")]
        public int Count { get; private set; } = 1;
    }
}
