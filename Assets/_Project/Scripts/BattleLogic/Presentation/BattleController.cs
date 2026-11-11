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
        [SerializeField] private LineupArranger arranger;
        [SerializeField] private BattleHud hud;
        [SerializeField] private SetupChanges changes;
        [SerializeField] private InventorySidebar sidebar;

        public int PlayerCapacity => board.GetAnchorCount(TeamTypeEnum.Player);

        public int EnemyCapacity => board.GetAnchorCount(TeamTypeEnum.Enemy);

        public bool IsInitialized { get; private set; }

        private readonly Lineups lineups = new Lineups();
        private List<string> enemySnapshot = new List<string>();
        private Expedition expedition;
        private IReadOnlyList<string> enemyIds = new List<string>();
        private int enemyBonusHp;
        private int enemyBonusAtk;
        private BattleState state = BattleState.Setup;

        /// <summary>Playback reached the result. The enemy ids are the characters a win gains. The expedition may change during the event.</summary>
        public event Action<BattleResult, IReadOnlyList<string>> BattleFinished;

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
            if (IsInitialized)
            {
                throw new InvalidOperationException("BattleController.Initialize was called twice.");
            }

            board.CreateViews();
            IsInitialized = true;
        }

        /// <summary>Shows the setup of a new battle for the expedition's lineup. Enemy units get the bonus stats. An empty enemy list rolls a random team.</summary>
        public bool EnterSetup(Expedition currentExpedition, IReadOnlyList<string> enemyLineup, int bonusHp, int bonusAtk)
        {
            RequireInitialized(nameof(EnterSetup));
            expedition = currentExpedition;
            enemyIds = enemyLineup;
            enemyBonusHp = bonusHp;
            enemyBonusAtk = bonusAtk;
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
            startingUnits.AddRange(BattleSimulator.BuildStartingUnits(TeamTypeEnum.Enemy, lineups.Enemy, repository, lineups.Player.Count, enemyBonusHp, enemyBonusAtk));

            hud.ClearResult();
            hud.ClearError();
            hud.ShowExpeditionOver(false);
            state = BattleState.Setup;
            board.ShowSetup(startingUnits);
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
            var script = Simulate();

            if (script == null)
            {
                return false;
            }

            Debug.Log($"Player: {string.Join(", ", lineups.Player)} vs Enemy: {string.Join(", ", lineups.Enemy)}");
            hud.ClearError();
            SetSetupInteractive(false);
            enemySnapshot = lineups.Enemy.ToList();
            state = BattleState.Running;
            board.Play(script);
            RefreshHud();
            return true;
        }

        public void StopBattle()
        {
            board.Stop();
            hud.ClearResult();
            SetSetupInteractive(false);
        }

        private BattleScript Simulate()
        {
            var repository = PrepareLineups(out var playerCapacity, out var enemyCapacity);

            if (repository == null)
            {
                return null;
            }

            if (lineups.PlayerEntries.Count == 0)
            {
                hud.ShowError(BattleSimulator.ValidateLineup(TeamTypeEnum.Player, lineups.Player, repository, playerCapacity));
                return null;
            }

            var script = BattleSimulator.Run(repository, lineups.Player, lineups.Enemy, playerCapacity, enemyCapacity, enemyBonusHp, enemyBonusAtk);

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
            if (!IsInitialized)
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
            BattleFinished?.Invoke(result, enemySnapshot);
            hud.ShowExpeditionOver(expedition.IsOver);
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
        }
    }
}
