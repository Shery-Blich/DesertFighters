using UnityEngine;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    public sealed class MapConnectionLine : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private RectTransform rectTransform;
        [SerializeField] private Image image;

        [Header("Look")]
        [SerializeField] private float thickness = 14f;
        [SerializeField] private float highlightedThickness = 18f;
        [SerializeField] private Color lockedColor = new Color(0.27f, 0.19f, 0.12f, 1f);
        [SerializeField] private Color traveledColor = new Color(0.42f, 0.30f, 0.18f, 1f);
        [SerializeField] private Color highlightedColor = new Color(0.96f, 0.70f, 0.22f, 1f);

        private float length;

        public void Draw(RectTransform from, RectTransform to)
        {
            Vector2 fromPosition = rectTransform.parent.InverseTransformPoint(from.position);
            Vector2 toPosition = rectTransform.parent.InverseTransformPoint(to.position);
            var delta = toPosition - fromPosition;
            length = delta.magnitude;

            rectTransform.pivot = new Vector2(0.5f, 0.5f);
            rectTransform.anchoredPosition = (fromPosition + toPosition) * 0.5f;
            rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            SetState(MapLineState.Locked);
        }

        public void SetState(MapLineState state)
        {
            rectTransform.sizeDelta = new Vector2(length, state == MapLineState.Highlighted ? highlightedThickness : thickness);

            switch (state)
            {
                case MapLineState.Highlighted:
                    image.color = highlightedColor;
                    break;
                case MapLineState.Traveled:
                    image.color = traveledColor;
                    break;
                default:
                    image.color = lockedColor;
                    break;
            }
        }
    }
}
