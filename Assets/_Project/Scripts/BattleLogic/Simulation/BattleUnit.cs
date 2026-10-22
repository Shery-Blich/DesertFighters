using DesertFighters.Data;

namespace DesertFighters.Simulation
{
    /// <summary>Runtime state of one unit in a battle. The only unit type: behavior comes from its definition's abilities.</summary>
    public sealed class BattleUnit
    {
        public int Id { get; }

        public CharacterDefinition Definition { get; }

        public TeamTypeEnum Team { get; }

        public int Hp { get; internal set; }

        public int Atk { get; internal set; }

        /// <summary>A unit faints the moment its hp reaches 0. It stays on the board until its own pending abilities have resolved, then dies.</summary>
        public bool IsAlive => Hp > 0;

        internal BattleUnit(int id, CharacterDefinition definition, TeamTypeEnum team, int hp, int atk)
        {
            Id = id;
            Definition = definition;
            Team = team;
            Hp = hp;
            Atk = atk;
        }
    }
}
