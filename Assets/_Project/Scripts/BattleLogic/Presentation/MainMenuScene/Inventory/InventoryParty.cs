using System.Collections.Generic;
using DesertFighters.Data;
using UnityEngine;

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

        public string IdAt(int position)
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
            var id = ids[position];
            var definition = DefinitionAt(position);
            var sprite = artCatalog != null && artCatalog.TryGetEntry(id, out var entry) ? entry.Sprite : null;
            return new CharacterInfo(definition != null ? definition.DisplayName : id, definition != null ? definition.Hp : 0, definition != null ? definition.Atk : 0, sprite);
        }

        public readonly struct CharacterInfo
        {
            public CharacterInfo(string displayName, int hp, int atk, Sprite sprite)
            {
                DisplayName = displayName;
                Hp = hp;
                Atk = atk;
                Sprite = sprite;
            }

            public string DisplayName { get; }

            public int Hp { get; }

            public int Atk { get; }

            public Sprite Sprite { get; }
        }
    }
}
