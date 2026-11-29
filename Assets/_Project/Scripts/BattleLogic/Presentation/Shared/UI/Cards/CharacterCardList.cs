using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>A scrolling list of character cards, in the battle sidebar and the inventory sidebar. It is fed display data in order, keeps its cards in a pool, shows a transparent ghost card at an index, and raises card drags and taps by the key of the character. A drag that scrolls the list stays inside; which characters are listed and where the ghost goes is up to the owner.</summary>
    public sealed class CharacterCardList
    {
        private readonly CharacterCard prefab;
        private readonly Transform root;
        private readonly ScrollRect scroll;
        private readonly RectTransform hitArea;
        private readonly Vector2 cellSize;
        private readonly ScrollDragRouter scrollRouter = new ScrollDragRouter();
        private readonly List<Entry> entries = new List<Entry>();
        private readonly Dictionary<CharacterCard, int> keys = new Dictionary<CharacterCard, int>();
        private float scale = 1f;

        private sealed class Entry
        {
            public GameObject Root;
            public RectTransform Scaler;
            public CharacterCard Card;
        }

        /// <summary>The cards go into root. With a cell size each sits in its own cell, inside a scaler that fits the card to it (a grid); with a zero size they sit directly in root (a layout group sizes them).</summary>
        public CharacterCardList(CharacterCard prefab, Transform root, ScrollRect scroll, RectTransform hitArea, Vector2 cellSize)
        {
            this.prefab = prefab;
            this.root = root;
            this.scroll = scroll;
            this.hitArea = hitArea;
            this.cellSize = cellSize;
        }

        /// <summary>A card's drag began (not a scroll): the key of its character.</summary>
        public event Action<int, PointerEventData> DragStarted;

        public event Action<PointerEventData> Dragged;

        public event Action<PointerEventData> DragEnded;

        /// <summary>A card was tapped: the key of its character.</summary>
        public event Action<int> Clicked;

        /// <summary>Every drag scrolls the list, so cards are only tapped.</summary>
        public bool AlwaysScroll { get; set; }

        public void Dispose()
        {
            foreach (var entry in entries)
            {
                entry.Card.DragStarted -= OnDragStarted;
                entry.Card.Dragged -= OnDragged;
                entry.Card.DragEnded -= OnDragEnded;
                entry.Card.Clicked -= OnClicked;
            }
        }

        public void SetScale(float newScale)
        {
            scale = newScale;

            foreach (var entry in entries)
            {
                if (entry.Scaler != null)
                {
                    entry.Scaler.localScale = new Vector3(scale, scale, 1f);
                }
            }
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
            return RectTransformUtility.RectangleContainsScreenPoint(hitArea, screenPosition, null);
        }

        /// <summary>The characters in order, each with its key. The ghost card, when ghostIndex is not negative, is inserted at that index of the shown cards. The card of draggedKey is faded and the card of selectedKey marked (-1: none).</summary>
        public void ShowCards(IReadOnlyList<int> listedKeys, IReadOnlyList<CharacterCardInfo> listedInfos, int selectedKey, int draggedKey, CharacterCardInfo ghost, int ghostIndex)
        {
            keys.Clear();
            var count = listedKeys.Count + (ghostIndex >= 0 ? 1 : 0);

            while (entries.Count < count)
            {
                entries.Add(CreateCardEntry());
            }

            var listedIndex = 0;

            for (var i = 0; i < entries.Count; i++)
            {
                entries[i].Root.SetActive(i < count);

                if (i >= count)
                {
                    continue;
                }

                var card = entries[i].Card;

                if (i == ghostIndex)
                {
                    card.SetSelected(false);
                    card.ShowCharacterPreview(ghost.DisplayName, ghost.Hp, ghost.Atk);
                    continue;
                }

                var key = listedKeys[listedIndex];
                var info = listedInfos[listedIndex];
                listedIndex++;
                keys[card] = key;
                card.SetSelected(key == selectedKey);
                card.TakesInput = true;
                card.ShowCharacter(info.DisplayName, info.Hp, info.Atk);
                card.SetDragged(key == draggedKey);
            }
        }

        /// <summary>Fades the card of this key, without redrawing the list.</summary>
        public void SetDragged(int key)
        {
            foreach (var pair in keys)
            {
                if (pair.Value == key)
                {
                    pair.Key.SetDragged(true);
                }
            }
        }

        private Entry CreateCardEntry()
        {
            var entry = new Entry();

            if (cellSize == Vector2.zero)
            {
                entry.Card = UnityEngine.Object.Instantiate(prefab, root);
                entry.Root = entry.Card.gameObject;
            }
            else
            {
                var cell = new GameObject("Cell", typeof(RectTransform));
                cell.transform.SetParent(root, false);
                var scaler = new GameObject("Scaler", typeof(RectTransform));
                scaler.transform.SetParent(cell.transform, false);
                entry.Root = cell;
                entry.Scaler = (RectTransform)scaler.transform;
                entry.Scaler.sizeDelta = cellSize;
                entry.Scaler.localScale = new Vector3(scale, scale, 1f);
                entry.Card = UnityEngine.Object.Instantiate(prefab, scaler.transform);
                var rect = (RectTransform)entry.Card.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }

            entry.Card.DragStarted += OnDragStarted;
            entry.Card.Dragged += OnDragged;
            entry.Card.DragEnded += OnDragEnded;
            entry.Card.Clicked += OnClicked;
            return entry;
        }

        private void OnDragStarted(CharacterCard card, PointerEventData eventData)
        {
            if (!scrollRouter.Begin(scroll, eventData, AlwaysScroll))
            {
                DragStarted?.Invoke(keys[card], eventData);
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
            Clicked?.Invoke(keys[card]);
        }
    }
}
