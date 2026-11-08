using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>One ability window: pops in, holds its text, fades out, on the board's clock. AbilityCallouts places it.</summary>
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

        private Tween tween;

        public RectTransform Rect => (RectTransform)transform;

        public bool IsActive => BoardClock.IsRunning(tween);

        private void OnDestroy()
        {
            DOTween.Kill(this);
        }

        /// <summary>Shown for seconds in all, fades included. The size is laid out at once, so it can be placed in the same frame.</summary>
        public void Show(string text, float seconds)
        {
            tween?.Kill();
            label.text = breakAfterTrigger ? text.Replace(" -> ", " ->\n") : text;
            gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(Rect);

            var fade = Mathf.Min(fadeSeconds, seconds * 0.5f);
            group.alpha = 0f;
            transform.localScale = Vector3.one * popFromScale;
            tween = DOTween.Sequence()
                .Insert(0f, DOTween.To(() => group.alpha, value => group.alpha = value, 1f, fade))
                .Insert(0f, transform.DOScale(1f, fade).SetEase(Ease.OutBack))
                .Insert(seconds - fade, DOTween.To(() => group.alpha, value => group.alpha = value, 0f, fade))
                .OnComplete(Hide)
                .OnBoardClock(this);
        }

        public void Hide()
        {
            tween?.Kill();
            tween = null;
            gameObject.SetActive(false);
        }
    }
}
