using System.Linq;
using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 8E: Classic WoW pacing. Level 1 enemies have a bit less health than an
/// average new hero and hit softly; by level 10 they reach the normal curve.
/// </summary>
public class Phase8EClassicCurveTests
{
    [Fact]
    public void LevelOneEnemy_HasLessHealthThanAnAverageNewHero()
    {
        FightSimulator.LoadGameData();
        double averageHero = Phase7EFillerTests.AllClasses().Select(row => (string)row[0])
            .Average(c => GameRun.CreatePlayerForClass(c).MaxHp);
        Assert.True(EnemyScaling.HpForLevel(1) < averageHero,
            $"level 1 enemy {EnemyScaling.HpForLevel(1)} HP vs average hero {averageHero:F0}");
    }

    [Fact]
    public void Ramp_JoinsTheNormalCurve_AtLevelTen()
    {
        int end = EnemyScaling.RampEndLevel;
        Assert.Equal(EnemyScaling.HpForLevel(end) + 18, EnemyScaling.HpForLevel(end + 1));
        Assert.True(EnemyScaling.HpForLevel(end) >= 3 * EnemyScaling.HpForLevel(1));
        Assert.True(EnemyScaling.AttackForLevel(end) >= 3 * EnemyScaling.AttackForLevel(1));
    }

    [Theory]
    [MemberData(nameof(Phase7EFillerTests.AllClasses), MemberType = typeof(Phase7EFillerTests))]
    public void LevelOne_IsAnEasyStart(string className)
    {
        var spells = FightSimulator.LoadGameData();
        var r = FightSimulator.Simulate(className, 1, 80, spells, seed: 1234);
        Assert.True(r.WinRate >= 88, $"{className} L1 wins only {r.WinRate:F0}%");
        Assert.True(r.AverageRounds <= 7, $"{className} L1 fights last {r.AverageRounds:F1} rounds");
    }
}
