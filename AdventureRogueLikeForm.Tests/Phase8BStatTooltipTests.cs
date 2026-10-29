using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Controllers;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 8B: the hover boxes on the Character page explain each stat
/// with the hero's own numbers, and the class decides which stat makes Attack Power.
/// </summary>
public class Phase8BStatTooltipTests
{
    private static readonly string[] Rows =
    {
        "Strength", "Intellect", "Dexterity", "Attack Power", "Spell Power",
        "Crit Chance", "Crit Damage", "Haste", "Hit",
        "Armor", "Block", "Dodge", "Parry", "Leech",
        "Level", "Experience", "Gold", "Talent Points", "World bosses",
    };

    private static Character Make(string className)
    {
        var spells = FightSimulator.LoadGameData();
        var c = GameRun.CreatePlayerForClass(className);
        c.EquippedSpells = RunFlowController.StarterSpells(className, spells);
        return c;
    }

    [Theory]
    [InlineData("Warrior")]
    [InlineData("Mage")]
    [InlineData("Monk")]
    [InlineData("Shaman")]
    [InlineData("Warlock")]
    public void EveryRow_HasText_StartingWithItsName(string className)
    {
        var hero = Make(className);
        foreach (var row in Rows)
        {
            string text = StatExplainer.Explain(row, hero);
            Assert.False(string.IsNullOrWhiteSpace(text), $"{row} has no hover text");
            Assert.StartsWith(row, text);
        }
    }

    [Fact]
    public void Strength_CountsForWarrior_ButNotForMonk()
    {
        Assert.Contains("1 Strength = 1 Attack Power", StatExplainer.Explain("Strength", Make("Warrior")));
        Assert.Contains("does not raise your damage", StatExplainer.Explain("Strength", Make("Monk")));
        Assert.Contains("1 Dexterity = 1 Attack Power", StatExplainer.Explain("Dexterity", Make("Monk")));
    }

    [Fact]
    public void AttackPower_ShowsTheFormulaWithTheHerosNumbers()
    {
        var warrior = Make("Warrior");
        string text = StatExplainer.Explain("Attack Power", warrior);
        Assert.Contains($"= {warrior.Strength} + {warrior.AttackPower - warrior.Strength} = {warrior.AttackPower}", text);
        Assert.Contains("Attack Power × spell's AP number", text);
    }

    [Fact]
    public void SpellPower_WorksThroughAnEquippedSpell_ForACaster()
    {
        var mage = Make("Mage");
        string text = StatExplainer.Explain("Spell Power", mage);
        Assert.Contains("Your spells", text);
        Assert.Contains($"{mage.SpellPower} ×", text);
    }

    [Fact]
    public void UnknownStat_HasNoText()
        => Assert.Equal("", StatExplainer.Explain("Not a stat", Make("Warrior")));
}
