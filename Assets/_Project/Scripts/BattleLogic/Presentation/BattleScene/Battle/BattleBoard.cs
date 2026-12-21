using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using DesertFighters.Audio;
using DesertFighters.Data;
using DesertFighters.Simulation;
using UnityEngine;

namespace DesertFighters.Presentation
{
    public sealed class BattleBoard : MonoBehaviour
    {
        private const float MAX_ANIMATION_SECONDS = 0.6f;
        private const float SETUP_SLIDE_SECONDS = 0.15f;

        public const float MIN_STEPS_PER_SECOND = 0.25f;
        public const float MAX_STEPS_PER_SECOND = 10f;

        [Header("Layout")]
        [Tooltip("Where each player slot is, front slot first. The team can have no more characters than it has anchors.")]
        [SerializeField] private Transform[] playerAnchors;
        [Tooltip("Where each enemy slot is, front slot first. The team can have no more characters than it has anchors.")]
        [SerializeField] private Transform[] enemyAnchors;

        [Header("Pace")]
        [Tooltip("The wait between steps, and the length of their simple animations, as a share of one step at the HUD speed. 0.5 halves the pause between actions; clashes, deaths and ability windows still hold the next step until they end.")]
        [SerializeField, Range(0.1f, 1f)] private float stepLength = 0.5f;

        [Header("Unit views")]
        [Tooltip("The unit prefab. The board creates all its views from it once, on the first setup.")]
        [SerializeField] private UnitView unitViewPrefab;
        [Tooltip("Where the created views are parented.")]
        [SerializeField] private Transform viewsParent;

        [Header("Art")]
        [Tooltip("Sprites and fit settings per character. Optional: without it, or for a character with no entry, units show the tinted placeholder square.")]
        [SerializeField] private CharacterArtCatalog artCatalog;

        [Header("Colors")]
        [Tooltip("Hit text over a player unit, and the hit flash on every unit.")]
        [SerializeField] private Color damageColor = new Color(1f, 0.25f, 0.25f);
        [Tooltip("Hit text over an enemy unit.")]
        [SerializeField] private Color enemyHitColor = Color.white;
        [SerializeField] private Color buffColor = new Color(0.4f, 1f, 0.5f);
        [SerializeField] private Color abilityColor = new Color(1f, 0.9f, 0.4f);

        [Header("Feedback")]
        [SerializeField] private BattleFeedbackController feedback;
        [Tooltip("Show the ability text over a unit when its ability triggers in battle.")]
        [SerializeField] private bool showAbilityWindows;

        private readonly List<UnitView> allViews = new List<UnitView>();
        private float stepsPerSecond = 2f;

        /// <summary>A drag reorders this list, not the views' places in the controller.</summary>
        private readonly List<UnitView> playerSetupOrder = new List<UnitView>();

        /// <summary>The enemy views by slot as the setup shows them. Never reordered.</summary>
        private readonly List<UnitView> enemySetupOrder = new List<UnitView>();

        /// <summary>Fallen units stay on the board behind the living, oldest first, so the latest lies in the last slot.</summary>
        private readonly List<UnitView> playerFallen = new List<UnitView>();
        private readonly List<UnitView> enemyFallen = new List<UnitView>();

        /// <summary>Died this step and not yet sent flying: they fly once their team's new order is known.</summary>
        private readonly List<UnitView> justDied = new List<UnitView>();

        /// <summary>Unit ids by slot, front first, as the last command left them; fallen units leave it when they die.</summary>
        private readonly List<int> playerOrder = new List<int>();
        private readonly List<int> enemyOrder = new List<int>();

        /// <summary>Units that already showed an ability window this battle: their next ones read faster. Looked up only, never iterated.</summary>
        private readonly HashSet<int> unitsShownAbility = new HashSet<int>();

        /// <summary>The team of each unit on the board, by unit id: the effects need it for which way a unit leans. Looked up only, never iterated.</summary>
        private readonly Dictionary<int, TeamTypeEnum> unitTeams = new Dictionary<int, TeamTypeEnum>();
        private readonly Dictionary<int, string> unitCharacterIds = new Dictionary<int, string>();

        /// <summary>This step's ability hits on other units, keyed by (source id, target id): the order of the source's lunge at that target. Looked up only.</summary>
        private readonly Dictionary<(int Source, int Target), int> abilityLunges = new Dictionary<(int Source, int Target), int>();

        private UnitViewsController views;
        private BattleScript script;

        /// <summary>The characters on the board, for what only the presentation shows (ability descriptions).</summary>
        private CharacterRepository characters;
        private int nextCommand;
        private int nextStep;
        private float stepProgress;
        private int clashStep = -1;

        /// <summary>The reading time of this step's last ability window, in real seconds: that ability's hits wait for it.</summary>
        private float abilityDelay;

        private CancellationTokenSource animationSource;
        private CancellationTokenSource playbackSource;

        public event Action<BattleResult> BattleEnded;

        public bool IsPaused { get; private set; }

        public IReadOnlyList<UnitView> PlayerSetupViews => playerSetupOrder;

        public IReadOnlyList<UnitView> EnemySetupViews => enemySetupOrder;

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
            Gizmos.color = TeamColors.PLAYER;
            DrawSlots(playerAnchors);
            Gizmos.color = TeamColors.ENEMY;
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
            allViews.Add(views.LiftView);
        }

        /// <summary>Its battle start redraws both lineups, which looks the same as the setup that may be showing.</summary>
        public void Play(BattleScript battleScript, CharacterRepository repository)
        {
            characters = repository;
            script = battleScript;
            nextCommand = 0;
            nextStep = 0;
            stepProgress = 1f;
            clashStep = -1;
            IsPaused = false;
            CancelSource(ref playbackSource);
            playbackSource = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            PlayAsync(playbackSource.Token).Forget();
        }

        public void Stop()
        {
            CancelSource(ref playbackSource);
            feedback.Stop();
            HideAll();
            script = null;
        }

        /// <summary>Animations run, even if a battle was paused.</summary>
        public void ShowSetup(IReadOnlyList<StartingUnit> startingUnits, CharacterRepository repository)
        {
            characters = repository;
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
            Fill(views.CopyView, unit, TeamTypeEnum.Player, slot, -1);
            views.CopyView.SetPreview(alpha);
            return views.CopyView;
        }

        /// <summary>Puts a new unit in a slot that is already taken, replacing its view's content.</summary>
        public void RefillPlayerSlot(int slot, StartingUnit unit)
        {
            Fill(playerSetupOrder[slot], unit, TeamTypeEnum.Player, slot, unit.UnitId);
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
                    Fill(view, unit, TeamTypeEnum.Player, slot, unit.UnitId);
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

        /// <summary>A character held under the pointer (a sidebar card drag over the board). Move it with its Animation.</summary>
        public UnitView ShowLifted(StartingUnit unit, Vector3 position)
        {
            var view = views.LiftView;
            Fill(view, unit, TeamTypeEnum.Player, 0, -1);
            view.Animation.SetPosition(position);
            return view;
        }

        public void HideLifted()
        {
            views.LiftView.gameObject.SetActive(false);
        }

        /// <summary>Paused, the board starts no new step: the animations of the current one finish, then the battle waits. Ignored when no script is playing (setup).</summary>
        public void SetPaused(bool paused)
        {
            IsPaused = paused && script != null;
        }

        private void HideAll()
        {
            playerSetupOrder.Clear();
            enemySetupOrder.Clear();
            playerFallen.Clear();
            enemyFallen.Clear();
            justDied.Clear();
            playerOrder.Clear();
            enemyOrder.Clear();
            unitsShownAbility.Clear();
            unitTeams.Clear();
            unitCharacterIds.Clear();

            foreach (var view in allViews)
            {
                view.HideAbilities();
                view.gameObject.SetActive(false);
            }
        }

        /// <summary>Runs for as long as the board is enabled: setup slides and drags animate too. Pause does not stop it: what the current step started plays to its end.</summary>
        private async UniTaskVoid AnimateAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                Tick(Time.deltaTime);

                if (await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow())
                {
                    return;
                }
            }
        }

        /// <summary>Plays the script's steps and ends after the last one. A step starts once its time is up and the effects are done (the board waits for them); a pause keeps the next one from starting. Cancelled by Stop, ShowSetup, a new Play and destroy.</summary>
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
                    stepProgress = Mathf.Min(stepProgress + Time.deltaTime * stepsPerSecond / stepLength, 1f);

                    if (stepProgress >= 1f && !feedback.IsBusy)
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
            }
        }

        private void PlayStep(int step)
        {
            var stepSeconds = stepLength / stepsPerSecond;
            abilityLunges.Clear();
            abilityDelay = 0f;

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
                    ShowDied(died);
                    break;
                case TeamRepositionedCommand repositioned:
                    ShowRepositioned(repositioned, duration);
                    break;
            }
        }

        /// <summary>Shows the unit's character in the view at a team's slot. unitId is -1 for a copy that is not a real unit.</summary>
        private void Fill(UnitView view, StartingUnit unit, TeamTypeEnum team, int slot, int unitId)
        {
            var art = FindArt(unit.CharacterId);
            view.transform.position = GetSlotPosition(team, slot);
            view.gameObject.SetActive(true);
            view.Initialize(unitId, unit.DisplayName, FormatClass(unit.Class), team, art, art != null ? artCatalog.UnitHeight : 0f, unit.Hp, unit.Atk, FindAbilities(unit.CharacterId));

            if (unitId >= 0)
            {
                unitTeams[unitId] = team;
                unitCharacterIds[unitId] = unit.CharacterId;
            }
        }

        /// <summary>View i is slot i at the battle start; during the battle units are found by unit id, since deaths move units between slots.</summary>
        private void ShowLineups(IReadOnlyList<StartingUnit> startingUnits)
        {
            feedback.Stop();
            HideAll();

            foreach (var unit in startingUnits)
            {
                var isPlayer = unit.Team == TeamTypeEnum.Player;
                var view = (isPlayer ? views.PlayerViews : views.EnemyViews)[unit.Slot];
                Fill(view, unit, unit.Team, unit.Slot, unit.UnitId);
                GetOrder(unit.Team).Add(unit.UnitId);

                (isPlayer ? playerSetupOrder : enemySetupOrder).Add(view);
            }
        }

        /// <summary>Pulses the unit, plays the trigger effect on it and shows the ability's text in its window. The ability's hits (and the next step) wait while it reads.</summary>
        private void ShowAbility(AbilityTriggeredCommand command, float duration)
        {
            if (TryFindView(command.SourceId, out var view))
            {
                view.Animation.PlayPulse(duration);
                view.Animation.PlayFlash(abilityColor, duration);
                feedback.PlayAbilityTrigger(view, stepsPerSecond);
            }

            feedback.ResetRepeats();

            abilityDelay = 0f;
            var description = view != null ? view.GetAbilityDescription(command.Trigger) : null;

            if (showAbilityWindows && !string.IsNullOrEmpty(description))
            {
                // A unit that already showed an ability this battle reads faster.
                var repeat = !unitsShownAbility.Add(command.SourceId);
                abilityDelay = feedback.HoldFor(view.AbilityWindow.GetReadSeconds(description, repeat), stepsPerSecond);
                view.AbilityWindow.Show(description, abilityDelay);
            }

            QueueAbilityLunges(command);
        }

        /// <summary>Reads ahead to this ability's stat changes (they follow it in the step, up to the next ability): every other unit it reaches gets a lunge, in the order they are hit.</summary>
        private void QueueAbilityLunges(AbilityTriggeredCommand command)
        {
            var order = 0;

            for (var i = nextCommand + 1; i < script.Commands.Count && script.Commands[i].Step == command.Step; i++)
            {
                if (script.Commands[i] is AbilityTriggeredCommand)
                {
                    return;
                }

                if (script.Commands[i] is StatChangedCommand changed && changed.SourceId == command.SourceId && changed.TargetId != command.SourceId
                    && !abilityLunges.ContainsKey((changed.SourceId, changed.TargetId)))
                {
                    abilityLunges[(changed.SourceId, changed.TargetId)] = order;
                    order++;
                }
            }
        }

        private List<int> GetOrder(TeamTypeEnum team)
        {
            return team == TeamTypeEnum.Player ? playerOrder : enemyOrder;
        }

        /// <summary>The two attacks of an exchange share a step and one clash, so the second is skipped.</summary>
        private void ShowAttack(AttackCommand command, float duration)
        {
            if (command.Step != clashStep && TryFindView(command.AttackerId, out var attacker) && TryFindView(command.TargetId, out var target))
            {
                clashStep = command.Step;
                feedback.PlayClash(attacker, GetTeam(attacker), target, stepsPerSecond, StepKillsUnit(command.Step));
            }
        }

        /// <summary>Reads ahead in the step's commands: true when one of its stat changes leaves a unit at 0 hp.</summary>
        private bool StepKillsUnit(int step)
        {
            for (var i = nextCommand; i < script.Commands.Count && script.Commands[i].Step == step; i++)
            {
                if (script.Commands[i] is StatChangedCommand changed && changed.ResultHp <= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private void ShowStatChanged(StatChangedCommand command, float duration)
        {
            if (!TryFindView(command.TargetId, out var view))
            {
                return;
            }

            if (command.Step == clashStep)
            {
                // The red flash lands with the blow; the numbers follow once the units are home.
                if (IsDamage(command))
                {
                    feedback.PlayAtClashImpact(() => view.Animation.PlayHitFlash(damageColor, duration));
                }

                feedback.PlayAfterClash(GetTeam(view), () => ShowStats(view, command, duration, false));
            }
            else if (abilityLunges.TryGetValue((command.SourceId, command.TargetId), out var order) && TryFindView(command.SourceId, out var source))
            {
                abilityLunges.Remove((command.SourceId, command.TargetId));
                feedback.PlayAbilityLunge(source, GetTeam(source), view, order, command, abilityDelay, stepsPerSecond, () => ShowStats(view, command, duration, true));
            }
            else
            {
                feedback.PlayAfter(abilityDelay, () => ShowStats(view, command, duration, true));
            }
        }

        private static bool IsDamage(StatChangedCommand command)
        {
            return command.HpAmount < 0 || command.AtkAmount < 0;
        }

        /// <summary>flashHit: a damaging change flashes the unit red now (false when the flash already played at the blow).</summary>
        private void ShowStats(UnitView view, StatChangedCommand command, float duration, bool flashHit)
        {
            var isDamage = IsDamage(command);
            var textColor = !isDamage ? buffColor : GetTeam(view) == TeamTypeEnum.Enemy ? enemyHitColor : damageColor;
            view.SetStats(command.ResultHp, command.ResultAtk);
            view.ShowPopup(FormatAmount(command.HpAmount, command.AtkAmount), textColor, feedback.GetPopupSeconds(stepsPerSecond));

            if (!isDamage)
            {
                view.Animation.PlayPulse(duration);
            }
            else if (flashHit)
            {
                view.Animation.PlayHitFlash(damageColor, duration);
            }
        }

        private void ShowDied(UnitDiedCommand command)
        {
            feedback.ResetRepeats();

            if (TryFindView(command.UnitId, out var view))
            {
                GetFallen(GetTeam(view)).Add(view);
                justDied.Add(view);
            }
        }

        /// <summary>The living close up from the front; the fallen fill the last slots, the latest in the very last, and the units that just died fly there.</summary>
        private void ShowRepositioned(TeamRepositionedCommand command, float duration)
        {
            var order = GetOrder(command.Team);
            order.Clear();
            order.AddRange(command.OrderedUnitIds);

            for (var slot = 0; slot < command.OrderedUnitIds.Count; slot++)
            {
                if (TryFindView(command.OrderedUnitIds[slot], out var view))
                {
                    view.Animation.MoveTo(GetSlotPosition(command.Team, slot), duration);
                }
            }

            var fallen = GetFallen(command.Team);
            var firstFallenSlot = GetAnchorCount(command.Team) - fallen.Count;

            for (var i = 0; i < fallen.Count; i++)
            {
                var view = fallen[i];
                var slotPosition = GetSlotPosition(command.Team, Mathf.Max(0, firstFallenSlot + i));

                if (justDied.Remove(view))
                {
                    feedback.PlayDeath(view, command.Team, slotPosition, stepsPerSecond);
                    PlayDeathVoice(view, command.Team);
                }
                else
                {
                    view.Animation.MoveTo(feedback.GetDeadPosition(slotPosition), duration);
                }
            }
        }

        private void PlayDeathVoice(UnitView view, TeamTypeEnum team)
        {
            if (unitCharacterIds.TryGetValue(view.UnitId, out var characterId))
            {
                SoundManager.TryPlayVoice(characterId, CharacterVoice.Death, team == TeamTypeEnum.Player);
            }
        }

        private TeamTypeEnum GetTeam(UnitView view)
        {
            return unitTeams.TryGetValue(view.UnitId, out var team) ? team : TeamTypeEnum.Player;
        }

        private List<UnitView> GetFallen(TeamTypeEnum team)
        {
            return team == TeamTypeEnum.Player ? playerFallen : enemyFallen;
        }

        public Vector3 GetSlotPosition(TeamTypeEnum team, int slot)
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

        /// <summary>Null when the board has no characters yet or does not know this one.</summary>
        private IReadOnlyList<AbilityDefinition> FindAbilities(string characterId)
        {
            return characters != null && characters.Contains(characterId) ? characters.Get(characterId).Abilities : null;
        }

        private CharacterArtCatalog.Entry FindArt(string characterId)
        {
            return CharacterArtCatalog.TryFind(artCatalog, characterId, out var entry) ? entry : null;
        }

        private static string FormatClass(CharacterClass? characterClass)
        {
            return characterClass?.ToString() ?? string.Empty;
        }

        /// <summary>No signs: the colour tells a hit from a buff.</summary>
        private static string FormatAmount(int hp, int atk)
        {
            hp = Mathf.Abs(hp);
            atk = Mathf.Abs(atk);

            if (hp != 0 && atk != 0)
            {
                return $"{hp} / {atk} atk";
            }

            return hp != 0 ? $"{hp}" : $"{atk} atk";
        }
    }
}
