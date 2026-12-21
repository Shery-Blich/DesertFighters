using System;
using System.Reflection;
using DesertFighters.Audio;
using UnityEditor;
using UnityEngine;

namespace DesertFighters.EditorTools
{
    internal sealed class SoundPart
    {
        public AudioClip Clip { get; set; }

        public float Volume { get; set; } = CharacterSoundCatalog.DEFAULT_VOLUME;

        public bool SameAs(SoundPart other)
        {
            return Clip == other.Clip && Mathf.Approximately(Volume, other.Volume);
        }
    }

    internal sealed class SoundDraft
    {
        public SoundPart Entry { get; private set; } = new SoundPart();

        public SoundPart Death { get; private set; } = new SoundPart();

        public SoundDraft Clone()
        {
            return new SoundDraft
            {
                Entry = new SoundPart { Clip = Entry.Clip, Volume = Entry.Volume },
                Death = new SoundPart { Clip = Death.Clip, Volume = Death.Volume }
            };
        }

        public bool SameAs(SoundDraft other)
        {
            return Entry.SameAs(other.Entry) && Death.SameAs(other.Death);
        }
    }

    internal static class CharacterSoundStore
    {
        public const string CATALOG_PATH = "Assets/_Project/Audio/CharacterSoundCatalog.asset";

        private const string ENTRIES = "<Entries>k__BackingField";
        private const string CHARACTER = "<Character>k__BackingField";
        private const string ENTRY_SOUND = "<EntrySound>k__BackingField";
        private const string DEATH_SOUND = "<DeathSound>k__BackingField";
        private const string CLIP = "<Clip>k__BackingField";
        private const string VOLUME = "<Volume>k__BackingField";

        public static CharacterSoundCatalog Load()
        {
            return AssetDatabase.LoadAssetAtPath<CharacterSoundCatalog>(CATALOG_PATH);
        }

        public static SoundDraft Get(string id)
        {
            var catalog = Load();
            var draft = new SoundDraft();

            if (id == null || catalog == null || !catalog.TryGetEntry(id, out var entry))
            {
                return draft;
            }

            draft.Entry.Clip = entry.EntrySound.Clip;
            draft.Entry.Volume = entry.EntrySound.Volume;
            draft.Death.Clip = entry.DeathSound.Clip;
            draft.Death.Volume = entry.DeathSound.Volume;
            return draft;
        }

        /// <summary>The character's JSON asset must already be imported.</summary>
        public static void Set(string id, SoundDraft sound)
        {
            if (sound.Entry.Clip == null && sound.Death.Clip == null)
            {
                Remove(id);
                return;
            }

            var catalog = LoadOrCreate();
            var serialized = new SerializedObject(catalog);
            var entry = FindEntry(serialized, id) ?? AddEntry(serialized);
            entry.FindPropertyRelative(CHARACTER).objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(CharacterStore.GetPath(id));
            WritePart(entry.FindPropertyRelative(ENTRY_SOUND), sound.Entry);
            WritePart(entry.FindPropertyRelative(DEATH_SOUND), sound.Death);
            Apply(serialized, catalog);
        }

        /// <summary>Call it before the JSON file is deleted, while the reference can still be matched by name.</summary>
        public static void Remove(string id)
        {
            var catalog = Load();

            if (catalog == null)
            {
                return;
            }

            var serialized = new SerializedObject(catalog);
            var entries = serialized.FindProperty(ENTRIES);

            for (var i = entries.arraySize - 1; i >= 0; i--)
            {
                if (Matches(entries.GetArrayElementAtIndex(i), id))
                {
                    entries.DeleteArrayElementAtIndex(i);
                }
            }

            Apply(serialized, catalog);
        }

        /// <summary>Plays the clip at the volume in the editor, without Play Mode. The preview takes no volume, so the volume is applied to a scaled copy.</summary>
        public static void Preview(SoundPart part)
        {
            if (part.Clip == null)
            {
                return;
            }

            var utility = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
            var stop = utility?.GetMethod("StopAllPreviewClips", BindingFlags.Static | BindingFlags.Public);
            var play = utility?.GetMethod("PlayPreviewClip", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);

            if (play == null)
            {
                Debug.LogWarning("The editor sound preview is not available in this Unity version.");
                return;
            }

            stop?.Invoke(null, null);
            var scaled = CreateScaledCopy(part.Clip, part.Volume);
            play.Invoke(null, new object[] { scaled, 0, false });
        }

        private static AudioClip CreateScaledCopy(AudioClip clip, float volume)
        {
            var samples = new float[clip.samples * clip.channels];

            if (!clip.GetData(samples, 0))
            {
                return clip;
            }

            for (var i = 0; i < samples.Length; i++)
            {
                samples[i] = Mathf.Clamp(samples[i] * volume, -1f, 1f);
            }

            var copy = AudioClip.Create("Preview", clip.samples, clip.channels, clip.frequency, false);
            copy.hideFlags = HideFlags.HideAndDontSave;
            copy.SetData(samples, 0);
            return copy;
        }

        private static void WritePart(SerializedProperty sound, SoundPart part)
        {
            sound.FindPropertyRelative(CLIP).objectReferenceValue = part.Clip;
            sound.FindPropertyRelative(VOLUME).floatValue = part.Volume;
        }

        private static CharacterSoundCatalog LoadOrCreate()
        {
            var catalog = Load();

            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<CharacterSoundCatalog>();
                AssetDatabase.CreateAsset(catalog, CATALOG_PATH);
            }

            return catalog;
        }

        private static SerializedProperty FindEntry(SerializedObject serialized, string id)
        {
            var entries = serialized.FindProperty(ENTRIES);

            for (var i = 0; i < entries.arraySize; i++)
            {
                if (Matches(entries.GetArrayElementAtIndex(i), id))
                {
                    return entries.GetArrayElementAtIndex(i);
                }
            }

            return null;
        }

        private static SerializedProperty AddEntry(SerializedObject serialized)
        {
            var entries = serialized.FindProperty(ENTRIES);
            entries.arraySize++;
            return entries.GetArrayElementAtIndex(entries.arraySize - 1);
        }

        private static bool Matches(SerializedProperty entry, string id)
        {
            var character = entry.FindPropertyRelative(CHARACTER).objectReferenceValue;
            return character != null && string.Equals(character.name, id, StringComparison.OrdinalIgnoreCase);
        }

        private static void Apply(SerializedObject serialized, CharacterSoundCatalog catalog)
        {
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
        }
    }
}
