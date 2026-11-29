using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>The card copy that follows the pointer during a card drag, in the inventory and in the battle setup. Built on first use, then reused.</summary>
    public sealed class CardProxy
    {
        private readonly CharacterCard prefab;
        private readonly Transform parent;
        private readonly Vector2 size;
        private RectTransform scaler;
        private CharacterCard card;

        public CardProxy(CharacterCard prefab, Transform parent, Vector2 size)
        {
            this.prefab = prefab;
            this.parent = parent;
            this.size = size;
        }

        public void Show(string displayName, int hp, int atk, float scale)
        {
            if (card == null)
            {
                var holder = new GameObject("CardProxy", typeof(RectTransform));
                holder.transform.SetParent(parent, false);
                scaler = (RectTransform)holder.transform;
                scaler.sizeDelta = size;
                card = Object.Instantiate(prefab, holder.transform);
                var rect = (RectTransform)card.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }

            card.Bind(displayName, hp, atk);
            card.TakesInput = false;
            card.SetFloating(true);
            SetScale(scale);
            scaler.gameObject.SetActive(true);
            scaler.SetAsLastSibling();
        }

        public void SetScale(float scale)
        {
            if (scaler != null)
            {
                scaler.localScale = new Vector3(scale, scale, 1f);
            }
        }

        public void MoveTo(Vector2 screenPosition)
        {
            scaler.position = screenPosition;
        }

        public void Hide()
        {
            if (scaler != null)
            {
                scaler.gameObject.SetActive(false);
            }
        }
    }
}
