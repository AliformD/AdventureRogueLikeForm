using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>One recipe. It uses up materials and makes a potion or a piece of gear.</summary>
    public class Recipe
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int MinLevel { get; set; }
        /// <summary>Material name to how many are needed.</summary>
        public Dictionary<string, int> Materials { get; set; } = new();
        /// <summary>"Potion" (makes the consumable called <see cref="ResultName"/>) or "Gear" (a random piece for the player).</summary>
        public string ResultType { get; set; } = "Potion";
        public string ResultName { get; set; } = string.Empty;
    }

    /// <summary>Shape of Data/recipes.json.</summary>
    public class RecipeFile
    {
        public List<Recipe> Recipes { get; set; } = new();
    }

    public class CraftResult
    {
        public bool Success { get; init; }
        public string Message { get; init; } = string.Empty;
    }

    /// <summary>
    /// Crafting: spend materials (Scrap, Essence) from <see cref="Character.Materials"/> to make items.
    /// Enemies drop the materials. Crafting happens at camp.
    /// </summary>
    public static class CraftingLibrary
    {
        public const string Scrap = "Scrap";
        public const string Essence = "Essence";

        private static List<Recipe> _recipes = new();

        public static IReadOnlyList<Recipe> Recipes => _recipes;
        public static bool IsLoaded { get; private set; }

        public static void Load(string filePath)
        {
            try
            {
                var file = JsonConvert.DeserializeObject<RecipeFile>(File.ReadAllText(filePath)) ?? new RecipeFile();
                Use(file);
                Console.WriteLine($"[CraftingLibrary] Loaded {_recipes.Count} recipes.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[CraftingLibrary] Failed to load {filePath}: {ex.Message}");
            }
        }

        /// <summary>Uses already-parsed data (handy for tests).</summary>
        public static void Use(RecipeFile file)
        {
            _recipes = file.Recipes.ToList();
            IsLoaded = true;
        }

        public static int GetMaterial(Character player, string name)
            => player.Materials.TryGetValue(name, out var n) ? n : 0;

        public static void AddMaterial(Character player, string name, int amount)
        {
            if (amount <= 0) return;
            player.Materials[name] = GetMaterial(player, name) + amount;
        }

        /// <summary>Returns null if the player can craft the recipe, otherwise a short reason why not.</summary>
        public static string? WhyCannotCraft(Character player, Recipe recipe)
        {
            if (player.Level < recipe.MinLevel) return $"Needs level {recipe.MinLevel}.";
            foreach (var need in recipe.Materials)
                if (GetMaterial(player, need.Key) < need.Value) return $"Needs {need.Value} {need.Key}.";
            if (InventoryHelper.BagIsFull(player)) return "Bag is full.";
            return null;
        }

        public static CraftResult Craft(Character player, Recipe recipe, Random? rng = null)
        {
            string? why = WhyCannotCraft(player, recipe);
            if (why != null) return new CraftResult { Success = false, Message = why };

            if (string.Equals(recipe.ResultType, "Gear", StringComparison.OrdinalIgnoreCase))
            {
                var gear = new LootGenerator(rng).Generate(player);
                SpendMaterials(player, recipe);
                InventoryHelper.TryAddItem(player, gear);
                return new CraftResult { Success = true, Message = $"Crafted {gear.ItemName}!" };
            }

            var potion = ConsumableDefinitions.CreateByName(recipe.ResultName);
            if (potion == null)
                return new CraftResult { Success = false, Message = "This recipe is broken." };

            SpendMaterials(player, recipe);
            InventoryHelper.TryAddConsumable(player, potion);
            return new CraftResult { Success = true, Message = $"Crafted {potion.ItemName}!" };
        }

        private static void SpendMaterials(Character player, Recipe recipe)
        {
            foreach (var need in recipe.Materials)
            {
                int left = GetMaterial(player, need.Key) - need.Value;
                if (left <= 0) player.Materials.Remove(need.Key);
                else player.Materials[need.Key] = left;
            }
        }

        /// <summary>
        /// Rolls the materials an enemy drops. Normal: 75% for 1 Scrap.
        /// Elite: 2 Scrap and a 40% chance of 1 Essence. World boss: 4 Scrap and 2 Essence.
        /// </summary>
        /// <summary>Chance a normal enemy drops 1 Scrap (was 60%; raised Dec 2026 playtest).</summary>
        public const double NormalScrapChance = 0.75;

        public static Dictionary<string, int> RollDrops(bool isElite, bool isBoss, Random rng)
        {
            var drops = new Dictionary<string, int>();
            if (isBoss)
            {
                drops[Scrap] = 4;
                drops[Essence] = 2;
            }
            else if (isElite)
            {
                drops[Scrap] = 2;
                if (rng.NextDouble() < 0.40) drops[Essence] = 1;
            }
            else if (rng.NextDouble() < NormalScrapChance)
            {
                drops[Scrap] = 1;
            }
            return drops;
        }
    }
}
