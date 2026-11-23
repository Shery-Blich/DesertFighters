using System;
using System.IO;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    /// <summary>Owns the expedition party file (Expedition.json), so ExpeditionSave stays data and nothing else touches the disk.</summary>
    public sealed class ExpeditionSaveAccessor
    {
        private readonly string filePath;

        public ExpeditionSaveAccessor(string filePath)
        {
            this.filePath = filePath;
        }

        public void Save(ExpeditionSave expedition)
        {
            File.WriteAllText(filePath, JsonConvert.SerializeObject(expedition, Formatting.Indented));
        }

        /// <summary>A missing, unreadable or incomplete (null parts) file is not an error: there is just no expedition to resume.</summary>
        public bool TryLoad(out ExpeditionSave expedition)
        {
            try
            {
                expedition = JsonConvert.DeserializeObject<ExpeditionSave>(File.ReadAllText(filePath));
            }
            catch (Exception)
            {
                expedition = null;
            }

            if (expedition != null && (expedition.Departed == null || expedition.Lineup == null || expedition.Bench == null))
            {
                expedition = null;
            }

            return expedition != null;
        }

        public void Delete()
        {
            File.Delete(filePath);
        }
    }
}
