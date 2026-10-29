using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 7E-4: a same-level fight lasts several turns instead of ending
/// after one or two hits.
/// </summary>
public class Phase7EFightLengthTests
{
    [Fact]
    public void LevelOneEnemy_SurvivesSeveralFillerHits()
    {
        // A strong level 1 filler (Frostbolt with 12 Intellect) hits for about 36.
        // Phase 8E made level 1 easier (Classic pacing), but still not a one- or two-hit kill.
        Assert.True(EnemyScaling.HpForLevel(1) >= 2 * 36 + 1,
            $"level 1 enemies have only {EnemyScaling.HpForLevel(1)} HP");
    }

    [Fact]
    public void EnemyCurves_GrowEveryLevel()
    {
        for (int level = 2; level <= 50; level++)
        {
            Assert.True(EnemyScaling.HpForLevel(level) > EnemyScaling.HpForLevel(level - 1));
            Assert.True(EnemyScaling.AttackForLevel(level) > EnemyScaling.AttackForLevel(level - 1));
            Assert.True(EnemyScaling.DefenseForLevel(level) > EnemyScaling.DefenseForLevel(level - 1));
        }
    }

    [Fact]
    public void NormalEnemy_UsesTheCurves()
    {
        var rng = new Random(7);
        var player = GameRun.CreatePlayerForClass("Mage");
        for (int i = 0; i < 50; i++)
        {
            var e = EnemyGenerator.GenerateEnemy(1, player, rng: rng);
            // Prefixes, suffixes and types can move HP a bit, but never back to one-hit range.
            Assert.True(e.HP >= 60, $"{e.Name} has only {e.HP} HP");
        }
    }

    [Fact]
    public void Pyroblast_IsNotALevelOneOneShot()
    {
        var pyro = FightSimulator.LoadGameData().First(s => s.SpellName == "Pyroblast");
        Assert.True(pyro.UnlockLevel > 1);
        Assert.True((pyro.Damage ?? 0) < EnemyScaling.HpForLevel(pyro.UnlockLevel));
    }
}
