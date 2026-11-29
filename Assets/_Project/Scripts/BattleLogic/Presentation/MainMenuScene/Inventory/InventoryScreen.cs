using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using DesertFighters.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>The inventory on its own canvas. Select mode: the owned characters not in a slot sit in a sidebar and are dragged into nine expedition slots (3 big, 6 card size). View mode: every owned character as a grid, nothing can be dragged. It opens and closes, wires its parts together (party, slots panel, sidebar list, drag controller, ability box, layout), applies slot edits through InventorySlotEdits and reports Go with the slots.</summary>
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
        [SerializeField] private ExpeditionSlotView[] slotViews = new ExpeditionSlotView[SavedCharacters.SLOT_COUNT];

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

        private InventoryParty party;
        private InventorySlotsPanel slotsPanel;
        private SidebarCardList sidebar;
        private InventoryDragController drag;
        private InventoryAbilityBox abilityBox;
        private InventoryLayout layout;
        private int?[] slots = new int?[SavedCharacters.SLOT_COUNT];
        private bool selectMode;
        private bool isOpen;
        private int selectedOwnedCharacterIndex = -1;

        /// <summary>Go was pressed with these nine slots (owned character indexes or empty).</summary>
        public event Action<IReadOnlyList<int?>> GoClicked;

        private void Awake()
        {
            var cardSize = new Vector2(cardWidth, cardHeight);
            party = new InventoryParty(artCatalog);
            abilityBox = new InventoryAbilityBox(abilityBoxLayout, abilityContent, abilityName, abilityStats, abilityText, hintText, noAbilityText, abilityBoxMinHeight);
            layout = new InventoryLayout(canvas, layoutRoot, sidebarLayout, sidebarGrid, benchRow, rightColumn, rightColumnLayout,
                new InventoryLayout.Settings(wideAspect, tabletAspect, sidebarMinWidth, sidebarMaxWidth, sidebarPadding, cardWidth, cardHeight, selectSpacing, viewSpacing, minGoPadding));
            slotsPanel = new InventorySlotsPanel(slotViews, counter, expeditionArea, goButton, counterFormat, party);
            sidebar = new SidebarCardList(cardPrefab, sidebarGrid, sidebarRect, sidebarTitle, sidebarScroll, sidebarTitleFormat, cardSize, party);
            drag = new InventoryDragController(slotsPanel, sidebar, new CardProxy(cardPrefab, transform, cardSize), party);

            slotsPanel.Clicked += Select;
            sidebar.Clicked += Select;
            drag.DroppedOnSlot += OnDroppedOnSlot;
            drag.DroppedOnSidebar += OnDroppedOnSidebar;
            drag.DragCancelled += Refresh;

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
            slotsPanel.Clicked -= Select;
            sidebar.Clicked -= Select;
            drag.DroppedOnSlot -= OnDroppedOnSlot;
            drag.DroppedOnSidebar -= OnDroppedOnSidebar;
            drag.DragCancelled -= Refresh;
            drag.Dispose();
            sidebar.Dispose();
            slotsPanel.Dispose();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (isOpen && layout != null)
            {
                ApplySizing();
            }
        }

        /// <summary>Opens the screen. The party is the character ids in party order (lineup, then bench); the slots hold owned character indexes in it. View mode ignores the slots.</summary>
        public void Open(IReadOnlyList<string> partyIds, IReadOnlyList<int?> currentSlots, CharacterRepository characters, bool select)
        {
            if (isOpen)
            {
                return;
            }

            isOpen = true;
            gameObject.SetActive(true);
            selectMode = select;
            selectedOwnedCharacterIndex = -1;
            party.Load(partyIds, characters);
            slots = select ? currentSlots.ToArray() : new int?[SavedCharacters.SLOT_COUNT];
            slotsPanel.SetVisible(select);
            BackNavigation.Push(Close);
            sidebar.ScrollToTop();
            sidebar.SetMode(select);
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
            drag.Cancel();
            BackNavigation.Pop(Close);
            gameObject.SetActive(false);
        }

        /// <summary>Stops all input (a scene is loading).</summary>
        public void SetInteractable(bool interactable)
        {
            slotsPanel.SetGoInteractable(selectMode, interactable);
            backButton.interactable = interactable;
            sidebar.SetInteractable(interactable);
        }

        private void OnGoClicked()
        {
            if (InventorySlotEdits.CanStartExpedition(slots))
            {
                GoClicked?.Invoke(slots);
            }
        }

        private void Select(int ownedCharacterIndex)
        {
            selectedOwnedCharacterIndex = ownedCharacterIndex;
            Refresh();
        }

        private void OnDroppedOnSlot(int ownedCharacterIndex, int fromSlotIndex, int toSlotIndex)
        {
            slots = fromSlotIndex >= 0 ? InventorySlotEdits.SwapCharactersPosition(slots, fromSlotIndex, toSlotIndex) : InventorySlotEdits.DropCharacterIntoPosition(slots, toSlotIndex, ownedCharacterIndex);
            Refresh();
        }

        private void OnDroppedOnSidebar(int fromSlotIndex)
        {
            slots = InventorySlotEdits.RemoveCharacterFromPositionToSidebar(slots, fromSlotIndex);
            Refresh();
        }

        private void Refresh()
        {
            sidebar.Refresh(OwnedCharacterIndexesInSlots(), selectedOwnedCharacterIndex);
            slotsPanel.Show(slots, selectedOwnedCharacterIndex, selectMode);
            RefreshAbilityBox();
        }

        private HashSet<int> OwnedCharacterIndexesInSlots()
        {
            return slots.Where(ownedCharacterIndex => ownedCharacterIndex.HasValue).Select(ownedCharacterIndex => ownedCharacterIndex.Value).ToHashSet();
        }

        private void RefreshAbilityBox()
        {
            if (selectedOwnedCharacterIndex < 0)
            {
                abilityBox.ShowHint();
                return;
            }

            abilityBox.Show(party.GetCharacterIdAt(selectedOwnedCharacterIndex), party.DefinitionAt(selectedOwnedCharacterIndex));
        }

        private void ApplySizing()
        {
            var scale = layout.Apply(selectMode);

            if (scale <= 0f)
            {
                return;
            }

            sidebar.SetScale(scale);
            drag.SetScale(scale);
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
    }
}
