using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using AdventureRogueLike.Items;

namespace AdventureRogueLike
{
    public static class GearLoader
    {
        private static List<GearItem> _cache;

        /// <summary>
        /// Loads Gear.json from disk. Caches on first call; subsequent calls return cached list.
        /// Returns an empty list if the file is missing or malformed.
        /// </summary>
        public static List<GearItem> LoadFromJson(string filePath)
        {
            DebugLogger.Log();
            if (_cache != null)
                return _cache;

            try
            {
                string json = File.ReadAllText(filePath);
                _cache = JsonConvert.DeserializeObject<List<GearItem>>(json) ?? new List<GearItem>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"GearLoader: failed to load '{filePath}': {ex.Message}");
                _cache = new List<GearItem>();
            }

            return _cache;
        }
    }
}
