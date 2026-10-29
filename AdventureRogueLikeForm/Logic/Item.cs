using System;

namespace AdventureRogueLikeForm.Logic
{
    // Base class for all items
    public class Item
    {
        public string ItemName { get; set; }
        public string Description { get; set; }
        public int Value { get; set; }  // Monetary value for selling
        public bool IsEquipped { get; set; }

        // Common metadata
        public int LevelRequired { get; set; }
        public string Rarity { get; set; } = default!;    // "Common","Uncommon","Rare","Epic","Legendary"
        public string Slot { get; set; } = default!;      // e.g. "Head","Chest","Weapon"

        // Constructor
        public Item(string itemName, string description, int value)
        {
            DebugLogger.Log();
            ItemName = itemName;
            Description = description;
            Value = value;
            IsEquipped = false;
        }

        // Base method for using an item (override in subclasses)
        public virtual void UseItem(Character character)
        {
            DebugLogger.Log();
            // Base item has no direct use, will be overridden in subclasses
        }

        // Method to equip item (override in subclasses where necessary)
        public virtual void EquipItem(Character character)
        {
            DebugLogger.Log();
            // Equip logic (for gear and bags)
        }
    }

    // Subclass for Gear (armor, weapons, etc.) — used for CSV-loaded items (itemtxt.txt)
    public class Gear : Item
    {
        public int Armor { get; set; }
        public int CritRating { get; set; }
        public int Haste { get; set; }
        public int Versatility { get; set; }
        public string? WeaponClass { get; set; }  // null = not a weapon; otherwise class restriction
        public string Material { get; set; } = default!;     // "Cloth","Leather","Mail","Plate"
        // Add other stat modifiers like Mastery, Block, Dodge, etc.

        // Constructor for Gear
        public Gear(string itemName, string description, int value, int armor, int critRating, int haste, int versatility)
            : base(itemName, description, value)
        {
            DebugLogger.Log();
            Armor = armor;
            CritRating = critRating;
            Haste = haste;
            Versatility = versatility;
        }

        // Override Equip method to affect player stats
        public override void EquipItem(Character character)
        {
            DebugLogger.Log();
            character.Armor      += Armor;
            character.CritRating += CritRating;
            character.Haste      += Haste;
            character.Versatility+= Versatility;
            IsEquipped = true;
            Console.WriteLine($"{ItemName} equipped, player stats updated.");
        }

        // Method to unequip the gear
        public void UnequipItem(Character character)
        {
            DebugLogger.Log();
            if (IsEquipped)
            {
                character.Armor      -= Armor;
                character.CritRating -= CritRating;
                character.Haste      -= Haste;
                character.Versatility-= Versatility;
                IsEquipped = false;
                Console.WriteLine($"{ItemName} unequipped, player stats reverted.");
            }
        }
    }

    // Subclass for Potions (healing, mana, stat boosts, etc.)
    public class Potion : Item
    {
        public int HealAmount { get; set; }
        public int ManaRegen { get; set; }
        public float BuffDuration { get; set; } // Duration for buffs like Haste, Crit, etc.
        public Dictionary<string, float> Buffs { get; set; } // Stat boosts (e.g., Crit, Haste)

        // Constructor for Potions
        public Potion(string itemName, string description, int value, int healAmount, int manaRegen, float buffDuration)
            : base(itemName, description, value)
        {
            DebugLogger.Log();
            HealAmount = healAmount;
            ManaRegen = manaRegen;
            BuffDuration = buffDuration;
            Buffs = new Dictionary<string, float>();
        }

        // Override UseItem to apply potion effects
        public override void UseItem(Character character)
        {
            DebugLogger.Log();
            if (HealAmount > 0)
            {
                character.Hp = Math.Min(character.Hp + HealAmount, character.MaxHp);
                Console.WriteLine($"{ItemName} used, {HealAmount} HP restored.");
            }

            if (ManaRegen > 0)
            {
                character.Mana = Math.Min(character.Mana + ManaRegen, character.MaxMana);
                Console.WriteLine($"{ItemName} used, {ManaRegen} Mana restored.");
            }

            // Apply buffs to character stats
            foreach (var buff in Buffs)
            {
                switch (buff.Key)
                {
                    case "Crit":
                        character.CritRating += (int)buff.Value;
                        break;
                    case "Haste":
                        character.Haste += (int)buff.Value;
                        break;
                    case "Versatility":
                        character.Versatility += (int)buff.Value;
                        break;
                    // Add more buffs as needed
                }

                Console.WriteLine($"{buff.Key} increased by {buff.Value} for {BuffDuration} rounds.");
            }
        }
    }

    // Subclass for Bags (increase inventory space)
    public class Bag : Item
    {
        public int ExtraInventorySlots { get; set; }

        // Constructor for Bags
        public Bag(string itemName, string description, int value, int extraSlots)
            : base(itemName, description, value)
        {
            DebugLogger.Log();
            ExtraInventorySlots = extraSlots;
        }

        // Equip the bag to increase inventory space
        public override void EquipItem(Character character)
        {
            DebugLogger.Log();
            character.InventorySize += ExtraInventorySlots;
            IsEquipped = true;
            Console.WriteLine($"{ItemName} equipped, inventory size increased by {ExtraInventorySlots}.");
        }

        // Unequip the bag
        public void UnequipItem(Character character)
        {
            DebugLogger.Log();
            if (IsEquipped)
            {
                character.InventorySize -= ExtraInventorySlots;
                IsEquipped = false;
                Console.WriteLine($"{ItemName} unequipped, inventory size reverted.");
            }
        }
    }
}
