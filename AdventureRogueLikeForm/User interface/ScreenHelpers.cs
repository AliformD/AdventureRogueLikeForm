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
            // 1000 wide, centred on the screen. A wider box reached over the Dev Mode button's corner.
            var lbl = UITheme.MakeLabel(text, 460, y, 1000, 80,
                MmoSkin.TitleFont(36f), UITheme.COL_GOLD_LIGHT, ContentAlignment.MiddleCenter);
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
            var btn = new MmoButton
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = backColor,
                ForeColor = accentColor,
                Font = UiFonts.Ui(16f),
                Text = title + "\n" + sub,
                Style = MmoButtonStyle.Card,
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand,
            };
            btn.FrameColor = MmoSkin.Darken(accentColor, 0.15f);
            return btn;
        }

        /// <summary>Creates a large class-choice button used on the class selection screen.</summary>
        public static Button MakeClassButton(Panel parent, int x, int y, int w, int h, string name, string desc)
        {
            DebugLogger.Log();
            var btn = new MmoButton
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = UITheme.COL_PANEL2,
                ForeColor = UITheme.COL_TEXT,
                Font = UiFonts.Ui(22f),
                Text = name + "\n\n" + desc,
                Style = MmoButtonStyle.Card,
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand,
            };
            btn.FrameColor = UITheme.COL_BORDER;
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
                // Lines starting with + or - are coloured green or red by GameTooltip.
                foreach (var (stat, change) in changes)
                    sb.AppendLine($"{(change > 0 ? "+" : "")}{change} {stat}");
            }
            return sb.ToString().TrimEnd();
        }
    }
}
