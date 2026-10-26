using AdventureRogueLikeForm.Logic;
using Newtonsoft.Json;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 4B: spell fields that used to do nothing
/// (buffPercentCrit, buffPercentDodge, piercesArmor).
/// </summary>
public class Phase4BSpellFieldTests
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

    private static Character MakePlayer() => new Character
    {
        Name = "Hero", ClassType = "Warrior", Level = 10,
        Hp = 1000, MaxHp = 1000, Mana = 100, MaxMana = 100, Speed = 100,
    };

    private static Enemy MakeEnemy() => new("Test Warrior", "Warrior", "Beast", 1000, 20, 80, 10, false) { Level = 10 };

    private static CombatEngine StartFight(double roll, params Spell[] spells)
    {
        var engine = new CombatEngine(new FixedRandom(roll));
        engine.StartCombat(MakePlayer(), MakeEnemy(), spells.ToList());
        return engine;
    }

    private static Spell Strike(bool pierces) => new()
    {
        SpellName = "Strike", SpellType = "Damage", SpellRange = "Melee",
        School = SpellSchool.Physical, Damage = 100, PiercesArmor = pierces, CanSpellMiss = false,
    };

    private static Spell Buff(int crit = 0, int dodge = 0) => new()
    {
        SpellName = "Focus", SpellType = "Buff", SpellRange = "Ranged",
        IsSelfCast = true, SpellIsBuff = true, BuffDuration = 3,
        BuffPercentCrit = crit == 0 ? null : crit,
        BuffPercentDodge = dodge == 0 ? null : dodge,
    };

    [Fact]
    public void PiercingSpell_IgnoresArmor()
    {
        int Dealt(bool pierces)
        {
            var engine = StartFight(0.99, Strike(pierces));
            engine.ExecuteRound(PlayerAction.Cast(0));
            return 1000 - engine.EnemyCurrentHP;
        }

        Assert.True(Dealt(true) > Dealt(false));
    }

    [Fact]
    public void CritBuff_RaisesCritChance_SoALowRollNowCrits()
    {
        // A roll of 0.30 misses the base crit chance but beats it with +40%.
        var withoutBuff = StartFight(0.30, Strike(false));
        var r1 = withoutBuff.ExecuteRound(PlayerAction.Cast(0));
        Assert.DoesNotContain(r1.Log, e => e.Text.Contains("damage dealt") && e.Text.Contains("CRITICAL"));   // the enemy's hits don't count

        var withBuff = StartFight(0.30, Strike(false));
        withBuff.PlayerEffects.Add(new ActiveEffect("Focus", "buff", 0, 3, true) { CritModPercent = 40 });
        var r2 = withBuff.ExecuteRound(PlayerAction.Cast(0));
        Assert.Contains(r2.Log, e => e.Text.Contains("damage dealt") && e.Text.Contains("CRITICAL"));
    }

    [Fact]
    public void DodgeBuff_MakesTheEnemyMissMore()
    {
        // A roll of 0.30 is above the base dodge chance but under +50%.
        var engine = StartFight(0.30);
        engine.PlayerEffects.Add(new ActiveEffect("Evasion", "buff", 0, 3, true) { DodgeModPercent = 50 });

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.Contains(result.Log, e => e.Text.Contains("You dodge"));
    }

    [Fact]
    public void BuffListener_CopiesCritAndDodgeFromTheSpell()
    {
        var engine = StartFight(0.99, Buff(crit: 25, dodge: 10));

        engine.ExecuteRound(PlayerAction.Cast(0));

        var fx = engine.PlayerEffects.Single(e => e.Name == "Focus");
        Assert.Equal(25, fx.CritModPercent);
        Assert.Equal(10, fx.DodgeModPercent);
    }
}
