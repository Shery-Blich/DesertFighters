using System.Collections.Generic;
using System.IO;
using DesertFighters.Data;
using NUnit.Framework;

namespace DesertFighters.Tests
{
    public class RunSavesTests
    {
        private string folder;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "RunSavesTests_" + Path.GetRandomFileName());
            Directory.CreateDirectory(folder);
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(folder, true);
        }

        private static MapDefinition Map()
        {
            return new MapDefinition
            {
                Id = "trail",
                DisplayName = "Trail",
                Nodes = new List<MapNodeDefinition>
                {
                    new MapNodeDefinition { Id = "start", Type = MapNodeType.Start, NextNodeIds = new List<string> { "boss" } },
                    new MapNodeDefinition { Id = "boss", Type = MapNodeType.Boss }
                }
            };
        }

        private static RunSaves Begin(string folder, MapDefinition map, out MapRun run)
        {
            var saves = new RunSaves(folder);
            saves.LoadParty();
            saves.BeginRun(Expedition.Restore(new[] { "bee" }, new[] { "ant" }));
            run = MapRun.Start(map);
            saves.SaveRun(run);
            return saves;
        }

        [Test]
        public void TryResume_WithMatchingSaves_RestoresTheRun()
        {
            var map = Map();
            Begin(folder, map, out _);
            var saves = new RunSaves(folder);
            saves.LoadParty();

            Assert.IsTrue(saves.TryResume(new[] { map }, out var resumedMap, out var run));
            Assert.AreSame(map, resumedMap);
            Assert.AreEqual("trail", run.MapId);
            Assert.AreEqual(2, saves.Expedition.Lineup.Count + saves.Expedition.Roster.Bench.Count);
        }

        [Test]
        public void TryResume_WithUnknownMap_DiscardsBothFiles()
        {
            Begin(folder, Map(), out _);
            var saves = new RunSaves(folder);
            saves.LoadParty();

            Assert.IsFalse(saves.TryResume(new List<MapDefinition>(), out _, out _));
            Assert.IsFalse(File.Exists(Path.Combine(folder, "Expedition.json")));
            Assert.IsFalse(File.Exists(Path.Combine(folder, RunSaves.PROGRESS_FILE_NAME)));
        }

        [Test]
        public void TryResume_WithOnlyTheProgressFile_DiscardsIt()
        {
            var map = Map();
            Begin(folder, map, out _);
            File.Delete(Path.Combine(folder, "Expedition.json"));
            var saves = new RunSaves(folder);
            saves.LoadParty();

            Assert.IsFalse(saves.TryResume(new[] { map }, out _, out _));
            Assert.IsFalse(File.Exists(Path.Combine(folder, RunSaves.PROGRESS_FILE_NAME)));
        }

        [Test]
        public void TryResume_AfterTheRunFinished_DiscardsTheStaleFiles()
        {
            var map = Map();
            var first = Begin(folder, map, out var run);
            var staleExpedition = File.ReadAllText(Path.Combine(folder, "Expedition.json"));
            first.FinishRun(RunEnd.Extracted);
            File.WriteAllText(Path.Combine(folder, "Expedition.json"), staleExpedition);
            new MapRunAccessor(Path.Combine(folder, RunSaves.PROGRESS_FILE_NAME)).Save(run);
            var saves = new RunSaves(folder);
            saves.LoadParty();

            Assert.IsFalse(saves.TryResume(new[] { map }, out _, out _));
            Assert.IsFalse(File.Exists(Path.Combine(folder, "Expedition.json")));
            Assert.AreEqual(1, saves.Party.LastFinishedRunId);
        }

        [Test]
        public void FinishRun_WritesThePartyAndDeletesTheRunFiles()
        {
            var first = Begin(folder, Map(), out _);

            first.FinishRun(RunEnd.Extracted);

            var reloaded = new RunSaves(folder);
            reloaded.LoadParty();
            Assert.AreEqual(1, reloaded.Party.LastFinishedRunId);
            Assert.AreEqual(new[] { "bee" }, reloaded.Party.Lineup);
            Assert.IsFalse(File.Exists(Path.Combine(folder, "Expedition.json")));
            Assert.IsFalse(File.Exists(Path.Combine(folder, RunSaves.PROGRESS_FILE_NAME)));
        }
    }
}
