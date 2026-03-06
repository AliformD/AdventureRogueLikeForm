using System;
using System.Collections.Generic;
using System.IO;

namespace AdventureRogueLikeForm.Logic
{
    public static class ItemLoader
    {
        public static List<Item> LoadItemsFromFile(string filePath)
        {
            DebugLogger.Log();
            List<Item> items = new List<Item>();
            string[] lines = File.ReadAllLines(filePath);
            int lineNumber = 0;

            foreach (var line in lines)
            {
                lineNumber++;

                // Skip blank lines and comment lines
                if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#"))
                    continue;

                string[] itemData = line.Split(',');

                // Require at minimum: ItemType, ItemName, Description, Value (4 fields)
                if (itemData.Length < 4)
                {
                    Console.WriteLine($"[ItemLoader] Line {lineNumber}: too few fields ({itemData.Length}), skipping.");
                    continue;
                }

                string itemType = itemData[0].Trim();
                string itemName = itemData[1].Trim();
                string description = itemData[2].Trim();

                if (!int.TryParse(itemData[3].Trim(), out int value))
                {
                    Console.WriteLine($"[ItemLoader] Line {lineNumber}: invalid value '{itemData[3]}', skipping.");
                    continue;
                }

                try
                {
                    switch (itemType)
                    {
                        case "Gear":
                            // Gear,Name,Description,Value,Armor,Crit,Haste,Versatility (8 fields)
                            if (itemData.Length < 8)
                            {
                                Console.WriteLine($"[ItemLoader] Line {lineNumber}: Gear requires 8 fields, got {itemData.Length}, skipping.");
                                continue;
                            }
                            int armor = int.Parse(itemData[4].Trim());
                            float crit = float.Parse(itemData[5].Trim());
                            float haste = float.Parse(itemData[6].Trim());
                            float versatility = float.Parse(itemData[7].Trim());
                            items.Add(new Gear(itemName, description, value, armor, crit, haste, versatility));
                            break;
                        case "Potion":
                            // Potion,Name,Description,Value,HealAmount,ManaRegen,BuffDuration (7 fields)
                            if (itemData.Length < 7)
                            {
                                Console.WriteLine($"[ItemLoader] Line {lineNumber}: Potion requires 7 fields, got {itemData.Length}, skipping.");
                                continue;
                            }
                            int healAmount = int.Parse(itemData[4].Trim());
                            int manaRegen = int.Parse(itemData[5].Trim());
                            float buffDuration = float.Parse(itemData[6].Trim());
                            items.Add(new Potion(itemName, description, value, healAmount, manaRegen, buffDuration));
                            break;
                        case "Bag":
                            // Bag,Name,Description,Value,ExtraSlots (5 fields)
                            if (itemData.Length < 5)
                            {
                                Console.WriteLine($"[ItemLoader] Line {lineNumber}: Bag requires 5 fields, got {itemData.Length}, skipping.");
                                continue;
                            }
                            int extraSlots = int.Parse(itemData[4].Trim());
                            items.Add(new Bag(itemName, description, value, extraSlots));
                            break;
                        default:
                            Console.WriteLine($"[ItemLoader] Line {lineNumber}: unknown item type '{itemType}', skipping.");
                            break;
                    }
                }
                catch (FormatException ex)
                {
                    Console.WriteLine($"[ItemLoader] Line {lineNumber}: failed to parse numeric field — {ex.Message}, skipping.");
                }
            }

            return items;
        }
    }
}
