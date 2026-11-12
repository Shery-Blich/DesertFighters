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
        [SerializeField] private RectTransform nodesContainer;
        [SerializeField] private RectTransform linesContainer;

        [Header("Prefabs")]
        [SerializeField] private MapConnectionLine linePrefab;
        [Tooltip("One MapNodeView variant per node type, each with its own look.")]
        [SerializeField] private List<NodeViewPrefab> nodeViewPrefabs = new List<NodeViewPrefab>();

        private readonly Dictionary<string, MapNodeView> nodeViews = new Dictionary<string, MapNodeView>();
        private readonly List<LinkedLine> lines = new List<LinkedLine>();

        private struct LinkedLine
        {
            public string fromId;
            public string toId;
            public MapConnectionLine line;
        }

        private MapDefinition map;

        public event Action<MapNodeDefinition> NodeClicked;

        /// <summary>Creates the node views and lines of a valid map. Call once.</summary>
        public void Build(MapDefinition mapDefinition)
        {
            map = mapDefinition;

            foreach (var node in map.Nodes)
            {
                var prefab = FindNodeViewPrefab(node.Type);

                if (prefab == null)
                {
                    Debug.LogError($"MapController has no node view prefab for node type '{node.Type}'.");
                    return;
                }

                var view = Instantiate(prefab, nodesContainer);
                view.Initialize(node, OnNodeClicked);
                nodeViews.Add(node.Id, view);
            }

            foreach (var node in map.Nodes)
            {
                foreach (var nextId in node.NextNodeIds)
                {
                    var line = Instantiate(linePrefab, linesContainer);
                    line.Draw(nodeViews[node.Id].LineAnchor, nodeViews[nextId].LineAnchor);
                    lines.Add(new LinkedLine { fromId = node.Id, toId = nextId, line = line });
                }
            }
        }

        /// <summary>Shows the map.</summary>
        public void Show(MapRun run)
        {
            mapCanvas.enabled = true;

            foreach (var pair in nodeViews)
            {
                pair.Value.SetState(run.GetState(map, pair.Key));
            }

            foreach (var linked in lines)
            {
                linked.line.SetState(GetLineState(run, linked.fromId, linked.toId));
            }
        }

        public void Hide()
        {
            mapCanvas.enabled = false;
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

        private MapLineState GetLineState(MapRun run, string fromId, string toId)
        {
            if (LeadsToNextPick(run, fromId, toId))
            {
                return MapLineState.Highlighted;
            }

            if (IsVisited(run, fromId) && IsVisited(run, toId))
            {
                return MapLineState.Traveled;
            }

            return MapLineState.Locked;
        }

        private bool LeadsToNextPick(MapRun run, string fromId, string toId)
        {
            return fromId == run.CurrentNodeId && !IsVisited(run, toId) && map.Nodes.Find(node => node.Id == fromId).NextNodeIds.Contains(toId);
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
