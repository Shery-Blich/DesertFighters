using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    /// <summary>The party: everything the player owns, as lineup (arranged order) and bench character ids, plus the id of the last finished run. This is also the saved file.</summary>
    public sealed class SavedCharacters
    {
        [JsonProperty("lineup")]
        public List<string> Lineup { get; private set; } = new List<string>();

        [JsonProperty("bench")]
        public List<string> Bench { get; private set; } = new List<string>();

        /// <summary>Guards against merging a finished run twice: an expedition save with a run id up to this one is stale.</summary>
        [JsonProperty("lastFinishedRunId")]
        public int LastFinishedRunId { get; private set; }

        /// <summary>The slots the inventory opens with: nine entries, each a party position (lineup, then bench) or null. Written when Go is pressed and at a run end (the returning party's arrangement), never while the player is still choosing. Absent when the party is empty or in old files, which means the default slots.</summary>
        [JsonProperty("selected", NullValueHandling = NullValueHandling.Ignore)]
        public List<int?> Selected { get; private set; }

        /// <summary>The UTC time a run end left the party empty. Absent otherwise. The lockout length is not saved, the menu owns it.</summary>
        [JsonProperty("emptiedAt", NullValueHandling = NullValueHandling.Ignore)]
        public DateTime? EmptiedAt { get; private set; }

        /// <summary>Holds nobody, which counts as no party.</summary>
        [JsonIgnore]
        public bool IsEmpty => Lineup.Count == 0 && Bench.Count == 0;

        [JsonIgnore]
        public int Size => Lineup.Count + Bench.Count;

        /// <summary>The default crew replaces the party. The selection and the lockout are cleared, the last finished run id is kept (resetting it would make a later run look already finished).</summary>
        public static SavedCharacters DefaultCrew(IEnumerable<string> characterIds, int lastFinishedRunId)
        {
            return new SavedCharacters { Lineup = characterIds.ToList(), LastFinishedRunId = lastFinishedRunId };
        }

        /// <summary>The character id at a party position (lineup, then bench).</summary>
        public string IdAt(int position)
        {
            return position < Lineup.Count ? Lineup[position] : Bench[position - Lineup.Count];
        }

        /// <summary>The saved slots, or the default slots when none are saved or they no longer fit the party.</summary>
        public int?[] ResolveSlots()
        {
            return Selected != null && Fits(Selected) ? Selected.ToArray() : ExpeditionSlots.Default(Size);
        }

        private bool Fits(List<int?> slots)
        {
            var positions = slots.Where(position => position.HasValue).Select(position => position.Value).ToList();
            return slots.Count == ExpeditionSlots.SLOT_COUNT && positions.All(position => position >= 0 && position < Size) && positions.Distinct().Count() == positions.Count;
        }

        public void SetSelected(IReadOnlyList<int?> slots)
        {
            Selected = slots.ToList();
        }

        /// <summary>An empty party with a record of when it emptied. An empty party without one (old save, new player) has no lockout.</summary>
        public bool IsLockedOut(DateTime utcNow, TimeSpan lockout)
        {
            return LockoutRemaining(utcNow, lockout) > TimeSpan.Zero;
        }

        /// <summary>Time left, never negative and never more than the lockout (a clock set back must not extend it).</summary>
        public TimeSpan LockoutRemaining(DateTime utcNow, TimeSpan lockout)
        {
            if (!IsEmpty || !EmptiedAt.HasValue)
            {
                return TimeSpan.Zero;
            }

            var remaining = EmptiedAt.Value + lockout - utcNow;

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

        /// <summary>The party after a run (its arrangement becomes the saved slots and, when the result is empty, emptiedAt is set to utcNow): (party - departed) + what comes back. Matching is by id, counted per id. What comes back keeps its lineup-then-bench order and goes first, then the characters that stayed in camp (on the bench).</summary>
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

            var merged = new SavedCharacters { Lineup = backLineup, Bench = backBench, LastFinishedRunId = expedition.RunId };

            if (merged.IsEmpty)
            {
                merged.EmptiedAt = utcNow;
            }
            else
            {
                merged.Selected = ExpeditionSlots.Arrangement(backLineup.Count, backBench.Count).ToList();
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
