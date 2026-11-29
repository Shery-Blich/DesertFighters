using DesertFighters.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>A character card showing display data only. It raises events for drags and taps and never knows who listens.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class CharacterCard : DragTapSource<CharacterCard>
    {
        private const float DRAGGED_ALPHA = 0.4f;
        private const float PREVIEW_ALPHA = 0.5f;
        private const float FLOATING_ALPHA = 0.9f;

        private static readonly Color SELECTED_COLOR = new Color(1f, 0.85f, 0.4f, 1f);

        [Header("References")]
        [Tooltip("Placeholder for the face sprite.")]
        [SerializeField] private Image face;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private TMP_Text hpLabel;
        [SerializeField] private TMP_Text atkLabel;
        [SerializeField] private CanvasGroup group;
        [Tooltip("Springs the card up while it is held.")]
        [SerializeField] private UIPressAnimation spring;
        [Tooltip("Tinted while the card is selected.")]
        [SerializeField] private Graphic background;

        private RectTransform[] parts;
        private RectLayout[] sideLayout;
        private RectLayout[] stackedLayout;
        private Color backgroundColor;
        private bool takesInput = true;
        private bool prepared;

        /// <summary>Set by the owner. A card that takes no input ignores drags and taps and lets the pointer through.</summary>
        public bool TakesInput
        {
            get => takesInput;
            set
            {
                takesInput = value;
                group.blocksRaycasts = value;
            }
        }

        private void Awake()
        {
            CaptureLayout();
        }

        public void ShowCharacter(CharacterDefinition definition)
        {
            CaptureLayout();
            nameLabel.text = definition.DisplayName;
            hpLabel.text = definition.Hp.ToString();
            atkLabel.text = definition.Atk.ToString();
            group.alpha = 1f;
            group.blocksRaycasts = takesInput;
        }

        /// <summary>A transparent card that shows where a character will land. It takes no input.</summary>
        public void ShowCharacterPreview(CharacterDefinition definition)
        {
            ShowCharacter(definition);
            TakesInput = false;
            group.alpha = PREVIEW_ALPHA;
        }

        /// <summary>The stacked layout puts the face above the name and stats, for tall slots.</summary>
        public void SetStacked(bool stacked)
        {
            CaptureLayout();
            var layout = stacked ? stackedLayout : sideLayout;

            for (var i = 0; i < parts.Length; i++)
            {
                layout[i].Apply(parts[i]);
            }
        }

        public void SetSelected(bool selected)
        {
            CaptureLayout();
            background.color = selected ? SELECTED_COLOR : backgroundColor;
        }

        /// <summary>The card whose character is being dragged out of the list.</summary>
        public void SetDragged(bool dragged)
        {
            group.alpha = dragged ? DRAGGED_ALPHA : 1f;
        }

        /// <summary>The copy that follows the pointer: lifted, slightly transparent and not in the way of the pointer.</summary>
        public void SetFloating(bool floating)
        {
            group.alpha = floating ? FLOATING_ALPHA : 1f;
            group.blocksRaycasts = !floating && takesInput;

            if (floating)
            {
                spring.Press();
            }
            else
            {
                spring.Release();
            }
        }

        protected override bool AcceptsInput => takesInput;

        /// <summary>The held card springs back: the floating copy (or the character on the board) takes over.</summary>
        protected override void OnDragAccepted()
        {
            spring.Release();
        }

        private void CaptureLayout()
        {
            if (prepared)
            {
                return;
            }

            prepared = true;
            parts = new[] { face.rectTransform, nameLabel.rectTransform, hpLabel.rectTransform, atkLabel.rectTransform };
            sideLayout = new RectLayout[parts.Length];

            for (var i = 0; i < parts.Length; i++)
            {
                sideLayout[i] = RectLayout.Capture(parts[i]);
            }

            // Face on top, name under it, HP and ATK side by side at the bottom.
            stackedLayout = new[]
            {
                RectLayout.Stretch(0.1f, 0.45f, 0.9f, 1f),
                RectLayout.Stretch(0f, 0.2f, 1f, 0.45f),
                RectLayout.Stretch(0f, 0f, 0.5f, 0.2f),
                RectLayout.Stretch(0.5f, 0f, 1f, 0.2f)
            };

            face.preserveAspect = true;
            backgroundColor = background.color;
        }

        private readonly struct RectLayout
        {
            private readonly Vector2 anchorMin;
            private readonly Vector2 anchorMax;
            private readonly Vector2 anchoredPosition;
            private readonly Vector2 sizeDelta;
            private readonly Vector2 pivot;

            private RectLayout(Vector2 min, Vector2 max, Vector2 position, Vector2 size, Vector2 pivotPoint)
            {
                anchorMin = min;
                anchorMax = max;
                anchoredPosition = position;
                sizeDelta = size;
                pivot = pivotPoint;
            }

            public static RectLayout Capture(RectTransform rect)
            {
                return new RectLayout(rect.anchorMin, rect.anchorMax, rect.anchoredPosition, rect.sizeDelta, rect.pivot);
            }

            public static RectLayout Stretch(float minX, float minY, float maxX, float maxY)
            {
                return new RectLayout(new Vector2(minX, minY), new Vector2(maxX, maxY), Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            }

            public void Apply(RectTransform rect)
            {
                rect.anchorMin = anchorMin;
                rect.anchorMax = anchorMax;
                rect.pivot = pivot;
                rect.anchoredPosition = anchoredPosition;
                rect.sizeDelta = sizeDelta;
            }
        }
    }
}
