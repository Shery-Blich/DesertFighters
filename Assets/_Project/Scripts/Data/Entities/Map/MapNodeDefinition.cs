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

        [JsonProperty("bonusHp", Order = 5)]
        public int BonusHp { get; set; }

        [JsonProperty("bonusAtk", Order = 6)]
        public int BonusAtk { get; set; }

        [JsonProperty("enemyLineup", Order = 7, NullValueHandling = NullValueHandling.Ignore)]
        public List<string> EnemyLineup { get; set; } = new List<string>();

        [JsonProperty("nextNodeIds", Order = 8, NullValueHandling = NullValueHandling.Ignore)]
        public List<string> NextNodeIds { get; set; } = new List<string>();
    }
}
