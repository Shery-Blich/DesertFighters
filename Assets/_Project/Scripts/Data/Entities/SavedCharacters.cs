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

        /// <summary>Holds nobody, which counts as no party.</summary>
        [JsonIgnore]
        public bool IsEmpty => Lineup.Count == 0 && Bench.Count == 0;

        public static SavedCharacters From(Expedition expedition, int lastFinishedRunId = 0)
        {
            return new SavedCharacters
            {
                Lineup = expedition.Lineup.Select(unit => unit.CharacterId).ToList(),
                Bench = expedition.Roster.Bench.Select(unit => unit.CharacterId).ToList(),
                LastFinishedRunId = lastFinishedRunId
            };
        }

        /// <summary>The party after a run: (party - departed) + what comes back. Matching is by id, counted per id. What comes back keeps its lineup-then-bench order and goes first, then the characters that stayed in camp (on the bench).</summary>
        public SavedCharacters Merge(ExpeditionSave expedition, RunEnd end)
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

            return new SavedCharacters { Lineup = backLineup, Bench = backBench, LastFinishedRunId = expedition.RunId };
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
