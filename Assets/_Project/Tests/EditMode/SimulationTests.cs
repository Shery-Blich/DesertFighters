using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;
using DesertFighters.Simulation;
using NUnit.Framework;

namespace DesertFighters.Tests
{
    public class SimulationTests
    {
        private const int TIMEOUT_MS = 5000;

        private static readonly string[] NONE = new string[0];

        [Test, Timeout(TIMEOUT_MS)]
        public void ShippedScorpionMirror_FinishesWithAResult()
        {
            var script = TestBattle.Run(
                TestBattle.ShippedRepository(),
                new[] { "scorpion", "scorpion", "scorpion" },
                new[] { "scorpion", "scorpion", "scorpion" });

            Assert.IsFalse(script.HasError, script.Error);
            Assert.IsInstanceOf<BattleEndedCommand>(script.Commands.Last());
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void SameSeedAndSetup_ProduceIdenticalScripts()
        {
            var repository = TestBattle.ShippedRepository();
            var lineup = new[] { "scorpion", "scorpion", "scorpion" };

            var first = TestBattle.Dump(TestBattle.Run(repository, lineup, lineup, 42));
            var second = TestBattle.Dump(TestBattle.Run(repository, lineup, lineup, 42));

            Assert.AreEqual(first, second);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void EqualSlotTriggersOfBothTeams_ResolveTogetherInOneStep_WithoutRandomness()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("pinger", 5, 1, TestBattle.Ability("OnSpawn", "Self", TestBattle.BuffEffect(1))));

            var script = TestBattle.Run(repository, new[] { "pinger" }, new[] { "pinger" }, 1);
            var triggered = TestBattle.Commands<AbilityTriggeredCommand>(script);

            Assert.AreEqual(2, triggered.Count);
            Assert.AreEqual(triggered[0].Step, triggered[1].Step);
            Assert.AreEqual(TestBattle.Dump(script), TestBattle.Dump(TestBattle.Run(repository, new[] { "pinger" }, new[] { "pinger" }, 2)), "trigger order must not depend on the seed");
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void OnAttackAbilities_ResolveBeforeOnHurtAbilities()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("fighter", 10, 1,
                    TestBattle.Ability("OnHurt", "Self", TestBattle.BuffEffect(0, 1)),
                    TestBattle.Ability("OnAttack", "Self", TestBattle.BuffEffect(1))),
                TestBattle.Character("tank", 10, 1));

            var script = TestBattle.Run(repository, new[] { "fighter" }, new[] { "tank" });
            var triggered = TestBattle.Commands<AbilityTriggeredCommand>(script);

            Assert.AreEqual(TriggerType.OnAttack, triggered[0].Trigger);
            Assert.AreEqual(TriggerType.OnHurt, triggered[1].Trigger);
            Assert.Less(triggered[0].Step, triggered[1].Step);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void DyingUnit_StaysUntilItsOnDeathResolves_ThenDiesAndTeamClosesUpInOneStep()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("bomber", 1, 1, TestBattle.Ability("OnDeath", "AllEnemies", TestBattle.DamageEffect(1))),
                TestBattle.Character("tank", 20, 1),
                TestBattle.Character("hitter", 20, 9));

            var script = TestBattle.Run(repository, new[] { "bomber", "tank" }, new[] { "hitter" });
            var onDeath = TestBattle.Commands<AbilityTriggeredCommand>(script).Single(command => command.SourceId == 0);
            var died = TestBattle.Commands<UnitDiedCommand>(script).First(command => command.UnitId == 0);
            var reposition = TestBattle.Commands<TeamRepositionedCommand>(script).First(command => command.Team == TeamTypeEnum.Player);

            Assert.AreEqual(TriggerType.OnDeath, onDeath.Trigger);
            Assert.AreEqual(onDeath.Step + 1, died.Step, "dies in the step right after its last ability");
            Assert.AreEqual(died.Step, reposition.Step);
            Assert.AreEqual(new[] { 1 }, reposition.OrderedUnitIds.ToArray());
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void UnitWithNothingPending_DiesRightAfterTheKillingStep()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("duelist", 2, 2),
                TestBattle.Character("tank", 20, 1));

            var script = TestBattle.Run(repository, new[] { "duelist", "tank" }, new[] { "duelist", "tank" });
            var attackStep = TestBattle.Commands<AttackCommand>(script).First().Step;
            var died = TestBattle.Commands<UnitDiedCommand>(script).Where(command => command.UnitId == 0 || command.UnitId == 2).ToList();

            Assert.AreEqual(2, died.Count);
            Assert.IsTrue(died.All(command => command.Step == attackStep + 1), "both fronts die together right after the exchange");
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void SpawnTriggers_ResolveFrontMostSlotFirst()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("pinger", 5, 1, TestBattle.Ability("OnSpawn", "Self", TestBattle.BuffEffect(1))));

            var script = TestBattle.Run(repository, new[] { "pinger", "pinger" }, new[] { "pinger" });
            var order = TestBattle.Commands<AbilityTriggeredCommand>(script).Select(command => command.SourceId).ToList();

            Assert.AreEqual(3, order.Count);
            Assert.AreEqual(1, order[2], "unit id 1 is the player's second slot and must resolve last");
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void FrontUnitsAttackSimultaneously_InOneStep_AndCanBothDie()
        {
            var repository = TestBattle.Repository(TestBattle.Character("duelist", 2, 2));

            var script = TestBattle.Run(repository, new[] { "duelist" }, new[] { "duelist" });
            var damaged = TestBattle.Commands<StatChangedCommand>(script);

            Assert.AreEqual(BattleResult.Draw, script.Result);
            Assert.AreEqual(2, damaged.Count);
            Assert.AreEqual(damaged[0].Step, damaged[1].Step);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void UnitKilledByAHit_StillFiresOnHurtForThatHit()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("avenger", 1, 1, TestBattle.Ability("OnHurt", "AllEnemies", TestBattle.DamageEffect(1))),
                TestBattle.Character("brute", 5, 3));

            var script = TestBattle.Run(repository, new[] { "avenger" }, new[] { "brute" });
            var retaliation = TestBattle.Commands<StatChangedCommand>(script).Single(command => command.SourceId == 0 && command.TargetId == 1 && command.ResultHp == 3);

            Assert.IsNotNull(retaliation);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void AttackerKilledInTheSameExchange_StillFiresOnAttack()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("stinger", 1, 1, TestBattle.Ability("OnAttack", "AllEnemies", TestBattle.DamageEffect(1))),
                TestBattle.Character("brute", 5, 3));

            var script = TestBattle.Run(repository, new[] { "stinger" }, new[] { "brute" });

            Assert.AreEqual(1, TestBattle.Commands<AbilityTriggeredCommand>(script).Count(command => command.SourceId == 0 && command.Trigger == TriggerType.OnAttack));
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void FaintedUnit_IsNotTargetedAndDoesNotRetrigger()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("pinger", 1, 1, TestBattle.Ability("OnHurt", "AllEnemies", TestBattle.DamageEffect(1))),
                TestBattle.Character("striker", 10, 1, TestBattle.Ability("OnAttack", "FrontEnemy", TestBattle.DamageEffect(1))));

            var script = TestBattle.Run(repository, new[] { "striker" }, new[] { "pinger" });
            var pingerHurtTriggers = TestBattle.Commands<AbilityTriggeredCommand>(script).Count(command => command.SourceId == 1 && command.Trigger == TriggerType.OnHurt);

            Assert.AreEqual(1, pingerHurtTriggers);
            Assert.AreEqual(BattleResult.PlayerWins, script.Result);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void SelfDamageAndZeroHpDamage_DoNotTriggerOnHurt()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("masochist", 5, 1,
                    TestBattle.Ability("OnSpawn", "Self", TestBattle.DamageEffect(1)),
                    TestBattle.Ability("OnHurt", "Self", TestBattle.BuffEffect(1))),
                TestBattle.Character("debuffer", 3, 1, TestBattle.Ability("OnSpawn", "AllEnemies", TestBattle.DamageEffect(0, 1))),
                TestBattle.Character("target", 5, 2, TestBattle.Ability("OnHurt", "Self", TestBattle.BuffEffect(1))));

            var selfDamage = TestBattle.Run(repository, new[] { "masochist" }, new[] { "target" });
            var atkOnly = TestBattle.Run(repository, new[] { "debuffer" }, new[] { "target" });

            Assert.AreEqual(0, HurtTriggersBeforeFirstAttack(selfDamage), "self-damage is not hurt");
            Assert.AreEqual(0, HurtTriggersBeforeFirstAttack(atkOnly), "an atk-only debuff is not hurt");
        }

        private static int HurtTriggersBeforeFirstAttack(BattleScript script)
        {
            var firstAttackStep = TestBattle.Commands<AttackCommand>(script).First().Step;
            return TestBattle.Commands<AbilityTriggeredCommand>(script).Count(command => command.Trigger == TriggerType.OnHurt && command.Step < firstAttackStep);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void AtkNeverDropsBelowZero()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("debuffer", 5, 1, TestBattle.Ability("OnSpawn", "AllEnemies", TestBattle.DamageEffect(0, 5))),
                TestBattle.Character("target", 5, 1));

            var script = TestBattle.Run(repository, new[] { "debuffer" }, new[] { "target" });

            Assert.AreEqual(0, TestBattle.Commands<StatChangedCommand>(script)[0].ResultAtk);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void DeadSourceSummon_TakesItsSlot_AndRepositionsTheTeam()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("mother", 1, 1, TestBattle.Ability("OnDeath", "Self", TestBattle.SummonEffect("child", 2, 2, 1))),
                TestBattle.Character("child", 9, 9, TestBattle.Ability("OnSpawn", "Self", TestBattle.BuffEffect(1))),
                TestBattle.Character("tank", 20, 1),
                TestBattle.Character("hitter", 9, 9));

            var script = TestBattle.Run(repository, new[] { "mother", "tank" }, new[] { "hitter" });
            var spawned = TestBattle.Commands<UnitSpawnedCommand>(script).Where(command => command.SummonerId == 0).ToList();
            var reposition = TestBattle.Commands<TeamRepositionedCommand>(script).First(command => command.Team == TeamTypeEnum.Player && command.OrderedUnitIds.Count == 3);

            Assert.AreEqual(2, spawned.Count);
            Assert.AreEqual(2, spawned[0].Hp, "summon takes the effect's X/Y, not the definition's");
            Assert.AreEqual(1, spawned[0].Atk);
            Assert.AreEqual(new[] { spawned[0].UnitId, spawned[1].UnitId, 1 }, reposition.OrderedUnitIds.ToArray());
            Assert.IsTrue(TestBattle.Commands<AbilityTriggeredCommand>(script).Any(command => command.SourceId == spawned[0].UnitId && command.Trigger == TriggerType.OnSpawn));
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void LivingSourceSummon_GoesDirectlyInFront()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("caller", 5, 1, TestBattle.Ability("OnSpawn", "Self", TestBattle.SummonEffect("child", 1, 2, 2))),
                TestBattle.Character("child", 5, 1),
                TestBattle.Character("tank", 50, 1));

            var script = TestBattle.Run(repository, new[] { "caller" }, new[] { "tank" });
            var reposition = TestBattle.Commands<TeamRepositionedCommand>(script).First(command => command.Team == TeamTypeEnum.Player);

            Assert.AreEqual(new[] { 2, 0 }, reposition.OrderedUnitIds.ToArray(), "child (id 2) sits in front of caller (id 0)");
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void SummonsStopAtTeamCapacity()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("mother", 1, 1, TestBattle.Ability("OnDeath", "Self", TestBattle.SummonEffect("child", 3, 1, 1))),
                TestBattle.Character("child", 1, 1),
                TestBattle.Character("tank", 20, 1),
                TestBattle.Character("hitter", 9, 9));

            var script = TestBattle.Run(
                repository,
                new[] { "mother", "tank", "tank", "tank", "tank" },
                new[] { "hitter" },
                1,
                5);

            Assert.AreEqual(1, TestBattle.Commands<UnitSpawnedCommand>(script).Count(command => command.SummonerId == 0));
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void NoValidTargets_SkipsTheActivationEntirely()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("lonely", 5, 1, TestBattle.Ability("OnSpawn", "AllyAhead", TestBattle.BuffEffect(1))),
                TestBattle.Character("tank", 5, 1));

            var script = TestBattle.Run(repository, new[] { "lonely" }, new[] { "tank" });

            Assert.AreEqual(0, TestBattle.Commands<AbilityTriggeredCommand>(script).Count);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void RandomCountLargerThanPool_TakesEveryone_AndAllAlliesExcludesSelf()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("sniper", 5, 1, TestBattle.Ability("OnSpawn", "RandomEnemy", TestBattle.DamageEffect(1), 5)),
                TestBattle.Character("buffer", 5, 1, TestBattle.Ability("OnSpawn", "AllAllies", TestBattle.BuffEffect(1))),
                TestBattle.Character("tank", 10, 1));

            var sniper = TestBattle.Run(repository, new[] { "sniper" }, new[] { "tank", "tank" });
            var buffer = TestBattle.Run(repository, new[] { "buffer", "tank" }, new[] { "tank" });

            var firstAttackStep = TestBattle.Commands<AttackCommand>(sniper).First().Step;
            Assert.AreEqual(2, TestBattle.Commands<StatChangedCommand>(sniper).Count(command => command.SourceId == 0 && command.Step < firstAttackStep));
            var buffed = TestBattle.Commands<StatChangedCommand>(buffer).Where(command => command.HpAmount > 0).ToList();
            Assert.AreEqual(1, buffed.Count);
            Assert.AreEqual(1, buffed[0].TargetId);
        }

        [Test]
        public void InvalidSetups_ReturnErrorsInsteadOfThrowing()
        {
            var repository = TestBattle.Repository(TestBattle.Character("tank", 5, 1));

            var unknown = TestBattle.Run(repository, new[] { "ghost" }, new[] { "tank" });
            var empty = TestBattle.Run(repository, NONE, new[] { "tank" });
            var tooMany = TestBattle.Run(repository, Enumerable.Repeat("tank", 6).ToArray(), new[] { "tank" });

            Assert.IsTrue(unknown.HasError);
            StringAssert.Contains("ghost", unknown.Error);
            Assert.IsTrue(empty.HasError);
            Assert.IsTrue(tooMany.HasError);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void TeamCapacityIsConfigurable()
        {
            var repository = TestBattle.Repository(TestBattle.Character("tank", 5, 1));
            var tooMany = TestBattle.Run(repository, new[] { "tank", "tank", "tank" }, new[] { "tank" }, 1, 2);
            var fits = TestBattle.Run(repository, new[] { "tank", "tank" }, new[] { "tank" }, 1, 2);

            Assert.IsTrue(tooMany.HasError);
            Assert.IsFalse(fits.HasError);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void FaintedUnitWithNothingPending_LeavesAtOnce_FreeingRoomForALaterSummon()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("mother", 1, 1, TestBattle.Ability("OnDeath", "Self", TestBattle.SummonEffect("child", 2, 1, 1))),
                TestBattle.Character("victim", 1, 1),
                TestBattle.Character("child", 1, 1),
                TestBattle.Character("zapper", 5, 1, TestBattle.Ability("OnSpawn", "AllEnemies", TestBattle.DamageEffect(1))));
            var script = TestBattle.Run(repository, new[] { "victim", "mother" }, new[] { "zapper" }, 1, 2);
            var victimDied = TestBattle.Commands<UnitDiedCommand>(script).Single(command => command.UnitId == 0);
            var motherDied = TestBattle.Commands<UnitDiedCommand>(script).Single(command => command.UnitId == 1);
            var summon = TestBattle.Commands<AbilityTriggeredCommand>(script).Single(command => command.SourceId == 1);

            Assert.Less(victimDied.Step, summon.Step, "the victim dies before the mother's OnDeath");
            Assert.Less(summon.Step, motherDied.Step);
            Assert.AreEqual(2, TestBattle.Commands<UnitSpawnedCommand>(script).Count(command => command.SummonerId != -1), "both children fit in the freed slots");
        }

        [Test]
        public void FailedScript_HasNoResult()
        {
            var script = TestBattle.Run(TestBattle.Repository(TestBattle.Character("tank", 5, 1)), new[] { "ghost" }, new[] { "tank" });

            Assert.IsTrue(script.HasError);
            Assert.IsNull(script.Result);
        }
    }
}
