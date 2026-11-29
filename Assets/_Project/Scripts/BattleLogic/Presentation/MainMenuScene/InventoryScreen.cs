using System;
using System.Collections.Generic;
using System.Text;
using Cysharp.Threading.Tasks;
using DesertFighters.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>The inventory on its own canvas. Select mode: the owned characters not in a slot sit in a sidebar and are dragged into nine expedition slots (3 big, 6 card size). View mode: every owned character as a grid, nothing can be dragged. It applies slot edits through ExpeditionSlots, only displays, and reports Go with the slots. Following the finger during a drag is its only per-frame work.</summary>
    public sealed class InventoryScreen : MonoBehaviour
    {
        private const float WIDE_ASPECT = 16f / 9f;
        private const float TABLET_ASPECT = 4f / 3f;
        private const float SIDEBAR_MIN_WIDTH = 280f;
        private const float SIDEBAR_MAX_WIDTH = 360f;
        private const float SIDEBAR_PADDING = 40f;
        private const float CARD_WIDTH = 320f;
        private const float CARD_HEIGHT = 100f;
        private const float SELECT_SPACING = 12f;
        private const float VIEW_SPACING = 16f;
        private const float MIN_GO_PADDING = 24f;
        private const float ABILITY_BOX_MIN_HEIGHT = 260f;

        [Header("References")]
        [SerializeField] private Canvas canvas;
        [SerializeField] private CharacterCard cardPrefab;
        [SerializeField] private CharacterArtCatalog artCatalog;

        [Header("Layout")]
        [SerializeField] private RectTransform layoutRoot;
        [SerializeField] private LayoutElement sidebarLayout;
        [SerializeField] private RectTransform sidebarRect;
        [SerializeField] private GameObject sidebarHighlight;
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

        [Header("Text")]
        [SerializeField] private string counterFormat = "Expedition {0} / {1}";
        [SerializeField] private string sidebarTitleFormat = "Owned ({0})";
        [SerializeField] private string hintText = "Tap a character to see its abilities";
        [SerializeField] private string noAbilityText = "No ability";

        private readonly List<SidebarCard> sidebarCards = new List<SidebarCard>();
        private readonly Dictionary<CharacterCard, int> positions = new Dictionary<CharacterCard, int>();
        private readonly List<string> party = new List<string>();
        private readonly List<int> listed = new List<int>();
        private readonly StringBuilder builder = new StringBuilder();
        private readonly Vector3[] corners = new Vector3[4];

        private CharacterRepository repository;
        private int?[] slots = new int?[ExpeditionSlots.SLOT_COUNT];
        private bool selectMode;
        private bool isOpen;
        private int selectedPosition = -1;
        private float cardScale = 1f;

        private bool dragging;
        private bool scrolling;
        private int dragPosition;
        private int dragSlot;
        private int ghostPosition = -1;
        private RectTransform proxyScaler;
        private CharacterCard proxy;

        /// <summary>Go was pressed with these nine slots (party positions or empty).</summary>
        public event Action<IReadOnlyList<int?>> GoClicked;

        private sealed class SidebarCard
        {
            public RectTransform Cell;
            public RectTransform Scaler;
            public CharacterCard Card;
        }

        private void Awake()
        {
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
            foreach (var entry in sidebarCards)
            {
                Unsubscribe(entry.Card);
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
            slots = new int?[ExpeditionSlots.SLOT_COUNT];

            if (select)
            {
                for (var i = 0; i < slots.Length && i < currentSlots.Count; i++)
                {
                    slots[i] = currentSlots[i];
                }
            }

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

        // ---- Display ----

        private void Refresh()
        {
            var inSlots = new HashSet<int>();

            foreach (var slot in slots)
            {
                if (slot.HasValue)
                {
                    inSlots.Add(slot.Value);
                }
            }

            if (selectedPosition >= party.Count)
            {
                selectedPosition = -1;
            }

            listed.Clear();

            for (var position = 0; position < party.Count; position++)
            {
                if (!selectMode || !inSlots.Contains(position))
                {
                    listed.Add(position);
                }
            }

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

        private void RefreshSidebar()
        {
            positions.Clear();
            var ghostIndex = ghostPosition >= 0 ? GhostIndex() : -1;
            var count = listed.Count + (ghostIndex >= 0 ? 1 : 0);

            while (sidebarCards.Count < count)
            {
                sidebarCards.Add(CreateSidebarCard());
            }

            var listedIndex = 0;

            for (var i = 0; i < sidebarCards.Count; i++)
            {
                var entry = sidebarCards[i];
                entry.Cell.gameObject.SetActive(i < count);

                if (i >= count)
                {
                    continue;
                }

                var preview = i == ghostIndex;
                var position = preview ? ghostPosition : listed[listedIndex++];
                Describe(position, out var displayName, out var hp, out var atk, out _);
                entry.Card.SetSelected(!preview && position == selectedPosition);

                if (preview)
                {
                    entry.Card.BindPreview(displayName, hp, atk);
                    continue;
                }

                positions[entry.Card] = position;
                entry.Card.TakesInput = true;
                entry.Card.Bind(displayName, hp, atk);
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
                abilityName.text = string.Empty;
                abilityStats.text = string.Empty;
                abilityText.text = hintText;
            }
            else
            {
                var id = party[selectedPosition];
                var known = repository.Contains(id);
                var definition = known ? repository.Get(id) : null;
                abilityName.text = known ? definition.DisplayName : id;
                abilityStats.text = known ? $"HP {definition.Hp} / ATK {definition.Atk}" : string.Empty;
                builder.Clear();

                if (known)
                {
                    foreach (var ability in definition.Abilities)
                    {
                        if (!string.IsNullOrWhiteSpace(ability.Description))
                        {
                            builder.Append(builder.Length > 0 ? "\n\n" : string.Empty).Append(ability.Description);
                        }
                    }
                }

                abilityText.text = builder.Length > 0 ? builder.ToString() : noAbilityText;
            }

            abilityName.gameObject.SetActive(selectedPosition >= 0);
            abilityStats.gameObject.SetActive(selectedPosition >= 0);
            LayoutRebuilder.ForceRebuildLayoutImmediate(abilityContent);
            abilityBoxLayout.preferredHeight = Mathf.Max(ABILITY_BOX_MIN_HEIGHT, abilityContent.rect.height);
        }

        private void ApplySizing()
        {
            var rootRect = layoutRoot.rect;

            if (rootRect.height <= 0f)
            {
                return;
            }

            var shape = Mathf.Clamp01((rootRect.width / rootRect.height - TABLET_ASPECT) / (WIDE_ASPECT - TABLET_ASPECT));
            var selectWidth = Mathf.Round(Mathf.Lerp(SIDEBAR_MIN_WIDTH, SIDEBAR_MAX_WIDTH, shape));
            cardScale = (selectWidth - SIDEBAR_PADDING) / CARD_WIDTH;
            sidebarLayout.preferredWidth = selectWidth;
            sidebarLayout.flexibleWidth = selectMode ? 0f : 1f;
            sidebarGrid.cellSize = new Vector2(CARD_WIDTH * cardScale, CARD_HEIGHT * cardScale);
            sidebarGrid.spacing = new Vector2(VIEW_SPACING, selectMode ? SELECT_SPACING : VIEW_SPACING);

            foreach (var entry in sidebarCards)
            {
                entry.Scaler.localScale = new Vector3(cardScale, cardScale, 1f);
            }

            if (proxyScaler != null)
            {
                proxyScaler.localScale = new Vector3(cardScale, cardScale, 1f);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(layoutRoot);
            AlignGoWithBench();
            AlignGoNextFrameAsync().Forget();
        }

        /// <summary>The nested layouts settle over a frame, so Go is aligned once more after it.</summary>
        private async UniTaskVoid AlignGoNextFrameAsync()
        {
            await UniTask.NextFrame(this.GetCancellationTokenOnDestroy());

            if (isOpen)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(layoutRoot);
                AlignGoWithBench();
            }
        }

        /// <summary>Go's bottom lines up with the bottom of the row of six card slots.</summary>
        private void AlignGoWithBench()
        {
            var padding = rightColumnLayout.padding;
            var bottom = (float)MIN_GO_PADDING;

            if (selectMode)
            {
                benchRow.GetWorldCorners(corners);
                var benchBottom = corners[0].y;
                rightColumn.GetWorldCorners(corners);
                bottom = Mathf.Max(MIN_GO_PADDING, (benchBottom - corners[0].y) / canvas.scaleFactor);
            }

            if (!Mathf.Approximately(padding.bottom, bottom))
            {
                padding.bottom = Mathf.RoundToInt(bottom);
                LayoutRebuilder.ForceRebuildLayoutImmediate(rightColumn);
            }
        }

        private SidebarCard CreateSidebarCard()
        {
            var cell = new GameObject("Cell", typeof(RectTransform));
            cell.transform.SetParent(sidebarGrid.transform, false);
            var scaler = new GameObject("Scaler", typeof(RectTransform));
            scaler.transform.SetParent(cell.transform, false);
            var scalerRect = (RectTransform)scaler.transform;
            scalerRect.sizeDelta = new Vector2(CARD_WIDTH, CARD_HEIGHT);
            scalerRect.localScale = new Vector3(cardScale, cardScale, 1f);
            var card = Instantiate(cardPrefab, scaler.transform);
            Stretch((RectTransform)card.transform);
            card.DragStarted += OnSidebarDragStarted;
            card.Dragged += OnSidebarDragged;
            card.DragEnded += OnSidebarDragEnded;
            card.Clicked += OnSidebarClicked;
            return new SidebarCard { Cell = (RectTransform)cell.transform, Scaler = scalerRect, Card = card };
        }

        private void Unsubscribe(CharacterCard card)
        {
            card.DragStarted -= OnSidebarDragStarted;
            card.Dragged -= OnSidebarDragged;
            card.DragEnded -= OnSidebarDragEnded;
            card.Clicked -= OnSidebarClicked;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        // ---- Taps ----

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

        // ---- Drags ----

        private void OnSidebarDragStarted(CharacterCard card, PointerEventData eventData)
        {
            scrolling = !selectMode || Mathf.Abs(eventData.delta.y) > Mathf.Abs(eventData.delta.x);

            if (scrolling)
            {
                sidebarScroll.OnBeginDrag(eventData);
                return;
            }

            BeginDrag(positions[card], -1, eventData);
        }

        private void OnSidebarDragged(CharacterCard card, PointerEventData eventData)
        {
            if (scrolling)
            {
                sidebarScroll.OnDrag(eventData);
            }
            else
            {
                UpdateDrag(eventData);
            }
        }

        private void OnSidebarDragEnded(CharacterCard card, PointerEventData eventData)
        {
            if (scrolling)
            {
                scrolling = false;
                sidebarScroll.OnEndDrag(eventData);
            }
            else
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

            if (proxy == null)
            {
                var holder = new GameObject("CardProxy", typeof(RectTransform));
                holder.transform.SetParent(transform, false);
                proxyScaler = (RectTransform)holder.transform;
                proxyScaler.sizeDelta = new Vector2(CARD_WIDTH, CARD_HEIGHT);
                proxy = Instantiate(cardPrefab, holder.transform);
                Stretch((RectTransform)proxy.transform);
            }

            Describe(position, out var displayName, out var hp, out var atk, out _);
            proxy.Bind(displayName, hp, atk);
            proxy.TakesInput = false;
            proxy.SetFloating(true);
            proxyScaler.localScale = new Vector3(cardScale, cardScale, 1f);
            proxyScaler.gameObject.SetActive(true);
            proxyScaler.SetAsLastSibling();
            UpdateDrag(eventData);
        }

        private void UpdateDrag(PointerEventData eventData)
        {
            if (!dragging)
            {
                return;
            }

            proxyScaler.position = eventData.position;
            var target = FindSlot(eventData.position);

            for (var i = 0; i < slotViews.Length; i++)
            {
                slotViews[i].SetHighlighted(i == target);
            }

            var overSidebar = target < 0 && IsOverSidebar(eventData.position);
            sidebarHighlight.SetActive(overSidebar);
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
            if (proxyScaler != null)
            {
                proxyScaler.gameObject.SetActive(false);
            }

            sidebarHighlight.SetActive(false);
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
