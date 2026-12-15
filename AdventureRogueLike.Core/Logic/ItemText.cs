using System.Text;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// The tooltip text for a piece of gear (name, rarity, stats, and how it compares to what you wear).
    /// Shared by the WinForms game and the Godot game. Lines that start with + or - are gains and losses.
    /// </summary>
    public static class ItemText
    {
        public static string Tooltip(GearItem item, Character? player = null)
        {
            var sb = new StringBuilder();
            sb.AppendLine(item.ItemName);
            sb.AppendLine($"{item.Rarity}  ·  {item.Slot}  ·  Requires level {item.LevelRequired}");
            string? why = player == null ? null : item.CannotEquipReason(player);
            if (why != null) sb.AppendLine($"✗ {why}");
            if (item.Armor > 0) sb.AppendLine($"Armor: {item.Armor}");
            if (item.Stats?.Count > 0)
                foreach (var s in item.Stats)
                {
                    if (string.IsNullOrWhiteSpace(s.Stat)) continue;
                    sb.AppendLine($"{s.Stat}: {s.Value}");
                }

            if (player != null && player.EquippedGear?.Contains(item) != true)
            {
                var worn = GearCompare.EquippedInSlot(player, item);
                sb.AppendLine("────────────────────────────");
                sb.AppendLine(worn == null ? $"Your {item.Slot} slot is empty, so all of this is a gain." : $"Compared to your {worn.ItemName}:");
                var changes = GearCompare.Changes(item, worn);
                if (changes.Count == 0) sb.AppendLine("No change");
                foreach (var (stat, change) in changes)
                    sb.AppendLine($"{(change > 0 ? "+" : "")}{change} {stat}");
            }
            return sb.ToString().TrimEnd();
        }
    }
}
