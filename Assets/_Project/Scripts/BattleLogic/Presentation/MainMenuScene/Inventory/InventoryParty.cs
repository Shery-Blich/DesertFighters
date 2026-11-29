using System.Collections.Generic;
using DesertFighters.Data;

namespace DesertFighters.Presentation
{
    /// <summary>The owned characters the inventory shows, by party position (lineup, then bench), and how each one looks. The parts of the screen share one instance.</summary>
    public sealed class InventoryParty
    {
        private readonly CharacterArtCatalog artCatalog;
        private readonly List<string> ids = new List<string>();
        private CharacterRepository repository;

        public InventoryParty(CharacterArtCatalog artCatalog)
        {
            this.artCatalog = artCatalog;
        }

        public int Count => ids.Count;

        public void Load(IReadOnlyList<string> partyIds, CharacterRepository characters)
        {
            ids.Clear();
            ids.AddRange(partyIds);
            repository = characters;
        }

        public string GetCharacterIdAt(int position)
        {
            return ids[position];
        }

        /// <summary>The character's definition, or null when its file is unknown.</summary>
        public CharacterDefinition DefinitionAt(int position)
        {
            var id = ids[position];
            return repository.Contains(id) ? repository.Get(id) : null;
        }

        public CharacterInfo Describe(int position)
        {
            return CharacterInfo.From(ids[position], repository, artCatalog);
        }
    }
}
