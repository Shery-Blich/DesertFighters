using System.Collections.Generic;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    public sealed class CharacterDefinition
    {
        /// <summary>The JSON file's name without extension. It is never written in the file, so two characters can never share one. Compared ignoring case.</summary>
        [JsonIgnore]
        public string Id { get; internal set; }

        /// <summary>An "id" left in an old file. Only read so the validator can ask for its removal.</summary>
        [JsonProperty("id")]
        internal string IdInFile { get; private set; }

        [JsonProperty("displayName", Required = Required.Always)]
        public string DisplayName { get; private set; }

        [JsonProperty("hp", Required = Required.Always)]
        public int Hp { get; private set; }

        [JsonProperty("atk", Required = Required.Always)]
        public int Atk { get; private set; }

        private List<AbilityDefinition> abilities = new List<AbilityDefinition>();

        /// <summary>The character's abilities. A missing or null "abilities" in the JSON means none.</summary>
        [JsonProperty("abilities")]
        public List<AbilityDefinition> Abilities
        {
            get => abilities;
            private set => abilities = value ?? new List<AbilityDefinition>();
        }
    }
}
