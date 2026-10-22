using System;
using System.Collections.Generic;
using DesertFighters.Data;

namespace DesertFighters.Simulation
{
    /// <summary>Resolves abilities in two phases so units acting at the same moment see the same board: Plan picks targets without changing anything, Apply records the activation and carries out its effect. Adding an effect type is one enum value plus one case in each phase.</summary>
    internal static class AbilityResolver
    {
        /// <summary>One planned activation: who acts with which ability, on which targets or with how many summons.</summary>
        internal sealed class Activation
        {
            public BattleUnit Source { get; }

            public AbilityDefinition Ability { get; }

            public List<BattleUnit> Targets { get; }

            public int SummonCount { get; }

            public Activation(BattleUnit source, AbilityDefinition ability, List<BattleUnit> targets, int summonCount)
            {
                Source = source;
                Ability = ability;
                Targets = targets;
                SummonCount = summonCount;
            }
        }

        /// <summary>Returns null when the activation would do nothing (no targets, no room), so it records nothing.</summary>
        public static Activation Plan(BattleSimulator simulator, BattleUnit source, AbilityDefinition ability)
        {
            switch (ability.Effect.Type)
            {
                case EffectType.Damage or EffectType.Buff:
                    return PlanStatChange(simulator, source, ability);

                case EffectType.Summon:
                    return PlanSummon(simulator, source, ability);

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

                case EffectType.Summon:
                    ApplySummon(simulator, activation);

                    break;
            }
        }

        private static Activation PlanStatChange(BattleSimulator simulator, BattleUnit source, AbilityDefinition ability)
        {
            var targets = TargetSelector.Select(simulator, source, ability.Target);

            return targets.Count == 0 ? null : new Activation(source, ability, targets, 0);
        }

        private static Activation PlanSummon(BattleSimulator simulator, BattleUnit source, AbilityDefinition ability)
        {
            var room = FreeRoom(simulator, source);

            return room <= 0 ? null : new Activation(source, ability, null, Math.Min(ability.Effect.SummonCount, room));
        }

        private static void ApplyStatChange(BattleSimulator simulator, Activation activation, int sign)
        {
            var effect = activation.Ability.Effect;

            for (var i = 0; i < activation.Targets.Count; i++)
            {
                simulator.ChangeStats(activation.Source, activation.Targets[i], sign * effect.Hp, sign * effect.Atk);
            }
        }

        /// <summary>Summons follow Super Auto Pets: they take a dying source's slot, or go in front of a living source.</summary>
        private static void ApplySummon(BattleSimulator simulator, Activation activation)
        {
            var source = activation.Source;
            var effect = activation.Ability.Effect;
            var definition = simulator.Repository.Get(effect.SummonId);
            var index = simulator.GetTeam(source.Team).IndexOf(source);

            for (var i = 0; i < activation.SummonCount; i++)
            {
                simulator.SpawnUnit(definition, source.Team, effect.Hp, effect.Atk, index + i, source.Id);
            }

            simulator.EmitReposition(source.Team);
        }

        /// <summary>Dying units hold their slot until they die, so they count against capacity. A dying source's own slot is reused.</summary>
        private static int FreeRoom(BattleSimulator simulator, BattleUnit source)
        {
            var occupied = simulator.GetTeam(source.Team).Order.Count - (source.IsAlive ? 0 : 1);
            
            return simulator.TeamCapacity - occupied;
        }
    }
}
