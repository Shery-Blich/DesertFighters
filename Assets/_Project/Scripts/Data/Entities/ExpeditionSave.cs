using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    /// <summary>The expedition party: who departed and the crew as it is now (lineup arranged, then bench). This is also the saved file (Expedition.json).</summary>
    public sealed class ExpeditionSave
    {
        [JsonProperty("runId")]
        public int RunId { get; private set; }

        [JsonProperty("departed")]
        public List<string> Departed { get; private set; } = new List<string>();

        [JsonProperty("lineup")]
        public List<string> Lineup { get; private set; } = new List<string>();

        [JsonProperty("bench")]
        public List<string> Bench { get; private set; } = new List<string>();

        public static ExpeditionSave Create(int runId, IEnumerable<string> departed, IEnumerable<string> lineup, IEnumerable<string> bench)
        {
            return new ExpeditionSave
            {
                RunId = runId,
                Departed = departed.ToList(),
                Lineup = lineup.ToList(),
                Bench = bench.ToList()
            };
        }

        public static ExpeditionSave From(int runId, IEnumerable<string> departed, Expedition expedition)
        {
            return Create(
                runId,
                departed,
                expedition.Lineup.Select(unit => unit.CharacterId),
                expedition.Roster.Bench.Select(unit => unit.CharacterId));
        }
    }
}
