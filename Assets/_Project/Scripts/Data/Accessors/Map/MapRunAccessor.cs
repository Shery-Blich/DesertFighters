using System;
using System.IO;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    /// <summary>Owns the map progress file (MapProgress.json), so MapRun stays data and nothing else touches the disk.</summary>
    public sealed class MapRunAccessor
    {
        private readonly string filePath;

        public MapRunAccessor(string filePath)
        {
            this.filePath = filePath;
        }

        public void Save(MapRun run)
        {
            File.WriteAllText(filePath, JsonConvert.SerializeObject(run, Formatting.Indented));
        }

        /// <summary>A missing, unreadable or incomplete (null parts) file is not an error: there is just no progress to resume.</summary>
        public bool TryLoad(out MapRun run)
        {
            try
            {
                run = JsonConvert.DeserializeObject<MapRun>(File.ReadAllText(filePath));
            }
            catch (Exception)
            {
                run = null;
            }

            if (run != null && (run.MapId == null || run.CurrentNodeId == null || run.ClearedNodeIds == null))
            {
                run = null;
            }

            return run != null;
        }

        public void Delete()
        {
            File.Delete(filePath);
        }
    }
}
