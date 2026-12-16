using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>Data/items.json: potions, materials and which icon each kind of gear uses.</summary>
public class ItemCatalogTests
{
    private static readonly string[] Slots = { "Helm", "Chest", "Pants", "Gloves", "Boots" };
    private static readonly string[] ArmorMaterials = { "Cloth", "Leather", "Chainmail", "Plate" };
    private static readonly string[] WeaponTypes =
        { "Staff", "Bow", "Gun", "Dagger", "Mace", "Two-Handed Axe", "Sword and Shield", "Two-Handed Sword", "Polearm", "Sword" };

    public ItemCatalogTests() => ItemCatalog.Load(FightSimulator.FindDataFile("items.json"));

    [Fact]
    public void TheRealFile_Loads()
    {
        Assert.True(ItemCatalog.IsLoaded);
        Assert.NotNull(ItemCatalog.Find("Scrap"));
        Assert.NotNull(ItemCatalog.Find("essence"));   // by id works too
    }

    [Fact]
    public void EveryArmorSlotAndType_HasItsOwnIcon()
    {
        var icons = new HashSet<string>();
        foreach (var slot in Slots)
            foreach (var mat in ArmorMaterials)
            {
                var g = new GearItem { Slot = slot, Material = mat, Rarity = "Common" };
                string icon = ItemCatalog.GearIcon(g);
                Assert.NotEqual(ItemCatalog.UnknownIcon, icon);
                icons.Add(icon);
            }
        Assert.Equal(Slots.Length * ArmorMaterials.Length, icons.Count);   // cloth, leather, mail, plate all differ
    }

    [Fact]
    public void EveryWeaponType_HasAnIcon()
    {
        foreach (var type in WeaponTypes)
        {
            var g = new GearItem { Slot = "Weapon", IsWeapon = true, WeaponType = type };
            Assert.NotEqual(ItemCatalog.UnknownIcon, ItemCatalog.GearIcon(g));
        }
    }

    [Fact]
    public void GearFromTheLootGenerator_AlwaysHasAKnownIcon()
    {
        var gen = new LootGenerator(new Random(7));
        foreach (var cls in new[] { "Mage", "Rogue", "Hunter", "Warrior" })
            for (int i = 0; i < 60; i++)
            {
                var g = gen.Generate(new Character { ClassType = cls, Level = 5 });
                Assert.NotEqual(ItemCatalog.UnknownIcon, ItemCatalog.GearIcon(g));
            }
    }

    [Fact]
    public void LookOf_Gear_ShowsArmorTypeRarityAndKind()
    {
        var mail = ItemCatalog.LookOf(new GearItem { ItemName = "Coat", Slot = "Chest", Material = "Chainmail", Rarity = "Rare" });
        Assert.Equal("Mail", mail.ArmorType);   // "Chainmail" is shown as Mail
        Assert.Equal("Rare", mail.Rarity);
        Assert.Equal(ItemKind.Armor, mail.Kind);
        Assert.Equal("chest-mail", mail.Icon);

        var ring = ItemCatalog.LookOf(new GearItem { Slot = "Ring", Material = "Plate", Rarity = "Epic" });
        Assert.Null(ring.ArmorType);            // rings have no armor type
        Assert.Equal(ItemKind.Jewelry, ring.Kind);

        var sword = ItemCatalog.LookOf(new GearItem { Slot = "Weapon", IsWeapon = true, WeaponType = "Sword", Material = "Plate" });
        Assert.Null(sword.ArmorType);
        Assert.Equal(ItemKind.Weapon, sword.Kind);
    }

    [Fact]
    public void LookOf_Potion_UsesCatalogIconAndStackCount()
    {
        var p = ConsumableDefinitions.CreateByName("Mana Potion")!;
        p.StackCount = 4;
        var look = ItemCatalog.LookOf(p);
        Assert.Equal("potion-mana", look.Icon);
        Assert.Equal(ItemKind.Potion, look.Kind);
        Assert.Equal(4, look.Count);
    }

    [Fact]
    public void Materials_HaveIcons_AndUnknownOnesStillDraw()
    {
        Assert.Equal("mat-scrap", ItemCatalog.MaterialLook("Scrap", 12).Icon);
        Assert.Equal(12, ItemCatalog.MaterialLook("Scrap", 12).Count);
        Assert.Equal(ItemCatalog.UnknownIcon, ItemCatalog.MaterialLook("Moon Dust", 1).Icon);
        Assert.All(ItemCatalog.Materials, m => Assert.False(string.IsNullOrWhiteSpace(m.Icon)));
    }

    [Fact]
    public void PotionsFromTheFile_MatchTheShopAndSaves()
    {
        // Saves store potions by name, so every potion must be found by its name.
        foreach (var d in ItemCatalog.Potions)
        {
            var p = ConsumableDefinitions.CreateByName(d.Name);
            Assert.NotNull(p);
            Assert.Equal(d.Heal, p!.HealAmount);
            Assert.Equal(d.Mana, p.ManaAmount);
        }
        Assert.Equal(ConsumableType.ManaPotion, ConsumableDefinitions.CreateByName("Lesser Mana Potion")!.ItemType);
        Assert.Equal(2, ConsumableDefinitions.GetAvailablePotions(1).Count);
    }

    [Fact]
    public void EveryRecipe_UsesKnownMaterials_AndMakesKnownPotions()
    {
        CraftingLibrary.Load(FightSimulator.FindDataFile("recipes.json"));
        foreach (var r in CraftingLibrary.Recipes)
        {
            foreach (var m in r.Materials.Keys)
            {
                var d = ItemCatalog.Find(m);
                Assert.True(d != null && d.Kind == ItemKind.Material && !d.Planned, $"{r.Id} needs unknown material {m}");
            }
            if (r.ResultType == "Potion") Assert.NotNull(ItemCatalog.Find(r.ResultName));
        }
    }

    [Fact]
    public void EveryIconName_IsAPictureInTheGodotGame()
    {
        string? dir = FindItemsFolder();
        if (dir == null) return;   // Godot folder not next to the tests (e.g. a trimmed checkout)
        var names = ItemCatalog.GearIcons.Values.Concat(ItemCatalog.Items.Select(i => i.Icon)).Append(ItemCatalog.UnknownIcon);
        foreach (var n in names.Distinct())
            Assert.True(File.Exists(Path.Combine(dir, n + ".png")), $"Missing icon picture {n}.png");
    }

    private static string? FindItemsFolder()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            string p = Path.Combine(d.FullName, "godot", "assets", "Items");
            if (Directory.Exists(p)) return p;
        }
        return null;
    }
}
