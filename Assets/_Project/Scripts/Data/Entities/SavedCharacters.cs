using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    /// <summary>This is also the saved file.</summary>
    public sealed class SavedCharacters
    {
        /// <summary>A slot holds an owned character index (lineup, then bench) or nothing. Slots 1-3 (indices 0-2) are the lineup, slots 4-9 the bench.</summary>
        public const int SLOT_COUNT = 9;
        public const int LINEUP_SLOT_COUNT = 3;

        [JsonProperty("lineup")]
        public List<string> Lineup { get; private set; } = new List<string>();

        [JsonProperty("bench")]
        public List<string> Bench { get; private set; } = new List<string>();

        /// <summary>Guards against merging a finished run twice: an expedition save with a run id up to this one is stale.</summary>
        [JsonProperty("lastFinishedRunId")]
        public int LastFinishedRunId { get; private set; }

        /// <summary>Written when Go is pressed and at a run end, never while the player is still choosing. Absent in old files and for an empty party, which means the party order.</summary>
        [JsonProperty("selected", NullValueHandling = NullValueHandling.Ignore)]
        public List<int?> SelectedSlots { get; private set; }

        /// <summary>The lockout length is not saved, the menu owns it.</summary>
        [JsonProperty("emptiedAt", NullValueHandling = NullValueHandling.Ignore)]
        public DateTime? LostAllCharactersAt { get; private set; }

        [JsonIgnore]
        public bool IsEmpty => Lineup.Count == 0 && Bench.Count == 0;

        [JsonIgnore]
        public int Size => Lineup.Count + Bench.Count;

        /// <summary>How many maps were cleared by defeating their boss. Absent in old files, which means none. It picks the map the next run is on.</summary>
        [JsonProperty("mapsCleared")]
        public int MapsCleared { get; private set; }

        /// <summary>Resetting the last finished run id would make a later run look already finished, so it is kept. The cleared maps count is kept too.</summary>
        public static SavedCharacters GenerateDefaultCrew(IEnumerable<string> characterIds, int lastFinishedRunId, int mapsCleared = 0)
        {
            return new SavedCharacters { Lineup = characterIds.ToList(), LastFinishedRunId = lastFinishedRunId, MapsCleared = mapsCleared };
        }

        /// <summary>After the last map it starts over with the first.</summary>
        public int GetProgressionMapIndex(int mapCount)
        {
            return mapCount > 0 ? MapsCleared % mapCount : 0;
        }

        public static int?[] CreateDefaultSlots(int ownedCharacterCount)
        {
            var slots = new int?[SLOT_COUNT];

            for (var i = 0; i < slots.Length && i < ownedCharacterCount; i++)
            {
                slots[i] = i;
            }

            return slots;
        }

        public static int?[] CreateSlotsFromReturningParty(int lineupCount, int benchCount)
        {
            var slots = new int?[SLOT_COUNT];

            for (var i = 0; i < lineupCount && i < LINEUP_SLOT_COUNT; i++)
            {
                slots[i] = i;
            }

            for (var i = 0; i < benchCount && LINEUP_SLOT_COUNT + i < SLOT_COUNT; i++)
            {
                slots[LINEUP_SLOT_COUNT + i] = lineupCount + i;
            }

            return slots;
        }

        public string GetCharacterIdAt(int ownedCharacterIndex)
        {
            return ownedCharacterIndex < Lineup.Count ? Lineup[ownedCharacterIndex] : Bench[ownedCharacterIndex - Lineup.Count];
        }

        /// <summary>Falls back to the party order when the saved slots no longer fit the party.</summary>
        public int?[] GetSavedSlotsOrDefault()
        {
            return SelectedSlots != null && Fits(SelectedSlots) ? SelectedSlots.ToArray() : CreateDefaultSlots(Size);
        }

        private bool Fits(List<int?> slots)
        {
            var ownedCharacterIndexes = slots.Where(ownedCharacterIndex => ownedCharacterIndex.HasValue).Select(ownedCharacterIndex => ownedCharacterIndex.Value).ToList();
            return slots.Count == SLOT_COUNT && ownedCharacterIndexes.All(ownedCharacterIndex => ownedCharacterIndex >= 0 && ownedCharacterIndex < Size) && ownedCharacterIndexes.Distinct().Count() == ownedCharacterIndexes.Count;
        }

        public void SaveSelectedSlots(IReadOnlyList<int?> slots)
        {
            SelectedSlots = slots.ToList();
        }

        /// <summary>An empty party without a record of when it emptied (old save, new player) has no lockout.</summary>
        public bool IsLockedOut(DateTime utcNow, TimeSpan lockout)
        {
            return GetLockoutRemaining(utcNow, lockout) > TimeSpan.Zero;
        }

        /// <summary>Time left, never negative and never more than the lockout (a clock set back must not extend it).</summary>
        public TimeSpan GetLockoutRemaining(DateTime utcNow, TimeSpan lockout)
        {
            if (!IsEmpty || !LostAllCharactersAt.HasValue)
            {
                return TimeSpan.Zero;
            }

            var remaining = LostAllCharactersAt.Value + lockout - utcNow;

            if (remaining < TimeSpan.Zero)
            {
                return TimeSpan.Zero;
            }

            return remaining > lockout ? lockout : remaining;
        }

        public static SavedCharacters From(Expedition expedition, int lastFinishedRunId = 0)
        {
            return new SavedCharacters
            {
                Lineup = expedition.Lineup.Select(unit => unit.CharacterId).ToList(),
                Bench = expedition.Roster.Bench.Select(unit => unit.CharacterId).ToList(),
                LastFinishedRunId = lastFinishedRunId
            };
        }

        /// <summary>(party - departed) + what comes back, matched by id and counted per id. What comes back goes first, then the characters that stayed in camp (on the bench).</summary>
        public SavedCharacters Merge(ExpeditionSave expedition, RunEnd end, DateTime utcNow)
        {
            var camp = new List<string>();
            var departed = CountIds(expedition.Departed);

            foreach (var id in Lineup.Concat(Bench))
            {
                if (!TakeOne(departed, id))
                {
                    camp.Add(id);
                }
            }

            var backLineup = new List<string>();
            var backBench = new List<string>();

            if (end == RunEnd.Extracted || end == RunEnd.BossDefeated)
            {
                backLineup.AddRange(expedition.Lineup);
                backBench.AddRange(expedition.Bench);
            }
            else if (end == RunEnd.Left)
            {
                var allowed = CountIds(expedition.Departed);
                backLineup.AddRange(expedition.Lineup.Where(id => TakeOne(allowed, id)));
                backBench.AddRange(expedition.Bench.Where(id => TakeOne(allowed, id)));
            }

            backBench.AddRange(camp);

            var merged = new SavedCharacters { Lineup = backLineup, Bench = backBench, LastFinishedRunId = expedition.RunId, MapsCleared = end == RunEnd.BossDefeated ? MapsCleared + 1 : MapsCleared };

            if (merged.IsEmpty)
            {
                merged.LostAllCharactersAt = utcNow;
            }
            else
            {
                merged.SelectedSlots = CreateSlotsFromReturningParty(backLineup.Count, backBench.Count).ToList();
            }

            return merged;
        }

        private static Dictionary<string, int> CountIds(IEnumerable<string> ids)
        {
            var counts = new Dictionary<string, int>();

            foreach (var id in ids)
            {
                counts[id] = counts.TryGetValue(id, out var count) ? count + 1 : 1;
            }

            return counts;
        }

        private static bool TakeOne(Dictionary<string, int> counts, string id)
        {
            if (!counts.TryGetValue(id, out var count) || count == 0)
            {
                return false;
            }

            counts[id] = count - 1;
            return true;
        }
    }
}
