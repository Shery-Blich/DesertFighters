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
            return GetState(nodeId, GetAvailableNodeIds(map));
        }

        public MapNodeState GetState(string nodeId, HashSet<string> availableNodeIds)
        {
            if (nodeId == CurrentNodeId)
            {
                return MapNodeState.Current;
            }

            if (ClearedNodeIds.Contains(nodeId))
            {
                return MapNodeState.Cleared;
            }

            return availableNodeIds.Contains(nodeId) ? MapNodeState.Available : MapNodeState.Locked;
        }

        /// <summary>The unvisited nodes linked to the current one that are an end or link on through unvisited nodes to one. End nodes are terminal.</summary>
        public HashSet<string> GetAvailableNodeIds(MapDefinition map)
        {
            var linksById = BuildLinks(map);
            var nodesById = new Dictionary<string, MapNodeDefinition>();

            foreach (var node in map.Nodes)
            {
                if (node != null && !nodesById.ContainsKey(node.Id))
                {
                    nodesById.Add(node.Id, node);
                }
            }

            var available = new HashSet<string>();

            if (!linksById.TryGetValue(CurrentNodeId, out var neighbourIds))
            {
                return available;
            }

            foreach (var neighbourId in neighbourIds)
            {
                if (!IsVisited(neighbourId) && CanReachEnd(neighbourId, linksById, nodesById))
                {
                    available.Add(neighbourId);
                }
            }

            return available;
        }

        private bool IsVisited(string nodeId)
        {
            return nodeId == CurrentNodeId || ClearedNodeIds.Contains(nodeId);
        }

        private static Dictionary<string, List<string>> BuildLinks(MapDefinition map)
        {
            var links = new Dictionary<string, List<string>>();

            foreach (var node in map.Nodes)
            {
                if (node == null)
                {
                    continue;
                }

                foreach (var nextId in node.NextNodeIds)
                {
                    if (nextId == null)
                    {
                        continue;
                    }

                    AddLink(links, node.Id, nextId);
                    AddLink(links, nextId, node.Id);
                }
            }

            return links;
        }

        private static void AddLink(Dictionary<string, List<string>> links, string fromId, string toId)
        {
            if (!links.TryGetValue(fromId, out var ids))
            {
                ids = new List<string>();
                links.Add(fromId, ids);
            }

            if (!ids.Contains(toId))
            {
                ids.Add(toId);
            }
        }

        private bool CanReachEnd(string startId, Dictionary<string, List<string>> linksById, Dictionary<string, MapNodeDefinition> nodesById)
        {
            if (!nodesById.TryGetValue(startId, out var start))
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
                if (!linksById.TryGetValue(queue.Dequeue(), out var linkedIds))
                {
                    continue;
                }

                foreach (var linkedId in linkedIds)
                {
                    if (IsVisited(linkedId) || !seen.Add(linkedId))
                    {
                        continue;
                    }

                    if (!nodesById.TryGetValue(linkedId, out var linked))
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
