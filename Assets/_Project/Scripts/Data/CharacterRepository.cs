using System;
using System.Collections.Generic;

namespace DesertFighters.Data
{
    public sealed class CharacterRepository
    {
        private readonly Dictionary<string, CharacterDefinition> byId = new Dictionary<string, CharacterDefinition>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> ids = new List<string>();

        public IReadOnlyList<string> Errors { get; }

        public bool IsValid => Errors.Count == 0;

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

        public bool Contains(string id)
        {
            return id != null && byId.ContainsKey(id);
        }

        public CharacterDefinition Get(string id)
        {
            return byId[id];
        }
    }
}
