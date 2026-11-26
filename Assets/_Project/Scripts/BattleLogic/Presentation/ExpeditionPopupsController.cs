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
        [SerializeField] private Button[] rewardOptionButtons;
        [SerializeField] private TMP_Text[] rewardOptionLabels;
        [SerializeField] private string rewardPrompt = "Choose one fighter to recruit";
        [SerializeField] private Color optionColor = Color.white;
        [SerializeField] private Color selectedOptionColor = new Color(1f, 0.85f, 0.3f);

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

        private readonly List<string> optionIds = new List<string>();
        private int pickedIndex = -1;

        public event Action<string> RewardPicked;

        public event Action MainMenuClicked;

        private void OnEnable()
        {
            rewardContinueButton.onClick.AddListener(OnContinueClicked);

            for (var i = 0; i < rewardOptionButtons.Length; i++)
            {
                var index = i;
                rewardOptionButtons[i].onClick.AddListener(() => Pick(index));
            }

            mainMenuButton.onClick.AddListener(OnMainMenuClicked);
        }

        private void OnDisable()
        {
            rewardContinueButton.onClick.RemoveListener(OnContinueClicked);

            foreach (var button in rewardOptionButtons)
            {
                button.onClick.RemoveAllListeners();
            }

            mainMenuButton.onClick.RemoveListener(OnMainMenuClicked);
        }

        public void ShowReward(IReadOnlyList<string> characterIds, CharacterRepository repository)
        {
            rewardLabel.text = rewardPrompt;
            optionIds.Clear();
            optionIds.AddRange(characterIds);

            for (var i = 0; i < rewardOptionButtons.Length; i++)
            {
                var active = i < characterIds.Count;
                rewardOptionButtons[i].gameObject.SetActive(active);

                if (active)
                {
                    var id = characterIds[i];
                    rewardOptionLabels[i].text = repository.Contains(id) ? repository.Get(id).DisplayName : id;
                }
            }

            Pick(-1);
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

        private void Pick(int index)
        {
            pickedIndex = index;
            rewardContinueButton.interactable = index >= 0;

            for (var i = 0; i < rewardOptionButtons.Length; i++)
            {
                rewardOptionButtons[i].targetGraphic.color = i == index ? selectedOptionColor : optionColor;
            }
        }

        private void OnContinueClicked()
        {
            if (pickedIndex >= 0)
            {
                RewardPicked?.Invoke(optionIds[pickedIndex]);
            }
        }

        private void OnMainMenuClicked()
        {
            MainMenuClicked?.Invoke();
        }

        /// <summary>Back does what the open popup's button does; the reward popup ignores it until a pick is made.</summary>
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
