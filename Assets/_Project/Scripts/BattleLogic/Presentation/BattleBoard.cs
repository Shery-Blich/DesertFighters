using System;
using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;
using DesertFighters.Simulation;
using UnityEngine;
using UnityEngine.Serialization;

namespace DesertFighters.Presentation
{
    /// <summary>Shows the lineups before a battle (setup), plays a BattleScript step by step and turns its commands into visuals: moves and animates unit views. Contains no rules; it only shows the values commands carry, at the chosen game speed.</summary>
    public sealed class BattleBoard : MonoBehaviour
    {
        private const float MAX_ANIMATION_SECONDS = 0.6f;
        private const float POPUP_SECONDS = 0.9f;

        public const float MIN_STEPS_PER_SECOND = 0.25f;
        public const float MAX_STEPS_PER_SECOND = 10f;

        [Header("Playback")]
        [SerializeField, Range(MIN_STEPS_PER_SECOND, MAX_STEPS_PER_SECOND)] private float stepsPerSecond = 1.5f;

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

        /// <summary>Every unit view, so ticking, hiding and finding a unit go through one list.</summary>
        private readonly List<UnitView> allViews = new List<UnitView>();

        /// <summary>The player's views in slot order while the lineup is shown for arranging. A drag reorders this list, not the views' places in the controller.</summary>
        private readonly List<UnitView> playerSetupOrder = new List<UnitView>();

        private UnitViewsController views;
        private BattleScript script;
        private int nextCommand;
        private int nextStep;
        private float stepProgress;

        public event Action<BattleResult> BattleEnded;

        public bool IsPaused { get; private set; }

        /// <summary>The player's setup views, front slot first.</summary>
        public IReadOnlyList<UnitView> PlayerSetupViews => playerSetupOrder;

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

        /// <summary>The number of position anchors of the team: the most characters it can show.</summary>
        public int GetAnchorCount(TeamTypeEnum team)
        {
            var anchors = GetAnchors(team);

            return anchors?.Length ?? 0;
        }

        /// <summary>Checks that no anchor is missing. Returns a plain message for the first problem, or null when the layout is fine. How many characters fit is the simulation's limit, which is each team's anchor count.</summary>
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

        /// <summary>Creates the unit views, once: a view per anchor on each side plus one extra player view. Later calls do nothing. Called before the first setup or battle.</summary>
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

        /// <summary>Starts playing the script from its first step. Its battle start shows both lineups again at their slots, which looks the same as the setup that may be showing.</summary>
        public void Play(BattleScript battleScript)
        {
            script = battleScript;
            nextCommand = 0;
            nextStep = 0;
            stepProgress = 1f;
            IsPaused = false;
        }

        /// <summary>Stops playback and clears the board.</summary>
        public void Stop()
        {
            HideAll();
            script = null;
        }

        /// <summary>Clears the board and shows both lineups at their slots, front first, taken from the battle start of a script. The script is not played. Animations run, even if a battle was paused.</summary>
        public void ShowSetup(BattleScript setupScript)
        {
            script = null;
            IsPaused = false;
            ShowLineups(setupScript.Commands.OfType<BattleStartedCommand>().First());
        }

        /// <summary>The world position of a player slot.</summary>
        public Vector3 GetPlayerSlotPosition(int slot)
        {
            return GetSlotPosition(TeamTypeEnum.Player, slot);
        }

        /// <summary>Moves a player setup view to a new place in the slot order, shifting those in between. Positions are not changed.</summary>
        public void ReorderPlayerSetup(int from, int to)
        {
            var view = playerSetupOrder[from];
            playerSetupOrder.RemoveAt(from);
            playerSetupOrder.Insert(to, view);
        }

        /// <summary>Shows a semi-transparent copy of a player unit at a slot, in the copy view.</summary>
        public UnitView ShowCopy(UnitView source, int slot, float alpha)
        {
            Fill(views.CopyView, TeamTypeEnum.Player, slot, -1, source.DisplayName, source.ClassName, source.Art, source.Hp, source.Atk);
            views.CopyView.SetPreview(alpha);
            return views.CopyView;
        }

        /// <summary>Hides the copy view.</summary>
        public void HideCopy()
        {
            views.CopyView.gameObject.SetActive(false);
        }

        /// <summary>Pauses or resumes playback and all animations. Ignored when no script is playing (setup).</summary>
        public void SetPaused(bool paused)
        {
            IsPaused = paused && script != null;
        }

        /// <summary>Disables every unit view.</summary>
        private void HideAll()
        {
            playerSetupOrder.Clear();

            foreach (var view in allViews)
            {
                view.gameObject.SetActive(false);
            }
        }

        /// <summary>Advances the animations of the shown views by deltaTime and hides the ones that finished dying. Not called while paused.</summary>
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

        private void AdvanceSteps(float deltaTime)
        {
            if (nextStep >= script.StepCount)
            {
                return;
            }

            stepProgress += deltaTime * stepsPerSecond;

            while (stepProgress >= 1f && nextStep < script.StepCount)
            {
                stepProgress -= 1f;
                PlayStep(nextStep);
                nextStep++;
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

        /// <summary>Shows one command. stepSeconds is the length of a playback step; animations scale with it.</summary>
        private void Apply(BattleCommand command, float stepSeconds)
        {
            var duration = Mathf.Min(stepSeconds * 0.8f, MAX_ANIMATION_SECONDS);

            switch (command)
            {
                case BattleStartedCommand started:
                    ShowLineups(started);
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

        /// <summary>Puts a unit into a view at its slot and shows the view.</summary>
        private void Fill(UnitView view, TeamTypeEnum team, int slot, int unitId, string displayName, string className, CharacterArtCatalog.Entry art, int hp, int atk)
        {
            view.transform.position = GetSlotPosition(team, slot);
            view.gameObject.SetActive(true);
            view.Initialize(unitId, displayName, className, team, team == TeamTypeEnum.Player ? playerColor : enemyColor, art, art != null ? artCatalog.UnitHeight : 0f, hp, atk);
        }

        /// <summary>The one way units appear: hides every view, then shows each starting unit in the view of its team that has the unit's slot number. At the battle start this redraws the setup as it stands (view i is slot i here); during the battle units are found by unit id, since deaths move units between slots. Nothing animates.</summary>
        private void ShowLineups(BattleStartedCommand command)
        {
            HideAll();

            foreach (var unit in command.Units)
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

        /// <summary>The position of the slot's anchor.</summary>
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

        /// <summary>The catalog entry for a character, or null when there is no catalog or no entry (the unit then shows the placeholder).</summary>
        private CharacterArtCatalog.Entry FindArt(string characterId)
        {
            return artCatalog != null && artCatalog.TryGetEntry(characterId, out var entry) ? entry : null;
        }

        /// <summary>The class name for the label, or empty when the character has none.</summary>
        private static string FormatClass(CharacterClass? characterClass)
        {
            return characterClass?.ToString() ?? string.Empty;
        }

        /// <summary>Signed amounts for a popup, e.g. "-1", "+2" or "+1 +2 atk".</summary>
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
