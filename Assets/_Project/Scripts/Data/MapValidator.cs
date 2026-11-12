using System.Collections.Generic;
using System.Linq;

namespace DesertFighters.Data
{
    public static class MapValidator
    {
        public static void Validate(MapDefinition map, CharacterRepository repository, int enemyCapacity, List<string> errors)
        {
            if (string.IsNullOrWhiteSpace(map.Id))
            {
                errors.Add("'id' must not be empty.");
            }

            if (string.IsNullOrWhiteSpace(map.DisplayName))
            {
                errors.Add("'displayName' must not be empty.");
            }

            if (map.Nodes.Count == 0)
            {
                errors.Add("'nodes' must not be empty.");
                return;
            }

            var nodeById = new Dictionary<string, MapNodeDefinition>();

            for (var i = 0; i < map.Nodes.Count; i++)
            {
                var node = map.Nodes[i];

                if (node == null)
                {
                    errors.Add($"nodes[{i}] is empty.");
                }
                else if (string.IsNullOrWhiteSpace(node.Id))
                {
                    errors.Add($"nodes[{i}].id: 'id' must not be empty.");
                }
                else if (!nodeById.TryAdd(node.Id, node))
                {
                    errors.Add($"nodes[{i}].id: duplicate node id '{node.Id}'.");
                }
            }

            var startNodes = map.Nodes.Where(node => node != null && node.Type == MapNodeType.Start).ToList();

            if (startNodes.Count != 1)
            {
                errors.Add($"nodes: the map must have exactly one node of type 'Start' (found {startNodes.Count}).");
            }

            for (var i = 0; i < map.Nodes.Count; i++)
            {
                var node = map.Nodes[i];

                if (node == null)
                {
                    continue;
                }

                ValidateConnections(i, node, nodeById, errors);
                ValidateEnemies(i, node, repository, enemyCapacity, errors);
            }

            if (startNodes.Count == 1 && !string.IsNullOrWhiteSpace(startNodes[0].Id) && !ReachesEnd(startNodes[0].Id, nodeById))
            {
                errors.Add($"nodes: no Boss or Extraction node is reachable from the Start node '{startNodes[0].Id}' (unreachable boss).");
            }
        }

        private static void ValidateConnections(int index, MapNodeDefinition node, Dictionary<string, MapNodeDefinition> nodeById, List<string> errors)
        {
            for (var j = 0; j < node.NextNodeIds.Count; j++)
            {
                var targetId = node.NextNodeIds[j];

                if (targetId == node.Id)
                {
                    errors.Add($"nodes[{index}].nextNodeIds[{j}]: node '{node.Id}' cannot link to itself.");
                }
                else if (targetId == null || !nodeById.ContainsKey(targetId))
                {
                    errors.Add($"nodes[{index}].nextNodeIds[{j}]: target node '{targetId}' was not found in nodes.");
                }
            }
        }

        private static void ValidateEnemies(int index, MapNodeDefinition node, CharacterRepository repository, int enemyCapacity, List<string> errors)
        {
            if (node.Type == MapNodeType.Start || node.Type == MapNodeType.Extraction)
            {
                if (node.EnemyLineup.Count > 0)
                {
                    errors.Add($"nodes[{index}].enemyLineup: node of type '{node.Type}' must have no enemies.");
                }

                if (node.BonusHp != 0)
                {
                    errors.Add($"nodes[{index}].bonusHp: node of type '{node.Type}' must have no bonus stats.");
                }

                if (node.BonusAtk != 0)
                {
                    errors.Add($"nodes[{index}].bonusAtk: node of type '{node.Type}' must have no bonus stats.");
                }

                return;
            }

            if (node.EnemyLineup.Count == 0)
            {
                errors.Add($"nodes[{index}].enemyLineup: node of type '{node.Type}' must have a non-empty enemy lineup.");
            }
            else if (node.EnemyLineup.Count > enemyCapacity)
            {
                errors.Add($"nodes[{index}].enemyLineup: enemy lineup has {node.EnemyLineup.Count} characters, but the limit is {enemyCapacity}.");
            }

            for (var k = 0; k < node.EnemyLineup.Count; k++)
            {
                var characterId = node.EnemyLineup[k];

                if (characterId == null || !repository.Contains(characterId))
                {
                    errors.Add($"nodes[{index}].enemyLineup[{k}]: unknown character id '{characterId}'.");
                }
            }
        }

        private static bool ReachesEnd(string startNodeId, Dictionary<string, MapNodeDefinition> nodeById)
        {
            var visited = new HashSet<string> { startNodeId };
            var queue = new Queue<string>();
            queue.Enqueue(startNodeId);

            while (queue.Count > 0)
            {
                var node = nodeById[queue.Dequeue()];

                if (node.Type == MapNodeType.Boss || node.Type == MapNodeType.Extraction)
                {
                    return true;
                }

                foreach (var nextId in node.NextNodeIds)
                {
                    if (nextId != null && nodeById.ContainsKey(nextId) && visited.Add(nextId))
                    {
                        queue.Enqueue(nextId);
                    }
                }
            }

            return false;
        }
    }
}
