using System;
using System.Linq;
using DesertFighters.Data;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>Loads every character file from Resources. Both scenes use it: battles and the run manager to play, the inventory to show names, stats and abilities.</summary>
    public static class CharacterLibrary
    {
        public const string RESOURCES_PATH = "Data/Characters";

        /// <summary>Sorted by name so error output is stable. A missing or broken character set is logged as an error and gives an empty repository, so callers can fall back.</summary>
        public static CharacterRepository LoadAllCharacters()
        {
            var assets = Resources.LoadAll<TextAsset>(RESOURCES_PATH);

            if (assets.Length == 0)
            {
                Debug.LogError($"No character files found in Resources/{RESOURCES_PATH}.");
            }

            var sources = assets
                .OrderBy(asset => asset.name, StringComparer.Ordinal)
                .Select(asset => ($"{asset.name}.json", asset.text));

            var repository = CharacterLoader.Load(sources);

            if (!repository.IsValid)
            {
                Debug.LogError("Character files failed to load:\n" + string.Join("\n", repository.Errors));
            }

            return repository;
        }
    }
}
