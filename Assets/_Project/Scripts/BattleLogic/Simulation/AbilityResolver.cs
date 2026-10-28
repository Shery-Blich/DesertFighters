using System;
using System.Collections.Generic;
using DesertFighters.Data;

namespace DesertFighters.Simulation
{
    /// <summary>Resolves abilities in two phases so units acting at the same moment see the same board: Plan picks targets without changing anything, Apply records the activation and carries out its effect. Adding an effect type is one enum value plus one case in each phase.</summary>
    internal static class AbilityResolver
    {
        /// <summary>One planned activation: who acts with which ability, on which targets.</summary>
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

        /// <summary>Returns null when the activation would do nothing (no targets), so it records nothing.</summary>
        public static Activation Plan(BattleSimulator simulator, BattleUnit source, AbilityDefinition ability)
        {
            switch (ability.Effect.Type)
            {
                case EffectType.Damage or EffectType.Buff or EffectType.Heal:
                    return PlanStatChange(simulator, source, ability);

                default:
                    return null;
            }
        }

        public static void Apply(BattleSimulator simulator, Activation activation)
        {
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

        /// <summary>Restores hp up to the target's max hp (its spawn hp plus hp buffs). A target at or above max hp gets a 0 change, which ChangeStats ignores.</summary>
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
