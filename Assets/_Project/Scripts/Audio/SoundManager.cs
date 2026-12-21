using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Audio;

namespace DesertFighters.Audio
{
    /// <summary>The entry point for sound: plays music by situation and sound effects by cue, and holds the volumes. A persistent singleton placed only in the MainMenu scene; without it (a scene played directly) every caller stays silent. The music and sound effects themselves live in the MusicPlayer and SfxPlayer children. Sound is output only: it decides nothing about the game.</summary>
    public sealed class SoundManager : MonoBehaviour
    {
        private const string MUSIC_VOLUME = "MusicVolume";
        private const string SFX_VOLUME = "SfxVolume";
        private const float SILENT_DB = -80f;

        [Header("Mixer")]
        [SerializeField] private AudioMixer mixer;

        [Header("Players")]
        [SerializeField] private MusicPlayer musicPlayer;
        [SerializeField] private SfxPlayer sfxPlayer;
        [SerializeField] private CharacterVoicePlayer voicePlayer;

        public static SoundManager Instance { get; private set; }

        public float MusicVolume => PlayerPrefs.GetFloat(MUSIC_VOLUME, 1f);

        public float SfxVolume => PlayerPrefs.GetFloat(SFX_VOLUME, 1f);

        private void Awake()
        {
            if (Instance != null)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Start()
        {
            if (Instance != this)
            {
                return;
            }

            ApplyVolume(MUSIC_VOLUME, MusicVolume);
            ApplyVolume(SFX_VOLUME, SfxVolume);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public static void TryPlayMusic(MusicTrack track)
        {
            if (Instance != null)
            {
                Instance.musicPlayer.Play(track);
            }
        }

        public static void TryPlaySfx(SfxCue cue)
        {
            if (Instance != null)
            {
                Instance.sfxPlayer.Play(cue);
            }
        }

        /// <summary>Completes when the character voices playing or queued have ended; at once when there is no sound manager.</summary>
        public static UniTask WaitForVoicesToFinish(CancellationToken token)
        {
            return Instance != null ? Instance.voicePlayer.WaitUntilVoicesFinished(token) : UniTask.CompletedTask;
        }

        public static void TryPlayVoice(string characterId, CharacterVoice voice, bool highPriority)
        {
            if (Instance != null)
            {
                Instance.voicePlayer.Play(characterId, voice, highPriority);
            }
        }

        public void SetMusicVolume(float value)
        {
            value = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MUSIC_VOLUME, value);
            ApplyVolume(MUSIC_VOLUME, value);
        }

        public void SetSfxVolume(float value)
        {
            value = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(SFX_VOLUME, value);
            ApplyVolume(SFX_VOLUME, value);
        }

        private void ApplyVolume(string parameter, float value)
        {
            var decibels = value <= 0.0001f ? SILENT_DB : Mathf.Max(SILENT_DB, 20f * Mathf.Log10(value));
            mixer.SetFloat(parameter, decibels);
        }
    }
}
