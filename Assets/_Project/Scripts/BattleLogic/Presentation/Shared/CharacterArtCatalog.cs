using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace DesertFighters.Presentation
{
    [CreateAssetMenu(fileName = "CharacterArtCatalog", menuName = "DesertFighters/Character Art Catalog")]
    public sealed class CharacterArtCatalog : ScriptableObject
    {
        public const float DEFAULT_UNIT_HEIGHT = 1.5f;

        [Serializable]
        public sealed class Entry
        {
            [field: Tooltip("The character's JSON file. Its name (the character id) is how the entry is found.")]
            [field: SerializeField, FormerlySerializedAs("character")]
            public TextAsset Character { get; private set; }

            [field: SerializeField, FormerlySerializedAs("sprite")]
            public Sprite Sprite { get; private set; }

            [field: Tooltip("Scale the sprite so its height matches the catalog's unit height.")]
            [field: SerializeField, FormerlySerializedAs("autoFit")]
            public bool AutoFit { get; private set; } = true;

            [field: Tooltip("Multiplies the fitted size (or the sprite's own size when auto fit is off).")]
            [field: SerializeField, Min(0.01f), FormerlySerializedAs("scale")]
            public float Scale { get; private set; } = 1f;

            [field: Tooltip("Nudges the sprite, in world units, from the bottom centre of the unit frame.")]
            [field: SerializeField, FormerlySerializedAs("offset")]
            public Vector2 Offset { get; private set; }
        }

        [field: Header("Fit")]
        [field: Tooltip("The height every auto-fitted sprite is scaled to. Sprites should have their pivot at the bottom centre.")]
        [field: SerializeField, Min(0.1f), FormerlySerializedAs("unitHeight")]
        public float UnitHeight { get; private set; } = DEFAULT_UNIT_HEIGHT;

        [field: Header("Characters")]
        [field: SerializeField, FormerlySerializedAs("entries")]
        public List<Entry> Entries { get; private set; } = new List<Entry>();

        /// <summary>Matches the name of the referenced JSON file, ignoring case.</summary>
        public bool TryGetEntry(string characterId, out Entry entry)
        {
            for (var i = 0; i < Entries.Count; i++)
            {
                if (Entries[i].Character != null && string.Equals(Entries[i].Character.name, characterId, StringComparison.OrdinalIgnoreCase))
                {
                    entry = Entries[i];
                    return true;
                }
            }

            entry = null;
            return false;
        }

        /// <summary>Like TryGetEntry, but a missing catalog (no art wanted) finds nothing.</summary>
        public static bool TryFind(CharacterArtCatalog catalog, string characterId, out Entry entry)
        {
            if (catalog == null)
            {
                entry = null;
                return false;
            }

            return catalog.TryGetEntry(characterId, out entry);
        }
    }
}
