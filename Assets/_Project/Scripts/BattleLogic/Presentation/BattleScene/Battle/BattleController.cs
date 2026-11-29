using System;
using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;
using DesertFighters.Simulation;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>Runs one battle at a time: setup, playback and result. Whoever drives it (ExpeditionController) decides what a result means.</summary>
    public sealed class BattleController : MonoBehaviour
    {
        private const string RESOURCES_PATH = "Data/Characters";

        [Header("References")]
        [SerializeField] private BattleBoard board;
        [SerializeField] private LineupDragInput arranger;
        [SerializeField] private BattleHud hud;
        [SerializeField] private LineupChangeApplier changes;
        [SerializeField] private InventorySidebar sidebar;

        /// <summary>Whether the setup can be left (the run manager sets it). It shows the shared Back button in Setup.</summary>
        public bool CanLeave
        {
            get => canLeave;
            set
            {
                canLeave = value;
                RefreshHud();
            }
        }

        public int PlayerCapacity => board.GetAnchorCount(TeamTypeEnum.Player);

        public int EnemyCapacity => board.GetAnchorCount(TeamTypeEnum.Enemy);

        private readonly Lineups lineups = new Lineups();
        private bool initialized;
        private bool canLeave;
        private Expedition expedition;
        private IReadOnlyList<string> enemyIds = new List<string>();
        private IReadOnlyList<MapEnemyDefinition> enemies = new List<MapEnemyDefinition>();
        private BattleState state = BattleState.Setup;

        /// <summary>The characters loaded for the current battle; null until a battle is set up.</summary>
        public CharacterRepository Characters { get; private set; }

        /// <summary>Playback reached the result. The enemy ids are the characters a win gains. The expedition may change during the event.</summary>
        public event Action<BattleResult, IReadOnlyList<string>> BattleFinished;

        /// <summary>The player asked to leave the setup (the shared Back button or the Back key). Nothing has changed.</summary>
        public event Action LeaveClicked;

        public event Action ContinueClicked;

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

        /// <summary>Called once by the run manager before the first EnterSetup.</summary>
        public void Initialize()
        {
            if (initialized)
            {
                throw new InvalidOperationException("BattleController.Initialize was called twice.");
            }

            board.CreateViews();
            initialized = true;
        }

        /// <summary>Shows the setup of a new battle for the expedition's lineup. Each enemy gets its own bonus stats. An empty enemy list rolls a random team.</summary>
        public bool EnterSetup(Expedition currentExpedition, IReadOnlyList<MapEnemyDefinition> enemyLineup)
        {
            RequireInitialized(nameof(EnterSetup));
            expedition = currentExpedition;
            enemies = enemyLineup;
            enemyIds = enemyLineup.Select(enemy => enemy.CharacterId).ToList();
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
            startingUnits.AddRange(BattleSimulator.BuildStartingUnits(TeamTypeEnum.Enemy, lineups.Enemy, repository, lineups.Player.Count, enemies));

            hud.ClearResult();
            hud.ClearError();
            state = BattleState.Setup;
            PushBack();
            board.ShowSetup(startingUnits, repository);
            changes.Begin(lineups, expedition, repository);
            SetSetupInteractive(true);
            RefreshHud();
            return true;
        }

        /// <summary>Reloads the character JSON on every start, so data edits are picked up.</summary>
        public bool StartBattle()
        {
            RequireInitialized(nameof(StartBattle));
            hud.ClearResult();
            var script = Simulate(out var repository);

            if (script == null)
            {
                return false;
            }

            Debug.Log($"Player: {string.Join(", ", lineups.Player)} vs Enemy: {string.Join(", ", lineups.Enemy)}");
            hud.ClearError();
            SetSetupInteractive(false);
            state = BattleState.Running;
            board.Play(script, repository);
            RefreshHud();
            return true;
        }

        public void StopBattle()
        {
            PopBack();
            board.Stop();
            hud.ClearResult();
            SetSetupInteractive(false);
        }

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

            var script = BattleSimulator.Run(repository, lineups.Player, lineups.Enemy, playerCapacity, enemyCapacity, enemies);

            if (script.HasError)
            {
                Fail(script.Error);
                return null;
            }

            return script;
        }

        private CharacterRepository PrepareLineups(out int playerCapacity, out int enemyCapacity)
        {
            playerCapacity = PlayerCapacity;
            enemyCapacity = EnemyCapacity;
            var repository = LoadCharacters();

            if (!repository.IsValid)
            {
                Fail(string.Join("\n", repository.Errors));
                return null;
            }

            Characters = repository;
            var lineupError = lineups.Prepare(expedition, enemyIds, repository, enemyCapacity) ?? board.ValidateLayout();

            if (lineupError != null)
            {
                Fail(lineupError);
                return null;
            }

            return repository;
        }

        /// <summary>Sorted by name so error output is stable.</summary>
        internal static CharacterRepository LoadCharacters()
        {
            var assets = Resources.LoadAll<TextAsset>(RESOURCES_PATH);
            var sources = assets
                .OrderBy(asset => asset.name, StringComparer.Ordinal)
                .Select(asset => ($"{asset.name}.json", asset.text));

            return CharacterLoader.Load(sources);
        }

        private void RequireInitialized(string method)
        {
            if (!initialized)
            {
                throw new InvalidOperationException($"BattleController.{method} was called before Initialize.");
            }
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

        private void PushBack()
        {
            BackNavigation.Push(OnBack);
            RefreshHud();
        }

        private void PopBack()
        {
            BackNavigation.Pop(OnBack);
        }

        /// <summary>Back leaves the setup, does nothing while the battle runs, and continues once it has ended (the HUD Continue). The shared Back button shows in Setup only.</summary>
        private void OnBack()
        {
            switch (state)
            {
                case BattleState.Setup:
                    if (canLeave)
                    {
                        LeaveClicked?.Invoke();
                    }

                    break;
                case BattleState.Ended:
                    OnStartClicked();
                    break;
            }
        }

        private void OnStartClicked()
        {
            if (state == BattleState.Ended)
            {
                hud.ClearResult();
                ContinueClicked?.Invoke();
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

        private void OnBattleEnded(BattleResult result)
        {
            hud.ShowResult(result);
            state = BattleState.Ended;
            BattleFinished?.Invoke(result, lineups.Enemy);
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
            hud.ShowState(state, board.IsPaused, expedition == null || !expedition.IsOver);
            BackNavigation.SetShowButton(OnBack, canLeave && state == BattleState.Setup);
        }
    }
}
