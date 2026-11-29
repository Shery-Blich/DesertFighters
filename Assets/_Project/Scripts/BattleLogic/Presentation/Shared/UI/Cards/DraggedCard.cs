using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>The card copy that follows the pointer during a card drag, in the inventory and in the battle setup. Built on first use, then reused.</summary>
    public sealed class DraggedCard
    {
        private readonly CharacterCard prefab;
        private readonly Transform parent;
        private readonly Vector2 size;
        private RectTransform scaler;
        private CharacterCard card;

        public DraggedCard(CharacterCard prefab, Transform parent, Vector2 size)
        {
            this.prefab = prefab;
            this.parent = parent;
            this.size = size;
        }

        public bool IsShown => scaler != null && scaler.gameObject.activeSelf;

        /// <summary>Shows the copy on the first call of a drag and moves it on the next ones.</summary>
        public void FollowPointer(CharacterCardInfo info, Vector2 screenPosition, float scale)
        {
            if (!IsShown)
            {
                Show(info.DisplayName, info.Hp, info.Atk, scale);
            }

            MoveTo(screenPosition);
        }

        public void Show(string displayName, int hp, int atk, float scale)
        {
            if (card == null)
            {
                var holder = new GameObject("DraggedCard", typeof(RectTransform));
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

            card.ShowCharacter(displayName, hp, atk);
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
