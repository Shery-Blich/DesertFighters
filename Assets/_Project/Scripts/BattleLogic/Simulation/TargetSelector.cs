using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;

namespace DesertFighters.Simulation
{
    /// <summary>Picks the units an ability affects. Only living units are ever returned. Adding a target type is one enum value plus one case.</summary>
    internal static class TargetSelector
    {
        public static List<BattleUnit> Select(BattleSimulator simulator, BattleUnit source, TargetDefinition target)
        {
            var results = new List<BattleUnit>();
            var allies = simulator.GetTeam(source.Team);
            var enemies = simulator.GetOpponent(source.Team);

            switch (target.Type)
            {
                case TargetType.Self:
                    results.Add(source);
                    break;
                case TargetType.FrontEnemy:
                    AddIfFound(results, enemies.FrontAlive());
                    break;
                case TargetType.RandomEnemy:
                    results.AddRange(PickRandom(CollectLiving(enemies, null), target.Count, simulator.Random));
                    break;
                case TargetType.AllEnemies:
                    results.AddRange(CollectLiving(enemies, null));
                    break;
                case TargetType.RandomAlly:
                    results.AddRange(PickRandom(CollectLiving(allies, source), target.Count, simulator.Random));
                    break;
                case TargetType.AllAllies:
                    results.AddRange(CollectLiving(allies, source));
                    break;
                case TargetType.AllyAhead:
                    AddIfFound(results, NearestLivingAlly(allies, source, -1));
                    break;
                case TargetType.AllyBehind:
                    AddIfFound(results, NearestLivingAlly(allies, source, 1));
                    break;
            }

            results.RemoveAll(unit => !unit.IsAlive);
            return results;
        }

        private static void AddIfFound(List<BattleUnit> results, BattleUnit unit)
        {
            if (unit != null)
            {
                results.Add(unit);
            }
        }

        private static List<BattleUnit> CollectLiving(BattleTeam team, BattleUnit exclude)
        {
            return team.Order.Where(unit => unit.IsAlive && unit != exclude).ToList();
        }

        /// <summary>Picks up to count distinct units from the pool, which is kept in stable slot order.</summary>
        private static List<BattleUnit> PickRandom(List<BattleUnit> pool, int count, System.Random random)
        {
            var picks = new List<BattleUnit>();

            for (var i = 0; i < count && pool.Count > 0; i++)
            {
                var chosen = random.Next(pool.Count);
                picks.Add(pool[chosen]);
                pool.RemoveAt(chosen);
            }

            return picks;
        }

        /// <summary>The nearest living ally in front of (direction -1) or behind (+1) the source, skipping units that are dying.</summary>
        private static BattleUnit NearestLivingAlly(BattleTeam team, BattleUnit source, int direction)
        {
            var index = team.IndexOf(source);

            return direction < 0
                ? team.Order.Take(index).LastOrDefault(unit => unit.IsAlive)
                : team.Order.Skip(index + 1).FirstOrDefault(unit => unit.IsAlive);
        }
    }
}
