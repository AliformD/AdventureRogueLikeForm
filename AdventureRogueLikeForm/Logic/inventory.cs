using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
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

        /// <summary>
        /// Adds a consumable to the bag, stacking onto an existing partial stack if possible.
        /// Returns false if the bag is full and no existing stack has room.
        /// </summary>
        public static bool TryAddConsumable(Character c, ConsumableItem newItem)
        {
            DebugLogger.Log();
            // Look for an existing stack with the same name that has room
            foreach (var obj in c.Bag)
            {
                if (obj is ConsumableItem existing
                    && existing.ItemName == newItem.ItemName
                    && existing.StackCount < existing.MaxStack)
                {
                    int space = existing.MaxStack - existing.StackCount;
                    int toAdd = System.Math.Min(space, newItem.StackCount);
                    existing.StackCount += toAdd;
                    newItem.StackCount -= toAdd;
                    if (newItem.StackCount <= 0) return true;
                }
            }

            // Remaining quantity needs a new bag slot
            if (BagIsFull(c)) return false;
            c.Bag.Add(newItem);
            return true;
        }

        /// <summary>
        /// Uses a consumable item on the character. Removes from bag when stack is depleted.
        /// Returns the effect description string.
        /// </summary>
        public static string UseConsumable(Character c, ConsumableItem item)
        {
            DebugLogger.Log();
            string result = item.Use(c);
            if (item.StackCount <= 0)
                c.Bag.Remove(item);
            return result;
        }

        /// <summary>Returns all consumable items in the character's bag.</summary>
        public static System.Collections.Generic.List<ConsumableItem> GetConsumablesInBag(Character c)
        {
            DebugLogger.Log();
            return c.Bag.OfType<ConsumableItem>().ToList();
        }
    }
}
