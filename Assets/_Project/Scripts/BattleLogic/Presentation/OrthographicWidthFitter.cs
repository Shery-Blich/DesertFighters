using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>Widens the orthographic view on narrow (portrait) screens so both teams always fit.</summary>
    public sealed class OrthographicWidthFitter : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Camera fittedCamera;

        [Header("Config")]
        [SerializeField] private float minOrthographicSize = 5f;
        [SerializeField] private float requiredHalfWidth = 9f;

        private void Update()
        {
            fittedCamera.orthographicSize = Mathf.Max(minOrthographicSize, requiredHalfWidth / fittedCamera.aspect);
        }
    }
}
