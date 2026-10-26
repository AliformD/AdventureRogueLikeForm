using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Compares a piece of gear with what you already wear in that slot,
    /// like WoW's "+5 Armor, -2 Crit" item comparison.
    /// </summary>
    public static class GearCompare
    {
        /// <summary>The gear you are wearing in the same slot as <paramref name="item"/>, or null.</summary>
        public static GearItem? EquippedInSlot(Character player, GearItem item)
            => player?.EquippedGear?.FirstOrDefault(e =>
                   !ReferenceEquals(e, item) && string.Equals(e.Slot, item.Slot, StringComparison.OrdinalIgnoreCase));

        /// <summary>The value of one stat on an item ("Armor" reads the Armor field).</summary>
        public static int StatValue(GearItem item, string statName)
        {
            if (string.Equals(statName, "Armor", StringComparison.OrdinalIgnoreCase)) return item.Armor;
            var match = item.Stats?.FirstOrDefault(s => string.Equals(s.Stat, statName, StringComparison.OrdinalIgnoreCase));
            return match?.Value ?? 0;
        }

        /// <summary>
        /// Every stat on either item and how much it would change if you swapped
        /// <paramref name="worn"/> for <paramref name="item"/>. Armor comes first.
        /// Stats that do not change are left out.
        /// </summary>
        public static List<(string Stat, int Change)> Changes(GearItem item, GearItem? worn)
        {
            var names = new List<string>();
            void AddName(string? n)
            {
                if (!string.IsNullOrWhiteSpace(n) && !names.Contains(n, StringComparer.OrdinalIgnoreCase)) names.Add(n);
            }
            if (item.Armor > 0 || (worn?.Armor ?? 0) > 0) AddName("Armor");
            foreach (var s in item.Stats ?? new List<StatEntry>()) AddName(s.Stat);
            foreach (var s in worn?.Stats ?? new List<StatEntry>()) AddName(s.Stat);

            return names
                .Select(n => (n, StatValue(item, n) - (worn == null ? 0 : StatValue(worn, n))))
                .Where(c => c.Item2 != 0)
                .ToList();
        }

        /// <summary>Short text such as "+5 Armor, -2 Crit", or "No change".</summary>
        public static string Summary(GearItem item, GearItem? worn)
        {
            var changes = Changes(item, worn);
            return changes.Count == 0
                ? "No change"
                : string.Join(", ", changes.Select(c => $"{(c.Change > 0 ? "+" : "")}{c.Change} {c.Stat}"));
        }
    }
}
