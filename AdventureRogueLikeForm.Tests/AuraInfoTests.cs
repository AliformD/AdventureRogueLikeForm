using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>Work Notes 7: the WoW-style buff/debuff bar.</summary>
public class AuraInfoTests
{
    private static ActiveEffect Fx(string name, string type, int turns, bool buff = false)
        => new ActiveEffect(name, type, 0, turns, buff);

    [Theory]
    [InlineData("Frost Nova", "FN")]
    [InlineData("Silence", "Si")]
    [InlineData("Corruption DoT", "Co")]
    [InlineData("Mark of the Wild", "MO")]
    public void Initials_AreOneOrTwoLetters(string name, string expected)
        => Assert.Equal(expected, AuraInfo.Initials(name));

    [Fact]
    public void Order_PutsCcFirstThenDebuffsThenBuffs()
    {
        var list = AuraInfo.Order(new[]
        {
            Fx("Inner Fire", "buff", 5, buff: true),
            Fx("Corruption", "dot", 3),
            Fx("Stun", "cc", 1),
            Fx("__Hidden", "debuff", 9),
        });
        Assert.Equal(new[] { "Stun", "Corruption", "Inner Fire" }, list.Select(f => f.Name));
    }

    [Fact]
    public void CcBanner_NamesTheControlAndTurnsLeft()
    {
        Assert.Null(AuraInfo.CcBanner(new[] { Fx("Corruption", "dot", 3) }));
        Assert.Equal("STUNNED  ·  2 rounds", AuraInfo.CcBanner(new[] { Fx("Stun", "cc", 2) }));
        Assert.Equal("SILENCED  ·  1 round", AuraInfo.CcBanner(new[] { Fx("Silence", "cc", 1) }));
    }

    [Fact]
    public void Stun_LosesTheTurn_ButSlowDoesNot()
    {
        Assert.True(AuraInfo.CcStopsTurn(new[] { Fx("Stun", "cc", 1) }));
        Assert.False(AuraInfo.CcStopsTurn(new[] { Fx("Slow", "cc", 1) }));
    }
}
