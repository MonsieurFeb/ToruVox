namespace ToruVox.Core.Entities
{
    /// <summary>
    /// Server-authoritative player capability flags defining survival and creative mode behavior.
    /// </summary>
    public sealed class PlayerAbilities
    {
        public bool IsInvulnerable { get; set; } = false;
        public bool CanFly { get; set; } = false;
        public bool InstantBreak { get; set; } = false;
        public bool InfiniteResources { get; set; } = false;
        public bool NoClip { get; set; } = false;
        public int PermissionLevel { get; set; } = 0;

        /// <summary>
        /// Creates the default capability preset for Survival mode.
        /// </summary>
        public static PlayerAbilities Survival() => new()
        {
            IsInvulnerable = false,
            CanFly = false,
            InstantBreak = false,
            InfiniteResources = false,
            NoClip = false,
            PermissionLevel = 0
        };

        /// <summary>
        /// Creates the default capability preset for Creative mode.
        /// </summary>
        public static PlayerAbilities Creative() => new()
        {
            IsInvulnerable = true,
            CanFly = true,
            InstantBreak = true,
            InfiniteResources = true,
            NoClip = false,
            PermissionLevel = 2
        };
    }
}
