using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Controllers;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>The seed typed on Create Your Hero starts that run; an empty box gives a random seed.</summary>
[Collection("Enemy spell library")]
public class SeedEntryTests
{
    [Fact]
    public void TypedSeed_StartsThatRun()
    {
        var run = new RunFlowController().StartNewRun("Warrior", new List<Spell>(), new ProfileStateDto(), " My Seed ");
        Assert.Equal("my seed", run.RunSeed);
    }

    [Fact]
    public void SameSeed_GivesTheSameMap()
    {
        var a = new RunFlowController().StartNewRun("Warrior", new List<Spell>(), new ProfileStateDto(), "replay-me");
        a.EnsureMap();
        var b = new RunFlowController().StartNewRun("Warrior", new List<Spell>(), new ProfileStateDto(), "replay-me");
        b.EnsureMap();
        Assert.Equal(a.Map!.Nodes.Select(n => n.Type), b.Map!.Nodes.Select(n => n.Type));
    }

    [Fact]
    public void NoSeed_GetsARandomOne()
    {
        var run = new RunFlowController().StartNewRun("Warrior", new List<Spell>(), new ProfileStateDto(), null);
        Assert.False(string.IsNullOrWhiteSpace(run.RunSeed));
    }
}
