using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DesertFighters.Data;
using NUnit.Framework;

namespace DesertFighters.Tests
{
    public class RunSavesTests
    {
        private static readonly DateTime Now = new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);
        private static readonly TimeSpan Lockout = TimeSpan.FromMinutes(5);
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
            saves.GiveDefaultCrew(new[] { "bee", "ant" });
            saves.SaveSelectedSlots(new int?[] { 0, null, null, 1, null, null, null, null, null });
            saves.StartExpedition();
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
            first.FinishExpedition(RunEnd.Extracted, Now);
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

            first.FinishExpedition(RunEnd.Extracted, Now);

            var reloaded = new RunSaves(folder);
            reloaded.LoadParty();
            Assert.AreEqual(1, reloaded.Party.LastFinishedRunId);
            Assert.AreEqual(new[] { "bee" }, reloaded.Party.Lineup);
            Assert.IsFalse(File.Exists(Path.Combine(folder, "Expedition.json")));
            Assert.IsFalse(File.Exists(Path.Combine(folder, RunSaves.PROGRESS_FILE_NAME)));
        }

        [Test]
        public void ResetToDefault_DeletesAllThreeFilesAndNothingResumes()
        {
            var map = Map();
            var saves = Begin(folder, map, out _);

            saves.ResetToDefault();

            Assert.IsNull(saves.Party);
            Assert.IsFalse(File.Exists(Path.Combine(folder, "Characters.json")));
            Assert.IsFalse(File.Exists(Path.Combine(folder, "Expedition.json")));
            Assert.IsFalse(File.Exists(Path.Combine(folder, RunSaves.PROGRESS_FILE_NAME)));

            var reloaded = new RunSaves(folder);
            reloaded.LoadParty();
            Assert.IsNull(reloaded.Party);
            Assert.IsTrue(reloaded.NeedsDefaultCrew(Now, Lockout));
            Assert.IsFalse(reloaded.CanResumeExpedition());
            Assert.IsFalse(reloaded.TryResume(new[] { map }, out _, out _));
        }

        private RunSaves PartyOf(params string[] ids)
        {
            var saves = new RunSaves(folder);
            saves.LoadParty();
            saves.GiveDefaultCrew(ids);
            return saves;
        }

        [Test]
        public void BeginRun_FormsTheLineupFromSlotsOneToThreeAndTheBenchFromTheRest()
        {
            var saves = PartyOf("a", "b", "c", "d", "e");
            saves.SaveSelectedSlots(new int?[] { 3, null, 0, null, 4, 1, null, null, null });

            saves.StartExpedition();

            Assert.AreEqual(new[] { "d", "a" }, saves.Expedition.Lineup.Select(unit => unit.CharacterId));
            Assert.AreEqual(new[] { "e", "b" }, saves.Expedition.Roster.Bench.Select(unit => unit.CharacterId));
        }

        [Test]
        public void BeginRun_WithoutASavedSelection_UsesTheDefaultSlots()
        {
            var saves = PartyOf("a", "b", "c", "d", "e");

            saves.StartExpedition();

            Assert.AreEqual(new[] { "a", "b", "c" }, saves.Expedition.Lineup.Select(unit => unit.CharacterId));
            Assert.AreEqual(new[] { "d", "e" }, saves.Expedition.Roster.Bench.Select(unit => unit.CharacterId));
        }

        [Test]
        public void BeginRun_WithTwoCopiesAndOneSelected_TakesOnlyTheSelectedCopy()
        {
            var saves = PartyOf("bee", "bee", "ant");
            saves.SaveSelectedSlots(new int?[] { 1, null, null, null, null, null, null, null, null });

            saves.StartExpedition();

            Assert.AreEqual(1, saves.Expedition.Lineup.Count);
            Assert.AreEqual(0, saves.Expedition.Roster.Bench.Count);
        }

        [Test]
        public void BeginRun_WithMoreThanNineInTheParty_TakesOnlyTheFirstNine()
        {
            var ids = Enumerable.Range(0, 12).Select(i => "c" + i).ToArray();
            var saves = PartyOf(ids);

            saves.StartExpedition();

            Assert.AreEqual(3, saves.Expedition.Lineup.Count);
            Assert.AreEqual(6, saves.Expedition.Roster.Bench.Count);
        }

        [Test]
        public void StoreSelection_IsSavedAndReloaded()
        {
            var saves = PartyOf("a", "b");
            saves.SaveSelectedSlots(new int?[] { null, 1, null, 0, null, null, null, null, null });

            var reloaded = new RunSaves(folder);
            reloaded.LoadParty();

            Assert.AreEqual(new int?[] { null, 1, null, 0, null, null, null, null, null }, reloaded.Party.GetSavedSlotsOrDefault());
        }

        [Test]
        public void FinishRun_SavesTheReturningArrangementAsThePreference()
        {
            var saves = PartyOf("a", "b");
            saves.SaveSelectedSlots(new int?[] { 1, null, null, null, null, null, null, null, null });
            saves.StartExpedition();
            saves.SaveRun(MapRun.Start(Map()));

            saves.FinishExpedition(RunEnd.Extracted, Now);

            var reloaded = new RunSaves(folder);
            reloaded.LoadParty();
            Assert.AreEqual(new int?[] { 0, null, null, 1, null, null, null, null, null }, reloaded.Party.GetSavedSlotsOrDefault());
        }

        [Test]
        public void LeavingTheInventoryWithoutGo_KeepsTheSavedPreference()
        {
            var saves = PartyOf("a", "b", "c");
            saves.SaveSelectedSlots(new int?[] { 2, null, null, 0, null, null, null, null, null });

            var reloaded = new RunSaves(folder);
            reloaded.LoadParty();
            Assert.AreEqual(new int?[] { 2, null, null, 0, null, null, null, null, null }, reloaded.Party.GetSavedSlotsOrDefault());
        }

        [Test]
        public void FinishRun_WithAnEmptyResult_RecordsTheTime()
        {
            var saves = PartyOf("a");
            saves.StartExpedition();
            saves.SaveRun(MapRun.Start(Map()));

            saves.FinishExpedition(RunEnd.Defeated, Now);

            var reloaded = new RunSaves(folder);
            reloaded.LoadParty();
            Assert.IsTrue(reloaded.Party.IsEmpty);
            Assert.AreEqual(Now, reloaded.Party.LostAllCharactersAt);
        }

        [Test]
        public void FinishRun_WithCharactersLeftInCamp_HasNoLockout()
        {
            var saves = PartyOf("a", "b", "c", "d");
            saves.SaveSelectedSlots(new int?[] { 0, null, null, null, null, null, null, null, null });
            saves.StartExpedition();
            saves.SaveRun(MapRun.Start(Map()));

            saves.FinishExpedition(RunEnd.Defeated, Now);

            Assert.IsNull(saves.Party.LostAllCharactersAt);
            Assert.IsFalse(saves.Party.IsLockedOut(Now, Lockout));
        }

        [Test]
        public void NeedsCrew_ForANewPlayer_IsTrue()
        {
            var saves = new RunSaves(folder);
            saves.LoadParty();

            Assert.IsTrue(saves.NeedsDefaultCrew(Now, Lockout));
        }

        [Test]
        public void NeedsCrew_WhileLockedOut_IsFalseAndAfterwardsTrue()
        {
            var saves = PartyOf("a");
            saves.StartExpedition();
            saves.SaveRun(MapRun.Start(Map()));
            saves.FinishExpedition(RunEnd.Defeated, Now);

            Assert.IsFalse(saves.NeedsDefaultCrew(Now.AddMinutes(4), Lockout));
            Assert.IsTrue(saves.NeedsDefaultCrew(Now.AddMinutes(5), Lockout));
        }

        [Test]
        public void NeedsCrew_ForAnEmptyOldSave_IsTrue()
        {
            File.WriteAllText(Path.Combine(folder, "Characters.json"), "{ \"lineup\": [], \"bench\": [], \"lastFinishedRunId\": 2 }");
            var saves = new RunSaves(folder);
            saves.LoadParty();

            Assert.IsTrue(saves.NeedsDefaultCrew(Now, Lockout));
        }

        [Test]
        public void GiveDefaultCrew_KeepsTheLastFinishedRunIdAndClearsTheLockout()
        {
            var saves = PartyOf("a");
            saves.StartExpedition();
            saves.SaveRun(MapRun.Start(Map()));
            saves.FinishExpedition(RunEnd.Defeated, Now);

            saves.GiveDefaultCrew(new[] { "x", "y" });

            Assert.AreEqual(1, saves.Party.LastFinishedRunId);
            Assert.IsNull(saves.Party.LostAllCharactersAt);
            Assert.AreEqual(new[] { "x", "y" }, saves.Party.Lineup);
            Assert.IsNull(saves.Party.SelectedSlots);
        }

        [Test]
        public void GiveDefaultCrew_AfterARun_DoesNotMakeTheFinishedRunLookInProgress()
        {
            var saves = PartyOf("a");
            saves.StartExpedition();
            saves.SaveRun(MapRun.Start(Map()));
            var staleExpedition = File.ReadAllText(Path.Combine(folder, "Expedition.json"));
            saves.FinishExpedition(RunEnd.Defeated, Now);
            saves.GiveDefaultCrew(new[] { "x" });
            File.WriteAllText(Path.Combine(folder, "Expedition.json"), staleExpedition);
            new MapRunAccessor(Path.Combine(folder, RunSaves.PROGRESS_FILE_NAME)).Save(MapRun.Start(Map()));

            Assert.IsFalse(saves.CanResumeExpedition());
        }

        [Test]
        public void HasRunInProgress_WithBothFilesAndANewerRun_IsTrue()
        {
            Begin(folder, Map(), out _);
            var saves = new RunSaves(folder);
            saves.LoadParty();

            Assert.IsTrue(saves.CanResumeExpedition());
        }

        [Test]
        public void HasRunInProgress_WithOnlyOneFile_IsFalse()
        {
            Begin(folder, Map(), out _);
            File.Delete(Path.Combine(folder, RunSaves.PROGRESS_FILE_NAME));
            var saves = new RunSaves(folder);
            saves.LoadParty();

            Assert.IsFalse(saves.CanResumeExpedition());
        }
    }
}
