using System.IO;
using DesertFighters.Data;
using NUnit.Framework;

namespace DesertFighters.Tests
{
    public class RunSaveTests
    {
        private static SavedCharacters Party(string[] lineup, string[] bench, int lastFinishedRunId = 0)
        {
            var expedition = Expedition.Restore(lineup, bench);
            return SavedCharacters.From(expedition, lastFinishedRunId);
        }

        [Test]
        public void Merge_Returned_PutsTheExpeditionPartyFirstWithRecruitsAndThenCamp()
        {
            var party = Party(new[] { "Eagle", "Karakal" }, new[] { "Hyena" });
            var save = ExpeditionSave.Create(3, new[] { "Eagle", "Karakal" }, new[] { "Karakal" }, new[] { "Fox", "Eagle" });

            var merged = party.Merge(save, RunEnd.Extracted);

            Assert.AreEqual(new[] { "Karakal" }, merged.Lineup);
            Assert.AreEqual(new[] { "Fox", "Eagle", "Hyena" }, merged.Bench);
            Assert.AreEqual(3, merged.LastFinishedRunId);
        }

        [Test]
        public void Merge_Defeated_KeepsOnlyTheCamp()
        {
            var party = Party(new[] { "Eagle", "Karakal" }, new[] { "Hyena" });
            var save = ExpeditionSave.Create(1, new[] { "Eagle", "Karakal" }, new string[0], new string[0]);

            var merged = party.Merge(save, RunEnd.Defeated);

            Assert.AreEqual(0, merged.Lineup.Count);
            Assert.AreEqual(new[] { "Hyena" }, merged.Bench);
        }

        [Test]
        public void Merge_Defeated_WithEveryoneDeparted_LeavesAnEmptyParty()
        {
            var party = Party(new[] { "Eagle" }, new[] { "Hyena" }, 4);
            var save = ExpeditionSave.Create(5, new[] { "Eagle", "Hyena" }, new string[0], new string[0]);

            var merged = party.Merge(save, RunEnd.Defeated);

            Assert.IsTrue(merged.IsEmpty);
            Assert.AreEqual(5, merged.LastFinishedRunId);
        }

        [Test]
        public void Merge_Left_DropsRecruitsAndKeepsLossesLost()
        {
            var party = Party(new[] { "Eagle", "Karakal" }, new[] { "Hyena" });
            var save = ExpeditionSave.Create(2, new[] { "Eagle", "Karakal", "Hyena" }, new[] { "Hyena" }, new[] { "Fox", "Karakal" });

            var merged = party.Merge(save, RunEnd.Left);

            Assert.AreEqual(new[] { "Hyena" }, merged.Lineup);
            Assert.AreEqual(new[] { "Karakal" }, merged.Bench);
        }

        [Test]
        public void Merge_Left_RightAfterGo_GivesTheCrewBackUnchanged()
        {
            var party = Party(new[] { "Eagle", "Karakal" }, new[] { "Hyena" });
            var save = ExpeditionSave.Create(1, new[] { "Eagle", "Karakal", "Hyena" }, new[] { "Eagle", "Karakal" }, new[] { "Hyena" });

            var merged = party.Merge(save, RunEnd.Left);

            Assert.AreEqual(new[] { "Eagle", "Karakal" }, merged.Lineup);
            Assert.AreEqual(new[] { "Hyena" }, merged.Bench);
        }

        [Test]
        public void Merge_Left_WithADuplicateRecruit_OnlyTheExtraCopyDrops()
        {
            var party = Party(new[] { "Eagle" }, new string[0]);
            var save = ExpeditionSave.Create(1, new[] { "Eagle" }, new[] { "Eagle" }, new[] { "Eagle" });

            var merged = party.Merge(save, RunEnd.Left);

            Assert.AreEqual(new[] { "Eagle" }, merged.Lineup);
            Assert.AreEqual(0, merged.Bench.Count);
        }

        [Test]
        public void Merge_Returned_WithDuplicates_RemovesDepartedCopiesPerIdOnly()
        {
            var party = Party(new[] { "Eagle", "Eagle" }, new[] { "Eagle" });
            var save = ExpeditionSave.Create(1, new[] { "Eagle" }, new[] { "Eagle" }, new string[0]);

            var merged = party.Merge(save, RunEnd.Extracted);

            Assert.AreEqual(new[] { "Eagle" }, merged.Lineup);
            Assert.AreEqual(new[] { "Eagle", "Eagle" }, merged.Bench);
        }

        [Test]
        public void Merge_DoesNotChangeTheOriginalParty()
        {
            var party = Party(new[] { "Eagle" }, new[] { "Hyena" });
            var save = ExpeditionSave.Create(1, new[] { "Eagle" }, new[] { "Eagle", "Fox" }, new string[0]);

            party.Merge(save, RunEnd.Extracted);

            Assert.AreEqual(new[] { "Eagle" }, party.Lineup);
            Assert.AreEqual(new[] { "Hyena" }, party.Bench);
        }

        [Test]
        public void SavedCharacters_OldFileWithoutRunId_LoadsWithZero()
        {
            var path = Path.GetTempFileName();

            try
            {
                File.WriteAllText(path, "{\"lineup\":[\"Eagle\"],\"bench\":[]}");

                Assert.IsTrue(new SavedCharactersAccessor(path).TryLoad(out var party));
                Assert.AreEqual(0, party.LastFinishedRunId);
                Assert.AreEqual(new[] { "Eagle" }, party.Lineup);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void ExpeditionSave_RoundTripsThroughTheFile()
        {
            var path = Path.GetTempFileName();

            try
            {
                var accessor = new ExpeditionSaveAccessor(path);
                accessor.Save(ExpeditionSave.Create(7, new[] { "Eagle", "Hyena" }, new[] { "Eagle" }, new[] { "Fox" }));

                Assert.IsTrue(accessor.TryLoad(out var loaded));
                Assert.AreEqual(7, loaded.RunId);
                Assert.AreEqual(new[] { "Eagle", "Hyena" }, loaded.Departed);
                Assert.AreEqual(new[] { "Eagle" }, loaded.Lineup);
                Assert.AreEqual(new[] { "Fox" }, loaded.Bench);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void ExpeditionSave_MissingFile_DoesNotLoad()
        {
            var accessor = new ExpeditionSaveAccessor(Path.Combine(Path.GetTempPath(), "no_such_expedition_save.json"));

            Assert.IsFalse(accessor.TryLoad(out var loaded));
            Assert.IsNull(loaded);
        }

        [Test]
        public void ExpeditionSave_IncompleteFile_DoesNotLoad()
        {
            var path = Path.GetTempFileName();

            try
            {
                File.WriteAllText(path, "{\"runId\":1,\"departed\":[\"Eagle\"],\"lineup\":null,\"bench\":[]}");

                Assert.IsFalse(new ExpeditionSaveAccessor(path).TryLoad(out _));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void ExpeditionSave_GarbageFile_DoesNotLoad()
        {
            var path = Path.GetTempFileName();

            try
            {
                File.WriteAllText(path, "not json");

                Assert.IsFalse(new ExpeditionSaveAccessor(path).TryLoad(out _));
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
