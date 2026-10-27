using System;
using System.Drawing;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// Shared look for item lists (inventory, shop): section headers, and rows that
    /// all have the same height with a gap, a coloured strip on the left, and a hover glow.
    /// Using one helper means rows can't drift apart and overlap on one screen but not another.
    /// </summary>
    internal static class ListRows
    {
        public const int RowHeight = 48;
        public const int RowStep = RowHeight + 6;

        private static readonly Color RowBack = Color.FromArgb(38, 29, 20);
        private static readonly Color RowHover = Color.FromArgb(60, 45, 28);

        /// <summary>A gold section title such as "BAG GEAR (3)".</summary>
        public static void AddHeader(Panel parent, ref int y, string text)
        {
            y += 10;
            ScreenHelpers.Add(parent, text, 0, y, 800, 30, new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_GOLD);
            y += 34;
        }

        /// <summary>A dim italic line, for "nothing here" messages.</summary>
        public static void AddNote(Panel parent, ref int y, string text)
        {
            ScreenHelpers.Add(parent, text, 16, y, 800, 30, new Font("Segoe UI", 12f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
            y += 36;
        }

        /// <summary>Row width that leaves room for the list's scroll bar.</summary>
        public static int Width(Panel parent) => (parent.Width > 0 ? UiFit.DesignWidthOf(parent) : 1100) - SystemInformation.VerticalScrollBarWidth - 4;

        /// <summary>A dark row with a coloured strip on the left (rarity colour for gear).</summary>
        public static Panel MakeRow(Panel parent, int y, Color stripColor)
        {
            var row = new Panel { Location = new Point(0, y), Size = new Size(Width(parent), RowHeight), BackColor = RowBack };
            row.Controls.Add(new Panel { Location = new Point(0, 0), Size = new Size(5, RowHeight), BackColor = stripColor });
            return row;
        }

        /// <summary>A label that fills the row's height; long text ends in "…" instead of being cut.</summary>
        public static Label Label(string text, int x, int w, Font font, Color color, bool clickable = false) => new Label
        {
            Text = text, Location = new Point(x, 0), Size = new Size(w, RowHeight),
            Font = font, ForeColor = color, BackColor = Color.Transparent, AutoSize = false,
            AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft,
            Cursor = clickable ? Cursors.Hand : Cursors.Default,
        };

        /// <summary>A button sized to sit inside a row. Slot 1 is the right-most, slot 2 next to it.</summary>
        public static Button Button(Panel row, int slotFromRight, string text, Color color)
        {
            int rowW = UiFit.DesignWidthOf(row);
            int btnW = (int)(rowW * 0.14);
            int x = rowW - (btnW + 10) * slotFromRight;
            return UITheme.MakeActionButton(text, x, 4, btnW, RowHeight - 8, color, UITheme.COL_PANEL2);
        }

        /// <summary>Call after the row's labels are added: hovering the row or any label lights it up.</summary>
        public static void Finish(Panel parent, Panel row, ref int y)
        {
            void On(object? s, EventArgs e) => row.BackColor = RowHover;
            void Off(object? s, EventArgs e)
            {
                if (!row.ClientRectangle.Contains(row.PointToClient(Cursor.Position))) row.BackColor = RowBack;
            }
            row.MouseEnter += On; row.MouseLeave += Off;
            foreach (Control c in row.Controls)
                if (c is Label) { c.MouseEnter += On; c.MouseLeave += Off; }

            parent.Controls.Add(row);
            y += RowStep;
        }
    }
}
