using System;
using DesertFighters.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    public sealed class BattleHud : MonoBehaviour
    {
        [Header("Start")]
        [SerializeField] private Button startButton;
        [SerializeField] private TMP_Text startLabel;

        [Header("Pause")]
        [SerializeField] private Button pauseButton;
        [SerializeField] private TMP_Text pauseLabel;

        [Header("Speed")]
        [Tooltip("x1, x2, x3 in order. The button's position + 1 is its speed multiplier.")]
        [SerializeField] private Button[] speedButtons;
        [SerializeField] private Color inactiveSpeedColor = new Color(0.5f, 0.5f, 0.5f, 1f);
        [field: SerializeField, Tooltip("Steps per second at x1. x2 and x3 are multiples of it.")]
        public float BaseStepsPerSecond { get; private set; } = 2f;

        [Header("Expedition over")]
        [Tooltip("Plain panel in the middle of the screen, inactive by default.")]
        [SerializeField] private GameObject expeditionOverPanel;
        [SerializeField] private Button restartButton;

        [Header("Messages")]
        [SerializeField] private TMP_Text resultLabel;
        [SerializeField] private TMP_Text errorLabel;
        [Tooltip("Dark panel behind the error text. Active only while there is an error.")]
        [SerializeField] private GameObject errorPanel;
        [Tooltip("On the error label: its preferred width is set to the text width, capped at Max Error Width, so long errors wrap.")]
        [SerializeField] private LayoutElement errorLayout;
        [SerializeField, Min(100f)] private float maxErrorWidth = 1100f;

        private UnityAction[] speedListeners;
        private int speedMultiplier = 1;

        public event Action StartClicked;

        public event Action PauseClicked;

        public event Action<float> SpeedChanged;

        public event Action RestartClicked;

        public float StepsPerSecond => BaseStepsPerSecond * speedMultiplier;

        private void OnEnable()
        {
            startButton.onClick.AddListener(OnStartClicked);
            pauseButton.onClick.AddListener(OnPauseClicked);
            restartButton.onClick.AddListener(OnRestartClicked);

            for (var i = 0; i < speedButtons.Length; i++)
            {
                speedButtons[i].onClick.AddListener(speedListeners[i]);
            }
        }

        private void OnDisable()
        {
            startButton.onClick.RemoveListener(OnStartClicked);
            pauseButton.onClick.RemoveListener(OnPauseClicked);
            restartButton.onClick.RemoveListener(OnRestartClicked);

            for (var i = 0; i < speedButtons.Length; i++)
            {
                speedButtons[i].onClick.RemoveListener(speedListeners[i]);
            }
        }

        private void Awake()
        {
            speedListeners = new UnityAction[speedButtons.Length];

            for (var i = 0; i < speedButtons.Length; i++)
            {
                var multiplier = i + 1;
                speedListeners[i] = () => OnSpeedClicked(multiplier);
            }

            ShowSpeed();
        }

        private void ShowSpeed()
        {
            for (var i = 0; i < speedButtons.Length; i++)
            {
                speedButtons[i].targetGraphic.color = i + 1 == speedMultiplier ? Color.white : inactiveSpeedColor;
            }
        }

        /// <summary>canStart is false once the expedition is over.</summary>
        public void ShowState(BattleState state, bool paused, bool canStart)
        {
            startLabel.text = state switch
            {
                BattleState.Running => "Restart",
                BattleState.Ended => "Continue",
                _ => "Start"
            };

            startButton.interactable = canStart;
            pauseButton.interactable = state == BattleState.Running;
            pauseLabel.text = paused ? "Resume" : "Pause";
        }

        public void ShowExpeditionOver(bool visible)
        {
            expeditionOverPanel.SetActive(visible);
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
            errorLayout.preferredWidth = Mathf.Min(errorLabel.GetPreferredValues(error).x, maxErrorWidth);
            errorPanel.SetActive(true);
        }

        public void ClearError()
        {
            errorLabel.text = string.Empty;
            errorPanel.SetActive(false);
        }

        private void OnStartClicked()
        {
            StartClicked?.Invoke();
        }

        private void OnRestartClicked()
        {
            RestartClicked?.Invoke();
        }

        private void OnPauseClicked()
        {
            PauseClicked?.Invoke();
        }

        private void OnSpeedClicked(int multiplier)
        {
            speedMultiplier = multiplier;
            ShowSpeed();
            SpeedChanged?.Invoke(StepsPerSecond);
        }
    }
}
