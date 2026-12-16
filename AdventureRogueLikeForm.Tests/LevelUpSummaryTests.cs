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

    [Fact]
    public void MainRows_ShowsTheClassKeyStats_AndTopsUpToFour()
    {
        var all = new List<LevelUpSummary.Row>
        {
            new("Health", 95, 103), new("Energy", 100, 102), new("Strength", 3, 4), new("Dexterity", 10, 13),
            new("Intellect", 2, 3), new("Attack Power", 10, 13), new("Spell Power", 2, 3), new("Armor", 5, 7),
            new("Dodge Rating", 7, 10), new("Haste", 3, 5),
        };
        Assert.Equal(new[] { "Health", "Dexterity", "Attack Power", "Dodge Rating" },
            LevelUpSummary.MainRows(all, "Monk").Select(r => r.Stat).ToArray());
        // Mage key stats without Mana in the list: the biggest other gain fills the 4th spot.
        var caster = new List<LevelUpSummary.Row> { new("Health", 80, 86), new("Strength", 2, 3), new("Intellect", 10, 14), new("Spell Power", 10, 14), new("Haste", 1, 3) };
        Assert.Equal(new[] { "Health", "Intellect", "Spell Power", "Haste" }, LevelUpSummary.MainRows(caster, "Mage").Select(r => r.Stat).ToArray());
        Assert.Equal(4, LevelUpSummary.MainRows(all, "Druid").Count);
        Assert.Equal("Health", LevelUpSummary.MainRows(all, "Druid")[0].Stat);
    }
}
