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
        private struct NodeVisual
        {
            public MapNodeType type;
            public GameObject prefab;
        }

        [Header("Map")]
        [SerializeField] private Canvas mapCanvas;
        [SerializeField] private RectTransform nodesContainer;
        [SerializeField] private RectTransform linesContainer;

        [Header("Prefabs")]
        [SerializeField] private MapNodeView nodeViewPrefab;
        [SerializeField] private MapConnectionLine linePrefab;
        [SerializeField] private List<NodeVisual> nodeVisuals = new List<NodeVisual>();
        [Tooltip("Shown instead of the type look on the node where the player stands.")]
        [SerializeField] private GameObject playerVisual;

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
                var view = Instantiate(nodeViewPrefab, nodesContainer);
                view.Initialize(node, OnNodeClicked);
                ApplyVisual(view, node.Type);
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

        private void ApplyVisual(MapNodeView view, MapNodeType type)
        {
            foreach (var visual in nodeVisuals)
            {
                if (visual.type == type)
                {
                    view.ApplyVisual(visual.prefab, playerVisual);
                    return;
                }
            }

            Debug.LogError($"MapController has no visual prefab for node type '{type}'.");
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
