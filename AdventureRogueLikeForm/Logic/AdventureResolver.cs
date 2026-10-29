using System;
using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic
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
        public Enemy Enemy       { get; set; } = null!;
        public bool  IsElite     { get; set; }
        public bool  IsLegendary { get; set; }

        // Set for non-combat outcomes
        public List<GearItem> FoundItems { get; set; } = new List<GearItem>();
        public int  Gold        { get; set; }
        public string Message   { get; set; } = default!;
    }

    /// <summary>
    /// Resolves what happens when the player clicks Adventure on the main menu.
    /// Weights: 75% standard combat, 2% elite, 1% legendary, 11% loot find, 3% gold, 8% NPC (rounding to 100).
    /// </summary>
    public static class AdventureResolver
    {
        private static Random _rng => GameRandom.Create("Adventure:Roll");

        // Cumulative weight thresholds (total = 100)
        private const int W_STANDARD  = 75;
        private const int W_ELITE     = 77;   // 75 + 4
        private const int W_LEGENDARY = 78;   // 78 +  1
        private const int W_LOOT      = 91;   // 80 +  11
        private const int W_GOLD      = 94;   // 91 +  3
        // W_NPC = 100 (remaining 6)

        /// <summary>Elites and legendaries only show up from this player level.</summary>
        public const int MinEliteLevel = 3;

        public static AdventureResult Resolve(int playerLevel, Biome biome, Character player, Random? rng = null)
        {
            DebugLogger.Log();
            GameRandom.AdvanceStep();   // each Adventure click is one step of the seeded run
            rng ??= _rng;
            int roll = rng.Next(100);

            // No elites or legendaries for brand-new characters: they become normal fights.
            if (roll < W_STANDARD || (roll < W_LEGENDARY && playerLevel < MinEliteLevel))
                return BuildCombat(playerLevel, biome, player, false, false, rng);
            if (roll < W_ELITE)
                return BuildCombat(playerLevel, biome, player, true,  false, rng);
            if (roll < W_LEGENDARY)
                return BuildCombat(playerLevel, biome, player, true,  true,  rng);
            if (roll < W_LOOT)
                return BuildLootFind(player, rng);
            if (roll < W_GOLD)
                return BuildGoldFind(playerLevel, rng);

            return BuildNPC(rng);
        }

        // ── Adventure map stops ───────────────────────────────────────────

        /// <summary>
        /// What happens at a stop on the adventure map. Fights use the stop's own enemy (the one shown
        /// on the map). A "?" stop rolls like the old Adventure button: 45% fight, 25% loot, 18% gold, 12% stranger.
        /// A chest gives a piece of gear and more gold. Camps and the boss are handled by the map screen.
        /// The stop's seed decides everything, so the same stop always gives the same result.
        /// </summary>
        public static AdventureResult ResolveNode(MapNode node, Character player, Biome biome)
        {
            DebugLogger.Log();
            GameRandom.AdvanceStep();
            var rng = new Random(node.Seed ^ 0x5EED);
            switch (node.Type)
            {
                case MapNodeType.Fight:
                case MapNodeType.Elite:
                    return CombatResult(AdventureMap.EnemyAt(node, player, biome), false);
                case MapNodeType.Treasure:
                    return BuildTreasure(player, rng);
                case MapNodeType.Mystery:
                    int roll = rng.Next(100);
                    if (roll < 45) return CombatResult(AdventureMap.EnemyAt(node, player, biome), false);
                    if (roll < 70) return BuildLootFind(player, rng);
                    if (roll < 88) return BuildGoldFind(player.Level, rng);
                    return BuildNPC(rng);
                default:
                    throw new ArgumentException($"A {node.Type} stop has no adventure to resolve.", nameof(node));
            }
        }

        private static AdventureResult CombatResult(Enemy enemy, bool isLegendary) => new AdventureResult
        {
            OutcomeType = isLegendary ? AdventureOutcomeType.LegendaryCombat
                        : enemy.IsElite ? AdventureOutcomeType.EliteCombat
                                        : AdventureOutcomeType.StandardCombat,
            Enemy       = enemy,
            IsElite     = enemy.IsElite,
            IsLegendary = isLegendary,
        };

        private static AdventureResult BuildTreasure(Character player, Random rng)
        {
            DebugLogger.Log();
            var item = new LootGenerator(rng).Generate(player);
            int gold = rng.Next(3, 9) + player.Level / 2;
            return new AdventureResult
            {
                OutcomeType = AdventureOutcomeType.LootFind,
                FoundItems  = new List<GearItem> { item },
                Gold        = gold,
                Message     = $"You pry open an old chest: {item.ItemName} and {gold} gold!",
            };
        }

        // ── Builders ──────────────────────────────────────────────────────
        private static AdventureResult BuildCombat(int playerLevel, Biome biome,
            Character player, bool isElite, bool isLegendary, Random rng)
        {
            DebugLogger.Log();
            var tier = isLegendary ? EnemyTier.Legendary
                     : isElite    ? EnemyTier.Elite
                                  : EnemyTier.Normal;

            var enemy = EnemyGenerator.GenerateEnemy(playerLevel, player, biome, tier);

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

        private static AdventureResult BuildLootFind(Character player, Random rng)
        {
            DebugLogger.Log();
            var gen = new LootGenerator(rng);
            var item = gen.Generate(player);
            int gold = rng.Next(1, 5);

            return new AdventureResult
            {
                OutcomeType = AdventureOutcomeType.LootFind,
                FoundItems  = new List<GearItem> { item },
                Gold        = gold,
                Message     = "You discover an abandoned pack on the trail.",
            };
        }

        private static AdventureResult BuildGoldFind(int playerLevel, Random rng)
        {
            DebugLogger.Log();
            int gold = rng.Next(1, 5);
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
