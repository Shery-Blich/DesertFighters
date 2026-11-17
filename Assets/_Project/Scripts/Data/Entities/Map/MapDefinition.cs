using System.Collections.Generic;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    public sealed class MapDefinition
    {
        public const int DEFAULT_MAX_ENEMIES = 3;

        [JsonIgnore]
        public string Id { get; set; }

        [JsonProperty("displayName", Order = 1, Required = Required.Always)]
        public string DisplayName { get; set; }

        [JsonProperty("maxEnemies", Order = 2)]
        public int MaxEnemies { get; set; } = DEFAULT_MAX_ENEMIES;

        [JsonProperty("nodes", Order = 3, Required = Required.Always, NullValueHandling = NullValueHandling.Ignore)]
        public List<MapNodeDefinition> Nodes { get; set; } = new List<MapNodeDefinition>();
    }
}
