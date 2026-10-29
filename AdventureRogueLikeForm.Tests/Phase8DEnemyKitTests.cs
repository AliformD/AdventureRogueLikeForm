using System;
using System.Linq;
using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 8D: an enemy's class means something. Casters use mana (not energy),
/// and every enemy has at least one spell from its own class.
/// </summary>
[Collection("Enemy spell library")]
public class Phase8DEnemyKitTests
{
    [Theory]
    [InlineData("Mage", ResourceType.Mana)]
    [InlineData("Shaman", ResourceType.Mana)]
    [InlineData("Necromancer", ResourceType.Mana)]
    [InlineData("Cleric", ResourceType.Mana)]
    [InlineData("Druid", ResourceType.Mana)]
    [InlineData("Sorcerer", ResourceType.Mana)]
    [InlineData("Paladin", ResourceType.Mana)]
    [InlineData("Warrior", ResourceType.Anger)]
    [InlineData("Berserker", ResourceType.Anger)]
    [InlineData("Rogue", ResourceType.Energy)]
    [InlineData("Assassin", ResourceType.Energy)]
    [InlineData("Monk", ResourceType.Energy)]
    [InlineData("Hunter", ResourceType.Focus)]
    [InlineData("Archer", ResourceType.Focus)]
    public void EnemyClass_UsesTheRightResource(string enemyClass, ResourceType expected)
        => Assert.Equal(expected, Enemy.ResourceFor(enemyClass));

    [Fact]
    public void EveryEnemyClass_HasAtLeastTwoClassSpells_ThatExist()
    {
        FightSimulator.LoadGameData();
        foreach (var cls in EnemyPools.Classes)
        {
            var kit = EnemySpellLibrary.ClassKit(cls);
            Assert.True(kit.Count >= 2, $"{cls} should have at least 2 class spells");
            foreach (var name in kit)
                Assert.True(EnemySpellLibrary.Find(name) != null, $"{cls} spell '{name}' is missing from enemy_spells.json");
        }
    }

    [Fact]
    public void EveryGeneratedEnemy_HasASpellFromItsClass()
    {
        FightSimulator.LoadGameData();
        var player = GameRun.CreatePlayerForClass("Warrior");
        var rng = new Random(123);
        foreach (var biome in BiomeDefinitions.All)
            for (int i = 0; i < 200; i++)
            {
                var tier = (EnemyTier)(i % 3);
                var enemy = EnemyGenerator.GenerateEnemy(1 + i % 20, player, biome, tier, rng);
                var kit = EnemySpellLibrary.ClassKit(enemy.Class);
                Assert.Contains(enemy.Spells, s => kit.Contains(s.SpellName, StringComparer.OrdinalIgnoreCase));
                Assert.True(enemy.Spells.Count <= EnemySpellLibrary.MaxKitSize);
            }
    }

    [Fact]
    public void EnemyResource_StartsFull_AndIsNamedForItsClass()
    {
        FightSimulator.LoadGameData();
        var player = GameRun.CreatePlayerForClass("Mage");

        var warrior = new Enemy("Test Wolf Warrior", "Warrior", "Wolf", 100, 10, 5, 10, false);
        var engine = new CombatEngine(new Random(1));
        engine.StartCombat(player, warrior, player.EquippedSpells);
        Assert.Equal(100, engine.EnemyCurrentResource);
        Assert.Equal("Anger", warrior.ResourceName);

        var mage = new Enemy("Test Wolf Mage", "Mage", "Wolf", 100, 10, 5, 10, false);
        engine = new CombatEngine(new Random(1));
        engine.StartCombat(player, mage, player.EquippedSpells);
        Assert.Equal(100, engine.EnemyCurrentResource);
        Assert.Equal("Mana", mage.ResourceName);
    }
}
