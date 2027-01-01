namespace ToruVox.Core.World
{
    public enum DeathPenaltyMode
    {
        Gravestone,
        KeepInventory,
        DeleteInventory
    }

    /// <summary>
    /// Configurable world-level gameplay and survival rules.
    /// </summary>
    public sealed class WorldRules
    {
        public DeathPenaltyMode DeathPenalty { get; set; } = DeathPenaltyMode.Gravestone;
        public bool NaturalRegeneration { get; set; } = true;
        public float FallDamageMultiplier { get; set; } = 1.0f;
        public int PouchMergeRadiusBlocks { get; set; } = 2;
        public int PouchMergeThresholdCount { get; set; } = 4;
    }
}
