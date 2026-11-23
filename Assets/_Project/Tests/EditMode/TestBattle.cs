using System.Collections.Generic;
using System.IO;
using System.Linq;
using DesertFighters.Data;
using DesertFighters.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace DesertFighters.Tests
{
    /// <summary>JSON builders and a battle runner so tests define characters the same way stakeholders do.</summary>
    internal static class TestBattle
    {
        /// <summary>The team limit most tests run with.</summary>
        public const int DEFAULT_TEAM_CAPACITY = 3;

        /// <summary>A character file: named after the id, like the files the game ships.</summary>
        public static (string Name, string Json) Character(string id, int hp, int atk, params string[] abilities)
        {
            return ($"{id}.json", $"{{ \"displayName\": \"{id}\", \"hp\": {hp}, \"atk\": {atk}, \"abilities\": [{string.Join(",", abilities)}] }}");
        }

        public static string Ability(string trigger, string targetType, string effectJson)
        {
            return $"{{ \"trigger\": \"{trigger}\", \"target\": {{ \"type\": \"{targetType}\" }}, \"effect\": {effectJson} }}";
        }

        public static string DamageEffect(int hp, int atk = 0)
        {
            return $"{{ \"type\": \"Damage\", \"hp\": {hp}, \"atk\": {atk} }}";
        }

        public static string BuffEffect(int hp, int atk = 0)
        {
            return $"{{ \"type\": \"Buff\", \"hp\": {hp}, \"atk\": {atk} }}";
        }

        public static string HealEffect(int hp)
        {
            return $"{{ \"type\": \"Heal\", \"hp\": {hp} }}";
        }

        public static string PushEffect(string position)
        {
            return $"{{ \"type\": \"Push\", \"position\": \"{position}\" }}";
        }

        /// <summary>Loads character files the way the game does.</summary>
        public static CharacterRepository Load(params (string Name, string Json)[] files)
        {
            return CharacterLoader.Load(files);
        }

        /// <summary>Loads raw JSON texts named file0.json, file1.json and so on (ids file0, file1...).</summary>
        public static CharacterRepository Load(params string[] json)
        {
            return CharacterLoader.Load(json.Select((text, i) => ($"file{i}.json", text)));
        }

        /// <summary>Loads the character files and fails the test when they are not valid.</summary>
        public static CharacterRepository Repository(params (string Name, string Json)[] files)
        {
            var repository = Load(files);
            Assert.IsTrue(repository.IsValid, string.Join("\n", repository.Errors));
            return repository;
        }

        /// <summary>Loads raw JSON texts and fails the test when they are not valid.</summary>
        public static CharacterRepository Repository(params string[] characterJson)
        {
            var repository = Load(characterJson);
            Assert.IsTrue(repository.IsValid, string.Join("\n", repository.Errors));
            return repository;
        }

        /// <summary>Loads the character files that ship with the game.</summary>
        public static CharacterRepository ShippedRepository()
        {
            var folder = Path.Combine(Application.dataPath, "_Project/Resources/Data/Characters");
            var sources = Directory.GetFiles(folder, "*.json")
                .OrderBy(path => path)
                .Select(path => (Path.GetFileName(path), File.ReadAllText(path)));

            return CharacterLoader.Load(sources);
        }

        public static BattleScript Run(CharacterRepository repository, string[] playerTeam, string[] enemyTeam, int teamCapacity = DEFAULT_TEAM_CAPACITY)
        {
            return BattleSimulator.Run(repository, playerTeam, enemyTeam, teamCapacity, teamCapacity);
        }

        public static List<T> Commands<T>(BattleScript script) where T : BattleCommand
        {
            return script.Commands.OfType<T>().ToList();
        }

        public static string Dump(BattleScript script)
        {
            return string.Join("\n", script.Commands.Select(command => command.ToString()));
        }
    }
}
