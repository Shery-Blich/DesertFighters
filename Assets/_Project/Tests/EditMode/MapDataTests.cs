using System.Collections.Generic;
using System.IO;
using System.Linq;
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
                    new MapNodeDefinition { Id = "battle_1", Type = MapNodeType.Battle, EnemyLineup = Enemies("bee"), NextNodeIds = new List<string> { "boss_1" } },
                    new MapNodeDefinition { Id = "boss_1", Type = MapNodeType.Boss, EnemyLineup = Enemies("karakal", "bee") }
                }
            };
        }

        private static List<MapEnemyDefinition> Enemies(params string[] ids)
        {
            return ids.Select(id => new MapEnemyDefinition { CharacterId = id }).ToList();
        }

        private static List<string> Validate(MapDefinition map)
        {
            var errors = new List<string>();
            MapValidator.Validate(map, CreateTestRepository(), errors);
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
            map.Nodes[0].EnemyLineup = Enemies("bee");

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
            map.Nodes[0].EnemyLineup = Enemies("bee");

            AssertReported(map, "nodes[0].enemyLineup: node of type 'Start' must have no enemies.");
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
            map.Nodes[1].EnemyLineup = Enemies("bee", "bee", "bee", "bee");

            AssertReported(map, "nodes[1].enemyLineup: enemy lineup has 4 characters, but the limit is 3.");
        }

        [Test]
        public void UnknownEnemyCharacter_IsReported()
        {
            var map = CreateValidMap();
            map.Nodes[1].EnemyLineup = Enemies("bee", "dragon");

            AssertReported(map, "nodes[1].enemyLineup[1].character: unknown character id 'dragon'.");
        }

        [Test]
        public void EnemyWithoutCharacter_IsReportedAsUnknown()
        {
            var map = CreateValidMap();
            map.Nodes[1].EnemyLineup[0].CharacterId = null;

            AssertReported(map, "nodes[1].enemyLineup[0].character: unknown character id ''.");
        }

        [Test]
        public void MapJson_UnknownFieldInEnemyEntry_IsReported()
        {
            var json = "{ \"displayName\": \"M\", \"nodes\": [ { \"id\": \"b\", \"type\": \"Battle\", \"enemyLineup\": [ { \"character\": \"bee\", \"speed\": 1 } ] } ] }";

            var parsed = MapLoader.TryParse("m.json", json, out _, out var error);

            Assert.IsFalse(parsed);
            Assert.AreEqual("m.json: nodes[0].enemyLineup[0]: 'speed' is not a known field.", error);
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
                    { ""id"": ""b"", ""type"": ""HardBattle"", ""x"": 1, ""y"": 2, ""enemyLineup"": [{ ""character"": ""bee"", ""bonusAtk"": 1, ""bonusHp"": 2 }, { ""character"": ""ant"" }] }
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
            Assert.AreEqual(new[] { "bee", "ant" }, map.Nodes[1].EnemyLineup.Select(enemy => enemy.CharacterId));
            Assert.AreEqual(1, map.Nodes[1].EnemyLineup[0].BonusAtk);
            Assert.AreEqual(2, map.Nodes[1].EnemyLineup[0].BonusHp);
            Assert.AreEqual(0, map.Nodes[1].EnemyLineup[1].BonusAtk);
            Assert.AreEqual(0, map.Nodes[1].EnemyLineup[1].BonusHp);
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
            MapValidator.Validate(map, TestBattle.ShippedRepository(), errors);

            Assert.AreEqual(0, errors.Count, string.Join("\n", errors));
        }

        [Test]
        public void MaxEnemiesBelowOne_IsReported()
        {
            var map = CreateValidMap();
            map.MaxEnemies = 0;

            AssertReported(map, "'maxEnemies' must be at least 1.");
        }

        [Test]
        public void EnemyLineup_UsesTheMapsMaxEnemies()
        {
            var map = CreateValidMap();
            map.MaxEnemies = 4;
            map.Nodes[1].EnemyLineup = Enemies("bee", "bee", "bee", "bee");

            Assert.AreEqual(0, Validate(map).Count);

            map.MaxEnemies = 2;
            map.Nodes[1].EnemyLineup = Enemies("bee", "bee", "bee");

            AssertReported(map, "nodes[1].enemyLineup: enemy lineup has 3 characters, but the limit is 2.");
        }

        [Test]
        public void MapJson_MissingMaxEnemies_DefaultsToThree()
        {
            var json = "{ \"displayName\": \"M\", \"nodes\": [ { \"id\": \"s\", \"type\": \"Start\" } ] }";

            Assert.IsTrue(MapLoader.TryParse("m.json", json, out var map, out var error), error);
            Assert.AreEqual(3, map.MaxEnemies);
        }

        [Test]
        public void MapWriter_WriteParseWrite_GivesTheSameText()
        {
            var map = CreateValidMap();
            map.MaxEnemies = 5;
            map.Nodes[1].EnemyLineup[0].BonusHp = 2;
            map.Nodes[1].X = -40;

            var first = MapWriter.ToJson(map);
            Assert.IsTrue(MapLoader.TryParse("desert_trail.json", first, out var parsed, out var error), error);

            Assert.AreEqual(first, MapWriter.ToJson(parsed));
            Assert.AreEqual(5, parsed.MaxEnemies);
            Assert.AreEqual(2, parsed.Nodes[1].EnemyLineup[0].BonusHp);
            Assert.AreEqual(-40, parsed.Nodes[1].X);
            Assert.AreEqual(MapNodeType.Boss, parsed.Nodes[2].Type);
        }

        [Test]
        public void MapWriter_LeavesOutZeroBonusesAndEmptyLists()
        {
            var json = MapWriter.ToJson(CreateValidMap());

            StringAssert.DoesNotContain("bonusHp", json);
            StringAssert.DoesNotContain("bonusAtk", json);
            StringAssert.Contains("\"maxEnemies\": 3", json);
        }

        [Test]
        public void MapWriter_EnemyWithoutBonuses_IsWrittenAsJustItsCharacter()
        {
            var map = CreateValidMap();
            map.Nodes[1].EnemyLineup[0].BonusAtk = 1;

            var json = MapWriter.ToJson(map);

            StringAssert.Contains("\"bonusAtk\": 1", json);
            StringAssert.DoesNotContain("bonusHp", json);
            Assert.IsTrue(MapLoader.TryParse("m.json", json, out var parsed, out var error), error);
            Assert.AreEqual(1, parsed.Nodes[1].EnemyLineup[0].BonusAtk);
            Assert.AreEqual(0, parsed.Nodes[2].EnemyLineup[0].BonusAtk);
            Assert.AreEqual(json, MapWriter.ToJson(parsed));
        }

        [Test]
        public void ShippedMap_DesertOutpost_WritesBackTheSameMap()
        {
            var mapPath = Path.Combine(Application.dataPath, "_Project/Resources/Data/Maps/desert_outpost.json");
            Assert.IsTrue(MapLoader.TryParse("desert_outpost.json", File.ReadAllText(mapPath), out var map, out var parseError), parseError);

            var written = MapWriter.ToJson(map);
            Assert.IsTrue(MapLoader.TryParse("desert_outpost.json", written, out var parsed, out parseError), parseError);

            var errors = new List<string>();
            MapValidator.Validate(parsed, TestBattle.ShippedRepository(), errors);

            Assert.AreEqual(0, errors.Count, string.Join("\n", errors));
            Assert.AreEqual(written, MapWriter.ToJson(parsed));
            Assert.AreEqual(map.Nodes.Count, parsed.Nodes.Count);
        }

        [Test]
        public void EnemyBonusStats_AreAddedAndClamped()
        {
            var repository = CreateTestRepository();

            var boosted = BattleSimulator.BuildStartingUnits(TeamTypeEnum.Enemy, new[] { "bee" }, repository, 0, new[] { Bonus("bee", 3, 5) });
            Assert.AreEqual(9, boosted[0].Hp);
            Assert.AreEqual(5, boosted[0].Atk);

            var clamped = BattleSimulator.BuildStartingUnits(TeamTypeEnum.Enemy, new[] { "bee" }, repository, 0, new[] { Bonus("bee", -10, -10) });
            Assert.AreEqual(1, clamped[0].Hp);
            Assert.AreEqual(0, clamped[0].Atk);
        }

        [Test]
        public void EnemyBonusStats_ApplyOnlyToTheirOwnEnemy()
        {
            var repository = CreateTestRepository();

            var units = BattleSimulator.BuildStartingUnits(TeamTypeEnum.Enemy, new[] { "bee", "bee", "karakal" }, repository, 0, new[] { Bonus("bee", 3, 5), Bonus("bee", 0, 0) });

            Assert.AreEqual(9, units[0].Hp);
            Assert.AreEqual(5, units[0].Atk);
            Assert.AreEqual(4, units[1].Hp);
            Assert.AreEqual(2, units[1].Atk);
            Assert.AreEqual(6, units[2].Hp);
            Assert.AreEqual(3, units[2].Atk);
        }

        private static MapEnemyDefinition Bonus(string id, int atk, int hp)
        {
            return new MapEnemyDefinition { CharacterId = id, BonusAtk = atk, BonusHp = hp };
        }

        [Test]
        public void Run_AppliesEnemyBonusStatsToEnemiesOnly()
        {
            var repository = CreateTestRepository();

            var script = BattleSimulator.Run(repository, new[] { "bee" }, new[] { "bee" }, 3, 3, new[] { Bonus("bee", 10, 20) });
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
        public void GetAvailableNodeIds_MatchesGetStateForEveryNode()
        {
            var map = CreateValidMap();
            var run = MapRun.Start(map);

            for (var step = 0; step < 2; step++)
            {
                var availableIds = run.GetAvailableNodeIds(map);

                foreach (var node in map.Nodes)
                {
                    Assert.AreEqual(run.GetState(map, node.Id), run.GetState(node.Id, availableIds), node.Id);
                    Assert.AreEqual(run.GetState(map, node.Id) == MapNodeState.Available, availableIds.Contains(node.Id), node.Id);
                }

                run.Clear("battle_1");
            }
        }

        private static MapNodeDefinition Battle(string id, params string[] nextIds)
        {
            return new MapNodeDefinition { Id = id, Type = MapNodeType.Battle, EnemyLineup = Enemies("bee"), NextNodeIds = nextIds.ToList() };
        }

        [Test]
        public void GoingBack_LinkStoredOnlyOnTheLaterNode_MakesTheEarlierNodeAvailable()
        {
            var map = CreateValidMap();
            map.Nodes.Add(Battle("side", "battle_1", "boss_1"));
            var run = MapRun.Start(map);
            run.Clear("battle_1");

            Assert.AreEqual(MapNodeState.Available, run.GetState(map, "side"));
        }

        [Test]
        public void VisitedNeighbour_IsNotAvailable()
        {
            var map = CreateValidMap();
            var run = MapRun.Start(map);
            run.Clear("battle_1");

            Assert.AreEqual(MapNodeState.Cleared, run.GetState(map, "start"));
            Assert.AreEqual(MapNodeState.Available, run.GetState(map, "boss_1"));
        }

        [Test]
        public void DeadEndNeighbour_IsLocked()
        {
            var map = CreateValidMap();
            map.Nodes.Add(Battle("dead", "start"));
            map.Nodes[1].NextNodeIds.Add("dead");
            var run = MapRun.Start(map);
            run.Clear("battle_1");

            Assert.AreEqual(MapNodeState.Locked, run.GetState(map, "dead"));
            Assert.AreEqual(MapNodeState.Available, run.GetState(map, "boss_1"));
        }

        [Test]
        public void StartReachingTheEndOnlyThroughAReversedLink_IsValid()
        {
            var map = CreateValidMap();
            map.Nodes[0].NextNodeIds.Clear();
            map.Nodes[1].NextNodeIds = new List<string> { "start", "boss_1" };

            var errors = Validate(map);

            Assert.AreEqual(0, errors.Count, string.Join("\n", errors));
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
        public void MapRun_DoesNotMatchAnotherMap()
        {
            var map = CreateValidMap();
            var run = MapRun.Start(map);
            map.Id = "other_trail";

            Assert.IsFalse(run.Matches(map));
        }

        [Test]
        public void MapRunAccessor_SaveAndLoad_RoundTrips()
        {
            var map = CreateValidMap();
            var run = MapRun.Start(map);
            run.Clear("battle_1");
            var path = Path.Combine(Path.GetTempPath(), "MapRunTest.json");
            var accessor = new MapRunAccessor(path);

            try
            {
                accessor.Save(run);
                var loaded = accessor.TryLoad(out var restored);

                Assert.IsTrue(loaded);
                Assert.AreEqual("desert_trail", restored.MapId);
                Assert.AreEqual("battle_1", restored.CurrentNodeId);
                Assert.AreEqual(new[] { "start", "battle_1" }, restored.ClearedNodeIds);
            }
            finally
            {
                accessor.Delete();
            }
        }

        [TestCase("{ \"mapId\": \"desert_trail\", \"currentNodeId\": \"start\", \"clearedNodeIds\": null }")]
        [TestCase("{ \"mapId\": \"desert_trail\", \"currentNodeId\": null, \"clearedNodeIds\": [] }")]
        [TestCase("{ \"mapId\": null, \"currentNodeId\": \"start\", \"clearedNodeIds\": [] }")]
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
