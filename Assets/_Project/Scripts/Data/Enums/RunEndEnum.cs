namespace DesertFighters.Data
{
    /// <summary>How a run ended, which picks the run-end popup and decides what comes back to the party.</summary>
    public enum RunEnd
    {
        /// <summary>Extraction: the whole expedition party comes back.</summary>
        Extracted,
        /// <summary>Boss win: the whole expedition party comes back.</summary>
        BossDefeated,
        /// <summary>Every character was lost: nothing comes back.</summary>
        Defeated,
        /// <summary>The player left: only characters that departed come back. Shows no popup.</summary>
        Left
    }
}
