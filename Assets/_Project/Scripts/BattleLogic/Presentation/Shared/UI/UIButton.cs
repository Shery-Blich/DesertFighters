using DesertFighters.Audio;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>A Button that plays the click cue whenever its onClick fires. Silent when there is no SoundManager.</summary>
    public sealed class UIButton : Button
    {
        protected override void OnEnable()
        {
            base.OnEnable();
            onClick.AddListener(OnClicked);
        }

        protected override void OnDisable()
        {
            onClick.RemoveListener(OnClicked);
            base.OnDisable();
        }

        private void OnClicked()
        {
            SoundManager.TryPlaySfx(SfxCue.ButtonClick);
        }
    }
}
