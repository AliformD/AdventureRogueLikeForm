using System;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Maps a character or enemy level to the appropriate ProgressionBand.
    ///   Level  1–15 → Band15  (level 1 uses Band15 intentionally)
    ///   Level 16–30 → Band30
    ///   Level 31–45 → Band45
    ///   Level 46–50 → Band50  (levels 46–49 use Band50, same as level 50)
    /// </summary>
    public static class ProgressionBandResolver
    {
        public static ProgressionBand ResolveBand(int level)
        {
            if (level <= 15)  return ProgressionBand.Band15;
            if (level <= 30)  return ProgressionBand.Band30;
            if (level <= 45)  return ProgressionBand.Band45;
            return                   ProgressionBand.Band50;
        }

        public static int ResolveBandTargetLevel(int level)
        {
            if (level <= 15)  return 15;
            if (level <= 30)  return 30;
            if (level <= 45)  return 45;
            return                   50;
        }
    }
}
