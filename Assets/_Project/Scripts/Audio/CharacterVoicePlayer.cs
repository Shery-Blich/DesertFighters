using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace DesertFighters.Audio
{
    /// <summary>Plays the entry and death sounds of characters from the catalog on its own pool of sources. In Staggered mode, voices asked for close together play one after another, high priority first, spaced by a real-time gap.</summary>
    public sealed class CharacterVoicePlayer : MonoBehaviour
    {
        private struct Request
        {
            public AudioClip Clip;
            public float Volume;
            public bool HighPriority;
        }

        [Header("Catalog")]
        [SerializeField] private CharacterSoundCatalog catalog;

        [Header("Overlap")]
        [SerializeField] private VoiceMode mode = VoiceMode.Staggered;
        [Tooltip("Staggered only: seconds of real time between two voices.")]
        [SerializeField, Min(0f)] private float gapSeconds = 0.12f;

        [Header("Sources")]
        [Tooltip("Their own pool, so voices never steal the sources of the button click. Route them to the SFX mixer group.")]
        [SerializeField] private AudioSource[] sources;

        private readonly List<Request> pending = new List<Request>();
        private CancellationTokenSource staggerSource;
        private int nextSource;
        private float voicesEndTime;

        private void OnDestroy()
        {
            CancelStagger();
        }

        /// <summary>A character with no sound for this voice is silent.</summary>
        public void Play(string characterId, CharacterVoice voice, bool highPriority)
        {
            if (catalog == null || !catalog.TryGetSound(characterId, voice, out var sound))
            {
                return;
            }

            var request = new Request { Clip = sound.Clip, Volume = sound.Volume, HighPriority = highPriority };

            if (mode == VoiceMode.Simultaneous)
            {
                PlayNow(request);
                return;
            }

            pending.Add(request);

            if (staggerSource == null)
            {
                staggerSource = new CancellationTokenSource();
                PlayPendingInOrder(staggerSource.Token).Forget();
            }
        }

        /// <summary>Waits, in unscaled time, until every voice playing or queued has ended.</summary>
        public async UniTask WaitUntilVoicesFinished(CancellationToken token)
        {
            while (pending.Count > 0 || Time.unscaledTime < voicesEndTime)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }

        /// <summary>Waits one frame so every voice asked for in it is collected, then plays them with the gap.</summary>
        private async UniTaskVoid PlayPendingInOrder(CancellationToken token)
        {
            try
            {
                await UniTask.Yield(PlayerLoopTiming.Update, token);

                while (pending.Count > 0)
                {
                    var index = pending.FindIndex(request => request.HighPriority);
                    index = Mathf.Max(index, 0);
                    var next = pending[index];
                    pending.RemoveAt(index);
                    PlayNow(next);

                    if (pending.Count > 0)
                    {
                        await UniTask.Delay(TimeSpan.FromSeconds(gapSeconds), DelayType.UnscaledDeltaTime, PlayerLoopTiming.Update, token);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }

            staggerSource.Dispose();
            staggerSource = null;
        }

        private void PlayNow(Request request)
        {
            var source = sources[nextSource];
            nextSource = (nextSource + 1) % sources.Length;
            source.PlayOneShot(request.Clip, request.Volume);
            voicesEndTime = Mathf.Max(voicesEndTime, Time.unscaledTime + request.Clip.length);
        }

        private void CancelStagger()
        {
            if (staggerSource == null)
            {
                return;
            }

            staggerSource.Cancel();
            staggerSource.Dispose();
            staggerSource = null;
        }
    }
}
