using DesertFighters.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>One expedition slot, big (full render, name, stats) or card size (a stacked card). Empty or filled, highlighted while a drag is over it. It only displays; the screen decides what a drag or a tap means.</summary>
    public sealed class ExpeditionSlotView : DragTapSource<ExpeditionSlotView>
    {
        private const float DRAGGED_ALPHA = 0.4f;
        private const float MAX_CARD_SCALE = 1.05f;
        private const float DEFAULT_ASPECT = 0.75f;

        private static readonly Color EMPTY_COLOR = new Color(1f, 1f, 1f, 0.03f);
        private static readonly Color FILLED_COLOR = new Color(0.15f, 0.165f, 0.21f, 1f);
        private static readonly Color SELECTED_COLOR = new Color(0.2f, 0.18f, 0.13f, 1f);

        [Header("Common")]
        [SerializeField] private Image background;
        [SerializeField] private Image highlight;
        [SerializeField] private TMP_Text number;
        [SerializeField] private GameObject badge;
        [SerializeField] private TMP_Text badgeLabel;

        [Header("Big slot")]
        [Tooltip("Holds the render, name and stats. Leave empty on a card slot.")]
        [SerializeField] private CanvasGroup bigContent;
        [SerializeField] private VerticalLayoutGroup bigLayout;
        [SerializeField] private Image render;
        [SerializeField] private LayoutElement renderBox;
        [SerializeField] private LayoutElement nameLayout;
        [SerializeField] private LayoutElement statsLayout;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private TMP_Text statsLabel;

        [Header("Card slot")]
        [Tooltip("Holds the card. Its width is the reference the card scales from; it is stretched to fill the slot. Leave empty on a big slot.")]
        [SerializeField] private RectTransform cardScaler;
        [SerializeField] private CharacterCard card;

        private RectTransform rect;
        private float cardReferenceWidth;
        private float renderAspect = DEFAULT_ASPECT;
        private bool occupied;

        public RectTransform Rect
        {
            get
            {
                if (rect == null)
                {
                    rect = (RectTransform)transform;
                }

                return rect;
            }
        }

        private bool IsBig => card == null;

        protected override bool AcceptsInput => occupied;

        private void Awake()
        {
            if (!IsBig)
            {
                // The slot takes the drags and taps itself, so the card inside only displays.
                card.TakesInput = false;
                cardReferenceWidth = cardScaler.sizeDelta.x;
            }
        }

        private void OnRectTransformDimensionsChange()
        {
            FitSprite();
        }

        public void SetSlotNumber(int slotNumber)
        {
            number.text = slotNumber.ToString();
            badgeLabel.text = slotNumber.ToString();
        }

        public void ShowCharacter(CharacterDefinition definition, Sprite sprite)
        {
            occupied = true;
            background.color = FILLED_COLOR;
            number.gameObject.SetActive(false);
            badge.SetActive(true);

            if (IsBig)
            {
                bigContent.gameObject.SetActive(true);
                bigContent.alpha = 1f;
                nameLabel.text = definition.DisplayName;
                statsLabel.text = $"HP {definition.Hp}   ATK {definition.Atk}";
                render.sprite = sprite;
                render.enabled = sprite != null;
                renderAspect = sprite != null && sprite.rect.height > 0f ? sprite.rect.width / sprite.rect.height : DEFAULT_ASPECT;
            }
            else
            {
                card.gameObject.SetActive(true);
                card.ShowCharacter(definition);
                card.SetStacked(true);
            }

            FitSprite();
        }

        public void ClearCharacter()
        {
            occupied = false;
            background.color = EMPTY_COLOR;
            number.gameObject.SetActive(true);
            badge.SetActive(false);

            if (IsBig)
            {
                bigContent.gameObject.SetActive(false);
            }
            else
            {
                card.gameObject.SetActive(false);
            }
        }

        public void SetHighlighted(bool highlighted)
        {
            highlight.gameObject.SetActive(highlighted);
        }

        public void SetSelected(bool selected)
        {
            background.color = !occupied ? EMPTY_COLOR : selected ? SELECTED_COLOR : FILLED_COLOR;
        }

        /// <summary>The character is being dragged out of this slot.</summary>
        public void SetDragged(bool dragged)
        {
            if (!occupied)
            {
                return;
            }

            if (IsBig)
            {
                bigContent.alpha = dragged ? DRAGGED_ALPHA : 1f;
            }
            else
            {
                card.SetDragged(dragged);
            }
        }

        /// <summary>Big slot: the render is the largest area with the art's own aspect that fits above the name and stats, so the group centres in the slot with equal room above and below. Card slot: the card scales with the slot.</summary>
        private void FitSprite()
        {
            if (!occupied)
            {
                return;
            }

            var size = Rect.rect.size;

            if (IsBig)
            {
                var reserved = bigLayout.padding.vertical + nameLayout.preferredHeight + statsLayout.preferredHeight;
                var room = Mathf.Max(0f, size.y - reserved);
                var width = Mathf.Max(0f, size.x - bigLayout.padding.horizontal);
                var height = Mathf.Min(room, width / renderAspect);
                renderBox.preferredHeight = height;
                renderBox.minHeight = height;
            }
            else
            {
                var scale = Mathf.Min(MAX_CARD_SCALE, size.x / cardReferenceWidth);
                cardScaler.sizeDelta = size / scale;
                cardScaler.localScale = new Vector3(scale, scale, 1f);
            }
        }
    }
}
