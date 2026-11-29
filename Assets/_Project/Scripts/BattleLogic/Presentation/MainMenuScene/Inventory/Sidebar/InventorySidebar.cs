using System;
using System.Collections.Generic;
using DesertFighters.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>The inventory's side list: whoever is not in a slot in owned character order (everyone in view mode as a grid), with a ghost card while a slot's character is dragged over it. It decides who is listed and where the ghost goes; the cards, scrolling and events are the shared CharacterCardList's, whose keys here are owned character indexes.</summary>
    public sealed class InventorySidebar
    {
        private readonly TMP_Text title;
        private readonly string titleFormat;
        private readonly InventoryOwnedCharacters ownedCharacters;
        private readonly CharacterCardList cards;
        private readonly List<int> listed = new List<int>();
        private readonly List<CharacterDefinition> definitions = new List<CharacterDefinition>();
        private bool selectMode;
        private int selectedOwnedCharacterIndex = -1;
        private int ghostOwnedCharacterIndex = -1;

        public InventorySidebar(CharacterCard cardPrefab, GridLayoutGroup grid, RectTransform rect, TMP_Text title, ScrollRect scroll, string titleFormat, Vector2 cardSize, InventoryOwnedCharacters ownedCharacters)
        {
            this.title = title;
            this.titleFormat = titleFormat;
            this.ownedCharacters = ownedCharacters;
            cards = new CharacterCardList(cardPrefab, grid.transform, scroll, rect, cardSize);
            cards.DragStarted += (ownedCharacterIndex, eventData) => DragStarted?.Invoke(ownedCharacterIndex, eventData);
            cards.Dragged += eventData => Dragged?.Invoke(eventData);
            cards.DragEnded += eventData => DragEnded?.Invoke(eventData);
            cards.Clicked += ownedCharacterIndex => Clicked?.Invoke(ownedCharacterIndex);
        }

        /// <summary>A card's drag began (not a scroll): the owned character index on it.</summary>
        public event Action<int, PointerEventData> DragStarted;

        public event Action<PointerEventData> Dragged;

        public event Action<PointerEventData> DragEnded;

        /// <summary>A card was tapped: its owned character index.</summary>
        public event Action<int> Clicked;

        public void Dispose()
        {
            cards.Dispose();
        }

        public void SetScale(float scale)
        {
            cards.SetScale(scale);
        }

        public void SetInteractable(bool interactable)
        {
            cards.SetInteractable(interactable);
        }

        public void ScrollToTop()
        {
            cards.ScrollToTop();
        }

        public bool Contains(Vector2 screenPosition)
        {
            return cards.Contains(screenPosition);
        }

        /// <summary>Select mode lists whoever is not in a slot, view mode everyone (every drag scrolls). Starts without a ghost.</summary>
        public void SetSelecting(bool isSelecting)
        {
            selectMode = isSelecting;
            cards.AlwaysScroll = !isSelecting;
            ghostOwnedCharacterIndex = -1;
        }

        public void ShowOwnedCharacters(ICollection<int> inSlots, int selected)
        {
            selectedOwnedCharacterIndex = selected;
            listed.Clear();
            definitions.Clear();

            for (var ownedCharacterIndex = 0; ownedCharacterIndex < ownedCharacters.Count; ownedCharacterIndex++)
            {
                if (!selectMode || !inSlots.Contains(ownedCharacterIndex))
                {
                    listed.Add(ownedCharacterIndex);
                    definitions.Add(ownedCharacters.GetCardDefinition(ownedCharacterIndex));
                }
            }

            title.text = string.Format(titleFormat, listed.Count);
            SubscribeToCards();
        }

        /// <summary>A ghost card at the place a card sent back would take. -1 removes it.</summary>
        public void SetGhost(int ownedCharacterIndex)
        {
            if (ghostOwnedCharacterIndex != ownedCharacterIndex)
            {
                ghostOwnedCharacterIndex = ownedCharacterIndex;
                SubscribeToCards();
            }
        }

        public void SetDragged(int ownedCharacterIndex)
        {
            cards.SetDragged(ownedCharacterIndex);
        }

        private void SubscribeToCards()
        {
            var ghostIndex = ghostOwnedCharacterIndex >= 0 ? GetGhostOwnedCharacterIndex() : -1;
            cards.ShowCards(listed, definitions, selectedOwnedCharacterIndex, -1, ghostOwnedCharacterIndex >= 0 ? ownedCharacters.GetCardDefinition(ghostOwnedCharacterIndex) : null, ghostIndex);
        }

        /// <summary>The ghost lands in owned character order.</summary>
        private int GetGhostOwnedCharacterIndex()
        {
            var index = 0;

            while (index < listed.Count && listed[index] < ghostOwnedCharacterIndex)
            {
                index++;
            }

            return index;
        }
    }
}
