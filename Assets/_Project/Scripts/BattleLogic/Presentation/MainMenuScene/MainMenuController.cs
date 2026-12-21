using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using DesertFighters.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>The main menu: Go, Inventory, Settings and the menu music. Go resumes a run in progress or opens the inventory to pick the crew. It gives the default crew to a new player and, after the lockout, to one who lost everything. The party, the saves and the lockout live in MainMenuCharacterController; the gameplay scene decides between resuming and browsing.</summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        private const string GAMEPLAY_SCENE = "GameplayScene";
        private const string MAIN_MENU_SCENE = "MainMenu";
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
        [Tooltip("Character JSON files from Resources/Data/Characters. A new player, or one who lost everything and waited out the lockout, gets these. Empty list = the random crew size below.")]
        [SerializeField] private List<TextAsset> defaultCrew = new List<TextAsset>();
        [Tooltip("Empty list = this many random characters.")]
        [SerializeField, Min(1)] private int randomCrewCount = 4;
        [Tooltip("Real minutes before the default crew comes back after a run end left the player with nobody. The device clock is trusted.")]
        [SerializeField, Min(0f)] private float lockoutMinutes = 5f;

        [Header("Quit message")]
        [SerializeField] private string quitMessage = "Quit the game?";
        [SerializeField] private string quitYesLabel = "Quit";
        [SerializeField] private string quitNoLabel = "Cancel";

        private MainMenuCharacterController party;
        private string goLabelText;
        private bool loading;

        private TimeSpan Lockout => TimeSpan.FromMinutes(lockoutMinutes);

        private void Awake()
        {
            var crewIds = defaultCrew.Where(asset => asset != null).Select(asset => asset.name).ToList();
            party = new MainMenuCharacterController(SaveFolder.GetSaveFolder(), crewIds, randomCrewCount, Lockout);
            goLabelText = goLabel.text;
        }

        private void OnEnable()
        {
            goButton.onClick.AddListener(OnGoClicked);
            inventoryButton.onClick.AddListener(OnInventoryClicked);
            settingsButton.onClick.AddListener(OnSettingsClicked);
            inventoryScreen.GoClicked += OnInventoryGoClicked;
            inventoryScreen.ResetToDefaultClicked += OnInventoryResetToDefaultClicked;
        }

        private void OnDisable()
        {
            goButton.onClick.RemoveListener(OnGoClicked);
            inventoryButton.onClick.RemoveListener(OnInventoryClicked);
            settingsButton.onClick.RemoveListener(OnSettingsClicked);
            inventoryScreen.GoClicked -= OnInventoryGoClicked;
            inventoryScreen.ResetToDefaultClicked -= OnInventoryResetToDefaultClicked;
        }

        private void Start()
        {
            SoundManager.TryPlayMusic(MusicTrack.Menu);
            BackNavigation.Push(OnBack);
            party.LoadSavedCharacters();

            if (party.IsLockedOut)
            {
                ShowLockoutCountdownAsync().Forget();
            }
        }

        /// <summary>The Go button shows the time left. At zero the crew is given, the label comes back and Go turns on.</summary>
        private async UniTaskVoid ShowLockoutCountdownAsync()
        {
            var token = this.GetCancellationTokenOnDestroy();
            goButton.interactable = false;

            while (party.IsLockedOut)
            {
                var remaining = party.GetLockoutRemaining();
                goLabel.text = $"{(int)remaining.TotalMinutes}:{remaining.Seconds:00}";
                await UniTask.Delay(LOCKOUT_REFRESH_MILLISECONDS, cancellationToken: token);
            }

            party.GiveDefaultCrew();
            goLabel.text = goLabelText;
            goButton.interactable = !loading;
        }

        private void OnGoClicked()
        {
            if (party.CanResumeExpedition())
            {
                LoadGameplayScene();
                return;
            }

            OpenInventory(true);
        }

        private void OnInventoryClicked()
        {
            OpenInventory(false);
        }

        private void OpenInventory(bool isSelecting)
        {
            inventoryScreen.Open(party.GetOwnedCharacterIds(), party.GetSavedSlotsOrDefault(), party.Characters, isSelecting);
        }

        private void OnInventoryGoClicked(IReadOnlyList<int?> slots)
        {
            party.SaveSelectedSlots(slots);
            inventoryScreen.SetInteractable(false);
            LoadGameplayScene();
        }

        private void OnInventoryResetToDefaultClicked()
        {
            party.ResetToDefault();
            inventoryScreen.SetInteractable(false);
            BackNavigation.Block();
            SceneManager.LoadScene(MAIN_MENU_SCENE);
        }

        private void LoadGameplayScene()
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
