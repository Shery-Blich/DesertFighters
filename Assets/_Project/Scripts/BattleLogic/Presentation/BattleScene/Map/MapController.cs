using System;
using System.Collections.Generic;
using DesertFighters.Data;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>Only displays a map: nodes, lines and their states. The rules live in ExpeditionController.</summary>
    public sealed class MapController : MonoBehaviour
    {
        [Serializable]
        private struct NodeViewPrefab
        {
            public MapNodeType type;
            public MapNodeView prefab;
        }

        [Header("Map")]
        [SerializeField] private Canvas mapCanvas;
        [SerializeField] private RectTransform mapsContainer;

        [Header("Prefabs")]
        [SerializeField] private MapConnectionLine linePrefab;
        [Tooltip("One MapNodeView variant per node type, each with its own look.")]
        [SerializeField] private List<NodeViewPrefab> nodeViewPrefabs = new List<NodeViewPrefab>();

        private readonly Dictionary<string, BuiltMap> builtMaps = new Dictionary<string, BuiltMap>();

        private struct LinkedLine
        {
            public string fromId;
            public string toId;
            public MapConnectionLine line;
        }

        private sealed class BuiltMap
        {
            public GameObject root;
            public readonly Dictionary<string, MapNodeView> nodeViews = new Dictionary<string, MapNodeView>();
            public readonly List<LinkedLine> lines = new List<LinkedLine>();
        }

        private BuiltMap shown;

        public event Action<MapNodeDefinition> NodeClicked;

        /// <summary>Creates the node views and lines of every valid map once, each under its own hidden parent. A map with a node type that has no prefab is logged and skipped; IsBuilt tells which maps can be shown.</summary>
        public void Build(IReadOnlyList<MapDefinition> maps)
        {
            foreach (var map in maps)
            {
                var prefabs = new List<MapNodeView>(map.Nodes.Count);

                foreach (var node in map.Nodes)
                {
                    var prefab = FindNodeViewPrefab(node.Type);

                    if (prefab == null)
                    {
                        Debug.LogError($"MapController has no node view prefab for node type '{node.Type}' (map '{map.Id}' is skipped).");
                        break;
                    }

                    prefabs.Add(prefab);
                }

                if (prefabs.Count == map.Nodes.Count)
                {
                    builtMaps.Add(map.Id, BuildMap(map, prefabs));
                }
            }
        }

        public bool IsBuilt(MapDefinition map)
        {
            return builtMaps.ContainsKey(map.Id);
        }

        private BuiltMap BuildMap(MapDefinition map, List<MapNodeView> prefabs)
        {
            var root = new GameObject(map.Id, typeof(RectTransform));
            root.SetActive(false);
            var rootTransform = (RectTransform)root.transform;
            rootTransform.SetParent(mapsContainer, false);
            rootTransform.anchoredPosition = Vector2.zero;

            var built = new BuiltMap { root = root };

            for (var i = 0; i < map.Nodes.Count; i++)
            {
                var view = Instantiate(prefabs[i], rootTransform);
                view.Initialize(map.Nodes[i], OnNodeClicked);
                built.nodeViews.Add(map.Nodes[i].Id, view);
            }

            foreach (var node in map.Nodes)
            {
                foreach (var nextId in node.NextNodeIds)
                {
                    var line = Instantiate(linePrefab, rootTransform);
                    line.transform.SetAsFirstSibling();
                    line.Draw(built.nodeViews[node.Id].LineAnchor, built.nodeViews[nextId].LineAnchor);
                    built.lines.Add(new LinkedLine { fromId = node.Id, toId = nextId, line = line });
                }
            }

            return built;
        }

        /// <summary>Shows a built map as a preview: every node and line Locked, no player marker, nothing clickable.</summary>
        public void ShowPreview(MapDefinition map)
        {
            var built = Activate(map);

            foreach (var view in built.nodeViews.Values)
            {
                view.SetState(MapNodeState.Locked);
            }

            foreach (var linked in built.lines)
            {
                linked.line.SetState(MapLineState.Locked);
            }
        }

        /// <summary>Shows a built map with the states of the run.</summary>
        public void Show(MapDefinition map, MapRun run)
        {
            var built = Activate(map);
            var availableIds = run.GetAvailableNodeIds(map);

            foreach (var pair in built.nodeViews)
            {
                pair.Value.SetState(run.GetState(pair.Key, availableIds));
            }

            foreach (var linked in built.lines)
            {
                linked.line.SetState(GetLineState(run, availableIds, linked.fromId, linked.toId));
            }
        }

        public void Hide()
        {
            mapCanvas.enabled = false;

            if (shown != null)
            {
                shown.root.SetActive(false);
                shown = null;
            }
        }

        private BuiltMap Activate(MapDefinition map)
        {
            if (shown != null)
            {
                shown.root.SetActive(false);
            }

            shown = builtMaps[map.Id];
            shown.root.SetActive(true);
            mapCanvas.enabled = true;
            return shown;
        }

        private MapNodeView FindNodeViewPrefab(MapNodeType type)
        {
            foreach (var entry in nodeViewPrefabs)
            {
                if (entry.type == type)
                {
                    return entry.prefab;
                }
            }

            return null;
        }

        private MapLineState GetLineState(MapRun run, HashSet<string> availableIds, string fromId, string toId)
        {
            if (LeadsToNextPick(run, availableIds, fromId, toId))
            {
                return MapLineState.Highlighted;
            }

            if (IsVisited(run, fromId) && IsVisited(run, toId))
            {
                return MapLineState.Traveled;
            }

            return MapLineState.Locked;
        }

        private bool LeadsToNextPick(MapRun run, HashSet<string> availableIds, string fromId, string toId)
        {
            if (fromId == run.CurrentNodeId)
            {
                return availableIds.Contains(toId);
            }

            return toId == run.CurrentNodeId && availableIds.Contains(fromId);
        }

        private bool IsVisited(MapRun run, string nodeId)
        {
            return nodeId == run.CurrentNodeId || run.ClearedNodeIds.Contains(nodeId);
        }

        private void OnNodeClicked(MapNodeView view)
        {
            NodeClicked?.Invoke(view.Definition);
        }
    }
}
