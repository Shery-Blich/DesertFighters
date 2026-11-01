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

        private float zoom = 1f;

        private void Start()
        {
            Fit();
        }

        /// <summary>Multiplies the fitted size. Pass 1 for the normal view.</summary>
        public void SetZoom(float value)
        {
            zoom = value;
            Fit();
        }

#if UNITY_EDITOR
        private void Update()
        {
            Fit();
        }
#endif

        private void Fit()
        {
            fittedCamera.orthographicSize = Mathf.Max(minOrthographicSize, requiredHalfWidth / fittedCamera.aspect) * zoom;
        }
    }
}
