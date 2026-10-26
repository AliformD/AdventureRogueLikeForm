using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 7E-3: class starting stats follow Classic's shape.
/// Plate wearers are the toughest, cloth casters the most fragile, and every class
/// starts with real points in the main stat its attacks scale from.
/// </summary>
public class Phase7EClassStatsTests
{
    private static readonly string[] Plate = { "Warrior", "Paladin" };
    private static readonly string[] Medium = { "Hunter", "Rogue", "Monk", "Shaman" };
    private static readonly string[] Cloth = { "Mage", "Priest", "Warlock" };

    private static Character Make(string className)
    {
        FightSimulator.LoadGameData();
        return GameRun.CreatePlayerForClass(className);
    }

    [Fact]
    public void PlateIsTougherThanMail_AndMailIsTougherThanCloth()
    {
        int weakestPlate = Plate.Min(c => Make(c).MaxHp);
        int toughestMedium = Medium.Max(c => Make(c).MaxHp);
        int weakestMedium = Medium.Min(c => Make(c).MaxHp);
        int toughestCloth = Cloth.Max(c => Make(c).MaxHp);
        Assert.True(weakestPlate > toughestMedium, "plate classes should have the most HP");
        Assert.True(weakestMedium > toughestCloth, "cloth classes should have the least HP");

        Assert.True(Plate.Min(c => Make(c).Armor) > Medium.Max(c => Make(c).Armor));
        Assert.True(Medium.Min(c => Make(c).Armor) > Cloth.Max(c => Make(c).Armor));
    }

    [Theory]
    [InlineData("Warrior", "Strength")]
    [InlineData("Paladin", "Strength")]
    [InlineData("Hunter", "Dexterity")]
    [InlineData("Rogue", "Dexterity")]
    [InlineData("Monk", "Dexterity")]
    [InlineData("Shaman", "Intellect")]
    [InlineData("Mage", "Intellect")]
    [InlineData("Priest", "Intellect")]
    [InlineData("Warlock", "Intellect")]
    public void EveryClass_StartsWithItsMainStatHighest(string className, string mainStat)
    {
        var p = Make(className);
        var stats = new Dictionary<string, int>
        {
            ["Strength"] = p.Strength, ["Dexterity"] = p.Dexterity, ["Intellect"] = p.Intellect,
        };
        Assert.True(stats[mainStat] >= 8, $"{className} starts with only {stats[mainStat]} {mainStat}");
        Assert.Equal(mainStat, stats.MaxBy(s => s.Value).Key);
        Assert.True(p.AttackPower > 0 || p.SpellPower > 0);
    }

    [Theory]
    [MemberData(nameof(Phase7EFillerTests.AllClasses), MemberType = typeof(Phase7EFillerTests))]
    public void Speed_IsOnTheSameScaleAsLevelOneEnemies(string className)
    {
        // Level 1 enemies roll between about 11 and 13.6 speed.
        var p = Make(className);
        Assert.InRange(p.EffectiveSpeed, 10f, 17f);
    }

    [Theory]
    [MemberData(nameof(Phase7EFillerTests.AllClasses), MemberType = typeof(Phase7EFillerTests))]
    public void LevelUpGrowth_HasNoRunawayStat(string className)
    {
        // Mage used to gain 31 mastery a level; every rating now grows by a few points.
        var g = Make(className).GrowthTemplate;
        foreach (var (name, value) in new[]
                 {
                     ("crit", g.Crit), ("critEffect", g.CritEffect), ("dodge", g.Dodge), ("parry", g.Parry),
                     ("block", g.Block), ("haste", g.Haste), ("mastery", g.Mastery), ("hit", g.HitRating),
                 })
            Assert.True(value <= 4, $"{className} gains {value} {name} per level");
        Assert.InRange(g.Hp, 5, 12);
    }

    [Theory]
    [InlineData("Mage")]
    [InlineData("Priest")]
    [InlineData("Warlock")]
    [InlineData("Hunter")]
    [InlineData("Rogue")]
    [InlineData("Monk")]
    public void ClassesWithoutAShield_CannotBlock(string className)
    {
        var p = Make(className);
        Assert.Equal(0, p.Block);
        Assert.Equal(0, p.GrowthTemplate.Block);
    }
}
