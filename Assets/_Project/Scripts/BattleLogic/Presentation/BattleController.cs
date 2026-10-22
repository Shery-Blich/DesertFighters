using System;
using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;
using DesertFighters.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>Holds the battle setup edited in the inspector, asks the simulation for a battle script and hands it to the board, and drives the start, pause and speed controls plus the result and error display. The scene itself (board, views, UI) is built in the editor, not by this component.</summary>
    public sealed class BattleController : MonoBehaviour
    {
        private const string RESOURCES_PATH = "Data/Characters";

        [Header("Lineups (front of the queue first)")]
        [Tooltip("Ignore the lists below: every start fills both teams with random characters, up to Max Team Size each.")]
        [SerializeField] private bool randomLineups = true;
        [SerializeField, FormerlySerializedAs("teamA")] private List<string> playerTeam = new List<string> { "scorpion", "scorpion", "scorpion" };
        [SerializeField, FormerlySerializedAs("teamB")] private List<string> enemyTeam = new List<string> { "scorpion", "scorpion", "scorpion" };

        [Header("Start")]
        [SerializeField] private bool playOnStart = true;

        [Header("Rules")]
        [SerializeField, Min(1)] private int maxTeamSize = BattleSimulator.DEFAULT_TEAM_CAPACITY;

        [Header("References")]
        [SerializeField] private BattleBoard board;

        [Header("UI")]
        [SerializeField] private Button startButton;
        [SerializeField] private Button pauseButton;
        [SerializeField] private TMP_Text pauseLabel;
        [SerializeField] private Slider speedSlider;
        [SerializeField] private TMP_Text speedLabel;
        [SerializeField] private TMP_Text resultLabel;
        [SerializeField] private TMP_Text errorLabel;

        private readonly System.Random lineupRandom = new System.Random();

        private void Awake()
        {
            speedSlider.minValue = BattleBoard.MIN_STEPS_PER_SECOND;
            speedSlider.maxValue = BattleBoard.MAX_STEPS_PER_SECOND;
            speedSlider.SetValueWithoutNotify(board.StepsPerSecond);
            RefreshSpeedLabel();
            resultLabel.text = string.Empty;
            errorLabel.text = string.Empty;
        }

        private void OnEnable()
        {
            startButton.onClick.AddListener(OnStartClicked);
            pauseButton.onClick.AddListener(OnPauseClicked);
            speedSlider.onValueChanged.AddListener(OnSpeedChanged);
            board.BattleEnded += OnBattleEnded;
        }

        private void OnDisable()
        {
            startButton.onClick.RemoveListener(OnStartClicked);
            pauseButton.onClick.RemoveListener(OnPauseClicked);
            speedSlider.onValueChanged.RemoveListener(OnSpeedChanged);
            board.BattleEnded -= OnBattleEnded;
        }

        private void Start()
        {
            if (playOnStart)
            {
                StartBattle();
            }
        }

        /// <summary>Reloads the character JSON, simulates a new battle and plays it. Returns false when something was invalid; the board is then cleared and the error is shown.</summary>
        public bool StartBattle()
        {
            resultLabel.text = string.Empty;
            var repository = LoadCharacters();

            if (!repository.IsValid)
            {
                return Fail(string.Join("\n", repository.Errors));
            }

            var playerLineup = randomLineups ? RandomLineup(repository) : playerTeam;
            var enemyLineup = randomLineups ? RandomLineup(repository) : enemyTeam;
            Debug.Log($"Player: {string.Join(", ", playerLineup)} vs Enemy: {string.Join(", ", enemyLineup)}");
            var script = BattleSimulator.Run(repository, playerLineup, enemyLineup, maxTeamSize);

            if (script.HasError)
            {
                return Fail(script.Error);
            }

            errorLabel.text = string.Empty;
            board.Play(script);
            RefreshPauseLabel();
            return true;
        }

        /// <summary>A full team of characters picked at random from every loaded character; the same character may appear more than once.</summary>
        private List<string> RandomLineup(CharacterRepository repository)
        {
            var lineup = new List<string>(maxTeamSize);

            for (var i = 0; i < maxTeamSize; i++)
            {
                lineup.Add(repository.Ids[lineupRandom.Next(repository.Ids.Count)]);
            }

            return lineup;
        }

        /// <summary>Reads every character JSON in Resources, sorted by name so error output is stable.</summary>
        private static CharacterRepository LoadCharacters()
        {
            var assets = Resources.LoadAll<TextAsset>(RESOURCES_PATH);
            var sources = assets
                .OrderBy(asset => asset.name, StringComparer.Ordinal)
                .Select(asset => ($"{asset.name}.json", asset.text));

            return CharacterLoader.Load(sources);
        }

        private bool Fail(string error)
        {
            errorLabel.text = error;
            Debug.LogError(error);
            board.Stop();
            RefreshPauseLabel();
            return false;
        }

        private void OnStartClicked()
        {
            StartBattle();
        }

        private void OnPauseClicked()
        {
            board.SetPaused(!board.IsPaused);
            RefreshPauseLabel();
        }

        private void RefreshPauseLabel()
        {
            pauseLabel.text = board.IsPaused ? "Resume" : "Pause";
        }

        private void OnSpeedChanged(float value)
        {
            board.StepsPerSecond = value;
            RefreshSpeedLabel();
        }

        private void OnBattleEnded(BattleResult result)
        {
            resultLabel.text = result switch
            {
                BattleResult.PlayerWins => "Player wins!",
                BattleResult.EnemyWins => "Enemy wins",
                _ => "Draw"
            };
        }

        private void RefreshSpeedLabel()
        {
            speedLabel.text = $"Speed: {board.StepsPerSecond:0.0} steps/s";
        }
    }
}
