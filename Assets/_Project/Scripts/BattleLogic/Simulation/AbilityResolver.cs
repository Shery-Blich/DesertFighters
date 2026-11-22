using System;
using System.Collections.Generic;
using DesertFighters.Data;

namespace DesertFighters.Simulation
{
    internal static class AbilityResolver
    {
        internal sealed class Activation
        {
            public BattleUnit Source { get; }

            public AbilityDefinition Ability { get; }

            public List<BattleUnit> Targets { get; }

            public Activation(BattleUnit source, AbilityDefinition ability, List<BattleUnit> targets)
            {
                Source = source;
                Ability = ability;
                Targets = targets;
            }
        }

        /// <summary>Returns null when the activation would do nothing (no targets), so nothing is recorded.</summary>
        public static Activation Plan(BattleSimulator simulator, BattleUnit source, AbilityDefinition ability)
        {
            switch (ability.Effect.Type)
            {
                case EffectType.Damage or EffectType.Buff or EffectType.Heal:
                    return PlanStatChange(simulator, source, ability);

                case EffectType.Push:
                    return PlanPush(simulator, source, ability);

                default:
                    return null;
            }
        }

        public static void Apply(BattleSimulator simulator, Activation activation)
        {
            if (activation.Ability.Effect.Type == EffectType.Push)
            {
                ApplyPush(simulator, activation);
                return;
            }

            simulator.RecordAbility(activation.Source, activation.Ability.Trigger);

            switch (activation.Ability.Effect.Type)
            {
                case EffectType.Damage:
                    ApplyStatChange(simulator, activation, -1);

                    break;

                case EffectType.Buff:
                    ApplyStatChange(simulator, activation, 1);

                    break;

                case EffectType.Heal:
                    ApplyHeal(simulator, activation);

                    break;
            }
        }

        private static Activation PlanStatChange(BattleSimulator simulator, BattleUnit source, AbilityDefinition ability)
        {
            var targets = TargetSelector.Select(simulator, source, ability);

            return targets.Count == 0 ? null : new Activation(source, ability, targets);
        }

        /// <summary>Returns null when there is no target or it already stands at the destination.</summary>
        private static Activation PlanPush(BattleSimulator simulator, BattleUnit source, AbilityDefinition ability)
        {
            var targets = TargetSelector.Select(simulator, source, ability);

            if (targets.Count == 0 || GetPushDestination(simulator, targets[0], ability.Effect.Position.Value) < 0)
            {
                return null;
            }

            return new Activation(source, ability, targets);
        }

        /// <summary>A paired activation may have moved or killed the target since planning, so it is checked again and skipped silently.</summary>
        private static void ApplyPush(BattleSimulator simulator, Activation activation)
        {
            var target = activation.Targets[0];
            var destination = GetPushDestination(simulator, target, activation.Ability.Effect.Position.Value);

            if (destination < 0)
            {
                return;
            }

            simulator.RecordAbility(activation.Source, activation.Ability.Trigger);
            simulator.MoveUnit(target, destination);
        }

        /// <summary>The living index the target moves to (living units only, a position past the back clamps to the back), or -1 when the target is dead or already there.</summary>
        private static int GetPushDestination(BattleSimulator simulator, BattleUnit target, PushPosition position)
        {
            if (!target.IsAlive)
            {
                return -1;
            }

            var team = simulator.GetTeam(target.Team);
            var last = team.AliveCount - 1;
            var wanted = position == PushPosition.Last ? last : (int)position;
            var destination = Math.Min(wanted, last);

            return destination == team.LivingIndexOf(target) ? -1 : destination;
        }

        private static void ApplyStatChange(BattleSimulator simulator, Activation activation, int sign)
        {
            var effect = activation.Ability.Effect;

            for (var i = 0; i < activation.Targets.Count; i++)
            {
                var target = activation.Targets[i];

                if (sign > 0 && target.IsAlive)
                {
                    target.MaxHp += effect.Hp;
                }

                simulator.ChangeStats(activation.Source, target, sign * effect.Hp, sign * effect.Atk);
            }
        }

        /// <summary>Capped at the target's max hp (its spawn hp plus hp buffs). A target at or above max hp gets a 0 change, which ChangeStats ignores.</summary>
        private static void ApplyHeal(BattleSimulator simulator, Activation activation)
        {
            var effect = activation.Ability.Effect;

            for (var i = 0; i < activation.Targets.Count; i++)
            {
                var target = activation.Targets[i];

                simulator.ChangeStats(activation.Source, target, Math.Max(0, Math.Min(effect.Hp, target.MaxHp - target.Hp)), 0);
            }
        }
    }
}
