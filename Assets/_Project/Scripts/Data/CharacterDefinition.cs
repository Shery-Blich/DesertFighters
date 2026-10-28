using System.Collections.Generic;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    /// <summary>One character. This class is also the JSON shape: field order, and which fields are left out, are declared on the members (see CharacterWriter).</summary>
    public sealed class CharacterDefinition
    {
        /// <summary>The JSON file's name without extension. It is never written in the file, so two characters can never share one. Compared ignoring case.</summary>
        [JsonIgnore]
        public string Id { get; set; }

        [JsonProperty("displayName", Order = 1, Required = Required.Always)]
        public string DisplayName { get; set; }

        /// <summary>The character's role, or null when the file has none (then it is not written). Display only.</summary>
        [JsonProperty("class", Order = 2, NullValueHandling = NullValueHandling.Ignore)]
        [JsonConverter(typeof(NamedEnumConverter), "class")]
        public CharacterClass? Class { get; set; }

        [JsonProperty("hp", Order = 3, Required = Required.Always)]
        public int Hp { get; set; }

        [JsonProperty("atk", Order = 4, Required = Required.Always)]
        public int Atk { get; set; }

        private List<AbilityDefinition> abilities = new List<AbilityDefinition>();

        /// <summary>The character's abilities. A missing or null "abilities" in the JSON means none. Not written when empty.</summary>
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
