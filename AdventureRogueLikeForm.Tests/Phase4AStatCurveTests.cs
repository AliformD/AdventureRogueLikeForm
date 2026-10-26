using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 4A: stat targets slide smoothly with level (no cliffs at 16, 31, 46).
/// </summary>
public class Phase4AStatCurveTests
{
    private static readonly CombatStatScaler Scaler = CombatStatScaler.Default;

    [Theory]
    [InlineData(1, 100)]
    [InlineData(15, 100)]
    [InlineData(30, 220)]
    [InlineData(45, 420)]
    [InlineData(50, 520)]
    [InlineData(60, 520)]
    public void TargetRating_HitsTheBandAnchors(int level, double expected)
        => Assert.Equal(expected, Scaler.GetTargetRating(level, ScaledStatType.Armor), 6);

    [Fact]
    public void TargetRating_NeverJumpsBetweenNeighbouringLevels()
    {
        for (int level = 1; level < 50; level++)
        {
            double step = Scaler.GetTargetRating(level + 1, ScaledStatType.Armor)
                        - Scaler.GetTargetRating(level, ScaledStatType.Armor);
            Assert.InRange(step, 0.0, 20.0);   // the steepest stretch (levels 45-50) is 20 per level
        }
    }

    [Fact]
    public void ArmorAtLevel16_IsNotFarWorseThanAtLevel15()
    {
        // The old bug: 80 armor blocked 58% at level 15, and the same gear dropped to 48% at level 16.
        double at15 = Scaler.GetArmorMitigation(15, 80);
        double at16 = Scaler.GetArmorMitigation(16, 80);

        Assert.True(at15 - at16 < 0.05, $"drop was {at15 - at16:F3}");
    }

    [Theory]
    [InlineData(15, 16)]
    [InlineData(30, 31)]
    [InlineData(45, 46)]
    public void Mitigation_ChangesGentlyAcrossTheOldCliffs(int before, int after)
    {
        double a = Scaler.GetArmorMitigation(before, 100);
        double b = Scaler.GetArmorMitigation(after, 100);

        Assert.InRange(a - b, 0.0, 0.05);
    }
}
