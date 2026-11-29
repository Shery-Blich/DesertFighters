using System.Collections.Generic;
using DesertFighters.Data;

namespace DesertFighters.Presentation
{
    /// <summary>The owned characters the inventory shows, by owned character index (lineup, then bench), and how each one looks. The parts of the screen share one instance.</summary>
    public sealed class InventoryOwnedCharacters
    {
        private readonly CharacterArtCatalog artCatalog;
        private readonly List<string> ids = new List<string>();
        private CharacterRepository repository;

        public InventoryOwnedCharacters(CharacterArtCatalog artCatalog)
        {
            this.artCatalog = artCatalog;
        }

        public int Count => ids.Count;

        public void LoadOwnedCharacters(IReadOnlyList<string> ownedCharacterIds, CharacterRepository characters)
        {
            ids.Clear();
            ids.AddRange(ownedCharacterIds);
            repository = characters;
        }

        public string GetCharacterIdAt(int ownedCharacterIndex)
        {
            return ids[ownedCharacterIndex];
        }

        /// <summary>The character's definition, or null when its file is unknown.</summary>
        public CharacterDefinition GetDefinition(int ownedCharacterIndex)
        {
            var id = ids[ownedCharacterIndex];
            return repository.Contains(id) ? repository.Get(id) : null;
        }

        public CharacterCardInfo GetCardInfo(int ownedCharacterIndex)
        {
            return CharacterCardInfo.CreateFromCharacterId(ids[ownedCharacterIndex], repository, artCatalog);
        }
    }
}
