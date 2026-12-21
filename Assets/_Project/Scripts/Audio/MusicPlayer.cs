using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace DesertFighters.Audio
{
    /// <summary>Plays the music of the current situation. A random clip of the track is picked when the track starts and loops until another track is requested; the two sources crossfade.</summary>
    public sealed class MusicPlayer : MonoBehaviour
    {
        [Header("Sources")]
        [SerializeField] private AudioSource sourceA;
        [SerializeField] private AudioSource sourceB;

        [Header("Music")]
        [Tooltip("Each time a track starts, one of its clips is picked at random and loops.")]
        [SerializeField] private AudioClip[] menuClips;
        [SerializeField] private AudioClip[] expeditionClips;
        [SerializeField] private AudioClip[] bossClips;
        [SerializeField, Min(0.05f)] private float crossfadeSeconds = 1.75f;

        [Header("Level")]
        [Tooltip("Music loudness under the volume slider, in dB. About −10 keeps music below the sound effects.")]
        [SerializeField, Range(-30f, 0f)] private float levelDecibels = -10f;

        private MusicTrack? currentTrack;
        private CancellationTokenSource fadeSource;

        private AudioSource active;
        private float levelGain;

        private void Awake()
        {
            levelGain = Mathf.Pow(10f, levelDecibels / 20f);
        }

        private void OnDestroy()
        {
            CancelFade();
        }

        /// <summary>Asking for the track that is already playing changes nothing. A track with no clips logs an error and keeps the current music.</summary>
        public void Play(MusicTrack track)
        {
            if (currentTrack == track)
            {
                return;
            }

            var clips = GetClips(track);

            if (clips == null || clips.Length == 0)
            {
                Debug.LogError($"MusicPlayer has no clips for music track '{track}'.");
                return;
            }

            currentTrack = track;
            var clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            CancelFade();
            fadeSource = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            CrossfadeToAsync(clip, fadeSource.Token).Forget();
        }

        private AudioClip[] GetClips(MusicTrack track)
        {
            switch (track)
            {
                case MusicTrack.Menu:
                    return menuClips;
                case MusicTrack.Expedition:
                    return expeditionClips;
                case MusicTrack.Boss:
                    return bossClips;
                default:
                    return null;
            }
        }

        private void CancelFade()
        {
            if (fadeSource == null)
            {
                return;
            }

            fadeSource.Cancel();
            fadeSource.Dispose();
            fadeSource = null;
        }

        private async UniTaskVoid CrossfadeToAsync(AudioClip clip, CancellationToken token)
        {
            var (incoming, outgoing) = StartIncoming(clip);

            if (await FadeAsync(incoming, outgoing, token))
            {
                return;
            }

            FinishCrossfade(incoming, outgoing);
        }

        private (AudioSource incoming, AudioSource outgoing) StartIncoming(AudioClip clip)
        {
            var outgoing = active == null ? sourceB : active;
            var incoming = outgoing == sourceA ? sourceB : sourceA;
            active = incoming;
            incoming.Stop();
            incoming.volume = 0f;
            incoming.clip = clip;
            incoming.loop = true;
            incoming.Play();
            return (incoming, outgoing);
        }

        /// <summary>Returns true when cancelled.</summary>
        private async UniTask<bool> FadeAsync(AudioSource incoming, AudioSource outgoing, CancellationToken token)
        {
            var outgoingStart = outgoing.volume;

            for (var time = 0f; time < crossfadeSeconds; time += Time.unscaledDeltaTime)
            {
                var t = time / crossfadeSeconds;
                incoming.volume = t * levelGain;
                outgoing.volume = Mathf.Lerp(outgoingStart, 0f, t);

                if (await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow())
                {
                    return true;
                }
            }

            return false;
        }

        private void FinishCrossfade(AudioSource incoming, AudioSource outgoing)
        {
            incoming.volume = levelGain;
            outgoing.volume = 0f;
            outgoing.Stop();
            outgoing.clip = null;
        }
    }
}
