using System.Drawing;
using System.Text;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// Shared factory helpers used by all screen classes to build common UI elements.
    /// </summary>
    internal static class ScreenHelpers
    {
        /// <summary>Creates a blank full-screen panel styled with the game background color.</summary>
        public static Panel MakeScreenPanel()
        {
            DebugLogger.Log();
            return new Panel
            {
                BackColor = UITheme.COL_BG,
                Visible = false,
            };
        }

        /// <summary>Adds a large gold title label to a panel.</summary>
        public static void AddTitle(Panel parent, string text, int y)
        {
            DebugLogger.Log();
            var lbl = UITheme.MakeLabel(text, 410, y, 1100, 80,
                new Font("Segoe UI", 36f, FontStyle.Bold), UITheme.COL_GOLD, ContentAlignment.MiddleCenter);
            parent.Controls.Add(lbl);
        }

        /// <summary>Generic label factory — adds a label at the specified position with the given font and color.</summary>
        public static void Add(Panel parent, string text, int x, int y, int w, int h,
            Font font, Color color)
        {
            DebugLogger.Log();
            parent.Controls.Add(new Label
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                Font = font,
                ForeColor = color,
                BackColor = Color.Transparent,
            });
        }

        /// <summary>Creates a large styled button with a title and subtitle line, used on the main menu.</summary>
        public static Button MakeBigButton(string title, string sub, int x, int y, int w, int h,
            Color accentColor, Color backColor)
        {
            DebugLogger.Log();
            var btn = new Button
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = backColor,
                ForeColor = accentColor,
                Font = new Font("Segoe UI", 16f, FontStyle.Bold),
                Text = title + "\n" + sub,
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand,
            };
            btn.FlatAppearance.BorderColor = accentColor;
            btn.FlatAppearance.BorderSize = 2;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, 30, 48);
            return btn;
        }

        /// <summary>Creates a large class-choice button used on the class selection screen.</summary>
        public static Button MakeClassButton(Panel parent, int x, int y, int w, int h, string name, string desc)
        {
            DebugLogger.Log();
            var btn = new Button
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = UITheme.COL_PANEL2,
                ForeColor = UITheme.COL_TEXT,
                Font = new Font("Segoe UI", 24f, FontStyle.Bold),
                Text = name + "\n\n" + desc,
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand,
            };
            btn.FlatAppearance.BorderColor = UITheme.COL_GOLD;
            btn.FlatAppearance.BorderSize = 2;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(35, 35, 55);
            parent.Controls.Add(btn);
            return btn;
        }
        /// <summary>Builds a tooltip string showing a GearItem's stats. Used in PostCombat, Inventory, and Shop screens.</summary>
        /// <remarks>Pass the player to add a "compared to what you wear" section (not for gear already worn).</remarks>
        public static string BuildItemTooltipText(GearItem item, Character? player = null)
        {
            var sb = new StringBuilder();
            sb.AppendLine(item.ItemName);
            sb.AppendLine($"{item.Rarity}  ·  {item.Slot}  ·  Requires level {item.LevelRequired}");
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
                // Lines starting with + or - are coloured green or red by GameTooltip.
                foreach (var (stat, change) in changes)
                    sb.AppendLine($"{(change > 0 ? "+" : "")}{change} {stat}");
            }
            return sb.ToString().TrimEnd();
        }
    }
}
