using Newtonsoft.Json;

namespace DesertFighters.Data
{
    public sealed class TargetDefinition
    {
        [JsonProperty("type", Required = Required.Always)]
        [JsonConverter(typeof(NamedEnumConverter), "target type")]
        public TargetType Type { get; set; }
    }
}
