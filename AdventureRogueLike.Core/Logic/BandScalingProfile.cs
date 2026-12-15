using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Stores the target ratings for each conversion stat within a single level band.
    ///
    /// Target rating derivation (not yet implemented — use placeholder values until loot
    /// system is wired):
    ///   TargetRating = average relevant stat per item × 7 item slots
    ///   Rare gear for bands 15 and 30; Epic gear for bands 45 and 50.
    ///
    /// Note: target ratings should be distinct per stat per band in production.
    /// The placeholder provider uses one value for all stats only to make the framework
    /// testable before real gear data is available.
    /// </summary>
    public sealed class BandScalingProfile
    {
        public ProgressionBand                       Band          { get; init; }
        public int                                   BandTargetLevel { get; init; }

        /// <summary>
        /// Per-stat target ratings for this band.
        /// A rating equal to the target value will produce the stat's cap output.
        /// </summary>
        public Dictionary<ScaledStatType, double>    TargetRatings { get; init; } = new();
    }
}
