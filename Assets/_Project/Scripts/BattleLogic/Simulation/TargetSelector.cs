using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;

namespace DesertFighters.Simulation
{
    /// <summary>Picks the units an ability affects. Only living units are ever returned, and every pick is a fixed position, so nothing is random. Adding a target type is one enum value plus one case.</summary>
    internal static class TargetSelector
    {
        public static List<BattleUnit> Select(BattleSimulator simulator, BattleUnit source, AbilityDefinition ability)
        {
            var results = new List<BattleUnit>();
            var allies = simulator.GetTeam(source.Team);
            var enemies = simulator.GetOpponent(source.Team);

            switch (ability.Target.Type)
            {
                case TargetType.Self:
                    if (source.IsAlive)
                    {
                        results.Add(source);
                    }

                    break;
                case TargetType.AllyAhead:
                    AddIfFound(results, NearestLivingAlly(allies, source, -1));
                    break;
                case TargetType.AllyBehind:
                    AddIfFound(results, NearestLivingAlly(allies, source, 1));
                    break;
                case TargetType.FirstAlly:
                    AddIfFound(results, FirstLiving(allies, source));
                    break;
                case TargetType.LastAlly:
                    AddIfFound(results, LastLiving(allies, source));
                    break;
                case TargetType.FirstEnemy:
                    AddIfFound(results, enemies.FrontAlive());
                    break;
                case TargetType.LastEnemy:
                    AddIfFound(results, LastLiving(enemies, null));
                    break;
                case TargetType.AllAllies:
                    results.AddRange(CollectLiving(allies, source));
                    break;
                case TargetType.AllEnemies:
                    results.AddRange(CollectLiving(enemies, null));
                    break;
                case TargetType.AllCharacters:
                    // The source's team front to back (the source in its own slot), then the opposing team. A dying source is left out of its own OnDeath.
                    var leftOut = ability.Trigger == TriggerType.OnDeath ? source : null;
                    results.AddRange(CollectLiving(allies, leftOut));
                    results.AddRange(CollectLiving(enemies, null));
                    break;
            }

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

        private static BattleUnit FirstLiving(BattleTeam team, BattleUnit exclude)
        {
            for (var i = 0; i < team.Order.Count; i++)
            {
                var unit = team.Order[i];

                if (unit.IsAlive && unit != exclude)
                {
                    return unit;
                }
            }

            return null;
        }

        private static BattleUnit LastLiving(BattleTeam team, BattleUnit exclude)
        {
            for (var i = team.Order.Count - 1; i >= 0; i--)
            {
                var unit = team.Order[i];

                if (unit.IsAlive && unit != exclude)
                {
                    return unit;
                }
            }

            return null;
        }

        /// <summary>The nearest living ally in front of (direction -1) or behind (+1) the source, skipping units that are dying.</summary>
        private static BattleUnit NearestLivingAlly(BattleTeam team, BattleUnit source, int direction)
        {
            var index = team.IndexOf(source);

            if (direction < 0)
            {
                for (var i = index - 1; i >= 0; i--)
                {
                    if (team.Order[i].IsAlive)
                    {
                        return team.Order[i];
                    }
                }
            }
            else
            {
                for (var i = index + 1; i < team.Order.Count; i++)
                {
                    if (team.Order[i].IsAlive)
                    {
                        return team.Order[i];
                    }
                }
            }

            return null;
        }
    }
}
