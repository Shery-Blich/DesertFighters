using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using DesertFighters.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>The inventory on its own canvas. Select mode: the owned characters not in a slot sit in a sidebar and are dragged into nine expedition slots (3 big, 6 card size). View mode: every owned character as a grid, nothing can be dragged. It applies slot edits through ExpeditionSlots, only displays, and reports Go with the slots.</summary>
    public sealed class InventoryScreen : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Canvas canvas;
        [SerializeField] private CharacterCard cardPrefab;
        [SerializeField] private CharacterArtCatalog artCatalog;

        [Header("Layout")]
        [SerializeField] private RectTransform layoutRoot;
        [SerializeField] private LayoutElement sidebarLayout;
        [SerializeField] private RectTransform sidebarRect;
        [SerializeField] private TMP_Text sidebarTitle;
        [SerializeField] private ScrollRect sidebarScroll;
        [SerializeField] private GridLayoutGroup sidebarGrid;
        [SerializeField] private GameObject expeditionArea;
        [SerializeField] private RectTransform benchRow;
        [SerializeField] private RectTransform rightColumn;
        [SerializeField] private VerticalLayoutGroup rightColumnLayout;

        [Header("Expedition")]
        [SerializeField] private TMP_Text counter;
        [SerializeField] private ExpeditionSlotView[] slotViews = new ExpeditionSlotView[ExpeditionSlots.SLOT_COUNT];

        [Header("Buttons")]
        [SerializeField] private Button goButton;
        [SerializeField] private Button backButton;

        [Header("Ability box")]
        [SerializeField] private LayoutElement abilityBoxLayout;
        [SerializeField] private RectTransform abilityContent;
        [SerializeField] private TMP_Text abilityName;
        [SerializeField] private TMP_Text abilityStats;
        [SerializeField] private TMP_Text abilityText;

        [Header("Layout tuning")]
        [Tooltip("Screen shape (width / height) where the sidebar is at its widest.")]
        [SerializeField, Min(0.1f)] private float wideAspect = 16f / 9f;
        [Tooltip("Screen shape (width / height) where the sidebar is at its narrowest.")]
        [SerializeField, Min(0.1f)] private float tabletAspect = 4f / 3f;
        [SerializeField, Min(0f)] private float sidebarMinWidth = 280f;
        [SerializeField, Min(0f)] private float sidebarMaxWidth = 360f;
        [SerializeField, Min(0f)] private float sidebarPadding = 40f;
        [Tooltip("The size a card is built at. The sidebar scales it to fit.")]
        [SerializeField, Min(1f)] private float cardWidth = 320f;
        [SerializeField, Min(1f)] private float cardHeight = 100f;
        [SerializeField, Min(0f)] private float selectSpacing = 12f;
        [SerializeField, Min(0f)] private float viewSpacing = 16f;
        [Tooltip("The least room under the Go button.")]
        [SerializeField, Min(0f)] private float minGoPadding = 24f;
        [SerializeField, Min(0f)] private float abilityBoxMinHeight = 260f;

        [Header("Text")]
        [SerializeField] private string counterFormat = "Expedition {0} / {1}";
        [SerializeField] private string sidebarTitleFormat = "Owned ({0})";
        [SerializeField] private string hintText = "Tap a character to see its abilities";
        [SerializeField] private string noAbilityText = "No ability";

        private readonly Dictionary<CharacterCard, int> positions = new Dictionary<CharacterCard, int>();
        private readonly List<string> party = new List<string>();
        private readonly List<int> listed = new List<int>();

        private CharacterRepository repository;
        private int?[] slots = new int?[ExpeditionSlots.SLOT_COUNT];
        private bool selectMode;
        private bool isOpen;
        private int selectedPosition = -1;
        private float cardScale = 1f;

        private bool dragging;
        private readonly ScrollDragRouter scrollRouter = new ScrollDragRouter();
        private int dragPosition;
        private int dragSlot;
        private int ghostPosition = -1;
        private SidebarCardPool sidebarCards;
        private InventoryAbilityBox abilityBox;
        private InventoryLayout layout;
        private CardProxy proxy;

        /// <summary>Go was pressed with these nine slots (party positions or empty).</summary>
        public event Action<IReadOnlyList<int?>> GoClicked;

        private void Awake()
        {
            abilityBox = new InventoryAbilityBox(abilityBoxLayout, abilityContent, abilityName, abilityStats, abilityText, hintText, noAbilityText, abilityBoxMinHeight);
            layout = new InventoryLayout(canvas, layoutRoot, sidebarLayout, sidebarGrid, benchRow, rightColumn, rightColumnLayout,
                new InventoryLayout.Settings(wideAspect, tabletAspect, sidebarMinWidth, sidebarMaxWidth, sidebarPadding, cardWidth, cardHeight, selectSpacing, viewSpacing, minGoPadding));
            sidebarCards = new SidebarCardPool(cardPrefab, sidebarGrid.transform, new Vector2(cardWidth, cardHeight), Subscribe);
            proxy = new CardProxy(cardPrefab, transform, new Vector2(cardWidth, cardHeight));

            for (var i = 0; i < slotViews.Length; i++)
            {
                slotViews[i].SetSlotNumber(i + 1);
                slotViews[i].DragStarted += OnSlotDragStarted;
                slotViews[i].Dragged += OnSlotDragged;
                slotViews[i].DragEnded += OnSlotDragEnded;
                slotViews[i].Clicked += OnSlotClicked;
            }

            if (!isOpen)
            {
                gameObject.SetActive(false);
            }
        }

        private void OnEnable()
        {
            goButton.onClick.AddListener(OnGoClicked);
            backButton.onClick.AddListener(Close);
        }

        private void OnDisable()
        {
            goButton.onClick.RemoveListener(OnGoClicked);
            backButton.onClick.RemoveListener(Close);
        }

        private void OnDestroy()
        {
            foreach (var card in sidebarCards.Cards)
            {
                Unsubscribe(card);
            }

            for (var i = 0; i < slotViews.Length; i++)
            {
                slotViews[i].DragStarted -= OnSlotDragStarted;
                slotViews[i].Dragged -= OnSlotDragged;
                slotViews[i].DragEnded -= OnSlotDragEnded;
                slotViews[i].Clicked -= OnSlotClicked;
            }
        }

        private void OnRectTransformDimensionsChange()
        {
            if (isOpen)
            {
                ApplySizing();
            }
        }

        /// <summary>Opens the screen. The party is the character ids in party order (lineup, then bench); the slots hold positions in it. View mode ignores the slots.</summary>
        public void Open(IReadOnlyList<string> partyIds, IReadOnlyList<int?> currentSlots, CharacterRepository characters, bool select)
        {
            if (isOpen)
            {
                return;
            }

            isOpen = true;
            selectMode = select;
            repository = characters;
            party.Clear();
            party.AddRange(partyIds);
            LoadSlots(currentSlots);
            selectedPosition = -1;
            dragging = false;
            ghostPosition = -1;
            expeditionArea.SetActive(select);
            goButton.gameObject.SetActive(select);
            gameObject.SetActive(true);
            BackNavigation.Push(Close);
            sidebarScroll.verticalNormalizedPosition = 1f;
            Refresh();
            ApplySizing();
        }

        /// <summary>View mode ignores the given slots.</summary>
        private void LoadSlots(IReadOnlyList<int?> currentSlots)
        {
            slots = new int?[ExpeditionSlots.SLOT_COUNT];

            if (!selectMode)
            {
                return;
            }

            for (var i = 0; i < slots.Length && i < currentSlots.Count; i++)
            {
                slots[i] = currentSlots[i];
            }
        }

        public void Close()
        {
            if (!isOpen)
            {
                return;
            }

            isOpen = false;
            EndProxy();
            BackNavigation.Pop(Close);
            gameObject.SetActive(false);
        }

        /// <summary>Stops all input (a scene is loading).</summary>
        public void SetInteractable(bool interactable)
        {
            goButton.interactable = interactable && selectMode && ExpeditionSlots.CanGo(slots);
            backButton.interactable = interactable;
            sidebarScroll.enabled = interactable;
        }

        private void OnGoClicked()
        {
            if (ExpeditionSlots.CanGo(slots))
            {
                GoClicked?.Invoke(slots);
            }
        }

        private void Refresh()
        {
            var inSlots = PositionsInSlots();

            if (selectedPosition >= party.Count)
            {
                selectedPosition = -1;
            }

            ListSidebarPositions(inSlots);
            RefreshSidebar();
            sidebarTitle.text = string.Format(sidebarTitleFormat, listed.Count);

            for (var i = 0; i < slotViews.Length; i++)
            {
                RefreshSlot(i);
            }

            counter.text = string.Format(counterFormat, inSlots.Count, ExpeditionSlots.SLOT_COUNT);
            goButton.interactable = selectMode && ExpeditionSlots.CanGo(slots);
            RefreshAbilityBox();
        }

        private HashSet<int> PositionsInSlots()
        {
            var inSlots = new HashSet<int>();

            foreach (var slot in slots)
            {
                if (slot.HasValue)
                {
                    inSlots.Add(slot.Value);
                }
            }

            return inSlots;
        }

        /// <summary>The sidebar lists everyone in view mode, and in select mode whoever is not in a slot.</summary>
        private void ListSidebarPositions(HashSet<int> inSlots)
        {
            listed.Clear();

            for (var position = 0; position < party.Count; position++)
            {
                if (!selectMode || !inSlots.Contains(position))
                {
                    listed.Add(position);
                }
            }
        }

        private void RefreshSidebar()
        {
            positions.Clear();
            var ghostIndex = ghostPosition >= 0 ? GhostIndex() : -1;
            var count = listed.Count + (ghostIndex >= 0 ? 1 : 0);

            sidebarCards.Show(count);
            var listedIndex = 0;

            for (var i = 0; i < count; i++)
            {
                var card = sidebarCards.Card(i);
                var preview = i == ghostIndex;
                var position = preview ? ghostPosition : listed[listedIndex++];
                Describe(position, out var displayName, out var hp, out var atk, out _);
                card.SetSelected(!preview && position == selectedPosition);

                if (preview)
                {
                    card.BindPreview(displayName, hp, atk);
                    continue;
                }

                positions[card] = position;
                card.TakesInput = true;
                card.Bind(displayName, hp, atk);
            }
        }

        /// <summary>The ghost lands in party order, like a card sent back to the sidebar.</summary>
        private int GhostIndex()
        {
            var index = 0;

            while (index < listed.Count && listed[index] < ghostPosition)
            {
                index++;
            }

            return index;
        }

        private void SetGhost(int position)
        {
            if (ghostPosition != position)
            {
                ghostPosition = position;
                RefreshSidebar();
            }
        }

        private void RefreshSlot(int index)
        {
            var view = slotViews[index];
            view.SetHighlighted(false);

            if (!slots[index].HasValue)
            {
                view.Clear();
                return;
            }

            var position = slots[index].Value;
            Describe(position, out var displayName, out var hp, out var atk, out var sprite);
            view.SetCharacter(displayName, hp, atk, sprite);
            view.SetSelected(position == selectedPosition);
        }

        private void Describe(int position, out string displayName, out int hp, out int atk, out Sprite sprite)
        {
            var id = party[position];
            var known = repository.Contains(id);
            displayName = known ? repository.Get(id).DisplayName : id;
            hp = known ? repository.Get(id).Hp : 0;
            atk = known ? repository.Get(id).Atk : 0;
            sprite = artCatalog != null && artCatalog.TryGetEntry(id, out var entry) ? entry.Sprite : null;
        }

        private void RefreshAbilityBox()
        {
            if (selectedPosition < 0)
            {
                abilityBox.ShowHint();
                return;
            }

            var id = party[selectedPosition];
            abilityBox.Show(id, repository.Contains(id) ? repository.Get(id) : null);
        }

        private void ApplySizing()
        {
            var scale = layout.Apply(selectMode);

            if (scale <= 0f)
            {
                return;
            }

            cardScale = scale;

            sidebarCards.SetScale(cardScale);
            proxy.SetScale(cardScale);
            layout.Rebuild(selectMode);
            AlignGoNextFrameAsync().Forget();
        }

        /// <summary>The nested layouts settle over a frame, so Go is aligned once more after it.</summary>
        private async UniTaskVoid AlignGoNextFrameAsync()
        {
            await UniTask.NextFrame(this.GetCancellationTokenOnDestroy());

            if (isOpen)
            {
                layout.Rebuild(selectMode);
            }
        }

        private void Subscribe(CharacterCard card)
        {
            card.DragStarted += OnSidebarDragStarted;
            card.Dragged += OnSidebarDragged;
            card.DragEnded += OnSidebarDragEnded;
            card.Clicked += OnSidebarClicked;
        }

        private void Unsubscribe(CharacterCard card)
        {
            card.DragStarted -= OnSidebarDragStarted;
            card.Dragged -= OnSidebarDragged;
            card.DragEnded -= OnSidebarDragEnded;
            card.Clicked -= OnSidebarClicked;
        }

        private void OnSidebarClicked(CharacterCard card, PointerEventData eventData)
        {
            Select(positions[card]);
        }

        private void OnSlotClicked(ExpeditionSlotView view, PointerEventData eventData)
        {
            Select(slots[Array.IndexOf(slotViews, view)].Value);
        }

        private void Select(int position)
        {
            selectedPosition = position;
            Refresh();
        }

        private void OnSidebarDragStarted(CharacterCard card, PointerEventData eventData)
        {
            if (!scrollRouter.Begin(sidebarScroll, eventData, !selectMode))
            {
                BeginDrag(positions[card], -1, eventData);
            }
        }

        private void OnSidebarDragged(CharacterCard card, PointerEventData eventData)
        {
            if (!scrollRouter.Drag(sidebarScroll, eventData))
            {
                UpdateDrag(eventData);
            }
        }

        private void OnSidebarDragEnded(CharacterCard card, PointerEventData eventData)
        {
            if (!scrollRouter.End(sidebarScroll, eventData))
            {
                EndDrag(eventData);
            }
        }

        private void OnSlotDragStarted(ExpeditionSlotView view, PointerEventData eventData)
        {
            var index = Array.IndexOf(slotViews, view);

            if (selectMode && slots[index].HasValue)
            {
                BeginDrag(slots[index].Value, index, eventData);
            }
        }

        private void OnSlotDragged(ExpeditionSlotView view, PointerEventData eventData)
        {
            UpdateDrag(eventData);
        }

        private void OnSlotDragEnded(ExpeditionSlotView view, PointerEventData eventData)
        {
            EndDrag(eventData);
        }

        private void BeginDrag(int position, int fromSlot, PointerEventData eventData)
        {
            dragging = true;
            dragPosition = position;
            dragSlot = fromSlot;

            if (fromSlot >= 0)
            {
                slotViews[fromSlot].SetDragged(true);
            }
            else
            {
                foreach (var pair in positions)
                {
                    if (pair.Value == position)
                    {
                        pair.Key.SetDragged(true);
                    }
                }
            }

            Describe(position, out var displayName, out var hp, out var atk, out _);
            proxy.Show(displayName, hp, atk, cardScale);
            UpdateDrag(eventData);
        }

        private void UpdateDrag(PointerEventData eventData)
        {
            if (!dragging)
            {
                return;
            }

            proxy.MoveTo(eventData.position);
            var target = FindSlot(eventData.position);

            for (var i = 0; i < slotViews.Length; i++)
            {
                slotViews[i].SetHighlighted(i == target);
            }

            var overSidebar = target < 0 && IsOverSidebar(eventData.position);
            SetGhost(overSidebar && dragSlot >= 0 ? dragPosition : -1);
        }

        private void EndDrag(PointerEventData eventData)
        {
            if (!dragging)
            {
                return;
            }

            dragging = false;
            var target = FindSlot(eventData.position);
            var overSidebar = target < 0 && IsOverSidebar(eventData.position);
            EndProxy();

            if (target >= 0)
            {
                slots = dragSlot >= 0 ? ExpeditionSlots.Move(slots, dragSlot, target) : ExpeditionSlots.Place(slots, target, dragPosition);
            }
            else if (overSidebar && dragSlot >= 0)
            {
                slots = ExpeditionSlots.Remove(slots, dragSlot);
            }

            Refresh();
        }

        private void EndProxy()
        {
            proxy.Hide();
            dragging = false;
            SetGhost(-1);
        }

        private int FindSlot(Vector2 screenPosition)
        {
            for (var i = 0; i < slotViews.Length; i++)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(slotViews[i].Rect, screenPosition, null))
                {
                    return i;
                }
            }

            return -1;
        }

        private bool IsOverSidebar(Vector2 screenPosition)
        {
            return RectTransformUtility.RectangleContainsScreenPoint(sidebarRect, screenPosition, null);
        }
    }
}
