using System.Linq;
using DesertFighters.Data;
using NUnit.Framework;

namespace DesertFighters.Tests
{
    public class CharacterWriterTests
    {
        private static CharacterDefinition FullCharacter()
        {
            return new CharacterDefinition
            {
                DisplayName = "Queen",
                Class = CharacterClass.Healer,
                Hp = 7,
                Atk = 3,
                Abilities =
                {
                    Described(Ability(TriggerType.OnDeath, TargetType.FirstAlly, new EffectDefinition { Type = EffectType.Heal, Hp = 2 }), "On death: heal the front friend 2 HP."),
                    Ability(TriggerType.OnAttack, TargetType.AllCharacters, new EffectDefinition { Type = EffectType.Damage, Hp = 1 }),
                    Ability(TriggerType.OnHurt, TargetType.FirstAlly, new EffectDefinition { Type = EffectType.Buff, Hp = 1, Atk = 2 }),
                    Ability(TriggerType.OnBattleStart, TargetType.FirstEnemy, new EffectDefinition { Type = EffectType.Push, Position = PushPosition.Second })
                }
            };
        }

        private static AbilityDefinition Ability(TriggerType trigger, TargetType target, EffectDefinition effect)
        {
            return new AbilityDefinition { Trigger = trigger, Target = new TargetDefinition { Type = target }, Effect = effect };
        }

        private static AbilityDefinition Described(AbilityDefinition ability, string description)
        {
            ability.Description = description;
            return ability;
        }

        private static CharacterRepository LoadQueen(string queenJson)
        {
            return TestBattle.Repository(("queen.json", queenJson));
        }

        [Test]
        public void WrittenCharacter_LoadsBackWithTheSameValues()
        {
            var written = FullCharacter();

            var loaded = LoadQueen(CharacterWriter.ToJson(written)).Get("queen");

            Assert.AreEqual(written.DisplayName, loaded.DisplayName);
            Assert.AreEqual(written.Class, loaded.Class);
            Assert.AreEqual(written.Hp, loaded.Hp);
            Assert.AreEqual(written.Atk, loaded.Atk);
            Assert.AreEqual(written.Abilities.Count, loaded.Abilities.Count);

            for (var i = 0; i < written.Abilities.Count; i++)
            {
                Assert.AreEqual(written.Abilities[i].Trigger, loaded.Abilities[i].Trigger);
                Assert.AreEqual(written.Abilities[i].Target.Type, loaded.Abilities[i].Target.Type);
                Assert.AreEqual(written.Abilities[i].Effect.Type, loaded.Abilities[i].Effect.Type);
                Assert.AreEqual(written.Abilities[i].Effect.Hp, loaded.Abilities[i].Effect.Hp);
                Assert.AreEqual(written.Abilities[i].Effect.Atk, loaded.Abilities[i].Effect.Atk);
                Assert.AreEqual(written.Abilities[i].Effect.Position, loaded.Abilities[i].Effect.Position);
                Assert.AreEqual(written.Abilities[i].Description, loaded.Abilities[i].Description);
            }
        }

        [Test]
        public void WrittenJson_IsStableWhenWrittenAgain()
        {
            var json = CharacterWriter.ToJson(FullCharacter());
            var again = CharacterWriter.ToJson(LoadQueen(json).Get("queen"));

            Assert.AreEqual(json, again);
        }

        [Test]
        public void DefaultAndUnusedFields_AreLeftOut()
        {
            var character = new CharacterDefinition
            {
                DisplayName = "Plain",
                Hp = 2,
                Atk = 2,
                Abilities = { Ability(TriggerType.OnBattleStart, TargetType.Self, new EffectDefinition { Type = EffectType.Damage, Hp = 1 }) }
            };

            var json = CharacterWriter.ToJson(character);

            StringAssert.DoesNotContain("class", json);
            StringAssert.DoesNotContain("\"atk\": 0", json);
            StringAssert.DoesNotContain("count", json);
            StringAssert.DoesNotContain("description", json);
            Assert.IsFalse(CharacterWriter.ToJson(new CharacterDefinition { DisplayName = "None", Hp = 1, Atk = 1 }).Contains("abilities"));
        }

        [Test]
        public void FieldsAreWrittenInAFixedOrder_Indented()
        {
            var json = CharacterWriter.ToJson(FullCharacter());
            var order = new[] { "\"displayName\"", "\"class\"", "\"hp\"", "\"atk\"", "\"abilities\"" }.Select(name => json.IndexOf(name, System.StringComparison.Ordinal)).ToArray();

            CollectionAssert.AreEqual(order.OrderBy(index => index).ToArray(), order);
            StringAssert.Contains("\n    \"displayName\"", json);
        }

        [Test]
        public void ShippedFiles_CanBeWrittenAndLoadedAgain()
        {
            var shipped = TestBattle.ShippedRepository();
            var files = shipped.Ids.Select(id => ($"{id}.json", CharacterWriter.ToJson(shipped.Get(id)))).ToArray();

            Assert.IsTrue(CharacterLoader.Load(files).IsValid);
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

        [Test]
        public void TryParse_OpensAnInvalidButReadableFile_AndReportsAnUnreadableOne()
        {
            var readable = CharacterLoader.TryParse("a.json", "{ \"displayName\": \"A\", \"hp\": 0, \"atk\": 1 }", out var character, out _);
            var unreadable = CharacterLoader.TryParse("b.json", "{ nope", out var none, out var error);

            Assert.IsTrue(readable);
            Assert.AreEqual(0, character.Hp);
            Assert.AreEqual("a", character.Id);
            Assert.IsFalse(unreadable);
            Assert.IsNull(none);
            StringAssert.Contains("b.json", error);
        }
    }
}
