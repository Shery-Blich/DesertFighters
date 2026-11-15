using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using DesertFighters.Data;
using DesertFighters.Simulation;
using UnityEngine;
using UnityEngine.Serialization;

namespace DesertFighters.Presentation
{
    public sealed class BattleBoard : MonoBehaviour
    {
        private const float MAX_ANIMATION_SECONDS = 0.6f;
        private const float POPUP_SECONDS = 0.9f;
        private const float SETUP_SLIDE_SECONDS = 0.15f;

        public const float MIN_STEPS_PER_SECOND = 0.25f;
        public const float MAX_STEPS_PER_SECOND = 10f;

        [Header("Layout")]
        [Tooltip("Where each player slot is, front slot first. The team can have no more characters than it has anchors.")]
        [SerializeField] private Transform[] playerAnchors;
        [Tooltip("Where each enemy slot is, front slot first. The team can have no more characters than it has anchors.")]
        [SerializeField] private Transform[] enemyAnchors;

        [Header("Unit views")]
        [Tooltip("The unit prefab. The board creates all its views from it once, on the first setup.")]
        [SerializeField] private UnitView unitViewPrefab;
        [Tooltip("Where the created views are parented.")]
        [SerializeField] private Transform viewsParent;

        [Header("Art")]
        [Tooltip("Sprites and fit settings per character. Optional: without it, or for a character with no entry, units show the tinted placeholder square.")]
        [SerializeField] private CharacterArtCatalog artCatalog;

        [Header("Colors")]
        [SerializeField, FormerlySerializedAs("teamAColor")] private Color playerColor = new Color(0.35f, 0.6f, 0.95f);
        [SerializeField, FormerlySerializedAs("teamBColor")] private Color enemyColor = new Color(0.95f, 0.45f, 0.4f);
        [SerializeField] private Color damageColor = new Color(1f, 0.25f, 0.25f);
        [SerializeField] private Color buffColor = new Color(0.4f, 1f, 0.5f);
        [SerializeField] private Color abilityColor = new Color(1f, 0.9f, 0.4f);

        private readonly List<UnitView> allViews = new List<UnitView>();
        private float stepsPerSecond = 2f;

        /// <summary>A drag reorders this list, not the views' places in the controller.</summary>
        private readonly List<UnitView> playerSetupOrder = new List<UnitView>();

        private UnitViewsController views;
        private BattleScript script;
        private int nextCommand;
        private int nextStep;
        private float stepProgress;
        private CancellationTokenSource animationSource;
        private CancellationTokenSource playbackSource;

        public event Action<BattleResult> BattleEnded;

        public bool IsPaused { get; private set; }

        public IReadOnlyList<UnitView> PlayerSetupViews => playerSetupOrder;

        public float StepsPerSecond
        {
            get => stepsPerSecond;
            set => stepsPerSecond = Mathf.Clamp(value, MIN_STEPS_PER_SECOND, MAX_STEPS_PER_SECOND);
        }

        private void OnEnable()
        {
            animationSource = new CancellationTokenSource();
            AnimateAsync(animationSource.Token).Forget();
        }

        private void OnDisable()
        {
            CancelSource(ref animationSource);
            CancelSource(ref playbackSource);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = playerColor;
            DrawSlots(playerAnchors);
            Gizmos.color = enemyColor;
            DrawSlots(enemyAnchors);
        }

        public int GetAnchorCount(TeamTypeEnum team)
        {
            var anchors = GetAnchors(team);

            return anchors?.Length ?? 0;
        }

        public string ValidateLayout()
        {
            return ValidateTeamLayout(TeamTypeEnum.Player, "Player team") ?? ValidateTeamLayout(TeamTypeEnum.Enemy, "Enemy team");
        }

        private string ValidateTeamLayout(TeamTypeEnum team, string teamName)
        {
            var anchors = GetAnchors(team);

            for (var i = 0; i < anchors.Length; i++)
            {
                if (anchors[i] == null)
                {
                    return $"{teamName} position anchor {i} is not assigned.";
                }
            }

            return null;
        }

        public void CreateViews()
        {
            if (views != null)
            {
                return;
            }

            views = new UnitViewsController(unitViewPrefab, viewsParent, GetAnchorCount(TeamTypeEnum.Player), GetAnchorCount(TeamTypeEnum.Enemy));
            allViews.AddRange(views.PlayerViews);
            allViews.AddRange(views.EnemyViews);
            allViews.Add(views.CopyView);
        }

        /// <summary>Its battle start redraws both lineups, which looks the same as the setup that may be showing.</summary>
        public void Play(BattleScript battleScript)
        {
            script = battleScript;
            nextCommand = 0;
            nextStep = 0;
            stepProgress = 1f;
            IsPaused = false;
            CancelSource(ref playbackSource);
            playbackSource = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            PlayAsync(playbackSource.Token).Forget();
        }

        public void Stop()
        {
            CancelSource(ref playbackSource);
            HideAll();
            script = null;
        }

        /// <summary>Animations run, even if a battle was paused.</summary>
        public void ShowSetup(IReadOnlyList<StartingUnit> startingUnits)
        {
            CancelSource(ref playbackSource);
            script = null;
            IsPaused = false;
            ShowLineups(startingUnits);
        }

        public Vector3 GetPlayerSlotPosition(int slot)
        {
            return GetSlotPosition(TeamTypeEnum.Player, slot);
        }

        /// <summary>Positions are not changed.</summary>
        public void ReorderPlayerSetup(int from, int to)
        {
            var view = playerSetupOrder[from];
            playerSetupOrder.RemoveAt(from);
            playerSetupOrder.Insert(to, view);
        }

        /// <summary>The ghost of a character at a slot, from its data (the unit may not be on the board).</summary>
        public UnitView ShowCopy(StartingUnit unit, int slot, float alpha)
        {
            Fill(views.CopyView, TeamTypeEnum.Player, slot, -1, unit.DisplayName, FormatClass(unit.Class), FindArt(unit.CharacterId), unit.Hp, unit.Atk);
            views.CopyView.SetPreview(alpha);
            return views.CopyView;
        }

        /// <summary>Puts a new unit in a slot that is already taken, replacing its view's content.</summary>
        public void RefillPlayerSlot(int slot, StartingUnit unit)
        {
            Fill(playerSetupOrder[slot], TeamTypeEnum.Player, slot, unit.UnitId, unit.DisplayName, FormatClass(unit.Class), FindArt(unit.CharacterId), unit.Hp, unit.Atk);
        }

        /// <summary>Hides the slot's view and slides the units behind it forward.</summary>
        public void RemovePlayerSlot(int slot)
        {
            var view = playerSetupOrder[slot];
            playerSetupOrder.RemoveAt(slot);
            view.gameObject.SetActive(false);

            for (var i = slot; i < playerSetupOrder.Count; i++)
            {
                playerSetupOrder[i].Animation.MoveTo(GetPlayerSlotPosition(i), SETUP_SLIDE_SECONDS);
            }
        }

        /// <summary>Shows the unit in the next free slot, in a view that is hidden. The views are never created here.</summary>
        public void AppendPlayerSetup(StartingUnit unit)
        {
            var slot = playerSetupOrder.Count;

            foreach (var view in views.PlayerViews)
            {
                if (!view.gameObject.activeSelf)
                {
                    Fill(view, TeamTypeEnum.Player, slot, unit.UnitId, unit.DisplayName, FormatClass(unit.Class), FindArt(unit.CharacterId), unit.Hp, unit.Atk);
                    playerSetupOrder.Add(view);
                    return;
                }
            }
        }

        /// <summary>Hides a setup unit while a dragged card hovers its slot, or shows it again.</summary>
        public void PreviewHidden(int slot, bool hidden)
        {
            playerSetupOrder[slot].gameObject.SetActive(!hidden);
        }

        public void HideCopy()
        {
            views.CopyView.gameObject.SetActive(false);
        }

        /// <summary>Ignored when no script is playing (setup).</summary>
        public void SetPaused(bool paused)
        {
            IsPaused = paused && script != null;
        }

        private void HideAll()
        {
            playerSetupOrder.Clear();

            foreach (var view in allViews)
            {
                view.gameObject.SetActive(false);
            }
        }

        /// <summary>Runs for as long as the board is enabled: setup slides and drags animate too. A pause freezes it.</summary>
        private async UniTaskVoid AnimateAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                if (!IsPaused)
                {
                    Tick(Time.deltaTime);
                }

                if (await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow())
                {
                    return;
                }
            }
        }

        /// <summary>Plays the script's steps and ends after the last one. Cancelled by Stop, ShowSetup, a new Play and destroy.</summary>
        private async UniTaskVoid PlayAsync(CancellationToken token)
        {
            if (await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow())
            {
                return;
            }

            while (nextStep < script.StepCount)
            {
                if (!IsPaused)
                {
                    stepProgress = Mathf.Min(stepProgress + Time.deltaTime * stepsPerSecond, 1f);

                    if (stepProgress >= 1f)
                    {
                        stepProgress = 0f;
                        PlayStep(nextStep);
                        nextStep++;
                    }
                }

                if (token.IsCancellationRequested || await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow())
                {
                    return;
                }
            }
        }

        private static void CancelSource(ref CancellationTokenSource source)
        {
            if (source == null)
            {
                return;
            }

            source.Cancel();
            source.Dispose();
            source = null;
        }

        private void Tick(float deltaTime)
        {
            foreach (var view in allViews)
            {
                if (!view.gameObject.activeSelf)
                {
                    continue;
                }

                view.Tick(deltaTime);

                if (view.IsFinished)
                {
                    view.gameObject.SetActive(false);
                }
            }
        }

        private void PlayStep(int step)
        {
            var stepSeconds = 1f / stepsPerSecond;

            while (nextCommand < script.Commands.Count && script.Commands[nextCommand].Step == step)
            {
                var command = script.Commands[nextCommand];
                Apply(command, stepSeconds);
                nextCommand++;

                if (command is BattleEndedCommand ended)
                {
                    BattleEnded?.Invoke(ended.Result);
                }
            }
        }

        private void Apply(BattleCommand command, float stepSeconds)
        {
            var duration = Mathf.Min(stepSeconds * 0.8f, MAX_ANIMATION_SECONDS);

            switch (command)
            {
                case BattleStartedCommand started:
                    ShowLineups(started.Units);
                    break;
                case AbilityTriggeredCommand ability:
                    ShowAbility(ability, duration);
                    break;
                case AttackCommand attack:
                    ShowAttack(attack, duration);
                    break;
                case StatChangedCommand changed:
                    ShowStatChanged(changed, duration);
                    break;
                case UnitDiedCommand died:
                    ShowDied(died, duration);
                    break;
                case TeamRepositionedCommand repositioned:
                    ShowRepositioned(repositioned, duration);
                    break;
            }
        }

        private void Fill(UnitView view, TeamTypeEnum team, int slot, int unitId, string displayName, string className, CharacterArtCatalog.Entry art, int hp, int atk)
        {
            view.transform.position = GetSlotPosition(team, slot);
            view.gameObject.SetActive(true);
            view.Initialize(unitId, displayName, className, team, team == TeamTypeEnum.Player ? playerColor : enemyColor, art, art != null ? artCatalog.UnitHeight : 0f, hp, atk);
        }

        /// <summary>View i is slot i at the battle start; during the battle units are found by unit id, since deaths move units between slots.</summary>
        private void ShowLineups(IReadOnlyList<StartingUnit> startingUnits)
        {
            HideAll();

            foreach (var unit in startingUnits)
            {
                var isPlayer = unit.Team == TeamTypeEnum.Player;
                var view = (isPlayer ? views.PlayerViews : views.EnemyViews)[unit.Slot];
                Fill(view, unit.Team, unit.Slot, unit.UnitId, unit.DisplayName, FormatClass(unit.Class), FindArt(unit.CharacterId), unit.Hp, unit.Atk);

                if (isPlayer)
                {
                    playerSetupOrder.Add(view);
                }
            }
        }

        private void ShowAbility(AbilityTriggeredCommand command, float duration)
        {
            if (TryFindView(command.SourceId, out var view))
            {
                view.Animation.PlayPulse(duration);
                view.Animation.PlayFlash(abilityColor, duration);
            }
        }

        private void ShowAttack(AttackCommand command, float duration)
        {
            if (TryFindView(command.AttackerId, out var attacker) && TryFindView(command.TargetId, out var target))
            {
                attacker.Animation.PlayLunge(target.transform.position, duration);
            }
        }

        private void ShowStatChanged(StatChangedCommand command, float duration)
        {
            if (!TryFindView(command.TargetId, out var view))
            {
                return;
            }

            var isDamage = command.HpAmount < 0 || command.AtkAmount < 0;
            var color = isDamage ? damageColor : buffColor;
            view.SetStats(command.ResultHp, command.ResultAtk);
            view.ShowPopup(FormatAmount(command.HpAmount, command.AtkAmount), color, POPUP_SECONDS);

            if (isDamage)
            {
                view.Animation.PlayFlash(color, duration);
            }
            else
            {
                view.Animation.PlayPulse(duration);
            }
        }

        private void ShowDied(UnitDiedCommand command, float duration)
        {
            if (TryFindView(command.UnitId, out var view))
            {
                view.Animation.PlayDeath(duration);
            }
        }

        private void ShowRepositioned(TeamRepositionedCommand command, float duration)
        {
            for (var slot = 0; slot < command.OrderedUnitIds.Count; slot++)
            {
                if (TryFindView(command.OrderedUnitIds[slot], out var view))
                {
                    view.Animation.MoveTo(GetSlotPosition(command.Team, slot), duration);
                }
            }
        }

        private Vector3 GetSlotPosition(TeamTypeEnum team, int slot)
        {
            return GetAnchors(team)[slot].position;
        }

        private Transform[] GetAnchors(TeamTypeEnum team)
        {
            return team == TeamTypeEnum.Player ? playerAnchors : enemyAnchors;
        }

        private bool TryFindView(int unitId, out UnitView view)
        {
            for (var i = 0; i < allViews.Count; i++)
            {
                var candidate = allViews[i];

                if (candidate.gameObject.activeSelf && candidate.UnitId == unitId)
                {
                    view = candidate;
                    return true;
                }
            }

            view = null;
            return false;
        }

        private static void DrawSlots(Transform[] anchors)
        {
            if (anchors == null)
            {
                return;
            }

            foreach (var anchor in anchors)
            {
                if (anchor != null)
                {
                    Gizmos.DrawWireSphere(anchor.position, 0.5f);
                }
            }
        }

        private CharacterArtCatalog.Entry FindArt(string characterId)
        {
            return artCatalog != null && artCatalog.TryGetEntry(characterId, out var entry) ? entry : null;
        }

        private static string FormatClass(CharacterClass? characterClass)
        {
            return characterClass?.ToString() ?? string.Empty;
        }

        private static string FormatAmount(int hp, int atk)
        {
            if (hp != 0 && atk != 0)
            {
                return $"{hp:+0;-0} / {atk:+0;-0} atk";
            }

            return hp != 0 ? $"{hp:+0;-0}" : $"{atk:+0;-0} atk";
        }
    }
}
