using System.Collections.Generic;
using DesertFighters.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>The benched characters as a scrolling list of cards on the left edge. Listens to its cards: vertical drags scroll the list, sideways drags go to the arranger. Previews insert a transparent card and show the dragged card faded.</summary>
    public sealed class InventorySidebar : MonoBehaviour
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
        private readonly List<CharacterCard> cards = new List<CharacterCard>();
        private readonly Dictionary<CharacterCard, OwnedCharacter> entries = new Dictionary<CharacterCard, OwnedCharacter>();
        private Roster roster;
        private CharacterRepository repository;
        private CharacterCard proxy;
        private OwnedCharacter ghost;
        private int draggedInstanceId = -1;
        private bool scrolling;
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
            foreach (var card in cards)
            {
                card.DragStarted -= OnCardDragStarted;
                card.Dragged -= OnCardDragged;
                card.DragEnded -= OnCardDragEnded;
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

        /// <summary>A copy of the card that follows the pointer.</summary>
        public void BeginProxy(OwnedCharacter entry, Vector2 screenPosition)
        {
            if (proxy == null)
            {
                proxy = Instantiate(cardPrefab, canvas.transform);
                proxy.name = "CardProxy";
            }

            BindCard(proxy, entry, false);
            proxy.TakesInput = false;
            proxy.SetFloating(true);
            proxy.gameObject.SetActive(true);
            proxy.transform.SetAsLastSibling();
            MoveProxy(screenPosition);
        }

        public void MoveProxy(Vector2 screenPosition)
        {
            proxy.transform.position = screenPosition;
        }

        public void EndProxy()
        {
            if (proxy != null)
            {
                proxy.gameObject.SetActive(false);
            }
        }

        public bool IsOver(Vector2 screenPosition)
        {
            return IsShown && RectTransformUtility.RectangleContainsScreenPoint(panel, screenPosition, null);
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

        private void Rebuild()
        {
            if (roster == null)
            {
                return;
            }

            var ghostIndex = ghost != null ? GhostDisplayIndex() : -1;
            var count = roster.Bench.Count + (ghost != null ? 1 : 0);

            while (cards.Count < count)
            {
                var card = Instantiate(cardPrefab, content);
                card.DragStarted += OnCardDragStarted;
                card.Dragged += OnCardDragged;
                card.DragEnded += OnCardDragEnded;
                cards.Add(card);
            }

            var entryIndex = 0;

            for (var i = 0; i < cards.Count; i++)
            {
                cards[i].gameObject.SetActive(i < count);

                if (i >= count)
                {
                    continue;
                }

                if (i == ghostIndex)
                {
                    entries.Remove(cards[i]);
                    BindCard(cards[i], ghost, true);
                    continue;
                }

                var entry = roster.Bench[entryIndex];
                entryIndex++;
                entries[cards[i]] = entry;
                cards[i].TakesInput = true;
                BindCard(cards[i], entry, false);
                cards[i].SetDragged(entry.InstanceId == draggedInstanceId);
            }
        }

        private void BindCard(CharacterCard card, OwnedCharacter entry, bool preview)
        {
            var known = repository.Contains(entry.CharacterId);
            var definition = known ? repository.Get(entry.CharacterId) : null;
            var displayName = known ? definition.DisplayName : entry.CharacterId;
            var hp = known ? definition.Hp : 0;
            var atk = known ? definition.Atk : 0;

            if (preview)
            {
                card.BindPreview(displayName, hp, atk);
            }
            else
            {
                card.Bind(displayName, hp, atk);
            }
        }

        private void OnCardDragStarted(CharacterCard card, PointerEventData eventData)
        {
            scrolling = Mathf.Abs(eventData.delta.y) > Mathf.Abs(eventData.delta.x);

            if (scrolling)
            {
                scroll.OnBeginDrag(eventData);
            }
            else
            {
                arranger.BeginCardDrag(entries[card], eventData);
            }
        }

        private void OnCardDragged(CharacterCard card, PointerEventData eventData)
        {
            if (scrolling)
            {
                scroll.OnDrag(eventData);
            }
            else
            {
                arranger.DragCard(eventData);
            }
        }

        private void OnCardDragEnded(CharacterCard card, PointerEventData eventData)
        {
            if (scrolling)
            {
                scroll.OnEndDrag(eventData);
            }
            else
            {
                arranger.EndCardDrag(eventData);
            }
        }
    }
}
