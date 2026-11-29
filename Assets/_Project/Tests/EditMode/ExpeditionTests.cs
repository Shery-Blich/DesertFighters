using System.IO;
using System.Linq;
using DesertFighters.Data;
using NUnit.Framework;

namespace DesertFighters.Tests
{
    public class ExpeditionTests
    {
        private static Expedition StartOfFive()
        {
            return Expedition.Start(new[] { "FennecFox", "Karakal", "FennecFox", "Eagle", "Hyena" }, new[] { 3, 0, 1 });
        }

        private static string[] Ids(System.Collections.Generic.IEnumerable<OwnedCharacter> entries)
        {
            return entries.Select(entry => entry.CharacterId).ToArray();
        }

        [Test]
        public void Start_PutsChosenIndicesInLineupInOrder_AndTheRestOnTheBench()
        {
            var expedition = StartOfFive();

            Assert.AreEqual(new[] { "Eagle", "FennecFox", "Karakal" }, Ids(expedition.Lineup));
            Assert.AreEqual(new[] { "FennecFox", "Hyena" }, Ids(expedition.Roster.Bench));
        }

        [Test]
        public void Start_GivesEveryInstanceItsOwnId()
        {
            var expedition = StartOfFive();
            var all = expedition.Lineup.Concat(expedition.Roster.Bench).Select(entry => entry.InstanceId).ToList();

            Assert.AreEqual(5, all.Distinct().Count());
            Assert.AreEqual(6, expedition.Roster.NextInstanceId);
        }

        [Test]
        public void Start_WithNoLineupIndices_PutsEverythingOnTheBench()
        {
            var expedition = Expedition.Start(new[] { "FennecFox", "Karakal" }, new int[0]);

            Assert.AreEqual(0, expedition.Lineup.Count);
            Assert.AreEqual(2, expedition.Roster.Bench.Count);
            Assert.IsFalse(expedition.IsOver);
        }

        [Test]
        public void Bench_IsSortedByCharacterId_ThenInstanceId()
        {
            var roster = new Roster();
            var queen = roster.Create("Hyena");
            var fox1 = roster.Create("FennecFox");
            var fox2 = roster.Create("FennecFox");
            var cool = roster.Create("Eagle");

            roster.Add(queen);
            roster.Add(fox2);
            roster.Add(cool);
            roster.Add(fox1);

            Assert.AreEqual(new[] { cool, fox1, fox2, queen }, roster.Bench.ToArray());
        }

        [Test]
        public void GetInsertIndex_MatchesWhereAddLands()
        {
            var roster = new Roster();
            roster.Add(roster.Create("FennecFox"));
            roster.Add(roster.Create("Karakal"));
            var entry = roster.Create("FennecFox");
            var predicted = roster.GetInsertIndex(entry);

            roster.Add(entry);

            Assert.AreEqual(predicted, roster.Bench.ToList().IndexOf(entry));
        }

        [Test]
        public void GetInsertIndex_CanIgnoreOneEntry()
        {
            var roster = new Roster();
            var cool = roster.Create("Eagle");
            roster.Add(cool);
            roster.Add(roster.Create("Karakal"));
            var entry = roster.Create("FennecFox");

            Assert.AreEqual(1, roster.GetInsertIndex(entry));
            Assert.AreEqual(0, roster.GetInsertIndex(entry, cool.InstanceId));
        }

        [Test]
        public void Take_RemovesByInstanceId_NotByCharacterId()
        {
            var roster = new Roster();
            var first = roster.Create("FennecFox");
            var second = roster.Create("FennecFox");
            roster.Add(first);
            roster.Add(second);

            var taken = roster.Take(second.InstanceId);

            Assert.AreSame(second, taken);
            Assert.AreEqual(new[] { first }, roster.Bench.ToArray());
            Assert.IsNull(roster.Take(second.InstanceId));
        }

        [Test]
        public void SetLineup_ReplacesTheSavedLineup()
        {
            var expedition = StartOfFive();
            var entry = expedition.Roster.Bench[0];

            expedition.SetLineup(new[] { entry });

            Assert.AreEqual(new[] { entry }, expedition.Lineup.ToArray());
        }

        [Test]
        public void Win_AddsNewInstancesToTheBench()
        {
            var expedition = StartOfFive();

            expedition.Win(new[] { "Karakal", "Karakal" });

            Assert.AreEqual(4, expedition.Roster.Bench.Count);
            Assert.AreEqual(3, expedition.Lineup.Count);
            Assert.AreEqual(4, expedition.Roster.Bench.Select(entry => entry.InstanceId).Distinct().Count());
            Assert.AreEqual(8, expedition.Roster.NextInstanceId);
        }

        [Test]
        public void Lose_RemovesTheLineupAndKeepsTheBench()
        {
            var expedition = StartOfFive();

            expedition.Lose();

            Assert.AreEqual(0, expedition.Lineup.Count);
            Assert.AreEqual(2, expedition.Roster.Bench.Count);
            Assert.IsFalse(expedition.IsOver);
        }

        [Test]
        public void Expedition_Restore_KeepsTheGivenBenchOrder()
        {
            var expedition = Expedition.Restore(new[] { "Fox" }, new[] { "Hyena", "Eagle", "Karakal" });

            Assert.AreEqual(new[] { "Hyena", "Eagle", "Karakal" }, Ids(expedition.Roster.Bench));
        }

        [Test]
        public void Expedition_Restore_RestoresLineupAndBench()
        {
            var expedition = Expedition.Restore(new[] { "FennecFox", "Karakal" }, new[] { "Eagle" });

            Assert.AreEqual(2, expedition.Lineup.Count);
            Assert.AreEqual("FennecFox", expedition.Lineup[0].CharacterId);
            Assert.AreEqual("Karakal", expedition.Lineup[1].CharacterId);
            Assert.AreEqual(1, expedition.Roster.Bench.Count);
            Assert.AreEqual("Eagle", expedition.Roster.Bench[0].CharacterId);
            Assert.IsFalse(expedition.IsOver);
        }

        [Test]
        public void IsOver_WhenLostWithAnEmptyBench()
        {
            var expedition = Expedition.Start(new[] { "FennecFox", "Karakal" }, new[] { 0, 1 });

            Assert.IsFalse(expedition.IsOver);
            expedition.Lose();

            Assert.IsTrue(expedition.IsOver);
        }

        [Test]
        public void IsOver_IsFalseWhileEitherListHasACharacter()
        {
            var expedition = Expedition.Start(new[] { "FennecFox" }, new int[0]);

            Assert.IsFalse(expedition.IsOver);
            expedition.Win(new string[0]);
            Assert.IsFalse(expedition.IsOver);
        }

        [Test]
        public void SavedCharactersAccessor_SaveAndLoad_RoundTrips()
        {
            var path = Path.Combine(Path.GetTempPath(), "SavedCharactersTest.json");
            var accessor = new SavedCharactersAccessor(path);

            try
            {
                accessor.Save(SavedCharacters.From(Expedition.Restore(new[] { "bee", "ant" }, new[] { "wasp" })));

                Assert.IsTrue(accessor.TryLoad(out var loaded));
                Assert.AreEqual(new[] { "bee", "ant" }, loaded.Lineup);
                Assert.AreEqual(new[] { "wasp" }, loaded.Bench);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestCase("{ \"lineup\": null, \"bench\": [] }")]
        [TestCase("{ \"lineup\": [], \"bench\": null }")]
        public void SavedCharactersAccessor_TryLoad_RejectsASaveWithNullParts(string json)
        {
            var path = Path.Combine(Path.GetTempPath(), "SavedCharactersNullTest.json");
            var accessor = new SavedCharactersAccessor(path);

            try
            {
                File.WriteAllText(path, json);

                Assert.IsFalse(accessor.TryLoad(out var loaded));
                Assert.IsNull(loaded);
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
