using System;
using System.Collections.Generic;
using UnityEngine;

namespace DesertFighters.Audio
{
    /// <summary>Plays sound effects by cue from a round-robin pool of sources.</summary>
    public sealed class SfxPlayer : MonoBehaviour
    {
        [Serializable]
        private struct SfxEntry
        {
            public SfxCue cue;
            public AudioClip[] clips;
        }

        [Header("Sources")]
        [SerializeField] private AudioSource[] sources;

        [Header("Sound effects")]
        [Tooltip("One entry per cue. Each play picks one of its clips at random.")]
        [SerializeField] private List<SfxEntry> sfx = new List<SfxEntry>();

        private int nextSource;

        public void Play(SfxCue cue)
        {
            var clips = FindClips(cue);

            if (clips == null)
            {
                // Only the click must always be wired; the battle result cues stay silent until their clips arrive.
                if (cue != SfxCue.ButtonClick)
                {
                    return;
                }

                Debug.LogError($"SfxPlayer has no clips for sound cue '{cue}'.");
                return;
            }

            var source = sources[nextSource];
            nextSource = (nextSource + 1) % sources.Length;
            source.PlayOneShot(clips[UnityEngine.Random.Range(0, clips.Length)]);
        }

        private AudioClip[] FindClips(SfxCue cue)
        {
            foreach (var entry in sfx)
            {
                if (entry.cue == cue && entry.clips != null && entry.clips.Length > 0)
                {
                    return entry.clips;
                }
            }

            return null;
        }
    }
}
