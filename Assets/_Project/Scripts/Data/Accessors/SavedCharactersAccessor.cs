using System;
using System.IO;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    /// <summary>Owns the characters file (Characters.json), so SavedCharacters stays data and nothing else touches the disk.</summary>
    public sealed class SavedCharactersAccessor
    {
        private readonly string filePath;

        public SavedCharactersAccessor(string filePath)
        {
            this.filePath = filePath;
        }

        public void Save(SavedCharacters characters)
        {
            File.WriteAllText(filePath, JsonConvert.SerializeObject(characters, Formatting.Indented));
        }

        /// <summary>A missing, unreadable or incomplete (null parts) file is not an error: there are just no saved characters.</summary>
        public bool TryLoad(out SavedCharacters characters)
        {
            try
            {
                characters = JsonConvert.DeserializeObject<SavedCharacters>(File.ReadAllText(filePath));
            }
            catch (Exception)
            {
                characters = null;
            }

            if (characters != null && (characters.Lineup == null || characters.Bench == null))
            {
                characters = null;
            }

            return characters != null;
        }

        public void Delete()
        {
            File.Delete(filePath);
        }
    }
}
