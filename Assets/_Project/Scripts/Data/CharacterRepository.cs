using System;
using System.Collections.Generic;

namespace DesertFighters.Data
{
    /// <summary>The loaded characters by id (case-insensitive), plus any errors found while loading. When there are errors the repository is empty, so no battle can run on partly invalid data.</summary>
    public sealed class CharacterRepository
    {
        private readonly Dictionary<string, CharacterDefinition> byId = new Dictionary<string, CharacterDefinition>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> ids = new List<string>();

        /// <summary>Everything wrong with the character files, each message naming its file.</summary>
        public IReadOnlyList<string> Errors { get; }

        public bool IsValid => Errors.Count == 0;

        /// <summary>Every character id in load order.</summary>
        public IReadOnlyList<string> Ids => ids;

        internal CharacterRepository(IEnumerable<CharacterDefinition> characters, IReadOnlyList<string> errors)
        {
            Errors = errors;

            foreach (var character in characters)
            {
                byId[character.Id] = character;
                ids.Add(character.Id);
            }
        }

        /// <summary>True when a character with this id exists.</summary>
        public bool Contains(string id)
        {
            return id != null && byId.ContainsKey(id);
        }

        /// <summary>Returns the character with this id. The id must exist.</summary>
        public CharacterDefinition Get(string id)
        {
            return byId[id];
        }
    }
}
