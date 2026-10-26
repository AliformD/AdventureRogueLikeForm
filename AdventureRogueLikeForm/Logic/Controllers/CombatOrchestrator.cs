using System;
using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic.Controllers
{
    public class CombatOutcome
    {
        public bool Victory { get; init; }
        public LootResult Loot { get; init; } = null!;
        public int LevelBefore { get; init; }
        public int LevelAfter { get; init; }
        public bool FinalBossDefeated { get; init; }
        public string? NewlyUnlockedClass { get; init; }
        /// <summary>
        /// True when the kill count crossed the shop-refresh threshold.
        /// The caller (MainForm) should call <see cref="ShopController.GenerateInventory"/> when this is true.
        /// </summary>
        public bool ShouldRefreshShop { get; init; }
    }

    /// <summary>
    /// Owns the post-combat state transitions: XP gain, gold award, kill counters,
    /// biome progression, and final-boss unlock.  No WinForms dependency.
    /// </summary>
    public class CombatOrchestrator
    {
        private const double ShopRefreshChance = 0.90;

        /// <summary>
        /// Handles a normal combat victory: increments kill counters, applies loot,
        /// and signals whether the shop should be refreshed.
        /// </summary>
        /// <param name="killsAtLastShopRefresh">
        /// Pass <see cref="ShopController.KillsAtLastRefresh"/> so the orchestrator can
        /// decide whether the shop refresh threshold has been crossed.
        /// </param>
        public CombatOutcome HandleCombatVictory(
            GameRun run, Enemy enemy, bool isElite, LootResult loot, Random rng,
            int killsAtLastShopRefresh)
        {
            ArgumentNullException.ThrowIfNull(run);
            ArgumentNullException.ThrowIfNull(loot);
            ArgumentNullException.ThrowIfNull(rng);

            run.KillCounter++;
            run.TotalKills++;

            int levelBefore = run.Player.Level;
            run.Player.GainXP(loot.XPGained);
            int levelAfter = run.Player.Level;
            run.Player.GoldCoins += loot.GoldGained;

            foreach (var item in loot.DroppedItems)
                InventoryHelper.TryAddItem(run.Player, item);
            foreach (var mat in loot.Materials)
                CraftingLibrary.AddMaterial(run.Player, mat.Key, mat.Value);

            // Mirrors the original: every 5 kills since last refresh, 90% chance to regenerate
            bool shouldRefreshShop =
                (run.TotalKills - killsAtLastShopRefresh >= 5) &&
                rng.NextDouble() < ShopRefreshChance;

            return new CombatOutcome
            {
                Victory = true,
                Loot = loot,
                LevelBefore = levelBefore,
                LevelAfter = levelAfter,
                ShouldRefreshShop = shouldRefreshShop,
            };
        }

        /// <summary>
        /// Handles a boss combat victory: applies loot, advances biome, and handles
        /// final-boss unlock.
        /// </summary>
        public CombatOutcome HandleBossVictory(
            GameRun run, Enemy boss, LootResult loot, bool isFinal)
        {
            ArgumentNullException.ThrowIfNull(run);
            ArgumentNullException.ThrowIfNull(loot);

            int levelBefore = run.Player.Level;
            run.Player.GainXP(loot.XPGained);
            int levelAfter = run.Player.Level;
            run.Player.GoldCoins += loot.GoldGained;

            foreach (var item in loot.DroppedItems)
                InventoryHelper.TryAddItem(run.Player, item);
            foreach (var mat in loot.Materials)
                CraftingLibrary.AddMaterial(run.Player, mat.Key, mat.Value);

            string? unlockedClass = null;
            if (isFinal)
            {
                run.FinalBossDefeated = true;
                unlockedClass = GameRun.UnlockNextClassFromLockedPool();
            }
            else
            {
                run.WorldBossesDefeated++;
                if (run.CurrentBiomeIndex < 2)
                    run.CurrentBiomeIndex++;
            }

            return new CombatOutcome
            {
                Victory = true,
                Loot = loot,
                LevelBefore = levelBefore,
                LevelAfter = levelAfter,
                FinalBossDefeated = isFinal,
                NewlyUnlockedClass = unlockedClass,
            };
        }

        public CombatOutcome HandleCombatDefeat() =>
            new() { Victory = false };
    }
}
