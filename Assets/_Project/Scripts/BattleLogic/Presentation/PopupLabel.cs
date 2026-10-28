using TMPro;
using UnityEngine;

namespace DesertFighters.Presentation
{
    public sealed class PopupLabel : MonoBehaviour
    {
        private const float RISE = 1f;

        [Header("References")]
        [SerializeField] private TMP_Text label;

        private AnimationTimer timer;
        private Vector3 startPosition;

        public bool IsActive => timer.Active;

        private void Awake()
        {
            startPosition = transform.localPosition;
            Hide();
        }

        public void Show(string text, Color color, float duration)
        {
            label.text = text;
            label.color = color;
            label.gameObject.SetActive(true);
            timer.Start(duration);
            Apply();
        }

        public void Tick(float deltaTime)
        {
            timer.Advance(deltaTime);
            Apply();

            if (!timer.Active)
            {
                Hide();
            }
        }

        public void Hide()
        {
            timer = default;
            label.gameObject.SetActive(false);
        }

        private void Apply()
        {
            var progress = timer.Progress;
            transform.localPosition = startPosition + Vector3.up * (RISE * progress);
            label.alpha = 1f - progress * progress;
        }
    }
}
