using System.Collections.Generic;
using DesertFighters.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>The benched characters as a scrolling list of cards on the left edge. Listens to its cards: vertical drags scroll the list, sideways drags go to the arranger. Previews insert a transparent card and show the dragged card faded.</summary>
    public sealed class BenchSidebar : MonoBehaviour
    {
        private const float OPEN_EPSILON = 0.001f;

        [Header("References")]
        [SerializeField] private Canvas canvas;
        [Tooltip("The panel that slides in and out. Its width is the space the camera leaves for it.")]
        [SerializeField] private RectTransform panel;
        [SerializeField] private ScrollRect scroll;
        [SerializeField] private RectTransform content;
        [SerializeField] private CharacterCard cardPrefab;
        [SerializeField] private Button toggleButton;
        [SerializeField] private TMP_Text toggleLabel;
        [SerializeField] private OrthographicWidthFitter cameraFitter;
        [SerializeField] private LineupDragInput arranger;

        private readonly Vector3[] parentCorners = new Vector3[4];
        private readonly List<int> listedKeys = new List<int>();
        private readonly List<CharacterDefinition> listedDefinitions = new List<CharacterDefinition>();
        private CharacterCardList cards;
        private Roster roster;
        private CharacterRepository repository;
        private DraggedCard proxy;
        private OwnedCharacter ghost;
        private int draggedInstanceId = -1;
        private bool available;
        private bool open = true;

        /// <summary>The panel is on screen enough to take drops.</summary>
        public bool IsShown => available && open;

        private void OnEnable()
        {
            toggleButton.onClick.AddListener(OnToggleClicked);
        }

        private void OnDisable()
        {
            toggleButton.onClick.RemoveListener(OnToggleClicked);
        }

        private void OnDestroy()
        {
            if (cards != null)
            {
                cards.DragStarted -= OnCardDragStarted;
                cards.Dragged -= OnCardDragged;
                cards.DragEnded -= OnCardDragEnded;
                cards.Dispose();
            }
        }

        private void LateUpdate()
        {
            var fraction = WidthFraction();
            cameraFitter.SetLeftInset(IsShown ? fraction : 0f);
            var shown = fraction > 0f ? Mathf.Clamp01(cameraFitter.LeftInset / fraction) : 0f;
            panel.anchoredPosition = new Vector2(-panel.rect.width * (1f - shown), panel.anchoredPosition.y);
            panel.gameObject.SetActive(shown > OPEN_EPSILON);
            toggleButton.gameObject.SetActive(available);
            toggleLabel.text = open ? "Hide" : "Show";
        }

        /// <summary>Hidden while there is no setup (the battle is running); the camera takes the full width.</summary>
        public void SetAvailable(bool value)
        {
            if (value && !available)
            {
                open = true;
            }

            available = value;
        }

        public void Refresh(Roster currentRoster, CharacterRepository currentRepository)
        {
            roster = currentRoster;
            repository = currentRepository;
            ghost = null;
            draggedInstanceId = -1;
            Rebuild();
        }

        /// <summary>Shows a transparent card where the entry will land on the bench.</summary>
        public void ShowGhost(OwnedCharacter entry)
        {
            ghost = entry;
            Rebuild();
        }

        public void HideGhost()
        {
            if (ghost != null)
            {
                ghost = null;
                Rebuild();
            }
        }

        public void SetDragged(int instanceId)
        {
            draggedInstanceId = instanceId;
            Rebuild();
        }

        public void ClearDragged()
        {
            if (draggedInstanceId != -1)
            {
                draggedInstanceId = -1;
                Rebuild();
            }
        }

        /// <summary>A copy of the card that follows the pointer; shown on the first call of a drag.</summary>
        public void ShowDraggedCard(OwnedCharacter entry, Vector2 screenPosition)
        {
            proxy ??= new DraggedCard(cardPrefab, canvas.transform, ((RectTransform)cardPrefab.transform).sizeDelta);
            proxy.FollowPointer(GetCardDefinition(entry.CharacterId), screenPosition, 1f);
        }

        public void HideDraggedCard()
        {
            proxy?.Hide();
        }

        public bool IsPointerOverSidebar(Vector2 screenPosition)
        {
            return IsShown && List.Contains(screenPosition);
        }

        /// <summary>Where the ghost sits in the displayed list. The dragged card is still shown, so it counts when it sorts before the ghost.</summary>
        private int GhostDisplayIndex()
        {
            var index = roster.GetInsertIndex(ghost, draggedInstanceId);
            var dragged = draggedInstanceId == -1 ? null : roster.Find(draggedInstanceId);

            if (dragged != null && IndexOfBench(dragged) < index)
            {
                index++;
            }

            return index;
        }

        private int IndexOfBench(OwnedCharacter entry)
        {
            for (var i = 0; i < roster.Bench.Count; i++)
            {
                if (roster.Bench[i] == entry)
                {
                    return i;
                }
            }

            return -1;
        }

        private float WidthFraction()
        {
            var parent = (RectTransform)panel.parent;
            parent.GetWorldCorners(parentCorners);
            return Mathf.Clamp01((parentCorners[0].x + panel.rect.width * canvas.scaleFactor) / Screen.width);
        }

        private void OnToggleClicked()
        {
            open = !open;
        }

        private CharacterCardList List
        {
            get
            {
                if (cards == null)
                {
                    cards = new CharacterCardList(cardPrefab, content, scroll, panel, Vector2.zero);
                    cards.DragStarted += OnCardDragStarted;
                    cards.Dragged += OnCardDragged;
                    cards.DragEnded += OnCardDragEnded;
                }

                return cards;
            }
        }

        private void Rebuild()
        {
            if (roster == null)
            {
                return;
            }

            listedKeys.Clear();
            listedDefinitions.Clear();

            foreach (var entry in roster.Bench)
            {
                listedKeys.Add(entry.InstanceId);
                listedDefinitions.Add(GetCardDefinition(entry.CharacterId));
            }

            var ghostIndex = ghost != null ? GhostDisplayIndex() : -1;
            var ghostDefinition = ghost != null ? GetCardDefinition(ghost.CharacterId) : null;
            List.ShowCards(listedKeys, listedDefinitions, -1, draggedInstanceId, ghostDefinition, ghostIndex);
        }

        /// <summary>The definition, or for an id with no character file the id as the name with zero stats.</summary>
        private CharacterDefinition GetCardDefinition(string characterId)
        {
            return repository.Contains(characterId) ? repository.Get(characterId) : new CharacterDefinition { Id = characterId, DisplayName = characterId };
        }

        private void OnCardDragStarted(int instanceId, PointerEventData eventData)
        {
            arranger.BeginSidebarCardDrag(roster.Find(instanceId), eventData);
        }

        private void OnCardDragged(PointerEventData eventData)
        {
            arranger.DragCard(eventData);
        }

        private void OnCardDragEnded(PointerEventData eventData)
        {
            arranger.EndCardDrag(eventData);
        }
    }
}
