using System;
using System.Collections.Generic;
using DesertFighters.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>Only displays a map: nodes, lines, their states, and the reward and victory popups (which can also show over the battle). The rules live in ExpeditionController.</summary>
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
        [SerializeField] private GameObject background;
        [SerializeField] private GameObject title;

        [Header("Prefabs")]
        [SerializeField] private MapNodeView nodeViewPrefab;
        [SerializeField] private MapConnectionLine linePrefab;
        [SerializeField] private List<NodeVisual> nodeVisuals = new List<NodeVisual>();
        [Tooltip("Shown instead of the type look on the node where the player stands.")]
        [SerializeField] private GameObject playerVisual;

        [Header("Popups")]
        [Tooltip("Full-screen dimmer behind the popups. It blocks clicks, so the battle HUD cannot be used while a popup is open.")]
        [SerializeField] private GameObject popupBackdrop;
        [SerializeField] private GameObject victoryPanel;
        [SerializeField] private TMP_Text victoryLabel;
        [SerializeField] private Button victoryRestartButton;
        [SerializeField] private GameObject rewardPanel;
        [SerializeField] private TMP_Text rewardLabel;
        [SerializeField] private Button rewardOkButton;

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

        public event Action RestartClicked;

        public event Action RewardContinueClicked;

        private void OnEnable()
        {
            victoryRestartButton.onClick.AddListener(OnRestartClicked);
            rewardOkButton.onClick.AddListener(OnRewardContinueClicked);
        }

        private void OnDisable()
        {
            victoryRestartButton.onClick.RemoveListener(OnRestartClicked);
            rewardOkButton.onClick.RemoveListener(OnRewardContinueClicked);
        }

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

        /// <summary>Shows the map alone, with no popup.</summary>
        public void Show(MapRun run)
        {
            SetMapVisible(true);
            SetPopups(false, false);
            mapCanvas.enabled = true;

            foreach (var pair in nodeViews)
            {
                pair.Value.SetState(run.GetState(map, pair.Key));
            }

            foreach (var linked in lines)
            {
                linked.line.SetState(GetLineState(run.GetState(map, linked.fromId), run.GetState(map, linked.toId)));
            }
        }

        public void Hide()
        {
            mapCanvas.enabled = false;
        }

        /// <summary>Shows the run-complete panel. Over the battle there is no map behind it; from the map it keeps the map background.</summary>
        public void ShowVictory(string message)
        {
            SetMapVisible(false);
            background.SetActive(mapCanvas.enabled);
            victoryLabel.text = message;
            SetPopups(true, false);
            mapCanvas.enabled = true;
        }

        /// <summary>Shows the recruited characters as a popup over whatever is behind the canvas (the battle), with no map.</summary>
        public void ShowReward(IReadOnlyList<string> characterIds)
        {
            SetMapVisible(false);
            rewardLabel.text = $"Recruited:\n{string.Join(", ", characterIds)}";
            SetPopups(false, true);
            mapCanvas.enabled = true;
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

        private void SetMapVisible(bool visible)
        {
            background.SetActive(visible);
            title.SetActive(visible);
            nodesContainer.gameObject.SetActive(visible);
            linesContainer.gameObject.SetActive(visible);
        }

        private void SetPopups(bool victory, bool reward)
        {
            popupBackdrop.SetActive(victory || reward);
            victoryPanel.SetActive(victory);
            rewardPanel.SetActive(reward);
        }

        private static MapLineState GetLineState(MapNodeState from, MapNodeState to)
        {
            if (from == MapNodeState.Current && to == MapNodeState.Available)
            {
                return MapLineState.Highlighted;
            }

            var fromReached = from == MapNodeState.Current || from == MapNodeState.Cleared;
            var toReached = to == MapNodeState.Current || to == MapNodeState.Cleared;
            return fromReached && toReached ? MapLineState.Traveled : MapLineState.Locked;
        }

        private void OnNodeClicked(MapNodeView view)
        {
            NodeClicked?.Invoke(view.Definition);
        }

        private void OnRestartClicked()
        {
            RestartClicked?.Invoke();
        }

        private void OnRewardContinueClicked()
        {
            RewardContinueClicked?.Invoke();
        }
    }
}
