using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace AdventureRogueLikeForm.Logic
{
    public class SpellValidationWarning
    {
        public string SpellName { get; set; } = "";
        public string Field { get; set; } = "";
        public string Message { get; set; } = "";

        public override string ToString() => $"[{SpellName}] {Field}: {Message}";
    }

    public class SpellLoadResult
    {
        public List<Spell> Spells { get; set; } = new List<Spell>();
        public List<SpellValidationWarning> Warnings { get; set; } = new List<SpellValidationWarning>();
        public int TotalLoaded => Spells.Count;
        public int IncompleteCount => Spells.Count(s =>
            string.IsNullOrWhiteSpace(s.Description)
            && !s.Damage.HasValue
            && !s.HealAmount.HasValue);
    }

    public class SpellLoader
    {
        public static List<Spell> LoadSpellsFromJsonFile(string filePath)
        {
            DebugLogger.Log();
            return LoadSpellsWithValidation(filePath).Spells;
        }

        public static SpellLoadResult LoadSpellsWithValidation(string filePath)
        {
            DebugLogger.Log();
            var result = new SpellLoadResult();

            string jsonData;
            try
            {
                jsonData = File.ReadAllText(filePath);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error reading spell file: {ex.Message}");
                return result;
            }

            List<Spell>? spells;
            try
            {
                spells = JsonConvert.DeserializeObject<List<Spell>>(jsonData);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error deserializing spells: {ex.Message}");
                return result;
            }

            if (spells == null)
            {
                Console.WriteLine("No spells loaded. Please check the JSON file format.");
                return result;
            }

            foreach (var spell in spells)
            {
                ValidateSpell(spell, result.Warnings);
            }

            result.Spells = spells;

            if (result.Warnings.Count > 0)
            {
                Console.WriteLine($"Spell loading: {result.TotalLoaded} spells loaded, {result.Warnings.Count} warnings, {result.IncompleteCount} incomplete skeletons.");
            }

            return result;
        }

        private static void ValidateSpell(Spell spell, List<SpellValidationWarning> warnings)
        {
            string name = string.IsNullOrWhiteSpace(spell.SpellName) ? "(unnamed)" : spell.SpellName;

            // Required fields
            if (string.IsNullOrWhiteSpace(spell.SpellName))
                warnings.Add(new SpellValidationWarning { SpellName = name, Field = "SpellName", Message = "Missing spell name" });

            if (string.IsNullOrWhiteSpace(spell.SpellClass))
                warnings.Add(new SpellValidationWarning { SpellName = name, Field = "ClassType", Message = "Missing class type" });

            // Range checks
            if (spell.Cooldown < 0)
                warnings.Add(new SpellValidationWarning { SpellName = name, Field = "Cooldown", Message = $"Negative cooldown: {spell.Cooldown}" });

            if (spell.ManaCost < 0)
                warnings.Add(new SpellValidationWarning { SpellName = name, Field = "ManaCost", Message = $"Negative mana cost: {spell.ManaCost}" });

            if (spell.AttackPowerModifier.HasValue && (spell.AttackPowerModifier < 0 || spell.AttackPowerModifier > 3.0f))
                warnings.Add(new SpellValidationWarning { SpellName = name, Field = "AttackPowerModifier", Message = $"Out of range (0-3.0): {spell.AttackPowerModifier}" });

            if (spell.SpellPowerModifier.HasValue && (spell.SpellPowerModifier < 0 || spell.SpellPowerModifier > 3.0f))
                warnings.Add(new SpellValidationWarning { SpellName = name, Field = "SpellPowerModifier", Message = $"Out of range (0-3.0): {spell.SpellPowerModifier}" });

            // Logical consistency
            if (spell.IsDamageOverTime && !spell.DotDamageDuration.HasValue)
                warnings.Add(new SpellValidationWarning { SpellName = name, Field = "DotDamageDuration", Message = "IsDamageOverTime is true but DotDamageDuration is missing" });

            if (spell.SpellIsBuff && !spell.BuffDuration.HasValue)
                warnings.Add(new SpellValidationWarning { SpellName = name, Field = "BuffDuration", Message = "SpellIsBuff is true but BuffDuration is missing" });

            if (spell.IsDebuff && !spell.DebuffDuration.HasValue)
                warnings.Add(new SpellValidationWarning { SpellName = name, Field = "DebuffDuration", Message = "IsDebuff is true but DebuffDuration is missing" });

            if (spell.IsHealOverTime && !spell.HotHealDuration.HasValue)
                warnings.Add(new SpellValidationWarning { SpellName = name, Field = "HotHealDuration", Message = "IsHealOverTime is true but HotHealDuration is missing" });

            // Skeleton detection
            if (string.IsNullOrWhiteSpace(spell.Description) && !spell.Damage.HasValue && !spell.HealAmount.HasValue)
                warnings.Add(new SpellValidationWarning { SpellName = name, Field = "(general)", Message = "Incomplete skeleton spell — missing description, damage, and healing" });
        }
    }
}
