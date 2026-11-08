using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>One ability window: pops in, holds its text, fades out. AbilityCallouts places it.</summary>
    public sealed class AbilityCallout : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TMP_Text label;
        [SerializeField] private CanvasGroup group;

        [Header("Config")]
        [SerializeField, Min(0f)] private float fadeSeconds = 0.12f;
        [Tooltip("Scale it pops in from.")]
        [SerializeField, Min(0f)] private float popFromScale = 0.7f;
        [Tooltip("Puts the effect on a second line under the trigger (\"On death ->\").")]
        [SerializeField] private bool breakAfterTrigger = true;

        private AnimationTimer timer;

        public RectTransform Rect => (RectTransform)transform;

        public bool IsActive => timer.Active;

        /// <summary>The size is laid out at once, so it can be placed in the same frame.</summary>
        public void Show(string text, float seconds)
        {
            label.text = breakAfterTrigger ? text.Replace(" -> ", " ->\n") : text;
            gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(Rect);
            timer.Start(seconds);
            Apply();
        }

        public void Tick(float deltaTime)
        {
            timer.Advance(deltaTime);

            if (!timer.Active)
            {
                Hide();
                return;
            }

            Apply();
        }

        public void Hide()
        {
            timer = default;
            gameObject.SetActive(false);
        }

        private void Apply()
        {
            var fade = Mathf.Min(fadeSeconds, timer.Duration * 0.5f);
            var fadeIn = fade > 0f ? Mathf.Clamp01(timer.Elapsed / fade) : 1f;
            var fadeOut = fade > 0f ? Mathf.Clamp01((timer.Duration - timer.Elapsed) / fade) : 1f;
            group.alpha = Mathf.Min(fadeIn, fadeOut);
            transform.localScale = Vector3.one * Mathf.LerpUnclamped(popFromScale, 1f, Easing.OutBack(fadeIn));
        }
    }
}
