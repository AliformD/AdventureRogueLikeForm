using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 4D: Classic-style stats. No Mastery, no Versatility, crits are always x2.
/// </summary>
public class Phase4DClassicStatTests
{
    [Theory]
    [InlineData(1, 0)]
    [InlineData(10, 500)]
    [InlineData(50, 99999)]
    public void CritDamage_IsAlwaysDouble(int level, double rating)
        => Assert.Equal(2.0, CombatStatScaler.Default.GetCritEffectMultiplier(level, rating));

    [Fact]
    public void Versatility_AddsNothingToAttackOrSpellPower()
    {
        var player = new Character { Name = "Hero", ClassType = "Warrior", Level = 10, Strength = 20, Intellect = 5 };
        player.UpdateCombatStats();
        int attackBefore = player.AttackPower;
        int spellBefore = player.SpellPower;

        player.Versatility = 600;
        player.UpdateCombatStats();

        Assert.Equal(attackBefore, player.AttackPower);
        Assert.Equal(spellBefore, player.SpellPower);
    }

    [Fact]
    public void NewGear_NeverRollsVersatilityOrMastery()
    {
        var generator = new LootGenerator(new Random(7));
        var player = new Character { Name = "Hero", ClassType = "Hunter", Level = 20 };
        var retired = new[] { "versatility", "mastery" };

        for (int i = 0; i < 300; i++)
        {
            var item = generator.Generate(player);
            Assert.DoesNotContain(item.Stats, s => retired.Contains(s.Stat.ToLowerInvariant()));
        }
    }
}
