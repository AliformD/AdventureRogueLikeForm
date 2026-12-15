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

        /// <summary>Quick-time presses in combat (Godot version). Missing a press never hurts.</summary>
        [JsonConverter(typeof(StringEnumConverter))]
        public QteMode Qte { get; set; } = QteMode.Normal;
    }

    /// <summary>Loads and saves <see cref="GameplaySettingsDto"/>. A global preference, not part of a save slot.</summary>
    public static class GameplaySettingsStore
    {
        private static string _path => GamePaths.UserFile("gameplay_settings.json");   // read each time, so a front-end can change GamePaths.UserDir first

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
