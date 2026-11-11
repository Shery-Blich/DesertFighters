using System;
using System.Collections.Generic;
using DesertFighters.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    public sealed class MapNodeView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [Serializable]
        private struct HoverText
        {
            public MapNodeType type;
            public string text;
        }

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

        [Header("Hover label")]
        [SerializeField] private GameObject hoverLabel;
        [SerializeField] private TMP_Text hoverLabelText;
        [SerializeField] private List<HoverText> hoverTexts = new List<HoverText>();

        [Header("Player look")]
        [SerializeField] private float popDuration = 0.35f;
        [SerializeField] private float popStartScale = 0.5f;

        [Header("Feedback")]
        [SerializeField] private float hoverScale = 1.12f;
        [SerializeField] private float pressScale = 0.94f;
        [SerializeField] private float scaleSpeed = 14f;
        [SerializeField] private float pulseSpeed = 3f;
        [SerializeField] private float pulseScaleAmount = 0.06f;
        [SerializeField] private float glowAlpha = 0.55f;
        [SerializeField] private float glowPulseAlpha = 0.25f;
        [SerializeField] private float glowHoverAlpha = 1f;

        private GameObject typeVisual;
        private GameObject playerVisual;
        private MapNodeState? lastState;
        private float popTime = float.MaxValue;
        private bool available;
        private bool hovered;
        private bool pressed;

        public MapNodeDefinition Definition { get; private set; }

        private void Update()
        {
            if (popTime < popDuration)
            {
                popTime += Time.unscaledDeltaTime;
                var t = Mathf.Clamp01(popTime / popDuration);
                var overshoot = 1f + 1.70158f * Mathf.Pow(t - 1f, 3f) + 1.70158f * Mathf.Pow(t - 1f, 2f);
                gfxContainer.localScale = Vector3.one * Mathf.LerpUnclamped(popStartScale, 1f, overshoot);
            }

            if (!available)
            {
                return;
            }

            var wave = (Mathf.Sin(Time.unscaledTime * pulseSpeed) + 1f) * 0.5f;
            var targetScale = pressed ? pressScale : hovered ? hoverScale : 1f;
            var current = rectTransform.localScale.x;
            rectTransform.localScale = Vector3.one * Mathf.Lerp(current, targetScale, 1f - Mathf.Exp(-scaleSpeed * Time.unscaledDeltaTime));

            availableGlow.rectTransform.localScale = Vector3.one * (1f + wave * pulseScaleAmount);
            var color = availableGlow.color;
            color.a = hovered ? glowHoverAlpha : glowAlpha + wave * glowPulseAlpha;
            availableGlow.color = color;
        }

        public void Initialize(MapNodeDefinition definition, Action<MapNodeView> onClicked)
        {
            Definition = definition;
            rectTransform.anchoredPosition = new Vector2(definition.X, definition.Y);
            nodeButton.onClick.AddListener(() => onClicked(this));
            SetHoverText(definition.Type);
        }

        public void SetState(MapNodeState state)
        {
            if (state == MapNodeState.Current && lastState.HasValue && lastState != MapNodeState.Current)
            {
                popTime = 0f;
            }
            else if (state != MapNodeState.Current)
            {
                popTime = float.MaxValue;
                gfxContainer.localScale = Vector3.one;
            }

            lastState = state;
            typeVisual.SetActive(state != MapNodeState.Current);
            playerVisual.SetActive(state == MapNodeState.Current);
            available = state == MapNodeState.Available;
            hovered = false;
            pressed = false;
            rectTransform.localScale = Vector3.one;
            lockedOverlay.SetActive(state == MapNodeState.Locked);
            nodeButton.interactable = available;
            clearedBadge.SetActive(state == MapNodeState.Cleared);
            availableHighlight.SetActive(available);
            hoverLabel.SetActive(false);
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

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!available)
            {
                return;
            }

            hovered = true;
            hoverLabel.SetActive(true);
            transform.SetAsLastSibling();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            pressed = false;
            hoverLabel.SetActive(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            pressed = available;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            pressed = false;
        }

        private GameObject InstantiateVisual(GameObject prefab)
        {
            var visual = Instantiate(prefab, gfxContainer);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;
            return visual;
        }

        private void SetHoverText(MapNodeType type)
        {
            foreach (var entry in hoverTexts)
            {
                if (entry.type == type)
                {
                    hoverLabelText.text = entry.text;
                    return;
                }
            }
        }
    }
}
