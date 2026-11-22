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
                new[] { "Karakal", "Karakal", "Karakal" },
                new[] { "Karakal", "Karakal", "Karakal" });

            Assert.IsFalse(script.HasError, script.Error);
            Assert.IsInstanceOf<BattleEndedCommand>(script.Commands.Last());
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void SameSetup_ProducesIdenticalScripts()
        {
            var repository = TestBattle.ShippedRepository();
            var lineup = new[] { "Karakal", "snake", "Karakal" };

            var first = TestBattle.Dump(TestBattle.Run(repository, lineup, lineup));
            var second = TestBattle.Dump(TestBattle.Run(repository, lineup, lineup));

            Assert.AreEqual(first, second);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void OnAttackTriggersInSlotZero_StillShareOneStep()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("pinger", 5, 1, TestBattle.Ability("OnAttack", "Self", TestBattle.BuffEffect(0, 1))));

            var script = TestBattle.Run(repository, new[] { "pinger" }, new[] { "pinger" });
            var triggered = TestBattle.Commands<AbilityTriggeredCommand>(script).Where(command => command.Trigger == TriggerType.OnAttack).ToList();

            Assert.GreaterOrEqual(triggered.Count, 2);
            Assert.AreEqual(triggered[0].Step, triggered[1].Step);
            Assert.AreEqual(new[] { 0, 1 }, new[] { triggered[0].SourceId, triggered[1].SourceId }, "the player goes first");
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void OpeningSpawnTriggers_ResolveOnePerStep_PlayerFirstOnEqualSlots()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("pinger", 5, 1, TestBattle.Ability("OnBattleStart", "Self", TestBattle.BuffEffect(1))));

            var script = TestBattle.Run(repository, new[] { "pinger" }, new[] { "pinger" });
            var triggered = TestBattle.Commands<AbilityTriggeredCommand>(script);

            Assert.AreEqual(2, triggered.Count);
            Assert.AreNotEqual(triggered[0].Step, triggered[1].Step);
            Assert.AreEqual(0, triggered[0].SourceId);
            Assert.AreEqual(1, triggered[1].SourceId);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void MirroredOnHurtLoop_BreaksTheMirror_AfterTheAttackPair()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("eitan", 20, 1, TestBattle.Ability("OnHurt", "AllEnemies", TestBattle.DamageEffect(1))));

            var script = TestBattle.Run(repository, new[] { "eitan", "eitan" }, new[] { "eitan", "eitan" });
            var steps = TestBattle.Commands<AbilityTriggeredCommand>(script).GroupBy(command => command.Step).OrderBy(group => group.Key).Select(group => group.Count()).ToList();

            Assert.AreEqual(2, steps[0], "both attacked fronts react together");
            Assert.IsTrue(steps.Skip(1).All(count => count == 1), "every later activation has its own step");
            Assert.IsNotNull(script.Result);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void PingPong_ActivationsFollowTheQueueOrder()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("eitan", 20, 1, TestBattle.Ability("OnHurt", "AllEnemies", TestBattle.DamageEffect(1))));

            var script = TestBattle.Run(repository, new[] { "eitan", "eitan" }, new[] { "eitan", "eitan" });
            var sources = TestBattle.Commands<AbilityTriggeredCommand>(script).Select(command => command.SourceId).Take(6).ToArray();

            // Player units are ids 0 and 1, enemy units 2 and 3. The attack pair hurts all four; they then react slot by slot, player first.
            Assert.AreEqual(new[] { 0, 2, 0, 2, 1, 3 }, sources);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void FaintedUnit_StopsReactingMidLoop_ButItsOnDeathStillRuns()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("martyr", 3, 1,
                    TestBattle.Ability("OnHurt", "AllEnemies", TestBattle.DamageEffect(1)),
                    TestBattle.Ability("OnDeath", "AllEnemies", TestBattle.DamageEffect(1))),
                TestBattle.Character("sparring", 30, 1, TestBattle.Ability("OnHurt", "AllEnemies", TestBattle.DamageEffect(1))));

            var script = TestBattle.Run(repository, new[] { "martyr" }, new[] { "sparring" });
            var faintStep = TestBattle.Commands<StatChangedCommand>(script).First(command => command.TargetId == 0 && command.ResultHp == 0).Step;
            var triggered = TestBattle.Commands<AbilityTriggeredCommand>(script).Where(command => command.SourceId == 0).ToList();
            var onDeath = triggered.Single(command => command.Trigger == TriggerType.OnDeath);
            var died = TestBattle.Commands<UnitDiedCommand>(script).First(command => command.UnitId == 0);

            Assert.IsFalse(triggered.Any(command => command.Trigger == TriggerType.OnHurt && command.Step > faintStep));
            Assert.Greater(onDeath.Step, faintStep);
            Assert.AreEqual(onDeath.Step + 1, died.Step);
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
                TestBattle.Character("pinger", 5, 1, TestBattle.Ability("OnBattleStart", "Self", TestBattle.BuffEffect(1))));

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
        public void UnitKilledByTheAttack_DropsItsOnHurtAndOnAttack_ButStillFiresOnDeath()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("avenger", 1, 1,
                    TestBattle.Ability("OnAttack", "AllEnemies", TestBattle.DamageEffect(1)),
                    TestBattle.Ability("OnHurt", "AllEnemies", TestBattle.DamageEffect(1)),
                    TestBattle.Ability("OnDeath", "AllEnemies", TestBattle.DamageEffect(1))),
                TestBattle.Character("brute", 5, 3));

            var script = TestBattle.Run(repository, new[] { "avenger" }, new[] { "brute" });
            var triggered = TestBattle.Commands<AbilityTriggeredCommand>(script).Where(command => command.SourceId == 0).ToList();

            Assert.AreEqual(1, triggered.Count);
            Assert.AreEqual(TriggerType.OnDeath, triggered[0].Trigger);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void FaintedUnit_IsNotTargetedAndDoesNotRetrigger()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("pinger", 1, 1, TestBattle.Ability("OnHurt", "AllEnemies", TestBattle.DamageEffect(1))),
                TestBattle.Character("striker", 10, 1, TestBattle.Ability("OnAttack", "FirstEnemy", TestBattle.DamageEffect(1))));

            var script = TestBattle.Run(repository, new[] { "striker" }, new[] { "pinger" });
            var pingerHurtTriggers = TestBattle.Commands<AbilityTriggeredCommand>(script).Count(command => command.SourceId == 1 && command.Trigger == TriggerType.OnHurt);

            Assert.AreEqual(0, pingerHurtTriggers);
            Assert.AreEqual(BattleResult.PlayerWins, script.Result);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void SelfDamageAndZeroHpDamage_DoNotTriggerOnHurt()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("masochist", 5, 1,
                    TestBattle.Ability("OnBattleStart", "Self", TestBattle.DamageEffect(1)),
                    TestBattle.Ability("OnHurt", "Self", TestBattle.BuffEffect(1))),
                TestBattle.Character("debuffer", 3, 1, TestBattle.Ability("OnBattleStart", "AllEnemies", TestBattle.DamageEffect(0, 1))),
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
                TestBattle.Character("debuffer", 5, 1, TestBattle.Ability("OnBattleStart", "AllEnemies", TestBattle.DamageEffect(0, 5))),
                TestBattle.Character("target", 5, 1));

            var script = TestBattle.Run(repository, new[] { "debuffer" }, new[] { "target" });

            Assert.AreEqual(0, TestBattle.Commands<StatChangedCommand>(script)[0].ResultAtk);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void NoValidTargets_SkipsTheActivationEntirely()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("lonely", 5, 1, TestBattle.Ability("OnBattleStart", "AllyAhead", TestBattle.BuffEffect(1))),
                TestBattle.Character("tank", 5, 1));

            var script = TestBattle.Run(repository, new[] { "lonely" }, new[] { "tank" });

            Assert.AreEqual(0, TestBattle.Commands<AbilityTriggeredCommand>(script).Count);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void AllAlliesExcludesTheSource()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("buffer", 5, 1, TestBattle.Ability("OnBattleStart", "AllAllies", TestBattle.BuffEffect(1))),
                TestBattle.Character("tank", 10, 1));

            var script = TestBattle.Run(repository, new[] { "buffer", "tank" }, new[] { "tank" });
            var buffed = TestBattle.Commands<StatChangedCommand>(script).Where(command => command.HpAmount > 0).ToList();

            Assert.AreEqual(1, buffed.Count);
            Assert.AreEqual(1, buffed[0].TargetId);
        }

        /// <summary>Runs a battle where the caster (one OnBattleStart buff on the given target) stands among tanks. Returns the ids of the units it buffed, in buff order, before the first attack.</summary>
        private static List<int> SpawnBuffTargets(string target, string[] player, string[] enemy, int casterId)
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("caster", 50, 1, TestBattle.Ability("OnBattleStart", target, TestBattle.BuffEffect(1))),
                TestBattle.Character("tank", 50, 1));

            return BuffTargetsBeforeFirstAttack(TestBattle.Run(repository, player, enemy), casterId);
        }

        private static List<int> BuffTargetsBeforeFirstAttack(BattleScript script, int sourceId)
        {
            var firstAttackStep = TestBattle.Commands<AttackCommand>(script).First().Step;

            return TestBattle.Commands<StatChangedCommand>(script)
                .Where(command => command.SourceId == sourceId && command.Step < firstAttackStep)
                .Select(command => command.TargetId)
                .ToList();
        }

        [TestCase("FirstAlly", new[] { "tank", "caster", "tank" }, 1, new[] { 0 }, TestName = "FirstAlly_SourceInTheMiddle")]
        [TestCase("FirstAlly", new[] { "caster", "tank", "tank" }, 0, new[] { 1 }, TestName = "FirstAlly_SourceFirst_PicksTheNextInLine")]
        [TestCase("FirstAlly", new[] { "caster" }, 0, new int[0], TestName = "FirstAlly_OnlyTheSource_PicksNobody")]
        [TestCase("LastAlly", new[] { "tank", "caster", "tank" }, 1, new[] { 2 }, TestName = "LastAlly_SourceInTheMiddle")]
        [TestCase("LastAlly", new[] { "tank", "tank", "caster" }, 2, new[] { 1 }, TestName = "LastAlly_SourceLast_PicksTheOneAhead")]
        [TestCase("LastAlly", new[] { "caster" }, 0, new int[0], TestName = "LastAlly_OnlyTheSource_PicksNobody")]
        [TestCase("AllyAhead", new[] { "tank", "caster" }, 1, new[] { 0 }, TestName = "AllyAhead_PicksTheOneInFront")]
        [TestCase("AllyBehind", new[] { "caster", "tank" }, 0, new[] { 1 }, TestName = "AllyBehind_PicksTheOneBehind")]
        [TestCase("AllAllies", new[] { "tank", "caster", "tank" }, 1, new[] { 0, 2 }, TestName = "AllAllies_ExcludesTheSource")]
        public void AllyTargets_PickFixedPositions(string target, string[] player, int casterId, int[] expected)
        {
            var targets = SpawnBuffTargets(target, player, new[] { "tank" }, casterId);

            CollectionAssert.AreEqual(expected, targets);
        }

        [TestCase("FirstEnemy", 1, TestName = "FirstEnemy_PicksTheFrontMost")]
        [TestCase("LastEnemy", 3, TestName = "LastEnemy_PicksTheBackMost")]
        public void EnemyTargets_PickFixedPositions(string target, int expectedId)
        {
            var targets = SpawnBuffTargets(target, new[] { "caster" }, new[] { "tank", "tank", "tank" }, 0);

            CollectionAssert.AreEqual(new[] { expectedId }, targets);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void AllCharacters_IncludesTheSource_InSourceTeamThenOpposingTeamOrder()
        {
            var fromPlayer = SpawnBuffTargets("AllCharacters", new[] { "tank", "caster", "tank" }, new[] { "tank", "tank" }, 1);
            var fromEnemy = SpawnBuffTargets("AllCharacters", new[] { "tank", "tank" }, new[] { "tank", "caster", "tank" }, 3);

            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, fromPlayer, "player team front to back with the source in its slot, then the enemy team");
            CollectionAssert.AreEqual(new[] { 2, 3, 4, 0, 1 }, fromEnemy, "enemy team front to back with the source in its slot, then the player team");
        }

        [TestCase("{ \"type\": \"Damage\", \"hp\": 1, \"atk\": 0 }", TestName = "AllCharactersOnDeath_Damage_LeavesTheSourceOut")]
        [TestCase("{ \"type\": \"Buff\", \"hp\": 1, \"atk\": 0 }", TestName = "AllCharactersOnDeath_Buff_LeavesTheSourceOut")]
        public void AllCharactersOnDeath_LeavesTheSourceOut(string effect)
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("bomb", 1, 1, TestBattle.Ability("OnDeath", "AllCharacters", effect)),
                TestBattle.Character("tank", 50, 1),
                TestBattle.Character("hitter", 20, 9));

            var script = TestBattle.Run(repository, new[] { "bomb", "tank" }, new[] { "hitter" });
            var deathStep = TestBattle.Commands<AbilityTriggeredCommand>(script).Single(command => command.SourceId == 0).Step;
            var targeted = TestBattle.Commands<StatChangedCommand>(script).Where(command => command.SourceId == 0 && command.Step >= deathStep).Select(command => command.TargetId).ToList();

            CollectionAssert.AreEqual(new[] { 1, 2 }, targeted, "the dying source is not one of its own targets");
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void DyingUnit_IsSkippedByFirstAlly()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("dyer", 1, 1, TestBattle.Ability("OnDeath", "AllEnemies", TestBattle.DamageEffect(1))),
                TestBattle.Character("caster", 5, 1, TestBattle.Ability("OnHurt", "FirstAlly", TestBattle.BuffEffect(1))),
                TestBattle.Character("tank", 50, 1),
                TestBattle.Character("zapper", 50, 1, TestBattle.Ability("OnBattleStart", "AllEnemies", TestBattle.DamageEffect(1))));

            var script = TestBattle.Run(repository, new[] { "dyer", "caster", "tank" }, new[] { "zapper" });
            var buffed = BuffTargetsBeforeFirstAttack(script, 1);

            CollectionAssert.AreEqual(new[] { 2 }, buffed, "the fainted unit in front is skipped, so the tank is first");
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void SameLineups_PlayTheSameWayEveryTime()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("a", 6, 2,
                    TestBattle.Ability("OnAttack", "LastEnemy", TestBattle.DamageEffect(1)),
                    TestBattle.Ability("OnHurt", "AllCharacters", TestBattle.BuffEffect(0, 1)),
                    TestBattle.Ability("OnDeath", "FirstAlly", TestBattle.BuffEffect(1))),
                TestBattle.Character("b", 5, 3));

            var first = TestBattle.Dump(TestBattle.Run(repository, new[] { "a", "b", "a" }, new[] { "b", "a", "b" }));
            var second = TestBattle.Dump(TestBattle.Run(repository, new[] { "a", "b", "a" }, new[] { "b", "a", "b" }));

            Assert.AreEqual(first, second);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void ClassIsPassedOnTheBattleStartedCommand()
        {
            var repository = TestBattle.Repository(
                ("healer.json", "{ \"displayName\": \"H\", \"class\": \"Healer\", \"hp\": 1, \"atk\": 1 }"),
                TestBattle.Character("plain", 1, 1));

            var started = TestBattle.Commands<BattleStartedCommand>(TestBattle.Run(repository, new[] { "healer" }, new[] { "plain" }))[0];

            Assert.AreEqual(CharacterClass.Healer, started.Units[0].Class);
            Assert.IsNull(started.Units[1].Class);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void StepZero_HoldsOneBattleStartedCommandWithBothLineupsInSlotOrder()
        {
            var repository = TestBattle.Repository(TestBattle.Character("a", 1, 1), TestBattle.Character("b", 2, 2), TestBattle.Character("c", 3, 3));

            var script = TestBattle.Run(repository, new[] { "a", "b" }, new[] { "c", "a", "b" });
            var started = TestBattle.Commands<BattleStartedCommand>(script);

            Assert.AreEqual(1, started.Count);
            Assert.AreEqual(0, started[0].Step);
            CollectionAssert.AreEqual(
                new[] { "Player0:a", "Player1:b", "Enemy0:c", "Enemy1:a", "Enemy2:b" },
                started[0].Units.Select(unit => $"{unit.Team}{unit.Slot}:{unit.CharacterId}").ToArray());
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, started[0].Units.Select(unit => unit.UnitId).ToArray());
            Assert.AreEqual(2, started[0].Units[1].Hp);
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
            var tooMany = TestBattle.Run(repository, new[] { "tank", "tank", "tank" }, new[] { "tank" }, 2);
            var fits = TestBattle.Run(repository, new[] { "tank", "tank" }, new[] { "tank" }, 2);

            Assert.IsTrue(tooMany.HasError);
            Assert.IsFalse(fits.HasError);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void TeamCapacity_IsPerTeam()
        {
            var repository = TestBattle.Repository(TestBattle.Character("tank", 5, 1));
            var tooManyEnemies = BattleSimulator.Run(repository, new[] { "tank", "tank" }, new[] { "tank", "tank" }, 2, 1);
            var tooManyPlayers = BattleSimulator.Run(repository, new[] { "tank", "tank" }, new[] { "tank" }, 1, 2);
            var fits = BattleSimulator.Run(repository, new[] { "tank", "tank" }, new[] { "tank" }, 2, 1);

            Assert.AreEqual("Enemy team has 2 characters but the limit is 1.", tooManyEnemies.Error);
            Assert.AreEqual("Player team has 2 characters but the limit is 1.", tooManyPlayers.Error);
            Assert.IsFalse(fits.HasError);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void FaintedUnitWithNothingPending_LeavesAtOnce_BeforeAnOnDeathOfAnother()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("mother", 1, 1, TestBattle.Ability("OnDeath", "AllEnemies", TestBattle.DamageEffect(1))),
                TestBattle.Character("victim", 1, 1),
                TestBattle.Character("zapper", 5, 1, TestBattle.Ability("OnBattleStart", "AllEnemies", TestBattle.DamageEffect(1))));
            var script = TestBattle.Run(repository, new[] { "victim", "mother" }, new[] { "zapper" }, 2);
            var victimDied = TestBattle.Commands<UnitDiedCommand>(script).Single(command => command.UnitId == 0);
            var motherDied = TestBattle.Commands<UnitDiedCommand>(script).Single(command => command.UnitId == 1);
            var onDeath = TestBattle.Commands<AbilityTriggeredCommand>(script).Single(command => command.SourceId == 1);

            Assert.Less(victimDied.Step, onDeath.Step, "the victim dies before the mother's OnDeath");
            Assert.Less(onDeath.Step, motherDied.Step);
        }

        private static List<StatChangedCommand> HealedChanges(BattleScript script, int unitId)
        {
            return TestBattle.Commands<StatChangedCommand>(script).Where(command => command.TargetId == unitId && command.HpAmount > 0).ToList();
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void Heal_RestoresHp_UpToTheAmount()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("medic", 10, 4, TestBattle.Ability("OnAttack", "Self", TestBattle.HealEffect(2))),
                TestBattle.Character("weak", 3, 3));

            var script = TestBattle.Run(repository, new[] { "medic" }, new[] { "weak" });
            var healed = HealedChanges(script, 0);

            Assert.AreEqual(1, healed.Count);
            Assert.AreEqual(2, healed[0].HpAmount);
            Assert.AreEqual(9, healed[0].ResultHp, "10 - 3 + 2");
            Assert.AreEqual(BattleResult.PlayerWins, script.Result);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void Heal_IsCappedAtMaxHp()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("medic", 10, 4, TestBattle.Ability("OnAttack", "Self", TestBattle.HealEffect(5))),
                TestBattle.Character("weak", 3, 3));

            var script = TestBattle.Run(repository, new[] { "medic" }, new[] { "weak" });
            var healed = HealedChanges(script, 0);

            Assert.AreEqual(1, healed.Count);
            Assert.AreEqual(3, healed[0].HpAmount, "only what was missing");
            Assert.AreEqual(10, healed[0].ResultHp);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void Heal_OnAFullHpUnit_EmitsNoStatChange()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("medic", 10, 4, TestBattle.Ability("OnBattleStart", "Self", TestBattle.HealEffect(3))),
                TestBattle.Character("weak", 1, 1));

            var script = TestBattle.Run(repository, new[] { "medic" }, new[] { "weak" });

            Assert.IsTrue(TestBattle.Commands<AbilityTriggeredCommand>(script).Any(command => command.SourceId == 0 && command.Trigger == TriggerType.OnBattleStart));
            Assert.AreEqual(0, HealedChanges(script, 0).Count);
            Assert.AreEqual(0, TestBattle.Commands<StatChangedCommand>(script).Count(command => command.TargetId == 0 && command.HpAmount == 0 && command.AtkAmount == 0));
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void HpBuffs_RaiseMaxHp_SoAHealCanReachThem()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("buffed", 3, 1,
                    TestBattle.Ability("OnBattleStart", "Self", TestBattle.BuffEffect(7)),
                    TestBattle.Ability("OnAttack", "Self", TestBattle.HealEffect(5))),
                TestBattle.Character("striker", 1, 7));

            var script = TestBattle.Run(repository, new[] { "buffed" }, new[] { "striker" });
            var changes = TestBattle.Commands<StatChangedCommand>(script).Where(command => command.TargetId == 0).ToList();

            Assert.AreEqual(new[] { 10, 3, 8 }, changes.Select(command => command.ResultHp).ToArray(), "buffed to 10 (max 10), hit down to 3, healed 5 to 8");
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void EqualHealAndDamageOnAttack_EndsInADrawAtTheTurnCap()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("regen", 5, 2, TestBattle.Ability("OnAttack", "Self", TestBattle.HealEffect(2))));

            var script = TestBattle.Run(repository, new[] { "regen" }, new[] { "regen" });

            Assert.AreEqual(BattleResult.Draw, script.Result);
            Assert.AreEqual(BattleSimulator.MAX_TURNS * 2, TestBattle.Commands<AttackCommand>(script).Count);
            Assert.IsInstanceOf<BattleEndedCommand>(script.Commands.Last());
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void EndlessTriggerLoopWithoutAttacks_EndsInADrawAtTheStepCap()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("loop", 5, 1,
                    TestBattle.Ability("OnBattleStart", "AllEnemies", TestBattle.DamageEffect(1)),
                    TestBattle.Ability("OnHurt", "AllEnemies", TestBattle.DamageEffect(1)),
                    TestBattle.Ability("OnHurt", "Self", TestBattle.HealEffect(1))));

            var script = TestBattle.Run(repository, new[] { "loop" }, new[] { "loop" });

            Assert.AreEqual(BattleResult.Draw, script.Result);
            Assert.AreEqual(0, TestBattle.Commands<AttackCommand>(script).Count, "the loop never reaches an attack");
            Assert.LessOrEqual(script.StepCount, BattleSimulator.MAX_STEPS + 2, "the cap, plus the step that was already open and the end step");
            Assert.GreaterOrEqual(script.StepCount, BattleSimulator.MAX_STEPS);
            Assert.IsInstanceOf<BattleEndedCommand>(script.Commands.Last());
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void UnitsThatDebuffEachOthersAtk_GetItBackAfterAttacking_AndTheBattleEnds()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("strong", 5, 2, TestBattle.Ability("OnBattleStart", "AllEnemies", TestBattle.DamageEffect(0, 2))),
                TestBattle.Character("weak", 3, 2, TestBattle.Ability("OnBattleStart", "AllEnemies", TestBattle.DamageEffect(0, 2))));

            var script = TestBattle.Run(repository, new[] { "strong" }, new[] { "weak" });

            Assert.AreEqual(BattleResult.PlayerWins, script.Result);
            Assert.Less(TestBattle.Commands<AttackCommand>(script).Count, BattleSimulator.MAX_TURNS * 2);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void AtkGainedAfterADebuff_SurvivesTheRestore()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("debuffer", 100, 1, TestBattle.Ability("OnBattleStart", "AllEnemies", TestBattle.DamageEffect(0, 3))),
                TestBattle.Character("target", 100, 5, TestBattle.Ability("OnBattleStart", "Self", TestBattle.BuffEffect(0, 2))));

            var script = TestBattle.Run(repository, new[] { "debuffer" }, new[] { "target" });
            var changes = TestBattle.Commands<StatChangedCommand>(script);
            var firstHit = changes.First(command => command.TargetId == 0 && command.HpAmount < 0);
            var restore = changes.First(command => command.TargetId == 1 && command.AtkAmount > 0 && command.Step > firstHit.Step);

            Assert.AreEqual(-4, firstHit.HpAmount, "5 - 3 + 2 = 4");
            Assert.AreEqual(3, restore.AtkAmount);
            Assert.AreEqual(7, restore.ResultAtk);
            Assert.Greater(restore.Step, firstHit.Step, "the atk comes back in a step after the hit");
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void StackedDebuffs_AreAllRestoredAfterOneAttack()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("debuffer", 100, 1,
                    TestBattle.Ability("OnBattleStart", "AllEnemies", TestBattle.DamageEffect(0, 3)),
                    TestBattle.Ability("OnBattleStart", "AllEnemies", TestBattle.DamageEffect(0, 3))),
                TestBattle.Character("target", 100, 7));

            var script = TestBattle.Run(repository, new[] { "debuffer" }, new[] { "target" });
            var restores = TestBattle.Commands<StatChangedCommand>(script).Where(command => command.TargetId == 1 && command.AtkAmount > 0).ToList();

            Assert.AreEqual(1, restores.Count);
            Assert.AreEqual(6, restores[0].AtkAmount);
            Assert.AreEqual(7, restores[0].ResultAtk);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void DebuffOnABackUnit_WaitsUntilItAttacks()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("wall", 100, 1),
                TestBattle.Character("fragile", 1, 1),
                TestBattle.Character("reserve", 100, 5),
                TestBattle.Character("debuffer", 100, 1, TestBattle.Ability("OnBattleStart", "AllEnemies", TestBattle.DamageEffect(0, 3))));

            var waiting = TestBattle.Run(repository, new[] { "wall", "reserve" }, new[] { "debuffer" });
            var reachingFront = TestBattle.Run(repository, new[] { "fragile", "reserve" }, new[] { "debuffer" });

            Assert.IsFalse(TestBattle.Commands<StatChangedCommand>(waiting).Any(command => command.TargetId == 1 && command.AtkAmount > 0), "the reserve never attacks");
            Assert.IsTrue(TestBattle.Commands<StatChangedCommand>(reachingFront).Any(command => command.TargetId == 1 && command.AtkAmount == 3 && command.ResultAtk == 5), "the reserve gets its atk back after its first attack");
        }

        [TestCase("Last", new[] { 2, 3, 1 }, TestName = "PushFirstEnemyToLast")]
        [TestCase("Second", new[] { 2, 1, 3 }, TestName = "PushFirstEnemyToSecond")]
        [TestCase("Third", new[] { 2, 3, 1 }, TestName = "PushFirstEnemyToThird")]
        [Timeout(TIMEOUT_MS)]
        public void Push_MovesTheEnemyInItsOwnTeam(string position, int[] expectedOrder)
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("pusher", 100, 1, TestBattle.Ability("OnBattleStart", "FirstEnemy", TestBattle.PushEffect(position))),
                TestBattle.Character("wall", 100, 1));

            var script = TestBattle.Run(repository, new[] { "pusher" }, new[] { "wall", "wall", "wall" });
            var triggered = TestBattle.Commands<AbilityTriggeredCommand>(script).Single();
            var reposition = TestBattle.Commands<TeamRepositionedCommand>(script).First();

            Assert.AreEqual(0, triggered.SourceId);
            Assert.AreEqual(TeamTypeEnum.Enemy, reposition.Team);
            Assert.AreEqual(expectedOrder, reposition.OrderedUnitIds.ToArray());
            Assert.AreEqual(triggered.Step, reposition.Step);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void Push_PastTheBack_ClampsToTheBack()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("pusher", 100, 1, TestBattle.Ability("OnBattleStart", "FirstEnemy", TestBattle.PushEffect("Third"))),
                TestBattle.Character("wall", 100, 1));

            var script = TestBattle.Run(repository, new[] { "pusher" }, new[] { "wall", "wall" });
            var reposition = TestBattle.Commands<TeamRepositionedCommand>(script).First();

            Assert.AreEqual(new[] { 2, 1 }, reposition.OrderedUnitIds.ToArray());
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void Push_ToThePlaceTheTargetAlreadyHolds_RecordsNothing()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("pusher", 100, 1, TestBattle.Ability("OnBattleStart", "LastEnemy", TestBattle.PushEffect("Last"))),
                TestBattle.Character("wall", 100, 1));

            var script = TestBattle.Run(repository, new[] { "pusher" }, new[] { "wall", "wall" });

            Assert.IsEmpty(TestBattle.Commands<AbilityTriggeredCommand>(script));
            Assert.IsEmpty(TestBattle.Commands<TeamRepositionedCommand>(script));
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void PushOnSelf_ChangesWhoAttacksNext()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("pusher", 100, 1, TestBattle.Ability("OnBattleStart", "Self", TestBattle.PushEffect("Last"))),
                TestBattle.Character("wall", 100, 1));

            var script = TestBattle.Run(repository, new[] { "pusher", "wall" }, new[] { "wall" });
            var reposition = TestBattle.Commands<TeamRepositionedCommand>(script).First();

            Assert.AreEqual(TeamTypeEnum.Player, reposition.Team);
            Assert.AreEqual(new[] { 1, 0 }, reposition.OrderedUnitIds.ToArray());
            Assert.AreEqual(1, TestBattle.Commands<AttackCommand>(script).First().AttackerId);
        }

        [Test, Timeout(TIMEOUT_MS)]
        public void Push_DoesNotCountDyingUnits()
        {
            var repository = TestBattle.Repository(
                TestBattle.Character("bomber", 1, 1, TestBattle.Ability("OnDeath", "FirstAlly", TestBattle.PushEffect("Second"))),
                TestBattle.Character("wall", 100, 1),
                TestBattle.Character("hitter", 100, 5));

            var script = TestBattle.Run(repository, new[] { "bomber", "wall", "wall" }, new[] { "hitter" });
            var reposition = TestBattle.Commands<TeamRepositionedCommand>(script).First(command => command.Team == TeamTypeEnum.Player);

            Assert.AreEqual(new[] { 0, 2, 1 }, reposition.OrderedUnitIds.ToArray(), "the dying bomber keeps its place and only the living count");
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
