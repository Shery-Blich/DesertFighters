using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DesertFighters.Data;
using UnityEditor;

namespace DesertFighters.EditorTools
{
    /// <summary>The character JSON files on disk and everything the editor tool asks about them: listing, reading, checking a name, validating a draft among all files, and the file operations that must go through the AssetDatabase so .meta GUIDs survive.</summary>
    internal static class CharacterStore
    {
        public const string CHARACTERS_FOLDER = "Assets/_Project/Resources/Data/Characters";
        public const string CATALOG_PATH = "Assets/_Project/Art/CharacterArtCatalog.asset";
        public const string SCENE_PATH = "Assets/Scenes/GameplayScene.unity";

        private const double ID_CACHE_SECONDS = 1.0;
        private const string DRAFT_FILE_PLACEHOLDER = "(unnamed).json";
        private const string TEMP_RENAME = "__rename_temp__";

        /// <summary>Characters no file name may contain. Checked on top of Path.GetInvalidFileNameChars(), which on Mac and Linux only rejects '/' and the null character.</summary>
        private static readonly char[] WINDOWS_INVALID_NAME_CHARS = { '/', '\\', ':', '*', '?', '"', '<', '>', '|' };

        private static List<string> cachedIds;
        private static double cachedAt;

        public static string GetPath(string id)
        {
            return $"{CHARACTERS_FOLDER}/{id}.json";
        }

        /// <summary>Every character id (file name without extension), sorted ignoring case. Cached for a moment so drawers can ask on every repaint.</summary>
        public static IReadOnlyList<string> ListIds()
        {
            if (cachedIds == null || EditorApplication.timeSinceStartup - cachedAt > ID_CACHE_SECONDS)
            {
                cachedIds = Directory.Exists(CHARACTERS_FOLDER)
                    ? Directory.GetFiles(CHARACTERS_FOLDER, "*.json")
                        .Select(Path.GetFileNameWithoutExtension)
                        .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
                        .ToList()
                    : new List<string>();
                cachedAt = EditorApplication.timeSinceStartup;
            }

            return cachedIds;
        }

        public static void ForgetCachedIds()
        {
            cachedIds = null;
        }

        public static string ReadJson(string id)
        {
            return File.ReadAllText(GetPath(id));
        }

        /// <summary>Why the name cannot be a character's file name, or null when it can. originalId is the character's current name (null for a new one), which does not count as a duplicate of itself.</summary>
        public static string CheckName(string name, string originalId)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "The name must not be empty.";
            }

            if (string.Equals(name, TEMP_RENAME, StringComparison.OrdinalIgnoreCase))
            {
                return "That name is reserved for the tool. Choose another.";
            }

            if (name != name.Trim())
            {
                return "The name must not start or end with a space.";
            }

            if (name.EndsWith(".", StringComparison.Ordinal))
            {
                return "The name must not end with a dot.";
            }

            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.IndexOfAny(WINDOWS_INVALID_NAME_CHARS) >= 0)
            {
                return "The name must not contain any of / \\ : * ? \" < > |";
            }

            var duplicate = ListIds().FirstOrDefault(id => string.Equals(id, name, StringComparison.OrdinalIgnoreCase) && !string.Equals(id, originalId, StringComparison.Ordinal));
            return duplicate != null ? $"A character named '{duplicate}' already exists (names ignore upper/lower case)." : null;
        }

        /// <summary>Loads every file the way the game does, with the draft standing in for its own file (the original file when renaming). Returns the errors that belong to the draft's file and the errors of all other files separately. nameError is the result of CheckName for the same name and original id.</summary>
        public static (List<string> Draft, List<string> Others) Validate(string originalId, string name, string nameError, CharacterDefinition draft)
        {
            var draftFile = nameError == null ? $"{name}.json" : DRAFT_FILE_PLACEHOLDER;
            var sources = new List<(string Name, string Json)>();

            foreach (var id in ListIds().Where(id => !string.Equals(id, originalId, StringComparison.Ordinal)))
            {
                sources.Add(($"{id}.json", ReadJson(id)));
            }

            var draftJson = CharacterWriter.ToJson(draft);
            sources.Add((draftFile, draftJson));

            var errors = CharacterLoader.Load(sources).Errors;
            var prefix = draftFile + ":";

            return (errors.Where(error => error.StartsWith(prefix, StringComparison.Ordinal)).ToList(),
                    errors.Where(error => !error.StartsWith(prefix, StringComparison.Ordinal)).ToList());
        }

        /// <summary>Writes the JSON for a character. A new character becomes a new file. A changed name renames the file through the AssetDatabase first and writes the JSON to the renamed file last, so a failed rename touches nothing; a change of only upper/lower case goes through a temporary name (needed on Windows) and is undone if its second step fails. The caller has already run every check. Returns an error text, or null on success.</summary>
        public static string Save(string originalId, string name, string json)
        {
            ForgetCachedIds();

            if (originalId == null)
            {
                File.WriteAllText(GetPath(name), json);
                AssetDatabase.ImportAsset(GetPath(name));
                ForgetCachedIds();
                return null;
            }

            if (!string.Equals(originalId, name, StringComparison.Ordinal))
            {
                var error = Rename(originalId, name);

                if (error != null)
                {
                    return error;
                }
            }

            File.WriteAllText(GetPath(name), json);
            AssetDatabase.ImportAsset(GetPath(name));
            ForgetCachedIds();
            return null;
        }

        /// <summary>Renames a character file. Returns an error text, with the original file left in place, or null on success.</summary>
        private static string Rename(string originalId, string name)
        {
            var path = GetPath(originalId);

            if (!File.Exists(path))
            {
                return $"Could not rename: {path} no longer exists.";
            }

            if (string.Equals(originalId, name, StringComparison.OrdinalIgnoreCase))
            {
                var first = AssetDatabase.RenameAsset(path, TEMP_RENAME);

                if (!string.IsNullOrEmpty(first))
                {
                    return $"Could not rename the file: {first}";
                }

                var second = AssetDatabase.RenameAsset(GetPath(TEMP_RENAME), name);

                if (!string.IsNullOrEmpty(second))
                {
                    var undo = AssetDatabase.RenameAsset(GetPath(TEMP_RENAME), originalId);
                    return $"Could not rename the file: {second}" + (string.IsNullOrEmpty(undo) ? " The original file was restored." : $" It could not be restored from '{TEMP_RENAME}': {undo}");
                }

                return null;
            }

            if (File.Exists(GetPath(name)))
            {
                return $"Could not rename: {GetPath(name)} already exists.";
            }

            var error = AssetDatabase.RenameAsset(path, name);
            return string.IsNullOrEmpty(error) ? null : $"Could not rename the file: {error}";
        }

        public static bool Delete(string id)
        {
            var deleted = AssetDatabase.DeleteAsset(GetPath(id));
            ForgetCachedIds();
            return deleted;
        }

        /// <summary>A name for a new character that no file uses yet.</summary>
        public static string NewName()
        {
            const string BASE_NAME = "NewCharacter";

            if (CheckName(BASE_NAME, null) == null)
            {
                return BASE_NAME;
            }

            for (var i = 2; ; i++)
            {
                if (CheckName($"{BASE_NAME}{i}", null) == null)
                {
                    return $"{BASE_NAME}{i}";
                }
            }
        }
    }
}
