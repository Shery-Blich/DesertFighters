using System.Linq;
using DesertFighters.Data;
using NUnit.Framework;

namespace DesertFighters.Tests
{
    public class DataLayerTests
    {
        private static string Errors(CharacterRepository repository)
        {
            return string.Join("\n", repository.Errors);
        }

        [Test]
        public void ShippedCharacterFiles_AreAllValid()
        {
            var repository = TestBattle.ShippedRepository();

            Assert.IsTrue(repository.IsValid, Errors(repository));
            Assert.IsTrue(repository.Contains("scorpion"));
        }

        [Test]
        public void ValidCharacter_ParsesAllFields()
        {
            var repository = TestBattle.Repository(TestBattle.Character(
                "bee", 4, 2,
                TestBattle.Ability("OnHurt", "RandomEnemy", TestBattle.DamageEffect(1), 2)));
            var bee = repository.Get("bee");

            Assert.AreEqual(4, bee.Hp);
            Assert.AreEqual(2, bee.Atk);
            Assert.AreEqual(TriggerType.OnHurt, bee.Abilities[0].Trigger);
            Assert.AreEqual(TargetType.RandomEnemy, bee.Abilities[0].Target.Type);
            Assert.AreEqual(2, bee.Abilities[0].Target.Count);
            Assert.AreEqual(EffectType.Damage, bee.Abilities[0].Effect.Type);
        }

        [Test]
        public void NullAbilities_AreTreatedAsNoAbilities()
        {
            var repository = TestBattle.Repository("{ \"displayName\": \"A\", \"hp\": 1, \"atk\": 1, \"abilities\": null }");

            Assert.AreEqual(0, repository.Get("file0").Abilities.Count);
        }

        [TestCase("{ \"displayName\": \"A\", \"hp\": 1, \"atak\": 2 }", "atak", TestName = "UnknownField")]
        [TestCase("{ \"id\": \"a\", \"displayName\": \"A\", \"hp\": 1, \"atk\": 1 }", "'id'", TestName = "IdFieldIsNotAllowed")]
        [TestCase("{ \"displayName\": \"A\", \"hp\": 1 }", "atk", TestName = "MissingField")]
        [TestCase("{ not json", "file0.json", TestName = "BrokenJson")]
        [TestCase("{ \"displayName\": \"A\", \"hp\": 0, \"atk\": 1 }", "'hp' must be at least 1", TestName = "ZeroHp")]
        [TestCase("{ \"displayName\": \"A\", \"hp\": 1, \"atk\": 0 }", "'atk' must be at least 1", TestName = "ZeroAtk")]
        [TestCase("{ \"displayName\": \" \", \"hp\": 1, \"atk\": 1 }", "'displayName'", TestName = "BlankDisplayName")]
        [TestCase("{ \"displayName\": \"A\", \"hp\": 1, \"atk\": 1, \"abilities\": [{ \"trigger\": \"OnSpawn\", \"target\": null, \"effect\": { \"type\": \"Buff\", \"hp\": 1 } }] }", "target", TestName = "NullTarget")]
        [TestCase("{ \"displayName\": \"A\", \"hp\": 1, \"atk\": 1, \"abilities\": [{ \"trigger\": \"OnSpawn\", \"target\": { \"type\": \"Self\" }, \"effect\": null }] }", "effect", TestName = "NullEffect")]
        public void BadFile_IsReportedWithFileAndField(string json, string expected)
        {
            var repository = TestBattle.Load(json);

            Assert.IsFalse(repository.IsValid);
            StringAssert.Contains(expected, Errors(repository));
            StringAssert.Contains("file0.json", repository.Errors[0]);
        }

        [TestCase("OnDeth", "Self", "{ \"type\": \"Buff\", \"hp\": 1 }", "OnDeth", TestName = "MisspelledTrigger")]
        [TestCase("9", "Self", "{ \"type\": \"Buff\", \"hp\": 1 }", "trigger", TestName = "NumericTrigger")]
        [TestCase("OnSpawn", "Self", "{ \"type\": 7, \"hp\": 1 }", "effect.type", TestName = "NumericEffect")]
        [TestCase("OnSpawn", "Self", "{ \"type\": \"Damage\", \"hp\": 0, \"atk\": 0 }", "do nothing", TestName = "NoOpDamage")]
        [TestCase("OnSpawn", "Self", "{ \"type\": \"Damage\", \"hp\": -1 }", "negative", TestName = "NegativeDamage")]
        [TestCase("OnSpawn", "RandomEnemy", "{ \"type\": \"Buff\", \"hp\": 1 }", "count", TestName = "RandomCountZero")]
        [TestCase("OnDeath", "Self", "{ \"type\": \"Summon\", \"summonId\": \"ghost\", \"summonCount\": 1, \"hp\": 1, \"atk\": 1 }", "ghost", TestName = "UnknownSummonId")]
        [TestCase("OnDeath", "AllEnemies", "{ \"type\": \"Summon\", \"summonId\": \"a\", \"summonCount\": 1, \"hp\": 1, \"atk\": 1 }", "Self", TestName = "SummonWithNonSelfTarget")]
        [TestCase("OnDeath", "Self", "{ \"type\": \"Summon\", \"summonId\": \"a\", \"summonCount\": 0, \"hp\": 1, \"atk\": 1 }", "summonCount", TestName = "SummonCountZero")]
        [TestCase("OnDeath", "Self", "{ \"type\": \"Summon\", \"summonId\": \"a\", \"summonCount\": 1, \"hp\": 1, \"atk\": 0 }", "atk", TestName = "SummonZeroAtk")]
        public void BadAbility_IsReported(string trigger, string target, string effect, string expected)
        {
            var count = target == "RandomEnemy" ? 0 : 1;
            var repository = TestBattle.Load(TestBattle.Character("a", 1, 1, TestBattle.Ability(trigger, target, effect, count)));

            Assert.IsFalse(repository.IsValid);
            StringAssert.Contains(expected, Errors(repository));
        }

        [Test]
        public void IdIsTheFileName_IgnoringCase()
        {
            var repository = TestBattle.Repository(("Beetle.json", "{ \"displayName\": \"Beetle\", \"hp\": 1, \"atk\": 1 }"));

            Assert.AreEqual("Beetle", repository.Get("beetle").Id);
            CollectionAssert.AreEqual(new[] { "Beetle" }, repository.Ids);
        }

        [Test]
        public void FileNamesDifferingOnlyInCase_AreReportedAsError()
        {
            var repository = TestBattle.Load(TestBattle.Character("a", 1, 1), TestBattle.Character("A", 2, 2));

            Assert.IsFalse(repository.IsValid);
            StringAssert.Contains("already used", Errors(repository));
        }

        [Test]
        public void AnyError_LeavesTheRepositoryEmpty()
        {
            var repository = TestBattle.Load(TestBattle.Character("good", 1, 1), TestBattle.Character("bad", 0, 1));

            Assert.IsFalse(repository.IsValid);
            Assert.IsFalse(repository.Contains("good"));
            Assert.IsFalse(repository.Contains("bad"));
        }
    }
}
