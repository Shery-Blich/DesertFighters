using System;
using System.Collections.Generic;
using DG.Tweening;
using DesertFighters.Simulation;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DesertFighters.Presentation
{
    /// <summary>VFX and camera juice. Runs on the board's tick, so it stops with the battle. Its random choices are looks only; they never touch the simulation.</summary>
    public sealed class BattleFeedback : MonoBehaviour
    {
        private const float MIN_SPEED_SCALE = 0.1f;

        /// <summary>How strongly the camera reacts to one clash.</summary>
        [Serializable]
        public sealed class ClashProfile
        {
            [field: Tooltip("Multiplies the camera size at the end of the wind-up. Above 1 is zoomed out.")]
            [field: SerializeField]
            public float ZoomOut { get; private set; } = 1.08f;

            [field: Tooltip("Multiplies the camera size at the end of the shake; the zoom in starts as the wind-up ends. Below 1 is zoomed in.")]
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

        [Header("Impact effects (pooled under VfxRoot)")]
        [Tooltip("Draw order of every impact effect: above the units.")]
        [SerializeField] private int effectSortingOrder = 20;
        [Tooltip("At the clash point when the front units meet.")]
        [SerializeField] private ImpactEffect clashImpact = new ImpactEffect();
        [Tooltip("Over the clash point, or over the target of an ability hit, when the hit kills.")]
        [SerializeField] private ImpactEffect killingBlowImpact = new ImpactEffect();
        [Tooltip("On a unit when its ability triggers.")]
        [SerializeField] private ImpactEffect abilityTriggerEffect = new ImpactEffect();
        [Tooltip("On the target when an ability takes hp from it.")]
        [SerializeField] private ImpactEffect hpLossEffect = new ImpactEffect();
        [Tooltip("On the target when an ability takes atk from it.")]
        [SerializeField] private ImpactEffect atkLossEffect = new ImpactEffect();

        [Header("Lunge dust")]
        [Tooltip("Kicked up behind a unit as it lunges (clash and ability lunges).")]
        [SerializeField] private GroundDust lungeDust = new GroundDust();

        [Header("Clash timing (seconds at x1 speed; they shorten at higher speeds)")]
        [Tooltip("The speed at which the seconds below play as written: the HUD's x1.")]
        [SerializeField, Min(0.1f)] private float referenceStepsPerSecond = 2f;
        [SerializeField, Min(0.01f)] private float windupSeconds = 0.32f;
        [SerializeField, Min(0.01f)] private float lungeSeconds = 0.093f;
        [Tooltip("The camera shakes from the impact.")]
        [SerializeField, Min(0.01f)] private float shakeSeconds = 0.128f;
        [Tooltip("The units are knocked back from the clash point, starting at the impact.")]
        [SerializeField, Min(0.01f)] private float knockbackSeconds = 0.15f;
        [Tooltip("From where the knockback left them back to their slots.")]
        [SerializeField, Min(0.01f)] private float returnSeconds = 0.2f;
        [Tooltip("Wait between the enemy popup and the player popup.")]
        [SerializeField, Min(0f)] private float popupGapSeconds = 0.107f;
        [Tooltip("How long every popup stays. Popups fade on their own: the next step does not wait for them.")]
        [SerializeField, Min(0.01f)] private float popupSeconds = 0.9f;
        [Tooltip("How long the next step waits after the player's popup appears. The camera is back to normal by then.")]
        [SerializeField, Min(0f)] private float settleSeconds = 0.15f;

        [Header("Clash motion")]
        [SerializeField] private float windupDistance = 1.2f;
        [Tooltip("Degrees. Player units tilt to +z, enemies to -z.")]
        [SerializeField] private float windupTilt = 12f;
        [Tooltip("How far from the clash point each unit stops.")]
        [SerializeField] private float contactStandOff = 0.45f;
        [Tooltip("How far the lunge bows sideways, picked at random between x and y for each unit on every clash, to either side.")]
        [SerializeField] private Vector2 arcHeight = new Vector2(0.3f, 1f);
        [Tooltip("How far each unit is knocked back at the impact, against the way it came in (the end of its arc).")]
        [SerializeField, Min(0f)] private float knockbackDistance = 0.8f;
        [Tooltip("Degrees each unit rotates back (leaning away from the hit) during the knockback. Player units turn to +z, enemies to -z.")]
        [SerializeField] private float knockbackTilt = 18f;
        [SerializeField] private Ease knockbackEase = Ease.OutExpo;
        [Tooltip("Ease of the lunge from the wind-up to the clash point.")]
        [SerializeField] private Ease clashLungeEase = Ease.InExpo;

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
        [Tooltip("Ease of a lunge that gives hp or atk to an ally, on the way to it.")]
        [SerializeField] private Ease buffLungeEase = Ease.OutExpo;
        [Tooltip("Ease of a lunge that gives hp or atk to an ally, on the way back.")]
        [SerializeField] private Ease buffReturnEase = Ease.OutBack;

        private readonly List<ImpactEffect> effects = new List<ImpactEffect>();

        /// <summary>The clash timeline: camera zoom and shake, trails, impact, and the pause after.</summary>
        private Tween clashSequence;

        /// <summary>A plain wait the next step must sit out (death flight, ability lunges, reading a callout).</summary>
        private Tween holdTween;

        private ClashProfile profile;
        private UnitView attacker;
        private UnitView target;
        private Vector3 clashPoint;
        private float speedScale = 1f;
        private float repeatScale = 1f;
        private float impactTime;
        private float returnEnd;
        private bool killingClash;
        private float freezeLeft;
        private float timeScaleBeforeFreeze = 1f;
        private bool frozen;
        private bool impactPlayed;

        /// <summary>True from the wind-up until the last popup, the zoom back and the pause after end, and during a hold (death flight, ability lunges, a callout). The board holds its next step until then.</summary>
        public bool IsBusy => BoardClock.IsRunning(clashSequence) || BoardClock.IsRunning(holdTween);

        private void Awake()
        {
            effects.Add(clashImpact);
            effects.Add(killingBlowImpact);
            effects.Add(abilityTriggerEffect);
            effects.Add(hpLossEffect);
            effects.Add(atkLossEffect);

            foreach (var effect in effects)
            {
                effect.CreatePool(vfxRoot, effectSortingOrder);
            }

            lungeDust.CreatePool(vfxRoot);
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

        private void OnDestroy()
        {
            DOTween.Kill(this);
        }

        /// <summary>Above x1 the time shortens with the speed; below it, it stays the same. During a clash it matches the clash, which may be sped up by repeats.</summary>
        public float GetPopupSeconds(float stepsPerSecond)
        {
            return popupSeconds * (BoardClock.IsRunning(clashSequence) ? speedScale : GetSpeedScale(stepsPerSecond));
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
            killingClash = killing;
            clashPoint = (attacker.transform.position + target.transform.position) * 0.5f;

            if (killing)
            {
                ResetRepeats();
            }

            speedScale = GetSpeedScale(stepsPerSecond) * repeatScale;
            repeatScale = Mathf.Max(minRepeatScale, repeatScale * repeatSpeedUp);
            impactPlayed = false;

            var windup = windupSeconds * speedScale;
            var lunge = lungeSeconds * speedScale;
            var shake = shakeSeconds * speedScale;
            var lungeEnd = windup + lunge;
            impactTime = lungeEnd;
            var shakeEnd = lungeEnd + shake;
            returnEnd = lungeEnd + (knockbackSeconds + returnSeconds) * speedScale;
            var zoomEnd = Mathf.Max(shakeEnd, returnEnd + (popupGapSeconds + settleSeconds) * speedScale);
            var pauseAfter = Mathf.Max(0f, Random.Range(profile.PauseAfterSeconds.x, profile.PauseAfterSeconds.y) * speedScale);

            clashSequence?.Kill();
            clashSequence = DOTween.Sequence()
                .Insert(0f, DOVirtual.Float(1f, profile.ZoomOut, windup, cameraFitter.SetZoom).SetEase(Ease.InCubic))
                .InsertCallback(windup, StartClashLunge)
                .InsertCallback(lungeEnd, PlayImpact)
                .Insert(windup, DOVirtual.Float(profile.ZoomOut, profile.ZoomIn, lunge + shake, cameraFitter.SetZoom).SetEase(Ease.OutCubic))
                .Insert(lungeEnd, DOVirtual.Float(0f, 1f, shake, ApplyShake))
                .Insert(shakeEnd, DOVirtual.Float(profile.ZoomIn, 1f, zoomEnd - shakeEnd, cameraFitter.SetZoom).SetEase(Ease.InOutCubic))
                .AppendInterval(pauseAfter)
                .OnBoardClock(this);

            StartClashMove(attacker, windup, lunge);
            StartClashMove(target, windup, lunge);
            SetSimulationSpeed(1f / speedScale);
        }

        /// <summary>Shows a hit from the clash once the units are home: the enemy's first, then the player's.</summary>
        public void PlayAfterClash(UnitView view, Action show)
        {
            var seconds = view.Team == TeamTypeEnum.Enemy ? returnEnd : returnEnd + popupGapSeconds * speedScale;
            BoardClock.After(seconds, () => show(), this);
        }

        /// <summary>Runs action the moment the clash's units meet.</summary>
        public void PlayAtClashImpact(Action action)
        {
            BoardClock.After(impactTime, () => action(), this);
        }

        /// <summary>Runs action after seconds on the board's clock (seconds already scaled to the speed). It is dropped with the battle.</summary>
        public void PlayAfter(float seconds, Action action)
        {
            if (seconds <= 0f)
            {
                action();
                return;
            }

            BoardClock.After(seconds, () => action(), this);
        }

        /// <summary>The effect on a unit whose ability triggers.</summary>
        public void PlayAbilityTrigger(UnitView source, float stepsPerSecond)
        {
            abilityTriggerEffect.Play(source.Animation.transform.position, 1f / GetSpeedScale(stepsPerSecond));
        }

        /// <summary>The source's lunge number order (0 first) at the target, starting after delay (seconds already scaled to the speed): lunges play one after another, and hit runs as this one lands. changed is the hit it carries: a hit that takes hp or atk shows its effect on the target as it lands (and the killing-blow effect if it kills); one that only gives hp or atk is a buff and eases differently. The next step waits until the source is back.</summary>
        public void PlayAbilityLunge(UnitView source, UnitView target, int order, StatChangedCommand changed, float delay, float stepsPerSecond, Action hit)
        {
            var scale = GetSpeedScale(stepsPerSecond);
            var windup = abilityWindupSeconds * scale;
            var lunge = abilityLungeSeconds * scale;
            var hold = abilityHoldSeconds * scale;
            var back = abilityReturnSeconds * scale;
            var start = delay + order * (windup + lunge + hold + back);
            var buff = changed.HpAmount >= 0 && changed.AtkAmount >= 0;

            BoardClock.After(start, () => StartAbilityLunge(source, target, windup, lunge, hold, back, buff, scale), this);
            BoardClock.After(start + windup + lunge, () =>
            {
                PlayHitEffects(target, changed, scale);
                hit();
            }, this);
            Hold(start + windup + lunge + hold + back);
        }

        /// <summary>The effects on a unit an ability takes hp or atk from (none for a buff), plus the killing blow when it dies of it.</summary>
        public void PlayHitEffects(UnitView target, StatChangedCommand changed, float scale)
        {
            var point = target.Animation.transform.position;
            var speed = 1f / scale;

            if (changed.HpAmount < 0)
            {
                hpLossEffect.Play(point, speed);
            }

            if (changed.AtkAmount < 0)
            {
                atkLossEffect.Play(point, speed);
            }

            if (changed.HpAmount < 0 && changed.ResultHp <= 0)
            {
                killingBlowImpact.Play(point, speed);
            }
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

        public void SetPaused(bool paused)
        {
            foreach (var effect in effects)
            {
                effect.SetPaused(paused);
            }

            SetTrailPaused(attacker, paused);
            SetTrailPaused(target, paused);
        }

        /// <summary>Drops anything in progress and puts the camera and time back.</summary>
        public void Stop()
        {
            DOTween.Kill(this);
            clashSequence = null;
            holdTween = null;
            repeatScale = 1f;
            SetTrailEmitting(false);
            attacker = null;
            target = null;
            EndFreeze();

            foreach (var effect in effects)
            {
                effect.Stop();
            }

            lungeDust.Stop();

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

        /// <summary>Aims from where both units are when this lunge starts. A buff eases to the ally and bounces back; the dust kicks up as the lunge leaves.</summary>
        private void StartAbilityLunge(UnitView source, UnitView target, float windup, float lunge, float hold, float back, bool buff, float scale)
        {
            var from = source.transform.position;
            var to = target.transform.position;
            var toTarget = to - from;
            var contact = toTarget.magnitude > abilityStandOff ? to - toTarget.normalized * abilityStandOff : from;
            var tilt = source.Team == TeamTypeEnum.Player ? abilityWindupTilt : -abilityWindupTilt;
            var arc = Random.Range(abilityArcHeight.x, abilityArcHeight.y) * (Random.value < 0.5f ? -1f : 1f);

            if (buff)
            {
                source.Animation.PlayClash(contact, abilityWindupDistance, tilt, arc, windup, lunge, hold, back, buffLungeEase, buffReturnEase);
            }
            else
            {
                source.Animation.PlayClash(contact, abilityWindupDistance, tilt, arc, windup, lunge, hold, back);
            }

            BoardClock.After(windup, () => KickDust(source, toTarget.x >= 0f, scale), this);
        }

        private void KickDust(UnitView view, bool lungingRight, float scale)
        {
            lungeDust.Play(view.Animation.transform.position, lungingRight, scale, this);
        }

        /// <summary>The wind-up ends: trails start and both units kick up dust behind them.</summary>
        private void StartClashLunge()
        {
            SetTrailEmitting(true);
            KickDust(attacker, clashPoint.x >= attacker.transform.position.x, speedScale);
            KickDust(target, clashPoint.x >= target.transform.position.x, speedScale);
        }

        /// <summary>Keeps the board's next step waiting at least this long from now.</summary>
        private void Hold(float seconds)
        {
            if (BoardClock.IsRunning(holdTween) && holdTween.Duration() - holdTween.Elapsed() >= seconds)
            {
                return;
            }

            holdTween?.Kill();
            holdTween = BoardClock.After(seconds, () => { }, this);
        }

        /// <summary>The share of the x1 times that plays at this speed: 1 at x1 and below, less above.</summary>
        public float GetSpeedScale(float stepsPerSecond)
        {
            return Mathf.Clamp(referenceStepsPerSecond / stepsPerSecond, MIN_SPEED_SCALE, 1f);
        }

        private void StartClashMove(UnitView view, float windup, float lunge)
        {
            var position = view.transform.position;
            var contact = clashPoint - (clashPoint - position).normalized * contactStandOff;
            var tilt = view.Team == TeamTypeEnum.Player ? windupTilt : -windupTilt;
            var arc = Random.Range(arcHeight.x, arcHeight.y) * (Random.value < 0.5f ? -1f : 1f);
            var backTilt = view.Team == TeamTypeEnum.Player ? knockbackTilt : -knockbackTilt;
            view.Animation.PlayClashKnockback(contact, windupDistance, tilt, arc, windup, lunge, clashLungeEase, knockbackDistance, backTilt, knockbackSeconds * speedScale, knockbackEase, returnSeconds * speedScale);
        }

        /// <summary>The units meet: the trails stop, the impact plays (with the killing-blow effect on top when the clash kills), and a killing blow freezes the frame.</summary>
        private void PlayImpact()
        {
            impactPlayed = true;
            SetTrailEmitting(false);
            clashImpact.Play(clashPoint, 1f / speedScale);

            if (killingClash)
            {
                killingBlowImpact.Play(clashPoint, 1f / speedScale);
            }

            StartFreeze(profile.FreezeSeconds * speedScale);
        }

        /// <summary>progress runs 0 to 1 over the shake: a swing on z that dies out.</summary>
        private void ApplyShake(float progress)
        {
            var degrees = Mathf.Sin(2f * Mathf.PI * profile.ShakeCycles * progress) * profile.ShakeDegrees * (1f - progress);
            cameraRig.localRotation = Quaternion.Euler(0f, 0f, degrees);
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

        /// <summary>The trails only: the impact effects take their speed when they play.</summary>
        private void SetSimulationSpeed(float speed)
        {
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
