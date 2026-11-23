using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>A generic yes/no popup on its own canvas above everything, with a click-blocking dimmer. The opener passes the message and labels and awaits the answer. Back means No.</summary>
    public sealed class ConfirmPopup : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TMP_Text messageLabel;
        [SerializeField] private Button yesButton;
        [SerializeField] private TMP_Text yesLabel;
        [SerializeField] private Button noButton;
        [SerializeField] private TMP_Text noLabel;

        private UniTaskCompletionSource<bool> completion;

        private void Awake()
        {
            if (completion == null)
            {
                gameObject.SetActive(false);
            }
        }

        private void OnEnable()
        {
            yesButton.onClick.AddListener(OnYesClicked);
            noButton.onClick.AddListener(OnNoClicked);
        }

        private void OnDisable()
        {
            yesButton.onClick.RemoveListener(OnYesClicked);
            noButton.onClick.RemoveListener(OnNoClicked);
        }

        private void OnDestroy()
        {
            if (completion != null)
            {
                var result = completion;
                completion = null;
                BackNavigation.Pop(OnNoClicked);
                result.TrySetResult(false);
            }
        }

        /// <summary>True for Yes, false for No or Back. Asking while it is already open answers No at once, so two quick presses never open two popups.</summary>
        public UniTask<bool> AskAsync(string message, string yesText = "Yes", string noText = "No")
        {
            if (completion != null)
            {
                return UniTask.FromResult(false);
            }

            messageLabel.text = message;
            yesLabel.text = yesText;
            noLabel.text = noText;
            completion = new UniTaskCompletionSource<bool>();
            gameObject.SetActive(true);
            BackNavigation.Push(OnNoClicked);
            return completion.Task;
        }

        private void OnYesClicked()
        {
            Close(true);
        }

        private void OnNoClicked()
        {
            Close(false);
        }

        private void Close(bool answer)
        {
            if (completion == null)
            {
                return;
            }

            var result = completion;
            completion = null;
            BackNavigation.Pop(OnNoClicked);
            gameObject.SetActive(false);
            result.TrySetResult(answer);
        }
    }
}
