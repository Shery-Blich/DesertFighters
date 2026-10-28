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

        private void Start()
        {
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
            fittedCamera.orthographicSize = Mathf.Max(minOrthographicSize, requiredHalfWidth / fittedCamera.aspect);
        }
    }
}
