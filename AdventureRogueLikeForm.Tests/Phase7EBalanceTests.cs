using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 7E-5: a quick simulator run so a future change can't make one class
/// hopeless (Warlock used to win 14% of level 10 fights) or make fights end in one hit.
/// </summary>
public class Phase7EBalanceTests
{
    [Theory]
    [MemberData(nameof(Phase7EFillerTests.AllClasses), MemberType = typeof(Phase7EFillerTests))]
    public void EveryClass_WinsMostSameLevelFights_InSeveralRounds(string className)
    {
        var spells = FightSimulator.LoadGameData();
        foreach (int level in new[] { 1, 10 })
        {
            var r = FightSimulator.Simulate(className, level, 80, spells, seed: 1234);
            Assert.True(r.WinRate >= 65, $"{className} L{level} wins only {r.WinRate:F0}%");
            // Dec 2026: levels 1 to 3 have 35% less enemy health, so level 1 fights are shorter.
            Assert.InRange(r.AverageRounds, level <= EnemyScaling.EarlyLevelEnd ? 2.5 : 3.5, 12);
        }
    }
}
