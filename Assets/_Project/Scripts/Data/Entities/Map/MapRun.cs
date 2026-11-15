using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    /// <summary>Where the player stands on one map: its id, the current node and the cleared nodes. This is also the saved file.</summary>
    public sealed class MapRun
    {
        [JsonProperty("mapId")]
        public string MapId { get; private set; }

        [JsonProperty("currentNodeId")]
        public string CurrentNodeId { get; private set; }

        [JsonProperty("clearedNodeIds")]
        public List<string> ClearedNodeIds { get; private set; } = new List<string>();

        /// <summary>The map must have exactly one Start node (see MapValidator).</summary>
        public static MapRun Start(MapDefinition map)
        {
            var startId = map.Nodes.First(node => node.Type == MapNodeType.Start).Id;
            var run = new MapRun { MapId = map.Id, CurrentNodeId = startId };
            run.ClearedNodeIds.Add(startId);
            return run;
        }

        public MapNodeState GetState(MapDefinition map, string nodeId)
        {
            if (nodeId == CurrentNodeId)
            {
                return MapNodeState.Current;
            }

            if (ClearedNodeIds.Contains(nodeId))
            {
                return MapNodeState.Cleared;
            }

            var current = map.Nodes.Find(node => node.Id == CurrentNodeId);
            return current != null && current.NextNodeIds.Contains(nodeId) ? MapNodeState.Available : MapNodeState.Locked;
        }

        public void Clear(string nodeId)
        {
            if (!ClearedNodeIds.Contains(nodeId))
            {
                ClearedNodeIds.Add(nodeId);
            }

            CurrentNodeId = nodeId;
        }

        /// <summary>False when a saved run is for another map or names a node the map does not have.</summary>
        public bool Matches(MapDefinition map)
        {
            return MapId == map.Id
                && map.Nodes.Any(node => node.Id == CurrentNodeId)
                && ClearedNodeIds.All(id => map.Nodes.Any(node => node.Id == id));
        }
    }
}
