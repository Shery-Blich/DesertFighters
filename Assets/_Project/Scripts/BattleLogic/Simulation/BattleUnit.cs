using DesertFighters.Data;

namespace DesertFighters.Simulation
{
    public sealed class BattleUnit
    {
        public int Id { get; }

        public CharacterDefinition Definition { get; }

        public TeamTypeEnum Team { get; }

        /// <summary>The most hp healing can restore: the hp the unit spawned with, raised by every hp buff. Damage never lowers it.</summary>
        public int MaxHp { get; internal set; }

        public int Hp { get; internal set; }

        public int Atk { get; internal set; }

        /// <summary>The atk lost to debuffs since the unit's last attack. It is given back right after that attack.</summary>
        internal int AtkLostToDebuffs { get; set; }

        /// <summary>A unit faints the moment its hp reaches 0. It stays on the board until its own pending abilities have resolved, then dies.</summary>
        public bool IsAlive => Hp > 0;

        internal BattleUnit(int id, CharacterDefinition definition, TeamTypeEnum team, int hp, int atk)
        {
            Id = id;
            Definition = definition;
            Team = team;
            MaxHp = hp;
            Hp = hp;
            Atk = atk;
        }
    }
}
