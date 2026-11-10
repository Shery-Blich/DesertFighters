using System;
using System.Collections.Generic;
using DesertFighters.Data;
using DesertFighters.Simulation;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>Applies one setup edit to the lineup, the bench, the board and the sidebar together, then writes it to the expedition.</summary>
    public sealed class SetupChanges : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private BattleBoard board;
        [SerializeField] private InventorySidebar sidebar;

        private Lineups lineups;
        private Expedition expedition;
        private CharacterRepository repository;

        /// <summary>Raised after every edit has been written to the expedition.</summary>
        public event Action Changed;

        public IReadOnlyList<OwnedCharacter> Lineup => lineups.PlayerEntries;

        /// <summary>The enemy character ids, front slot first.</summary>
        public IReadOnlyList<string> Enemy => lineups.Enemy;

        public int Capacity => board.GetAnchorCount(TeamTypeEnum.Player);

        /// <summary>Called at every setup, once the lineups and the expedition are in sync.</summary>
        public void Begin(Lineups currentLineups, Expedition currentExpedition, CharacterRepository currentRepository)
        {
            lineups = currentLineups;
            expedition = currentExpedition;
            repository = currentRepository;
            sidebar.Refresh(expedition.Roster, repository);
        }

        /// <summary>The entry must be a valid character.</summary>
        public StartingUnit Describe(OwnedCharacter entry)
        {
            return BattleSimulator.BuildStartingUnits(TeamTypeEnum.Player, new[] { entry.CharacterId }, repository, 0)[0];
        }

        /// <summary>Every ability of the character, one per line, or "No ability".</summary>
        public string DescribeAbilities(string characterId)
        {
            var abilities = repository.Contains(characterId) ? repository.Get(characterId).Abilities : null;

            if (abilities == null || abilities.Count == 0)
            {
                return "No ability";
            }

            var lines = new string[abilities.Count];

            for (var i = 0; i < abilities.Count; i++)
            {
                lines[i] = AbilityText.Describe(abilities[i]);
            }

            return string.Join("\n", lines);
        }

        public void Reorder(int from, int to)
        {
            lineups.MovePlayerUnit(from, to);
            board.ReorderPlayerSetup(from, to);
            Commit();
        }

        /// <summary>The bench entry takes the slot; the unit that was there goes to the bench.</summary>
        public void Replace(int instanceId, int slot)
        {
            var incoming = expedition.Roster.Take(instanceId);
            var displaced = lineups.ReplacePlayerUnit(slot, incoming);
            expedition.Roster.Add(displaced);
            board.RefillPlayerSlot(slot, Describe(incoming));
            Commit();
        }

        public void Bench(int slot)
        {
            var entry = lineups.RemovePlayerUnit(slot);
            expedition.Roster.Add(entry);
            board.RemovePlayerSlot(slot);
            Commit();
        }

        public void Append(int instanceId)
        {
            var entry = expedition.Roster.Find(instanceId);

            if (entry == null || !lineups.AppendPlayerUnit(entry, Capacity))
            {
                return;
            }

            expedition.Roster.Take(instanceId);
            board.AppendPlayerSetup(Describe(entry));
            Commit();
        }

        private void Commit()
        {
            expedition.SetLineup(lineups.PlayerEntries);
            sidebar.Refresh(expedition.Roster, repository);
            Changed?.Invoke();
        }
    }
}
