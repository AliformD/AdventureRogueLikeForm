using System;
using System.IO;
using Newtonsoft.Json;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>Volume levels for each audio channel. All values range 0.0–1.0.</summary>
    public class AudioSettingsDto
    {
        public float MasterVolume { get; set; } = 0.4f;
        public float MusicVolume  { get; set; } = 0.4f;
        public float CombatVolume { get; set; } = 0.4f;
        public float UIVolume     { get; set; } = 0.4f;

        /// <summary>Returns the effective volume for a channel (Master × Channel).</summary>
        public float EffectiveVolume(AudioChannel channel) => MasterVolume * channel switch
        {
            AudioChannel.Music  => MusicVolume,
            AudioChannel.Combat => CombatVolume,
            AudioChannel.UI     => UIVolume,
            _ => 1.0f,
        };
    }

    /// <summary>
    /// Persists audio volume settings to a standalone JSON file.
    /// Separate from the save system — volume is a global user preference, not per-save-slot.
    /// </summary>
    public static class AudioSettingsStore
    {
        private static string _path => GamePaths.UserFile("audio_settings.json");   // read each time, so a front-end can change GamePaths.UserDir first

        public static AudioSettingsDto Load()
        {
            try
            {
                if (File.Exists(_path))
                {
                    string json = File.ReadAllText(_path);
                    return JsonConvert.DeserializeObject<AudioSettingsDto>(json) ?? new AudioSettingsDto();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"AudioSettingsStore: failed to load: {ex.Message}");
            }
            return new AudioSettingsDto();
        }

        public static void Save(AudioSettingsDto dto)
        {
            try
            {
                string json = JsonConvert.SerializeObject(dto, Formatting.Indented);
                File.WriteAllText(_path, json);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"AudioSettingsStore: failed to save: {ex.Message}");
            }
        }
    }
}
