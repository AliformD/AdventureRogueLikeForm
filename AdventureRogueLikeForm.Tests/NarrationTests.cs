using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>Work Notes 4: the Pokémon-style narration box.</summary>
public class NarrationTests
{
    [Fact]
    public void Clean_RemovesIconsArrowsAndCosts()
    {
        Assert.Equal("You cast Frostbolt!", Narration.Clean("  ⚡ You cast Frostbolt!  [-15 mana]"));
        Assert.Equal("41 damage dealt to Goblin.", Narration.Clean("     → 41 damage dealt to Goblin."));
    }

    [Fact]
    public void LinesFor_KeepsWhatMatters_AndSkipsBookkeeping()
    {
        var lines = Narration.LinesFor(new[]
        {
            new LogEntry("\n  ══════ Round 1 ══════", LogLevel.Header),
            new LogEntry("  ⚡ You cast Frostbolt!  [-15 mana]", LogLevel.Damage),
            new LogEntry("     → Self-cast — guaranteed to connect.", LogLevel.System),
            new LogEntry("     → 41 damage dealt to Goblin. ★ CRITICAL!", LogLevel.DamageCrit),
            new LogEntry("     → Leech: +2 HP restored.", LogLevel.Heal),
            new LogEntry("  [DBG] Final damage applied: 41", LogLevel.Debug),
        });
        Assert.Equal(new[] { "You cast Frostbolt!", "41 damage dealt to Goblin. CRITICAL!" }, lines);
    }

    [Fact]
    public void LinesFor_IsCappedSoBusyStepsDontDrag()
    {
        var many = Enumerable.Range(1, 10).Select(i => new LogEntry($"Hit {i}", LogLevel.Damage));
        Assert.Equal(Narration.MaxLinesPerStep, Narration.LinesFor(many).Count);
    }

    [Fact]
    public void FasterSpeeds_TypeAndWaitLess()
    {
        Assert.True(Narration.LetterDelayMs(TextSpeed.Slow) > Narration.LetterDelayMs(TextSpeed.Normal));
        Assert.True(Narration.LetterDelayMs(TextSpeed.Normal) > Narration.LetterDelayMs(TextSpeed.Fast));
        Assert.Equal(0, Narration.LetterDelayMs(TextSpeed.Instant));
        Assert.True(Narration.HoldMs(TextSpeed.Slow) > Narration.HoldMs(TextSpeed.Fast));
    }
}
