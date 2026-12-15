using System.Drawing;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>Turns the shared rules code's plain <see cref="Rgb"/> colour into a WinForms colour.</summary>
    internal static class RgbExtensions
    {
        public static Color ToColor(this Rgb rgb) => rgb.IsEmpty ? Color.Empty : Color.FromArgb(rgb.R, rgb.G, rgb.B);
    }
}
