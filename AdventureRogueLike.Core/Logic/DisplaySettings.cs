using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace AdventureRogueLikeForm
{
    /// <summary>How the game window is shown.</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public enum DisplayMode
    {
        /// <summary>Fills the screen with no border; alt-tab friendly. The default.</summary>
        BorderlessFullscreen,
        /// <summary>Fills the screen and stays on top of other windows.</summary>
        Fullscreen,
        /// <summary>A normal window of the chosen size.</summary>
        Windowed,
    }

    /// <summary>Display options from Settings. Saved in display_settings.json next to the game.</summary>
    public class DisplaySettingsDto
    {
        public DisplayMode Mode { get; set; } = DisplayMode.BorderlessFullscreen;
        public int WindowWidth { get; set; } = 1600;
        public int WindowHeight { get; set; } = 900;
        /// <summary>True: scale the 1920x1080 layout to fill the window. False: always 100% size.</summary>
        public bool FitToScreen { get; set; } = true;
    }

    /// <summary>
    /// Loads and saves <see cref="DisplaySettingsDto"/>. A global preference, not part of a save slot.
    /// Changes apply the next time the game starts, so every screen is built at one size.
    /// </summary>
    public static class DisplaySettingsStore
    {
        private static string _path => Logic.GamePaths.UserFile("display_settings.json");   // read each time, so a front-end can change GamePaths.UserDir first

        private static DisplaySettingsDto? _current;

        /// <summary>The settings the game started with.</summary>
        public static DisplaySettingsDto Current => _current ??= Load();

        /// <summary>Window sizes offered in Settings (16:9).</summary>
        public static readonly (int w, int h)[] WindowSizes = { (1280, 720), (1600, 900), (1920, 1080), (2560, 1440) };

        public static DisplaySettingsDto Load()
        {
            try
            {
                if (File.Exists(_path))
                    return JsonConvert.DeserializeObject<DisplaySettingsDto>(File.ReadAllText(_path)) ?? new DisplaySettingsDto();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"DisplaySettingsStore: failed to load: {ex.Message}");
            }
            return new DisplaySettingsDto();
        }

        public static void Save(DisplaySettingsDto dto)
        {
            try { File.WriteAllText(_path, JsonConvert.SerializeObject(dto, Formatting.Indented)); }
            catch (Exception ex) { Console.WriteLine($"DisplaySettingsStore: failed to save: {ex.Message}"); }
        }
    }
}
