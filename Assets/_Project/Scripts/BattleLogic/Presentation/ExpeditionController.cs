using System.Collections.Generic;
using System.IO;
using DesertFighters.Data;
using DesertFighters.Simulation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DesertFighters.Presentation
{
    /// <summary>The run manager: owns the expedition and the map run, and their two saves, and is the only class that connects the map to the battle.</summary>
    public sealed class ExpeditionController : MonoBehaviour
    {
        private const string CHARACTERS_FILE_NAME = "Characters.json";
        public const string PROGRESS_FILE_NAME = "MapProgress.json";

        [Header("Starting characters")]
        [Tooltip("Character JSON files from Resources/Data/Characters. All of them are owned at the start; as many as the player has slots are drawn at random into the lineup, the rest go on the bench.")]
        [SerializeField] private List<TextAsset> startingCharacters = new List<TextAsset>();

        [Header("Map")]
        [SerializeField] private TextAsset mapFile;

        [Header("Debug")]
        [Tooltip("Skip the map: battles loop against a random enemy team, rolled again at every setup.")]
        [SerializeField] private bool skipMap;

        [Header("References")]
        [SerializeField] private BattleController battleController;
        [SerializeField] private MapController mapController;
        [SerializeField] private ExpeditionPopupsController popups;

        private readonly System.Random random = new System.Random();

        private Expedition expedition;
        private MapDefinition map;
        private MapRun run;
        private MapNodeDefinition targetNode;

        private SavedCharactersAccessor charactersAccessor;
        private MapRunAccessor progressAccessor;

        private void Awake()
        {
            charactersAccessor = new SavedCharactersAccessor(Path.Combine(Application.persistentDataPath, CHARACTERS_FILE_NAME));
            progressAccessor = new MapRunAccessor(Path.Combine(Application.persistentDataPath, PROGRESS_FILE_NAME));
        }

        private void OnEnable()
        {
            popups.RestartClicked += Restart;
            popups.ContinueClicked += ReturnToMap;
            mapController.NodeClicked += OnNodeClicked;
            battleController.BattleFinished += OnBattleFinished;
            battleController.ContinueClicked += ReturnToMap;
        }

        private void OnDisable()
        {
            popups.RestartClicked -= Restart;
            popups.ContinueClicked -= ReturnToMap;
            mapController.NodeClicked -= OnNodeClicked;
            battleController.BattleFinished -= OnBattleFinished;
            battleController.ContinueClicked -= ReturnToMap;
        }

        private void Start()
        {
            battleController.Initialize();
            popups.Hide();

            if (skipMap)
            {
                mapController.Hide();

                if (CreateExpedition())
                {
                    battleController.EnterSetup(expedition, new List<MapEnemyDefinition>());
                }

                return;
            }

            if (!LoadMap())
            {
                return;
            }

            mapController.Build(map);

            var charactersLoaded = TryLoadCharacters();

            if (!charactersLoaded && !CreateExpedition())
            {
                return;
            }

            if (!charactersLoaded || !TryResume())
            {
                run = MapRun.Start(map);
            }

            mapController.Show(run);
        }

        /// <summary>Forgets both saves, so the reloaded scene starts a new run.</summary>
        public void Restart()
        {
            popups.Hide();
            charactersAccessor.Delete();
            progressAccessor.Delete();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private bool LoadMap()
        {
            if (mapFile == null)
            {
                Debug.LogError("ExpeditionController has no map file assigned.");
                return false;
            }

            if (!MapLoader.TryParse(mapFile.name, mapFile.text, out map, out var error))
            {
                Debug.LogError(error);
                return false;
            }

            var errors = new List<string>();
            MapValidator.Validate(map, BattleController.LoadCharacters(), errors);

            foreach (var problem in errors)
            {
                Debug.LogError($"{mapFile.name}: {problem}");
            }

            return errors.Count == 0;
        }

        /// <summary>Saved characters that hold nobody are discarded.</summary>
        private bool TryLoadCharacters()
        {
            if (!charactersAccessor.TryLoad(out var saved))
            {
                return false;
            }

            var restored = Expedition.Restore(saved.Lineup, saved.Bench);

            if (restored.IsOver)
            {
                charactersAccessor.Delete();
                return false;
            }

            expedition = restored;
            return true;
        }

        /// <summary>Only called with characters loaded from the save. Progress that does not fit the map is discarded.</summary>
        private bool TryResume()
        {
            if (!progressAccessor.TryLoad(out var saved))
            {
                return false;
            }

            if (!saved.Matches(map))
            {
                progressAccessor.Delete();
                return false;
            }

            run = saved;
            return true;
        }

        private bool CreateExpedition()
        {
            var ids = new List<string>(startingCharacters.Count);

            for (var i = 0; i < startingCharacters.Count; i++)
            {
                if (startingCharacters[i] == null)
                {
                    Debug.LogError($"Starting characters slot {i} has no character file assigned.");
                    return false;
                }

                ids.Add(startingCharacters[i].name);
            }

            expedition = Expedition.Start(ids, Draw(ids.Count, battleController.PlayerCapacity));
            return true;
        }

        private void OnNodeClicked(MapNodeDefinition node)
        {
            if (node.Type == MapNodeType.Extraction)
            {
                EndRun(RunEnd.Extracted);
                return;
            }

            targetNode = node;
            mapController.Hide();
            battleController.EnterSetup(expedition, node.EnemyLineup);
        }

        /// <summary>The only place a battle changes the expedition and the run. A win shows its popup over the battle; Continue on it is the way back to the map.</summary>
        private void OnBattleFinished(BattleResult result, IReadOnlyList<string> enemyCharacterIds)
        {
            ApplyResult(result, enemyCharacterIds);

            if (skipMap)
            {
                return;
            }

            if (expedition.IsOver)
            {
                charactersAccessor.Delete();
                progressAccessor.Delete();
                popups.ShowRunEnd(RunEnd.Defeated);
                return;
            }

            if (result == BattleResult.PlayerWins)
            {
                run.Clear(targetNode.Id);

                if (targetNode.Type == MapNodeType.Boss)
                {
                    EndRun(RunEnd.BossDefeated);
                    return;
                }

                popups.ShowReward(enemyCharacterIds);
            }

            SaveCharacters();
            progressAccessor.Save(run);
        }

        /// <summary>The HUD Continue after a draw or a loss, and the Continue on the reward popup after a win.</summary>
        private void ReturnToMap()
        {
            popups.Hide();

            if (skipMap)
            {
                battleController.EnterSetup(expedition, new List<MapEnemyDefinition>());
                return;
            }

            battleController.StopBattle();
            mapController.Show(run);
        }

        private void EndRun(RunEnd end)
        {
            SaveCharacters();
            progressAccessor.Delete();
            popups.ShowRunEnd(end);
        }

        private void ApplyResult(BattleResult result, IReadOnlyList<string> enemyCharacterIds)
        {
            if (result == BattleResult.PlayerWins)
            {
                expedition.Win(enemyCharacterIds);
            }
            else if (result == BattleResult.EnemyWins)
            {
                expedition.Lose();
            }
        }

        private void SaveCharacters()
        {
            charactersAccessor.Save(SavedCharacters.From(expedition));
        }

        /// <summary>Distinct random positions, as many as fit in the lineup.</summary>
        private List<int> Draw(int ownedCount, int lineupCapacity)
        {
            var pool = new List<int>(ownedCount);

            for (var i = 0; i < ownedCount; i++)
            {
                pool.Add(i);
            }

            var drawn = new List<int>();

            while (drawn.Count < lineupCapacity && pool.Count > 0)
            {
                var pick = random.Next(pool.Count);
                drawn.Add(pool[pick]);
                pool.RemoveAt(pick);
            }

            return drawn;
        }
    }
}
