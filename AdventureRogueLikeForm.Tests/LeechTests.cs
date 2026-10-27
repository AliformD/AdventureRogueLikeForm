using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Work Notes item 8: Leech is not a default stat on every class. Only classes built
/// around it (Warlock) start with it, and random gear never rolls it.
/// </summary>
public class LeechTests
{
    [Fact]
    public void OnlyWarlocksStartWithLeech()
    {
        var classes = ClassDefinitionLoader.LoadFromJson(FightSimulator.FindDataFile("ClassDefinitions.json"));
        Assert.NotEmpty(classes);
        foreach (var def in classes)
        {
            if (def.ClassName == "Warlock")
                Assert.True(def.BaseStats.Leech > 0, "Warlock should keep its leech");
            else
                Assert.True(def.BaseStats.Leech == 0, $"{def.ClassName} should not start with leech");
        }
    }

    [Fact]
    public void NewGear_NeverRollsLeech()
    {
        var generator = new LootGenerator(new Random(11));
        foreach (var cls in new[] { "Warrior", "Rogue", "Warlock", "Monk" })
        {
            var player = new Character { Name = "Hero", ClassType = cls, Level = 20 };
            for (int i = 0; i < 200; i++)
                Assert.DoesNotContain(generator.Generate(player).Stats, s => s.Stat.Equals("Leech", StringComparison.OrdinalIgnoreCase));
        }
    }
}
