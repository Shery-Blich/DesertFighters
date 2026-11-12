using System.Collections.Generic;
using System.IO;
using DesertFighters.Data;
using DesertFighters.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace DesertFighters.Tests
{
    public class MapDataTests
    {
        private static CharacterRepository CreateTestRepository()
        {
            return TestBattle.Repository(
                TestBattle.Character("bee", 4, 2),
                TestBattle.Character("karakal", 6, 3),
                TestBattle.Character("ant", 3, 1));
        }

        private static MapDefinition CreateValidMap()
        {
            return new MapDefinition
            {
                Id = "desert_trail",
                DisplayName = "Desert Trail",
                Nodes = new List<MapNodeDefinition>
                {
                    new MapNodeDefinition { Id = "start", Type = MapNodeType.Start, NextNodeIds = new List<string> { "battle_1" } },
                    new MapNodeDefinition { Id = "battle_1", Type = MapNodeType.Battle, EnemyLineup = new List<string> { "bee" }, NextNodeIds = new List<string> { "boss_1" } },
                    new MapNodeDefinition { Id = "boss_1", Type = MapNodeType.Boss, EnemyLineup = new List<string> { "karakal", "bee" } }
                }
            };
        }

        private static List<string> Validate(MapDefinition map)
        {
            var errors = new List<string>();
            MapValidator.Validate(map, CreateTestRepository(), TestBattle.DEFAULT_TEAM_CAPACITY, errors);
            return errors;
        }

        private static void AssertReported(MapDefinition map, string message)
        {
            var errors = Validate(map);
            CollectionAssert.Contains(errors, message, string.Join("\n", errors));
        }

        [Test]
        public void ValidMap_HasNoErrors()
        {
            var errors = Validate(CreateValidMap());

            Assert.AreEqual(0, errors.Count, string.Join("\n", errors));
        }

        [Test]
        public void MissingId_IsReported()
        {
            var map = CreateValidMap();
            map.Id = null;

            AssertReported(map, "'id' must not be empty.");
        }

        [Test]
        public void MissingDisplayName_IsReported()
        {
            var map = CreateValidMap();
            map.DisplayName = " ";

            AssertReported(map, "'displayName' must not be empty.");
        }

        [Test]
        public void EmptyNodes_IsReported()
        {
            var map = CreateValidMap();
            map.Nodes.Clear();

            AssertReported(map, "'nodes' must not be empty.");
        }

        [Test]
        public void MissingNodeId_IsReported()
        {
            var map = CreateValidMap();
            map.Nodes[1].Id = "";

            AssertReported(map, "nodes[1].id: 'id' must not be empty.");
        }

        [Test]
        public void DuplicateNodeIds_AreReported()
        {
            var map = CreateValidMap();
            map.Nodes[2].Id = "battle_1";

            AssertReported(map, "nodes[2].id: duplicate node id 'battle_1'.");
        }

        [Test]
        public void NoStartNode_IsReported()
        {
            var map = CreateValidMap();
            map.Nodes[0].Type = MapNodeType.Battle;
            map.Nodes[0].EnemyLineup = new List<string> { "bee" };

            AssertReported(map, "nodes: the map must have exactly one node of type 'Start' (found 0).");
        }

        [Test]
        public void SecondStartNode_IsReported()
        {
            var map = CreateValidMap();
            map.Nodes[1].Type = MapNodeType.Start;
            map.Nodes[1].EnemyLineup.Clear();

            AssertReported(map, "nodes: the map must have exactly one node of type 'Start' (found 2).");
        }

        [Test]
        public void StartNodeWithEnemies_IsReported()
        {
            var map = CreateValidMap();
            map.Nodes[0].EnemyLineup = new List<string> { "bee" };

            AssertReported(map, "nodes[0].enemyLineup: node of type 'Start' must have no enemies.");
        }

        [Test]
        public void ExtractionNodeWithBonusStats_IsReported()
        {
            var map = CreateValidMap();
            map.Nodes[1].NextNodeIds = new List<string> { "exit" };
            map.Nodes[2].Id = "exit";
            map.Nodes[2].Type = MapNodeType.Extraction;
            map.Nodes[2].EnemyLineup.Clear();
            map.Nodes[2].BonusHp = 2;

            AssertReported(map, "nodes[2].bonusHp: node of type 'Extraction' must have no bonus stats.");
        }

        [Test]
        public void SelfLoop_IsReported()
        {
            var map = CreateValidMap();
            map.Nodes[1].NextNodeIds.Add("battle_1");

            AssertReported(map, "nodes[1].nextNodeIds[1]: node 'battle_1' cannot link to itself.");
        }

        [Test]
        public void UnknownNextNode_IsReported()
        {
            var map = CreateValidMap();
            map.Nodes[1].NextNodeIds.Add("nowhere");

            AssertReported(map, "nodes[1].nextNodeIds[1]: target node 'nowhere' was not found in nodes.");
        }

        [Test]
        public void CombatNodeWithoutEnemies_IsReported()
        {
            var map = CreateValidMap();
            map.Nodes[1].EnemyLineup.Clear();

            AssertReported(map, "nodes[1].enemyLineup: node of type 'Battle' must have a non-empty enemy lineup.");
        }

        [Test]
        public void EnemyLineupOverCapacity_IsReported()
        {
            var map = CreateValidMap();
            map.Nodes[1].EnemyLineup = new List<string> { "bee", "bee", "bee", "bee" };

            AssertReported(map, "nodes[1].enemyLineup: enemy lineup has 4 characters, but the limit is 3.");
        }

        [Test]
        public void UnknownEnemyCharacter_IsReported()
        {
            var map = CreateValidMap();
            map.Nodes[1].EnemyLineup = new List<string> { "bee", "dragon" };

            AssertReported(map, "nodes[1].enemyLineup[1]: unknown character id 'dragon'.");
        }

        [Test]
        public void NoReachableBossOrExtraction_IsReported()
        {
            var map = CreateValidMap();
            map.Nodes[1].NextNodeIds.Clear();

            AssertReported(map, "nodes: no Boss or Extraction node is reachable from the Start node 'start' (unreachable boss).");
        }

        [Test]
        public void ReachableExtraction_IsValid()
        {
            var map = CreateValidMap();
            map.Nodes[1].NextNodeIds = new List<string> { "exit" };
            map.Nodes[2].Id = "exit";
            map.Nodes[2].Type = MapNodeType.Extraction;
            map.Nodes[2].EnemyLineup.Clear();

            var errors = Validate(map);

            Assert.AreEqual(0, errors.Count, string.Join("\n", errors));
        }

        [Test]
        public void MapJson_ParsesFlatNodes()
        {
            var json = @"{
                ""displayName"": ""M"",
                ""nodes"": [
                    { ""id"": ""s"", ""type"": ""Start"", ""x"": -4, ""y"": 7, ""nextNodeIds"": [""b""] },
                    { ""id"": ""b"", ""type"": ""HardBattle"", ""x"": 1, ""y"": 2, ""bonusHp"": 2, ""bonusAtk"": 1, ""enemyLineup"": [""bee""] }
                ]
            }";

            var parsed = MapLoader.TryParse("m.json", json, out var map, out var error);

            Assert.IsTrue(parsed, error);
            Assert.AreEqual("m", map.Id);
            Assert.AreEqual("M", map.DisplayName);
            Assert.AreEqual(-4, map.Nodes[0].X);
            Assert.AreEqual(7, map.Nodes[0].Y);
            Assert.AreEqual(new[] { "b" }, map.Nodes[0].NextNodeIds);
            Assert.AreEqual(MapNodeType.HardBattle, map.Nodes[1].Type);
            Assert.AreEqual(2, map.Nodes[1].BonusHp);
            Assert.AreEqual(1, map.Nodes[1].BonusAtk);
            Assert.AreEqual(new[] { "bee" }, map.Nodes[1].EnemyLineup);
        }

        [Test]
        public void MapJson_UnknownField_IsReportedInPlainWords()
        {
            var json = "{ \"displayName\": \"M\", \"unknownProp\": 123, \"nodes\": [] }";

            var parsed = MapLoader.TryParse("m.json", json, out _, out var error);

            Assert.IsFalse(parsed);
            Assert.AreEqual("m.json: 'unknownProp' is not a known field.", error);
        }

        [Test]
        public void MapJson_InvalidNodeType_IsReported()
        {
            var json = "{ \"displayName\": \"M\", \"nodes\": [ { \"id\": \"s\", \"type\": \"InvalidType\" } ] }";

            var parsed = MapLoader.TryParse("m.json", json, out _, out var error);

            Assert.IsFalse(parsed);
            StringAssert.Contains("'InvalidType' is not a valid node type", error);
        }

        [Test]
        public void ShippedMap_DesertOutpost_IsValid()
        {
            var mapPath = Path.Combine(Application.dataPath, "_Project/Resources/Data/Maps/desert_outpost.json");
            var parsed = MapLoader.TryParse("desert_outpost.json", File.ReadAllText(mapPath), out var map, out var parseError);
            Assert.IsTrue(parsed, parseError);

            var errors = new List<string>();
            MapValidator.Validate(map, TestBattle.ShippedRepository(), TestBattle.DEFAULT_TEAM_CAPACITY, errors);

            Assert.AreEqual(0, errors.Count, string.Join("\n", errors));
        }

        [Test]
        public void EnemyBonusStats_AreAddedAndClamped()
        {
            var repository = CreateTestRepository();

            var boosted = BattleSimulator.BuildStartingUnits(TeamTypeEnum.Enemy, new[] { "bee" }, repository, 0, 5, 3);
            Assert.AreEqual(9, boosted[0].Hp);
            Assert.AreEqual(5, boosted[0].Atk);

            var clamped = BattleSimulator.BuildStartingUnits(TeamTypeEnum.Enemy, new[] { "bee" }, repository, 0, -10, -10);
            Assert.AreEqual(1, clamped[0].Hp);
            Assert.AreEqual(0, clamped[0].Atk);
        }

        [Test]
        public void Run_AppliesEnemyBonusStatsToEnemiesOnly()
        {
            var repository = CreateTestRepository();

            var script = BattleSimulator.Run(repository, new[] { "bee" }, new[] { "bee" }, 3, 3, 20, 10);
            var started = TestBattle.Commands<BattleStartedCommand>(script)[0];

            Assert.AreEqual(4, started.Units[0].Hp);
            Assert.AreEqual(2, started.Units[0].Atk);
            Assert.AreEqual(24, started.Units[1].Hp);
            Assert.AreEqual(12, started.Units[1].Atk);
            Assert.AreEqual(BattleResult.EnemyWins, script.Result);
        }

        [Test]
        public void FreshRun_StartIsCurrentAndItsNextNodesAreAvailable()
        {
            var map = CreateValidMap();
            var run = MapRun.Start(map);

            Assert.AreEqual(MapNodeState.Current, run.GetState(map, "start"));
            Assert.AreEqual(MapNodeState.Available, run.GetState(map, "battle_1"));
            Assert.AreEqual(MapNodeState.Locked, run.GetState(map, "boss_1"));
        }

        [Test]
        public void Clear_MovesThePositionAndReportsClearedNodes()
        {
            var map = CreateValidMap();
            var run = MapRun.Start(map);

            run.Clear("battle_1");

            Assert.AreEqual(MapNodeState.Cleared, run.GetState(map, "start"));
            Assert.AreEqual(MapNodeState.Current, run.GetState(map, "battle_1"));
            Assert.AreEqual(MapNodeState.Available, run.GetState(map, "boss_1"));
        }

        [Test]
        public void MapRun_MatchesOnlyKnownNodes()
        {
            var map = CreateValidMap();
            var run = MapRun.Start(map);
            Assert.IsTrue(run.Matches(map));

            run.Clear("gone");

            Assert.IsFalse(run.Matches(map));
        }

        [Test]
        public void MapRunAccessor_SaveAndLoad_RoundTrips()
        {
            var map = CreateValidMap();
            var run = MapRun.Start(map);
            run.Clear("battle_1");
            run.Capture(Expedition.Restore(new[] { "bee" }, new[] { "ant" }));
            var path = Path.Combine(Path.GetTempPath(), "MapRunTest.json");
            var accessor = new MapRunAccessor(path);

            try
            {
                accessor.Save(run);
                var loaded = accessor.TryLoad(out var restored);

                Assert.IsTrue(loaded);
                Assert.AreEqual("battle_1", restored.CurrentNodeId);
                Assert.AreEqual(new[] { "start", "battle_1" }, restored.ClearedNodeIds);
                Assert.AreEqual(new[] { "bee" }, restored.Lineup);
                Assert.AreEqual(new[] { "ant" }, restored.Bench);
            }
            finally
            {
                accessor.Delete();
            }
        }

        [TestCase("{ \"currentNodeId\": \"start\", \"clearedNodeIds\": null, \"lineup\": [], \"bench\": [] }")]
        [TestCase("{ \"currentNodeId\": null, \"clearedNodeIds\": [], \"lineup\": [], \"bench\": [] }")]
        [TestCase("{ \"currentNodeId\": \"start\", \"clearedNodeIds\": [], \"lineup\": null, \"bench\": [] }")]
        [TestCase("{ \"currentNodeId\": \"start\", \"clearedNodeIds\": [], \"lineup\": [], \"bench\": null }")]
        public void MapRunAccessor_TryLoad_RejectsASaveWithNullParts(string json)
        {
            var path = Path.Combine(Path.GetTempPath(), "MapRunNullTest.json");
            var accessor = new MapRunAccessor(path);

            try
            {
                File.WriteAllText(path, json);

                Assert.IsFalse(accessor.TryLoad(out var run));
                Assert.IsNull(run);
            }
            finally
            {
                accessor.Delete();
            }
        }
    }
}
