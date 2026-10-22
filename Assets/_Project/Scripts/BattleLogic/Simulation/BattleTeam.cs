using System;
using System.Collections.Generic;
using System.Linq;

namespace DesertFighters.Simulation
{
    /// <summary>A team as an ordered queue, front (index 0) to back. A fainted unit stays listed only while abilities of its own are still pending.</summary>
    public sealed class BattleTeam
    {
        private readonly List<BattleUnit> order = new List<BattleUnit>();

        public IReadOnlyList<BattleUnit> Order => order;

        public int AliveCount => order.Count(unit => unit.IsAlive);

        /// <summary>The living unit closest to the front, or null when the whole team has fainted.</summary>
        public BattleUnit FrontAlive()
        {
            return order.FirstOrDefault(unit => unit.IsAlive);
        }

        /// <summary>The unit's index in the queue, which is also its slot on the board.</summary>
        public int IndexOf(BattleUnit unit)
        {
            return order.IndexOf(unit);
        }

        /// <summary>Ids of the listed units, front to back.</summary>
        public List<int> UnitIds()
        {
            return order.Select(unit => unit.Id).ToList();
        }

        internal void Insert(int index, BattleUnit unit)
        {
            order.Insert(Math.Min(index, order.Count), unit);
        }

        internal void Remove(BattleUnit unit)
        {
            order.Remove(unit);
        }
    }
}
