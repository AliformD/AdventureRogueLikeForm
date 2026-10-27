using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>Work Notes 5: direct heals can crit (50% more), and the log marks them so they can be coloured.</summary>
public class CritHealTests
{
    private sealed class FixedRandom : Random
    {
        private readonly double _value;
        public FixedRandom(double value) { _value = value; }
        protected override double Sample() => _value;
        public override double NextDouble() => _value;
        public override int Next() => 0;
        public override int Next(int maxValue) => (int)(_value * maxValue);
        public override int Next(int minValue, int maxValue) => minValue;
    }

    private static Spell Heal() => new()
    {
        SpellName = "Mend", SpellType = "Heal", SpellRange = "Ranged", IsSelfCast = true, HealAmount = 40,
    };

    private static (int healed, CombatActionResult round) CastHeal(double roll)
    {
        var player = new Character
        {
            Name = "Hero", ClassType = "Priest", Level = 10,
            Hp = 10, MaxHp = 1000, Mana = 100, MaxMana = 100, Speed = 100, CritRating = 50,
        };
        var engine = new CombatEngine(new FixedRandom(roll));
        engine.StartCombat(player, new Enemy("Dummy", "Warrior", "Beast", 1000, 0, 0, 1, false), new List<Spell> { Heal() });
        var round = engine.ExecuteRound(PlayerAction.Cast(0));
        return (engine.GetPlayerHealAmount(Heal()), round);
    }

    [Fact]
    public void LowRoll_CritsTheHeal()
    {
        var (baseHeal, round) = CastHeal(0.0);
        var line = Assert.Single(round.Log, e => e.Level == LogLevel.HealCrit);
        Assert.Contains($"{(int)(baseHeal * CombatEngine.HealCritMultiplier)} HP", line.Text);
        Assert.Contains("CRITICAL HEAL", line.Text);
    }

    [Fact]
    public void HighRoll_IsANormalHeal()
    {
        var (baseHeal, round) = CastHeal(0.99);
        Assert.DoesNotContain(round.Log, e => e.Level == LogLevel.HealCrit);
        Assert.Contains(round.Log, e => e.Level == LogLevel.Heal && e.Text.Contains($"{baseHeal} HP"));
    }
}
