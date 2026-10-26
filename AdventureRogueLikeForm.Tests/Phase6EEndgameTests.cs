using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

public class Phase6EEndgameTests
{
    private static Character Player(string cls = "Warrior", int level = 45) => new()
    {
        ClassType = cls, Level = level, MaxHp = 500, Hp = 500,
    };

    [Fact]
    public void FinalBossUnlocks_AllFourLockedClasses_InOrder()
    {
        var saved = new List<string>(GameRun.UnlockedClasses);
        try
        {
            GameRun.UnlockedClasses = new List<string>(GameRun.BaseUnlockedClasses);
            Assert.Equal("Hunter", GameRun.UnlockNextClassFromLockedPool());
            Assert.Equal("Priest", GameRun.UnlockNextClassFromLockedPool());
            Assert.Equal("Rogue", GameRun.UnlockNextClassFromLockedPool());
            Assert.Equal("Paladin", GameRun.UnlockNextClassFromLockedPool());
            Assert.Null(GameRun.UnlockNextClassFromLockedPool());
        }
        finally { GameRun.UnlockedClasses = saved; }
    }

    [Fact]
    public void EveryClass_IsEitherStartingOrUnlockable()
    {
        foreach (var cls in new[] { "Monk", "Warrior", "Mage", "Shaman", "Warlock", "Hunter", "Priest", "Rogue", "Paladin" })
            Assert.True(GameRun.BaseUnlockedClasses.Contains(cls) || GameRun.LockedClassCandidates.Contains(cls), cls);
    }

    [Fact]
    public void MinimumRarity_RaisesALowRoll()
    {
        for (int seed = 0; seed < 40; seed++)
        {
            var item = new LootGenerator(new Random(seed)).Generate(Player(), "Epic");
            Assert.True(item.Rarity == "Epic" || item.Rarity == "Legendary", $"seed {seed}: {item.Rarity}");
        }
    }

    [Fact]
    public void MinimumRarity_Legendary_AlwaysLegendary()
    {
        for (int seed = 0; seed < 20; seed++)
            Assert.Equal("Legendary", new LootGenerator(new Random(seed)).Generate(Player(), "Legendary").Rarity);
    }

    [Fact]
    public void FinalBossLoot_FirstItemIsEpicOrBetter()
    {
        for (int seed = 0; seed < 40; seed++)
        {
            var loot = LootTable.GenerateFinalBossLoot(45, new Random(seed), Player());
            Assert.True(loot.DroppedItems.Count >= 2);
            Assert.Contains(loot.DroppedItems[0].Rarity, new[] { "Epic", "Legendary" });
        }
    }

    [Fact]
    public void FinalBossLoot_SometimesDropsAnExtraLegendary()
    {
        int legendary = 0;
        for (int seed = 0; seed < 200; seed++)
        {
            var loot = LootTable.GenerateFinalBossLoot(45, new Random(seed), Player());
            if (loot.DroppedItems.Any(i => i.Rarity == "Legendary")) legendary++;
        }
        Assert.InRange(legendary, 10, 120);
    }
}
