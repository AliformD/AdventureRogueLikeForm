using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>Tests for Phase 7D-2: enemy card border art by family and tier.</summary>
public class Phase7DEnemyFrameTests
{
    private static Enemy Make(string name, string type, bool elite = false)
        => new(name, "Warrior", type, 100, 10, 5, 10, elite) { Level = 5 };

    [Theory]
    [InlineData("Skeleton", "Undead", FrameMotif.Bones)]
    [InlineData("Naga", "Sea", FrameMotif.Waves)]
    [InlineData("Wolf", "Beast", FrameMotif.Claws)]
    [InlineData("Golem", "Construct", FrameMotif.Rivets)]
    [InlineData("Dragon", "Dragonkin", FrameMotif.Scales)]
    [InlineData("Imp", "Demon", FrameMotif.Spikes)]
    [InlineData("Goblin", "Humanoid", FrameMotif.Plain)]
    [InlineData("Something New", "Humanoid", FrameMotif.Plain)]
    public void Family_ComesFromTheEnemyType(string type, string family, FrameMotif motif)
    {
        var style = EnemyFrame.For(Make("Test", type));
        Assert.Equal(family, style.Family);
        Assert.Equal(motif, style.Motif);
    }

    [Fact]
    public void EveryTypeTheGameCanRoll_HasItsOwnFamily_ExceptHumanoids()
    {
        var humanoids = new[] { "Goblin", "Troll", "Ogre" };
        foreach (var type in EnemyPools.Types.Except(humanoids))
            Assert.True(EnemyFrame.FamilyOf(type) != "Humanoid", $"{type} has no border family");
    }

    [Fact]
    public void Tiers_GetThickerFramesAndATag()
    {
        var normal = EnemyFrame.For(Make("Wolf", "Wolf"));
        var elite = EnemyFrame.For(Make("Elite Wolf", "Wolf", elite: true));
        var legendary = EnemyFrame.For(Make("Legendary Wolf", "Wolf", elite: true));
        var boss = EnemyFrame.For(new Enemy("Big Boss", "Warrior", "Wolf", 500, 20, 10, 10, true) { UsesScript = true });

        Assert.Equal("", normal.TierLabel);
        Assert.Equal("ELITE", elite.TierLabel);
        Assert.Equal("LEGENDARY", legendary.TierLabel);
        Assert.Equal("BOSS", boss.TierLabel);
        Assert.True(elite.Thickness > normal.Thickness);
        Assert.True(legendary.Thickness >= elite.Thickness);
    }
}
