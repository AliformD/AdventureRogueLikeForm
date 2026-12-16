using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    public static class ConsumableDefinitions
    {
        /// <summary>The potions from Data/items.json when it is loaded, otherwise the built-in list below.</summary>
        private static List<ConsumableItem> PotionTemplates =>
            ItemCatalog.IsLoaded && ItemCatalog.Potions.Any()
                ? ItemCatalog.Potions.Select(ItemCatalog.MakePotion).OfType<ConsumableItem>().ToList()
                : BuiltInPotions;

        private static readonly List<ConsumableItem> BuiltInPotions = new List<ConsumableItem>
        {
            new ConsumableItem
            {
                ItemName = "Lesser Health Potion", Description = "Restores 40 HP.",
                ItemType = ConsumableType.HealthPotion, HealAmount = 40,
                BuyPrice = 18, SellPrice = 3, MinPlayerLevel = 0
            },
            new ConsumableItem
            {
                ItemName = "Health Potion", Description = "Restores 600 HP.",
                ItemType = ConsumableType.HealthPotion, HealAmount = 600,
                BuyPrice = 150, SellPrice = 28, MinPlayerLevel = 10
            },
            new ConsumableItem
            {
                ItemName = "Greater Health Potion", Description = "Restores 2000 HP.",
                ItemType = ConsumableType.HealthPotion, HealAmount = 2000,
                BuyPrice = 300, SellPrice = 95, MinPlayerLevel = 25
            },
            new ConsumableItem
            {
                ItemName = "Lesser Mana Potion", Description = "Restores 40 Mana.",
                ItemType = ConsumableType.ManaPotion, ManaAmount = 40,
                BuyPrice = 18, SellPrice = 3, MinPlayerLevel = 0
            },
            new ConsumableItem
            {
                ItemName = "Mana Potion", Description = "Restores 600 Mana.",
                ItemType = ConsumableType.ManaPotion, ManaAmount = 600,
                BuyPrice = 150, SellPrice = 28, MinPlayerLevel = 10
            },
            new ConsumableItem
            {
                ItemName = "Greater Mana Potion", Description = "Restores 2000 Mana.",
                ItemType = ConsumableType.ManaPotion, ManaAmount = 2000,
                BuyPrice = 300, SellPrice = 95, MinPlayerLevel = 25
            },
        };

        /// <summary>
        /// Makes a fresh copy of a potion by its name (used when loading a save).
        /// Returns null if no potion has that name.
        /// </summary>
        public static ConsumableItem? CreateByName(string itemName)
        {
            var template = PotionTemplates.FirstOrDefault(p =>
                string.Equals(p.ItemName, itemName, System.StringComparison.OrdinalIgnoreCase));
            return template?.Clone();
        }

        public static List<ConsumableItem> GetAvailablePotions(int playerLevel)
        {
            return PotionTemplates.Where(p => playerLevel >= p.MinPlayerLevel).ToList();
        }
    }
}
