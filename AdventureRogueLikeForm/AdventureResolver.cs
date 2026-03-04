using System;
using System.Collections.Generic;
using AdventureRogueLike.Items;

namespace AdventureRogueLike
{
    public enum AdventureOutcomeType
    {
        StandardCombat,
        EliteCombat,
        LegendaryCombat,
        LootFind,
        GoldFind,
        NPC,
    }

    public class AdventureResult
    {
        public AdventureOutcomeType OutcomeType { get; set; }

        // Set for combat outcomes
        public Enemy Enemy       { get; set; }
        public bool  IsElite     { get; set; }
        public bool  IsLegendary { get; set; }

        // Set for non-combat outcomes
        public List<GearItem> FoundItems { get; set; } = new List<GearItem>();
        public int  Gold        { get; set; }
        public string Message   { get; set; }
    }

    /// <summary>
    /// Resolves what happens when the player clicks Adventure on the main menu.
    /// Weights: 70% standard combat, 10% elite, 5% legendary, 8% loot find, 5% gold, 2% NPC.
    /// </summary>
    public static class AdventureResolver
    {
        private static readonly Random _rng = new Random();

        // Cumulative weight thresholds (total = 100)
        private const int W_STANDARD  = 75;
        private const int W_ELITE     = 77;   // 75 + 4
        private const int W_LEGENDARY = 78;   // 78 +  1
        private const int W_LOOT      = 91;   // 80 +  11
        private const int W_GOLD      = 95;   // 91 +  5
        // W_NPC = 100 (remaining 5)

        public static AdventureResult Resolve(int playerLevel, Biome biome, Character player, Random rng = null)
        {
            DebugLogger.Log();
            rng ??= _rng;
            int roll = rng.Next(100);

            if (roll < W_STANDARD)
                return BuildCombat(playerLevel, biome, player, false, false, rng);
            if (roll < W_ELITE)
                return BuildCombat(playerLevel, biome, player, true,  false, rng);
            if (roll < W_LEGENDARY)
                return BuildCombat(playerLevel, biome, player, true,  true,  rng);
            if (roll < W_LOOT)
                return BuildLootFind(playerLevel, rng);
            if (roll < W_GOLD)
                return BuildGoldFind(playerLevel, rng);

            return BuildNPC(rng);
        }

        // ── Builders ──────────────────────────────────────────────────────
        private static AdventureResult BuildCombat(int playerLevel, Biome biome,
            Character player, bool isElite, bool isLegendary, Random rng)
        {
            DebugLogger.Log();
            var enemy = EnemyGenerator.GenerateEnemy(playerLevel, player, biome);

            if (isLegendary)
            {
                // Legendary: 2× all stats, forced elite flag
                enemy = new Enemy(
                    "Legendary " + enemy.Name, enemy.Class, enemy.Type,
                    enemy.HP * 2, enemy.Atk * 2, enemy.Def * 2, enemy.Spd + 5,
                    isElite: true);
            }
            else if (isElite && !enemy.IsElite)
            {
                // Force elite if not already (rare chance would have made some elite naturally)
                enemy = new Enemy(
                    "Elite " + enemy.Name, enemy.Class, enemy.Type,
                    (int)(enemy.HP * 1.5), (int)(enemy.Atk * 1.5),
                    (int)(enemy.Def * 1.5), enemy.Spd + 2,
                    isElite: true);
            }

            return new AdventureResult
            {
                OutcomeType  = isLegendary ? AdventureOutcomeType.LegendaryCombat
                             : isElite     ? AdventureOutcomeType.EliteCombat
                                           : AdventureOutcomeType.StandardCombat,
                Enemy        = enemy,
                IsElite      = enemy.IsElite,
                IsLegendary  = isLegendary,
            };
        }

        private static AdventureResult BuildLootFind(int playerLevel, Random rng)
        {
            DebugLogger.Log();
            var loot = LootTable.GenerateLoot(
                new Enemy("Loot Cache", "", "", 1, 1, 1, 1, false),
                playerLevel, false, rng);

            return new AdventureResult
            {
                OutcomeType = AdventureOutcomeType.LootFind,
                FoundItems  = loot.DroppedItems,
                Gold        = loot.GoldGained / 2,
                Message     = "You discover an abandoned pack on the trail.",
            };
        }

        private static AdventureResult BuildGoldFind(int playerLevel, Random rng)
        {
            DebugLogger.Log();
            int gold = rng.Next(10, 50) * Math.Max(1, playerLevel / 2);
            return new AdventureResult
            {
                OutcomeType = AdventureOutcomeType.GoldFind,
                Gold        = gold,
                Message     = $"You find a coin purse hidden under a rock — {gold} gold!",
            };
        }

        private static AdventureResult BuildNPC(Random rng)
        {
            DebugLogger.Log();
            string[] messages =
            {
                "A wandering merchant nods at you but has nothing to trade.",
                "A wounded traveller thanks you for your courage and wishes you well.",
                "A mysterious figure points ahead and vanishes without a word.",
                "You hear distant singing. Whatever it was, it's gone now.",
                "An old hermit offers cryptic advice: 'The third blow always decides it.'",
            };
            return new AdventureResult
            {
                OutcomeType = AdventureOutcomeType.NPC,
                Message     = messages[rng.Next(messages.Length)],
            };
        }
    }
}
