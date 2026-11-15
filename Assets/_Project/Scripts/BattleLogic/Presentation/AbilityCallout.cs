using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>A unit's ability window, a world-space canvas under its UnitView: pops in, holds its text, fades out, on the board's clock (so it pauses with the battle). It opens above the unit, pushed sideways and down to stay inside the camera's view.</summary>
    public sealed class AbilityCallout : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TMP_Text label;
        [SerializeField] private CanvasGroup group;
        [Tooltip("The window's background: its size is what is kept inside the view.")]
        [SerializeField] private RectTransform window;

        [Header("Config")]
        [SerializeField, Min(0f)] private float fadeSeconds = 0.12f;
        [Tooltip("Scale it pops in from, as a share of its own.")]
        [SerializeField, Min(0f)] private float popFromScale = 0.7f;
        [Tooltip("Space kept between the window and the edge of the camera's view, in world units.")]
        [SerializeField, Min(0f)] private float edgeMargin = 0.15f;

        [Header("Reading time (the fight waits while it shows)")]
        [Tooltip("Seconds per word at x1 speed. 0.25 is half a second for every two words.")]
        [SerializeField, Min(0f)] private float secondsPerWord = 0.25f;
        [Tooltip("Share of the reading time for a unit that has already shown an ability this battle.")]
        [SerializeField, Range(0f, 1f)] private float repeatReadShare = 1f / 3f;

        private readonly Vector3[] corners = new Vector3[4];
        private Tween tween;
        private Vector3 homePosition;
        private Vector3 homeScale;
        private bool homeKnown;

        private void OnDestroy()
        {
            DOTween.Kill(this);
        }

        /// <summary>The reading time at x1 speed. repeat: the unit has shown an ability before in this battle, so it is shorter.</summary>
        public float GetReadSeconds(string text, bool repeat)
        {
            return CountWords(text) * secondsPerWord * (repeat ? repeatReadShare : 1f);
        }

        /// <summary>Shown for seconds in all, fades included.</summary>
        public void Show(string text, float seconds)
        {
            Open(text);
            var fade = Mathf.Min(fadeSeconds, seconds * 0.5f);
            tween = DOTween.Sequence()
                .Insert(0f, DOTween.To(() => group.alpha, value => group.alpha = value, 1f, fade))
                .Insert(0f, transform.DOScale(homeScale, fade).SetEase(Ease.OutBack))
                .Insert(seconds - fade, DOTween.To(() => group.alpha, value => group.alpha = value, 0f, fade))
                .OnComplete(Hide)
                .OnBoardClock(this);
        }

        /// <summary>Pops in and stays until Hide (a selected unit's window).</summary>
        public void ShowHeld(string text)
        {
            Open(text);
            tween = DOTween.Sequence()
                .Insert(0f, DOTween.To(() => group.alpha, value => group.alpha = value, 1f, fadeSeconds))
                .Insert(0f, transform.DOScale(homeScale, fadeSeconds).SetEase(Ease.OutBack))
                .OnBoardClock(this);
        }

        public void Hide()
        {
            tween?.Kill();
            tween = null;
            gameObject.SetActive(false);
        }

        /// <summary>Sets the text, lays it out at once and places it, then starts transparent and small. The prefab's place and scale are read on the first open (it starts inactive, so Awake would come too late).</summary>
        private void Open(string text)
        {
            tween?.Kill();

            if (!homeKnown)
            {
                homePosition = transform.localPosition;
                homeScale = transform.localScale;
                homeKnown = true;
            }

            label.text = text;
            transform.localPosition = homePosition;
            transform.localScale = homeScale;
            gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(window);
            KeepInView();
            group.alpha = 0f;
            transform.localScale = homeScale * popFromScale;
        }

        /// <summary>Moves the window back inside the main camera's view (right of the sidebar when it is open). A window larger than the view is centred in it.</summary>
        private void KeepInView()
        {
            var view = Camera.main;

            if (view == null)
            {
                return;
            }

            window.GetWorldCorners(corners);
            var depth = transform.position.z - view.transform.position.z;
            var viewMin = view.ViewportToWorldPoint(new Vector3(0f, 0f, depth));
            var viewMax = view.ViewportToWorldPoint(new Vector3(1f, 1f, depth));
            var shift = new Vector3(
                GetShift(corners[0].x, corners[2].x, viewMin.x + edgeMargin, viewMax.x - edgeMargin),
                GetShift(corners[0].y, corners[2].y, viewMin.y + edgeMargin, viewMax.y - edgeMargin),
                0f);
            transform.position += shift;
        }

        /// <summary>How far to move the span [low, high] to fit inside [min, max].</summary>
        private static float GetShift(float low, float high, float min, float max)
        {
            if (high - low > max - min)
            {
                return (min + max) * 0.5f - (low + high) * 0.5f;
            }

            if (low < min)
            {
                return min - low;
            }

            return high > max ? max - high : 0f;
        }

        /// <summary>Words are runs of letters or digits, so "->" is not one and "+2" is.</summary>
        private static int CountWords(string text)
        {
            var words = 0;
            var inWord = false;

            foreach (var character in text)
            {
                var isWordCharacter = char.IsLetterOrDigit(character);

                if (isWordCharacter && !inWord)
                {
                    words++;
                }

                inWord = isWordCharacter;
            }

            return words;
        }
    }
}
