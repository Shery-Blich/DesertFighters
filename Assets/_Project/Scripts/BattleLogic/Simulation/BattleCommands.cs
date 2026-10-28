using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;

namespace DesertFighters.Simulation
{
    /// <summary>One thing that happened in the battle. Commands sharing a Step happened at the same moment.</summary>
    public abstract class BattleCommand
    {
        public int Step { get; internal set; }

        /// <summary>The command's type and property values, for logs and tests.</summary>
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

    /// <summary>The full output of a battle: its commands in play order, the result, or a setup error.</summary>
    public sealed class BattleScript
    {
        private readonly List<BattleCommand> commands = new List<BattleCommand>();
        private bool startNewStep = true;

        /// <summary>Every command in order. Commands with the same Step happen at the same moment.</summary>
        public IReadOnlyList<BattleCommand> Commands => commands;

        /// <summary>How many steps the commands span (steps are numbered from 0).</summary>
        public int StepCount { get; private set; }

        /// <summary>Who won, or null when the script failed.</summary>
        public BattleResult? Result { get; internal set; }

        /// <summary>Set when the setup was invalid; the script then has no commands.</summary>
        public string Error { get; }

        public bool HasError => Error != null;

        internal BattleScript(string error = null)
        {
            Error = error;
        }

        /// <summary>The next added command opens a new step. A step only exists once it holds a command.</summary>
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

    /// <summary>The battle began with these lineups. Holds the starting units of both teams, player first, each team in slot order.</summary>
    public sealed class BattleStartedCommand : BattleCommand
    {
        public IReadOnlyList<StartingUnit> Units { get; }

        public BattleStartedCommand(IReadOnlyList<StartingUnit> units)
        {
            Units = units;
        }
    }

    /// <summary>One unit of a starting lineup, as carried by BattleStartedCommand.</summary>
    public sealed class StartingUnit
    {
        public int UnitId { get; }

        public string CharacterId { get; }

        public string DisplayName { get; }

        /// <summary>The character's class, or null when it has none. Only shown, never used by the simulation.</summary>
        public CharacterClass? Class { get; }

        public TeamTypeEnum Team { get; }

        public int Slot { get; }

        public int Hp { get; }

        public int Atk { get; }

        public StartingUnit(int unitId, string characterId, string displayName, CharacterClass? characterClass, TeamTypeEnum team, int slot, int hp, int atk)
        {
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

    /// <summary>A unit's ability activated.</summary>
    public sealed class AbilityTriggeredCommand : BattleCommand
    {
        public int SourceId { get; }

        public TriggerType Trigger { get; }

        public AbilityTriggeredCommand(int sourceId, TriggerType trigger)
        {
            SourceId = sourceId;
            Trigger = trigger;
        }
    }

    /// <summary>A unit attacked another unit.</summary>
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

    /// <summary>A unit's hp and/or atk changed: negative amounts are damage, positive are buffs. Carries the resulting values.</summary>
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

    /// <summary>A unit died and leaves the board.</summary>
    public sealed class UnitDiedCommand : BattleCommand
    {
        public int UnitId { get; }

        public UnitDiedCommand(int unitId)
        {
            UnitId = unitId;
        }
    }

    /// <summary>A team's queue changed; carries the new order, front to back.</summary>
    public sealed class TeamRepositionedCommand : BattleCommand
    {
        public TeamTypeEnum Team { get; }

        /// <summary>Instance ids of the team's units, front to back.</summary>
        public IReadOnlyList<int> OrderedUnitIds { get; }

        public TeamRepositionedCommand(TeamTypeEnum team, IReadOnlyList<int> orderedUnitIds)
        {
            Team = team;
            OrderedUnitIds = orderedUnitIds;
        }
    }

    /// <summary>The battle is over. Always the last command.</summary>
    public sealed class BattleEndedCommand : BattleCommand
    {
        public BattleResult Result { get; }

        public BattleEndedCommand(BattleResult result)
        {
            Result = result;
        }
    }
}
