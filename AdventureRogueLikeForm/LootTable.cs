using System;
using System.Collections.Generic;
using System.Linq;
using AdventureRogueLike.Items;

namespace AdventureRogueLike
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
        private static List<GearItem> _allGear = new List<GearItem>();
        private static Random _rng = new Random();

        /// <summary>
        /// Must be called once at startup with the full gear dataset from GearLoader.
        /// </summary>
        public static void Initialize(List<GearItem> allGear)
        {
            DebugLogger.Log();
            _allGear = allGear ?? new List<GearItem>();
        }

        /// <summary>
        /// Generates loot after defeating an enemy.
        /// XP and gold are always awarded; items drop by chance based on enemy type.
        /// </summary>
        public static LootResult GenerateLoot(Enemy enemy, int playerLevel, bool isElite, Random rng = null)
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
                var item = RollItem(playerLevel, isElite, rng);
                if (item != null)
                    result.DroppedItems.Add(item);

                // Elite enemies can drop a second item (25% extra chance)
                if (isElite && rng.NextDouble() < 0.25)
                {
                    var bonus = RollItem(playerLevel, isElite, rng);
                    if (bonus != null)
                        result.DroppedItems.Add(bonus);
                }
            }

            return result;
        }

        /// <summary>
        /// Generates guaranteed high-quality loot after a world boss kill.
        /// </summary>
        public static LootResult GenerateBossLoot(int playerLevel, int bossTier, Random rng = null)
        {
            DebugLogger.Log();
            rng ??= _rng;

            int xp   = 200 * bossTier;
            int gold = rng.Next(50, 150) * bossTier;

            var result = new LootResult { XPGained = xp, GoldGained = gold };

            // World boss guarantees 1–2 items, Rare or better
            string[] bossRarities = { "Rare", "Epic", "Legendary" };
            int count = bossTier >= 2 ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                var item = RollItemByRarity(playerLevel, bossRarities, rng);
                if (item != null) result.DroppedItems.Add(item);
            }

            return result;
        }

        /// <summary>
        /// Generates tuned endgame loot after defeating the final boss.
        /// </summary>
        public static LootResult GenerateFinalBossLoot(int playerLevel, Random rng = null)
        {
            DebugLogger.Log();
            rng ??= _rng;

            int xp   = 900 + playerLevel * 25;
            int gold = rng.Next(325, 551) + playerLevel * 20;

            var result = new LootResult { XPGained = xp, GoldGained = gold };

            // Final boss guarantees 2–3 items, Epic or better.
            string[] finalBossRarities = { "Epic", "Legendary" };
            int count = rng.Next(2, 4);
            for (int i = 0; i < count; i++)
            {
                var item = RollItemByRarity(playerLevel + 1, finalBossRarities, rng);
                if (item != null) result.DroppedItems.Add(item);
            }

            return result;
        }

        // ── Internal helpers ──────────────────────────────────────────────
        private static GearItem RollItem(int playerLevel, bool isElite, Random rng)
        {
            DebugLogger.Log();
            // Rarity weights: normal = Common 50, Uncommon 35, Rare 12, Epic 3; elite bumps up
            string[] rarities  = isElite
                ? new[] { "Common", "Uncommon", "Rare",  "Epic", "Legendary" }
                : new[] { "Common", "Uncommon", "Rare",  "Epic" };
            int[]    weights   = isElite
                ? new[] { 20, 35, 30, 12, 3 }
                : new[] { 50, 35, 12,  3 };

            string rarity = WeightedPick(rarities, weights, rng);
            return RollItemByRarity(playerLevel, new[] { rarity }, rng);
        }

        private static GearItem RollItemByRarity(int playerLevel, string[] acceptedRarities, Random rng)
        {
            DebugLogger.Log();
            if (_allGear.Count == 0) return null;

            // Filter to items within ±4 levels and of the right rarity
            var pool = _allGear
                .Where(g => g.LevelRequired >= playerLevel - 4
                         && g.LevelRequired <= playerLevel + 2
                         && acceptedRarities.Contains(g.Rarity, StringComparer.OrdinalIgnoreCase))
                .ToList();

            if (pool.Count == 0)
            {
                // Fallback: any item within level range
                pool = _allGear
                    .Where(g => g.LevelRequired <= playerLevel + 2)
                    .ToList();
            }

            return pool.Count > 0 ? pool[rng.Next(pool.Count)] : null;
        }

        private static string WeightedPick(string[] options, int[] weights, Random rng)
        {
            DebugLogger.Log();
            int total = 0;
            foreach (int w in weights) total += w;
            int roll = rng.Next(total);
            int acc  = 0;
            for (int i = 0; i < options.Length; i++)
            {
                acc += weights[i];
                if (roll < acc) return options[i];
            }
            return options[options.Length - 1];
        }
    }
}
