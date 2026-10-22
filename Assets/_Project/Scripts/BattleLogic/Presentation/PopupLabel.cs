using TMPro;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>A floating number above a unit. Pre-placed as a child of the unit view and reused for every hit; its position in the prefab is where it starts.</summary>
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

        /// <summary>Starts the rise-and-fade animation with new text.</summary>
        public void Show(string text, Color color, float duration)
        {
            label.text = text;
            label.color = color;
            label.gameObject.SetActive(true);
            timer.Start(duration);
            Apply();
        }

        /// <summary>Advances the animation and hides the label when it ends.</summary>
        public void Tick(float deltaTime)
        {
            timer.Advance(deltaTime);
            Apply();

            if (!timer.Active)
            {
                Hide();
            }
        }

        /// <summary>Stops the animation immediately.</summary>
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
