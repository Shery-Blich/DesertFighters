using UnityEngine;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>The shared on-screen Back button. A click does exactly what a Back key press does, and it shows only while the top Back handler asks for it. It sits on its own canvas component so hiding the button keeps this listening.</summary>
    public sealed class BackButton : MonoBehaviour
    {
        [SerializeField] private Button button;

        private void OnEnable()
        {
            button.onClick.AddListener(BackNavigation.Press);
            BackNavigation.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            button.onClick.RemoveListener(BackNavigation.Press);
            BackNavigation.Changed -= Refresh;
        }

        private void Refresh()
        {
            button.gameObject.SetActive(BackNavigation.ButtonVisible);
        }
    }
}
