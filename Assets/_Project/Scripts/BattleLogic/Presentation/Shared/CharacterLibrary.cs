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

        /// <summary>Sorted by name so error output is stable.</summary>
        public static CharacterRepository Load()
        {
            var sources = Resources.LoadAll<TextAsset>(RESOURCES_PATH)
                .OrderBy(asset => asset.name, StringComparer.Ordinal)
                .Select(asset => ($"{asset.name}.json", asset.text));

            return CharacterLoader.Load(sources);
        }
    }
}
