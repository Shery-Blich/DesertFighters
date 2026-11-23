using System;
using System.Collections.Generic;
using DesertFighters.Data;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>Only displays the reward and run-end popups over whatever is behind its canvas (the map or the battle). It knows nothing of either.</summary>
    public sealed class ExpeditionPopupsController : MonoBehaviour
    {
        [Header("Reward")]
        [SerializeField] private GameObject rewardPanel;
        [SerializeField] private TMP_Text rewardLabel;
        [SerializeField] private Button rewardContinueButton;

        [Header("Run end")]
        [SerializeField] private GameObject runEndPanel;
        [SerializeField] private TMP_Text runEndLabel;
        [FormerlySerializedAs("restartButton")]
        [SerializeField] private Button mainMenuButton;

        [Header("Run end messages")]
        [TextArea]
        [SerializeField] private string extractedMessage = "Safely Extracted! Run Complete!";
        [TextArea]
        [SerializeField] private string bossDefeatedMessage = "Boss Defeated! Victory - Run Complete!";
        [TextArea]
        [SerializeField] private string defeatedMessage = "Expedition over. All your fighters are lost.";

        public event Action ContinueClicked;

        public event Action MainMenuClicked;

        private void OnEnable()
        {
            rewardContinueButton.onClick.AddListener(OnContinueClicked);
            mainMenuButton.onClick.AddListener(OnMainMenuClicked);
        }

        private void OnDisable()
        {
            rewardContinueButton.onClick.RemoveListener(OnContinueClicked);
            mainMenuButton.onClick.RemoveListener(OnMainMenuClicked);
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
            var visible = reward || runEnd;
            rewardPanel.SetActive(reward);
            runEndPanel.SetActive(runEnd);
            gameObject.SetActive(visible);

            if (visible)
            {
                BackNavigation.Push(OnBack);
            }
            else
            {
                BackNavigation.Pop(OnBack);
            }
        }

        private void OnContinueClicked()
        {
            ContinueClicked?.Invoke();
        }

        private void OnMainMenuClicked()
        {
            MainMenuClicked?.Invoke();
        }

        /// <summary>Back does what the open popup's button does.</summary>
        private void OnBack()
        {
            if (runEndPanel.activeSelf)
            {
                OnMainMenuClicked();
            }
            else
            {
                OnContinueClicked();
            }
        }
    }
}
