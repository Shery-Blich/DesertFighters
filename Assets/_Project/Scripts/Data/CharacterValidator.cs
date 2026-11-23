using System;
using System.Collections.Generic;

namespace DesertFighters.Data
{
    internal static class CharacterValidator
    {
        public static void Validate(CharacterDefinition character, List<string> errors)
        {
            if (string.IsNullOrWhiteSpace(character.DisplayName))
            {
                errors.Add($"'displayName' must not be empty.");
            }

            if (character.Class.HasValue && !Enum.IsDefined(typeof(CharacterClass), character.Class.Value))
            {
                errors.Add($"class: '{character.Class.Value}' is not a valid class.");
            }

            if (character.Hp < 1)
            {
                errors.Add($"'hp' must be at least 1 (found {character.Hp}).");
            }

            if (character.Atk < 1)
            {
                errors.Add($"'atk' must be at least 1 (found {character.Atk}).");
            }

            for (var i = 0; i < character.Abilities.Count; i++)
            {
                ValidateAbility($"abilities[{i}]", character.Abilities[i], errors);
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
            else if (ability.Trigger == TriggerType.OnDeath && ability.Target.Type == TargetType.Self)
            {
                errors.Add($"{where}.target.type: an OnDeath ability cannot target Self.");
            }

            if (!Enum.IsDefined(typeof(EffectType), ability.Effect.Type))
            {
                errors.Add($"{where}.effect.type: '{ability.Effect.Type}' is not a valid effect type.");
                return;
            }

            switch (ability.Effect.Type)
            {
                case EffectType.Damage or EffectType.Buff:
                    ValidateStatChange(where, ability.Effect, errors);
                    break;
                case EffectType.Heal:
                    ValidateHeal(where, ability.Effect, errors);
                    break;
                case EffectType.Push:
                    ValidatePush(where, ability, errors);
                    break;
            }

            if (ability.Effect.Type != EffectType.Push && ability.Effect.Position.HasValue)
            {
                errors.Add($"{where}.effect: 'position' is only used by a Push.");
            }
        }

        private static void ValidatePush(string where, AbilityDefinition ability, List<string> errors)
        {
            var effect = ability.Effect;

            if (!effect.Position.HasValue)
            {
                errors.Add($"{where}.effect: 'position' is required for a Push.");
            }
            else if (!Enum.IsDefined(typeof(PushPosition), effect.Position.Value))
            {
                errors.Add($"{where}.effect.position: '{effect.Position.Value}' is not a valid push position.");
            }

            if (effect.Hp != 0 || effect.Atk != 0)
            {
                errors.Add($"{where}.effect: 'hp' and 'atk' must be 0 for a Push (found hp {effect.Hp}, atk {effect.Atk}); a Push only moves its target.");
            }

            var type = ability.Target.Type;

            if (type == TargetType.AllAllies || type == TargetType.AllEnemies || type == TargetType.AllCharacters)
            {
                errors.Add($"{where}.target.type: a Push needs a single target; '{type}' targets several units.");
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

        private static void ValidateHeal(string where, EffectDefinition effect, List<string> errors)
        {
            if (effect.Hp < 1)
            {
                errors.Add($"{where}.effect: 'hp' is the amount healed and must be at least 1 (found {effect.Hp}).");
            }

            if (effect.Atk != 0)
            {
                errors.Add($"{where}.effect: 'atk' must be 0 for a Heal (found {effect.Atk}); a Heal only restores hp.");
            }
        }
    }
}
