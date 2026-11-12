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

        [Header("Run end messages")]
        [TextArea]
        [SerializeField] private string extractedMessage = "Safely Extracted! Run Complete!";
        [TextArea]
        [SerializeField] private string bossDefeatedMessage = "Boss Defeated! Victory - Run Complete!";
        [TextArea]
        [SerializeField] private string defeatedMessage = "Expedition over. All your fighters are lost.";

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

        public void ShowRunEnd(RunEnd end)
        {
            runEndLabel.text = GetMessage(end);
            SetPanels(false, true);
        }

        public void Hide()
        {
            SetPanels(false, false);
        }

        private string GetMessage(RunEnd end)
        {
            switch (end)
            {
                case RunEnd.Extracted:
                    return extractedMessage;
                case RunEnd.BossDefeated:
                    return bossDefeatedMessage;
                default:
                    return defeatedMessage;
            }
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
