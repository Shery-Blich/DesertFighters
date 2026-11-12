using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    /// <summary>Where the player stands on the map, plus the lineup and bench to resume with. This is also the saved file.</summary>
    public sealed class MapRun
    {
        [JsonProperty("currentNodeId")]
        public string CurrentNodeId { get; private set; }

        [JsonProperty("clearedNodeIds")]
        public List<string> ClearedNodeIds { get; private set; } = new List<string>();

        [JsonProperty("lineup")]
        public List<string> Lineup { get; private set; } = new List<string>();

        [JsonProperty("bench")]
        public List<string> Bench { get; private set; } = new List<string>();

        /// <summary>The map must have exactly one Start node (see MapValidator).</summary>
        public static MapRun Start(MapDefinition map)
        {
            var startId = map.Nodes.First(node => node.Type == MapNodeType.Start).Id;
            var run = new MapRun { CurrentNodeId = startId };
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

        public void Capture(Expedition expedition)
        {
            Lineup = expedition.Lineup.Select(unit => unit.CharacterId).ToList();
            Bench = expedition.Roster.Bench.Select(unit => unit.CharacterId).ToList();
        }

        /// <summary>False when a saved run names a node the map does not have.</summary>
        public bool Matches(MapDefinition map)
        {
            return map.Nodes.Any(node => node.Id == CurrentNodeId)
                && ClearedNodeIds.All(id => map.Nodes.Any(node => node.Id == id));
        }

        public void Save(string filePath)
        {
            File.WriteAllText(filePath, JsonConvert.SerializeObject(this, Formatting.Indented));
        }

        /// <summary>A missing, unreadable or incomplete (null parts) file is not an error: there is just no run to resume.</summary>
        public static bool TryLoad(string filePath, out MapRun run)
        {
            try
            {
                run = JsonConvert.DeserializeObject<MapRun>(File.ReadAllText(filePath));
            }
            catch (Exception)
            {
                run = null;
            }

            if (run != null && (run.CurrentNodeId == null || run.ClearedNodeIds == null || run.Lineup == null || run.Bench == null))
            {
                run = null;
            }

            return run != null;
        }

        public static void Delete(string filePath)
        {
            File.Delete(filePath);
        }
    }
}
