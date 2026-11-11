using System.Collections.Generic;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    public sealed class MapDefinition
    {
        [JsonIgnore]
        public string Id { get; set; }

        [JsonProperty("displayName", Order = 1, Required = Required.Always)]
        public string DisplayName { get; set; }

        [JsonProperty("nodes", Order = 2, Required = Required.Always, NullValueHandling = NullValueHandling.Ignore)]
        public List<MapNodeDefinition> Nodes { get; set; } = new List<MapNodeDefinition>();
    }
}
