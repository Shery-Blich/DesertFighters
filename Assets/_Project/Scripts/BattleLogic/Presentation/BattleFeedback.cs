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
        private const float MIN_SPEED_SCALE = 0.1f;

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

        [Header("Clash timing (seconds at the default speed; they scale with the speed slider)")]
        [SerializeField, Min(0.01f)] private float windupSeconds = 0.32f;
        [SerializeField, Min(0.01f)] private float lungeSeconds = 0.093f;
        [Tooltip("Units hold at the clash point and the camera shakes.")]
        [SerializeField, Min(0.01f)] private float shakeSeconds = 0.128f;
        [SerializeField, Min(0.01f)] private float returnSeconds = 0.2f;
        [Tooltip("Wait between the enemy popup and the player popup.")]
        [SerializeField, Min(0f)] private float popupGapSeconds = 0.107f;
        [Tooltip("How long every popup stays. The zoom back ends when the last clash popup ends, and the next step waits for it.")]
        [SerializeField, Min(0.01f)] private float popupSeconds = 0.9f;

        [Header("Clash motion")]
        [SerializeField] private float windupDistance = 1.2f;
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
        [Tooltip("Full swings during the shake, so it keeps its shape at any speed.")]
        [SerializeField] private float shakeCycles = 3f;

        private struct DelayedHit
        {
            public float SecondsLeft;
            public Action Show;
        }

        private readonly List<ParticleSystem> clashPool = new List<ParticleSystem>();
        private readonly List<ParticleSystem> clashSystems = new List<ParticleSystem>();
        private readonly List<DelayedHit> delayedHits = new List<DelayedHit>();

        private AnimationTimer sequenceTimer;
        private UnitView attacker;
        private UnitView target;
        private Vector3 clashPoint;
        private float speedScale = 1f;
        private float windupEnd;
        private float lungeEnd;
        private float shakeEnd;
        private float returnEnd;
        private float sequenceEnd;
        private bool trailsStarted;
        private bool impactPlayed;
        private int nextClashEffect;

        /// <summary>True from the wind-up until the last popup and the zoom back end. The board holds its next step until then.</summary>
        public bool IsBusy => sequenceTimer.Active;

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

        /// <summary>Above the default speed the time shortens with the slider; below it, it stays the same.</summary>
        public float GetPopupSeconds(float stepsPerSecond)
        {
            return popupSeconds * GetSpeedScale(stepsPerSecond);
        }

        /// <summary>Both front units wind up, meet, and return; their hits follow.</summary>
        public void PlayClash(UnitView attackingView, UnitView targetView, float stepsPerSecond)
        {
            attacker = attackingView;
            target = targetView;
            clashPoint = (attacker.transform.position + target.transform.position) * 0.5f;
            speedScale = GetSpeedScale(stepsPerSecond);
            trailsStarted = false;
            impactPlayed = false;

            windupEnd = windupSeconds * speedScale;
            lungeEnd = windupEnd + lungeSeconds * speedScale;
            shakeEnd = lungeEnd + shakeSeconds * speedScale;
            returnEnd = shakeEnd + returnSeconds * speedScale;
            sequenceEnd = returnEnd + (popupGapSeconds + popupSeconds) * speedScale;
            sequenceTimer.Start(sequenceEnd);

            StartClashMove(attacker);
            StartClashMove(target);
            SetSimulationSpeed(1f / speedScale);
        }

        /// <summary>Shows a hit from the clash once the units are home: the enemy's first, then the player's.</summary>
        public void PlayAfterClash(UnitView view, Action show)
        {
            var seconds = view.Team == TeamTypeEnum.Enemy ? returnEnd : returnEnd + popupGapSeconds * speedScale;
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
            sequenceTimer = default;
            delayedHits.Clear();
            SetTrailEmitting(false);
            attacker = null;
            target = null;

            foreach (var effect in clashPool)
            {
                effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            cameraFitter.SetZoom(1f);
            cameraRig.localRotation = Quaternion.identity;
        }

        private static float GetSpeedScale(float stepsPerSecond)
        {
            return Mathf.Clamp(DEFAULT_STEPS_PER_SECOND / stepsPerSecond, MIN_SPEED_SCALE, 1f);
        }

        private void StartClashMove(UnitView view)
        {
            var position = view.transform.position;
            var contact = clashPoint - (clashPoint - position).normalized * contactStandOff;
            var tilt = view.Team == TeamTypeEnum.Player ? windupTilt : -windupTilt;
            view.Animation.PlayClash(contact, windupDistance, tilt, windupEnd / returnEnd, lungeEnd / returnEnd, shakeEnd / returnEnd, returnEnd);
        }

        private void TickClash(float deltaTime)
        {
            if (!sequenceTimer.Active)
            {
                return;
            }

            sequenceTimer.Advance(deltaTime);
            var seconds = sequenceTimer.Elapsed;

            if (!trailsStarted && seconds >= windupEnd)
            {
                trailsStarted = true;
                SetTrailEmitting(true);
            }

            if (!impactPlayed && seconds >= lungeEnd)
            {
                impactPlayed = true;
                SetTrailEmitting(false);
                PlayClashEffect();
            }

            ApplyCamera(seconds);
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

        private void ApplyCamera(float seconds)
        {
            var shake = 0f;
            float zoom;

            if (seconds < windupEnd)
            {
                zoom = Mathf.Lerp(1f, zoomOut, Easing.InCubic(seconds / windupEnd));
            }
            else if (seconds < lungeEnd)
            {
                zoom = zoomOut;
            }
            else if (seconds < shakeEnd)
            {
                var impact = (seconds - lungeEnd) / (shakeEnd - lungeEnd);
                zoom = Mathf.Lerp(zoomOut, zoomIn, Easing.OutCubic(impact));
                shake = Mathf.Sin(2f * Mathf.PI * shakeCycles * impact) * shakeDegrees * (1f - impact);
            }
            else
            {
                zoom = Mathf.Lerp(zoomIn, 1f, Easing.InOutCubic(Mathf.Clamp01((seconds - shakeEnd) / (sequenceEnd - shakeEnd))));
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
