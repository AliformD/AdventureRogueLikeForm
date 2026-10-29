using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Controllers
{
    public class RestResult
    {
        public int HpHealed { get; init; }
        public int ResourceRestored { get; init; }
    }

    /// <summary>
    /// Handles top-level run-flow transitions: resting between fights and starting
    /// a new run with an initial loadout.  No WinForms dependency.
    /// </summary>
    public class RunFlowController
    {
        /// <summary>
        /// Heals the player (40% MaxHp), restores resource (40% MaxMana, or resets
        /// Anger to 0), and resets the kill counter.
        /// </summary>
        public RestResult ExecuteRest(GameRun run)
        {
            ArgumentNullException.ThrowIfNull(run);

            int heal = Math.Max(1, (int)(run.Player.MaxHp * 0.40));
            run.Player.Hp = Math.Min(run.Player.MaxHp, run.Player.Hp + heal);

            int resourceRestored = 0;
            if (run.Player.ResourceType == ResourceType.Anger)
            {
                run.Player.Mana = 0;
            }
            else
            {
                resourceRestored = Math.Max(1, (int)(run.Player.MaxMana * 0.40));
                run.Player.Mana = Math.Min(run.Player.MaxMana, run.Player.Mana + resourceRestored);
            }

            run.KillCounter = 0;

            return new RestResult { HpHealed = heal, ResourceRestored = resourceRestored };
        }

        /// <summary>
        /// Creates a new <see cref="GameRun"/> for the chosen class, assigns starting
        /// spells and a standard potion kit, resets spell ownership, and returns the
        /// populated run. An empty <paramref name="seed"/> gives a random run; a typed one
        /// replays that run.  Saving to disk and showing a screen are the caller's
        /// responsibility.
        /// </summary>
        public GameRun StartNewRun(
            string className, List<Spell> allSpells, ProfileStateDto profile, string? seed = null)
        {
            ArgumentNullException.ThrowIfNull(className);
            ArgumentNullException.ThrowIfNull(allSpells);
            ArgumentNullException.ThrowIfNull(profile);

            SaveSystem.ResetSpellOwnership(profile, allSpells);
            var run = GameRun.StartNewRun(className, seed);

            run.Player.EquippedSpells = StarterSpells(className, allSpells);

            // Standard starting kit: 4× lesser health, 3× lesser mana
            for (int i = 0; i < 4; i++)
                InventoryHelper.TryAddConsumable(run.Player, MakeLesserHpPotion());
            for (int i = 0; i < 3; i++)
                InventoryHelper.TryAddConsumable(run.Player, MakeLesserManaPotion());

            return run;
        }

        /// <summary>
        /// The spells a new character starts with equipped: every spell you own at level 1
        /// (up to the 6 slots). Damage spells with no cooldown come first, so slot 1 is
        /// always something you can cast every turn.
        /// </summary>
        public static List<Spell> StarterSpells(string className, List<Spell> allSpells)
        {
            const int MaxSlots = 6;
            return allSpells
                .Where(s => s.SpellClass == className && s.UnlockLevel <= 1)
                .OrderByDescending(s => s.Cooldown == 0 && (s.Damage ?? 0) > 0)
                .ThenBy(s => s.ResourceCost)   // cheapest filler first (Warrior's free Strike before Rend)
                .Take(MaxSlots)
                .ToList();
        }

        // ── Private helpers ───────────────────────────────────────────────────

        private static ConsumableItem MakeLesserHpPotion() => new ConsumableItem
        {
            ItemName = "Lesser Health Potion",
            Description = "Restores 40 HP.",
            ItemType = ConsumableType.HealthPotion,
            HealAmount = 40,
            BuyPrice = 25,
            SellPrice = 3,
            MinPlayerLevel = 0,
        };

        private static ConsumableItem MakeLesserManaPotion() => new ConsumableItem
        {
            ItemName = "Lesser Mana Potion",
            Description = "Restores 40 MP.",
            ItemType = ConsumableType.ManaPotion,
            ManaAmount = 40,
            BuyPrice = 25,
            SellPrice = 3,
            MinPlayerLevel = 0,
        };
    }
}
