using System;
using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Provides placeholder band scaling profiles for testing and initial wiring.
    ///
    /// IMPORTANT — TEMPORARY PLACEHOLDER DATA:
    /// These target ratings are identical for all stats within a band.
    /// This is intentionally simplified so the framework compiles and produces
    /// testable results before real loot averages are known.
    ///
    /// TODO: Replace with values derived from the loot generation system:
    ///   TargetRating = average relevant stat per item × 7 item slots
    ///   - Band15 and Band30 → use Rare average gear values
    ///   - Band45 and Band50 → use Epic average gear values
    ///
    /// In production, different stats will have different target ratings per band.
    /// For example: ArmorTarget ≠ DodgeTarget ≠ CritChanceTarget within the same band.
    /// Replace this class (or provide a new IBandScalingProfileProvider implementation)
    /// once real gear data is available.
    /// </summary>
    public sealed class DefaultBandScalingProfileProvider : IBandScalingProfileProvider
    {
        // Placeholder: one shared target rating value per band for all stats.
        // Band15 = 100, Band30 = 220, Band45 = 420, Band50 = 520
        private static readonly Dictionary<ProgressionBand, BandScalingProfile> Profiles = BuildProfiles();

        public BandScalingProfile GetProfile(ProgressionBand band) => Profiles[band];

        private static Dictionary<ProgressionBand, BandScalingProfile> BuildProfiles()
        {
            return new Dictionary<ProgressionBand, BandScalingProfile>
            {
                [ProgressionBand.Band15] = BuildProfile(ProgressionBand.Band15, 15,  100.0),
                [ProgressionBand.Band30] = BuildProfile(ProgressionBand.Band30, 30,  220.0),
                [ProgressionBand.Band45] = BuildProfile(ProgressionBand.Band45, 45,  420.0),
                [ProgressionBand.Band50] = BuildProfile(ProgressionBand.Band50, 50,  520.0),
            };
        }

        private static BandScalingProfile BuildProfile(ProgressionBand band, int targetLevel, double sharedTarget)
        {
            return new BandScalingProfile
            {
                Band            = band,
                BandTargetLevel = targetLevel,
                TargetRatings   = new Dictionary<ScaledStatType, double>
                {
                    // TODO: replace each entry with: average_item_stat × 7 slots
                    // using Rare gear for bands 15/30, Epic gear for bands 45/50.
                    [ScaledStatType.Armor]      = sharedTarget,
                    [ScaledStatType.Block]      = sharedTarget,
                    [ScaledStatType.Hit]        = sharedTarget,
                    [ScaledStatType.CritChance] = sharedTarget,
                    [ScaledStatType.CritEffect] = sharedTarget,
                    [ScaledStatType.Dodge]      = sharedTarget,
                    [ScaledStatType.Parry]      = sharedTarget,
                    [ScaledStatType.Leech]      = sharedTarget,
                    [ScaledStatType.Mastery]    = sharedTarget,
                }
            };
        }
    }
}
