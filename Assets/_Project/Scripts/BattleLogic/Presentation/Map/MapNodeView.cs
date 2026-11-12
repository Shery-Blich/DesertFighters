using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DesertFighters.Data;
using UnityEngine;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    public sealed class MapNodeView : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private RectTransform rectTransform;
        [field: SerializeField] public RectTransform LineAnchor { get; private set; }
        [SerializeField] private Button nodeButton;
        [SerializeField] private Transform gfxContainer;

        [Header("Badges & Highlights")]
        [SerializeField] private GameObject clearedBadge;
        [SerializeField] private GameObject availableHighlight;
        [SerializeField] private Image availableGlow;
        [SerializeField] private GameObject lockedOverlay;

        [Header("Player look")]
        [SerializeField] private float popDuration = 0.35f;
        [SerializeField] private float popStartScale = 0.5f;

        [Header("Available pulse")]
        [SerializeField] private float pulseSpeed = 3f;
        [SerializeField] private float pulseScaleAmount = 0.06f;
        [SerializeField] private float glowAlpha = 0.55f;
        [SerializeField] private float glowPulseAlpha = 0.25f;

        private GameObject typeVisual;
        private GameObject playerVisual;
        private MapNodeState? lastState;
        private CancellationTokenSource animationSource;

        public MapNodeDefinition Definition { get; private set; }

        private void OnDestroy()
        {
            CancelAnimation();
        }

        public void Initialize(MapNodeDefinition definition, Action<MapNodeView> onClicked)
        {
            Definition = definition;
            rectTransform.anchoredPosition = new Vector2(definition.X, definition.Y);
            nodeButton.onClick.AddListener(() => onClicked(this));
        }

        public void SetState(MapNodeState state)
        {
            CancelAnimation();
            gfxContainer.localScale = Vector3.one;
            availableGlow.rectTransform.localScale = Vector3.one;

            var available = state == MapNodeState.Available;
            var becameCurrent = state == MapNodeState.Current && lastState.HasValue && lastState != MapNodeState.Current;
            lastState = state;
            typeVisual.SetActive(state != MapNodeState.Current);
            playerVisual.SetActive(state == MapNodeState.Current);
            lockedOverlay.SetActive(state == MapNodeState.Locked);
            nodeButton.interactable = available;
            clearedBadge.SetActive(state == MapNodeState.Cleared);
            availableHighlight.SetActive(available);

            if (becameCurrent)
            {
                PopAsync(NewAnimationToken()).Forget();
            }
            else if (available)
            {
                PulseAsync(NewAnimationToken()).Forget();
            }
        }

        public void ApplyVisual(GameObject typePrefab, GameObject playerPrefab)
        {
            for (var i = gfxContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(gfxContainer.GetChild(i).gameObject);
            }

            typeVisual = InstantiateVisual(typePrefab);
            playerVisual = InstantiateVisual(playerPrefab);
        }

        private CancellationToken NewAnimationToken()
        {
            animationSource = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            return animationSource.Token;
        }

        private void CancelAnimation()
        {
            if (animationSource == null)
            {
                return;
            }

            animationSource.Cancel();
            animationSource.Dispose();
            animationSource = null;
        }

        private async UniTaskVoid PopAsync(CancellationToken token)
        {
            for (var time = 0f; time < popDuration; time += Time.unscaledDeltaTime)
            {
                var t = Mathf.Clamp01(time / popDuration);
                var overshoot = 1f + 1.70158f * Mathf.Pow(t - 1f, 3f) + 1.70158f * Mathf.Pow(t - 1f, 2f);
                gfxContainer.localScale = Vector3.one * Mathf.LerpUnclamped(popStartScale, 1f, overshoot);

                if (await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow())
                {
                    return;
                }
            }

            gfxContainer.localScale = Vector3.one;
        }

        private async UniTaskVoid PulseAsync(CancellationToken token)
        {
            while (true)
            {
                var wave = (Mathf.Sin(Time.unscaledTime * pulseSpeed) + 1f) * 0.5f;
                availableGlow.rectTransform.localScale = Vector3.one * (1f + wave * pulseScaleAmount);
                var color = availableGlow.color;
                color.a = glowAlpha + wave * glowPulseAlpha;
                availableGlow.color = color;

                if (await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow())
                {
                    return;
                }
            }
        }

        private GameObject InstantiateVisual(GameObject prefab)
        {
            var visual = Instantiate(prefab, gfxContainer);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;
            return visual;
        }
    }
}
