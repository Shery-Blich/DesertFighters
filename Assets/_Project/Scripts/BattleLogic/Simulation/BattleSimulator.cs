using System;
using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;

namespace DesertFighters.Simulation
{
    /// <summary>Runs a whole battle up front and returns it as a script of commands. Pure C#. An instance is one running battle: both teams, the queued triggers and the script being recorded. Everything that changes the battle goes through here, so state, triggers and commands never disagree.</summary>
    public sealed class BattleSimulator
    {
        /// <summary>The most units one team can have in the battle at once unless Run is given another limit.</summary>
        public const int DEFAULT_TEAM_CAPACITY = 3;

        /// <summary>Triggers waiting to resolve, each tagged with the step that caused it. Tags never decrease, so the list is in step order.</summary>
        private readonly List<(BattleUnit Unit, TriggerType Trigger, int Step)> pending = new List<(BattleUnit Unit, TriggerType Trigger, int Step)>();

        /// <summary>The unresolved rest of the moment being resolved, sorted, with each unit's slot when the moment began.</summary>
        private readonly List<(BattleUnit Unit, TriggerType Trigger, int Slot)> moment = new List<(BattleUnit Unit, TriggerType Trigger, int Slot)>();

        /// <summary>Units at 0 hp still on the board because abilities of their own are pending, in the order they fainted.</summary>
        private readonly List<BattleUnit> dying = new List<BattleUnit>();

        private readonly IReadOnlyList<string> playerLineup;
        private readonly IReadOnlyList<string> enemyLineup;
        private readonly BattleScript script;
        private readonly BattleTeam playerTeam = new BattleTeam();
        private readonly BattleTeam enemyTeam = new BattleTeam();

        private int nextUnitId;

        internal CharacterRepository Repository { get; }

        /// <summary>Only used by abilities that target randomly. Trigger order never depends on it.</summary>
        internal Random Random { get; }

        /// <summary>The most units one team can have in the battle at once, summons included.</summary>
        internal int TeamCapacity { get; }

        private BattleSimulator(CharacterRepository repository, IReadOnlyList<string> playerLineup, IReadOnlyList<string> enemyLineup, int teamCapacity, Random random, BattleScript script)
        {
            Repository = repository;
            this.playerLineup = playerLineup;
            this.enemyLineup = enemyLineup;
            TeamCapacity = teamCapacity;
            Random = random;
            this.script = script;
        }

        /// <summary>Simulates the battle with the given lineups (front first). An invalid setup returns a script with an error and no commands. Pass a seeded Random to replay a battle exactly.</summary>
        public static BattleScript Run(
            CharacterRepository repository,
            IReadOnlyList<string> playerLineup,
            IReadOnlyList<string> enemyLineup,
            int teamCapacity = DEFAULT_TEAM_CAPACITY,
            Random random = null)
        {
            var error = ValidateLineup("Player team", playerLineup, repository, teamCapacity) ?? ValidateLineup("Enemy team", enemyLineup, repository, teamCapacity);

            if (error != null)
            {
                return new BattleScript(error);
            }

            var script = new BattleScript();
            new BattleSimulator(repository, playerLineup, enemyLineup, teamCapacity, random ?? new Random(), script).RunBattle();
            return script;
        }

        private static string ValidateLineup(string teamName, IReadOnlyList<string> lineup, CharacterRepository repository, int teamCapacity)
        {
            if (lineup == null || lineup.Count == 0)
            {
                return $"{teamName} has no characters.";
            }

            if (lineup.Count > teamCapacity)
            {
                return $"{teamName} has {lineup.Count} characters but the limit is {teamCapacity}.";
            }

            for (var i = 0; i < lineup.Count; i++)
            {
                if (!repository.Contains(lineup[i]))
                {
                    return $"{teamName} slot {i} uses unknown character id '{lineup[i]}'.";
                }
            }

            return null;
        }

        internal BattleTeam GetTeam(TeamTypeEnum id)
        {
            return id == TeamTypeEnum.Player ? playerTeam : enemyTeam;
        }

        internal BattleTeam GetOpponent(TeamTypeEnum id)
        {
            return id == TeamTypeEnum.Player ? enemyTeam : playerTeam;
        }

        private void RunBattle()
        {
            script.BeginStep();
            SpawnLineup(playerLineup, TeamTypeEnum.Player);
            SpawnLineup(enemyLineup, TeamTypeEnum.Enemy);
            var result = ResolveUntilStable();

            while (!result.HasValue)
            {
                if (!RunAttackExchange())
                {
                    result = BattleResult.Draw;
                    break;
                }

                result = ResolveUntilStable();
            }

            End(result.Value);
        }

        private void SpawnLineup(IReadOnlyList<string> lineup, TeamTypeEnum team)
        {
            for (var i = 0; i < lineup.Count; i++)
            {
                var definition = Repository.Get(lineup[i]);
                SpawnUnit(definition, team, definition.Hp, definition.Atk, i, -1);
            }
        }

        /// <summary>One exchange: both front units hit each other for their atk, all in one step. Returns false when nobody can attack.</summary>
        private bool RunAttackExchange()
        {
            var playerFront = playerTeam.FrontAlive();
            var enemyFront = enemyTeam.FrontAlive();

            if (playerFront == null || enemyFront == null)
            {
                return false;
            }

            var playerDamage = playerFront.Atk;
            var enemyDamage = enemyFront.Atk;

            script.BeginStep();
            script.Add(new AttackCommand(playerFront.Id, enemyFront.Id));
            script.Add(new AttackCommand(enemyFront.Id, playerFront.Id));
            QueueTrigger(playerFront, TriggerType.OnAttack);
            QueueTrigger(enemyFront, TriggerType.OnAttack);

            if (playerDamage > 0)
            {
                ChangeStats(playerFront, enemyFront, -playerDamage, 0);
            }

            if (enemyDamage > 0)
            {
                ChangeStats(enemyFront, playerFront, -enemyDamage, 0);
            }

            return true;
        }

        /// <summary>Resolves moments in the order their steps happened until nothing is pending, then checks for a winner. Units that fainted with nothing pending die right away.</summary>
        private BattleResult? ResolveUntilStable()
        {
            RemoveFinishedDying();

            while (pending.Count > 0)
            {
                ResolveMoment();
            }

            return CheckEnd();
        }

        private BattleResult? CheckEnd()
        {
            var alivePlayer = playerTeam.AliveCount;
            var aliveEnemy = enemyTeam.AliveCount;

            if (alivePlayer > 0 && aliveEnemy > 0)
            {
                return null;
            }

            if (alivePlayer == 0 && aliveEnemy == 0)
            {
                return BattleResult.Draw;
            }

            return alivePlayer > 0 ? BattleResult.PlayerWins : BattleResult.EnemyWins;
        }

        /// <summary>Resolves every trigger caused by the earliest pending step. Order: trigger type (OnSpawn, OnAttack, OnHurt, OnDeath), then front-most slot. The same trigger type from the same slot of both teams acts together. Dying units die as soon as nothing of theirs is pending.</summary>
        private void ResolveMoment()
        {
            var step = pending[0].Step;
            var triggers = pending.TakeWhile(trigger => trigger.Step == step).ToList();
            pending.RemoveRange(0, triggers.Count);

            // OrderBy is stable, so equal triggers keep their queue order.
            moment.AddRange(triggers
                .Select(trigger => (trigger.Unit, trigger.Trigger, Slot: GetTeam(trigger.Unit.Team).IndexOf(trigger.Unit)))
                .OrderBy(trigger => TriggerRank(trigger.Trigger))
                .ThenBy(trigger => trigger.Slot));

            while (moment.Count > 0)
            {
                var first = moment[0];
                moment.RemoveAt(0);
                var partner = TakePartner(first);

                if (partner.HasValue && first.Unit.Team != TeamTypeEnum.Player)
                {
                    ResolveTogether(partner.Value.Unit, first.Unit, first.Trigger);
                }
                else
                {
                    ResolveTogether(first.Unit, partner?.Unit, first.Trigger);
                }

                RemoveFinishedDying();
            }
        }

        private static int TriggerRank(TriggerType trigger)
        {
            switch (trigger)
            {
                case TriggerType.OnSpawn:
                    return 0;
                case TriggerType.OnAttack:
                    return 1;
                case TriggerType.OnHurt:
                    return 2;
                default:
                    return 3;
            }
        }

        /// <summary>Removes and returns the next trigger of the same type and slot from the other team, if there is one.</summary>
        private (BattleUnit Unit, TriggerType Trigger, int Slot)? TakePartner((BattleUnit Unit, TriggerType Trigger, int Slot) first)
        {
            var index = moment.FindIndex(other => other.Trigger == first.Trigger && other.Slot == first.Slot && other.Unit.Team != first.Unit.Team);

            if (index < 0)
            {
                return null;
            }

            var partner = moment[index];
            moment.RemoveAt(index);
            return partner;
        }

        /// <summary>Resolves the trigger for one unit, or for two units that act together. The nth matching ability of each shares a step: both pick targets from the same board before either effect applies. The player unit plans first so random picks stay repeatable.</summary>
        private void ResolveTogether(BattleUnit first, BattleUnit second, TriggerType trigger)
        {
            for (var n = 0; ; n++)
            {
                var firstAbility = FindAbility(first, trigger, n);
                var secondAbility = second != null ? FindAbility(second, trigger, n) : null;

                if (firstAbility == null && secondAbility == null)
                {
                    return;
                }

                var firstActivation = firstAbility != null ? AbilityResolver.Plan(this, first, firstAbility) : null;
                var secondActivation = secondAbility != null ? AbilityResolver.Plan(this, second, secondAbility) : null;

                if (firstActivation == null && secondActivation == null)
                {
                    continue;
                }

                script.BeginStep();

                if (firstActivation != null)
                {
                    AbilityResolver.Apply(this, firstActivation);
                }

                if (secondActivation != null)
                {
                    AbilityResolver.Apply(this, secondActivation);
                }
            }
        }

        /// <summary>The nth of the unit's abilities with this trigger, or null.</summary>
        private static AbilityDefinition FindAbility(BattleUnit unit, TriggerType trigger, int n)
        {
            return unit.Definition.Abilities.Where(ability => ability.Trigger == trigger).ElementAtOrDefault(n);
        }

        /// <summary>Records that the source's ability activated, in the current step.</summary>
        internal void RecordAbility(BattleUnit source, TriggerType trigger)
        {
            script.Add(new AbilityTriggeredCommand(source.Id, trigger));
        }

        /// <summary>Records the final command and the result.</summary>
        private void End(BattleResult result)
        {
            script.BeginStep();
            script.Add(new BattleEndedCommand(result));
            script.Result = result;
        }

        /// <summary>Queues a trigger, tagged with the current step, when the unit has an ability for it. Callers only queue for units that were alive when the event happened.</summary>
        private void QueueTrigger(BattleUnit unit, TriggerType trigger)
        {
            if (FindAbility(unit, trigger, 0) != null)
            {
                pending.Add((unit, trigger, script.StepCount - 1));
            }
        }

        /// <summary>Changes hp/atk by the amounts (negative = damage), never below 0. A unit at 0 hp faints: it queues OnDeath and dies once nothing of its own is pending. OnHurt is queued when another unit took hp from it.</summary>
        internal void ChangeStats(BattleUnit source, BattleUnit target, int hpAmount, int atkAmount)
        {
            if (!target.IsAlive)
            {
                return;
            }

            var hpBefore = target.Hp;
            var atkBefore = target.Atk;
            target.Hp = Math.Max(0, hpBefore + hpAmount);
            target.Atk = Math.Max(0, atkBefore + atkAmount);

            var hpChange = target.Hp - hpBefore;
            var atkChange = target.Atk - atkBefore;

            if (hpChange == 0 && atkChange == 0)
            {
                return;
            }

            script.Add(new StatChangedCommand(target.Id, source.Id, hpChange, atkChange, target.Hp, target.Atk));

            if (hpChange < 0 && source != target)
            {
                QueueTrigger(target, TriggerType.OnHurt);
            }

            if (!target.IsAlive)
            {
                QueueTrigger(target, TriggerType.OnDeath);
                dying.Add(target);
            }
        }

        /// <summary>Creates a unit, places it in its team at the index and queues its OnSpawn.</summary>
        internal void SpawnUnit(CharacterDefinition definition, TeamTypeEnum team, int hp, int atk, int index, int summonerId)
        {
            var unit = new BattleUnit(nextUnitId++, definition, team, hp, atk);
            var battleTeam = GetTeam(team);
            battleTeam.Insert(index, unit);

            script.Add(new UnitSpawnedCommand(
                unit.Id,
                definition.Id,
                definition.DisplayName,
                team,
                battleTeam.IndexOf(unit),
                hp,
                atk,
                summonerId));

            QueueTrigger(unit, TriggerType.OnSpawn);
        }

        /// <summary>Records the team's current order so the presentation can close gaps or make room.</summary>
        internal void EmitReposition(TeamTypeEnum team)
        {
            script.Add(new TeamRepositionedCommand(team, GetTeam(team).UnitIds()));
        }

        /// <summary>Dying units with nothing of their own pending die together in one step: they leave their team and the team closes the gap in that same step.</summary>
        private void RemoveFinishedDying()
        {
            var finished = dying.Where(unit => !HasPendingTrigger(unit)).ToList();

            if (finished.Count == 0)
            {
                return;
            }

            script.BeginStep();

            foreach (var unit in finished)
            {
                dying.Remove(unit);
                script.Add(new UnitDiedCommand(unit.Id));
                GetTeam(unit.Team).Remove(unit);
            }

            foreach (var team in finished.Select(unit => unit.Team).Distinct().OrderBy(team => team))
            {
                EmitReposition(team);
            }
        }

        private bool HasPendingTrigger(BattleUnit unit)
        {
            return moment.Any(trigger => trigger.Unit == unit) || pending.Any(trigger => trigger.Unit == unit);
        }
    }
}
