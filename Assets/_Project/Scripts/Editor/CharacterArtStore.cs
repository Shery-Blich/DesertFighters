using System;
using System.Linq;
using DesertFighters.Presentation;
using UnityEditor;
using UnityEngine;

namespace DesertFighters.EditorTools
{
    internal sealed class ArtDraft
    {
        public Sprite Sprite { get; set; }

        public bool AutoFit { get; set; } = true;

        public float Scale { get; set; } = 1f;

        public Vector2 Offset { get; set; }

        public ArtDraft Clone()
        {
            return (ArtDraft)MemberwiseClone();
        }

        public bool SameAs(ArtDraft other)
        {
            return Sprite == other.Sprite && AutoFit == other.AutoFit && Mathf.Approximately(Scale, other.Scale) && Offset == other.Offset;
        }
    }

    internal static class CharacterArtStore
    {
        private const string ENTRIES = "<Entries>k__BackingField";
        private const string CHARACTER = "<Character>k__BackingField";
        private const string SPRITE = "<Sprite>k__BackingField";
        private const string AUTO_FIT = "<AutoFit>k__BackingField";
        private const string SCALE = "<Scale>k__BackingField";
        private const string OFFSET = "<Offset>k__BackingField";

        public static CharacterArtCatalog Load()
        {
            return AssetDatabase.LoadAssetAtPath<CharacterArtCatalog>(CharacterStore.CATALOG_PATH);
        }

        public static float UnitHeight()
        {
            var catalog = Load();
            return catalog != null ? catalog.UnitHeight : CharacterArtCatalog.DEFAULT_UNIT_HEIGHT;
        }

        public static ArtDraft Get(string id)
        {
            var catalog = Load();

            if (id == null || catalog == null || !catalog.TryGetEntry(id, out var entry))
            {
                return new ArtDraft();
            }

            return new ArtDraft { Sprite = entry.Sprite, AutoFit = entry.AutoFit, Scale = entry.Scale, Offset = entry.Offset };
        }

        /// <summary>The character's JSON asset must already be imported.</summary>
        public static void Set(string id, ArtDraft art)
        {
            if (art.Sprite == null)
            {
                Remove(id);
                return;
            }

            var catalog = LoadOrCreate();
            var serialized = new SerializedObject(catalog);
            var entry = FindEntry(serialized, id) ?? AddEntry(serialized);
            entry.FindPropertyRelative(CHARACTER).objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(CharacterStore.GetPath(id));
            entry.FindPropertyRelative(SPRITE).objectReferenceValue = art.Sprite;
            entry.FindPropertyRelative(AUTO_FIT).boolValue = art.AutoFit;
            entry.FindPropertyRelative(SCALE).floatValue = art.Scale;
            entry.FindPropertyRelative(OFFSET).vector2Value = art.Offset;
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

        public static int CountMissingReferences()
        {
            var catalog = Load();
            return catalog == null ? 0 : catalog.Entries.Count(entry => entry.Character == null);
        }

        private static CharacterArtCatalog LoadOrCreate()
        {
            var catalog = Load();

            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<CharacterArtCatalog>();
                AssetDatabase.CreateAsset(catalog, CharacterStore.CATALOG_PATH);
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

        private static void Apply(SerializedObject serialized, CharacterArtCatalog catalog)
        {
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
        }
    }
}
