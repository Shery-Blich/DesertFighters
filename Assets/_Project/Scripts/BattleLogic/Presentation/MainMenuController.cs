using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>The main menu: Go, Settings and the menu music. It holds no run logic; the gameplay scene decides between resuming and browsing.</summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        private const string GAMEPLAY_SCENE = "GameplayScene";

        [Header("References")]
        [SerializeField] private Button goButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private SettingsPanel settingsPanel;
        [SerializeField] private ConfirmPopup confirmPopup;

        [Header("Quit message")]
        [SerializeField] private string quitMessage = "Quit the game?";
        [SerializeField] private string quitYesLabel = "Quit";
        [SerializeField] private string quitNoLabel = "Cancel";

        private void OnEnable()
        {
            goButton.onClick.AddListener(OnGoClicked);
            settingsButton.onClick.AddListener(OnSettingsClicked);
        }

        private void OnDisable()
        {
            goButton.onClick.RemoveListener(OnGoClicked);
            settingsButton.onClick.RemoveListener(OnSettingsClicked);
        }

        private void Start()
        {
            SoundManager.TryPlayMusic(MusicTrack.Menu);
            BackNavigation.Push(OnBack);
        }

        private void OnGoClicked()
        {
            goButton.interactable = false;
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
