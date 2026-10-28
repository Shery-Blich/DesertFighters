using System;
using DesertFighters.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>The battle controls and readouts: the Start/Restart/Continue button, Pause, the speed slider, and the result and error labels. It shows the state it is given and raises events for the player's clicks; it decides nothing.</summary>
    public sealed class BattleHud : MonoBehaviour
    {
        [Header("Start")]
        [SerializeField] private Button startButton;
        [SerializeField] private TMP_Text startLabel;

        [Header("Pause")]
        [SerializeField] private Button pauseButton;
        [SerializeField] private TMP_Text pauseLabel;

        [Header("Speed")]
        [SerializeField] private Slider speedSlider;
        [SerializeField] private TMP_Text speedLabel;

        [Header("Messages")]
        [SerializeField] private TMP_Text resultLabel;
        [SerializeField] private TMP_Text errorLabel;

        public event Action StartClicked;

        public event Action PauseClicked;

        public event Action<float> SpeedChanged;

        private void OnEnable()
        {
            startButton.onClick.AddListener(OnStartClicked);
            pauseButton.onClick.AddListener(OnPauseClicked);
            speedSlider.onValueChanged.AddListener(OnSpeedChanged);
        }

        private void OnDisable()
        {
            startButton.onClick.RemoveListener(OnStartClicked);
            pauseButton.onClick.RemoveListener(OnPauseClicked);
            speedSlider.onValueChanged.RemoveListener(OnSpeedChanged);
        }

        /// <summary>Sets the slider's range and shows the starting speed, without raising SpeedChanged.</summary>
        public void SetSpeedRange(float min, float max, float value)
        {
            speedSlider.minValue = min;
            speedSlider.maxValue = max;
            speedSlider.SetValueWithoutNotify(value);
            ShowSpeed(value);
        }

        public void ShowSpeed(float stepsPerSecond)
        {
            speedLabel.text = $"Speed: {stepsPerSecond:0.0} steps/s";
        }

        /// <summary>Shows the buttons for a state: the start button reads Start, Restart or Continue, and Pause works only while a battle runs.</summary>
        public void ShowState(BattleState state, bool paused)
        {
            startLabel.text = state switch
            {
                BattleState.Running => "Restart",
                BattleState.Ended => "Continue",
                _ => "Start"
            };

            pauseButton.interactable = state == BattleState.Running;
            pauseLabel.text = paused ? "Resume" : "Pause";
        }

        public void ShowResult(BattleResult result)
        {
            resultLabel.text = result switch
            {
                BattleResult.PlayerWins => "Player wins!",
                BattleResult.EnemyWins => "Enemy wins",
                _ => "Draw"
            };
        }

        public void ClearResult()
        {
            resultLabel.text = string.Empty;
        }

        public void ShowError(string error)
        {
            errorLabel.text = error;
        }

        public void ClearError()
        {
            errorLabel.text = string.Empty;
        }

        private void OnStartClicked()
        {
            StartClicked?.Invoke();
        }

        private void OnPauseClicked()
        {
            PauseClicked?.Invoke();
        }

        private void OnSpeedChanged(float value)
        {
            ShowSpeed(value);
            SpeedChanged?.Invoke(value);
        }
    }
}
