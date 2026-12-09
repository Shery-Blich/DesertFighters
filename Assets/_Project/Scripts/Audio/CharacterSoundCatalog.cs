using System;
using System.Collections.Generic;
using UnityEngine;

namespace DesertFighters.Audio
{
    [CreateAssetMenu(fileName = "CharacterSoundCatalog", menuName = "DesertFighters/Character Sound Catalog")]
    public sealed class CharacterSoundCatalog : ScriptableObject
    {
        public const float DEFAULT_VOLUME = 1f;
        public const float MAX_VOLUME = 2f;

        [Serializable]
        public sealed class Sound
        {
            [field: SerializeField]
            public AudioClip Clip { get; private set; }

            [field: Tooltip("Small adjustments only; the main levelling is done on the clip itself.")]
            [field: SerializeField, Range(0f, MAX_VOLUME)]
            public float Volume { get; private set; } = DEFAULT_VOLUME;
        }

        [Serializable]
        public sealed class Entry
        {
            [field: Tooltip("The character's JSON file. Its name (the character id) is how the entry is found.")]
            [field: SerializeField]
            public TextAsset Character { get; private set; }

            [field: Tooltip("Plays when the character is dropped into a lineup slot.")]
            [field: SerializeField]
            public Sound EntrySound { get; private set; } = new Sound();

            [field: Tooltip("Plays when the character dies in a battle.")]
            [field: SerializeField]
            public Sound DeathSound { get; private set; } = new Sound();

            public Sound Get(CharacterVoice voice)
            {
                return voice == CharacterVoice.Entry ? EntrySound : DeathSound;
            }
        }

        [field: SerializeField]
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

        /// <summary>A missing entry or clip finds nothing: not every character has sounds yet.</summary>
        public bool TryGetSound(string characterId, CharacterVoice voice, out Sound sound)
        {
            if (TryGetEntry(characterId, out var entry) && entry.Get(voice).Clip != null)
            {
                sound = entry.Get(voice);
                return true;
            }

            sound = null;
            return false;
        }
    }
}
