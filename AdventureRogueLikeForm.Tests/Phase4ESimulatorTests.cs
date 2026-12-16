using AdventureRogueLikeForm.Logic;
using Xunit;
using Xunit.Abstractions;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// The fight simulator. The small test runs every time. The big one only runs when you ask for it:
/// set the environment variable RUN_SIMULATOR=1 (and optionally SIM_FIGHTS=1000), then run
/// the test "Simulator_FullRun". It prints a win-rate table and saves it to simulator-results.md.
/// </summary>
public class Phase4ESimulatorTests
{
    private readonly ITestOutputHelper _output;
    public Phase4ESimulatorTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void Simulator_EveryClassFinishesItsFights()
    {
        var spells = FightSimulator.LoadGameData();

        foreach (var className in FightSimulator.Classes)
        {
            var result = FightSimulator.Simulate(className, level: 5, fights: 3, spells, seed: 1);

            Assert.Equal(3, result.Fights);
            Assert.InRange(result.WinRate, 0, 100);
            Assert.True(result.AverageRounds > 0, $"{className} never took a turn");
        }
    }

    [Fact]
    public void Simulator_SameSeedGivesSameResult()
    {
        var spells = FightSimulator.LoadGameData();

        var a = FightSimulator.Simulate("Mage", 10, 5, spells, seed: 42);
        var b = FightSimulator.Simulate("Mage", 10, 5, spells, seed: 42);

        Assert.Equal(a.Wins, b.Wins);
        Assert.Equal(a.RoundsTotal, b.RoundsTotal);
    }

    [Fact]
    public void Simulator_FullRun()
    {
        if (Environment.GetEnvironmentVariable("RUN_SIMULATOR") != "1")
            return;   // opt-in: this takes a while

        int fights = int.TryParse(Environment.GetEnvironmentVariable("SIM_FIGHTS"), out var n) ? n : 1000;
        // SIM_LEVELS picks the levels, for example "1,3,5". Default: 1, 5, 10, 20, 30, 40, 50.
        var levels = (Environment.GetEnvironmentVariable("SIM_LEVELS") ?? "1,5,10,20,30,40,50")
            .Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
        var spells = FightSimulator.LoadGameData();
        var results = new List<FightSimulator.Result>();

        // SIM_SEED=text makes every roll repeatable, spell listeners included (they draw from the run's
        // seeded random source). Use it to check that a code move changed no numbers: same seed, same table.
        string? simSeed = Environment.GetEnvironmentVariable("SIM_SEED");
        if (!string.IsNullOrEmpty(simSeed)) GameRandom.Begin(simSeed);
        try
        {
            foreach (var className in FightSimulator.Classes.Concat(FightSimulator.DruidVariants))
                foreach (int level in levels)
                    results.Add(FightSimulator.Simulate(className, level, fights, spells, seed: level * 1000 + className.Length));
        }
        finally
        {
            if (!string.IsNullOrEmpty(simSeed)) GameRandom.End();
        }

        string table = FightSimulator.ToMarkdown(results, fights);
        _output.WriteLine(table);
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "simulator-results.md"), table);
    }
}
