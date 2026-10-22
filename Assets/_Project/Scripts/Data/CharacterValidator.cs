using System;
using System.Collections.Generic;

namespace DesertFighters.Data
{
    /// <summary>Checks a parsed character for values the simulation cannot run with, with stakeholder-readable messages.</summary>
    internal static class CharacterValidator
    {
        public static void Validate(string source, CharacterDefinition character, List<string> errors)
        {
            if (character.IdInFile != null)
            {
                errors.Add($"{source}: remove the 'id' field; a character's id is its file name.");
            }

            if (string.IsNullOrWhiteSpace(character.DisplayName))
            {
                errors.Add($"{source}: 'displayName' must not be empty.");
            }

            if (character.Hp < 1)
            {
                errors.Add($"{source}: 'hp' must be at least 1 (found {character.Hp}).");
            }

            if (character.Atk < 1)
            {
                errors.Add($"{source}: 'atk' must be at least 1 (found {character.Atk}).");
            }

            for (var i = 0; i < character.Abilities.Count; i++)
            {
                ValidateAbility($"{source}: abilities[{i}]", character.Abilities[i], errors);
            }
        }

        private static void ValidateAbility(string where, AbilityDefinition ability, List<string> errors)
        {
            if (ability == null)
            {
                errors.Add($"{where} is empty.");
                return;
            }

            if (!Enum.IsDefined(typeof(TriggerType), ability.Trigger))
            {
                errors.Add($"{where}.trigger: '{ability.Trigger}' is not a valid trigger.");
            }

            if (!Enum.IsDefined(typeof(TargetType), ability.Target.Type))
            {
                errors.Add($"{where}.target.type: '{ability.Target.Type}' is not a valid target type.");
            }

            if (!Enum.IsDefined(typeof(EffectType), ability.Effect.Type))
            {
                errors.Add($"{where}.effect.type: '{ability.Effect.Type}' is not a valid effect type.");
                return;
            }

            ValidateTarget(where, ability, errors);

            switch (ability.Effect.Type)
            {
                case EffectType.Damage or EffectType.Buff:
                    ValidateStatChange(where, ability.Effect, errors);
                    break;
                case EffectType.Summon:
                    ValidateSummon(where, ability, errors);
                    break;
            }
        }

        private static void ValidateTarget(string where, AbilityDefinition ability, List<string> errors)
        {
            var target = ability.Target;
            var isRandom = target.Type == TargetType.RandomEnemy || target.Type == TargetType.RandomAlly;

            if (isRandom && target.Count < 1)
            {
                errors.Add($"{where}.target.count must be at least 1 for {target.Type} (found {target.Count}).");
            }
        }

        private static void ValidateStatChange(string where, EffectDefinition effect, List<string> errors)
        {
            if (effect.Hp < 0 || effect.Atk < 0)
            {
                errors.Add($"{where}.effect: 'hp' and 'atk' must not be negative; use the Damage or Buff type for direction.");
            }

            if (effect.Hp == 0 && effect.Atk == 0)
            {
                errors.Add($"{where}.effect: 'hp' and 'atk' are both 0, so the {effect.Type} would do nothing.");
            }
        }

        private static void ValidateSummon(string where, AbilityDefinition ability, List<string> errors)
        {
            var effect = ability.Effect;

            if (string.IsNullOrWhiteSpace(effect.SummonId))
            {
                errors.Add($"{where}.effect: 'summonId' is required for Summon.");
            }

            if (effect.SummonCount < 1)
            {
                errors.Add($"{where}.effect: 'summonCount' must be at least 1 (found {effect.SummonCount}).");
            }

            if (effect.Hp < 1)
            {
                errors.Add($"{where}.effect: 'hp' is the summon's hp and must be at least 1 (found {effect.Hp}).");
            }

            if (effect.Atk < 1)
            {
                errors.Add($"{where}.effect: 'atk' is the summon's atk and must be at least 1 (found {effect.Atk}).");
            }

            if (ability.Target.Type != TargetType.Self)
            {
                errors.Add($"{where}.target: Summon abilities must use the 'Self' target type (found {ability.Target.Type}).");
            }
        }
    }
}
