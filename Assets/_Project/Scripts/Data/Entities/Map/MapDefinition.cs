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

        /// <summary>Links work both ways: the ids the node lists plus every node that lists it, in node order.</summary>
        public List<string> GetLinkedIds(string nodeId)
        {
            var ids = new List<string>();

            foreach (var node in Nodes)
            {
                if (node == null)
                {
                    continue;
                }

                if (node.Id == nodeId)
                {
                    foreach (var nextId in node.NextNodeIds)
                    {
                        if (nextId != null && !ids.Contains(nextId))
                        {
                            ids.Add(nextId);
                        }
                    }
                }
                else if (node.NextNodeIds.Contains(nodeId) && !ids.Contains(node.Id))
                {
                    ids.Add(node.Id);
                }
            }

            return ids;
        }

        public bool AreLinked(string firstId, string secondId)
        {
            return GetLinkedIds(firstId).Contains(secondId);
        }
    }
}
