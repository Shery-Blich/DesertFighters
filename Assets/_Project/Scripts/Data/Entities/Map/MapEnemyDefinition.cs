using Newtonsoft.Json;

namespace DesertFighters.Data
{
    /// <summary>One enemy in a node's lineup: its character and the bonus stats added to that enemy only.</summary>
    public sealed class MapEnemyDefinition
    {
        [JsonProperty("character", Order = 1)]
        public string CharacterId { get; set; }

        [JsonProperty("bonusAtk", Order = 2)]
        public int BonusAtk { get; set; }

        [JsonProperty("bonusHp", Order = 3)]
        public int BonusHp { get; set; }

        public MapEnemyDefinition Copy()
        {
            return new MapEnemyDefinition { CharacterId = CharacterId, BonusAtk = BonusAtk, BonusHp = BonusHp };
        }

        /// <summary>Called by Json.NET. Zero bonuses are left out of the written file.</summary>
        public bool ShouldSerializeBonusAtk()
        {
            return BonusAtk != 0;
        }

        public bool ShouldSerializeBonusHp()
        {
            return BonusHp != 0;
        }
    }
}
