using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>The bottom bar of the map overlay. In browse it shows the map name with Previous, Go and Next; during a run it is hidden. It only displays; the run manager owns the choice. Back is the shared BackButton.</summary>
    public sealed class MapSelectionBar : MonoBehaviour
    {
        [SerializeField] private GameObject browseGroup;
        [SerializeField] private TMP_Text mapNameLabel;
        [SerializeField] private Button previousButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button goButton;

        public event Action PreviousClicked;

        public event Action NextClicked;

        public event Action GoClicked;

        private void OnEnable()
        {
            previousButton.onClick.AddListener(OnPreviousClicked);
            nextButton.onClick.AddListener(OnNextClicked);
            goButton.onClick.AddListener(OnGoClicked);
        }

        private void OnDisable()
        {
            previousButton.onClick.RemoveListener(OnPreviousClicked);
            nextButton.onClick.RemoveListener(OnNextClicked);
            goButton.onClick.RemoveListener(OnGoClicked);
        }

        /// <summary>The browse look. An empty name is shown as is (no valid map).</summary>
        public void ShowBrowse(string displayName, bool canGo)
        {
            mapNameLabel.text = displayName;
            goButton.interactable = canGo;
            browseGroup.SetActive(true);
        }

        public void Hide()
        {
            browseGroup.SetActive(false);
        }

        public void SetArrows(bool canPrevious, bool canNext)
        {
            previousButton.gameObject.SetActive(canPrevious);
            nextButton.gameObject.SetActive(canNext);
        }

        private void OnPreviousClicked()
        {
            PreviousClicked?.Invoke();
        }

        private void OnNextClicked()
        {
            NextClicked?.Invoke();
        }

        private void OnGoClicked()
        {
            GoClicked?.Invoke();
        }
    }
}
