using System;
using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;

namespace DesertFighters.Simulation
{
    /// <summary>Runs a whole battle up front and returns it as a script of commands. Pure C#. An instance is one running battle: both teams, the queued triggers and the script being recorded. Everything that changes the battle goes through here, so state, triggers and commands never disagree.</summary>
    public sealed class BattleSimulator
    {
        /// <summary>The most attack exchanges a battle can have. A battle with no result after this many ends in a Draw.</summary>
        public const int MAX_TURNS = 50;

        /// <summary>The most steps a script can have before the battle is cut short as a Draw, wherever it is (also inside a trigger loop that needs no attacks).</summary>
        public const int MAX_STEPS = 300;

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

        private int nextUnitId;
        private int turns;

        /// <summary>The step of the attack exchange being resolved, or -1. Only triggers caused by that step act in pairs.</summary>
        private int attackStep = -1;

        private readonly CharacterRepository repository;

        private BattleSimulator(CharacterRepository repository, IReadOnlyList<string> playerLineup, IReadOnlyList<string> enemyLineup, BattleScript script)
        {
            this.repository = repository;
            this.playerLineup = playerLineup;
            this.enemyLineup = enemyLineup;
            this.script = script;
        }

        /// <summary>Simulates the battle with the given lineups (front first); each team can have at most its own capacity of characters. An invalid setup returns a script with an error and no commands. The simulation has no randomness: the same lineups always play the same way.</summary>
        public static BattleScript Run(
            CharacterRepository repository,
            IReadOnlyList<string> playerLineup,
            IReadOnlyList<string> enemyLineup,
            int playerCapacity,
            int enemyCapacity)
        {
            var error = ValidateLineup("Player team", playerLineup, repository, playerCapacity) ?? ValidateLineup("Enemy team", enemyLineup, repository, enemyCapacity);

            if (error != null)
            {
                return new BattleScript(error);
            }

            var script = new BattleScript();
            new BattleSimulator(repository, playerLineup, enemyLineup, script).RunBattle();
            return script;
        }

        private static string ValidateLineup(string teamName, IReadOnlyList<string> lineup, CharacterRepository repository, int capacity)
        {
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
            var startingUnits = new List<StartingUnit>();
            PlaceLineup(playerLineup, TeamTypeEnum.Player, startingUnits);
            PlaceLineup(enemyLineup, TeamTypeEnum.Enemy, startingUnits);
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

        private void PlaceLineup(IReadOnlyList<string> lineup, TeamTypeEnum team, List<StartingUnit> startingUnits)
        {
            for (var i = 0; i < lineup.Count; i++)
            {
                var definition = repository.Get(lineup[i]);
                PlaceUnit(definition, team, startingUnits);
            }
        }

        /// <summary>Queues OnBattleStart for every starting unit: the player's units first, each team front to back.</summary>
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

            return true;
        }

        /// <summary>Resolves moments in the order their steps happened until nothing is pending, then checks for a winner. Units that fainted with nothing pending die right away.</summary>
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

        /// <summary>The nth of the unit's abilities with this trigger, or null.</summary>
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

        /// <summary>Changes hp/atk by the amounts (negative = damage), never below 0. A unit at 0 hp faints: its pending OnHurt and OnAttack are dropped, it queues OnDeath and dies once nothing of its own is pending. OnHurt is queued when another unit took hp from it.</summary>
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

        /// <summary>Creates a starting unit, adds it to the back of its team and records it for the battle start.</summary>
        private void PlaceUnit(CharacterDefinition definition, TeamTypeEnum team, List<StartingUnit> startingUnits)
        {
            var unit = new BattleUnit(nextUnitId++, definition, team, definition.Hp, definition.Atk);
            var battleTeam = GetTeam(team);
            battleTeam.Add(unit);

            startingUnits.Add(new StartingUnit(
                unit.Id,
                definition.Id,
                definition.DisplayName,
                definition.Class,
                team,
                battleTeam.IndexOf(unit),
                definition.Hp,
                definition.Atk));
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
