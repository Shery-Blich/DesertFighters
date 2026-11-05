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

        [Header("Enemy lineup (front of the queue first)")]
        [Tooltip("Character JSON files from Resources/Data/Characters. An empty list means a random team (as many characters as the team has anchors on the board), rolled again at every setup.")]
        [SerializeField] private List<TextAsset> enemyTeam = new List<TextAsset>();

        [Header("Start")]
        [Tooltip("Skip setup and start the battle immediately.")]
        [SerializeField] private bool playOnStart;

        [Header("References")]
        [SerializeField] private BattleBoard board;
        [SerializeField] private LineupArranger arranger;
        [SerializeField] private BattleHud hud;
        [SerializeField] private ExpeditionController expeditionController;
        [SerializeField] private SetupChanges changes;
        [SerializeField] private InventorySidebar sidebar;

        private readonly Lineups lineups = new Lineups();
        private List<string> enemySnapshot = new List<string>();
        private bool expeditionOver;
        private BattleState state = BattleState.Setup;

        private void Awake()
        {
            board.StepsPerSecond = hud.StepsPerSecond;
            hud.ClearResult();
            hud.ClearError();
            SetSetupInteractive(false);
            RefreshHud();
        }

        private void OnEnable()
        {
            changes.Changed += OnSetupChanged;
            hud.StartClicked += OnStartClicked;
            hud.PauseClicked += OnPauseClicked;
            hud.SpeedChanged += OnSpeedChanged;
            board.BattleEnded += OnBattleEnded;
        }

        private void OnDisable()
        {
            changes.Changed -= OnSetupChanged;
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
            var script = Simulate(out var repository);

            if (script == null)
            {
                return false;
            }

            Debug.Log($"Player: {string.Join(", ", lineups.Player)} vs Enemy: {string.Join(", ", lineups.Enemy)}");
            hud.ClearError();
            SetSetupInteractive(false);
            enemySnapshot = lineups.Enemy.ToList();
            state = BattleState.Running;
            board.Play(script, repository);
            RefreshHud();
            return true;
        }

        private bool EnterSetup()
        {
            lineups.Reset();
            var repository = PrepareLineups(out var playerCapacity, out var enemyCapacity);

            if (repository == null)
            {
                return false;
            }

            // An empty player lineup is fine in setup: Start reports it when clicked.
            var error = (lineups.PlayerEntries.Count == 0 ? null : BattleSimulator.ValidateLineup(TeamTypeEnum.Player, lineups.Player, repository, playerCapacity))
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
            changes.Begin(lineups, expeditionController.Expedition, repository);
            SetSetupInteractive(true);
            RefreshHud();
            return true;
        }

        /// <summary>repository is the character set the script was run with, or null when it failed.</summary>
        private BattleScript Simulate(out CharacterRepository repository)
        {
            repository = PrepareLineups(out var playerCapacity, out var enemyCapacity);

            if (repository == null)
            {
                return null;
            }

            if (lineups.PlayerEntries.Count == 0)
            {
                hud.ShowError(BattleSimulator.ValidateLineup(TeamTypeEnum.Player, lineups.Player, repository, playerCapacity));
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

            var lineupError = expeditionController.StartExpedition(playerCapacity)
                ?? lineups.Prepare(expeditionController.Expedition, enemyTeam, repository, enemyCapacity)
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
            SetSetupInteractive(false);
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
        }

        /// <summary>The only place a battle changes the expedition: playback has reached the result.</summary>
        private void OnBattleEnded(BattleResult result)
        {
            expeditionOver = expeditionController.ApplyResult(result, enemySnapshot);
            hud.ShowResult(result);
            hud.ShowExpeditionOver(expeditionOver);
            state = BattleState.Ended;
            RefreshHud();
        }

        private void OnSetupChanged()
        {
            hud.ClearError();
        }

        private void SetSetupInteractive(bool interactive)
        {
            arranger.enabled = interactive;
            sidebar.SetAvailable(interactive);
        }

        private void RefreshHud()
        {
            hud.ShowState(state, board.IsPaused, !expeditionOver);
        }
    }
}
