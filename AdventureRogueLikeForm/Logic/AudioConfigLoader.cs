using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Loads audio_config.json from disk. Caches on first call; subsequent calls return cached dictionary.
    /// Maps each <see cref="SoundRole"/> to an absolute file path resolved from relative paths in the JSON.
    /// Returns an empty dictionary if the file is missing or malformed — never crashes.
    /// </summary>
    public static class AudioConfigLoader
    {
        private static Dictionary<SoundRole, string>? _cache;

        public static Dictionary<SoundRole, string> Load(string filePath)
        {
            DebugLogger.Log();
            if (_cache != null)
                return _cache;

            _cache = new Dictionary<SoundRole, string>();

            try
            {
                string json = File.ReadAllText(filePath);
                var raw = JsonConvert.DeserializeObject<Dictionary<string, string>>(json);
                if (raw == null)
                    return _cache;

                string baseDir = Path.GetDirectoryName(filePath) ?? AppDomain.CurrentDomain.BaseDirectory;

                foreach (var kvp in raw)
                {
                    if (Enum.TryParse<SoundRole>(kvp.Key, ignoreCase: false, out var role))
                    {
                        string absolutePath = Path.Combine(baseDir, kvp.Value);
                        _cache[role] = absolutePath;
                    }
                    else
                    {
                        Console.WriteLine($"AudioConfigLoader: unknown SoundRole key '{kvp.Key}', skipping.");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"AudioConfigLoader: failed to load '{filePath}': {ex.Message}");
            }

            return _cache;
        }
    }
}
