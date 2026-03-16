using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

public class CombatEngineDamageTests
{
    [Fact]
    public void CalculateDamage_WithFixedSeed_IsDeterministic()
    {
        const int seed = 1337;

        int first = CombatEngine.CalculateDamage(
            baseDamage: 120,
            isPhysical: true,
            defenderLevel: 20,
            defenderArmorRating: 40,
            defenderBlockRating: 0,
            rng: new Random(seed),
            includeVariance: true);

        int second = CombatEngine.CalculateDamage(
            baseDamage: 120,
            isPhysical: true,
            defenderLevel: 20,
            defenderArmorRating: 40,
            defenderBlockRating: 0,
            rng: new Random(seed),
            includeVariance: true);

        Assert.Equal(first, second);
    }

    [Fact]
    public void CalculateDamage_Physical_UsesArmorMitigationOnce()
    {
        int baseDamage = 150;
        int defenderLevel = 25;
        int defenderArmor = 60;

        int actual = CombatEngine.CalculateDamage(
            baseDamage,
            isPhysical: true,
            defenderLevel,
            defenderArmorRating: defenderArmor,
            defenderBlockRating: 999,
            rng: new Random(0),
            includeVariance: false);

        double armorMitigation = CombatStatScaler.Default.GetArmorMitigation(defenderLevel, defenderArmor);
        int expected = Math.Max(1, (int)(baseDamage * (1.0 - armorMitigation)));

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void CalculateDamage_Spell_UsesBlockMitigationOnce()
    {
        int baseDamage = 150;
        int defenderLevel = 25;
        int defenderBlock = 75;

        int actual = CombatEngine.CalculateDamage(
            baseDamage,
            isPhysical: false,
            defenderLevel,
            defenderArmorRating: 999,
            defenderBlockRating: defenderBlock,
            rng: new Random(0),
            includeVariance: false);

        double blockMitigation = CombatStatScaler.Default.GetBlockMitigation(defenderLevel, defenderBlock);
        int expected = Math.Max(1, (int)(baseDamage * (1.0 - blockMitigation)));

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void CalculateDamage_HigherDefenderMitigation_ReducesDamage()
    {
        int lowMitigation = CombatEngine.CalculateDamage(
            baseDamage: 120,
            isPhysical: true,
            defenderLevel: 10,
            defenderArmorRating: 5,
            defenderBlockRating: 0,
            rng: new Random(10),
            includeVariance: false);

        int highMitigation = CombatEngine.CalculateDamage(
            baseDamage: 120,
            isPhysical: true,
            defenderLevel: 10,
            defenderArmorRating: 120,
            defenderBlockRating: 0,
            rng: new Random(10),
            includeVariance: false);

        Assert.True(highMitigation < lowMitigation);
    }
}
