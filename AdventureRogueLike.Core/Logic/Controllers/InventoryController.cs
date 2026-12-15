using System;

namespace AdventureRogueLikeForm.Logic.Controllers
{
    public class InventoryActionResult
    {
        public bool Success { get; init; }
        public string Message { get; init; } = string.Empty;
    }

    /// <summary>
    /// Stateless controller for player inventory operations (equip/unequip/use/delete).
    /// Delegates to <see cref="InventoryHelper"/>; MainForm click handlers call these
    /// methods and use the returned result to refresh the UI.
    /// </summary>
    public class InventoryController
    {
        public InventoryActionResult EquipGear(Character player, GearItem item)
        {
            ArgumentNullException.ThrowIfNull(player);
            ArgumentNullException.ThrowIfNull(item);
            InventoryHelper.EquipGearItem(player, item);
            return new InventoryActionResult { Success = true };
        }

        public InventoryActionResult UnequipGear(Character player, GearItem item)
        {
            ArgumentNullException.ThrowIfNull(player);
            ArgumentNullException.ThrowIfNull(item);
            InventoryHelper.UnequipGearItem(player, item);
            return new InventoryActionResult { Success = true };
        }

        public InventoryActionResult UseConsumable(Character player, ConsumableItem item)
        {
            ArgumentNullException.ThrowIfNull(player);
            ArgumentNullException.ThrowIfNull(item);
            InventoryHelper.UseConsumable(player, item);
            return new InventoryActionResult { Success = true };
        }

        public void DeleteGear(Character player, GearItem item)
        {
            ArgumentNullException.ThrowIfNull(player);
            ArgumentNullException.ThrowIfNull(item);
            player.Bag.Remove(item);
        }

        public void DeleteConsumable(Character player, ConsumableItem item)
        {
            ArgumentNullException.ThrowIfNull(player);
            ArgumentNullException.ThrowIfNull(item);
            player.Bag.Remove(item);
        }
    }
}
