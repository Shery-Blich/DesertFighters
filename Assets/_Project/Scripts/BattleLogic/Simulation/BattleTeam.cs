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

        /// <summary>The unit's place among the living units only, front = 0.</summary>
        internal int LivingIndexOf(BattleUnit unit)
        {
            var index = 0;

            foreach (var other in order)
            {
                if (other == unit)
                {
                    return index;
                }

                if (other.IsAlive)
                {
                    index++;
                }
            }

            return -1;
        }

        /// <summary>Takes the unit out and puts it back so it has that place among the living units. Dying units keep their place relative to the living units around them.</summary>
        internal void MoveToLivingIndex(BattleUnit unit, int livingIndex)
        {
            order.Remove(unit);

            var seen = 0;
            var lastLiving = -1;
            var insertAt = -1;

            for (var i = 0; i < order.Count; i++)
            {
                if (!order[i].IsAlive)
                {
                    continue;
                }

                if (seen == livingIndex)
                {
                    insertAt = i;
                    break;
                }

                seen++;
                lastLiving = i;
            }

            order.Insert(insertAt >= 0 ? insertAt : lastLiving + 1, unit);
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
