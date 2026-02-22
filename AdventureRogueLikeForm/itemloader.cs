using System;
using System.Collections.Generic;
using System.IO;

namespace AdventureRogueLike.Items
{
    public static class ItemLoader
    {
        public static List<Item> LoadItemsFromFile(string filePath)
        {
            List<Item> items = new List<Item>();
            string[] lines = File.ReadAllLines(filePath);

            foreach (var line in lines)
            {
                string[] itemData = line.Split(',');

                // Example file format: ItemType,ItemName,Description,Value,StatModifiers
                // Gear example: Gear,Sword of Fury,A powerful sword,100,50,0.1,0.05,0.05
                // Potion example: Potion,Healing Potion,Heals the player,50,100,0,0
                // Bag example: Bag,Adventurer's Bag,Holds more items,200,10

                string itemType = itemData[0];
                string itemName = itemData[1];
                string description = itemData[2];
                int value = int.Parse(itemData[3]);

                switch (itemType)
                {
                    case "Gear":
                        int armor = int.Parse(itemData[4]);
                        float crit = float.Parse(itemData[5]);
                        float haste = float.Parse(itemData[6]);
                        float versatility = float.Parse(itemData[7]);
                        items.Add(new Gear(itemName, description, value, armor, crit, haste, versatility));
                        break;
                    case "Potion":
                        int healAmount = int.Parse(itemData[4]);
                        int manaRegen = int.Parse(itemData[5]);
                        float buffDuration = float.Parse(itemData[6]);
                        items.Add(new Potion(itemName, description, value, healAmount, manaRegen, buffDuration));
                        break;
                    case "Bag":
                        int extraSlots = int.Parse(itemData[4]);
                        items.Add(new Bag(itemName, description, value, extraSlots));
                        break;
                    default:
                        Console.WriteLine("Unknown item type.");
                        break;
                }
            }

            return items;
        }
    }
}
