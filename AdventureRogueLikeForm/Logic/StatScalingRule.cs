namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Configuration for one conversion-based stat: its floor, cap, DR factor,
    /// and whether it uses diminishing returns or linear scaling.
    /// These values are stat constants — they do not change per level band.
    /// </summary>
    public sealed class StatScalingRule
    {
        public ScaledStatType StatType              { get; init; }

        /// <summary>The minimum output value when rating is 0.</summary>
        public double         Floor                 { get; init; }

        /// <summary>The maximum output value regardless of rating.</summary>
        public double         Cap                   { get; init; }

        /// <summary>
        /// DR factor expressed as a fraction of the target rating.
        /// K = TargetRating * DrFactor.
        /// Only used when UsesDiminishingReturns is true.
        /// </summary>
        public double         DrFactor              { get; init; }

        /// <summary>
        /// When true, use the DR curve (most stats).
        /// When false, use linear-to-cap scaling (Crit Effect).
        /// </summary>
        public bool           UsesDiminishingReturns { get; init; }
    }
}
