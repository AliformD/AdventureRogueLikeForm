using System.Collections.Generic;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// Makes the hand-placed 1920x1080 screens look the same on every PC.
    ///
    /// 1. Text size. Fonts are given in points, and Windows display scaling (125%, 150%)
    ///    makes point fonts bigger, but every box on screen is placed in pixels. So on a
    ///    scaled display the text grew and got cut off or drawn over other things.
    ///    Every font is swapped for a pixel-size font that is exactly as big as at 100%.
    ///    This also covers controls added later (lists, badges) and fonts changed later.
    ///
    /// 2. Window. The game runs borderless full screen, like most games. On screens bigger
    ///    than 1920x1080 the layout is centred; on smaller screens you can scroll.
    /// </summary>
    internal static class UiFit
    {
        public const int DesignWidth = 1920;
        public const int DesignHeight = 1080;

        private const float PixelsPerPoint = 96f / 72f;

        // Controls already hooked up, so no event is added twice.
        private static readonly ConditionalWeakTable<Control, object> Hooked = new();

        /// <summary>Full screen, no border, and fonts that ignore Windows display scaling.</summary>
        public static void Apply(Form form)
        {
            form.FormBorderStyle = FormBorderStyle.None;
            form.WindowState = FormWindowState.Maximized;
            FixFonts(form);
        }

        /// <summary>Lets a full-window screen scroll when the window is smaller than 1920x1080.</summary>
        public static void AllowScrollWhenSmall(ScrollableControl screen)
        {
            // Only scroll when the screen really is smaller, so a 1920x1080 screen never shows scroll bars.
            void Update()
            {
                bool small = screen.Width < DesignWidth || screen.Height < DesignHeight;
                screen.AutoScrollMinSize = small ? new Size(DesignWidth, DesignHeight) : Size.Empty;
                screen.AutoScroll = small;
            }
            screen.Resize += (s, e) => Update();
            Update();
        }

        /// <summary>
        /// Keeps the 1920x1080 layout in the middle of a bigger window by padding it.
        /// Use on a form whose screens are docked (Dock = Fill).
        /// </summary>
        public static void CenterDockedScreens(Form form)
        {
            void Center()
            {
                int padX = System.Math.Max(0, (form.ClientSize.Width - DesignWidth) / 2);
                int padY = System.Math.Max(0, (form.ClientSize.Height - DesignHeight) / 2);
                form.Padding = new Padding(padX, padY, padX, padY);
            }
            form.Resize += (s, e) => Center();
            Center();
        }

        /// <summary>
        /// Keeps a form's hand-placed controls in the middle of a bigger window
        /// by moving them all by the same amount.
        /// </summary>
        public static void CenterPlacedControls(Form form)
        {
            var offset = Point.Empty;
            void Center()
            {
                var target = new Point(
                    System.Math.Max(0, (form.ClientSize.Width - DesignWidth) / 2),
                    System.Math.Max(0, (form.ClientSize.Height - DesignHeight) / 2));
                int dx = target.X - offset.X, dy = target.Y - offset.Y;
                if (dx == 0 && dy == 0) return;
                foreach (Control c in form.Controls)
                    if (c.Dock == DockStyle.None)
                        c.Location = new Point(c.Left + dx, c.Top + dy);
                offset = target;
            }
            form.Resize += (s, e) => Center();
        }

        /// <summary>Turns every point-size font under <paramref name="root"/> into a fixed pixel-size font.</summary>
        public static void FixFonts(Control root)
        {
            ToPixelFont(root);
            foreach (Control child in root.Controls)
                FixFonts(child);

            if (Hooked.TryGetValue(root, out _)) return;
            Hooked.Add(root, new object());
            root.ControlAdded += (s, e) => { if (e.Control != null) FixFonts(e.Control); };
            root.FontChanged += (s, e) => ToPixelFont(root);
        }

        /// <summary>The same font, measured in pixels as it would be at 100% scaling.</summary>
        public static Font PixelFont(Font font)
            => font.Unit == GraphicsUnit.Pixel
                ? font
                : new Font(font.FontFamily, font.SizeInPoints * PixelsPerPoint, font.Style, GraphicsUnit.Pixel);

        private static void ToPixelFont(Control c)
        {
            if (c.Font.Unit != GraphicsUnit.Pixel)
                c.Font = PixelFont(c.Font);
        }
    }
}
