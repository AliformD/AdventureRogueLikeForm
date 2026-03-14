using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Loads class definitions from ClassDefinitions.json using the same pattern as GearLoader.
    /// Results are cached after the first successful load.
    /// </summary>
    public static class ClassDefinitionLoader
    {
        private static List<ClassDefinition>? _cache;

        public static List<ClassDefinition> LoadFromJson(string filePath)
        {
            if (_cache != null)
                return _cache;

            try
            {
                string json = File.ReadAllText(filePath);
                _cache = JsonConvert.DeserializeObject<List<ClassDefinition>>(json)
                         ?? new List<ClassDefinition>();
                Console.WriteLine($"[ClassDefinitionLoader] Loaded {_cache.Count} class definitions.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ClassDefinitionLoader] Failed to load {filePath}: {ex.Message}");
                _cache = new List<ClassDefinition>();
            }

            return _cache;
        }

        /// <summary>
        /// Looks up a class definition by class name. Returns null if not found.
        /// </summary>
        public static ClassDefinition? GetDefinition(string className)
        {
            if (_cache == null) return null;
            return _cache.Find(d => string.Equals(d.ClassName, className, StringComparison.OrdinalIgnoreCase));
        }
    }
}
