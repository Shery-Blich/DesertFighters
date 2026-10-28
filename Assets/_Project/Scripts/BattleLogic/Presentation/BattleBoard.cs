using System;
using System.Collections.Generic;
using System.Linq;
using DesertFighters.Simulation;
using UnityEngine;
using UnityEngine.Serialization;

namespace DesertFighters.Presentation
{
    /// <summary>Shows the lineups before a battle (setup), plays a BattleScript step by step and turns its commands into visuals: spawns, moves and animates unit views. Contains no rules; it only shows the values commands carry, at the chosen game speed.</summary>
    public sealed class BattleBoard : MonoBehaviour
    {
        private const float MAX_ANIMATION_SECONDS = 0.6f;
        private const float POPUP_SECONDS = 0.9f;

        public const float MIN_STEPS_PER_SECOND = 0.25f;
        public const float MAX_STEPS_PER_SECOND = 10f;

        [Header("Playback")]
        [SerializeField, Range(MIN_STEPS_PER_SECOND, MAX_STEPS_PER_SECOND)] private float stepsPerSecond = 1.5f;

        [Header("Layout")]
        [SerializeField, FormerlySerializedAs("teamAFront")] private Transform playerFront;
        [SerializeField, FormerlySerializedAs("teamBFront")] private Transform enemyFront;
        [SerializeField] private float slotSpacing = 1.7f;

        [Header("Unit views")]
        [Tooltip("Pre-placed views for player units, reused for every one. Needs at least two per unit of the team, plus a few spares for units still dying.")]
        [SerializeField] private UnitView[] playerViews;
        [Tooltip("Pre-placed views for enemy units, reused for every one. Needs at least two per unit of the team, plus a few spares for units still dying.")]
        [SerializeField] private UnitView[] enemyViews;

        [Header("Editor preview")]
        [SerializeField, Min(1)] private int previewSlotsPerTeam = 5;

        [Header("Colors")]
        [SerializeField, FormerlySerializedAs("teamAColor")] private Color playerColor = new Color(0.35f, 0.6f, 0.95f);
        [SerializeField, FormerlySerializedAs("teamBColor")] private Color enemyColor = new Color(0.95f, 0.45f, 0.4f);
        [SerializeField] private Color damageColor = new Color(1f, 0.25f, 0.25f);
        [SerializeField] private Color buffColor = new Color(0.4f, 1f, 0.5f);
        [SerializeField] private Color abilityColor = new Color(1f, 0.9f, 0.4f);

        private readonly List<UnitView> activeViews = new List<UnitView>();
        private readonly Stack<UnitView> freePlayerViews = new Stack<UnitView>();
        private readonly Stack<UnitView> freeEnemyViews = new Stack<UnitView>();

        private readonly List<UnitView> playerSetupViews = new List<UnitView>();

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

        private void Awake()
        {
            for (var i = 0; i < playerViews.Length; i++)
            {
                Release(playerViews[i]);
            }

            for (var i = 0; i < enemyViews.Length; i++)
            {
                Release(enemyViews[i]);
            }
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
            DrawSlots(playerFront, Vector3.left);
            Gizmos.color = enemyColor;
            DrawSlots(enemyFront, Vector3.right);
        }

        /// <summary>Clears the board and starts playing the script from its first step.</summary>
        public void Play(BattleScript battleScript)
        {
            Clear();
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

        /// <summary>Clears the board and shows both lineups at their slots, front first, taken from the starting spawns of a script. The script is not played. Animations run, even if a battle was paused.</summary>
        public void ShowSetup(BattleScript setupScript)
        {
            Clear();
            script = null;
            IsPaused = false;

            foreach (var spawn in setupScript.Commands.OfType<UnitSpawnedCommand>().Where(command => command.Step == 0 && command.SummonerId == -1))
            {
                var view = Spawn(spawn.Team, spawn.Slot, spawn.UnitId, spawn.DisplayName, spawn.Hp, spawn.Atk);

                if (view != null && spawn.Team == TeamTypeEnum.Player)
                {
                    playerSetupViews.Add(view);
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
            var copy = Spawn(TeamTypeEnum.Player, slot, -1, source.DisplayName, source.Hp, source.Atk);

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
            Release(copy);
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

            for (var i = activeViews.Count - 1; i >= 0; i--)
            {
                Release(activeViews[i]);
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
                    Release(activeViews[i]);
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
                case UnitSpawnedCommand spawned:
                    ShowSpawned(spawned, duration);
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

        /// <summary>Takes a free view from the team's pool, places it at the slot, shows it and sets it up. Returns null (and logs) when the pool is empty.</summary>
        private UnitView Spawn(TeamTypeEnum team, int slot, int unitId, string displayName, int hp, int atk)
        {
            var isPlayer = team == TeamTypeEnum.Player;
            var freeViews = isPlayer ? freePlayerViews : freeEnemyViews;

            if (freeViews.Count == 0)
            {
                Debug.LogError($"BattleBoard has no free {(isPlayer ? "player" : "enemy")} unit view. Add more views to that team on the board.");
                return null;
            }

            var view = freeViews.Pop();
            view.transform.position = GetSlotPosition(team, slot);
            view.gameObject.SetActive(true);
            view.Initialize(unitId, displayName, isPlayer ? playerColor : enemyColor, hp, atk);
            activeViews.Add(view);
            return view;
        }

        private void ShowSpawned(UnitSpawnedCommand command, float duration)
        {
            var view = Spawn(command.Team, command.Slot, command.UnitId, command.DisplayName, command.Hp, command.Atk);

            if (view != null)
            {
                view.PlaySpawn(duration);
            }
        }

        private void ShowAbility(AbilityTriggeredCommand command, float duration)
        {
            if (TryFindView(command.SourceId, out var view))
            {
                view.PlayPulse(duration);
                view.PlayFlash(abilityColor, duration);
            }
        }

        private void ShowAttack(AttackCommand command, float duration)
        {
            if (TryFindView(command.AttackerId, out var attacker) && TryFindView(command.TargetId, out var target))
            {
                attacker.PlayLunge(target.transform.position, duration);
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
                view.PlayFlash(color, duration);
            }
            else
            {
                view.PlayPulse(duration);
            }
        }

        private void ShowDied(UnitDiedCommand command, float duration)
        {
            if (TryFindView(command.UnitId, out var view))
            {
                view.PlayDeath(duration);
            }
        }

        private void ShowRepositioned(TeamRepositionedCommand command, float duration)
        {
            for (var slot = 0; slot < command.OrderedUnitIds.Count; slot++)
            {
                if (TryFindView(command.OrderedUnitIds[slot], out var view))
                {
                    view.MoveTo(GetSlotPosition(command.Team, slot), duration);
                }
            }
        }

        /// <summary>The front slot of the team, with each slot behind it one spacing further back. Any slot number works.</summary>
        private Vector3 GetSlotPosition(TeamTypeEnum team, int slot)
        {
            var isPlayer = team == TeamTypeEnum.Player;
            var front = isPlayer ? playerFront.position : enemyFront.position;
            var backDirection = isPlayer ? Vector3.left : Vector3.right;
            return front + backDirection * (slotSpacing * slot);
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

        private void DrawSlots(Transform front, Vector3 backDirection)
        {
            if (front == null)
            {
                return;
            }

            for (var slot = 0; slot < previewSlotsPerTeam; slot++)
            {
                Gizmos.DrawWireSphere(front.position + backDirection * (slotSpacing * slot), 0.5f);
            }
        }

        /// <summary>Hides the view and returns it to its own team's pool.</summary>
        private void Release(UnitView view)
        {
            view.gameObject.SetActive(false);
            (Array.IndexOf(playerViews, view) >= 0 ? freePlayerViews : freeEnemyViews).Push(view);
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
