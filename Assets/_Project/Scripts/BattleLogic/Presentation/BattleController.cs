using System;
using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;
using DesertFighters.Simulation;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>Holds the battle setup edited in the inspector, shows the lineups for arranging (setup), asks the simulation for a battle script when Start is pressed and hands it to the board, and reacts to the HUD's start, pause and speed events. After a battle it returns to setup with the same order. The scene itself (board, HUD) is built in the editor, not by this component.</summary>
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

        /// <summary>Reloads the character JSON, simulates a battle with the current lineups and plays it. Returns false when something was invalid; the board is then cleared and the error is shown.</summary>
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

        /// <summary>Moves the player's unit at slot from to slot to, shifting the units in between, in the lineup and on the board. Called by the arranger when a drag is dropped.</summary>
        public void MovePlayerUnit(int from, int to)
        {
            lineups.MovePlayerUnit(from, to);
            board.ReorderPlayerSetup(from, to);
        }

        /// <summary>Shows both lineups on the board and enables dragging. Returns false when something was invalid; the board is then cleared and the error is shown.</summary>
        private bool EnterSetup()
        {
            // The simulation owns the lineup rules, so the dry run behind the setup view reports bad ids or sizes now rather than at Start.
            var script = Simulate();

            if (script == null)
            {
                return false;
            }

            hud.ClearError();
            state = BattleState.Setup;
            board.ShowSetup(script);
            arranger.enabled = true;
            RefreshHud();
            return true;
        }

        /// <summary>The one path to a battle script: loads the characters, prepares the lineups and runs the simulation. Returns null after showing the error when any step fails.</summary>
        private BattleScript Simulate()
        {
            var repository = LoadCharacters();

            if (!repository.IsValid)
            {
                Fail(string.Join("\n", repository.Errors));
                return null;
            }

            var playerCapacity = board.GetAnchorCount(TeamTypeEnum.Player);
            var enemyCapacity = board.GetAnchorCount(TeamTypeEnum.Enemy);
            var lineupError = lineups.Prepare(playerTeam, enemyTeam, repository, playerCapacity, enemyCapacity);

            if (lineupError != null)
            {
                Fail(lineupError);
                return null;
            }

            var layoutError = board.ValidateLayout();

            if (layoutError != null)
            {
                Fail(layoutError);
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

        /// <summary>Reads every character JSON in Resources, sorted by name so error output is stable.</summary>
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
