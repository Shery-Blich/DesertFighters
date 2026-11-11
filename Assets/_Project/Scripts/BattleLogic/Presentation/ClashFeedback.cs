using System;
using DG.Tweening;
using DesertFighters.Simulation;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DesertFighters.Presentation
{
    /// <summary>The clash of the two front units: both wind up, lunge along an arc, meet, are knocked back and return, while the camera zooms and shakes and trails and the impact play. Part of BattleFeedback, which binds it to the camera, the effects and the hit-stop. Its random choices are looks only.</summary>
    [Serializable]
    public sealed class ClashFeedback
    {
        [Header("Timing (seconds at x1 speed; they shorten at higher speeds)")]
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

        [Header("Motion")]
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
        [SerializeField] private Ease lungeEase = Ease.InExpo;

        [Header("Camera")]
        [Tooltip("For a clash after which at least one unit dies.")]
        [SerializeField] private ClashProfile killingBlow = new ClashProfile(1.08f, 0.94f, 1.5f, 0.08f, Vector2.zero);
        [Tooltip("For every other clash.")]
        [SerializeField] private ClashProfile regular = new ClashProfile(1.04f, 0.97f, 0.75f, 0f, new Vector2(0.025f, 0.175f));

        private BattleFeedback owner;
        private Transform cameraRig;
        private OrthographicWidthFitter cameraFitter;
        private HitStop hitStop;
        private Tween sequence;
        private ClashProfile profile;
        private UnitView attacker;
        private UnitView target;
        private Vector3 clashPoint;
        private bool killing;
        private bool impactPlayed;
        private float returnEnd;

        /// <summary>True from the wind-up until the zoom back and the pause after end.</summary>
        public bool IsRunning => BoardClock.IsRunning(sequence);

        /// <summary>The share of the x1 times this clash plays at (speed and repeats).</summary>
        public float SpeedScale { get; private set; } = 1f;

        /// <summary>Seconds from the start of the clash to the impact.</summary>
        public float ImpactTime { get; private set; }

        public float PopupSeconds => popupSeconds;

        public void Bind(BattleFeedback feedback, Transform rig, OrthographicWidthFitter fitter, HitStop stop)
        {
            owner = feedback;
            cameraRig = rig;
            cameraFitter = fitter;
            hitStop = stop;
        }

        /// <summary>speedScale is the share of the x1 times to play (speed and repeats). killingClash picks the strong profile.</summary>
        public void Play(UnitView attackingView, UnitView targetView, float speedScale, bool killingClash)
        {
            attacker = attackingView;
            target = targetView;
            killing = killingClash;
            profile = killing ? killingBlow : regular;
            clashPoint = (attacker.transform.position + target.transform.position) * 0.5f;
            SpeedScale = speedScale;
            impactPlayed = false;

            var windup = windupSeconds * speedScale;
            var lunge = lungeSeconds * speedScale;
            var shake = shakeSeconds * speedScale;
            var lungeEnd = windup + lunge;
            ImpactTime = lungeEnd;
            var shakeEnd = lungeEnd + shake;
            returnEnd = lungeEnd + (knockbackSeconds + returnSeconds) * speedScale;
            var zoomEnd = Mathf.Max(shakeEnd, returnEnd + (popupGapSeconds + settleSeconds) * speedScale);
            var pauseAfter = Mathf.Max(0f, Random.Range(profile.PauseAfterSeconds.x, profile.PauseAfterSeconds.y) * speedScale);

            sequence?.Kill();
            sequence = DOTween.Sequence()
                .Insert(0f, DOVirtual.Float(1f, profile.ZoomOut, windup, cameraFitter.SetZoom).SetEase(Ease.InCubic))
                .InsertCallback(windup, StartLunge)
                .InsertCallback(lungeEnd, PlayImpact)
                .Insert(windup, DOVirtual.Float(profile.ZoomOut, profile.ZoomIn, lunge + shake, cameraFitter.SetZoom).SetEase(Ease.OutCubic))
                .Insert(lungeEnd, DOVirtual.Float(0f, 1f, shake, ApplyShake))
                .Insert(shakeEnd, DOVirtual.Float(profile.ZoomIn, 1f, zoomEnd - shakeEnd, cameraFitter.SetZoom).SetEase(Ease.InOutCubic))
                .AppendInterval(pauseAfter)
                .OnBoardClock(owner);

            StartMove(attacker, windup, lunge);
            StartMove(target, windup, lunge);
            ClashTrails.SetSpeed(attacker, 1f / speedScale);
            ClashTrails.SetSpeed(target, 1f / speedScale);
        }

        /// <summary>When a unit's hit shows, in seconds from the start of the clash: once the units are home, the enemy's first, then the player's.</summary>
        public float GetHitDelay(UnitView view)
        {
            return view.Team == TeamTypeEnum.Enemy ? returnEnd : returnEnd + popupGapSeconds * SpeedScale;
        }

        public void SetPaused(bool paused)
        {
            ClashTrails.SetPaused(attacker, paused, impactPlayed);
            ClashTrails.SetPaused(target, paused, impactPlayed);
        }

        /// <summary>Its tweens are the owner's and are killed with it; this stops the trails and puts the camera back.</summary>
        public void Stop()
        {
            sequence = null;
            ClashTrails.SetEmitting(attacker, false);
            ClashTrails.SetEmitting(target, false);
            attacker = null;
            target = null;
            cameraFitter.SetZoom(1f);
            cameraRig.localRotation = Quaternion.identity;
        }

        /// <summary>The wind-up ends: trails start and both units kick up dust behind them.</summary>
        private void StartLunge()
        {
            ClashTrails.SetEmitting(attacker, true);
            ClashTrails.SetEmitting(target, true);
            owner.KickDust(attacker, clashPoint.x >= attacker.transform.position.x, SpeedScale);
            owner.KickDust(target, clashPoint.x >= target.transform.position.x, SpeedScale);
        }

        private void StartMove(UnitView view, float windup, float lunge)
        {
            var position = view.transform.position;
            var contact = clashPoint - (clashPoint - position).normalized * contactStandOff;
            var tilt = view.Team == TeamTypeEnum.Player ? windupTilt : -windupTilt;
            var arc = Random.Range(arcHeight.x, arcHeight.y) * (Random.value < 0.5f ? -1f : 1f);
            var backTilt = view.Team == TeamTypeEnum.Player ? knockbackTilt : -knockbackTilt;
            view.Animation.PlayClashKnockback(contact, windupDistance, tilt, arc, windup, lunge, lungeEase, knockbackDistance, backTilt, knockbackSeconds * SpeedScale, knockbackEase, returnSeconds * SpeedScale);
        }

        /// <summary>The units meet: the trails stop, the impact plays (with the killing-blow effect on top when the clash kills), and a killing blow freezes the frame.</summary>
        private void PlayImpact()
        {
            impactPlayed = true;
            ClashTrails.SetEmitting(attacker, false);
            ClashTrails.SetEmitting(target, false);
            owner.PlayClashImpact(clashPoint, 1f / SpeedScale, killing);
            hitStop.Start(profile.FreezeSeconds * SpeedScale);
        }

        /// <summary>progress runs 0 to 1 over the shake: a swing on z that dies out.</summary>
        private void ApplyShake(float progress)
        {
            var degrees = Mathf.Sin(2f * Mathf.PI * profile.ShakeCycles * progress) * profile.ShakeDegrees * (1f - progress);
            cameraRig.localRotation = Quaternion.Euler(0f, 0f, degrees);
        }
    }
}
