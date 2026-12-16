using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Loads every game data file (classes, enemies, spells, recipes, items, talents, enemy spells)
    /// from <see cref="GamePaths.DataDir"/>. Both the WinForms game and the Godot game call this once at startup.
    /// </summary>
    public static class GameData
    {
        /// <summary>Loads all data files and returns the full player spell list.</summary>
        public static List<Spell> LoadAll()
        {
            try { ClassDefinitionLoader.LoadFromJson(GamePaths.DataFile("ClassDefinitions.json")); }
            catch { /* hardcoded fallback will apply */ }

            EnemyAttributes.Load(GamePaths.DataFile("enemy_attributes.json"));

            List<Spell> allSpells;
            try { allSpells = SpellLoader.LoadSpellsFromJsonFile(GamePaths.DataFile("spells.json")); }
            catch { allSpells = new List<Spell>(); }

            TalentSpells.Load(GamePaths.DataFile("talent_spells.json"));
            TalentEffects.KnownSpellNames = new HashSet<string>(
                allSpells.Concat(TalentSpells.All).Select(sp => sp.SpellName).Where(n => !string.IsNullOrEmpty(n)), StringComparer.OrdinalIgnoreCase);
            CraftingLibrary.Load(GamePaths.DataFile("recipes.json"));
            ItemCatalog.Load(GamePaths.DataFile("items.json"));
            TalentLibrary.LoadFolder(GamePaths.DataFile("Talents"));
            TalentLibrary.LoadLegacy(GamePaths.DataFile("talents_legacy.json"));
            EnemySpellLibrary.Load(GamePaths.DataFile("enemy_spells.json"), allSpells);
            return allSpells;
        }
    }
}
