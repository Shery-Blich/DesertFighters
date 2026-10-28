using System.Collections.Generic;
using System.Linq;

namespace DesertFighters.Simulation
{
    public sealed class BattleTeam
    {
        private readonly List<BattleUnit> order = new List<BattleUnit>();

        public IReadOnlyList<BattleUnit> Order => order;

        public int AliveCount => order.Count(unit => unit.IsAlive);

        public BattleUnit FrontAlive()
        {
            return order.FirstOrDefault(unit => unit.IsAlive);
        }

        /// <summary>Also its slot on the board.</summary>
        public int IndexOf(BattleUnit unit)
        {
            return order.IndexOf(unit);
        }

        public List<int> UnitIds()
        {
            return order.Select(unit => unit.Id).ToList();
        }

        internal void Add(BattleUnit unit)
        {
            order.Add(unit);
        }

        internal void Remove(BattleUnit unit)
        {
            order.Remove(unit);
        }
    }
}
