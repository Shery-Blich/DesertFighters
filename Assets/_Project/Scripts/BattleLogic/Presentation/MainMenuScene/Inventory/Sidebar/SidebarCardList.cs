using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>The inventory's side list: whoever is not in a slot in party order (everyone in view mode as a grid), with a ghost card while a slot's character is dragged over it. It decides who is listed and where the ghost goes; the cards, scrolling and events are the shared CharacterCardList's, whose keys here are party positions.</summary>
    public sealed class SidebarCardList
    {
        private readonly TMP_Text title;
        private readonly string titleFormat;
        private readonly InventoryParty party;
        private readonly CharacterCardList cards;
        private readonly List<int> listed = new List<int>();
        private readonly List<CharacterInfo> infos = new List<CharacterInfo>();
        private bool selectMode;
        private int selectedPosition = -1;
        private int ghostPosition = -1;

        public SidebarCardList(CharacterCard cardPrefab, GridLayoutGroup grid, RectTransform rect, TMP_Text title, ScrollRect scroll, string titleFormat, Vector2 cardSize, InventoryParty party)
        {
            this.title = title;
            this.titleFormat = titleFormat;
            this.party = party;
            cards = new CharacterCardList(cardPrefab, grid.transform, scroll, rect, cardSize);
            cards.DragStarted += (position, eventData) => DragStarted?.Invoke(position, eventData);
            cards.Dragged += eventData => Dragged?.Invoke(eventData);
            cards.DragEnded += eventData => DragEnded?.Invoke(eventData);
            cards.Clicked += position => Clicked?.Invoke(position);
        }

        /// <summary>A card's drag began (not a scroll): the party position on it.</summary>
        public event Action<int, PointerEventData> DragStarted;

        public event Action<PointerEventData> Dragged;

        public event Action<PointerEventData> DragEnded;

        /// <summary>A card was tapped: its party position.</summary>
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
        public void SetMode(bool select)
        {
            selectMode = select;
            cards.AlwaysScroll = !select;
            ghostPosition = -1;
        }

        public void Refresh(ICollection<int> inSlots, int selected)
        {
            selectedPosition = selected;
            listed.Clear();
            infos.Clear();

            for (var position = 0; position < party.Count; position++)
            {
                if (!selectMode || !inSlots.Contains(position))
                {
                    listed.Add(position);
                    infos.Add(party.Describe(position));
                }
            }

            title.text = string.Format(titleFormat, listed.Count);
            Bind();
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
            cards.SetDragged(position);
        }

        private void Bind()
        {
            var ghostIndex = ghostPosition >= 0 ? GhostIndex() : -1;
            cards.Show(listed, infos, selectedPosition, -1, ghostPosition >= 0 ? party.Describe(ghostPosition) : default, ghostIndex);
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
    }
}
