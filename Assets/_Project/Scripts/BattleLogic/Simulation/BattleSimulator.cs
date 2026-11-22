using System;
using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;

namespace DesertFighters.Simulation
{
    public sealed class BattleSimulator
    {
        /// <summary>A battle with no result after this many ends in a Draw.</summary>
        public const int MAX_TURNS = 25;

        /// <summary>Also cuts short a trigger loop that needs no attacks.</summary>
        public const int MAX_STEPS = 60;

        /// <summary>Triggers waiting to resolve, each tagged with the step that caused it. Tags never decrease, so the list is in step order. A unit that faints drops its pending OnHurt and OnAttack.</summary>
        private readonly List<(BattleUnit Unit, TriggerType Trigger, int Step)> pending = new List<(BattleUnit Unit, TriggerType Trigger, int Step)>();

        /// <summary>The unresolved rest of the moment being resolved, sorted, with each unit's slot when the moment began. A unit that faints drops its OnHurt and OnAttack from here too.</summary>
        private readonly List<(BattleUnit Unit, TriggerType Trigger, int Slot)> moment = new List<(BattleUnit Unit, TriggerType Trigger, int Slot)>();

        /// <summary>Units at 0 hp still on the board because abilities of their own are pending, in the order they fainted.</summary>
        private readonly List<BattleUnit> dying = new List<BattleUnit>();

        private readonly IReadOnlyList<string> playerLineup;
        private readonly IReadOnlyList<string> enemyLineup;
        private readonly BattleScript script;
        private readonly BattleTeam playerTeam = new BattleTeam();
        private readonly BattleTeam enemyTeam = new BattleTeam();

        private int turns;

        /// <summary>The step of the attack exchange being resolved, or -1. Only triggers caused by that step act in pairs.</summary>
        private int attackStep = -1;

        private readonly CharacterRepository repository;
        private readonly IReadOnlyList<MapEnemyDefinition> enemyBonuses;

        private BattleSimulator(
            CharacterRepository repository,
            IReadOnlyList<string> playerLineup,
            IReadOnlyList<string> enemyLineup,
            BattleScript script,
            IReadOnlyList<MapEnemyDefinition> enemyBonuses)
        {
            this.repository = repository;
            this.playerLineup = playerLineup;
            this.enemyLineup = enemyLineup;
            this.script = script;
            this.enemyBonuses = enemyBonuses;
        }

        /// <summary>An invalid setup returns a script with an error and no commands.</summary>
        public static BattleScript Run(
            CharacterRepository repository,
            IReadOnlyList<string> playerLineup,
            IReadOnlyList<string> enemyLineup,
            int playerCapacity,
            int enemyCapacity,
            IReadOnlyList<MapEnemyDefinition> enemyBonuses = null)
        {
            var error = ValidateLineup(TeamTypeEnum.Player, playerLineup, repository, playerCapacity) ?? ValidateLineup(TeamTypeEnum.Enemy, enemyLineup, repository, enemyCapacity);

            if (error != null)
            {
                return new BattleScript(error);
            }

            var script = new BattleScript();
            new BattleSimulator(repository, playerLineup, enemyLineup, script, enemyBonuses).RunBattle();
            return script;
        }

        public static string ValidateLineup(TeamTypeEnum team, IReadOnlyList<string> lineup, CharacterRepository repository, int capacity)
        {
            var teamName = team == TeamTypeEnum.Player ? "Player team" : "Enemy team";

            if (lineup == null || lineup.Count == 0)
            {
                return $"{teamName} has no characters.";
            }

            if (lineup.Count > capacity)
            {
                return $"{teamName} has {lineup.Count} characters but the limit is {capacity}.";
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

        /// <summary>The starting units of one team, front first, numbered from firstUnitId. The lineup must be valid. Bonuses line up with the lineup by index; a missing one means no bonus.</summary>
        public static List<StartingUnit> BuildStartingUnits(
            TeamTypeEnum team,
            IReadOnlyList<string> lineup,
            CharacterRepository repository,
            int firstUnitId,
            IReadOnlyList<MapEnemyDefinition> bonuses = null)
        {
            var units = new List<StartingUnit>();

            for (var i = 0; i < lineup.Count; i++)
            {
                var definition = repository.Get(lineup[i]);
                var bonus = bonuses != null && i < bonuses.Count ? bonuses[i] : null;
                var hp = Math.Max(1, definition.Hp + (bonus?.BonusHp ?? 0));
                var atk = Math.Max(0, definition.Atk + (bonus?.BonusAtk ?? 0));
                units.Add(new StartingUnit(firstUnitId + i, definition.Id, definition.DisplayName, definition.Class, team, i, hp, atk));
            }

            return units;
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
            var startingUnits = BuildStartingUnits(TeamTypeEnum.Player, playerLineup, repository, 0);
            startingUnits.AddRange(BuildStartingUnits(TeamTypeEnum.Enemy, enemyLineup, repository, playerLineup.Count, enemyBonuses));

            foreach (var startingUnit in startingUnits)
            {
                PlaceUnit(startingUnit);
            }

            script.Add(new BattleStartedCommand(startingUnits));
            QueueOpeningTriggers();
            var result = ResolveUntilStable();

            while (!result.HasValue)
            {
                if (turns >= MAX_TURNS || StepLimitReached || !RunAttackExchange())
                {
                    result = BattleResult.Draw;
                    break;
                }

                turns++;
                result = ResolveUntilStable();
            }

            End(result.Value);
        }

        /// <summary>The player's units first, each team front to back.</summary>
        private void QueueOpeningTriggers()
        {
            foreach (var unit in playerTeam.Order)
            {
                QueueTrigger(unit, TriggerType.OnBattleStart);
            }

            foreach (var unit in enemyTeam.Order)
            {
                QueueTrigger(unit, TriggerType.OnBattleStart);
            }
        }

        /// <summary>Both front units hit each other for their atk, all in one step. Right after, in a step of its own, each of them gets back the atk it lost to debuffs, so a debuff only counts for the unit's next attack. Returns false when nobody can attack.</summary>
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
            attackStep = script.StepCount - 1;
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

            RestoreDebuffedAtk(playerFront, enemyFront);
            return true;
        }

        private void RestoreDebuffedAtk(BattleUnit first, BattleUnit second)
        {
            if ((first.IsAlive && first.AtkLostToDebuffs > 0) || (second.IsAlive && second.AtkLostToDebuffs > 0))
            {
                script.BeginStep();
            }

            RestoreDebuffedAtk(first);
            RestoreDebuffedAtk(second);
        }

        private void RestoreDebuffedAtk(BattleUnit unit)
        {
            var lost = unit.AtkLostToDebuffs;
            unit.AtkLostToDebuffs = 0;

            if (lost > 0)
            {
                ChangeStats(unit, unit, 0, lost);
            }
        }

        /// <summary>Units that fainted with nothing pending die right away.</summary>
        private BattleResult? ResolveUntilStable()
        {
            RemoveFinishedDying();

            while (pending.Count > 0)
            {
                if (StepLimitReached)
                {
                    pending.Clear();
                    moment.Clear();
                    return BattleResult.Draw;
                }

                ResolveMoment();
            }

            return CheckEnd();
        }

        private bool StepLimitReached => script.StepCount >= MAX_STEPS;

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

        /// <summary>Resolves every trigger caused by the earliest pending step. Order: trigger type (OnBattleStart, OnAttack, OnHurt, OnDeath), then front-most slot, the player first on equal slots. Only for the attack exchange step does the same trigger type from the same slot of both teams act together; every other trigger resolves alone, one per step. Dying units die as soon as nothing of theirs is pending.</summary>
        private void ResolveMoment()
        {
            var step = pending[0].Step;
            var triggers = pending.TakeWhile(trigger => trigger.Step == step).ToList();
            pending.RemoveRange(0, triggers.Count);

            // OrderBy is stable, so equal triggers keep their queue order.
            moment.AddRange(triggers
                .Select(trigger => (trigger.Unit, trigger.Trigger, Slot: GetTeam(trigger.Unit.Team).IndexOf(trigger.Unit)))
                .OrderBy(trigger => TriggerRank(trigger.Trigger))
                .ThenBy(trigger => trigger.Slot)
                .ThenBy(trigger => trigger.Unit.Team));

            while (moment.Count > 0 && !StepLimitReached)
            {
                var first = moment[0];
                moment.RemoveAt(0);
                var partner = step == attackStep ? TakePartner(first) : null;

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

            moment.Clear();
        }

        private static int TriggerRank(TriggerType trigger)
        {
            switch (trigger)
            {
                case TriggerType.OnBattleStart:
                    return 0;
                case TriggerType.OnAttack:
                    return 1;
                case TriggerType.OnHurt:
                    return 2;
                default:
                    return 3;
            }
        }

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

        /// <summary>Resolves the trigger for one unit, or for two units that act together. The nth matching ability of each shares a step: both pick targets from the same board before either effect applies. The player unit goes first, so the order of effects is fixed.</summary>
        private void ResolveTogether(BattleUnit first, BattleUnit second, TriggerType trigger)
        {
            for (var n = 0; ; n++)
            {
                var firstAbility = CanAct(first, trigger) ? FindAbility(first, trigger, n) : null;
                var secondAbility = second != null && CanAct(second, trigger) ? FindAbility(second, trigger, n) : null;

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

                if (StepLimitReached)
                {
                    return;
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

        /// <summary>A fainted unit only gets to use its OnDeath.</summary>
        private static bool CanAct(BattleUnit unit, TriggerType trigger)
        {
            return unit.IsAlive || trigger == TriggerType.OnDeath;
        }

        private static AbilityDefinition FindAbility(BattleUnit unit, TriggerType trigger, int n)
        {
            var abilities = unit.Definition.Abilities;
            var matches = 0;

            for (var i = 0; i < abilities.Count; i++)
            {
                if (abilities[i].Trigger != trigger)
                {
                    continue;
                }

                if (matches == n)
                {
                    return abilities[i];
                }

                matches++;
            }

            return null;
        }

        internal void RecordAbility(BattleUnit source, TriggerType trigger)
        {
            script.Add(new AbilityTriggeredCommand(source.Id, trigger));
        }

        /// <summary>Moves the unit inside its own team and records the new order. No trigger fires from it.</summary>
        internal void MoveUnit(BattleUnit unit, int livingIndex)
        {
            var team = GetTeam(unit.Team);
            team.MoveToLivingIndex(unit, livingIndex);
            script.Add(new TeamRepositionedCommand(unit.Team, team.UnitIds()));
        }

        private void End(BattleResult result)
        {
            script.BeginStep();
            script.Add(new BattleEndedCommand(result));
            script.Result = result;
        }

        /// <summary>Callers only queue for units that were alive when the event happened.</summary>
        private void QueueTrigger(BattleUnit unit, TriggerType trigger)
        {
            if (FindAbility(unit, trigger, 0) != null)
            {
                pending.Add((unit, trigger, script.StepCount - 1));
            }
        }

        /// <summary>Changes hp/atk by the amounts (negative = damage), never below 0. A unit at 0 hp faints: its pending OnHurt and OnAttack are dropped, it queues OnDeath and dies once nothing of its own is pending. OnHurt is queued when another unit took hp from it. The atk a unit actually loses is recorded on it and given back after its next attack; atk gains are never given back.</summary>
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

            if (atkChange < 0)
            {
                target.AtkLostToDebuffs -= atkChange;
            }

            script.Add(new StatChangedCommand(target.Id, source.Id, hpChange, atkChange, target.Hp, target.Atk));

            if (hpChange < 0 && source != target)
            {
                QueueTrigger(target, TriggerType.OnHurt);
            }

            if (!target.IsAlive)
            {
                pending.RemoveAll(trigger => trigger.Unit == target && IsDroppedOnFaint(trigger.Trigger));
                moment.RemoveAll(trigger => trigger.Unit == target && IsDroppedOnFaint(trigger.Trigger));
                QueueTrigger(target, TriggerType.OnDeath);
                dying.Add(target);
            }
        }

        private static bool IsDroppedOnFaint(TriggerType trigger)
        {
            return trigger == TriggerType.OnHurt || trigger == TriggerType.OnAttack;
        }

        private void PlaceUnit(StartingUnit startingUnit)
        {
            var definition = repository.Get(startingUnit.CharacterId);
            GetTeam(startingUnit.Team).Add(new BattleUnit(startingUnit.UnitId, definition, startingUnit.Team, startingUnit.Hp, startingUnit.Atk));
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

            var playerLost = false;
            var enemyLost = false;

            foreach (var unit in finished)
            {
                dying.Remove(unit);
                script.Add(new UnitDiedCommand(unit.Id));
                GetTeam(unit.Team).Remove(unit);
                playerLost |= unit.Team == TeamTypeEnum.Player;
                enemyLost |= unit.Team == TeamTypeEnum.Enemy;
            }

            if (playerLost)
            {
                script.Add(new TeamRepositionedCommand(TeamTypeEnum.Player, playerTeam.UnitIds()));
            }

            if (enemyLost)
            {
                script.Add(new TeamRepositionedCommand(TeamTypeEnum.Enemy, enemyTeam.UnitIds()));
            }
        }

        private bool HasPendingTrigger(BattleUnit unit)
        {
            return moment.Any(trigger => trigger.Unit == unit) || pending.Any(trigger => trigger.Unit == unit);
        }
    }
}
