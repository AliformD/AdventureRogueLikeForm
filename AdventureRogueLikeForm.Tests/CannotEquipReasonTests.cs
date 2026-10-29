using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>When you can't equip gear, the game says why: wrong armor type or level too low.</summary>
public class CannotEquipReasonTests
{
    private static Character Hero(string cls, int level) => new Character { ClassType = cls, Level = level };

    private static GearItem Armor(string material, int level) => new GearItem
    {
        ItemName = "Test Chest", Slot = "Chest", Material = material, LevelRequired = level,
    };

    [Fact]
    public void ClothWearer_CantWearPlate_EvenAtTheRightLevel()
    {
        var plate = Armor("Plate", 2);
        Assert.Equal("Can't wear Plate", plate.CannotEquipReason(Hero("Mage", 2)));
        Assert.False(plate.CanEquip(Hero("Mage", 2)));
    }

    [Fact]
    public void ArmorTypeReason_ComesBeforeLevel()
    {
        Assert.Equal("Can't wear Leather", Armor("Leather", 9).CannotEquipReason(Hero("Warlock", 2)));
    }

    [Fact]
    public void RightArmorType_TooLowLevel_SaysTheLevel()
    {
        Assert.Equal("Needs level 5", Armor("Plate", 5).CannotEquipReason(Hero("Warrior", 2)));
    }

    [Fact]
    public void CanEquip_HasNoReason()
    {
        Assert.Null(Armor("Cloth", 1).CannotEquipReason(Hero("Priest", 3)));
        Assert.True(Armor("Cloth", 1).CanEquip(Hero("Priest", 3)));
    }
}
