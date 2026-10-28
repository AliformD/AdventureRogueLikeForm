using System;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// The two fantasy fonts that ship with the game (Assets/Fonts, both free under the SIL Open Font License):
    ///   • Marcellus for buttons, labels and window titles (it looks like the WoW interface font).
    ///   • Cinzel Bold for big headings and names.
    /// They load from the game folder, so the game looks the same on every PC even if the fonts aren't installed.
    /// If a file is missing it quietly falls back to Palatino Linotype, which comes with Windows.
    /// </summary>
    internal static class UiFonts
    {
        private const uint FR_PRIVATE = 0x10;

        // Labels and TextRenderer draw with GDI, which only sees fonts registered this way.
        // The PrivateFontCollection gives us the FontFamily objects to build fonts from.
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern int AddFontResourceEx(string name, uint flags, IntPtr reserved);

        private static readonly PrivateFontCollection Collection = new();
        private static FontFamily? _ui, _title;
        private static bool _loaded;

        private const string Fallback = "Palatino Linotype";

        /// <summary>Button and label font (Marcellus).</summary>
        /// <remarks>Size is in points unless you pass another unit (custom-drawn controls use pixels).</remarks>
        public static Font Ui(float size, FontStyle style = FontStyle.Regular, GraphicsUnit unit = GraphicsUnit.Point)
        {
            Load();
            return Make(_ui, size, style, unit);
        }

        /// <summary>Heading font (Cinzel Bold).</summary>
        public static Font Title(float size, GraphicsUnit unit = GraphicsUnit.Point)
        {
            Load();
            return Make(_title, size, FontStyle.Bold, unit);
        }

        /// <summary>
        /// Like <c>new Font(name, ...)</c>, but also finds the game's own fonts by name.
        /// (Windows only knows installed fonts by name, so "Marcellus" would otherwise turn into Arial.)
        /// </summary>
        public static Font ByName(string name, float size, FontStyle style, GraphicsUnit unit)
        {
            Load();
            if (_ui != null && name.Equals(_ui.Name, StringComparison.OrdinalIgnoreCase)) return Make(_ui, size, style, unit);
            if (_title != null && name.Equals(_title.Name, StringComparison.OrdinalIgnoreCase)) return Make(_title, size, style, unit);
            return new Font(name, size, style, unit);
        }

        private static Font Make(FontFamily? family, float size, FontStyle style, GraphicsUnit unit)
        {
            if (family != null)
            {
                // Each font file has one weight, so ask for a style it has (GDI+ throws otherwise).
                if (family.IsStyleAvailable(style)) return new Font(family, size, style, unit);
                foreach (var s in new[] { FontStyle.Regular, FontStyle.Bold })
                    if (family.IsStyleAvailable(s)) return new Font(family, size, s, unit);
            }
            return new Font(Fallback, size, style, unit);
        }

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            foreach (var file in new[] { "Marcellus-Regular.ttf", "Cinzel-Bold.ttf" })
            {
                var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", file);
                if (!File.Exists(path)) continue;
                try
                {
                    AddFontResourceEx(path, FR_PRIVATE, IntPtr.Zero);
                    Collection.AddFontFile(path);
                }
                catch (Exception ex) { Console.WriteLine($"Could not load font {file}: {ex.Message}"); }
            }
            foreach (var f in Collection.Families)
            {
                if (f.Name.Equals("Marcellus", StringComparison.OrdinalIgnoreCase)) _ui = f;
                else if (f.Name.Equals("Cinzel", StringComparison.OrdinalIgnoreCase)) _title = f;
            }
        }
    }
}
