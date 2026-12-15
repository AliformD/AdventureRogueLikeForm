using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Controllers;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>Godot Phase 5 QA: loot and loaded gear must sell for real gold, and each slot gets its own shop.</summary>
[Collection("Enemy spell library")]
public class ShopPricingBagTests
{
    [Fact]
    public void BagGearWithoutAPrice_GetsOneOnce()
    {
        FightSimulator.LoadGameData();
        var run = new GameRun { Player = GameRun.CreatePlayerForClass("Warrior") };
        var gear = new LootGenerator(new Random(3)).Generate(run.Player);
        gear.SellPrice = 0;
        run.Player.Bag.Add(gear);

        ShopController.PriceBagGear(run, new Random(1));
        int first = gear.SellPrice;
        ShopController.PriceBagGear(run, new Random(99));

        Assert.True(first > 0);
        Assert.Equal(first, gear.SellPrice);
    }

    [Fact]
    public void Reset_EmptiesTheShop()
    {
        FightSimulator.LoadGameData();
        var run = new GameRun { Player = GameRun.CreatePlayerForClass("Mage") };
        var shop = new ShopController();
        shop.GenerateInventory(run, new Random(1));
        Assert.NotEmpty(shop.ShopGear);
        shop.Reset();
        Assert.Empty(shop.ShopGear);
        Assert.Empty(shop.ShopPotions);
    }
}
