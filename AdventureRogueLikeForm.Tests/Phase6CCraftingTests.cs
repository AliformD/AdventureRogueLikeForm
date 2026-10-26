using AdventureRogueLikeForm.Logic;
using Newtonsoft.Json;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

public class Phase6CCraftingTests
{
    private static Recipe PotionRecipe() => new()
    {
        Id = "p", Name = "Lesser Health Potion", MinLevel = 1,
        Materials = new Dictionary<string, int> { ["Scrap"] = 2 },
        ResultType = "Potion", ResultName = "Lesser Health Potion",
    };

    private static Character NewPlayer(int scrap)
    {
        var c = new Character { ClassType = "Warrior", Level = 5, InventorySize = 10 };
        CraftingLibrary.AddMaterial(c, "Scrap", scrap);
        return c;
    }

    [Fact]
    public void Crafting_UsesMaterials_AndAddsThePotion()
    {
        var c = NewPlayer(5);
        var result = CraftingLibrary.Craft(c, PotionRecipe());
        Assert.True(result.Success);
        Assert.Equal(3, CraftingLibrary.GetMaterial(c, "Scrap"));
        Assert.Single(c.Bag.OfType<ConsumableItem>());
    }

    [Fact]
    public void Crafting_RemovesAMaterial_WhenItReachesZero()
    {
        var c = NewPlayer(2);
        CraftingLibrary.Craft(c, PotionRecipe());
        Assert.False(c.Materials.ContainsKey("Scrap"));
    }

    [Fact]
    public void Crafting_FailsWithoutEnoughMaterials()
    {
        var c = NewPlayer(1);
        var result = CraftingLibrary.Craft(c, PotionRecipe());
        Assert.False(result.Success);
        Assert.Equal(1, CraftingLibrary.GetMaterial(c, "Scrap"));
        Assert.Empty(c.Bag);
    }

    [Fact]
    public void Crafting_FailsBelowTheLevelRequirement()
    {
        var c = NewPlayer(5);
        var recipe = PotionRecipe();
        recipe.MinLevel = 10;
        Assert.False(CraftingLibrary.Craft(c, recipe).Success);
        Assert.Equal(5, CraftingLibrary.GetMaterial(c, "Scrap"));
    }

    [Fact]
    public void Crafting_FailsWhenTheBagIsFull_AndKeepsMaterials()
    {
        var c = NewPlayer(5);
        c.InventorySize = 0;
        Assert.False(CraftingLibrary.Craft(c, PotionRecipe()).Success);
        Assert.Equal(5, CraftingLibrary.GetMaterial(c, "Scrap"));
    }

    [Fact]
    public void Crafting_UnknownPotion_DoesNotSpendMaterials()
    {
        var c = NewPlayer(5);
        var recipe = PotionRecipe();
        recipe.ResultName = "Nope";
        Assert.False(CraftingLibrary.Craft(c, recipe).Success);
        Assert.Equal(5, CraftingLibrary.GetMaterial(c, "Scrap"));
    }

    [Fact]
    public void Drops_BossAlwaysDropsEssence_NormalEnemyNeverDoes()
    {
        var rng = new Random(1);
        Assert.Equal(2, CraftingLibrary.RollDrops(false, true, rng)["Essence"]);
        for (int i = 0; i < 50; i++)
            Assert.False(CraftingLibrary.RollDrops(false, false, rng).ContainsKey("Essence"));
    }

    [Fact]
    public void Drops_EliteAlwaysDropsScrap()
    {
        var rng = new Random(2);
        for (int i = 0; i < 20; i++)
            Assert.Equal(2, CraftingLibrary.RollDrops(true, false, rng)["Scrap"]);
    }

    [Fact]
    public void SaveAndLoad_KeepsMaterials()
    {
        var c = NewPlayer(7);
        CraftingLibrary.AddMaterial(c, "Essence", 2);
        var back = SaveSystem.HydrateCharacter(SaveSystem.CaptureCharacter(c), new List<Spell>());
        Assert.Equal(7, CraftingLibrary.GetMaterial(back, "Scrap"));
        Assert.Equal(2, CraftingLibrary.GetMaterial(back, "Essence"));
    }

    [Fact]
    public void RecipesJson_EveryPotionRecipeNamesARealPotion()
    {
        var file = JsonConvert.DeserializeObject<RecipeFile>(File.ReadAllText(FindDataFile("recipes.json")))!;
        Assert.NotEmpty(file.Recipes);
        Assert.Equal(file.Recipes.Count, file.Recipes.Select(r => r.Id).Distinct().Count());
        foreach (var r in file.Recipes)
        {
            Assert.NotEmpty(r.Materials);
            Assert.False(string.IsNullOrWhiteSpace(r.Description));
            if (r.ResultType == "Potion")
                Assert.NotNull(ConsumableDefinitions.CreateByName(r.ResultName));
            else
                Assert.Equal("Gear", r.ResultType);
        }
    }

    private static string FindDataFile(string fileName)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            foreach (var path in new[]
            {
                Path.Combine(dir.FullName, "Data", fileName),
                Path.Combine(dir.FullName, "AdventureRogueLikeForm", "Data", fileName)
            })
                if (File.Exists(path)) return path;
            dir = dir.Parent;
        }
        throw new FileNotFoundException(fileName);
    }
}
