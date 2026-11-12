using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>Only displays the reward and run-end popups over whatever is behind its canvas (the map or the battle). It knows nothing of either.</summary>
    public sealed class ExpeditionPopupsController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Canvas popupsCanvas;
        [Tooltip("Full-screen dimmer behind the popups. It blocks clicks, so the HUD under it cannot be used while a popup is open.")]
        [SerializeField] private GameObject backdrop;

        [Header("Reward")]
        [SerializeField] private GameObject rewardPanel;
        [SerializeField] private TMP_Text rewardLabel;
        [SerializeField] private Button rewardContinueButton;

        [Header("Run end")]
        [SerializeField] private GameObject runEndPanel;
        [SerializeField] private TMP_Text runEndLabel;
        [SerializeField] private Button restartButton;

        public event Action ContinueClicked;

        public event Action RestartClicked;

        private void OnEnable()
        {
            rewardContinueButton.onClick.AddListener(OnContinueClicked);
            restartButton.onClick.AddListener(OnRestartClicked);
        }

        private void OnDisable()
        {
            rewardContinueButton.onClick.RemoveListener(OnContinueClicked);
            restartButton.onClick.RemoveListener(OnRestartClicked);
        }

        public void ShowReward(IReadOnlyList<string> characterIds)
        {
            rewardLabel.text = $"Recruited:\n{string.Join(", ", characterIds)}";
            SetPanels(true, false);
        }

        public void ShowRunEnd(string message)
        {
            runEndLabel.text = message;
            SetPanels(false, true);
        }

        public void Hide()
        {
            SetPanels(false, false);
        }

        private void SetPanels(bool reward, bool runEnd)
        {
            backdrop.SetActive(reward || runEnd);
            rewardPanel.SetActive(reward);
            runEndPanel.SetActive(runEnd);
            popupsCanvas.enabled = reward || runEnd;
        }

        private void OnContinueClicked()
        {
            ContinueClicked?.Invoke();
        }

        private void OnRestartClicked()
        {
            RestartClicked?.Invoke();
        }
    }
}
