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
    /// <summary>Holds the battle setup edited in the inspector, shows the lineups for arranging (setup), asks the simulation for a battle script when Start is pressed and hands it to the board, and drives the start, pause and speed controls plus the result and error display. After a battle it returns to setup with the same order. The scene itself (board, views, UI) is built in the editor, not by this component.</summary>
    public sealed class BattleController : MonoBehaviour
    {
        private const string RESOURCES_PATH = "Data/Characters";

        [Header("Lineups (front of the queue first)")]
        [Tooltip("An empty list means a random team, rolled once at startup (up to Max Team Size characters).")]
        [SerializeField, FormerlySerializedAs("teamA")] private List<string> playerTeam = new List<string>();
        [SerializeField, FormerlySerializedAs("teamB")] private List<string> enemyTeam = new List<string>();

        [Header("Start")]
        [Tooltip("Skip setup and start the battle immediately.")]
        [SerializeField] private bool playOnStart;

        [Header("Setup")]
        [Tooltip("Seconds the finished battle stays on screen before the board returns to setup.")]
        [SerializeField, Min(0f)] private float setupReturnDelay = 1.5f;

        [Header("Rules")]
        [SerializeField, Min(1)] private int maxTeamSize = BattleSimulator.DEFAULT_TEAM_CAPACITY;

        [Header("References")]
        [SerializeField] private BattleBoard board;
        [SerializeField] private LineupArranger arranger;

        [Header("UI")]
        [SerializeField] private Button startButton;
        [SerializeField] private TMP_Text startLabel;
        [SerializeField] private Button pauseButton;
        [SerializeField] private TMP_Text pauseLabel;
        [SerializeField] private Slider speedSlider;
        [SerializeField] private TMP_Text speedLabel;
        [SerializeField] private TMP_Text resultLabel;
        [SerializeField] private TMP_Text errorLabel;

        private readonly System.Random lineupRandom = new System.Random();
        private List<string> playerLineup;
        private List<string> enemyLineup;
        private bool battleRunning;

        private void Awake()
        {
            speedSlider.minValue = BattleBoard.MIN_STEPS_PER_SECOND;
            speedSlider.maxValue = BattleBoard.MAX_STEPS_PER_SECOND;
            speedSlider.SetValueWithoutNotify(board.StepsPerSecond);
            RefreshSpeedLabel();
            resultLabel.text = string.Empty;
            errorLabel.text = string.Empty;
            arranger.enabled = false;
            RefreshStartLabel();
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
            else
            {
                EnterSetup();
            }
        }

        /// <summary>Reloads the character JSON, simulates a battle with the current lineups and plays it. Returns false when something was invalid; the board is then cleared and the error is shown.</summary>
        public bool StartBattle()
        {
            CancelInvoke(nameof(EnterSetup));
            resultLabel.text = string.Empty;
            var repository = LoadCharacters();

            if (!repository.IsValid)
            {
                return Fail(string.Join("\n", repository.Errors));
            }

            PrepareLineups(repository);
            Debug.Log($"Player: {string.Join(", ", playerLineup)} vs Enemy: {string.Join(", ", enemyLineup)}");
            var script = BattleSimulator.Run(repository, playerLineup, enemyLineup, maxTeamSize);

            if (script.HasError)
            {
                return Fail(script.Error);
            }

            errorLabel.text = string.Empty;
            arranger.enabled = false;
            battleRunning = true;
            board.Play(script);
            RefreshPause();
            RefreshStartLabel();
            return true;
        }

        /// <summary>Moves the player's unit at slot from to slot to, shifting the units in between, in the lineup and on the board. Called by the arranger when a drag is dropped.</summary>
        public void MovePlayerUnit(int from, int to)
        {
            var id = playerLineup[from];
            playerLineup.RemoveAt(from);
            playerLineup.Insert(to, id);
            board.ReorderPlayerSetup(from, to);
        }

        /// <summary>Shows both lineups on the board and enables dragging. Returns false when something was invalid; the board is then cleared and the error is shown.</summary>
        private bool EnterSetup()
        {
            var repository = LoadCharacters();

            if (!repository.IsValid)
            {
                return Fail(string.Join("\n", repository.Errors));
            }

            PrepareLineups(repository);

            // The simulation owns the lineup rules, so a dry run reports bad ids or sizes now rather than at Start. It uses its own Random, so the lineup rolls are unaffected.
            var check = BattleSimulator.Run(repository, playerLineup, enemyLineup, maxTeamSize);

            if (check.HasError)
            {
                return Fail(check.Error);
            }

            errorLabel.text = string.Empty;
            battleRunning = false;
            board.ShowSetup(check);
            arranger.enabled = true;
            RefreshPause();
            RefreshStartLabel();
            return true;
        }

        /// <summary>Builds both lineups once: the inspector list, or a random team when the list is empty. Later calls keep the arranged order.</summary>
        private void PrepareLineups(CharacterRepository repository)
        {
            playerLineup ??= playerTeam.Count > 0 ? new List<string>(playerTeam) : RandomLineup(repository);
            enemyLineup ??= enemyTeam.Count > 0 ? new List<string>(enemyTeam) : RandomLineup(repository);
        }

        /// <summary>A full team of characters picked at random from every loaded character; the same character may appear more than once.</summary>
        private List<string> RandomLineup(CharacterRepository repository)
        {
            var lineup = new List<string>(maxTeamSize);

            if (repository.Ids.Count == 0)
            {
                return lineup;
            }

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
            arranger.enabled = false;
            battleRunning = false;
            board.Stop();
            RefreshPause();
            RefreshStartLabel();
            return false;
        }

        private void OnStartClicked()
        {
            StartBattle();
        }

        private void OnPauseClicked()
        {
            board.SetPaused(!board.IsPaused);
            RefreshPause();
        }

        private void RefreshPause()
        {
            pauseButton.interactable = battleRunning;
            pauseLabel.text = board.IsPaused ? "Resume" : "Pause";
        }

        private void RefreshStartLabel()
        {
            startLabel.text = battleRunning ? "Restart" : "Start";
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

            Invoke(nameof(EnterSetup), setupReturnDelay);
        }

        private void RefreshSpeedLabel()
        {
            speedLabel.text = $"Speed: {board.StepsPerSecond:0.0} steps/s";
        }
    }
}
