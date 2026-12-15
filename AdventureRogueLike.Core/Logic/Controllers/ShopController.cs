using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Controllers
{
    public class ShopActionResult
    {
        public bool Success { get; init; }
        public string Message { get; init; } = string.Empty;
        public int NewGoldBalance { get; init; }
    }

    /// <summary>
    /// Owns the shop inventory state and all buy/sell business logic.
    /// MainForm's click-handler lambdas delegate to these methods and use the
    /// returned <see cref="ShopActionResult"/> to update UI labels and messages.
    /// </summary>
    public class ShopController
    {
        public List<GearItem> ShopGear { get; } = new();
        public List<ConsumableItem> ShopPotions { get; } = new();

        /// <summary>
        /// Set to <c>_run.TotalKills</c> at the time of the last inventory generation.
        /// Initialised to -5 to force generation on the first shop visit.
        /// </summary>
        public int KillsAtLastRefresh { get; private set; } = -5;

        /// <summary>Empties the shop so the next visit rolls fresh stock (another save slot or a new run).</summary>
        public void Reset()
        {
            ShopGear.Clear();
            ShopPotions.Clear();
            KillsAtLastRefresh = -5;
        }

        /// <summary>
        /// Gives a sell price to bag gear that has none yet (loot, crafted, or loaded from a save).
        /// A price is set once, so it doesn't change every time you open the shop.
        /// </summary>
        public static void PriceBagGear(GameRun run, Random rng)
        {
            foreach (var gear in run.Player.Bag.OfType<GearItem>())
                if (gear.SellPrice <= 0) gear.SellPrice = ShopPricing.GetGearSellPrice(gear, rng);
        }

        // ── Inventory generation ──────────────────────────────────────────────

        public void GenerateInventory(GameRun run, Random rng)
        {
            if (run == null) return;

            ShopPotions.Clear();
            ShopGear.Clear();

            var available = ConsumableDefinitions.GetAvailablePotions(run.Player.Level);
            for (int i = 0; i < 6; i++)
            {
                var template = available[rng.Next(available.Count)];
                ShopPotions.Add(template.Clone());
            }

            var gen = new LootGenerator(rng);
            for (int i = 0; i < 6; i++)
            {
                var gear = gen.Generate(run.Player);
                gear.BuyPrice = ShopPricing.GetGearBuyPrice(gear, rng);
                gear.SellPrice = ShopPricing.GetGearSellPrice(gear, rng);
                ShopGear.Add(gear);
            }

            KillsAtLastRefresh = run.TotalKills;
        }

        // ── Buy ───────────────────────────────────────────────────────────────

        public ShopActionResult TryBuyPotion(GameRun run, ConsumableItem potion)
        {
            ArgumentNullException.ThrowIfNull(run);
            ArgumentNullException.ThrowIfNull(potion);

            if (run.Player.GoldCoins < potion.BuyPrice)
                return Fail("Not enough gold!");

            if (InventoryHelper.BagIsFull(run.Player) && !HasExistingStack(run, potion.ItemName))
                return Fail("Inventory is full!");

            run.Player.GoldCoins -= potion.BuyPrice;
            InventoryHelper.TryAddConsumable(run.Player, potion.Clone());
            return Ok($"Purchased {potion.ItemName}!", run.Player.GoldCoins);
        }

        public ShopActionResult TryBuyGear(GameRun run, GearItem gear)
        {
            ArgumentNullException.ThrowIfNull(run);
            ArgumentNullException.ThrowIfNull(gear);

            if (run.Player.GoldCoins < gear.BuyPrice)
                return Fail("Not enough gold!");

            if (InventoryHelper.BagIsFull(run.Player))
                return Fail("Inventory is full!");

            run.Player.GoldCoins -= gear.BuyPrice;
            InventoryHelper.TryAddItem(run.Player, gear);
            ShopGear.Remove(gear);
            return Ok($"Purchased {gear.ItemName}!", run.Player.GoldCoins);
        }

        // ── Sell ──────────────────────────────────────────────────────────────

        public ShopActionResult SellGear(GameRun run, GearItem gear)
        {
            ArgumentNullException.ThrowIfNull(run);
            ArgumentNullException.ThrowIfNull(gear);

            run.Player.GoldCoins += gear.SellPrice;
            run.Player.Bag.Remove(gear);
            return Ok(string.Empty, run.Player.GoldCoins);
        }

        public ShopActionResult SellConsumable(GameRun run, ConsumableItem item)
        {
            ArgumentNullException.ThrowIfNull(run);
            ArgumentNullException.ThrowIfNull(item);

            run.Player.GoldCoins += item.SellPrice;
            item.StackCount--;
            if (item.StackCount <= 0)
                run.Player.Bag.Remove(item);
            return Ok(string.Empty, run.Player.GoldCoins);
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private static bool HasExistingStack(GameRun run, string itemName)
        {
            return run.Player.Bag
                .OfType<ConsumableItem>()
                .Any(c => c.ItemName == itemName && c.StackCount < c.MaxStack);
        }

        private static ShopActionResult Ok(string message, int gold) =>
            new() { Success = true, Message = message, NewGoldBalance = gold };

        private static ShopActionResult Fail(string message) =>
            new() { Success = false, Message = message };
    }
}
