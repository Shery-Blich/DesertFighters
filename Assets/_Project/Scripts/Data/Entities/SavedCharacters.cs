using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace DesertFighters.Data
{
    /// <summary>The lineup (arranged order) and bench character ids the player keeps across maps and runs. This is also the saved file.</summary>
    public sealed class SavedCharacters
    {
        [JsonProperty("lineup")]
        public List<string> Lineup { get; private set; } = new List<string>();

        [JsonProperty("bench")]
        public List<string> Bench { get; private set; } = new List<string>();

        public static SavedCharacters From(Expedition expedition)
        {
            return new SavedCharacters
            {
                Lineup = expedition.Lineup.Select(unit => unit.CharacterId).ToList(),
                Bench = expedition.Roster.Bench.Select(unit => unit.CharacterId).ToList()
            };
        }
    }
}
