using System.Collections.Generic;
using System.Text;
using DesertFighters.Data;

namespace DesertFighters.Presentation
{
    /// <summary>Writes an ability as one line from its data alone, e.g. "On death -> Buff friend behind +2 Hp +2 Atk".</summary>
    public static class AbilityText
    {
        public static string Describe(AbilityDefinition ability)
        {
            var text = new StringBuilder();
            text.Append(DescribeTrigger(ability.Trigger));
            text.Append(" -> ");
            text.Append(ability.Effect.Type.ToString());
            text.Append(' ');
            text.Append(DescribeTarget(ability.Target.Type));
            AppendAmounts(text, ability.Effect);
            return text.ToString();
        }

        /// <summary>Words are runs of letters or digits, so "->" is not one and "+2" is.</summary>
        public static int CountWords(string text)
        {
            var words = 0;
            var inWord = false;

            foreach (var character in text)
            {
                var isWordCharacter = char.IsLetterOrDigit(character);

                if (isWordCharacter && !inWord)
                {
                    words++;
                }

                inWord = isWordCharacter;
            }

            return words;
        }

        public static string DescribeTrigger(TriggerType trigger)
        {
            switch (trigger)
            {
                case TriggerType.OnHurt:
                    return "On hurt";
                case TriggerType.OnAttack:
                    return "On attack";
                case TriggerType.OnBattleStart:
                    return "On battle start";
                case TriggerType.OnDeath:
                    return "On death";
                default:
                    return SplitWords(trigger.ToString(), true);
            }
        }

        public static string DescribeTarget(TargetType target)
        {
            switch (target)
            {
                case TargetType.Self:
                    return "self";
                case TargetType.AllyAhead:
                    return "friend ahead";
                case TargetType.AllyBehind:
                    return "friend behind";
                case TargetType.FirstAlly:
                    return "front friend";
                case TargetType.LastAlly:
                    return "last friend";
                case TargetType.FirstEnemy:
                    return "front enemy";
                case TargetType.LastEnemy:
                    return "last enemy";
                case TargetType.AllAllies:
                    return "all friends";
                case TargetType.AllEnemies:
                    return "all enemies";
                case TargetType.AllCharacters:
                    return "everyone";
                default:
                    return SplitWords(target.ToString(), false);
            }
        }

        /// <summary>Damage shows as a loss; Buff and Heal as a gain. Zero amounts are left out.</summary>
        private static void AppendAmounts(StringBuilder text, EffectDefinition effect)
        {
            var sign = effect.Type == EffectType.Damage ? "-" : "+";

            if (effect.Hp != 0)
            {
                text.Append($" {sign}{System.Math.Abs(effect.Hp)} Hp");
            }

            if (effect.Atk != 0)
            {
                text.Append($" {sign}{System.Math.Abs(effect.Atk)} Atk");
            }
        }

        /// <summary>For enum values added later: "OnLevelUp" becomes "On level up".</summary>
        private static string SplitWords(string name, bool capitalFirst)
        {
            var words = new List<string>();
            var current = new StringBuilder();

            foreach (var character in name)
            {
                if (char.IsUpper(character) && current.Length > 0)
                {
                    words.Add(current.ToString());
                    current.Clear();
                }

                current.Append(char.ToLowerInvariant(character));
            }

            words.Add(current.ToString());
            var text = string.Join(" ", words);
            return capitalFirst && text.Length > 0 ? char.ToUpperInvariant(text[0]) + text.Substring(1) : text;
        }
    }
}
