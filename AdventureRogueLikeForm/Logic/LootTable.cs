using System;
using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic
{
    public class LootResult
    {
        public int XPGained    { get; set; }
        public int GoldGained  { get; set; }
        public List<GearItem> DroppedItems { get; set; } = new List<GearItem>();

        public bool HasItems => DroppedItems != null && DroppedItems.Count > 0;
    }

    public static class LootTable
    {
        private static readonly Random _rng = new Random();

        /// <summary>
        /// Generates loot after defeating an enemy.
        /// XP and gold are always awarded; items drop by chance based on enemy type.
        /// </summary>
        public static LootResult GenerateLoot(Enemy enemy, int playerLevel, bool isElite, Random rng, Character player)
        {
            DebugLogger.Log();
            rng ??= _rng;

            int xp   = Math.Max(1, enemy.HP / 10 + enemy.Atk / 2) * (isElite ? 2 : 1);
            int gold = rng.Next(5, 20) * Math.Max(1, 1 + enemy.HP / 100) * (isElite ? 2 : 1);

            var result = new LootResult { XPGained = xp, GoldGained = gold };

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

            int xp   = 200 * bossTier;
            int gold = rng.Next(50, 150) * bossTier;

            var result = new LootResult { XPGained = xp, GoldGained = gold };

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

            int xp   = 900 + playerLevel * 25;
            int gold = rng.Next(325, 551) + playerLevel * 20;

            var result = new LootResult { XPGained = xp, GoldGained = gold };

            // Final boss guarantees 2–3 items
            int count = rng.Next(2, 4);
            var gen = new LootGenerator(rng);
            for (int i = 0; i < count; i++)
                result.DroppedItems.Add(gen.Generate(player));

            return result;
        }
    }
}
