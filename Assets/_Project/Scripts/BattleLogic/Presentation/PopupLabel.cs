using DG.Tweening;
using TMPro;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>A number that rises and fades out, on the board's clock.</summary>
    public sealed class PopupLabel : MonoBehaviour
    {
        private const float RISE = 1f;

        [Header("References")]
        [SerializeField] private TMP_Text label;

        private Tween tween;
        private Vector3 startPosition;

        public bool IsActive => BoardClock.IsRunning(tween);

        private void Awake()
        {
            startPosition = transform.localPosition;
            Hide();
        }

        private void OnDestroy()
        {
            DOTween.Kill(this);
        }

        public void Show(string text, Color color, float duration)
        {
            tween?.Kill();
            label.text = text;
            label.color = color;
            label.alpha = 1f;
            label.gameObject.SetActive(true);
            transform.localPosition = startPosition;

            tween = DOTween.Sequence()
                .Insert(0f, transform.DOLocalMove(startPosition + Vector3.up * RISE, duration).SetEase(Ease.Linear))
                .Insert(0f, DOTween.To(() => label.alpha, value => label.alpha = value, 0f, duration).SetEase(Ease.InQuad))
                .OnComplete(Hide)
                .OnBoardClock(this);
        }

        public void Hide()
        {
            tween?.Kill();
            tween = null;
            transform.localPosition = startPosition;
            label.gameObject.SetActive(false);
        }
    }
}
