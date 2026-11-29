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
            Assert.IsTrue(repository.Contains("Karakal"));
        }

        [Test]
        public void ValidCharacter_ParsesAllFields()
        {
            var repository = TestBattle.Repository(TestBattle.Character(
                "bee", 4, 2,
                TestBattle.Ability("OnHurt", "LastEnemy", TestBattle.DamageEffect(1))));
            var bee = repository.Get("bee");

            Assert.AreEqual(4, bee.Hp);
            Assert.AreEqual(2, bee.Atk);
            Assert.AreEqual(TriggerType.OnHurt, bee.Abilities[0].Trigger);
            Assert.AreEqual(TargetType.LastEnemy, bee.Abilities[0].Target.Type);
            Assert.AreEqual(EffectType.Damage, bee.Abilities[0].Effect.Type);
        }

        [Test]
        public void NullAbilities_AreTreatedAsNoAbilities()
        {
            var repository = TestBattle.Repository("{ \"displayName\": \"A\", \"hp\": 1, \"atk\": 1, \"abilities\": null }");

            Assert.AreEqual(0, repository.Get("file0").Abilities.Count);
        }

        [TestCase("{ \"displayName\": \"A\", \"hp\": 1, \"atak\": 2 }", "atak", TestName = "UnknownField")]
        [TestCase("{ \"displayName\": \"A\", \"hp\": 1 }", "atk", TestName = "MissingField")]
        [TestCase("{ not json", "file0.json", TestName = "BrokenJson")]
        [TestCase("{ \"displayName\": \"A\", \"hp\": 0, \"atk\": 1 }", "'hp' must be at least 1", TestName = "ZeroHp")]
        [TestCase("{ \"displayName\": \"A\", \"hp\": 1, \"atk\": 0 }", "'atk' must be at least 1", TestName = "ZeroAtk")]
        [TestCase("{ \"displayName\": \" \", \"hp\": 1, \"atk\": 1 }", "'displayName'", TestName = "BlankDisplayName")]
        [TestCase("{ \"displayName\": \"A\", \"hp\": 1, \"atk\": 1, \"abilities\": [{ \"trigger\": \"OnBattleStart\", \"target\": null, \"effect\": { \"type\": \"Buff\", \"hp\": 1 } }] }", "target", TestName = "NullTarget")]
        [TestCase("{ \"displayName\": \"A\", \"hp\": 1, \"atk\": 1, \"abilities\": [{ \"trigger\": \"OnBattleStart\", \"target\": { \"type\": \"Self\" }, \"effect\": null }] }", "effect", TestName = "NullEffect")]
        public void BadFile_IsReportedWithFileAndField(string json, string expected)
        {
            var repository = TestBattle.Load(json);

            Assert.IsFalse(repository.IsValid);
            StringAssert.Contains(expected, Errors(repository));
            StringAssert.Contains("file0.json", repository.Errors[0]);
        }

        [TestCase("OnDeth", "Self", "{ \"type\": \"Buff\", \"hp\": 1 }", "OnDeth", TestName = "MisspelledTrigger")]
        [TestCase("9", "Self", "{ \"type\": \"Buff\", \"hp\": 1 }", "trigger", TestName = "NumericTrigger")]
        [TestCase("OnBattleStart", "Self", "{ \"type\": 7, \"hp\": 1 }", "effect.type", TestName = "NumericEffect")]
        [TestCase("OnBattleStart", "Self", "{ \"type\": \"Damage\", \"hp\": 0, \"atk\": 0 }", "do nothing", TestName = "NoOpDamage")]
        [TestCase("OnBattleStart", "Self", "{ \"type\": \"Damage\", \"hp\": -1 }", "negative", TestName = "NegativeDamage")]
        [TestCase("OnBattleStart", "RandomEnemy", "{ \"type\": \"Buff\", \"hp\": 1 }", "a.json: abilities[0].target.type: 'RandomEnemy' is not a valid target type.", TestName = "RemovedRandomEnemyTarget")]
        [TestCase("OnBattleStart", "RandomAlly", "{ \"type\": \"Buff\", \"hp\": 1 }", "a.json: abilities[0].target.type: 'RandomAlly' is not a valid target type.", TestName = "RemovedRandomAllyTarget")]
        [TestCase("OnBattleStart", "FrontEnemy", "{ \"type\": \"Buff\", \"hp\": 1 }", "a.json: abilities[0].target.type: 'FrontEnemy' is not a valid target type.", TestName = "RenamedFrontEnemyTarget")]
        [TestCase("OnDeath", "Self", "{ \"type\": \"Buff\", \"hp\": 1 }", "a.json: abilities[0].target.type: an OnDeath ability cannot target Self.", TestName = "OnDeathCannotTargetSelf")]
        [TestCase("OnBattleStart", "Self", "{ \"type\": \"Heal\", \"hp\": 0 }", "a.json: abilities[0].effect: 'hp' is the amount healed and must be at least 1 (found 0).", TestName = "HealZeroHp")]
        [TestCase("OnBattleStart", "Self", "{ \"type\": \"Heal\", \"hp\": 2, \"atk\": 1 }", "a.json: abilities[0].effect: 'atk' must be 0 for a Heal (found 1); a Heal only restores hp.", TestName = "HealWithAtk")]
        [TestCase("OnBattleStart", "FirstEnemy", "{ \"type\": \"Push\" }", "a.json: abilities[0].effect: 'position' is required for a Push.", TestName = "PushWithoutPosition")]
        [TestCase("OnBattleStart", "FirstEnemy", "{ \"type\": \"Push\", \"position\": \"Third\", \"hp\": 1, \"atk\": 2 }", "a.json: abilities[0].effect: 'hp' and 'atk' must be 0 for a Push (found hp 1, atk 2); a Push only moves its target.", TestName = "PushWithHpAndAtk")]
        [TestCase("OnBattleStart", "AllEnemies", "{ \"type\": \"Push\", \"position\": \"Third\" }", "a.json: abilities[0].target.type: a Push needs a single target; 'AllEnemies' targets several units.", TestName = "PushWithMultiTarget")]
        [TestCase("OnBattleStart", "FirstEnemy", "{ \"type\": \"Push\", \"position\": \"Middle\" }", "a.json: abilities[0].effect.position: 'Middle' is not a valid push position.", TestName = "PushWithUnknownPosition")]
        [TestCase("OnBattleStart", "FirstEnemy", "{ \"type\": \"Push\", \"position\": \"Last\" }", "a.json: abilities[0].effect.position: 'Last' is not a valid push position.", TestName = "PushWithLastPosition")]
        [TestCase("OnBattleStart", "Self", "{ \"type\": \"Buff\", \"hp\": 1, \"position\": \"Third\" }", "a.json: abilities[0].effect: 'position' is only used by a Push.", TestName = "PositionOnNonPush")]
        public void BadAbility_IsReported(string trigger, string target, string effect, string expected)
        {
            var repository = TestBattle.Load(TestBattle.Character("a", 1, 1, TestBattle.Ability(trigger, target, effect)));

            Assert.IsFalse(repository.IsValid);
            StringAssert.Contains(expected, Errors(repository));
        }

        [Test]
        public void ValidPush_Loads()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("a", 1, 1, TestBattle.Ability("OnBattleStart", "FirstEnemy", TestBattle.PushEffect("Third"))));

            var effect = repository.Get("a").Abilities[0].Effect;

            Assert.AreEqual(EffectType.Push, effect.Type);
            Assert.AreEqual(PushPosition.Third, effect.Position);
        }

        [Test]
        public void UnknownField_IsReportedInPlainWords_WithFileAndPath()
        {
            var top = TestBattle.Load(("a.json", "{ \"displayName\": \"A\", \"hp\": 1, \"atk\": 1, \"atack\": 1 }"));
            var nested = TestBattle.Load(("b.json", "{ \"displayName\": \"B\", \"hp\": 1, \"atk\": 1, \"abilities\": [{ \"trigger\": \"OnBattleStart\", \"target\": { \"type\": \"Self\", \"count\": 1 }, \"effect\": { \"type\": \"Buff\", \"hp\": 1 } }] }"));

            Assert.AreEqual("a.json: 'atack' is not a known field.", top.Errors[0]);
            Assert.AreEqual("b.json: abilities[0].target: 'count' is not a known field.", nested.Errors[0]);
        }

        [Test]
        public void Class_IsReadWhenPresent_AndMissingMeansNone()
        {
            var repository = TestBattle.Repository(
                ("healer.json", "{ \"displayName\": \"H\", \"class\": \"Healer\", \"hp\": 1, \"atk\": 1 }"),
                ("plain.json", "{ \"displayName\": \"P\", \"hp\": 1, \"atk\": 1 }"));

            Assert.AreEqual(CharacterClass.Healer, repository.Get("healer").Class);
            Assert.IsNull(repository.Get("plain").Class);
        }

        [Test]
        public void InvalidClass_IsReportedWithFileAndField()
        {
            var repository = TestBattle.Load(("a.json", "{ \"displayName\": \"A\", \"class\": 9, \"hp\": 1, \"atk\": 1 }"));

            Assert.IsFalse(repository.IsValid);
            Assert.AreEqual("a.json: class: '9' is not a valid class.", repository.Errors[0]);
        }

        [Test]
        public void MisspelledEnumNames_AreReportedWithPathAndKind()
        {
            var cls = TestBattle.Load(("a.json", "{ \"displayName\": \"A\", \"class\": \"Wizard\", \"hp\": 1, \"atk\": 1 }"));
            var trigger = TestBattle.Load(TestBattle.Character("b", 1, 1, TestBattle.Ability("OnDeth", "Self", TestBattle.BuffEffect(1))));
            var effect = TestBattle.Load(TestBattle.Character("c", 1, 1, TestBattle.Ability("OnBattleStart", "Self", "{ \"type\": \"Poison\", \"hp\": 1 }")));

            Assert.AreEqual("a.json: class: 'Wizard' is not a valid class.", cls.Errors[0]);
            Assert.AreEqual("b.json: abilities[0].trigger: 'OnDeth' is not a valid trigger.", trigger.Errors[0]);
            Assert.AreEqual("c.json: abilities[0].effect.type: 'Poison' is not a valid effect type.", effect.Errors[0]);
        }

        [Test]
        public void MisspelledClass_IsReportedWithFile()
        {
            var repository = TestBattle.Load(("a.json", "{ \"displayName\": \"A\", \"class\": \"Wizard\", \"hp\": 1, \"atk\": 1 }"));

            Assert.IsFalse(repository.IsValid);
            StringAssert.Contains("a.json", repository.Errors[0]);
            StringAssert.Contains("Wizard", repository.Errors[0]);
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

        [Test]
        public void GetDefinitionOrPlaceholder_ReturnsTheFileCharacter_OrTheIdWithZeroStats()
        {
            var repository = TestBattle.Repository(TestBattle.Character("queen", 7, 3));

            Assert.AreEqual(7, repository.GetDefinitionOrPlaceholder("queen").Hp);

            var placeholder = repository.GetDefinitionOrPlaceholder("ghost");

            Assert.AreEqual("ghost", placeholder.Id);
            Assert.AreEqual("ghost", placeholder.DisplayName);
            Assert.AreEqual(0, placeholder.Hp);
            Assert.AreEqual(0, placeholder.Atk);
        }
    }
}
