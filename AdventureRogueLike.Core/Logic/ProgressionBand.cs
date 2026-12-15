namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Represents the four level bands used for stat scaling.
    /// Levels 1–15 → Band15, 16–30 → Band30, 31–45 → Band45, 46–50 → Band50.
    /// Level 1 intentionally uses the Band15 profile.
    /// Levels 46–49 use the Band50 profile (same as level 50).
    /// </summary>
    public enum ProgressionBand
    {
        Band15,
        Band30,
        Band45,
        Band50
    }
}
