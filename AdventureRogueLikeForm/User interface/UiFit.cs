using System;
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
    /// 2. Window and size. The game runs borderless full screen, full screen, or in a window
    ///    (Settings → Display). Every screen is laid out for 1920x1080 ("design" size) and then
    ///    scaled to fit the real window, so it fills any monitor and text stays readable.
    ///    Positions, sizes and fonts are all multiplied by <see cref="Scale"/>, once per control,
    ///    including controls added later (lists, badges, tooltips).
    ///    Code that reads a size back from a control and uses it to place new controls should
    ///    turn it back into design units with <see cref="D"/>.
    /// </summary>
    internal static class UiFit
    {
        public const int DesignWidth = 1920;
        public const int DesignHeight = 1080;

        private const float PixelsPerPoint = 96f / 72f;

        // Controls already hooked up, so no event is added twice.
        private static readonly ConditionalWeakTable<Control, object> Hooked = new();
        // Controls whose position and size were already scaled, so nothing is scaled twice.
        private static readonly ConditionalWeakTable<Control, object> Scaled = new();

        /// <summary>How much bigger (or smaller) than 1920x1080 everything is drawn. 1 = design size.</summary>
        public static float Scale { get; private set; } = 1f;

        /// <summary>The window's client size the layout is scaled to fit.</summary>
        public static Size TargetSize { get; private set; } = new(DesignWidth, DesignHeight);

        /// <summary>Design units (1920x1080 layout) → real pixels.</summary>
        public static int S(int design) => Scale == 1f ? design : (int)Math.Round(design * Scale);

        /// <summary>Real pixels (e.g. a control's Width read back) → design units.</summary>
        public static int D(int actual) => Scale == 1f ? actual : (int)Math.Round(actual / Scale);

        /// <summary>A control's width in design units, whether or not it has been scaled yet.</summary>
        public static int DesignWidthOf(Control c) => IsScaled(c) ? D(c.Width) : c.Width;

        /// <summary>A control's height in design units, whether or not it has been scaled yet.</summary>
        public static int DesignHeightOf(Control c) => IsScaled(c) ? D(c.Height) : c.Height;

        /// <summary>True once a control's position and size are in real (scaled) pixels.</summary>
        public static bool IsScaled(Control c) => Scale != 1f && Scaled.TryGetValue(c, out _);

        private static bool _initialized;

        /// <summary>
        /// Works out the window size and <see cref="Scale"/> from the display settings.
        /// Runs once, before the first window is built, so every screen uses the same scale.
        /// </summary>
        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            var settings = DisplaySettingsStore.Current;
            // The working area is the screen minus the taskbar. A maximized window can be that size, not
            // the full screen, and if the layout is scaled to the full screen it is a little too big for
            // the window: scroll bars appear and the screen is cut off. Centering handles a window that
            // turns out bigger, so it is safe to fit to the smaller size.
            var screen = Screen.PrimaryScreen?.WorkingArea.Size ?? new Size(DesignWidth, DesignHeight);
            TargetSize = settings.Mode == DisplayMode.Windowed
                ? new Size(Math.Min(settings.WindowWidth, screen.Width), Math.Min(settings.WindowHeight, screen.Height))
                : screen;
            Scale = settings.FitToScreen
                ? Math.Min(TargetSize.Width / (float)DesignWidth, TargetSize.Height / (float)DesignHeight)
                : 1f;
            Scale = Math.Clamp(Scale, 0.4f, 4f);
        }

        /// <summary>Sets up the window (full screen, borderless or windowed) and scales everything on it.</summary>
        public static void Apply(Form form)
        {
            Initialize();
            var settings = DisplaySettingsStore.Current;
            switch (settings.Mode)
            {
                case DisplayMode.Windowed:
                    form.FormBorderStyle = FormBorderStyle.FixedSingle;
                    form.MaximizeBox = false;
                    form.WindowState = FormWindowState.Normal;
                    form.ClientSize = TargetSize;
                    form.StartPosition = FormStartPosition.CenterScreen;
                    break;
                case DisplayMode.Fullscreen:
                    // Like borderless, but stays on top of everything (closest WinForms gets to exclusive full screen).
                    form.FormBorderStyle = FormBorderStyle.None;
                    form.WindowState = FormWindowState.Maximized;
                    form.TopMost = true;
                    break;
                default: // BorderlessFullscreen
                    form.FormBorderStyle = FormBorderStyle.None;
                    form.WindowState = FormWindowState.Maximized;
                    break;
            }
            FixFonts(form);
        }

        /// <summary>The design size (1920x1080) after scaling, in real pixels.</summary>
        public static Size ScaledDesignSize => new(S(DesignWidth), S(DesignHeight));

        /// <summary>Lets a full-window screen scroll when the window is smaller than the scaled layout.</summary>
        public static void AllowScrollWhenSmall(ScrollableControl screen)
        {
            // Only scroll when the screen really is smaller, so a screen that fits never shows scroll bars.
            void Update()
            {
                var need = ScaledDesignSize;
                bool small = screen.Width < need.Width - 2 || screen.Height < need.Height - 2;
                screen.AutoScrollMinSize = small ? need : Size.Empty;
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
                var need = ScaledDesignSize;
                int padX = System.Math.Max(0, (form.ClientSize.Width - need.Width) / 2);
                int padY = System.Math.Max(0, (form.ClientSize.Height - need.Height) / 2);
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
                var need = ScaledDesignSize;
                var target = new Point(
                    System.Math.Max(0, (form.ClientSize.Width - need.Width) / 2),
                    System.Math.Max(0, (form.ClientSize.Height - need.Height) / 2));
                int dx = target.X - offset.X, dy = target.Y - offset.Y;
                if (dx == 0 && dy == 0) return;
                foreach (Control c in form.Controls)
                    if (c.Dock == DockStyle.None)
                        c.Location = new Point(c.Left + dx, c.Top + dy);
                offset = target;
            }
            form.Resize += (s, e) => Center();
        }

        /// <summary>
        /// Scales every control under <paramref name="root"/> (once) and turns every font into a
        /// fixed pixel-size font at the current scale. Also hooks the root so controls added later get the same.
        /// </summary>
        public static void FixFonts(Control root)
        {
            ScaleBounds(root);
            ToPixelFont(root);
            foreach (Control child in root.Controls)
                FixFonts(child);

            if (Hooked.TryGetValue(root, out _)) return;
            Hooked.Add(root, new object());
            root.ControlAdded += (s, e) => { if (e.Control != null) FixFonts(e.Control); };
            root.FontChanged += (s, e) => ToPixelFont(root);
        }

        /// <summary>
        /// Scales a control's position and size by <see cref="Scale"/>, once.
        /// Docked controls only get the side they own scaled (the dock fills the rest).
        /// Windows (forms) are sized by <see cref="Apply"/> instead.
        /// </summary>
        private static void ScaleBounds(Control c)
        {
            if (Scale == 1f || c is Form || Scaled.TryGetValue(c, out _)) return;
            Scaled.Add(c, new object());

            c.Margin = ScalePadding(c.Margin);
            c.Padding = ScalePadding(c.Padding);
            if (c.MaximumSize != Size.Empty) c.MaximumSize = ScaleSize(c.MaximumSize);
            if (c.MinimumSize != Size.Empty) c.MinimumSize = ScaleSize(c.MinimumSize);
            if (c is ScrollableControl sc && sc.AutoScrollMinSize != Size.Empty)
                sc.AutoScrollMinSize = ScaleSize(sc.AutoScrollMinSize);

            switch (c.Dock)
            {
                case DockStyle.None:
                    c.Location = new Point(S(c.Left), S(c.Top));
                    if (!c.AutoSize) c.Size = ScaleSize(c.Size);
                    else if (c is TrackBar) c.Width = S(c.Width); // AutoSize only sets a slider's height
                    break;
                case DockStyle.Top:
                case DockStyle.Bottom:
                    c.Height = S(c.Height);
                    break;
                case DockStyle.Left:
                case DockStyle.Right:
                    c.Width = S(c.Width);
                    break;
            }
        }

        /// <summary>
        /// Use for a control whose position and size were worked out in real pixels already
        /// (for example from another control's size), so it is not scaled a second time.
        /// </summary>
        public static void MarkScaled(Control c) => Scaled.AddOrUpdate(c, new object());

        private static Size ScaleSize(Size s) => new(s.Width == 0 ? 0 : S(s.Width), s.Height == 0 ? 0 : S(s.Height));
        private static Padding ScalePadding(Padding p)
            => p == Padding.Empty ? p : new Padding(S(p.Left), S(p.Top), S(p.Right), S(p.Bottom));

        // One shared pixel font per (name, size, style). Before this, every label on every
        // screen got its own brand-new font, and none were ever freed. Each font on screen
        // uses a Windows GDI handle, and Windows stops a program at 10,000 of them, which is
        // what crashed the game after a few fights. These shared fonts are never disposed.
        private static readonly Dictionary<(string name, float size, FontStyle style), Font> PixelFonts = new();
        // The fonts above, so they are recognised and never scaled again.
        private static readonly HashSet<Font> MadeHere = new();

        /// <summary>
        /// The same font in pixels, as big as it would be at 100% Windows scaling, times <see cref="Scale"/>.
        /// Point fonts are converted; pixel fonts set in code (design pixels) are scaled.
        /// </summary>
        public static Font PixelFont(Font font)
        {
            lock (PixelFonts)
            {
                if (MadeHere.Contains(font)) return font;
                // Name, Size, Unit and Style are plain values on the Font, so this works even if
                // someone has already disposed the font (reading FontFamily or SizeInPoints would not).
                float designPx = font.Unit switch
                {
                    GraphicsUnit.Pixel => font.Size,
                    GraphicsUnit.Point => font.Size * PixelsPerPoint,
                    _ => font.SizeInPoints * PixelsPerPoint,
                };
                if (font.Unit == GraphicsUnit.Pixel && Scale == 1f) return font;
                return Shared(font.Name, designPx, font.Style);
            }
        }

        private static Font Shared(string name, float designPx, FontStyle style)
        {
            lock (PixelFonts)
            {
                var key = (name, (float)Math.Round(designPx * Scale, 2), style);
                if (!PixelFonts.TryGetValue(key, out var pixel))
                {
                    // UiFonts.ByName also finds the fonts that ship with the game (they aren't installed in Windows).
                    pixel = UiFonts.ByName(key.name, Math.Max(1f, key.Item2), key.style, GraphicsUnit.Pixel);
                    PixelFonts[key] = pixel;
                    MadeHere.Add(pixel);
                }
                return pixel;
            }
        }

        /// <summary>A design-pixel font (e.g. 15px) at the current scale. Shared, never dispose it.</summary>
        public static Font ScaledFont(string family, float designPx, FontStyle style = FontStyle.Regular)
            => Shared(family, designPx, style);

        private static void ToPixelFont(Control c)
        {
            // A RichTextBox that already has a window (and so may hold text) must not have its font swapped: that call
            // goes straight into Windows' RichEdit and crashed it (access violation) after a fight.
            if (c is RichTextBox { IsHandleCreated: true }) return;
            var fixedFont = PixelFont(c.Font);
            if (!ReferenceEquals(fixedFont, c.Font))
                c.Font = fixedFont;
        }

        /// <summary>
        /// Removes every child control AND frees it. Plain Controls.Clear() only takes them off
        /// screen; their window handles stay alive forever, so redrawing a list over and over
        /// slowly used up Windows' handle limit. Freeing waits a moment, so this is safe to call
        /// from a button's own Click (the button finishes its click before it is freed).
        /// </summary>
        public static void ClearAndDispose(Control parent)
        {
            if (parent.Controls.Count == 0) return;
            var old = new Control[parent.Controls.Count];
            parent.Controls.CopyTo(old, 0);
            parent.Controls.Clear();

            void DisposeAll() { foreach (var c in old) if (!c.IsDisposed) c.Dispose(); }
            if (parent.IsHandleCreated && !parent.IsDisposed)
                parent.BeginInvoke((Action)DisposeAll);
            else
                DisposeAll();
        }
    }
}
