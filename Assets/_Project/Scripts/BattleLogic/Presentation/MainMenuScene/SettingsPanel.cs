using DesertFighters.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>The settings popup on its own canvas above everything, with a click-blocking dimmer. Any scene opens it with Open(). The sliders write the volumes through the SoundManager live and are disabled when there is none.</summary>
    public sealed class SettingsPanel : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Slider musicSlider;
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private Button closeButton;

        private bool isOpen;

        private void Awake()
        {
            if (!isOpen)
            {
                gameObject.SetActive(false);
            }
        }

        private void OnEnable()
        {
            musicSlider.onValueChanged.AddListener(OnMusicChanged);
            sfxSlider.onValueChanged.AddListener(OnSfxChanged);
            closeButton.onClick.AddListener(Close);
        }

        private void OnDisable()
        {
            musicSlider.onValueChanged.RemoveListener(OnMusicChanged);
            sfxSlider.onValueChanged.RemoveListener(OnSfxChanged);
            closeButton.onClick.RemoveListener(Close);
        }

        public void Open()
        {
            if (isOpen)
            {
                return;
            }

            isOpen = true;
            var sound = SoundManager.Instance;
            musicSlider.interactable = sound != null;
            sfxSlider.interactable = sound != null;
            musicSlider.SetValueWithoutNotify(sound != null ? sound.MusicVolume : 1f);
            sfxSlider.SetValueWithoutNotify(sound != null ? sound.SfxVolume : 1f);
            gameObject.SetActive(true);
            BackNavigation.Push(Close);
        }

        public void Close()
        {
            if (!isOpen)
            {
                return;
            }

            isOpen = false;
            BackNavigation.Pop(Close);
            gameObject.SetActive(false);
        }

        private void OnMusicChanged(float value)
        {
            var sound = SoundManager.Instance;

            if (sound != null)
            {
                sound.SetMusicVolume(value);
            }
        }

        private void OnSfxChanged(float value)
        {
            var sound = SoundManager.Instance;

            if (sound != null)
            {
                sound.SetSfxVolume(value);
            }
        }
    }
}
