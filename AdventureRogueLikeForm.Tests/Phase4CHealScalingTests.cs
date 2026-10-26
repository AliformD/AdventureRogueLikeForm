using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 4C: heals grow with Spell Power, like damage does.
/// </summary>
public class Phase4CHealScalingTests
{
    private sealed class FixedRandom : Random
    {
        private readonly double _value;
        public FixedRandom(double value) { _value = value; }
        protected override double Sample() => _value;
        public override double NextDouble() => _value;
        public override int Next() => 0;
        public override int Next(int maxValue) => 0;
        public override int Next(int minValue, int maxValue) => minValue;
    }

    private static Character MakePlayer(int spellPower) => new Character
    {
        Name = "Hero", ClassType = "Priest", Level = 10,
        Hp = 10, MaxHp = 1000, Mana = 100, MaxMana = 100, Speed = 100,
        BonusSpellPower = spellPower,
    };

    private static Spell Heal(float? spellPowerModifier = null, bool overTime = false) => new()
    {
        SpellName = "Mend", SpellType = "Heal", SpellRange = "Ranged",
        IsSelfCast = true, HealAmount = 40, SpellPowerModifier = spellPowerModifier,
        IsHealOverTime = overTime, HotHealDuration = overTime ? 4 : null,
    };

    private static CombatEngine StartFight(Character player, Spell spell)
    {
        var engine = new CombatEngine(new FixedRandom(0.99));
        engine.StartCombat(player, new Enemy("Dummy", "Warrior", "Beast", 1000, 1, 0, 1, false), new List<Spell> { spell });
        return engine;
    }

    [Fact]
    public void HealAmount_IsBasePlusSpellPowerTimesModifier()
    {
        var player = MakePlayer(spellPower: 100);
        player.UpdateCombatStats();
        var engine = StartFight(player, Heal(spellPowerModifier: 0.8f));

        Assert.Equal(40 + (int)(0.8f * player.SpellPower), engine.GetPlayerHealAmount(Heal(0.8f)));
    }

    [Fact]
    public void MoreSpellPower_HealsMore()
    {
        int HealedBy(int spellPower)
        {
            var player = MakePlayer(spellPower);
            player.UpdateCombatStats();
            var engine = StartFight(player, Heal(0.8f));
            engine.ExecuteRound(PlayerAction.Cast(0));
            return engine.Player.Hp;
        }

        Assert.True(HealedBy(200) > HealedBy(0));
    }

    [Fact]
    public void HealOverTime_SpreadsTheScaledTotalOverItsDuration()
    {
        var player = MakePlayer(spellPower: 100);
        player.UpdateCombatStats();
        var spell = Heal(0.8f, overTime: true);
        var engine = StartFight(player, spell);

        engine.ExecuteRound(PlayerAction.Cast(0));

        var hot = engine.PlayerEffects.Single(e => e.Type == "hot");
        Assert.Equal(engine.GetPlayerHealAmount(spell) / 4, hot.Magnitude);
    }
}
