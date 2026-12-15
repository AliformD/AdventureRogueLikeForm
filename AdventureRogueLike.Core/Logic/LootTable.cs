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

    /// <summary>
    /// How much XP a win is worth. Higher-level enemies give more, elites twice as much,
    /// Legendary enemies three times, and bosses ten times (the final boss fifteen).
    /// Fighting above your level pays extra; farming enemies below your level pays less.
    /// </summary>
    public static class ExperienceRewards
    {
        /// <summary>Each level the enemy is above you adds this much (below you takes it away).</summary>
        public const double PerLevelDifference = 0.15;
        public const double MinLevelFactor = 0.25;
        public const double MaxLevelFactor = 1.75;

        /// <summary>XP for a normal enemy of this level fought at the same level as you.</summary>
        public static int BaseForLevel(int enemyLevel) => 10 + Math.Max(0, enemyLevel - 1);

        /// <summary>1.0 at the same level, more for enemies above you, less for enemies below.</summary>
        public static double LevelFactor(int enemyLevel, int playerLevel)
            => Math.Clamp(1.0 + PerLevelDifference * (enemyLevel - playerLevel), MinLevelFactor, MaxLevelFactor);

        public static int ForEnemy(Enemy enemy, int playerLevel, bool isElite)
        {
            double rank = enemy.Name.StartsWith("Legendary ") ? 3 : (isElite ? 2 : 1);
            return Scale(BaseForLevel(enemy.Level) * rank, enemy.Level, playerLevel);
        }

        public static int ForBoss(int bossLevel, int playerLevel, bool isFinal)
            => Scale(BaseForLevel(bossLevel) * (isFinal ? 15 : 10), bossLevel, playerLevel);

        private static int Scale(double xp, int enemyLevel, int playerLevel)
            => Math.Max(1, (int)Math.Round(xp * LevelFactor(enemyLevel, playerLevel)));
    }

    public static class LootTable
    {
        private static Random _rng => GameRandom.Create("Loot:Table");

        /// <summary>Chance that the final boss drops one extra Legendary piece.</summary>
        public const double FinalBossLegendaryChance = 0.20;

        // Dec 2026 playtest: gear felt too rare. Gear sells cheaply, so more drops are safe.
        /// <summary>Chance a normal enemy drops a gear item (was 40%).</summary>
        public const double NormalItemDropChance = 0.50;
        /// <summary>Chance an elite enemy drops a gear item (was 80%).</summary>
        public const double EliteItemDropChance = 0.90;
        /// <summary>Chance an elite that dropped an item drops a second one (was 25%).</summary>
        public const double EliteSecondItemChance = 0.35;

        /// <summary>
        /// Generates loot after defeating an enemy.
        /// XP and gold are always awarded; items drop by chance based on enemy type.
        /// </summary>
        public static LootResult GenerateLoot(Enemy enemy, int playerLevel, bool isElite, Random rng, Character player)
        {
            DebugLogger.Log();
            rng ??= _rng;

            int xp   = ExperienceRewards.ForEnemy(enemy, playerLevel, isElite);
            int gold = isElite ? 3 : rng.Next(1, 3);

            var result = new LootResult { XPGained = xp, GoldGained = gold };
            result.Materials = CraftingLibrary.RollDrops(isElite, false, GameRandom.Create("Loot:Materials"));

            // Item drop chance
            double dropChance = isElite ? EliteItemDropChance : NormalItemDropChance;
            if (rng.NextDouble() < dropChance)
            {
                var gen = new LootGenerator(rng);
                result.DroppedItems.Add(gen.Generate(player));

                // Elite enemies can drop a second item
                if (isElite && rng.NextDouble() < EliteSecondItemChance)
                    result.DroppedItems.Add(gen.Generate(player));
            }

            return result;
        }

        /// <summary>
        /// Generates guaranteed high-quality loot after a world boss kill.
        /// </summary>
        public static LootResult GenerateBossLoot(int playerLevel, int bossTier, Random rng, Character player, Enemy? boss = null)
        {
            DebugLogger.Log();
            rng ??= _rng;

            int xp   = ExperienceRewards.ForBoss(boss?.Level ?? playerLevel, playerLevel, isFinal: false);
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
        public static LootResult GenerateFinalBossLoot(int playerLevel, Random rng, Character player, Enemy? boss = null)
        {
            DebugLogger.Log();
            rng ??= _rng;

            int xp   = ExperienceRewards.ForBoss(boss?.Level ?? playerLevel, playerLevel, isFinal: true);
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
