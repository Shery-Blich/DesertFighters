using System.Collections.Generic;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    public sealed class CharacterDefinition
    {
        /// <summary>Never written in the file, so two characters can never share one. Compared ignoring case.</summary>
        [JsonIgnore]
        public string Id { get; set; }

        [JsonProperty("displayName", Order = 1, Required = Required.Always)]
        public string DisplayName { get; set; }

        [JsonProperty("class", Order = 2, NullValueHandling = NullValueHandling.Ignore)]
        [JsonConverter(typeof(NamedEnumConverter), "class")]
        public CharacterClass? Class { get; set; }

        [JsonProperty("hp", Order = 3, Required = Required.Always)]
        public int Hp { get; set; }

        [JsonProperty("atk", Order = 4, Required = Required.Always)]
        public int Atk { get; set; }

        private List<AbilityDefinition> abilities = new List<AbilityDefinition>();

        /// <summary>A missing or null "abilities" in the JSON means none.</summary>
        [JsonProperty("abilities", Order = 5)]
        public List<AbilityDefinition> Abilities
        {
            get => abilities;
            set => abilities = value ?? new List<AbilityDefinition>();
        }

        /// <summary>Called by Newtonsoft: "abilities" is left out when empty.</summary>
        public bool ShouldSerializeAbilities()
        {
            return abilities.Count > 0;
        }
    }
}
