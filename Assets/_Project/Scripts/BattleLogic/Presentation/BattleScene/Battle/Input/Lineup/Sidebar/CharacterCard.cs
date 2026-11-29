using DesertFighters.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>A bench entry in the sidebar. Drags are forwarded: sideways to the arranger, vertical ones scroll the list.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class CharacterCard : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private const float DRAGGED_ALPHA = 0.4f;
        private const float PREVIEW_ALPHA = 0.5f;
        private const float FLOATING_ALPHA = 0.9f;

        [Header("References")]
        [Tooltip("Placeholder for the face sprite.")]
        [SerializeField] private Image face;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private TMP_Text hpLabel;
        [SerializeField] private TMP_Text atkLabel;
        [SerializeField] private CanvasGroup group;
        [Tooltip("Springs the card up while it is held.")]
        [SerializeField] private UIPressAnimation spring;

        private LineupDragInput arranger;
        private ScrollRect scroll;
        private bool scrolling;
        private bool forwarding;

        /// <summary>Null for a preview card that is not a real entry.</summary>
        public OwnedCharacter Entry { get; private set; }

        public void Initialize(LineupDragInput lineupArranger, ScrollRect scrollRect)
        {
            arranger = lineupArranger;
            scroll = scrollRect;
        }

        public void Bind(OwnedCharacter entry, string displayName, int hp, int atk)
        {
            Entry = entry;
            nameLabel.text = displayName;
            hpLabel.text = hp.ToString();
            atkLabel.text = atk.ToString();
            group.alpha = 1f;
            group.blocksRaycasts = true;
        }

        /// <summary>A transparent card that shows where an entry will land. It takes no input.</summary>
        public void BindPreview(string displayName, int hp, int atk)
        {
            Bind(null, displayName, hp, atk);
            group.alpha = PREVIEW_ALPHA;
            group.blocksRaycasts = false;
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
            group.blocksRaycasts = !floating;

            if (floating)
            {
                spring.Press();
            }
            else
            {
                spring.Release();
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (Entry == null)
            {
                return;
            }

            // The held card springs back: the floating copy (or the character on the board) takes over.
            spring.Release();

            scrolling = Mathf.Abs(eventData.delta.y) > Mathf.Abs(eventData.delta.x);
            forwarding = true;

            if (scrolling)
            {
                scroll.OnBeginDrag(eventData);
            }
            else
            {
                arranger.BeginCardDrag(this, eventData);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!forwarding)
            {
                return;
            }

            if (scrolling)
            {
                scroll.OnDrag(eventData);
            }
            else
            {
                arranger.DragCard(eventData);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!forwarding)
            {
                return;
            }

            forwarding = false;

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
