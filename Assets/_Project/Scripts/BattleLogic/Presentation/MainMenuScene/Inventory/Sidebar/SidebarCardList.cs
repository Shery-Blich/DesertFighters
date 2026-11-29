using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>The list of cards on the side: whoever is not in a slot in party order (everyone in view mode as a grid), with a ghost card while a slot's character is dragged over it. It reports card taps and card drags; a drag that scrolls the list stays inside.</summary>
    public sealed class SidebarCardList
    {
        private readonly RectTransform rect;
        private readonly TMP_Text title;
        private readonly ScrollRect scroll;
        private readonly string titleFormat;
        private readonly InventoryParty party;
        private readonly SidebarCardPool cards;
        private readonly ScrollDragRouter scrollRouter = new ScrollDragRouter();
        private readonly Dictionary<CharacterCard, int> positions = new Dictionary<CharacterCard, int>();
        private readonly List<int> listed = new List<int>();
        private bool selectMode;
        private int selectedPosition = -1;
        private int ghostPosition = -1;

        public SidebarCardList(CharacterCard cardPrefab, GridLayoutGroup grid, RectTransform rect, TMP_Text title, ScrollRect scroll, string titleFormat, Vector2 cardSize, InventoryParty party)
        {
            this.rect = rect;
            this.title = title;
            this.scroll = scroll;
            this.titleFormat = titleFormat;
            this.party = party;
            cards = new SidebarCardPool(cardPrefab, grid.transform, cardSize, Subscribe);
        }

        /// <summary>A card's drag began (not a scroll): the party position on it.</summary>
        public event Action<int, PointerEventData> DragStarted;

        public event Action<PointerEventData> Dragged;

        public event Action<PointerEventData> DragEnded;

        /// <summary>A card was tapped: its party position.</summary>
        public event Action<int> Clicked;

        public void Dispose()
        {
            foreach (var card in cards.Cards)
            {
                card.DragStarted -= OnDragStarted;
                card.Dragged -= OnDragged;
                card.DragEnded -= OnDragEnded;
                card.Clicked -= OnClicked;
            }
        }

        public void SetScale(float scale)
        {
            cards.SetScale(scale);
        }

        public void SetInteractable(bool interactable)
        {
            scroll.enabled = interactable;
        }

        public void ScrollToTop()
        {
            scroll.verticalNormalizedPosition = 1f;
        }

        public bool Contains(Vector2 screenPosition)
        {
            return RectTransformUtility.RectangleContainsScreenPoint(rect, screenPosition, null);
        }

        /// <summary>Select mode lists whoever is not in a slot, view mode everyone. Starts without a ghost.</summary>
        public void SetMode(bool select)
        {
            selectMode = select;
            ghostPosition = -1;
        }

        public void Refresh(ICollection<int> inSlots, int selected)
        {
            selectedPosition = selected;
            Fill(inSlots);
        }

        /// <summary>A ghost card at the place a card sent back would take. -1 removes it.</summary>
        public void SetGhost(int position)
        {
            if (ghostPosition != position)
            {
                ghostPosition = position;
                Bind();
            }
        }

        public void SetDragged(int position)
        {
            foreach (var pair in positions)
            {
                if (pair.Value == position)
                {
                    pair.Key.SetDragged(true);
                }
            }
        }

        private void Fill(ICollection<int> inSlots)
        {
            listed.Clear();

            for (var position = 0; position < party.Count; position++)
            {
                if (!selectMode || !inSlots.Contains(position))
                {
                    listed.Add(position);
                }
            }

            title.text = string.Format(titleFormat, listed.Count);
            Bind();
        }

        private void Bind()
        {
            positions.Clear();
            var ghostIndex = ghostPosition >= 0 ? GhostIndex() : -1;
            var count = listed.Count + (ghostIndex >= 0 ? 1 : 0);
            cards.Show(count);
            var listedIndex = 0;

            for (var i = 0; i < count; i++)
            {
                var card = cards.Card(i);
                var preview = i == ghostIndex;
                var position = preview ? ghostPosition : listed[listedIndex++];
                var info = party.Describe(position);
                card.SetSelected(!preview && position == selectedPosition);

                if (preview)
                {
                    card.BindPreview(info.DisplayName, info.Hp, info.Atk);
                    continue;
                }

                positions[card] = position;
                card.TakesInput = true;
                card.Bind(info.DisplayName, info.Hp, info.Atk);
            }
        }

        /// <summary>The ghost lands in party order.</summary>
        private int GhostIndex()
        {
            var index = 0;

            while (index < listed.Count && listed[index] < ghostPosition)
            {
                index++;
            }

            return index;
        }

        private void Subscribe(CharacterCard card)
        {
            card.DragStarted += OnDragStarted;
            card.Dragged += OnDragged;
            card.DragEnded += OnDragEnded;
            card.Clicked += OnClicked;
        }

        private void OnDragStarted(CharacterCard card, PointerEventData eventData)
        {
            if (!scrollRouter.Begin(scroll, eventData, !selectMode))
            {
                DragStarted?.Invoke(positions[card], eventData);
            }
        }

        private void OnDragged(CharacterCard card, PointerEventData eventData)
        {
            if (!scrollRouter.Drag(scroll, eventData))
            {
                Dragged?.Invoke(eventData);
            }
        }

        private void OnDragEnded(CharacterCard card, PointerEventData eventData)
        {
            if (!scrollRouter.End(scroll, eventData))
            {
                DragEnded?.Invoke(eventData);
            }
        }

        private void OnClicked(CharacterCard card, PointerEventData eventData)
        {
            Clicked?.Invoke(positions[card]);
        }
    }
}
