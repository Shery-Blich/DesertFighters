using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;

namespace DesertFighters.Presentation
{
    /// <summary>The working lineups of one battle. The player side is a copy of the expedition's lineup (every setup edit is written back); the enemy side is fixed or rolled.</summary>
    public sealed class Lineups
    {
        private readonly System.Random random = new System.Random();
        private readonly List<OwnedCharacter> player = new List<OwnedCharacter>();

        public bool IsLoaded { get; private set; }

        public IReadOnlyList<OwnedCharacter> PlayerEntries => player;

        /// <summary>Character ids of the player lineup, for the simulation. Empty until loaded.</summary>
        public IReadOnlyList<string> Player => player.Select(entry => entry.CharacterId).ToList();

        /// <summary>Null until loaded.</summary>
        public IReadOnlyList<string> Enemy { get; private set; }

        /// <summary>The next Prepare loads both lineups again (and rolls a new enemy).</summary>
        public void Reset()
        {
            IsLoaded = false;
        }

        /// <summary>A lineup that is already loaded keeps its arranged order. An empty enemy list rolls a random team.</summary>
        public string Prepare(Expedition expedition, IReadOnlyList<string> enemyIds, CharacterRepository repository, int enemySize)
        {
            if (IsLoaded)
            {
                return null;
            }

            Enemy = enemyIds.Count == 0 ? Roll(repository, enemySize) : new List<string>(enemyIds);
            player.Clear();
            player.AddRange(expedition.Lineup);
            IsLoaded = true;
            return null;
        }

        public void MovePlayerUnit(int from, int to)
        {
            var entry = player[from];
            player.RemoveAt(from);
            player.Insert(to, entry);
        }

        /// <summary>Returns the entry that was in the slot.</summary>
        public OwnedCharacter ReplacePlayerUnit(int slot, OwnedCharacter entry)
        {
            var displaced = player[slot];
            player[slot] = entry;
            return displaced;
        }

        /// <summary>The units behind it move forward.</summary>
        public OwnedCharacter RemovePlayerUnit(int slot)
        {
            var entry = player[slot];
            player.RemoveAt(slot);
            return entry;
        }

        public bool AppendPlayerUnit(OwnedCharacter entry, int capacity)
        {
            if (player.Count >= capacity)
            {
                return false;
            }

            player.Add(entry);
            return true;
        }

        /// <summary>The same character may appear more than once.</summary>
        private List<string> Roll(CharacterRepository repository, int size)
        {
            var lineup = new List<string>(size);

            if (repository.Ids.Count == 0)
            {
                return lineup;
            }

            for (var i = 0; i < size; i++)
            {
                lineup.Add(repository.Ids[random.Next(repository.Ids.Count)]);
            }

            return lineup;
        }
    }
}
