using System.Collections.Generic;

namespace DesertFighters.Data
{
    /// <summary>The player's saved state: the lineup (front first) and the bench. It knows nothing about scenes or anchors.</summary>
    public sealed class Expedition
    {
        private readonly List<OwnedCharacter> lineup = new List<OwnedCharacter>();

        public Roster Roster { get; } = new Roster();

        public IReadOnlyList<OwnedCharacter> Lineup => lineup;

        /// <summary>Both the lineup and the bench are empty.</summary>
        public bool IsOver => lineup.Count == 0 && Roster.Bench.Count == 0;

        /// <summary>One instance per character id, in order. The ids at lineupIndices (positions in characterIds) form the lineup, in that order; the rest go to the bench. The caller does the random draw.</summary>
        public static Expedition Start(IReadOnlyList<string> characterIds, IReadOnlyList<int> lineupIndices)
        {
            var expedition = new Expedition();
            var owned = new List<OwnedCharacter>(characterIds.Count);

            foreach (var characterId in characterIds)
            {
                owned.Add(expedition.Roster.Create(characterId));
            }

            var inLineup = new HashSet<int>(lineupIndices);

            foreach (var index in lineupIndices)
            {
                expedition.lineup.Add(owned[index]);
            }

            for (var i = 0; i < owned.Count; i++)
            {
                if (!inLineup.Contains(i))
                {
                    expedition.Roster.Add(owned[i]);
                }
            }

            return expedition;
        }

        /// <summary>Restores an expedition from saved lineup and bench character ids.</summary>
        public static Expedition Restore(IReadOnlyList<string> lineupCharacterIds, IReadOnlyList<string> benchCharacterIds)
        {
            var expedition = new Expedition();

            if (lineupCharacterIds != null)
            {
                foreach (var id in lineupCharacterIds)
                {
                    expedition.lineup.Add(expedition.Roster.Create(id));
                }
            }

            if (benchCharacterIds != null)
            {
                foreach (var id in benchCharacterIds)
                {
                    expedition.Roster.Add(expedition.Roster.Create(id));
                }
            }

            return expedition;
        }

        public void SetLineup(IReadOnlyList<OwnedCharacter> entries)
        {
            lineup.Clear();
            lineup.AddRange(entries);
        }

        /// <summary>Every gained character becomes a new instance on the bench.</summary>
        public void Win(IReadOnlyList<string> gainedCharacterIds)
        {
            foreach (var characterId in gainedCharacterIds)
            {
                Roster.Add(Roster.Create(characterId));
            }
        }

        /// <summary>Every lineup character is gone.</summary>
        public void Lose()
        {
            lineup.Clear();
        }

        public void Draw()
        {
        }
    }
}
