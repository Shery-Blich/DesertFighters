using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;

namespace DesertFighters.Simulation
{
    public abstract class BattleCommand
    {
        public int Step { get; internal set; }

        public override string ToString()
        {
            var values = GetType().GetProperties().Select(property => $"{property.Name}={Format(property.GetValue(this))}");
            return $"{GetType().Name}({string.Join(", ", values)})";
        }

        private static string Format(object value)
        {
            return value is IEnumerable list && !(value is string) ? string.Join(",", list.Cast<object>()) : value?.ToString();
        }
    }

    public sealed class BattleScript
    {
        private readonly List<BattleCommand> commands = new List<BattleCommand>();
        private bool startNewStep = true;

        public IReadOnlyList<BattleCommand> Commands => commands;

        /// <summary>Steps are numbered from 0.</summary>
        public int StepCount { get; private set; }

        public BattleResult? Result { get; internal set; }

        /// <summary>Set when the setup was invalid; the script then has no commands.</summary>
        public string Error { get; }

        public bool HasError => Error != null;

        internal BattleScript(string error = null)
        {
            Error = error;
        }

        /// <summary>A step only exists once it holds a command.</summary>
        internal void BeginStep()
        {
            startNewStep = true;
        }

        internal void Add(BattleCommand command)
        {
            if (startNewStep)
            {
                StepCount++;
                startNewStep = false;
            }

            command.Step = StepCount - 1;
            commands.Add(command);
        }
    }

    public sealed class BattleStartedCommand : BattleCommand
    {
        public IReadOnlyList<StartingUnit> Units { get; }

        public BattleStartedCommand(IReadOnlyList<StartingUnit> units)
        {
            Units = units;
        }
    }

    public sealed class StartingUnit
    {
        public int UnitId { get; }

        public string CharacterId { get; }

        public string DisplayName { get; }

        /// <summary>Only shown, never used by the simulation.</summary>
        public CharacterClass? Class { get; }

        public TeamTypeEnum Team { get; }

        public int Slot { get; }

        public int Hp { get; }

        public int Atk { get; }

        /// <summary>The descriptions of the unit's abilities that have one, in order. Only shown, never used by the simulation.</summary>
        public IReadOnlyList<string> AbilityDescriptions { get; }

        public StartingUnit(int unitId, string characterId, string displayName, CharacterClass? characterClass, TeamTypeEnum team, int slot, int hp, int atk, IReadOnlyList<string> abilityDescriptions)
        {
            AbilityDescriptions = abilityDescriptions;
            UnitId = unitId;
            CharacterId = characterId;
            DisplayName = displayName;
            Class = characterClass;
            Team = team;
            Slot = slot;
            Hp = hp;
            Atk = atk;
        }

        public override string ToString()
        {
            return $"{Team}{Slot}:{UnitId}:{CharacterId}:{DisplayName}:{Class}:{Hp}/{Atk}";
        }
    }

    public sealed class AbilityTriggeredCommand : BattleCommand
    {
        public int SourceId { get; }

        public TriggerType Trigger { get; }

        /// <summary>The ability's designer-written text, or null when it has none. Only shown, never used by the simulation.</summary>
        public string Description { get; }

        public AbilityTriggeredCommand(int sourceId, TriggerType trigger, string description)
        {
            SourceId = sourceId;
            Trigger = trigger;
            Description = description;
        }
    }

    public sealed class AttackCommand : BattleCommand
    {
        public int AttackerId { get; }

        public int TargetId { get; }

        public AttackCommand(int attackerId, int targetId)
        {
            AttackerId = attackerId;
            TargetId = targetId;
        }
    }

    public sealed class StatChangedCommand : BattleCommand
    {
        public int TargetId { get; }

        public int SourceId { get; }

        public int HpAmount { get; }

        public int AtkAmount { get; }

        public int ResultHp { get; }

        public int ResultAtk { get; }

        public StatChangedCommand(int targetId, int sourceId, int hpAmount, int atkAmount, int resultHp, int resultAtk)
        {
            TargetId = targetId;
            SourceId = sourceId;
            HpAmount = hpAmount;
            AtkAmount = atkAmount;
            ResultHp = resultHp;
            ResultAtk = resultAtk;
        }
    }

    public sealed class UnitDiedCommand : BattleCommand
    {
        public int UnitId { get; }

        public UnitDiedCommand(int unitId)
        {
            UnitId = unitId;
        }
    }

    public sealed class TeamRepositionedCommand : BattleCommand
    {
        public TeamTypeEnum Team { get; }

        public IReadOnlyList<int> OrderedUnitIds { get; }

        public TeamRepositionedCommand(TeamTypeEnum team, IReadOnlyList<int> orderedUnitIds)
        {
            Team = team;
            OrderedUnitIds = orderedUnitIds;
        }
    }

    public sealed class BattleEndedCommand : BattleCommand
    {
        public BattleResult Result { get; }

        public BattleEndedCommand(BattleResult result)
        {
            Result = result;
        }
    }
}
