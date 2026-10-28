using Newtonsoft.Json;

namespace DesertFighters.Data
{
    public sealed class AbilityDefinition
    {
        [JsonProperty("trigger", Order = 1, Required = Required.Always)]
        [JsonConverter(typeof(NamedEnumConverter), "trigger")]
        public TriggerType Trigger { get; set; }

        [JsonProperty("target", Order = 2, Required = Required.Always)]
        public TargetDefinition Target { get; set; }

        [JsonProperty("effect", Order = 3, Required = Required.Always)]
        public EffectDefinition Effect { get; set; }
    }
}
