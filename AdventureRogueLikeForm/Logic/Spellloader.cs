using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace AdventureRogueLikeForm.Logic
{
    public class SpellLoader
    {
        public static List<Spell> LoadSpellsFromJsonFile(string filePath)
        {
            DebugLogger.Log();
            // Read the JSON file
            string jsonData = File.ReadAllText(filePath);

            try
            {
                // Deserialize the JSON data into a list of Spell objects
                List<Spell>? spells = JsonConvert.DeserializeObject<List<Spell>>(jsonData);

                if (spells == null)
                {
                    Console.WriteLine("No spells loaded. Please check the JSON file format.");
                    return new List<Spell>();
                }

                return spells;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading spells: {ex.Message}");
                return new List<Spell>();
            }
        }
    }
}
