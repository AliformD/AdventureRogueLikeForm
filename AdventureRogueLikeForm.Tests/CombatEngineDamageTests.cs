using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

public class CombatEngineDamageTests
{
    [Fact]
    public void CalculateDamage_Physical_UsesArmorMitigation()
    {
        var engineWithArmor = new CombatEngine(rngSeed: 12345);
        var engineWithBlock = new CombatEngine(rngSeed: 12345);

        int damageWithArmor = engineWithArmor.CalculateDamageForTesting(
            baseDamage: 100,
            isPhysical: true,
            defenderLevel: 20,
            defenderArmor: 500,
            defenderBlock: 0);

        int damageWithOnlyBlock = engineWithBlock.CalculateDamageForTesting(
            baseDamage: 100,
            isPhysical: true,
            defenderLevel: 20,
            defenderArmor: 0,
            defenderBlock: 500);

        Assert.True(damageWithArmor < damageWithOnlyBlock);
    }

    [Fact]
    public void CalculateDamage_Spell_UsesBlockMitigation()
    {
        var engineWithBlock = new CombatEngine(rngSeed: 12345);
        var engineWithArmor = new CombatEngine(rngSeed: 12345);

        int damageWithBlock = engineWithBlock.CalculateDamageForTesting(
            baseDamage: 100,
            isPhysical: false,
            defenderLevel: 20,
            defenderArmor: 0,
            defenderBlock: 500);

        int damageWithOnlyArmor = engineWithArmor.CalculateDamageForTesting(
            baseDamage: 100,
            isPhysical: false,
            defenderLevel: 20,
            defenderArmor: 500,
            defenderBlock: 0);

        Assert.True(damageWithBlock < damageWithOnlyArmor);
    }

    [Fact]
    public void CalculateDamage_WithFixedSeed_IsDeterministic()
    {
        var engineA = new CombatEngine(rngSeed: 9876);
        var engineB = new CombatEngine(rngSeed: 9876);

        int firstA = engineA.CalculateDamageForTesting(120, true, 15, 200, 50);
        int secondA = engineA.CalculateDamageForTesting(120, false, 15, 200, 50);

        int firstB = engineB.CalculateDamageForTesting(120, true, 15, 200, 50);
        int secondB = engineB.CalculateDamageForTesting(120, false, 15, 200, 50);

        Assert.Equal(firstA, firstB);
        Assert.Equal(secondA, secondB);
    }
}
