using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace DesertFighters.Data
{
    public sealed class AbilityDefinition
    {
        [JsonProperty("trigger", Required = Required.Always)]
        [JsonConverter(typeof(StringEnumConverter))]
        public TriggerType Trigger { get; private set; }

        [JsonProperty("target", Required = Required.Always)]
        public TargetDefinition Target { get; private set; }

        [JsonProperty("effect", Required = Required.Always)]
        public EffectDefinition Effect { get; private set; }
    }
}
