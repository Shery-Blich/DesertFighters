using System;
using System.Collections.Generic;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>One kind of one-shot particle effect (a prefab), pooled under the VFX root. A copy is placed by its root object, so a prefab can offset its systems from the point it is played at. Its copies play in real time so they run through the hit-stop, and pause with the battle.</summary>
    [Serializable]
    public sealed class ImpactEffect
    {
        [field: Tooltip("A particle effect prefab. Empty plays nothing.")]
        [field: SerializeField]
        public GameObject Prefab { get; private set; }

        [field: Tooltip("Multiplies the prefab's scale.")]
        [field: SerializeField, Min(0.01f)]
        public float Scale { get; private set; } = 1f;

        [field: Tooltip("Copies made at start: how many can show at once.")]
        [field: SerializeField, Min(1)]
        public int PoolSize { get; private set; } = 2;

        private readonly List<ParticleSystem> roots = new List<ParticleSystem>();
        private readonly List<ParticleSystem> systems = new List<ParticleSystem>();
        private readonly List<Transform> copies = new List<Transform>();
        private readonly List<bool> mirroredCopies = new List<bool>();
        private int next;

        /// <summary>Every renderer is drawn at sortingOrder: above the units for impacts, below them for ground effects.</summary>
        public void CreatePool(Transform parent, int sortingOrder)
        {
            if (Prefab == null || roots.Count > 0)
            {
                return;
            }

            for (var i = 0; i < PoolSize; i++)
            {
                var copy = UnityEngine.Object.Instantiate(Prefab, parent);
                copy.transform.localScale = Prefab.transform.localScale * Scale;
                // The prefab's own system first, else its first child's.
                var root = copy.GetComponentInChildren<ParticleSystem>(true);

                if (root == null)
                {
                    UnityEngine.Object.Destroy(copy);
                    continue;
                }

                root.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                roots.Add(root);
                copies.Add(copy.transform);
                mirroredCopies.Add(false);

                foreach (var system in copy.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main = system.main;
                    main.useUnscaledTime = true;
                    main.playOnAwake = false;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                    system.GetComponent<ParticleSystemRenderer>().sortingOrder = sortingOrder;
                    systems.Add(system);
                }
            }
        }

        /// <summary>speed is the simulation speed: above 1 at higher battle speeds. mirrored flips the copy left to right: its offsets and its sprites (for an effect drawn facing right, played for something facing left).</summary>
        public void Play(Vector3 point, float speed, bool mirrored = false)
        {
            if (roots.Count == 0)
            {
                return;
            }

            var index = next;
            var root = roots[index];
            var copy = copies[index];
            next = (next + 1) % roots.Count;
            SetSpeed(root, speed);

            if (mirroredCopies[index] != mirrored)
            {
                SetMirrored(copy, mirrored);
                mirroredCopies[index] = mirrored;
            }

            copy.position = point;
            root.Play(true);
        }

        /// <summary>Turning the copy half around y mirrors where its systems sit; flipping the renderers mirrors their sprites (billboards always face the camera).</summary>
        private static void SetMirrored(Transform copy, bool mirrored)
        {
            copy.localRotation = mirrored ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;

            foreach (var renderer in copy.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                var flip = renderer.flip;
                flip.x = mirrored ? 1f : 0f;
                renderer.flip = flip;
            }
        }

        public void SetPaused(bool paused)
        {
            foreach (var system in systems)
            {
                if (paused && system.isPlaying)
                {
                    system.Pause(false);
                }
                else if (!paused && system.isPaused)
                {
                    system.Play(false);
                }
            }
        }

        public void Stop()
        {
            foreach (var root in roots)
            {
                root.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private static void SetSpeed(ParticleSystem root, float speed)
        {
            foreach (var system in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = system.main;
                main.simulationSpeed = speed;
            }
        }
    }
}
