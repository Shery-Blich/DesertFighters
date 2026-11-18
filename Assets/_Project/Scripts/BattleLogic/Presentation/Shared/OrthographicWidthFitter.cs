using UnityEngine;

namespace DesertFighters.Presentation
{
    public sealed class OrthographicWidthFitter : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Camera fittedCamera;

        [Header("Config")]
        [SerializeField] private float minOrthographicSize = 5f;
        [SerializeField] private float requiredHalfWidth = 9f;
        [Tooltip("How fast the left inset moves, as a fraction of the screen width per second.")]
        [SerializeField, Min(0.01f)] private float insetSpeed = 2f;

        private float targetInset;
        private float zoom = 1f;

        /// <summary>The fraction of the screen width, from the left, that the camera does not draw in right now.</summary>
        public float LeftInset { get; private set; }

        /// <summary>The camera view animates into the area right of it, and the board is refitted to that area.</summary>
        public void SetLeftInset(float fraction)
        {
            targetInset = Mathf.Clamp01(fraction);
        }

        /// <summary>Multiplies the fitted size. Pass 1 for the normal view.</summary>
        public void SetZoom(float value)
        {
            zoom = value;
            Fit();
        }

        private void Start()
        {
            ApplyInset();
            Fit();
        }

        private void Update()
        {
            LeftInset = Mathf.MoveTowards(LeftInset, targetInset, insetSpeed * Time.unscaledDeltaTime);
            ApplyInset();
            Fit();
        }

        private void ApplyInset()
        {
            fittedCamera.rect = new Rect(LeftInset, 0f, 1f - LeftInset, 1f);
        }

        private void Fit()
        {
            fittedCamera.orthographicSize = Mathf.Max(minOrthographicSize, requiredHalfWidth / fittedCamera.aspect) * zoom;
        }
    }
}
