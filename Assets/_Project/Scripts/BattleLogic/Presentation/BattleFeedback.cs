using System;
using System.Collections.Generic;
using DesertFighters.Simulation;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DesertFighters.Presentation
{
    /// <summary>VFX and camera juice. Runs on the board's tick, so it stops with the battle. Its random choices are looks only; they never touch the simulation.</summary>
    public sealed class BattleFeedback : MonoBehaviour
    {
        private const float MIN_SPEED_SCALE = 0.1f;
        private const string SPARK_JET_PREFIX = "SparkJet";

        /// <summary>How strongly the camera reacts to one clash.</summary>
        [Serializable]
        public sealed class ClashProfile
        {
            [field: Tooltip("Multiplies the camera size at the end of the wind-up. Above 1 is zoomed out.")]
            [field: SerializeField]
            public float ZoomOut { get; private set; } = 1.08f;

            [field: Tooltip("Multiplies the camera size at the impact. Below 1 is zoomed in.")]
            [field: SerializeField]
            public float ZoomIn { get; private set; } = 0.94f;

            [field: Tooltip("Degrees around z.")]
            [field: SerializeField]
            public float ShakeDegrees { get; private set; } = 1.5f;

            [field: Tooltip("Full swings during the shake, so it keeps its shape at any speed.")]
            [field: SerializeField]
            public float ShakeCycles { get; private set; } = 3f;

            [field: Tooltip("Hit-stop at the impact, in real seconds. 0 for none.")]
            [field: SerializeField, Min(0f)]
            public float FreezeSeconds { get; private set; }

            [field: Tooltip("Extra wait after the clash before the next step, picked at random between x and y each time.")]
            [field: SerializeField]
            public Vector2 PauseAfterSeconds { get; private set; }

            public ClashProfile()
            {
            }

            public ClashProfile(float zoomOut, float zoomIn, float shakeDegrees, float freezeSeconds, Vector2 pauseAfterSeconds)
            {
                ZoomOut = zoomOut;
                ZoomIn = zoomIn;
                ShakeDegrees = shakeDegrees;
                FreezeSeconds = freezeSeconds;
                PauseAfterSeconds = pauseAfterSeconds;
            }
        }

        [Header("References")]
        [Tooltip("Parent of the camera. The shake rotates this, never the camera.")]
        [SerializeField] private Transform cameraRig;
        [Tooltip("Zoom goes through the fitter, which owns the camera's size.")]
        [SerializeField] private OrthographicWidthFitter cameraFitter;
        [Tooltip("World-space parent of one-shot effects.")]
        [SerializeField] private Transform vfxRoot;
        [Tooltip("The sword clash instance under VfxRoot. The pool copies it on start. Children named SparkJet... are turned to a random direction on every clash.")]
        [SerializeField] private ParticleSystem clashEffect;
        [SerializeField, Min(1)] private int clashPoolSize = 3;

        [Header("Clash timing (seconds at x1 speed; they shorten at higher speeds)")]
        [Tooltip("The speed at which the seconds below play as written: the HUD's x1.")]
        [SerializeField, Min(0.1f)] private float referenceStepsPerSecond = 2f;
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
        [Tooltip("How far the lunge bows sideways, picked at random between x and y for each unit on every clash, to either side.")]
        [SerializeField] private Vector2 arcHeight = new Vector2(0.3f, 1f);

        [Header("Clash camera")]
        [Tooltip("For a clash after which at least one unit dies.")]
        [SerializeField] private ClashProfile killingBlow = new ClashProfile(1.08f, 0.94f, 1.5f, 0.08f, Vector2.zero);
        [Tooltip("For every other clash.")]
        [SerializeField] private ClashProfile regular = new ClashProfile(1.04f, 0.97f, 0.75f, 0f, new Vector2(0.025f, 0.175f));

        [Header("Dynamic timing")]
        [Tooltip("Each clash in a row with nothing else happening plays this share of the last one's length: 0.85 is 15% quicker every time. An ability or a death sets it back to normal.")]
        [SerializeField, Range(0.5f, 1f)] private float repeatSpeedUp = 0.85f;
        [Tooltip("The shortest a repeated clash gets, as a share of its normal length (popups and the pause after included).")]
        [SerializeField, Range(0.1f, 1f)] private float minRepeatScale = 0.4f;

        [Header("Death (seconds at x1 speed)")]
        [Tooltip("The flight from the slot to its place at the back. The next step waits for it.")]
        [SerializeField, Min(0.01f)] private float deathSeconds = 0.45f;
        [Tooltip("How high the flight arcs, picked at random between x and y.")]
        [SerializeField] private Vector2 deathArcHeight = new Vector2(1.5f, 3f);
        [Tooltip("Extra full spins on the way, picked at random between x and y.")]
        [SerializeField] private Vector2Int deathTurns = new Vector2Int(1, 2);
        [Tooltip("Degrees it rests at, on its side. Player units use it as is; enemies are mirrored.")]
        [SerializeField] private float deathRestTilt = -90f;
        [Tooltip("Mirror the unit during the flight, so it lands flipped.")]
        [SerializeField] private bool deathFlip = true;
        [Tooltip("Added to the slot position where it lies, so a unit on its side sits on the ground.")]
        [SerializeField] private Vector3 deathRestOffset = new Vector3(0f, 0.4f, 0f);

        [Header("Ability lunge (seconds at x1 speed)")]
        [Tooltip("A unit whose ability reaches other units lunges at each in turn; each one's hit shows when the lunge lands.")]
        [SerializeField, Min(0.01f)] private float abilityWindupSeconds = 0.12f;
        [SerializeField, Min(0.01f)] private float abilityLungeSeconds = 0.1f;
        [Tooltip("Held at the target while the hit shows.")]
        [SerializeField, Min(0f)] private float abilityHoldSeconds = 0.05f;
        [SerializeField, Min(0.01f)] private float abilityReturnSeconds = 0.15f;
        [SerializeField] private float abilityWindupDistance = 0.5f;
        [Tooltip("Degrees. Player units tilt to +z, enemies to -z.")]
        [SerializeField] private float abilityWindupTilt = 8f;
        [Tooltip("How far from the target's centre the lunge stops.")]
        [SerializeField, Min(0f)] private float abilityStandOff = 1.2f;
        [Tooltip("How far the lunge bows sideways, picked at random between x and y, to either side.")]
        [SerializeField] private Vector2 abilityArcHeight = new Vector2(0.2f, 0.6f);

        private struct DelayedAction
        {
            public float SecondsLeft;
            public Action Run;
        }

        private readonly List<ParticleSystem> clashPool = new List<ParticleSystem>();
        private readonly List<ParticleSystem> clashSystems = new List<ParticleSystem>();
        private readonly List<DelayedAction> delayedActions = new List<DelayedAction>();

        private AnimationTimer sequenceTimer;
        private AnimationTimer holdTimer;
        private ClashProfile profile;
        private UnitView attacker;
        private UnitView target;
        private Vector3 clashPoint;
        private float speedScale = 1f;
        private float repeatScale = 1f;
        private float windupEnd;
        private float lungeEnd;
        private float shakeEnd;
        private float returnEnd;
        private float zoomEnd;
        private float freezeLeft;
        private float timeScaleBeforeFreeze = 1f;
        private bool frozen;
        private bool trailsStarted;
        private bool impactPlayed;
        private int nextClashEffect;

        /// <summary>True from the wind-up until the last popup, the zoom back and the pause after end, and during a death flight. The board holds its next step until then.</summary>
        public bool IsBusy => sequenceTimer.Active || holdTimer.Active;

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

            // The impact plays through the freeze frame.
            foreach (var system in clashSystems)
            {
                var main = system.main;
                main.useUnscaledTime = true;
            }
        }

        private void Update()
        {
            if (!frozen)
            {
                return;
            }

            freezeLeft -= Time.unscaledDeltaTime;

            if (freezeLeft <= 0f)
            {
                EndFreeze();
            }
        }

        private void OnDisable()
        {
            EndFreeze();
        }

        /// <summary>Above x1 the time shortens with the speed; below it, it stays the same. During a clash it matches the clash, which may be sped up by repeats.</summary>
        public float GetPopupSeconds(float stepsPerSecond)
        {
            return popupSeconds * (sequenceTimer.Active ? speedScale : GetSpeedScale(stepsPerSecond));
        }

        /// <summary>Something changed (an ability, a death): the next clash plays at its full length again.</summary>
        public void ResetRepeats()
        {
            repeatScale = 1f;
        }

        /// <summary>Both front units wind up, meet, and return; their hits follow. killing picks the strong profile and always plays at full length; each clash in a row after it plays quicker.</summary>
        public void PlayClash(UnitView attackingView, UnitView targetView, float stepsPerSecond, bool killing)
        {
            attacker = attackingView;
            target = targetView;
            profile = killing ? killingBlow : regular;
            clashPoint = (attacker.transform.position + target.transform.position) * 0.5f;

            if (killing)
            {
                ResetRepeats();
            }

            speedScale = GetSpeedScale(stepsPerSecond) * repeatScale;
            repeatScale = Mathf.Max(minRepeatScale, repeatScale * repeatSpeedUp);
            trailsStarted = false;
            impactPlayed = false;

            windupEnd = windupSeconds * speedScale;
            lungeEnd = windupEnd + lungeSeconds * speedScale;
            shakeEnd = lungeEnd + shakeSeconds * speedScale;
            returnEnd = shakeEnd + returnSeconds * speedScale;
            zoomEnd = returnEnd + (popupGapSeconds + popupSeconds) * speedScale;
            var pauseAfter = Random.Range(profile.PauseAfterSeconds.x, profile.PauseAfterSeconds.y) * speedScale;
            sequenceTimer.Start(zoomEnd + Mathf.Max(0f, pauseAfter));

            StartClashMove(attacker);
            StartClashMove(target);
            SetSimulationSpeed(1f / speedScale);
        }

        /// <summary>Shows a hit from the clash once the units are home: the enemy's first, then the player's.</summary>
        public void PlayAfterClash(UnitView view, Action show)
        {
            var seconds = view.Team == TeamTypeEnum.Enemy ? returnEnd : returnEnd + popupGapSeconds * speedScale;
            After(seconds, show);
        }

        /// <summary>The source's lunge number order (0 first) at the target: lunges play one after another, and hit runs as this one lands. A damaging lunge strikes sparks there. The next step waits until the source is back.</summary>
        public void PlayAbilityLunge(UnitView source, UnitView target, int order, bool damage, float stepsPerSecond, Action hit)
        {
            var scale = GetSpeedScale(stepsPerSecond);
            var windup = abilityWindupSeconds * scale;
            var lunge = abilityLungeSeconds * scale;
            var hold = abilityHoldSeconds * scale;
            var length = windup + lunge + hold + abilityReturnSeconds * scale;
            var start = order * length;

            After(start, () => StartAbilityLunge(source, target, windup, lunge, hold, length, damage));
            After(start + windup + lunge, hit);
            Hold(start + length);
        }

        /// <summary>The unit tumbles up and over to restPosition at the back and stays there on its side.</summary>
        public void PlayDeath(UnitView view, Vector3 restPosition, float stepsPerSecond)
        {
            var seconds = deathSeconds * GetSpeedScale(stepsPerSecond);
            var tilt = view.Team == TeamTypeEnum.Player ? deathRestTilt : -deathRestTilt;
            var turns = Random.Range(deathTurns.x, deathTurns.y + 1);
            view.HideLabels();
            view.Animation.PlayDeath(restPosition + deathRestOffset, Random.Range(deathArcHeight.x, deathArcHeight.y), turns, tilt, deathFlip, seconds);
            Hold(seconds);
        }

        /// <summary>Where a fallen unit is sent when a later death pushes it forward.</summary>
        public Vector3 GetDeadPosition(Vector3 slotPosition)
        {
            return slotPosition + deathRestOffset;
        }

        public void Tick(float deltaTime)
        {
            holdTimer.Advance(deltaTime);
            TickClash(deltaTime);
            TickDelayedActions(deltaTime);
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

        /// <summary>Drops anything in progress and puts the camera and time back.</summary>
        public void Stop()
        {
            sequenceTimer = default;
            holdTimer = default;
            repeatScale = 1f;
            delayedActions.Clear();
            SetTrailEmitting(false);
            attacker = null;
            target = null;
            EndFreeze();

            foreach (var effect in clashPool)
            {
                effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            cameraFitter.SetZoom(1f);
            cameraRig.localRotation = Quaternion.identity;
        }

        /// <summary>Keeps the board's next step waiting for secondsAtX1, shortened above x1 like everything else. Returns the real wait.</summary>
        public float HoldFor(float secondsAtX1, float stepsPerSecond)
        {
            var seconds = secondsAtX1 * GetSpeedScale(stepsPerSecond);
            Hold(seconds);
            return seconds;
        }

        private void After(float seconds, Action action)
        {
            delayedActions.Add(new DelayedAction { SecondsLeft = seconds, Run = action });
        }

        /// <summary>Aims from where both units are when this lunge starts; the sparks go off as it lands.</summary>
        private void StartAbilityLunge(UnitView source, UnitView target, float windup, float lunge, float hold, float length, bool damage)
        {
            var from = source.transform.position;
            var to = target.transform.position;
            var toTarget = to - from;
            var contact = toTarget.magnitude > abilityStandOff ? to - toTarget.normalized * abilityStandOff : from;
            var tilt = source.Team == TeamTypeEnum.Player ? abilityWindupTilt : -abilityWindupTilt;
            var arc = Random.Range(abilityArcHeight.x, abilityArcHeight.y) * (Random.value < 0.5f ? -1f : 1f);
            source.Animation.PlayClash(contact, abilityWindupDistance, tilt, arc, windup / length, (windup + lunge) / length, (windup + lunge + hold) / length, length);

            if (damage)
            {
                After(windup + lunge, () => PlayClashEffect((contact + to) * 0.5f));
            }
        }

        /// <summary>Keeps the board's next step waiting at least this long from now.</summary>
        private void Hold(float seconds)
        {
            if (!holdTimer.Active || seconds > holdTimer.Duration - holdTimer.Elapsed)
            {
                holdTimer.Start(seconds);
            }
        }

        private float GetSpeedScale(float stepsPerSecond)
        {
            return Mathf.Clamp(referenceStepsPerSecond / stepsPerSecond, MIN_SPEED_SCALE, 1f);
        }

        private void StartClashMove(UnitView view)
        {
            var position = view.transform.position;
            var contact = clashPoint - (clashPoint - position).normalized * contactStandOff;
            var tilt = view.Team == TeamTypeEnum.Player ? windupTilt : -windupTilt;
            var arc = Random.Range(arcHeight.x, arcHeight.y) * (Random.value < 0.5f ? -1f : 1f);
            view.Animation.PlayClash(contact, windupDistance, tilt, arc, windupEnd / returnEnd, lungeEnd / returnEnd, shakeEnd / returnEnd, returnEnd);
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
                PlayClashEffect(clashPoint);
                StartFreeze(profile.FreezeSeconds * speedScale);
            }

            ApplyCamera(seconds);
        }

        private void TickDelayedActions(float deltaTime)
        {
            for (var i = 0; i < delayedActions.Count; i++)
            {
                var hit = delayedActions[i];
                hit.SecondsLeft -= deltaTime;

                if (hit.SecondsLeft > 0f)
                {
                    delayedActions[i] = hit;
                    continue;
                }

                delayedActions.RemoveAt(i);
                i--;
                hit.Run();
            }
        }

        private void PlayClashEffect(Vector3 point)
        {
            var effect = clashPool[nextClashEffect];
            nextClashEffect = (nextClashEffect + 1) % clashPool.Count;
            effect.transform.position = point;
            AimSparkJets(effect.transform);
            effect.Play(true);
        }

        private void AimSparkJets(Transform effect)
        {
            for (var i = 0; i < effect.childCount; i++)
            {
                var child = effect.GetChild(i);

                if (child.name.StartsWith(SPARK_JET_PREFIX, StringComparison.Ordinal))
                {
                    child.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                }
            }
        }

        /// <summary>Real time, so it ends even though the board's clock stops with Time.timeScale.</summary>
        private void StartFreeze(float seconds)
        {
            if (seconds <= 0f)
            {
                return;
            }

            if (!frozen)
            {
                timeScaleBeforeFreeze = Time.timeScale;
            }

            frozen = true;
            freezeLeft = seconds;
            Time.timeScale = 0f;
        }

        private void EndFreeze()
        {
            if (!frozen)
            {
                return;
            }

            frozen = false;
            freezeLeft = 0f;
            Time.timeScale = timeScaleBeforeFreeze;
        }

        private void ApplyCamera(float seconds)
        {
            var shake = 0f;
            float zoom;

            if (seconds < windupEnd)
            {
                zoom = Mathf.Lerp(1f, profile.ZoomOut, Easing.InCubic(seconds / windupEnd));
            }
            else if (seconds < lungeEnd)
            {
                zoom = profile.ZoomOut;
            }
            else if (seconds < shakeEnd)
            {
                var impact = (seconds - lungeEnd) / (shakeEnd - lungeEnd);
                zoom = Mathf.Lerp(profile.ZoomOut, profile.ZoomIn, Easing.OutCubic(impact));
                shake = Mathf.Sin(2f * Mathf.PI * profile.ShakeCycles * impact) * profile.ShakeDegrees * (1f - impact);
            }
            else
            {
                zoom = Mathf.Lerp(profile.ZoomIn, 1f, Easing.InOutCubic(Mathf.Clamp01((seconds - shakeEnd) / (zoomEnd - shakeEnd))));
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
