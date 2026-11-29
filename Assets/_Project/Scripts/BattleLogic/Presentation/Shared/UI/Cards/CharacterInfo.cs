using DesertFighters.Data;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>What a card or slot shows of a character: name, stats and sprite. An id the character files do not know shows the id itself with zero stats.</summary>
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

        /// <summary>The catalog may be null (no art wanted).</summary>
        public static CharacterInfo From(string id, CharacterRepository repository, CharacterArtCatalog artCatalog)
        {
            var definition = repository.Contains(id) ? repository.Get(id) : null;
            var sprite = CharacterArtCatalog.TryFind(artCatalog, id, out var entry) ? entry.Sprite : null;
            return new CharacterInfo(definition != null ? definition.DisplayName : id, definition != null ? definition.Hp : 0, definition != null ? definition.Atk : 0, sprite);
        }
    }
}
