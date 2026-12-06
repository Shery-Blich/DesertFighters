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

            return map.AreLinked(CurrentNodeId, nodeId) && CanReachEnd(map, nodeId) ? MapNodeState.Available : MapNodeState.Locked;
        }

        /// <summary>True when the node is an end or links on through unvisited nodes to one. End nodes are terminal.</summary>
        private bool CanReachEnd(MapDefinition map, string startId)
        {
            var start = map.Nodes.Find(node => node != null && node.Id == startId);

            if (start == null)
            {
                return false;
            }

            if (IsEnd(start))
            {
                return true;
            }

            var seen = new HashSet<string> { startId };
            var queue = new Queue<string>();
            queue.Enqueue(startId);

            while (queue.Count > 0)
            {
                foreach (var linkedId in map.GetLinkedIds(queue.Dequeue()))
                {
                    if (linkedId == CurrentNodeId || ClearedNodeIds.Contains(linkedId) || !seen.Add(linkedId))
                    {
                        continue;
                    }

                    var linked = map.Nodes.Find(node => node != null && node.Id == linkedId);

                    if (linked == null)
                    {
                        continue;
                    }

                    if (IsEnd(linked))
                    {
                        return true;
                    }

                    queue.Enqueue(linkedId);
                }
            }

            return false;
        }

        private static bool IsEnd(MapNodeDefinition node)
        {
            return node.Type == MapNodeType.Boss || node.Type == MapNodeType.Extraction;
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
