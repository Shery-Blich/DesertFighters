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

        /// <summary>What the player reads about this ability, written by the designer (e.g. "Battle start: give the friend ahead +2 HP"). Optional: an ability without one shows no text.</summary>
        [JsonProperty("description", Order = 4)]
        public string Description { get; set; }

        /// <summary>Called by Newtonsoft: "description" is left out when empty.</summary>
        public bool ShouldSerializeDescription()
        {
            return !string.IsNullOrEmpty(Description);
        }
    }
}
