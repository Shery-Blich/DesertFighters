using System.Collections.Generic;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    public sealed class MapNodeDefinition
    {
        [JsonProperty("id", Order = 1, Required = Required.Always)]
        public string Id { get; set; }

        [JsonProperty("type", Order = 2, Required = Required.Always)]
        [JsonConverter(typeof(NamedEnumConverter), "node type")]
        public MapNodeType Type { get; set; }

        [JsonProperty("x", Order = 3)]
        public int X { get; set; }

        [JsonProperty("y", Order = 4)]
        public int Y { get; set; }

        [JsonProperty("enemyLineup", Order = 5, NullValueHandling = NullValueHandling.Ignore)]
        public List<MapEnemyDefinition> EnemyLineup { get; set; } = new List<MapEnemyDefinition>();

        [JsonProperty("nextNodeIds", Order = 6, NullValueHandling = NullValueHandling.Ignore)]
        public List<string> NextNodeIds { get; set; } = new List<string>();

        /// <summary>Called by Json.NET. Empty lists are left out of the written file.</summary>
        public bool ShouldSerializeEnemyLineup()
        {
            return EnemyLineup != null && EnemyLineup.Count > 0;
        }

        public bool ShouldSerializeNextNodeIds()
        {
            return NextNodeIds != null && NextNodeIds.Count > 0;
        }
    }
}
