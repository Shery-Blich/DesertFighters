using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace DesertFighters.Data
{
    public sealed class EffectDefinition
    {
        [JsonProperty("type", Required = Required.Always)]
        [JsonConverter(typeof(StringEnumConverter))]
        public EffectType Type { get; private set; }

        /// <summary>X: hp change for Damage/Buff, or the summoned unit's hp for Summon. 0 means no change.</summary>
        [JsonProperty("hp")]
        public int Hp { get; private set; }

        /// <summary>Y: atk change for Damage/Buff, or the summoned unit's atk for Summon. 0 means no change.</summary>
        [JsonProperty("atk")]
        public int Atk { get; private set; }

        [JsonProperty("summonId")]
        public string SummonId { get; private set; }

        [JsonProperty("summonCount")]
        public int SummonCount { get; private set; }
    }
}
