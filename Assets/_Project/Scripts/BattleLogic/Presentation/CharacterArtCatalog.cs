using System;
using System.Collections.Generic;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>Maps a character (a reference to its JSON file) to its sprite and fit settings. Characters without an entry (or with no sprite) are shown as the tinted placeholder square. The Character Editor fills it in; the reference follows the file when it is renamed, and lookups compare the file name (the id) ignoring case.</summary>
    [CreateAssetMenu(fileName = "CharacterArtCatalog", menuName = "DesertFighters/Character Art Catalog")]
    public sealed class CharacterArtCatalog : ScriptableObject
    {
        /// <summary>The standard unit height of a new catalog. The placeholder square is this tall.</summary>
        public const float DEFAULT_UNIT_HEIGHT = 1.5f;

        /// <summary>The art of one character.</summary>
        [Serializable]
        public sealed class Entry
        {
            [Tooltip("The character's JSON file. Its name (the character id) is how the entry is found.")]
            [SerializeField] private TextAsset character;
            [SerializeField] private Sprite sprite;
            [Tooltip("Scale the sprite so its height matches the catalog's unit height.")]
            [SerializeField] private bool autoFit = true;
            [Tooltip("Multiplies the fitted size (or the sprite's own size when auto fit is off).")]
            [SerializeField, Min(0.01f)] private float scale = 1f;
            [Tooltip("Nudges the sprite, in world units, from the bottom centre of the unit frame.")]
            [SerializeField] private Vector2 offset;

            public TextAsset Character => character;

            public Sprite Sprite => sprite;

            public bool AutoFit => autoFit;

            public float Scale => scale;

            public Vector2 Offset => offset;
        }

        [Header("Fit")]
        [Tooltip("The height every auto-fitted sprite is scaled to. Sprites should have their pivot at the bottom centre.")]
        [SerializeField, Min(0.1f)] private float unitHeight = DEFAULT_UNIT_HEIGHT;

        [Header("Characters")]
        [SerializeField] private List<Entry> entries = new List<Entry>();

        /// <summary>The standard height of a unit's art, in world units.</summary>
        public float UnitHeight => unitHeight;

        public IReadOnlyList<Entry> Entries => entries;

        /// <summary>Finds the entry for a character id, ignoring case, by the name of the referenced JSON file. Returns false when there is none.</summary>
        public bool TryGetEntry(string characterId, out Entry entry)
        {
            for (var i = 0; i < entries.Count; i++)
            {
                if (entries[i].Character != null && string.Equals(entries[i].Character.name, characterId, StringComparison.OrdinalIgnoreCase))
                {
                    entry = entries[i];
                    return true;
                }
            }

            entry = null;
            return false;
        }
    }
}
