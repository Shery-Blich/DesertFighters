namespace DesertFighters.Data
{
    /// <summary>Who an ability affects. Every type is a fixed position: nothing is picked at random.</summary>
    public enum TargetType
    {
        Self,
        AllyAhead,
        AllyBehind,
        FirstAlly,
        LastAlly,
        FirstEnemy,
        LastEnemy,
        AllAllies,
        AllEnemies,
        AllCharacters
    }
}
