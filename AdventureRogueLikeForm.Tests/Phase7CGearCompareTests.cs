using System.Collections.Generic;
using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>Tests for Phase 7C-3: comparing a piece of gear with what you wear in that slot.</summary>
public class Phase7CGearCompareTests
{
    private static GearItem Gear(string name, string slot, int armor, params (string Stat, int Value)[] stats)
    {
        var item = new GearItem { ItemName = name, Slot = slot, Rarity = "Common", Armor = armor, Stats = new List<StatEntry>() };
        foreach (var (stat, value) in stats) item.Stats.Add(new StatEntry { Stat = stat, Value = value });
        return item;
    }

    [Fact]
    public void Changes_ShowsGainsAndLossesArmorFirst()
    {
        var worn = Gear("Old Helm", "Helm", 10, ("Strength", 3), ("Crit", 2));
        var item = Gear("New Helm", "Helm", 15, ("Strength", 3), ("Stamina", 4));

        var changes = GearCompare.Changes(item, worn);

        Assert.Equal(new List<(string, int)> { ("Armor", 5), ("Stamina", 4), ("Crit", -2) }, changes);
        Assert.Equal("+5 Armor, +4 Stamina, -2 Crit", GearCompare.Summary(item, worn));
    }

    [Fact]
    public void Changes_EmptySlotCountsEverythingAsAGain()
    {
        var item = Gear("Boots", "Boots", 4, ("Agility", 2));
        Assert.Equal("+4 Armor, +2 Agility", GearCompare.Summary(item, null));
    }

    [Fact]
    public void Summary_SameStatsMeansNoChange()
    {
        var a = Gear("A", "Ring", 0, ("Hit", 1));
        var b = Gear("B", "Ring", 0, ("Hit", 1));
        Assert.Equal("No change", GearCompare.Summary(a, b));
    }

    [Fact]
    public void EquippedInSlot_FindsTheWornItemButNotItself()
    {
        var player = new Character();
        var worn = Gear("Worn Chest", "Chest", 20);
        player.EquippedGear.Add(worn);

        Assert.Same(worn, GearCompare.EquippedInSlot(player, Gear("Bag Chest", "Chest", 25)));
        Assert.Null(GearCompare.EquippedInSlot(player, worn));
        Assert.Null(GearCompare.EquippedInSlot(player, Gear("Gloves", "Gloves", 2)));
    }
}
