using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using DesertFighters.Data;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>The main menu: Go, Inventory, Settings and the menu music. Go resumes a run in progress or opens the inventory to pick the crew. It gives the default crew to a new player and, after the lockout, to one who lost everything. The saves are RunSaves; the gameplay scene decides between resuming and browsing.</summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        private const string GAMEPLAY_SCENE = "GameplayScene";
        private const int LOCKOUT_REFRESH_MILLISECONDS = 250;

        [Header("References")]
        [SerializeField] private Button goButton;
        [SerializeField] private TMP_Text goLabel;
        [SerializeField] private Button inventoryButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private SettingsPanel settingsPanel;
        [SerializeField] private InventoryScreen inventoryScreen;
        [SerializeField] private ConfirmPopup confirmPopup;

        [Header("Default crew")]
        [Tooltip("Character JSON files from Resources/Data/Characters. A new player, or one who lost everything and waited out the lockout, gets these. When empty, the random count below is picked from all character files.")]
        [SerializeField] private List<TextAsset> defaultCrew = new List<TextAsset>();
        [Tooltip("How many characters are picked at random when the default crew list is empty.")]
        [SerializeField, Min(1)] private int randomCrewCount = 4;
        [Tooltip("Real minutes before the default crew comes back after a run end left the player with nobody. The device clock is trusted.")]
        [SerializeField, Min(0f)] private float lockoutMinutes = 5f;

        [Header("Quit message")]
        [SerializeField] private string quitMessage = "Quit the game?";
        [SerializeField] private string quitYesLabel = "Quit";
        [SerializeField] private string quitNoLabel = "Cancel";

        private readonly System.Random random = new System.Random();
        private RunSaves saves;
        private CharacterRepository characters;
        private string goLabelText;
        private bool loading;

        private TimeSpan Lockout => TimeSpan.FromMinutes(lockoutMinutes);

        private void Awake()
        {
            saves = new RunSaves(Application.persistentDataPath);
            goLabelText = goLabel.text;
        }

        private void OnEnable()
        {
            goButton.onClick.AddListener(OnGoClicked);
            inventoryButton.onClick.AddListener(OnInventoryClicked);
            settingsButton.onClick.AddListener(OnSettingsClicked);
            inventoryScreen.GoClicked += OnInventoryGo;
        }

        private void OnDisable()
        {
            goButton.onClick.RemoveListener(OnGoClicked);
            inventoryButton.onClick.RemoveListener(OnInventoryClicked);
            settingsButton.onClick.RemoveListener(OnSettingsClicked);
            inventoryScreen.GoClicked -= OnInventoryGo;
        }

        private void Start()
        {
            SoundManager.TryPlayMusic(MusicTrack.Menu);
            BackNavigation.Push(OnBack);
            characters = CharacterLibrary.Load();
            saves.LoadParty();

            if (saves.NeedsCrew(DateTime.UtcNow, Lockout))
            {
                GiveDefaultCrew();
            }

            if (saves.Party != null && saves.Party.IsLockedOut(DateTime.UtcNow, Lockout))
            {
                RunLockoutAsync().Forget();
            }
        }

        /// <summary>The Go button shows the time left. At zero the crew is given, the label comes back and Go turns on.</summary>
        private async UniTaskVoid RunLockoutAsync()
        {
            var token = this.GetCancellationTokenOnDestroy();
            goButton.interactable = false;

            while (saves.Party.IsLockedOut(DateTime.UtcNow, Lockout))
            {
                var remaining = saves.Party.LockoutRemaining(DateTime.UtcNow, Lockout);
                goLabel.text = $"{(int)remaining.TotalMinutes}:{remaining.Seconds:00}";
                await UniTask.Delay(LOCKOUT_REFRESH_MILLISECONDS, cancellationToken: token);
            }

            GiveDefaultCrew();
            goLabel.text = goLabelText;
            goButton.interactable = !loading;
        }

        /// <summary>The listed files, or a random few of all characters when the list is empty. The random pick is the only randomness in the menu and never touches the simulation.</summary>
        private void GiveDefaultCrew()
        {
            var ids = defaultCrew.Where(asset => asset != null).Select(asset => asset.name).ToList();

            if (defaultCrew.Count == 0)
            {
                var pool = characters.Ids.ToList();

                while (ids.Count < randomCrewCount && pool.Count > 0)
                {
                    var index = random.Next(pool.Count);
                    ids.Add(pool[index]);
                    pool.RemoveAt(index);
                }
            }

            saves.GiveDefaultCrew(ids);
        }

        private void OnGoClicked()
        {
            if (saves.HasRunInProgress())
            {
                LoadGameplay();
                return;
            }

            OpenInventory(true);
        }

        private void OnInventoryClicked()
        {
            OpenInventory(false);
        }

        private void OpenInventory(bool select)
        {
            var party = saves.Party;
            var ids = party == null ? new List<string>() : party.Lineup.Concat(party.Bench).ToList();
            var slots = party == null ? ExpeditionSlots.Default(0) : party.ResolveSlots();
            inventoryScreen.Open(ids, slots, characters, select);
        }

        private void OnInventoryGo(IReadOnlyList<int?> slots)
        {
            saves.StoreSelection(slots);
            inventoryScreen.SetInteractable(false);
            LoadGameplay();
        }

        private void LoadGameplay()
        {
            loading = true;
            goButton.interactable = false;
            inventoryButton.interactable = false;
            settingsButton.interactable = false;
            BackNavigation.Block();
            SceneManager.LoadScene(GAMEPLAY_SCENE);
        }

        private void OnSettingsClicked()
        {
            settingsPanel.Open();
        }

        /// <summary>Back on the menu with nothing open asks to quit. Android only (and the Editor, to test it).</summary>
        private void OnBack()
        {
            if (Application.platform == RuntimePlatform.Android || Application.isEditor)
            {
                QuitAsync().Forget();
            }
        }

        private async UniTaskVoid QuitAsync()
        {
            if (!await confirmPopup.AskAsync(quitMessage, quitYesLabel, quitNoLabel))
            {
                return;
            }

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
