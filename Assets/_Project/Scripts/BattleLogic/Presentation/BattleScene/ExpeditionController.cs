using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using DesertFighters.Audio;
using DesertFighters.Data;
using DesertFighters.Simulation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DesertFighters.Presentation
{
    /// <summary>The run manager: starts the run on the map the party is on at once (only in the Editor, with browsing on, are the maps browsed and Go pressed), owns the expedition and the map run and their saves, and is the only class that connects the map to the battle.</summary>
    public sealed class ExpeditionController : MonoBehaviour
    {
        private const string MAIN_MENU_SCENE = "MainMenu";

        [Header("Starting characters")]
        [Tooltip("Debug crew, used only by skipMap and by playing GameplayScene directly in the Editor with no party. The files are owned, as many as the lineup holds are drawn at random into it and the rest go on the bench. A normal run uses the party selected on the inventory screen.")]
        [SerializeField] private List<TextAsset> startingCharacters = new List<TextAsset>();

        [Header("Maps")]
        [Tooltip("Map JSON files in progression order: the party moves to the next one after each boss win and starts over after the last.")]
        [SerializeField] private List<TextAsset> maps = new List<TextAsset>();
        [Tooltip("Editor only, used only when Allow Map Browsing is on: browse opens on this map instead of the one the party is on (the Map Editor Play sets it). It is added to the browse list when it is not in Maps.")]
        [SerializeField] private TextAsset startMap;

        [Header("Debug")]
        [Tooltip("Skip the map: battles loop against a random enemy team, rolled again at every setup.")]
        [SerializeField] private bool skipMap;
        [Tooltip("Editor only, ignored in builds: show the Previous/Next arrows and use Start Map. Turn off to see the build flow, where the run starts at once on the map the party is on.")]
        [SerializeField] private bool allowMapBrowsing = true;

        [Header("Leave message")]
        [TextArea]
        [SerializeField] private string leaveMessage = "Leaving the map will make you lose your progress and the characters you earned. Are you sure?";
        [SerializeField] private string leaveYesLabel = "Leave";
        [SerializeField] private string leaveNoLabel = "Stay";

        [Header("References")]
        [SerializeField] private BattleController battleController;
        [SerializeField] private MapController mapController;
        [SerializeField] private MapSelectionBar selectionBar;
        [SerializeField] private ExpeditionPopupsController popups;
        [SerializeField] private ConfirmPopup confirmPopup;

        private readonly System.Random random = new System.Random();
        private readonly List<MapDefinition> browseMaps = new List<MapDefinition>();

        private ExpeditionPhase phase;
        private int mapIndex;
        private MapDefinition map;
        private MapRun run;
        private MapNodeDefinition targetNode;
        private bool loading;
        private RunSaves saves;

        private bool CanBrowseMaps
        {
            get
            {
#if UNITY_EDITOR
                return allowMapBrowsing;
#else
                return false;
#endif
            }
        }

        private void Awake()
        {
            saves = new RunSaves(SaveFolder.GetSaveFolder());
        }

        private void OnEnable()
        {
            popups.MainMenuClicked += LoadMainMenu;
            popups.RewardPicked += OnRewardPicked;
            mapController.NodeClicked += OnNodeClicked;
            selectionBar.PreviousClicked += OnPreviousClicked;
            selectionBar.NextClicked += OnNextClicked;
            selectionBar.GoClicked += OnGoClicked;
            battleController.BattleFinished += OnBattleFinished;
            battleController.ContinueClicked += ReturnToMap;
            battleController.LeaveClicked += ReturnToMap;
        }

        private void OnDisable()
        {
            popups.MainMenuClicked -= LoadMainMenu;
            popups.RewardPicked -= OnRewardPicked;
            mapController.NodeClicked -= OnNodeClicked;
            selectionBar.PreviousClicked -= OnPreviousClicked;
            selectionBar.NextClicked -= OnNextClicked;
            selectionBar.GoClicked -= OnGoClicked;
            battleController.BattleFinished -= OnBattleFinished;
            battleController.ContinueClicked -= ReturnToMap;
            battleController.LeaveClicked -= ReturnToMap;
        }

        private void Start()
        {
            battleController.Initialize();
            battleController.CanLeave = !skipMap;
            popups.Hide();
            selectionBar.Hide();
            SoundManager.TryPlayMusic(MusicTrack.Expedition);

            if (skipMap)
            {
                mapController.Hide();

                if (TryDraw(out var drawn))
                {
                    saves.Expedition = drawn;
                    battleController.EnterSetup(drawn, new List<MapEnemyDefinition>());
                }

                return;
            }

            BackNavigation.Push(OnBack, true);
            LoadMaps();
            mapController.Build(browseMaps);
            browseMaps.RemoveAll(definition => !mapController.IsBuilt(definition));

            saves.LoadParty();

            if (saves.TryResume(browseMaps, out map, out run))
            {
                EnterRun();
            }
            else if (CanBrowseMaps)
            {
                EnterBrowse();
            }
            else
            {
                StartProgressionRun();
            }
        }

        private void LoadMaps()
        {
            var sources = new List<TextAsset>(maps);

            if (CanBrowseMaps && startMap != null && !sources.Contains(startMap))
            {
                sources.Add(startMap);
            }

            var characters = CharacterLibrary.LoadAllCharacters();

            for (var i = 0; i < sources.Count; i++)
            {
                var source = sources[i];

                if (source == null)
                {
                    Debug.LogError($"ExpeditionController maps slot {i} has no map file assigned.");
                    continue;
                }

                if (!MapLoader.TryParse(source.name, source.text, out var definition, out var error))
                {
                    Debug.LogError(error);
                    continue;
                }

                var errors = new List<string>();
                MapValidator.Validate(definition, characters, errors);

                foreach (var problem in errors)
                {
                    Debug.LogError($"{source.name}: {problem}");
                }

                if (errors.Count == 0)
                {
                    browseMaps.Add(definition);
                }
            }
        }

        private void EnterBrowse()
        {
            phase = ExpeditionPhase.Browse;
            mapIndex = 0;

            if (browseMaps.Count == 0)
            {
                Debug.LogError("ExpeditionController has no valid map to browse.");
                selectionBar.ShowBrowse("No valid map", false);
                selectionBar.SetArrows(false, false);
                return;
            }

            mapIndex = saves.GetProgressionMapIndex(browseMaps.Count);

            if (CanBrowseMaps && startMap != null)
            {
                mapIndex = Mathf.Max(0, browseMaps.FindIndex(definition => definition.Id == startMap.name));
            }

            ShowBrowseMap();
        }

        private void ShowBrowseMap()
        {
            map = browseMaps[mapIndex];
            mapController.ShowPreview(map);
            selectionBar.ShowBrowse(map.DisplayName, true);

            selectionBar.SetArrows(CanBrowseMaps && mapIndex > 0, CanBrowseMaps && mapIndex < browseMaps.Count - 1);
        }

        private void EnterRun()
        {
            phase = ExpeditionPhase.Run;
            mapController.Show(map, run);
            selectionBar.Hide();
        }

        private void OnPreviousClicked()
        {
            if (!CanBrowseMaps || phase != ExpeditionPhase.Browse || mapIndex <= 0)
            {
                return;
            }

            mapIndex--;
            ShowBrowseMap();
        }

        private void OnNextClicked()
        {
            if (!CanBrowseMaps || phase != ExpeditionPhase.Browse || mapIndex >= browseMaps.Count - 1)
            {
                return;
            }

            mapIndex++;
            ShowBrowseMap();
        }

        private void OnGoClicked()
        {
            if (phase != ExpeditionPhase.Browse || loading || browseMaps.Count == 0)
            {
                return;
            }

            TryStartRun();
        }

        /// <summary>Commits the run on the current map: forms the expedition from the saved slot selection, then writes the expedition and map saves. Only a direct Editor play with no party first takes the drawn debug crew as the party. Returns false, with the error logged, when no run can start.</summary>
        private bool TryStartRun()
        {
            if (saves.NeedsDefaultCrew(DateTime.UtcNow, TimeSpan.Zero))
            {
                if (!Application.isEditor)
                {
                    Debug.LogError("ExpeditionController has no party to begin a run with.");
                    return false;
                }

                if (!TryGiveRandomDefaultCrew())
                {
                    return false;
                }
            }

            saves.StartExpedition();
            run = MapRun.Start(map);
            saves.SaveRun(run);
            EnterRun();
            return true;
        }

        private void StartProgressionRun()
        {
            if (browseMaps.Count == 0)
            {
                phase = ExpeditionPhase.Browse;
                Debug.LogError("ExpeditionController has no valid map to start.");
                selectionBar.ShowBrowse("No valid map", false);
                selectionBar.SetArrows(false, false);
                return;
            }

            map = browseMaps[saves.GetProgressionMapIndex(browseMaps.Count)];

            if (!TryStartRun())
            {
                LoadMainMenu();
            }
        }

        private bool TryGiveRandomDefaultCrew()
        {
            if (!TryDraw(out var drawn))
            {
                return false;
            }

            saves.GiveDefaultCrew(drawn.Lineup.Concat(drawn.Roster.Bench).Select(unit => unit.CharacterId));
            return true;
        }

        private bool TryDraw(out Expedition drawn)
        {
            drawn = null;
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

            drawn = Expedition.Start(ids, Draw(ids.Count, battleController.PlayerCapacity));
            return true;
        }

        /// <summary>Back on the scene's root screen (key or the shared button): to the main menu in browse, the Leave confirm in a run.</summary>
        private void OnBack()
        {
            if (phase == ExpeditionPhase.Browse)
            {
                LoadMainMenu();
            }
            else
            {
                LeaveAsync().Forget();
            }
        }

        private async UniTaskVoid LeaveAsync()
        {
            if (loading || !await confirmPopup.AskAsync(leaveMessage, leaveYesLabel, leaveNoLabel))
            {
                return;
            }

            saves.FinishExpedition(RunEnd.Left, DateTime.UtcNow);
            LoadMainMenu();
        }

        private void LoadMainMenu()
        {
            if (loading)
            {
                return;
            }

            loading = true;
            BackNavigation.Block();
            SceneManager.LoadScene(MAIN_MENU_SCENE);
        }

        private void OnNodeClicked(MapNodeDefinition node)
        {
            if (phase != ExpeditionPhase.Run)
            {
                return;
            }

            if (node.Type == MapNodeType.Extraction)
            {
                SoundManager.TryPlaySfx(SfxCue.Extracted);
                EndRun(RunEnd.Extracted);
                return;
            }

            targetNode = node;
            mapController.Hide();
            battleController.EnterSetup(saves.Expedition, node.EnemyLineup);

            if (node.Type == MapNodeType.Boss)
            {
                SoundManager.TryPlayMusic(MusicTrack.Boss);
            }
        }

        /// <summary>A win only shows the pick popup over the battle; the expedition and run change in OnRewardPicked. Draws and losses apply here.</summary>
        private void OnBattleFinished(BattleResult result, IReadOnlyList<string> enemyCharacterIds)
        {
            if (result == BattleResult.PlayerWins)
            {
                popups.ShowReward(enemyCharacterIds, battleController.Characters);
                return;
            }

            if (result == BattleResult.EnemyWins)
            {
                saves.Expedition.Lose();
            }

            if (skipMap)
            {
                return;
            }

            if (saves.Expedition.IsOver)
            {
                EndRun(RunEnd.Defeated);
                return;
            }

            saves.SaveRun(run);
        }

        /// <summary>The player's one recruit: applies the win, clears the node, saves, then ends the run on a boss or returns to the map.</summary>
        private void OnRewardPicked(string characterId)
        {
            saves.Expedition.Win(new[] { characterId });
            popups.Hide();

            if (skipMap)
            {
                ReturnToMap();
                return;
            }

            run.Clear(targetNode.Id);
            saves.SaveRun(run);

            if (targetNode.Type == MapNodeType.Boss)
            {
                EndRun(RunEnd.BossDefeated);
                return;
            }

            ReturnToMap();
        }

        /// <summary>The HUD Continue after a draw or a loss, the picked recruit after a win, and the setup Back.</summary>
        private void ReturnToMap()
        {
            popups.Hide();

            if (skipMap)
            {
                battleController.EnterSetup(saves.Expedition, new List<MapEnemyDefinition>());
                return;
            }

            battleController.StopBattle();
            mapController.Show(map, run);
            SoundManager.TryPlayMusic(MusicTrack.Expedition);
        }

        private void EndRun(RunEnd end)
        {
            saves.FinishExpedition(end, DateTime.UtcNow);
            popups.ShowRunEnd(end);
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
