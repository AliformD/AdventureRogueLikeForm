using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Cooldowns and durations count full rounds (your turn + the enemy's turn).
/// A 3-round cooldown blocks the spell for the next 3 rounds, not 2.
/// </summary>
public class RoundTimingTests
{
    private sealed class FixedRandom : Random
    {
        protected override double Sample() => 0.5;
        public override double NextDouble() => 0.5;
        public override int Next() => 0;
        public override int Next(int maxValue) => 0;
        public override int Next(int minValue, int maxValue) => minValue;
    }

    private static Character MakePlayer(float speed = 20) => new Character
    {
        Name = "Hero", ClassType = "Warrior", Level = 10,
        Hp = 5000, MaxHp = 5000, Mana = 100, MaxMana = 100, Speed = speed,
    };

    private static Enemy MakeEnemy(int spd = 10)
        => new Enemy("Test Wolf", "Warrior", "Beast", 100000, 1, 10, spd, false);

    private static Spell Strike(int cooldown = 0, string? cc = null, int? ccTurns = null) => new Spell
    {
        SpellName = cooldown > 0 ? "Big Strike" : "Strike",
        Damage = 5, Cooldown = cooldown, CanSpellMiss = false,
        CrowdControlEffect = cc!, CrowdControlDuration = ccTurns,
    };

    private static CombatEngine Start(Character p, Enemy e, List<Spell> spells)
    {
        var engine = new CombatEngine(new FixedRandom());
        engine.StartCombat(p, e, spells);
        return engine;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Cooldown_BlocksTheSpellForThatManyFullRounds(int cooldown)
    {
        var engine = Start(MakePlayer(), MakeEnemy(), new List<Spell> { Strike(cooldown), Strike() });

        engine.ExecuteRound(PlayerAction.Cast(0));            // round 1: cast it
        Assert.Equal(cooldown, engine.SpellCooldowns[0]);    // shows the full cooldown after the round

        for (int round = 0; round < cooldown; round++)
        {
            var blocked = engine.ExecuteRound(PlayerAction.Cast(0));
            Assert.True(blocked.NotEnoughResource, $"should still be on cooldown in blocked round {round + 1}");
            engine.ExecuteRound(PlayerAction.Cast(1));        // spend the round on the filler
        }

        Assert.Equal(0, engine.SpellCooldowns[0]);
        Assert.False(engine.ExecuteRound(PlayerAction.Cast(0)).NotEnoughResource);
    }

    [Theory]
    [InlineData(30)]   // player acts first
    [InlineData(1)]    // enemy acts first
    public void Stun_CostsTheEnemyExactlyThatManyTurns(float playerSpeed)
    {
        var engine = Start(MakePlayer(playerSpeed), MakeEnemy(spd: 10),
            new List<Spell> { Strike(cc: "Stun", ccTurns: 2), Strike() });

        int lost = 0;
        var first = engine.ExecuteRound(PlayerAction.Cast(0));
        lost += first.Log.Count(l => l.Text.Contains("is stunned") && l.Text.Contains("cannot act"));
        for (int i = 0; i < 4; i++)
        {
            var r = engine.ExecuteRound(PlayerAction.Cast(1));
            lost += r.Log.Count(l => l.Text.Contains("is stunned") && l.Text.Contains("cannot act"));
        }
        Assert.Equal(2, lost);
    }
}
