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

        private readonly List<UnitView> activeViews = new List<UnitView>();

        private readonly List<UnitView> playerSetupViews = new List<UnitView>();
        private readonly List<UnitView> enemySetupViews = new List<UnitView>();

        private UnitViewPool pool;
        private BattleScript script;
        private int nextCommand;
        private int nextStep;
        private float stepProgress;

        public event Action<BattleResult> BattleEnded;

        public bool IsPaused { get; private set; }

        /// <summary>The player's setup views, front slot first.</summary>
        public IReadOnlyList<UnitView> PlayerSetupViews => playerSetupViews;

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

        /// <summary>Checks that both lineups fit their anchors and that no anchor is missing. Returns a plain message for the first problem, or null when the layout is fine.</summary>
        public string ValidateLayout(int playerCount, int enemyCount)
        {
            return ValidateTeamLayout(TeamTypeEnum.Player, "Player team", playerCount) ?? ValidateTeamLayout(TeamTypeEnum.Enemy, "Enemy team", enemyCount);
        }

        private string ValidateTeamLayout(TeamTypeEnum team, string teamName, int count)
        {
            var anchors = GetAnchors(team) ?? new Transform[0];

            if (count > anchors.Length)
            {
                return $"{teamName} has {count} characters but only {anchors.Length} position anchors.";
            }

            for (var i = 0; i < anchors.Length; i++)
            {
                if (anchors[i] == null)
                {
                    return $"{teamName} position anchor {i} is not assigned.";
                }
            }

            return null;
        }

        /// <summary>Creates the unit views, once: a view per team slot on each side plus one extra player view. Later calls do nothing. Called before the first setup or battle.</summary>
        public void CreateViews(int maxTeamSize)
        {
            pool ??= new UnitViewPool(unitViewPrefab, viewsParent, maxTeamSize);
        }

        /// <summary>Starts playing the script from its first step. The setup views, when showing, stay on the board and are taken over by the battle start; otherwise the board is cleared.</summary>
        public void Play(BattleScript battleScript)
        {
            if (playerSetupViews.Count == 0 && enemySetupViews.Count == 0)
            {
                Clear();
            }

            script = battleScript;
            nextCommand = 0;
            nextStep = 0;
            stepProgress = 1f;
            IsPaused = false;
        }

        /// <summary>Stops playback and clears the board.</summary>
        public void Stop()
        {
            Clear();
            script = null;
        }

        /// <summary>Clears the board and shows both lineups at their slots, front first, taken from the battle start of a script. The script is not played. Animations run, even if a battle was paused.</summary>
        public void ShowSetup(BattleScript setupScript)
        {
            Clear();
            script = null;
            IsPaused = false;

            foreach (var unit in setupScript.Commands.OfType<BattleStartedCommand>().SelectMany(command => command.Units))
            {
                var view = Place(unit);

                if (view != null)
                {
                    (unit.Team == TeamTypeEnum.Player ? playerSetupViews : enemySetupViews).Add(view);
                }
            }
        }

        /// <summary>The world position of a player slot.</summary>
        public Vector3 GetPlayerSlotPosition(int slot)
        {
            return GetSlotPosition(TeamTypeEnum.Player, slot);
        }

        /// <summary>Moves a player setup view to a new place in the slot order, shifting those in between. Positions are not changed.</summary>
        public void ReorderPlayerSetup(int from, int to)
        {
            var view = playerSetupViews[from];
            playerSetupViews.RemoveAt(from);
            playerSetupViews.Insert(to, view);
        }

        /// <summary>Shows a semi-transparent copy of a player unit at a slot, using a spare player view. Returns null when there is none.</summary>
        public UnitView ShowCopy(UnitView source, int slot, float alpha)
        {
            var copy = Spawn(TeamTypeEnum.Player, slot, -1, source.DisplayName, source.ClassName, source.Art, source.Hp, source.Atk);

            if (copy != null)
            {
                copy.SetPreview(alpha);
            }

            return copy;
        }

        /// <summary>Returns a copy to the pool.</summary>
        public void HideCopy(UnitView copy)
        {
            if (copy == null)
            {
                return;
            }

            activeViews.Remove(copy);
            pool.Release(copy);
        }

        /// <summary>Pauses or resumes playback and all animations. Ignored when no script is playing (setup).</summary>
        public void SetPaused(bool paused)
        {
            IsPaused = paused && script != null;
        }

        /// <summary>Returns every unit view to the pool.</summary>
        public void Clear()
        {
            playerSetupViews.Clear();
            enemySetupViews.Clear();

            for (var i = activeViews.Count - 1; i >= 0; i--)
            {
                pool.Release(activeViews[i]);
            }

            activeViews.Clear();
        }

        /// <summary>Advances every view's animations by deltaTime and recycles the ones that finished dying. Not called while paused.</summary>
        private void Tick(float deltaTime)
        {
            for (var i = activeViews.Count - 1; i >= 0; i--)
            {
                activeViews[i].Tick(deltaTime);

                if (activeViews[i].IsFinished)
                {
                    pool.Release(activeViews[i]);
                    activeViews.RemoveAt(i);
                }
            }
        }

        private void AdvanceSteps(float deltaTime)
        {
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
                    ShowStarted(started);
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

        /// <summary>Takes a view from the pool, places it at the slot, shows it and sets it up. Returns null (and logs) when the slot has no anchor or every view of the team is in use.</summary>
        private UnitView Spawn(TeamTypeEnum team, int slot, int unitId, string displayName, string className, CharacterArtCatalog.Entry art, int hp, int atk)
        {
            if (slot >= GetAnchorCount(team))
            {
                Debug.LogError($"BattleBoard has no position anchor for {team} slot {slot}.");
                return null;
            }

            var view = pool.Acquire(team);

            if (view == null)
            {
                Debug.LogError($"BattleBoard has no unit view left for the {team} team.");
                return null;
            }

            Fill(view, team, slot, unitId, displayName, className, art, hp, atk);
            return view;
        }

        /// <summary>Puts a unit into a view at its slot and shows the view.</summary>
        private void Fill(UnitView view, TeamTypeEnum team, int slot, int unitId, string displayName, string className, CharacterArtCatalog.Entry art, int hp, int atk)
        {
            view.transform.position = GetSlotPosition(team, slot);
            view.gameObject.SetActive(true);
            view.Initialize(unitId, displayName, className, team, team == TeamTypeEnum.Player ? playerColor : enemyColor, art, art != null ? artCatalog.UnitHeight : 0f, hp, atk);

            if (!activeViews.Contains(view))
            {
                activeViews.Add(view);
            }
        }

        /// <summary>Gives the setup views their unit ids and stats, matched by team and slot. Without setup views the units are placed at their slots. Nothing animates.</summary>
        private void ShowStarted(BattleStartedCommand command)
        {
            foreach (var unit in command.Units)
            {
                var setupViews = unit.Team == TeamTypeEnum.Player ? playerSetupViews : enemySetupViews;

                if (setupViews.Count == 0)
                {
                    Place(unit);
                    continue;
                }

                if (unit.Slot >= setupViews.Count)
                {
                    Debug.LogError($"BattleBoard has no setup view for {unit.Team} slot {unit.Slot} ({unit.DisplayName}).");
                    continue;
                }

                var view = setupViews[unit.Slot];

                if (view.DisplayName != unit.DisplayName)
                {
                    Debug.LogError($"BattleBoard {unit.Team} slot {unit.Slot} shows '{view.DisplayName}' but the battle starts with '{unit.DisplayName}'.");
                }

                view.Bind(unit.UnitId, unit.Hp, unit.Atk);
            }

            playerSetupViews.Clear();
            enemySetupViews.Clear();
        }

        private UnitView Place(StartingUnit unit)
        {
            return Spawn(unit.Team, unit.Slot, unit.UnitId, unit.DisplayName, FormatClass(unit.Class), FindArt(unit.CharacterId), unit.Hp, unit.Atk);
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
            for (var i = 0; i < activeViews.Count; i++)
            {
                if (activeViews[i].UnitId == unitId)
                {
                    view = activeViews[i];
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
