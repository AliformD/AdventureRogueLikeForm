using System;
using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic
{
    public class LootResult
    {
        public int XPGained    { get; set; }
        public int GoldGained  { get; set; }
        public List<GearItem> DroppedItems { get; set; } = new List<GearItem>();
        /// <summary>Crafting materials dropped (name to count). See CraftingLibrary.</summary>
        public Dictionary<string, int> Materials { get; set; } = new Dictionary<string, int>();

        public bool HasItems => DroppedItems != null && DroppedItems.Count > 0;
    }

    public static class LootTable
    {
        private static Random _rng => GameRandom.Create("Loot:Table");

        /// <summary>Chance that the final boss drops one extra Legendary piece.</summary>
        public const double FinalBossLegendaryChance = 0.20;

        /// <summary>
        /// Generates loot after defeating an enemy.
        /// XP and gold are always awarded; items drop by chance based on enemy type.
        /// </summary>
        public static LootResult GenerateLoot(Enemy enemy, int playerLevel, bool isElite, Random rng, Character player)
        {
            DebugLogger.Log();
            rng ??= _rng;

            int xp   = enemy.Name.StartsWith("Legendary ") ? 3 : (isElite ? 2 : 1);
            int gold = isElite ? 3 : rng.Next(1, 3);

            var result = new LootResult { XPGained = xp, GoldGained = gold };
            result.Materials = CraftingLibrary.RollDrops(isElite, false, GameRandom.Create("Loot:Materials"));

            // Item drop chance
            double dropChance = isElite ? 0.80 : 0.40;
            if (rng.NextDouble() < dropChance)
            {
                var gen = new LootGenerator(rng);
                result.DroppedItems.Add(gen.Generate(player));

                // Elite enemies can drop a second item (25% extra chance)
                if (isElite && rng.NextDouble() < 0.25)
                    result.DroppedItems.Add(gen.Generate(player));
            }

            return result;
        }

        /// <summary>
        /// Generates guaranteed high-quality loot after a world boss kill.
        /// </summary>
        public static LootResult GenerateBossLoot(int playerLevel, int bossTier, Random rng, Character player)
        {
            DebugLogger.Log();
            rng ??= _rng;

            int xp   = 15;
            int gold = 10;

            var result = new LootResult { XPGained = xp, GoldGained = gold };
            result.Materials = CraftingLibrary.RollDrops(false, true, GameRandom.Create("Loot:Materials"));

            // World boss guarantees 1–2 items
            int count = bossTier >= 2 ? 2 : 1;
            var gen = new LootGenerator(rng);
            for (int i = 0; i < count; i++)
                result.DroppedItems.Add(gen.Generate(player));

            return result;
        }

        /// <summary>
        /// Generates tuned endgame loot after defeating the final boss.
        /// </summary>
        public static LootResult GenerateFinalBossLoot(int playerLevel, Random rng, Character player)
        {
            DebugLogger.Log();
            rng ??= _rng;

            int xp   = 15;
            int gold = 30;

            var result = new LootResult { XPGained = xp, GoldGained = gold };
            result.Materials = CraftingLibrary.RollDrops(false, true, GameRandom.Create("Loot:Materials"));

            // Final boss guarantees 2–3 items, and the first one is always Epic or better
            int count = rng.Next(2, 4);
            var gen = new LootGenerator(rng);
            for (int i = 0; i < count; i++)
                result.DroppedItems.Add(gen.Generate(player, i == 0 ? "Epic" : null));

            // A small chance at one extra Legendary piece (the end-game chase)
            if (rng.NextDouble() < FinalBossLegendaryChance)
                result.DroppedItems.Add(gen.Generate(player, "Legendary"));

            return result;
        }
    }
}
