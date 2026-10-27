using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>Work Notes item 9: WoW Classic one-roll attack table for physical attacks.</summary>
public class AttackTableTests
{
    private static readonly AttackTable Table = new(miss: 0.05, dodge: 0.10, parry: 0.05, block: 0.05, crit: 0.20);

    [Theory]
    [InlineData(0.00, AttackOutcome.Miss)]
    [InlineData(0.049, AttackOutcome.Miss)]
    [InlineData(0.051, AttackOutcome.Dodge)]
    [InlineData(0.149, AttackOutcome.Dodge)]
    [InlineData(0.151, AttackOutcome.Parry)]
    [InlineData(0.201, AttackOutcome.Block)]
    [InlineData(0.251, AttackOutcome.Crit)]
    [InlineData(0.449, AttackOutcome.Crit)]
    [InlineData(0.451, AttackOutcome.Hit)]
    [InlineData(0.999, AttackOutcome.Hit)]
    public void OneRoll_IsLookedUpInClassicOrder(double roll, AttackOutcome expected)
        => Assert.Equal(expected, Table.Roll(roll));

    [Fact]
    public void BigAvoidance_PushesCritOffTheTable()
    {
        var table = new AttackTable(miss: 0.05, dodge: 0.50, parry: 0.30, block: 0.10, crit: 0.20);
        int crits = 0;
        for (int i = 0; i < 1000; i++)
            if (table.Roll(i / 1000.0) == AttackOutcome.Crit) crits++;
        Assert.InRange(crits, 49, 51);   // only 5% of the table is left for crits
    }

    [Fact]
    public void NoNormalHits_WhenTableIsFull()
    {
        var table = new AttackTable(miss: 0.5, dodge: 0.6);
        Assert.Equal(AttackOutcome.Dodge, table.Roll(0.99));
    }

    [Fact]
    public void MeleeEnemies_CanParry_CastersCannot()
    {
        Assert.Equal(0.05, new Enemy("A", "Warrior", "Beast", 100, 10, 5, 5, false).ParryChance);
        Assert.Equal(0.0, new Enemy("B", "Mage", "Beast", 100, 10, 5, 5, false).ParryChance);
        Assert.Equal(0.05, new Enemy("C", "Paladin", "Beast", 100, 10, 5, 5, false).BlockChance);
        Assert.Equal(0.0, new Enemy("D", "Rogue", "Beast", 100, 10, 5, 5, false).BlockChance);
    }
}
