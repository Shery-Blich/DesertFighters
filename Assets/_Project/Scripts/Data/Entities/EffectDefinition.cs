using Newtonsoft.Json;

namespace DesertFighters.Data
{
    public sealed class EffectDefinition
    {
        [JsonProperty("type", Order = 1, Required = Required.Always)]
        [JsonConverter(typeof(NamedEnumConverter), "effect type")]
        public EffectType Type { get; set; }

        /// <summary>X: hp change for Damage/Buff, or the hp restored for Heal; 0 for Push. 0 means no change and is not written.</summary>
        [JsonProperty("hp", Order = 2)]
        public int Hp { get; set; }

        /// <summary>Y: atk change for Damage/Buff; 0 for Heal and Push. 0 means no change and is not written.</summary>
        [JsonProperty("atk", Order = 3)]
        public int Atk { get; set; }

        /// <summary>Push only: where the target moves inside its own team, counting living units from the front. A position past the back means the back.</summary>
        [JsonProperty("position", Order = 4, NullValueHandling = NullValueHandling.Ignore)]
        [JsonConverter(typeof(NamedEnumConverter), "push position")]
        public PushPosition? Position { get; set; }

        /// <summary>Called by Newtonsoft: hp is left out when 0.</summary>
        public bool ShouldSerializeHp()
        {
            return Hp != 0;
        }

        /// <summary>Called by Newtonsoft: atk is left out when 0.</summary>
        public bool ShouldSerializeAtk()
        {
            return Atk != 0;
        }

        /// <summary>Called by Newtonsoft: position is only written when set.</summary>
        public bool ShouldSerializePosition()
        {
            return Position.HasValue;
        }
    }
}
