using System.Collections.Generic;
using System.Linq;
using AdventureRogueLike.Items;

namespace AdventureRogueLike
{
    /// <summary>
    /// Static helper methods for managing a Character's bag (backpack) and equipped gear.
    /// Replaces the old inventory stub.
    /// </summary>
    public static class InventoryHelper
    {
        public static bool BagIsFull(Character c) { DebugLogger.Log(); return c.Bag.Count >= c.InventorySize; }

        /// <summary>
        /// Attempts to add an item to the character's bag.
        /// Returns false (and does NOT add) if the bag is full.
        /// </summary>
        public static bool TryAddItem(Character c, object item)
        {
            DebugLogger.Log();
            if (BagIsFull(c)) return false;
            c.Bag.Add(item);
            return true;
        }

        public static void RemoveItem(Character c, object item) { DebugLogger.Log(); c.Bag.Remove(item); }

        /// <summary>Returns all GearItems that are currently equipped on the character.</summary>
        public static List<GearItem> GetEquippedGear(Character c)
        {
            DebugLogger.Log();
            return c.EquippedGear ?? new List<GearItem>();
        }

        /// <summary>
        /// Equips a GearItem from the bag onto the character, swapping out any existing
        /// item in the same slot (which is moved back into the bag).
        /// Returns false if the item cannot be equipped (level / class restriction).
        /// </summary>
        public static bool EquipGearItem(Character c, GearItem item)
        {
            DebugLogger.Log();
            if (!item.CanEquip(c)) return false;

            // Swap out existing item in the same slot
            var existing = c.EquippedGear.FirstOrDefault(g => g.Slot == item.Slot);
            if (existing != null)
            {
                existing.Unequip(c);
                c.EquippedGear.Remove(existing);
                c.Bag.Add(existing);
            }

            c.Bag.Remove(item);
            item.Equip(c);
            c.EquippedGear.Add(item);
            return true;
        }

        /// <summary>Unequips a gear item and moves it back to the bag.</summary>
        public static void UnequipGearItem(Character c, GearItem item)
        {
            DebugLogger.Log();
            if (!c.EquippedGear.Contains(item)) return;
            item.Unequip(c);
            c.EquippedGear.Remove(item);
            c.Bag.Add(item);
        }
    }
}
