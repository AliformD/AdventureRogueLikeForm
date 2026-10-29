using System.Linq;
using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>Tests for the "before → after" stat rows on the victory screen after a level up.</summary>
public class LevelUpSummaryTests
{
    [Theory]
    [InlineData("Warrior")]
    [InlineData("Mage")]
    [InlineData("Rogue")]
    public void Rows_MatchWhatLevelUpActuallyChanged(string className)
    {
        var p = GameRun.CreatePlayerForClass(className);
        int hp = p.MaxHp, mana = p.MaxMana, ap = p.AttackPower, sp = p.SpellPower, armor = p.Armor;

        p.LevelUp();
        p.LevelUp();
        var rows = LevelUpSummary.Rows(p, 2).ToDictionary(r => r.Stat);

        Assert.Equal(hp, rows["Health"].Before);
        Assert.Equal(p.MaxHp, rows["Health"].After);
        if (rows.TryGetValue(p.ResourceName, out var res)) Assert.Equal(mana, res.Before);
        if (rows.TryGetValue("Attack Power", out var apRow)) Assert.Equal(ap, apRow.Before);
        if (rows.TryGetValue("Spell Power", out var spRow)) Assert.Equal(sp, spRow.Before);
        if (rows.TryGetValue("Armor", out var armorRow)) Assert.Equal(armor, armorRow.Before);
        Assert.All(rows.Values, r => Assert.NotEqual(0, r.Gain));
    }

    [Fact]
    public void Rows_EmptyWhenNoLevelGained()
    {
        var p = GameRun.CreatePlayerForClass("Warrior");
        Assert.Empty(LevelUpSummary.Rows(p, 0));
    }
}
