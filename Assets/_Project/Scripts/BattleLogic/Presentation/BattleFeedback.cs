using System;
using System.Collections.Generic;
using DesertFighters.Simulation;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>VFX and camera juice. Runs on the board's tick, so it stops with the battle.</summary>
    public sealed class BattleFeedback : MonoBehaviour
    {
        private const float DEFAULT_STEPS_PER_SECOND = 1.5f;

        [Header("References")]
        [Tooltip("Parent of the camera. The shake rotates this, never the camera.")]
        [SerializeField] private Transform cameraRig;
        [Tooltip("Zoom goes through the fitter, which owns the camera's size.")]
        [SerializeField] private OrthographicWidthFitter cameraFitter;
        [Tooltip("World-space parent of one-shot effects.")]
        [SerializeField] private Transform vfxRoot;
        [Tooltip("The sword clash instance under VfxRoot. The pool copies it on start.")]
        [SerializeField] private ParticleSystem clashEffect;
        [SerializeField, Min(1)] private int clashPoolSize = 3;

        [Header("Clash timing (shares of the step's animation time)")]
        [SerializeField, Min(0.01f)] private float windupShare = 0.3f;
        [SerializeField, Min(0.01f)] private float lungeShare = 0.2f;
        [SerializeField, Min(0.01f)] private float impactShare = 0.12f;
        [SerializeField, Min(0.01f)] private float returnShare = 0.38f;
        [Tooltip("Wait between the enemy popup and the player popup. Capped at 0.2 so both land before the next step.")]
        [SerializeField, Range(0f, 0.2f)] private float popupGapShare = 0.2f;

        [Header("Clash motion")]
        [SerializeField] private float windupDistance = 0.6f;
        [Tooltip("Degrees. Player units tilt to +z, enemies to -z.")]
        [SerializeField] private float windupTilt = 12f;
        [Tooltip("How far from the clash point each unit stops.")]
        [SerializeField] private float contactStandOff = 0.45f;

        [Header("Clash camera")]
        [Tooltip("Multiplies the camera size at the end of the wind-up. Above 1 is zoomed out.")]
        [SerializeField] private float zoomOut = 1.08f;
        [Tooltip("Multiplies the camera size at the impact. Below 1 is zoomed in.")]
        [SerializeField] private float zoomIn = 0.94f;
        [Tooltip("Degrees around z.")]
        [SerializeField] private float shakeDegrees = 1.5f;
        [Tooltip("Full swings during the impact, so the shake keeps its shape at any speed.")]
        [SerializeField] private float shakeCycles = 3f;

        private struct DelayedHit
        {
            public float SecondsLeft;
            public Action Show;
        }

        private readonly List<ParticleSystem> clashPool = new List<ParticleSystem>();
        private readonly List<ParticleSystem> clashSystems = new List<ParticleSystem>();
        private readonly List<DelayedHit> delayedHits = new List<DelayedHit>();

        private AnimationTimer clashTimer;
        private UnitView attacker;
        private UnitView target;
        private Vector3 clashPoint;
        private float windupEnd;
        private float lungeEnd;
        private float impactEnd;
        private float clashSeconds;
        private bool trailsStarted;
        private bool impactPlayed;
        private int nextClashEffect;

        private void Awake()
        {
            clashPool.Add(clashEffect);

            for (var i = 1; i < clashPoolSize; i++)
            {
                clashPool.Add(Instantiate(clashEffect, vfxRoot));
            }

            foreach (var effect in clashPool)
            {
                clashSystems.AddRange(effect.GetComponentsInChildren<ParticleSystem>(true));
            }
        }

        /// <summary>Both front units wind up, meet, and return. Everything happens inside duration, whatever the speed.</summary>
        public void PlayClash(UnitView attackingView, UnitView targetView, float duration, float stepsPerSecond)
        {
            attacker = attackingView;
            target = targetView;
            clashPoint = (attacker.transform.position + target.transform.position) * 0.5f;
            clashSeconds = duration;
            trailsStarted = false;
            impactPlayed = false;

            var total = windupShare + lungeShare + impactShare + returnShare;
            windupEnd = windupShare / total;
            lungeEnd = (windupShare + lungeShare) / total;
            impactEnd = (windupShare + lungeShare + impactShare) / total;
            clashTimer.Start(duration);

            StartClashMove(attacker);
            StartClashMove(target);
            SetSimulationSpeed(stepsPerSecond / DEFAULT_STEPS_PER_SECOND);
        }

        /// <summary>Shows a hit from the clash once the units are home: the enemy's first, then the player's.</summary>
        public void PlayAfterClash(UnitView view, Action show)
        {
            var seconds = clashSeconds * (view.Team == TeamTypeEnum.Enemy ? 1f : 1f + popupGapShare);
            delayedHits.Add(new DelayedHit { SecondsLeft = seconds, Show = show });
        }

        public void Tick(float deltaTime)
        {
            TickClash(deltaTime);
            TickDelayedHits(deltaTime);
        }

        public void SetPaused(bool paused)
        {
            foreach (var system in clashSystems)
            {
                SetSystemPaused(system, paused);
            }

            SetTrailPaused(attacker, paused);
            SetTrailPaused(target, paused);
        }

        /// <summary>Drops anything in progress and puts the camera back.</summary>
        public void Stop()
        {
            clashTimer = default;
            delayedHits.Clear();
            SetTrailEmitting(false);
            attacker = null;
            target = null;

            foreach (var effect in clashPool)
            {
                effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            ApplyCamera(1f);
        }

        private void StartClashMove(UnitView view)
        {
            var position = view.transform.position;
            var contact = clashPoint - (clashPoint - position).normalized * contactStandOff;
            var tilt = view.Team == TeamTypeEnum.Player ? windupTilt : -windupTilt;
            view.Animation.PlayClash(contact, windupDistance, tilt, windupEnd, lungeEnd, impactEnd, clashSeconds);
        }

        private void TickClash(float deltaTime)
        {
            if (!clashTimer.Active)
            {
                return;
            }

            clashTimer.Advance(deltaTime);
            var progress = clashTimer.Progress;

            if (!trailsStarted && progress >= windupEnd)
            {
                trailsStarted = true;
                SetTrailEmitting(true);
            }

            if (!impactPlayed && progress >= lungeEnd)
            {
                impactPlayed = true;
                SetTrailEmitting(false);
                PlayClashEffect();
            }

            ApplyCamera(progress);
        }

        private void TickDelayedHits(float deltaTime)
        {
            for (var i = 0; i < delayedHits.Count; i++)
            {
                var hit = delayedHits[i];
                hit.SecondsLeft -= deltaTime;

                if (hit.SecondsLeft > 0f)
                {
                    delayedHits[i] = hit;
                    continue;
                }

                delayedHits.RemoveAt(i);
                i--;
                hit.Show();
            }
        }

        private void PlayClashEffect()
        {
            var effect = clashPool[nextClashEffect];
            nextClashEffect = (nextClashEffect + 1) % clashPool.Count;
            effect.transform.position = clashPoint;
            effect.Play(true);
        }

        private void ApplyCamera(float progress)
        {
            var shake = 0f;
            float zoom;

            if (progress < windupEnd)
            {
                zoom = Mathf.Lerp(1f, zoomOut, Easing.InCubic(progress / windupEnd));
            }
            else if (progress < lungeEnd)
            {
                zoom = zoomOut;
            }
            else if (progress < impactEnd)
            {
                var impact = (progress - lungeEnd) / (impactEnd - lungeEnd);
                zoom = Mathf.Lerp(zoomOut, zoomIn, Easing.OutCubic(impact));
                shake = Mathf.Sin(2f * Mathf.PI * shakeCycles * impact) * shakeDegrees * (1f - impact);
            }
            else
            {
                zoom = Mathf.Lerp(zoomIn, 1f, Easing.InOutCubic((progress - impactEnd) / (1f - impactEnd)));
            }

            cameraFitter.SetZoom(zoom);
            cameraRig.localRotation = Quaternion.Euler(0f, 0f, shake);
        }

        private void SetTrailEmitting(bool emitting)
        {
            SetTrailEmitting(attacker, emitting);
            SetTrailEmitting(target, emitting);
        }

        private static void SetTrailEmitting(UnitView view, bool emitting)
        {
            if (view == null)
            {
                return;
            }

            if (emitting)
            {
                view.ClashTrail.Play(true);
            }
            else
            {
                view.ClashTrail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private void SetTrailPaused(UnitView view, bool paused)
        {
            if (view == null)
            {
                return;
            }

            SetSystemPaused(view.ClashTrail, paused);

            // Resuming restarts emission, which a trail past the impact must not do.
            if (!paused && impactPlayed)
            {
                SetTrailEmitting(view, false);
            }
        }

        private static void SetSystemPaused(ParticleSystem system, bool paused)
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

        private void SetSimulationSpeed(float speed)
        {
            foreach (var system in clashSystems)
            {
                var main = system.main;
                main.simulationSpeed = speed;
            }

            SetTrailSpeed(attacker, speed);
            SetTrailSpeed(target, speed);
        }

        private static void SetTrailSpeed(UnitView view, float speed)
        {
            var main = view.ClashTrail.main;
            main.simulationSpeed = speed;
        }
    }
}
