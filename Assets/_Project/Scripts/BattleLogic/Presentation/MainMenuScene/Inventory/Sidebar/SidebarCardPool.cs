using System;
using System.Collections.Generic;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>The cards of the inventory sidebar, built when first needed and reused. Each card sits in a cell of the sidebar grid, inside a scaler that fits the card to the cell. The owner hears about each new card to wire its events.</summary>
    public sealed class SidebarCardPool
    {
        private readonly CharacterCard prefab;
        private readonly Transform gridRoot;
        private readonly Vector2 cardSize;
        private readonly Action<CharacterCard> created;
        private readonly List<Entry> entries = new List<Entry>();
        private float scale = 1f;

        private sealed class Entry
        {
            public RectTransform Cell;
            public RectTransform Scaler;
            public CharacterCard Card;
        }

        public SidebarCardPool(CharacterCard prefab, Transform gridRoot, Vector2 cardSize, Action<CharacterCard> created)
        {
            this.prefab = prefab;
            this.gridRoot = gridRoot;
            this.cardSize = cardSize;
            this.created = created;
        }

        public IEnumerable<CharacterCard> Cards
        {
            get
            {
                foreach (var entry in entries)
                {
                    yield return entry.Card;
                }
            }
        }

        public CharacterCard Card(int index)
        {
            return entries[index].Card;
        }

        /// <summary>The first count cards are shown, the rest hidden.</summary>
        public void Show(int count)
        {
            while (entries.Count < count)
            {
                entries.Add(Create());
            }

            for (var i = 0; i < entries.Count; i++)
            {
                entries[i].Cell.gameObject.SetActive(i < count);
            }
        }

        public void SetScale(float newScale)
        {
            scale = newScale;

            foreach (var entry in entries)
            {
                entry.Scaler.localScale = new Vector3(scale, scale, 1f);
            }
        }

        private Entry Create()
        {
            var cell = new GameObject("Cell", typeof(RectTransform));
            cell.transform.SetParent(gridRoot, false);
            var scaler = new GameObject("Scaler", typeof(RectTransform));
            scaler.transform.SetParent(cell.transform, false);
            var scalerRect = (RectTransform)scaler.transform;
            scalerRect.sizeDelta = cardSize;
            scalerRect.localScale = new Vector3(scale, scale, 1f);
            var card = UnityEngine.Object.Instantiate(prefab, scaler.transform);
            var rect = (RectTransform)card.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            created(card);
            return new Entry { Cell = (RectTransform)cell.transform, Scaler = scalerRect, Card = card };
        }
    }
}
