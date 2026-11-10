using System;
using System.Collections.Generic;
using DesertFighters.Data;
using DesertFighters.Simulation;
using UnityEngine;
using UnityEngine.Serialization;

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
        [SerializeField, FormerlySerializedAs("teamAColor")] private Color playerColor = new Color(0.35f, 0.6f, 0.95f);
        [SerializeField, FormerlySerializedAs("teamBColor")] private Color enemyColor = new Color(0.95f, 0.45f, 0.4f);
        [Tooltip("Hit text over a player unit, and the hit flash on every unit.")]
        [SerializeField] private Color damageColor = new Color(1f, 0.25f, 0.25f);
        [Tooltip("Hit text over an enemy unit.")]
        [SerializeField] private Color enemyHitColor = Color.white;
        [SerializeField] private Color buffColor = new Color(0.4f, 1f, 0.5f);
        [SerializeField] private Color abilityColor = new Color(1f, 0.9f, 0.4f);

        [Header("Feedback")]
        [SerializeField] private BattleFeedback feedback;
        [Tooltip("Ability windows shown next to a unit's slot when its ability fires. The fight waits while one reads.")]
        [SerializeField] private AbilityCallouts callouts;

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

        /// <summary>Unit id to character id, for the ability text. Looked up only, never iterated.</summary>
        private readonly Dictionary<int, string> characterIds = new Dictionary<int, string>();

        /// <summary>Unit ids by slot, front first, as the last command left them; fallen units leave it when they die.</summary>
        private readonly List<int> playerOrder = new List<int>();
        private readonly List<int> enemyOrder = new List<int>();

        /// <summary>Per unit, its last ability: a unit with several abilities on one trigger fires them in back-to-back steps.</summary>
        private readonly Dictionary<int, (TriggerType Trigger, int Step, int Index)> lastAbilities = new Dictionary<int, (TriggerType Trigger, int Step, int Index)>();

        /// <summary>This step's ability hits on other units, keyed by (source id, target id): the order of the source's lunge at that target. Looked up only.</summary>
        private readonly Dictionary<(int Source, int Target), int> abilityLunges = new Dictionary<(int Source, int Target), int>();

        private UnitViewsController views;
        private CharacterRepository repository;
        private BattleScript script;
        private int nextCommand;
        private int nextStep;
        private float stepProgress;
        private int clashStep = -1;

        /// <summary>The reading time of this step's last ability window, in real seconds: that ability's hits wait for it.</summary>
        private float abilityDelay;

        public event Action<BattleResult> BattleEnded;

        public bool IsPaused { get; private set; }

        public IReadOnlyList<UnitView> PlayerSetupViews => playerSetupOrder;

        public IReadOnlyList<UnitView> EnemySetupViews => enemySetupOrder;

        public float StepsPerSecond
        {
            get => stepsPerSecond;
            set => stepsPerSecond = Mathf.Clamp(value, MIN_STEPS_PER_SECOND, MAX_STEPS_PER_SECOND);
        }

        private void Update()
        {
            if (IsPaused)
            {
                return;
            }

            if (script != null)
            {
                AdvanceSteps(Time.deltaTime);
            }

            Tick(Time.deltaTime);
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
            allViews.Add(views.LiftView);
        }

        /// <summary>Its battle start redraws both lineups, which looks the same as the setup that may be showing. characters is the set the script was run with; it gives the ability texts.</summary>
        public void Play(BattleScript battleScript, CharacterRepository characters)
        {
            script = battleScript;
            repository = characters;
            nextCommand = 0;
            nextStep = 0;
            stepProgress = 1f;
            clashStep = -1;
            IsPaused = false;
        }

        public void Stop()
        {
            feedback.Stop();
            HideAll();
            script = null;
        }

        /// <summary>Animations run, even if a battle was paused.</summary>
        public void ShowSetup(IReadOnlyList<StartingUnit> startingUnits)
        {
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

        /// <summary>A character held under the pointer (a sidebar card drag over the board). Move it with its Animation.</summary>
        public UnitView ShowLifted(StartingUnit unit, Vector3 position)
        {
            var view = views.LiftView;
            Fill(view, TeamTypeEnum.Player, 0, -1, unit.DisplayName, FormatClass(unit.Class), FindArt(unit.CharacterId), unit.Hp, unit.Atk);
            view.Animation.SetPosition(position);
            return view;
        }

        public void HideLifted()
        {
            views.LiftView.gameObject.SetActive(false);
        }

        /// <summary>The ability window of a setup slot, open until HideSlotAbilities.</summary>
        public void ShowSlotAbilities(TeamTypeEnum team, int slot, string text)
        {
            callouts.ShowHeld(team, slot, text);
        }

        public void HideSlotAbilities(TeamTypeEnum team, int slot)
        {
            callouts.Hide(team, slot);
        }

        /// <summary>Ignored when no script is playing (setup).</summary>
        public void SetPaused(bool paused)
        {
            IsPaused = paused && script != null;
            feedback.SetPaused(IsPaused);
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
            characterIds.Clear();
            lastAbilities.Clear();
            callouts.HideAll();

            foreach (var view in allViews)
            {
                view.gameObject.SetActive(false);
            }
        }

        private void Tick(float deltaTime)
        {
            BoardClock.Advance(deltaTime);

            foreach (var view in allViews)
            {
                if (!view.gameObject.activeSelf)
                {
                    continue;
                }

                view.Tick(deltaTime);
            }
        }

        private void AdvanceSteps(float deltaTime)
        {
            if (nextStep >= script.StepCount)
            {
                return;
            }

            stepProgress = Mathf.Min(stepProgress + deltaTime * stepsPerSecond / stepLength, 1f);

            if (stepProgress >= 1f && !feedback.IsBusy)
            {
                stepProgress = 0f;
                PlayStep(nextStep);
                nextStep++;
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

        private void Fill(UnitView view, TeamTypeEnum team, int slot, int unitId, string displayName, string className, CharacterArtCatalog.Entry art, int hp, int atk)
        {
            view.transform.position = GetSlotPosition(team, slot);
            view.gameObject.SetActive(true);
            view.Initialize(unitId, displayName, className, team, team == TeamTypeEnum.Player ? playerColor : enemyColor, art, art != null ? artCatalog.UnitHeight : 0f, hp, atk);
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
                Fill(view, unit.Team, unit.Slot, unit.UnitId, unit.DisplayName, FormatClass(unit.Class), FindArt(unit.CharacterId), unit.Hp, unit.Atk);
                characterIds[unit.UnitId] = unit.CharacterId;
                GetOrder(unit.Team).Add(unit.UnitId);

                (isPlayer ? playerSetupOrder : enemySetupOrder).Add(view);
            }
        }

        /// <summary>Pulses the unit, plays the trigger effect on it and shows the ability's text next to its slot. The ability's hits (and the next step) wait while it reads.</summary>
        private void ShowAbility(AbilityTriggeredCommand command, float duration)
        {
            if (TryFindView(command.SourceId, out var view))
            {
                view.Animation.PlayPulse(duration);
                view.Animation.PlayFlash(abilityColor, duration);
                feedback.PlayAbilityTrigger(view, stepsPerSecond);
            }

            feedback.ResetRepeats();

            var repeat = lastAbilities.ContainsKey(command.SourceId);
            abilityDelay = 0f;

            if (TryDescribeAbility(command, out var text) && TryGetSlot(command.SourceId, out var team, out var slot))
            {
                abilityDelay = feedback.HoldFor(callouts.GetReadSeconds(text, repeat), stepsPerSecond);
                callouts.Show(team, slot, text, abilityDelay);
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

        /// <summary>The command names only the trigger, so the ability is the unit's first on that trigger, or its next one when the last step fired the one before.</summary>
        private bool TryDescribeAbility(AbilityTriggeredCommand command, out string text)
        {
            text = null;

            if (repository == null || !characterIds.TryGetValue(command.SourceId, out var characterId) || !repository.Contains(characterId))
            {
                return false;
            }

            var index = lastAbilities.TryGetValue(command.SourceId, out var last) && last.Trigger == command.Trigger && last.Step == command.Step - 1 ? last.Index + 1 : 0;
            lastAbilities[command.SourceId] = (command.Trigger, command.Step, index);
            var matches = 0;

            foreach (var ability in repository.Get(characterId).Abilities)
            {
                if (ability.Trigger != command.Trigger)
                {
                    continue;
                }

                // Past the last match, the last one is shown.
                text = AbilityText.Describe(ability);

                if (matches == index)
                {
                    break;
                }

                matches++;
            }

            return text != null;
        }

        private bool TryGetSlot(int unitId, out TeamTypeEnum team, out int slot)
        {
            team = TeamTypeEnum.Player;
            slot = playerOrder.IndexOf(unitId);

            if (slot < 0)
            {
                team = TeamTypeEnum.Enemy;
                slot = enemyOrder.IndexOf(unitId);
            }

            return slot >= 0;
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
                feedback.PlayClash(attacker, target, stepsPerSecond, StepKillsUnit(command.Step));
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

                feedback.PlayAfterClash(view, () => ShowStats(view, command, duration, false));
            }
            else if (abilityLunges.TryGetValue((command.SourceId, command.TargetId), out var order) && TryFindView(command.SourceId, out var source))
            {
                abilityLunges.Remove((command.SourceId, command.TargetId));
                feedback.PlayAbilityLunge(source, view, order, command, abilityDelay, stepsPerSecond, () => ShowStats(view, command, duration, true));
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
            var textColor = !isDamage ? buffColor : view.Team == TeamTypeEnum.Enemy ? enemyHitColor : damageColor;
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
                GetFallen(view.Team).Add(view);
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
                    feedback.PlayDeath(view, slotPosition, stepsPerSecond);
                }
                else
                {
                    view.Animation.MoveTo(feedback.GetDeadPosition(slotPosition), duration);
                }
            }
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

        private CharacterArtCatalog.Entry FindArt(string characterId)
        {
            return artCatalog != null && artCatalog.TryGetEntry(characterId, out var entry) ? entry : null;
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
