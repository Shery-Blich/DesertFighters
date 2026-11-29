using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>The inventory's side list: whoever is not in a slot in party order (everyone in view mode as a grid), with a ghost card while a slot's character is dragged over it. It decides who is listed and where the ghost goes; the cards, scrolling and events are the shared CharacterCardList's, whose keys here are party indexes.</summary>
    public sealed class SidebarCardList
    {
        private readonly TMP_Text title;
        private readonly string titleFormat;
        private readonly InventoryParty party;
        private readonly CharacterCardList cards;
        private readonly List<int> listed = new List<int>();
        private readonly List<CharacterInfo> infos = new List<CharacterInfo>();
        private bool selectMode;
        private int selectedPartyIndex = -1;
        private int ghostPartyIndex = -1;

        public SidebarCardList(CharacterCard cardPrefab, GridLayoutGroup grid, RectTransform rect, TMP_Text title, ScrollRect scroll, string titleFormat, Vector2 cardSize, InventoryParty party)
        {
            this.title = title;
            this.titleFormat = titleFormat;
            this.party = party;
            cards = new CharacterCardList(cardPrefab, grid.transform, scroll, rect, cardSize);
            cards.DragStarted += (partyIndex, eventData) => DragStarted?.Invoke(partyIndex, eventData);
            cards.Dragged += eventData => Dragged?.Invoke(eventData);
            cards.DragEnded += eventData => DragEnded?.Invoke(eventData);
            cards.Clicked += partyIndex => Clicked?.Invoke(partyIndex);
        }

        /// <summary>A card's drag began (not a scroll): the party partyIndex on it.</summary>
        public event Action<int, PointerEventData> DragStarted;

        public event Action<PointerEventData> Dragged;

        public event Action<PointerEventData> DragEnded;

        /// <summary>A card was tapped: its party partyIndex.</summary>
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
            ghostPartyIndex = -1;
        }

        public void Refresh(ICollection<int> inSlots, int selected)
        {
            selectedPartyIndex = selected;
            listed.Clear();
            infos.Clear();

            for (var partyIndex = 0; partyIndex < party.Count; partyIndex++)
            {
                if (!selectMode || !inSlots.Contains(partyIndex))
                {
                    listed.Add(partyIndex);
                    infos.Add(party.Describe(partyIndex));
                }
            }

            title.text = string.Format(titleFormat, listed.Count);
            Bind();
        }

        /// <summary>A ghost card at the place a card sent back would take. -1 removes it.</summary>
        public void SetGhost(int partyIndex)
        {
            if (ghostPartyIndex != partyIndex)
            {
                ghostPartyIndex = partyIndex;
                Bind();
            }
        }

        public void SetDragged(int partyIndex)
        {
            cards.SetDragged(partyIndex);
        }

        private void Bind()
        {
            var ghostIndex = ghostPartyIndex >= 0 ? GhostIndex() : -1;
            cards.Show(listed, infos, selectedPartyIndex, -1, ghostPartyIndex >= 0 ? party.Describe(ghostPartyIndex) : default, ghostIndex);
        }

        /// <summary>The ghost lands in party order.</summary>
        private int GhostIndex()
        {
            var index = 0;

            while (index < listed.Count && listed[index] < ghostPartyIndex)
            {
                index++;
            }

            return index;
        }
    }
}
