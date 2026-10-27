using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Work Notes 12: one standard regen rate per resource, energy spent in bursts,
/// and Wait restores some HP and resource at the cost of your turn.
/// </summary>
public class WaitAndRegenTests
{
    private static Character Player(ResourceType type, int mana) => new Character
    {
        Name = "Hero", ClassType = "Test", Level = 5, Hp = 50, MaxHp = 200,
        ResourceType = type, Mana = mana, MaxMana = 200, Speed = 100,
    };

    [Theory]
    [InlineData(ResourceType.Energy, 10)]
    [InlineData(ResourceType.Focus, 10)]
    [InlineData(ResourceType.Anger, 0)]
    [InlineData(ResourceType.Mana, 6)]   // 3% of 200
    public void PassiveRegen_IsTheSameRuleForEveryClass(ResourceType type, int expected)
        => Assert.Equal(expected, CombatEngine.GetPassiveResourceRegen(Player(type, 0), spiritBonus: 0));

    [Fact]
    public void EnergyFillers_CostMoreThanOneTurnOfRegen()
    {
        var spells = FightSimulator.LoadGameData();
        foreach (var name in new[] { "Tiger Palm", "Sinister Strike", "Quick Stab" })
            Assert.True(spells.First(s => s.SpellName == name).ResourceCost > CombatEngine.EnergyRegenPerTurn, name);
    }

    [Fact]
    public void Wait_RestoresHealthAndResource()
    {
        var player = Player(ResourceType.Energy, 0);
        var engine = new CombatEngine(new Random(1));
        engine.StartCombat(player, new Enemy("Dummy", "Warrior", "Beast", 500, 0, 0, 1, false), new List<Spell>());

        var round = engine.ExecuteRound(PlayerAction.Wait());

        // 10% of 200 max HP, and 35 energy (the enemy may still hit you afterwards).
        Assert.Contains(round.Log, e => e.Text.Contains($"+20 HP, +{CombatEngine.WaitEnergy} energy"));
    }
}
