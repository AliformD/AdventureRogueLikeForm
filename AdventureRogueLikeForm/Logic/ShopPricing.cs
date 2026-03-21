using System;

namespace AdventureRogueLikeForm.Logic
{
    public static class ShopPricing
    {
        // Rows: Common(0), Uncommon(1), Rare(2), Epic(3), Legendary(4)
        // Cols: Level brackets 5(0), 10(1), 15(2), 20(3), 25(4), 30(5), 35(6), 40(7), 45(8), 50(9)
        private static readonly int[,] GearBuyPriceTable =
        {
            {   5,   7,   9,  12,  16,  22,  30,  41,  55,  74 },   // Common
            {  25,  34,  46,  62,  84, 113, 153, 207, 279, 377 },   // Uncommon
            {  55,  74, 100, 135, 182, 246, 332, 448, 605, 817 },   // Rare
            {  85, 115, 155, 209, 282, 381, 514, 694, 937, 1265 },  // Epic
            { 210, 284, 383, 517, 698, 942, 1272, 1717, 2318, 3129 }, // Legendary
        };

        // Base sell prices per rarity (for items under level 20)
        private static readonly int[] BaseSellPrices = { 1, 3, 8, 20, 50 };

        /// <summary>
        /// Gets the buy price for a gear item with ±10% random variance.
        /// </summary>
        public static int GetGearBuyPrice(GearItem item, Random rng)
        {
            int rarityIdx = RarityToIndex(item.Rarity);
            int levelIdx = LevelToIndex(item.LevelRequired);
            int basePrice = GearBuyPriceTable[rarityIdx, levelIdx];

            // ±10% variance
            double variance = 0.90 + rng.NextDouble() * 0.20; // 0.90 to 1.10
            return Math.Max(1, (int)Math.Round(basePrice * variance));
        }

        /// <summary>
        /// Gets the sell price for a gear item based on rarity and level.
        /// Common (white) items sell for a random amount between 1–4 gold.
        /// </summary>
        public static int GetGearSellPrice(GearItem item, Random rng)
        {
            int rarityIdx = RarityToIndex(item.Rarity);

            if (rarityIdx == 0)
                return rng.Next(1, 5); // 1–4 gold for Common

            int basePrice = BaseSellPrices[rarityIdx];

            int level = item.LevelRequired;
            if (level >= 30)
                return basePrice * 4;
            if (level >= 20)
                return basePrice * 2;
            return basePrice;
        }

        private static int RarityToIndex(string rarity)
        {
            switch (rarity?.ToLower())
            {
                case "uncommon": return 1;
                case "rare":      return 2;
                case "epic":      return 3;
                case "legendary": return 4;
                default:          return 0; // Common
            }
        }

        private static int LevelToIndex(int levelRequired)
        {
            // Level brackets: 1-5→0, 6-10→1, 11-15→2, 16-20→3, 21-25→4, 26-30→5, 31-35→6, 36-40→7, 41-45→8, 46-50→9
            int idx = (levelRequired - 1) / 5;
            return Math.Max(0, Math.Min(9, idx));
        }
    }
}
