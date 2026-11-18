using System;
using System.Collections.Generic;
using DG.Tweening;
using DesertFighters.Simulation;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>VFX and camera juice; its tweens and delays target it, so Stop drops them all. It holds the effect pools and the timing shared by its parts: the clash (ClashFeedbackAnimation), ability lunges (AbilityLungeFeedbackAnimation), deaths (DeathFeedbackAnimation) and the hit-stop (FreezeFrameOnImpact). Its random choices are looks only; they never touch the simulation.</summary>
    public sealed class BattleFeedbackController : MonoBehaviour
    {
        private const float MIN_SPEED_SCALE = 0.1f;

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
        [SerializeField] private PooledParticleEffect clashImpact = new PooledParticleEffect();
        [Tooltip("Over the clash point, or over the target of an ability hit, when the hit kills.")]
        [SerializeField] private PooledParticleEffect killingBlowImpact = new PooledParticleEffect();
        [Tooltip("On a unit when its ability triggers.")]
        [SerializeField] private PooledParticleEffect abilityTriggerEffect = new PooledParticleEffect();
        [Tooltip("On the target when an ability takes hp from it.")]
        [SerializeField] private PooledParticleEffect hpLossEffect = new PooledParticleEffect();
        [Tooltip("On the target when an ability takes atk from it.")]
        [SerializeField] private PooledParticleEffect atkLossEffect = new PooledParticleEffect();

        [Header("Lunge dust (pooled under VfxRoot)")]
        [Tooltip("Kicked up behind a unit as it lunges (clash and ability lunges). A prefab drawn for a unit lunging right, placed at the unit's centre; it is mirrored for a unit lunging left.")]
        [SerializeField] private PooledParticleEffect lungeDust = new PooledParticleEffect();
        [Tooltip("Draw order of the dust: below 0 is behind the units.")]
        [SerializeField] private int dustSortingOrder = -1;

        [Header("Speed")]
        [Tooltip("The speed at which the seconds of every part play as written: the HUD's x1.")]
        [SerializeField, Min(0.1f)] private float referenceStepsPerSecond = 2f;
        [Tooltip("Each clash in a row with nothing else happening plays this share of the last one's length: 0.85 is 15% quicker every time. An ability or a death sets it back to normal.")]
        [SerializeField, Range(0.5f, 1f)] private float repeatSpeedUp = 0.85f;
        [Tooltip("The shortest a repeated clash gets, as a share of its normal length (popups and the pause after included).")]
        [SerializeField, Range(0.1f, 1f)] private float minRepeatScale = 0.4f;

        [Header("Parts")]
        [SerializeField] private ClashFeedbackAnimation clash = new ClashFeedbackAnimation();
        [SerializeField] private AbilityLungeFeedbackAnimation abilityLunge = new AbilityLungeFeedbackAnimation();
        [SerializeField] private DeathFeedbackAnimation death = new DeathFeedbackAnimation();

        private readonly List<PooledParticleEffect> effects = new List<PooledParticleEffect>();
        private readonly FreezeFrameOnImpact hitStop = new FreezeFrameOnImpact();

        /// <summary>A plain wait the next step must sit out (death flight, ability lunges, reading a callout).</summary>
        private Tween holdTween;

        private float repeatScale = 1f;

        /// <summary>True during a clash (until the last popup, the zoom back and the pause after end) and during a hold (death flight, ability lunges, a callout). The board holds its next step until then.</summary>
        public bool IsBusy => clash.IsRunning || (holdTween != null && holdTween.IsActive() && !holdTween.IsComplete());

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

            lungeDust.CreatePool(vfxRoot, dustSortingOrder);
            effects.Add(lungeDust);
            clash.Bind(this, cameraRig, cameraFitter, hitStop);
        }

        private void OnDisable()
        {
            hitStop.End();
        }

        private void OnDestroy()
        {
            DOTween.Kill(this);
            hitStop.End();
        }

        /// <summary>The share of the x1 times that plays at this speed: 1 at x1 and below, less above.</summary>
        public float GetSpeedScale(float stepsPerSecond)
        {
            return Mathf.Clamp(referenceStepsPerSecond / stepsPerSecond, MIN_SPEED_SCALE, 1f);
        }

        /// <summary>Above x1 the time shortens with the speed; below it, it stays the same. During a clash it matches the clash, which may be sped up by repeats.</summary>
        public float GetPopupSeconds(float stepsPerSecond)
        {
            return clash.PopupSeconds * (clash.IsRunning ? clash.SpeedScale : GetSpeedScale(stepsPerSecond));
        }

        /// <summary>Something changed (an ability, a death): the next clash plays at its full length again.</summary>
        public void ResetRepeats()
        {
            repeatScale = 1f;
        }

        /// <summary>Both front units wind up, meet, and return; their hits follow. killing picks the strong profile and always plays at full length; each clash in a row after it plays quicker.</summary>
        public void PlayClash(UnitView attacker, TeamTypeEnum attackerTeam, UnitView target, float stepsPerSecond, bool killing)
        {
            if (killing)
            {
                ResetRepeats();
            }

            var speedScale = GetSpeedScale(stepsPerSecond) * repeatScale;
            repeatScale = Mathf.Max(minRepeatScale, repeatScale * repeatSpeedUp);
            clash.Play(attacker, attackerTeam, target, speedScale, killing);
        }

        /// <summary>Shows a hit from the clash once the units are home: the enemy's first, then the player's.</summary>
        public void PlayAfterClash(TeamTypeEnum team, Action show)
        {
            DOVirtual.DelayedCall(clash.GetHitDelay(team), () => show(), false).SetTarget(this);
        }

        /// <summary>Runs action the moment the clash's units meet.</summary>
        public void PlayAtClashImpact(Action action)
        {
            DOVirtual.DelayedCall(clash.ImpactTime, () => action(), false).SetTarget(this);
        }

        /// <summary>Runs action after seconds of game time (already scaled to the speed; the hit-stop holds it). It is dropped with the battle.</summary>
        public void PlayAfter(float seconds, Action action)
        {
            if (seconds <= 0f)
            {
                action();
                return;
            }

            DOVirtual.DelayedCall(seconds, () => action(), false).SetTarget(this);
        }

        /// <summary>The effect on a unit whose ability triggers.</summary>
        public void PlayAbilityTrigger(UnitView source, float stepsPerSecond)
        {
            abilityTriggerEffect.Play(source.Animation.transform.position, 1f / GetSpeedScale(stepsPerSecond));
        }

        /// <summary>The source's lunge number order at the target, after delay (seconds already scaled); hit runs as it lands. The next step waits until the source is back. See AbilityLungeFeedbackAnimation.</summary>
        public void PlayAbilityLunge(UnitView source, TeamTypeEnum sourceTeam, UnitView target, int order, StatChangedCommand changed, float delay, float stepsPerSecond, Action hit)
        {
            Hold(abilityLunge.Play(this, source, sourceTeam, target, order, changed, delay, GetSpeedScale(stepsPerSecond), hit));
        }

        /// <summary>The effects on a unit an ability takes hp or atk from (none for a buff), plus the killing blow when it dies of it.</summary>
        public void PlayHitEffects(UnitView target, StatChangedCommand changed, float speedScale)
        {
            var point = target.Animation.transform.position;
            var speed = 1f / speedScale;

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

        /// <summary>The clash impact at the point, with the killing-blow effect on top when the clash kills.</summary>
        public void PlayClashImpact(Vector3 point, float speed, bool killing)
        {
            clashImpact.Play(point, speed);

            if (killing)
            {
                killingBlowImpact.Play(point, speed);
            }
        }

        /// <summary>Dust behind a unit as it lunges.</summary>
        public void KickDust(UnitView view, bool lungingRight, float speedScale)
        {
            lungeDust.Play(view.Animation.transform.position, 1f / speedScale, !lungingRight);
        }

        /// <summary>The unit tumbles to its place at the back (slotPosition) and stays there on its side. The next step waits for it.</summary>
        public void PlayDeath(UnitView view, TeamTypeEnum team, Vector3 slotPosition, float stepsPerSecond)
        {
            Hold(death.Play(view, team, slotPosition, GetSpeedScale(stepsPerSecond)));
        }

        /// <summary>Where a fallen unit is sent when a later death pushes it forward.</summary>
        public Vector3 GetDeadPosition(Vector3 slotPosition)
        {
            return death.GetDeadPosition(slotPosition);
        }

        /// <summary>Drops anything in progress and puts the camera and time back.</summary>
        public void Stop()
        {
            DOTween.Kill(this);
            holdTween = null;
            repeatScale = 1f;
            clash.Stop();
            hitStop.End();

            foreach (var effect in effects)
            {
                effect.Stop();
            }
        }

        /// <summary>Keeps the board's next step waiting for secondsAtX1, shortened above x1 like everything else. Returns the real wait.</summary>
        public float HoldFor(float secondsAtX1, float stepsPerSecond)
        {
            var seconds = secondsAtX1 * GetSpeedScale(stepsPerSecond);
            Hold(seconds);
            return seconds;
        }

        /// <summary>Keeps the board's next step waiting at least this long from now.</summary>
        private void Hold(float seconds)
        {
            if ((holdTween != null && holdTween.IsActive() && !holdTween.IsComplete()) && holdTween.Duration() - holdTween.Elapsed() >= seconds)
            {
                return;
            }

            holdTween?.Kill();
            holdTween = DOVirtual.DelayedCall(seconds, () => { }, false).SetTarget(this);
        }
    }
}
