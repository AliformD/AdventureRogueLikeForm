using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>Tests for Phase 7D-1: which floating numbers each step of a round shows.</summary>
public class Phase7DBeatEffectsTests
{
    private static CombatSnapshot Snap(int playerHp, int enemyHp)
        => new() { PlayerHp = playerHp, PlayerMaxHp = 100, EnemyHp = enemyHp, EnemyMaxHp = 100 };

    private static List<LogEntry> Log(params (string Text, LogLevel Level)[] lines)
        => lines.Select(l => new LogEntry(l.Text, l.Level)).ToList();

    [Fact]
    public void Damage_ShowsARedNumberOverTheEnemy()
    {
        var fx = Assert.Single(BeatEffects.For(Snap(100, 100), Snap(100, 77), Log(("  → 23 damage dealt.", LogLevel.Damage))));
        Assert.False(fx.OnPlayer);
        Assert.Equal(FxKind.Damage, fx.Kind);
        Assert.Equal("-23", fx.Text);
        Assert.False(fx.Crit);
    }

    [Fact]
    public void Crit_IsMarkedAndGetsAnExclamationMark()
    {
        var fx = Assert.Single(BeatEffects.For(Snap(100, 100), Snap(100, 50), Log(("  ★ CRITICAL! 50 damage", LogLevel.DamageCrit))));
        Assert.True(fx.Crit);
        Assert.Equal("-50!", fx.Text);
    }

    [Fact]
    public void Heal_ShowsAGreenPlusOverThePlayer()
    {
        var fx = Assert.Single(BeatEffects.For(Snap(40, 100), Snap(65, 100), Log(("You restore 25 HP.", LogLevel.Heal))));
        Assert.True(fx.OnPlayer);
        Assert.Equal(FxKind.Heal, fx.Kind);
        Assert.Equal("+25", fx.Text);
    }

    [Fact]
    public void EnemyMiss_ShowsMissOverThePlayer()
    {
        var fx = Assert.Single(BeatEffects.For(Snap(100, 100), Snap(100, 100), Log(("  Murloc attacks and misses you!", LogLevel.Miss))));
        Assert.True(fx.OnPlayer);
        Assert.Equal("Miss", fx.Text);
    }

    [Fact]
    public void EnemyDodge_ShowsDodgeOverTheEnemy()
    {
        var fx = Assert.Single(BeatEffects.For(Snap(100, 100), Snap(100, 100), Log(("  Murloc dodges your attack!", LogLevel.Dodge))));
        Assert.False(fx.OnPlayer);
        Assert.Equal("Dodge", fx.Text);
    }

    [Fact]
    public void NothingHappened_ShowsNothing()
        => Assert.Empty(BeatEffects.For(Snap(100, 100), Snap(100, 100), Log(("  ⏸  You wait.", LogLevel.Dim))));
}
