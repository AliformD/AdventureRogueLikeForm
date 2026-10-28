using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>Gameplay options from Settings. Saved in gameplay_settings.json next to the game.</summary>
    public class GameplaySettingsDto
    {
        [JsonConverter(typeof(StringEnumConverter))]
        public TextSpeed TextSpeed { get; set; } = TextSpeed.Normal;
    }

    /// <summary>Loads and saves <see cref="GameplaySettingsDto"/>. A global preference, not part of a save slot.</summary>
    public static class GameplaySettingsStore
    {
        private static readonly string _path =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "gameplay_settings.json");

        private static GameplaySettingsDto? _current;

        /// <summary>The current settings. Changes made in Settings apply straight away.</summary>
        public static GameplaySettingsDto Current => _current ??= Load();

        private static GameplaySettingsDto Load()
        {
            try
            {
                if (File.Exists(_path))
                    return JsonConvert.DeserializeObject<GameplaySettingsDto>(File.ReadAllText(_path)) ?? new GameplaySettingsDto();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"GameplaySettingsStore: failed to load: {ex.Message}");
            }
            return new GameplaySettingsDto();
        }

        public static void Save()
        {
            try { File.WriteAllText(_path, JsonConvert.SerializeObject(Current, Formatting.Indented)); }
            catch (Exception ex) { Console.WriteLine($"GameplaySettingsStore: failed to save: {ex.Message}"); }
        }
    }
}
