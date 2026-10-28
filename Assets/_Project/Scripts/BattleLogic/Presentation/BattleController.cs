using System;
using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;
using DesertFighters.Simulation;
using UnityEngine;

namespace DesertFighters.Presentation
{
    public sealed class BattleController : MonoBehaviour
    {
        private const string RESOURCES_PATH = "Data/Characters";

        [Header("Lineups (front of the queue first)")]
        [Tooltip("Character JSON files from Resources/Data/Characters. An empty list means a random team, rolled once at startup (as many characters as the team has anchors on the board).")]
        [SerializeField] private List<TextAsset> playerTeam = new List<TextAsset>();
        [SerializeField] private List<TextAsset> enemyTeam = new List<TextAsset>();

        [Header("Start")]
        [Tooltip("Skip setup and start the battle immediately.")]
        [SerializeField] private bool playOnStart;

        [Header("References")]
        [SerializeField] private BattleBoard board;
        [SerializeField] private LineupArranger arranger;
        [SerializeField] private BattleHud hud;

        private readonly Lineups lineups = new Lineups();
        private BattleState state = BattleState.Setup;

        private void Awake()
        {
            hud.SetSpeedRange(BattleBoard.MIN_STEPS_PER_SECOND, BattleBoard.MAX_STEPS_PER_SECOND, board.StepsPerSecond);
            hud.ClearResult();
            hud.ClearError();
            arranger.enabled = false;
            RefreshHud();
        }

        private void OnEnable()
        {
            hud.StartClicked += OnStartClicked;
            hud.PauseClicked += OnPauseClicked;
            hud.SpeedChanged += OnSpeedChanged;
            board.BattleEnded += OnBattleEnded;
        }

        private void OnDisable()
        {
            hud.StartClicked -= OnStartClicked;
            hud.PauseClicked -= OnPauseClicked;
            hud.SpeedChanged -= OnSpeedChanged;
            board.BattleEnded -= OnBattleEnded;
        }

        private void Start()
        {
            board.CreateViews();

            if (playOnStart)
            {
                StartBattle();
            }
            else
            {
                EnterSetup();
            }
        }

        /// <summary>Reloads the character JSON on every start, so data edits are picked up.</summary>
        public bool StartBattle()
        {
            hud.ClearResult();
            var script = Simulate();

            if (script == null)
            {
                return false;
            }

            Debug.Log($"Player: {string.Join(", ", lineups.Player)} vs Enemy: {string.Join(", ", lineups.Enemy)}");
            hud.ClearError();
            arranger.enabled = false;
            state = BattleState.Running;
            board.Play(script);
            RefreshHud();
            return true;
        }

        public void MovePlayerUnit(int from, int to)
        {
            lineups.MovePlayerUnit(from, to);
            board.ReorderPlayerSetup(from, to);
        }

        private bool EnterSetup()
        {
            var repository = PrepareLineups(out var playerCapacity, out var enemyCapacity);

            if (repository == null)
            {
                return false;
            }

            var error = BattleSimulator.ValidateLineup(TeamTypeEnum.Player, lineups.Player, repository, playerCapacity)
                ?? BattleSimulator.ValidateLineup(TeamTypeEnum.Enemy, lineups.Enemy, repository, enemyCapacity);

            if (error != null)
            {
                Fail(error);
                return false;
            }

            var startingUnits = BattleSimulator.BuildStartingUnits(TeamTypeEnum.Player, lineups.Player, repository, 0);
            startingUnits.AddRange(BattleSimulator.BuildStartingUnits(TeamTypeEnum.Enemy, lineups.Enemy, repository, lineups.Player.Count));

            hud.ClearError();
            state = BattleState.Setup;
            board.ShowSetup(startingUnits);
            arranger.enabled = true;
            RefreshHud();
            return true;
        }

        private BattleScript Simulate()
        {
            var repository = PrepareLineups(out var playerCapacity, out var enemyCapacity);

            if (repository == null)
            {
                return null;
            }

            var script = BattleSimulator.Run(repository, lineups.Player, lineups.Enemy, playerCapacity, enemyCapacity);

            if (script.HasError)
            {
                Fail(script.Error);
                return null;
            }

            return script;
        }

        private CharacterRepository PrepareLineups(out int playerCapacity, out int enemyCapacity)
        {
            playerCapacity = board.GetAnchorCount(TeamTypeEnum.Player);
            enemyCapacity = board.GetAnchorCount(TeamTypeEnum.Enemy);
            var repository = LoadCharacters();

            if (!repository.IsValid)
            {
                Fail(string.Join("\n", repository.Errors));
                return null;
            }

            var lineupError = lineups.Prepare(playerTeam, enemyTeam, repository, playerCapacity, enemyCapacity)
                ?? board.ValidateLayout();

            if (lineupError != null)
            {
                Fail(lineupError);
                return null;
            }

            return repository;
        }

        /// <summary>Sorted by name so error output is stable.</summary>
        private static CharacterRepository LoadCharacters()
        {
            var assets = Resources.LoadAll<TextAsset>(RESOURCES_PATH);
            var sources = assets
                .OrderBy(asset => asset.name, StringComparer.Ordinal)
                .Select(asset => ($"{asset.name}.json", asset.text));

            return CharacterLoader.Load(sources);
        }

        private void Fail(string error)
        {
            hud.ShowError(error);
            Debug.LogError(error);
            arranger.enabled = false;
            state = BattleState.Setup;
            board.Stop();
            RefreshHud();
        }

        private void OnStartClicked()
        {
            if (state == BattleState.Ended)
            {
                hud.ClearResult();
                EnterSetup();
            }
            else
            {
                StartBattle();
            }
        }

        private void OnPauseClicked()
        {
            board.SetPaused(!board.IsPaused);
            RefreshHud();
        }

        private void OnSpeedChanged(float value)
        {
            board.StepsPerSecond = value;
            hud.ShowSpeed(board.StepsPerSecond);
        }

        private void OnBattleEnded(BattleResult result)
        {
            hud.ShowResult(result);
            state = BattleState.Ended;
            RefreshHud();
        }

        private void RefreshHud()
        {
            hud.ShowState(state, board.IsPaused);
        }
    }
}
