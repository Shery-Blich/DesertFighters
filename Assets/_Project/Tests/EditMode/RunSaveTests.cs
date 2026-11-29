using System;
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

        private static readonly DateTime Now = new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);
        private static readonly TimeSpan Lockout = TimeSpan.FromMinutes(5);

        [Test]
        public void GetSavedSlotsOrDefault_WithoutASelection_FillsInPartyOrder()
        {
            var party = Party(new[] { "a", "b" }, new[] { "c" });

            Assert.AreEqual(new int?[] { 0, 1, 2, null, null, null, null, null, null }, party.GetSavedSlotsOrDefault());
        }

        [Test]
        public void GetSavedSlotsOrDefault_WithMoreThanNine_StopsAtNine()
        {
            var party = Party(new[] { "a", "b", "c" }, new[] { "d", "e", "f", "g", "h", "i", "j", "k" });

            Assert.AreEqual(new int?[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 }, party.GetSavedSlotsOrDefault());
        }

        [Test]
        public void GetSavedSlotsOrDefault_WithAValidSavedSelection_ReturnsIt()
        {
            var party = Party(new[] { "a", "b" }, new[] { "c" });
            var saved = new int?[] { 2, null, 0, null, null, null, null, null, null };
            party.StoreSelection(saved);

            Assert.AreEqual(saved, party.GetSavedSlotsOrDefault());
        }

        [Test]
        public void Load_OfAFileWithoutTheNewFields_MeansNoSelectionAndNoLockout()
        {
            var path = Path.Combine(Path.GetTempPath(), "Characters_" + Path.GetRandomFileName() + ".json");
            File.WriteAllText(path, "{ \"lineup\": [\"a\"], \"bench\": [], \"lastFinishedRunId\": 1 }");

            try
            {
                Assert.IsTrue(new SavedCharactersAccessor(path).TryLoad(out var party));
                Assert.IsNull(party.SelectedSlots);
                Assert.IsNull(party.EmptiedAt);
                Assert.AreEqual(new int?[] { 0, null, null, null, null, null, null, null, null }, party.GetSavedSlotsOrDefault());
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void Lockout_ForAnEmptyPartyWithoutATime_IsNone()
        {
            var party = SavedCharacters.GenerateDefaultCrew(new string[0], 3);

            Assert.IsFalse(party.IsLockedOut(Now, Lockout));
            Assert.AreEqual(TimeSpan.Zero, party.LockoutRemaining(Now, Lockout));
        }

        [Test]
        public void Lockout_AfterARunEmptiedTheParty_CountsDownAndEnds()
        {
            var party = Party(new[] { "a" }, new string[0]);
            var save = ExpeditionSave.Create(1, new[] { "a" }, new string[0], new string[0]);
            var emptied = party.Merge(save, RunEnd.Defeated, Now);

            Assert.AreEqual(Now, emptied.EmptiedAt);
            Assert.IsTrue(emptied.IsLockedOut(Now, Lockout));
            Assert.AreEqual(TimeSpan.FromMinutes(3), emptied.LockoutRemaining(Now.AddMinutes(2), Lockout));
            Assert.IsFalse(emptied.IsLockedOut(Now.AddMinutes(5), Lockout));
            Assert.AreEqual(TimeSpan.Zero, emptied.LockoutRemaining(Now.AddMinutes(9), Lockout));
        }

        [Test]
        public void Lockout_WithTheClockSetBack_NeverExceedsTheLockout()
        {
            var party = Party(new[] { "a" }, new string[0]);
            var save = ExpeditionSave.Create(1, new[] { "a" }, new string[0], new string[0]);
            var emptied = party.Merge(save, RunEnd.Defeated, Now);

            Assert.AreEqual(Lockout, emptied.LockoutRemaining(Now.AddHours(-3), Lockout));
        }

        [Test]
        public void Merge_StoresTheReturningArrangementAsTheSelection()
        {
            var party = Party(new[] { "a", "b" }, new string[0]);
            party.StoreSelection(new int?[] { 1, null, null, null, null, null, null, null, null });
            var save = ExpeditionSave.Create(1, new[] { "b" }, new[] { "b" }, new string[0]);

            var merged = party.Merge(save, RunEnd.Extracted, Now);

            Assert.AreEqual(new int?[] { 0, null, null, 1, null, null, null, null, null }, merged.GetSavedSlotsOrDefault());
        }

        [Test]
        public void Merge_WithAnEmptyResult_HasNoSelection()
        {
            var party = Party(new[] { "a" }, new string[0]);
            var save = ExpeditionSave.Create(1, new[] { "a" }, new string[0], new string[0]);

            Assert.IsNull(party.Merge(save, RunEnd.Defeated, Now).SelectedSlots);
        }

        [Test]
        public void GetSavedSlotsOrDefault_WithASelectionThatNoLongerFits_UsesTheDefault()
        {
            var party = Party(new[] { "a", "b" }, new[] { "c" });
            var fallback = new int?[] { 0, 1, 2, null, null, null, null, null, null };

            party.StoreSelection(new int?[] { 0, 0, null, null, null, null, null, null, null });
            Assert.AreEqual(fallback, party.GetSavedSlotsOrDefault());

            party.StoreSelection(new int?[] { 5, null, null, null, null, null, null, null, null });
            Assert.AreEqual(fallback, party.GetSavedSlotsOrDefault());

            party.StoreSelection(new int?[] { 0, 1 });
            Assert.AreEqual(fallback, party.GetSavedSlotsOrDefault());
        }

        [Test]
        public void Slots_PlaceOnATakenSlot_SendsThePreviousOccupantBack()
        {
            var slots = new int?[] { 0, 1, null, null, null, null, null, null, null };

            var result = ExpeditionSlots.DropCharacterIntoPosition(slots, 0, 5);

            Assert.AreEqual(new int?[] { 5, 1, null, null, null, null, null, null, null }, result);
            Assert.AreEqual(0, slots[0]);
        }

        [Test]
        public void Slots_PlaceAPositionAlreadyInASlot_MovesIt()
        {
            var slots = new int?[] { 0, 1, null, null, null, null, null, null, null };

            Assert.AreEqual(new int?[] { null, 1, 0, null, null, null, null, null, null }, ExpeditionSlots.DropCharacterIntoPosition(slots, 2, 0));
        }

        [Test]
        public void Slots_MoveToAnEmptySlotAndOntoATakenOne()
        {
            var slots = new int?[] { 0, 1, null, null, null, null, null, null, null };

            Assert.AreEqual(new int?[] { null, 1, 0, null, null, null, null, null, null }, ExpeditionSlots.SwapCharactersPosition(slots, 0, 2));
            Assert.AreEqual(new int?[] { 1, 0, null, null, null, null, null, null, null }, ExpeditionSlots.SwapCharactersPosition(slots, 0, 1));
            Assert.AreEqual(slots, ExpeditionSlots.SwapCharactersPosition(slots, 2, 0));
        }

        [Test]
        public void Slots_Remove_EmptiesTheSlot()
        {
            var slots = new int?[] { 0, 1, null, null, null, null, null, null, null };

            Assert.AreEqual(new int?[] { 0, null, null, null, null, null, null, null, null }, ExpeditionSlots.RemoveCharacterFromPositionToSidebar(slots, 1));
        }

        [Test]
        public void Slots_CanStartExpedition_NeedsSomethingInSlotsOneToThree()
        {
            Assert.IsFalse(ExpeditionSlots.CanStartExpedition(new int?[] { null, null, null, 0, 1, null, null, null, null }));
            Assert.IsTrue(ExpeditionSlots.CanStartExpedition(new int?[] { null, null, 2, 0, null, null, null, null, null }));
            Assert.IsFalse(ExpeditionSlots.CanStartExpedition(ExpeditionSlots.CreateDefaultSlots(0)));
        }

        [Test]
        public void Merge_Returned_PutsTheExpeditionPartyFirstWithRecruitsAndThenCamp()
        {
            var party = Party(new[] { "Eagle", "Karakal" }, new[] { "Hyena" });
            var save = ExpeditionSave.Create(3, new[] { "Eagle", "Karakal" }, new[] { "Karakal" }, new[] { "Fox", "Eagle" });

            var merged = party.Merge(save, RunEnd.Extracted, Now);

            Assert.AreEqual(new[] { "Karakal" }, merged.Lineup);
            Assert.AreEqual(new[] { "Fox", "Eagle", "Hyena" }, merged.Bench);
            Assert.AreEqual(3, merged.LastFinishedRunId);
        }

        [Test]
        public void Merge_Defeated_KeepsOnlyTheCamp()
        {
            var party = Party(new[] { "Eagle", "Karakal" }, new[] { "Hyena" });
            var save = ExpeditionSave.Create(1, new[] { "Eagle", "Karakal" }, new string[0], new string[0]);

            var merged = party.Merge(save, RunEnd.Defeated, Now);

            Assert.AreEqual(0, merged.Lineup.Count);
            Assert.AreEqual(new[] { "Hyena" }, merged.Bench);
        }

        [Test]
        public void Merge_Defeated_WithEveryoneDeparted_LeavesAnEmptyParty()
        {
            var party = Party(new[] { "Eagle" }, new[] { "Hyena" }, 4);
            var save = ExpeditionSave.Create(5, new[] { "Eagle", "Hyena" }, new string[0], new string[0]);

            var merged = party.Merge(save, RunEnd.Defeated, Now);

            Assert.IsTrue(merged.IsEmpty);
            Assert.AreEqual(5, merged.LastFinishedRunId);
        }

        [Test]
        public void Merge_Left_DropsRecruitsAndKeepsLossesLost()
        {
            var party = Party(new[] { "Eagle", "Karakal" }, new[] { "Hyena" });
            var save = ExpeditionSave.Create(2, new[] { "Eagle", "Karakal", "Hyena" }, new[] { "Hyena" }, new[] { "Fox", "Karakal" });

            var merged = party.Merge(save, RunEnd.Left, Now);

            Assert.AreEqual(new[] { "Hyena" }, merged.Lineup);
            Assert.AreEqual(new[] { "Karakal" }, merged.Bench);
        }

        [Test]
        public void Merge_Left_RightAfterGo_GivesTheCrewBackUnchanged()
        {
            var party = Party(new[] { "Eagle", "Karakal" }, new[] { "Hyena" });
            var save = ExpeditionSave.Create(1, new[] { "Eagle", "Karakal", "Hyena" }, new[] { "Eagle", "Karakal" }, new[] { "Hyena" });

            var merged = party.Merge(save, RunEnd.Left, Now);

            Assert.AreEqual(new[] { "Eagle", "Karakal" }, merged.Lineup);
            Assert.AreEqual(new[] { "Hyena" }, merged.Bench);
        }

        [Test]
        public void Merge_Left_WithADuplicateRecruit_OnlyTheExtraCopyDrops()
        {
            var party = Party(new[] { "Eagle" }, new string[0]);
            var save = ExpeditionSave.Create(1, new[] { "Eagle" }, new[] { "Eagle" }, new[] { "Eagle" });

            var merged = party.Merge(save, RunEnd.Left, Now);

            Assert.AreEqual(new[] { "Eagle" }, merged.Lineup);
            Assert.AreEqual(0, merged.Bench.Count);
        }

        [Test]
        public void Merge_Returned_WithDuplicates_RemovesDepartedCopiesPerIdOnly()
        {
            var party = Party(new[] { "Eagle", "Eagle" }, new[] { "Eagle" });
            var save = ExpeditionSave.Create(1, new[] { "Eagle" }, new[] { "Eagle" }, new string[0]);

            var merged = party.Merge(save, RunEnd.Extracted, Now);

            Assert.AreEqual(new[] { "Eagle" }, merged.Lineup);
            Assert.AreEqual(new[] { "Eagle", "Eagle" }, merged.Bench);
        }

        [Test]
        public void Merge_DoesNotChangeTheOriginalParty()
        {
            var party = Party(new[] { "Eagle" }, new[] { "Hyena" });
            var save = ExpeditionSave.Create(1, new[] { "Eagle" }, new[] { "Eagle", "Fox" }, new string[0]);

            party.Merge(save, RunEnd.Extracted, Now);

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
