using System;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Pure math layer for stat scaling. No game state; no side effects.
    /// All inputs and outputs are doubles. Call from CombatStatScaler.
    /// </summary>
    public static class StatScalingMath
    {
        /// <summary>
        /// Applies diminishing-returns scaling to a raw rating.
        ///
        /// Formula:
        ///   K              = targetRating × drFactor
        ///   curve          = rating / (rating + K)
        ///   targetCurve    = targetRating / (targetRating + K)
        ///   normalizedCurve = curve / targetCurve
        ///   result         = floor + (cap - floor) × normalizedCurve
        ///   final          = clamp(result, floor, cap)
        ///
        /// Behavior:
        ///   - rating = 0             → floor
        ///   - rating = targetRating  → cap
        ///   - rating > targetRating  → capped at cap (cannot exceed)
        ///   - growth is stronger early, diminishes as rating grows
        /// </summary>
        public static double ScaleWithDiminishingReturns(
            double rating,
            double targetRating,
            double floor,
            double cap,
            double drFactor)
        {
            if (rating <= 0.0)        return floor;
            if (targetRating <= 0.0)  return floor;

            double k              = targetRating * drFactor;
            double curve          = rating / (rating + k);
            double targetCurve    = targetRating / (targetRating + k);
            double normalizedCurve = curve / targetCurve;
            double result         = floor + (cap - floor) * normalizedCurve;
            return Math.Clamp(result, floor, cap);
        }

        /// <summary>
        /// Applies linear scaling to a raw rating, clamped to [floor, cap].
        /// Used for Crit Effect (and any future stat that should scale linearly without DR).
        ///
        /// Formula:
        ///   ratio  = rating / targetRating
        ///   result = floor + (cap - floor) × ratio
        ///   final  = clamp(result, floor, cap)
        ///
        /// Behavior:
        ///   - rating = 0             → floor
        ///   - rating = targetRating  → cap
        ///   - rating > targetRating  → capped at cap
        /// </summary>
        public static double ScaleLinearlyToCap(
            double rating,
            double targetRating,
            double floor,
            double cap)
        {
            if (rating <= 0.0)        return floor;
            if (targetRating <= 0.0)  return floor;

            double ratio  = rating / targetRating;
            double result = floor + (cap - floor) * ratio;
            return Math.Clamp(result, floor, cap);
        }

        /// <summary>
        /// Computes the final proc chance for a spell with a secondary effect.
        ///
        ///   FinalProcChance = clamp(baseSpellProcChance + masteryBonus, 0, finalProcCap)
        ///
        /// The 80% cap applies to the total proc chance, NOT to the mastery bonus alone.
        /// Only call this for spells where HasSecondaryEffect == true.
        /// </summary>
        /// <param name="baseSpellProcChance">The spell's base secondary proc chance (0.0–1.0).</param>
        /// <param name="masteryBonus">The bonus proc chance contributed by mastery rating (from GetMasteryBonusChance).</param>
        /// <param name="finalProcCap">Maximum total proc chance (default 0.80).</param>
        public static double GetFinalMasteryProcChance(
            double baseSpellProcChance,
            double masteryBonus,
            double finalProcCap = 0.80)
        {
            return Math.Clamp(baseSpellProcChance + masteryBonus, 0.0, finalProcCap);
        }
    }
}
