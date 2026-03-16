using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace AdventureRogueLikeForm.Logic
{
    public class SpellLoader
    {
        public static List<Spell> LoadSpellsFromJsonFile(string filePath)
        {
            DebugLogger.Log();
            string jsonData = File.ReadAllText(filePath);

            try
            {
                List<Spell>? spells = JsonConvert.DeserializeObject<List<Spell>>(jsonData);
                if (spells == null)
                {
                    Console.WriteLine("No spells loaded. Please check the JSON file format.");
                    return new List<Spell>();
                }

                MigrateLegacyFields(spells);
                ValidateSpellIds(spells, filePath);
                return spells;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading spells: {ex.Message}");
                return new List<Spell>();
            }
        }

        private static void MigrateLegacyFields(List<Spell> spells)
        {
            foreach (Spell spell in spells)
            {
                spell.Effects ??= new List<SpellEffectData>();
                spell.Conditions ??= new List<SpellConditionData>();

#pragma warning disable CS0618
                if (spell.Effects.Count == 0)
                {
                    if (spell.Damage.HasValue && spell.Damage.Value > 0)
                    {
                        spell.Effects.Add(new SpellEffectData
                        {
                            EffectType = spell.IsDamageOverTime ? EffectType.DamageOverTime : EffectType.Damage,
                            Target = TargetType.Target,
                            Stat = "Health",
                            Magnitude = spell.Damage.Value,
                            MagnitudeType = MagnitudeType.Flat,
                            DurationTurns = spell.IsDamageOverTime ? Math.Max(1, spell.DotDamageDuration ?? 1) : 0,
                            StackingRule = StackingRule.Refresh
                        });
                    }

                    if (spell.HealAmount.HasValue && spell.HealAmount.Value > 0)
                    {
                        spell.Effects.Add(new SpellEffectData
                        {
                            EffectType = spell.IsHealOverTime ? EffectType.HealOverTime : EffectType.Heal,
                            Target = TargetType.Caster,
                            Stat = "Health",
                            Magnitude = spell.HealAmount.Value,
                            MagnitudeType = MagnitudeType.Flat,
                            DurationTurns = spell.IsHealOverTime ? Math.Max(1, spell.HotHealDuration ?? 1) : 0,
                            StackingRule = StackingRule.Refresh
                        });
                    }

                    if (!string.IsNullOrWhiteSpace(spell.CrowdControlEffect) && spell.CrowdControlDuration.HasValue)
                    {
                        spell.Effects.Add(new SpellEffectData
                        {
                            EffectType = EffectType.CrowdControl,
                            Target = TargetType.Target,
                            Stat = spell.CrowdControlEffect,
                            Magnitude = 1,
                            MagnitudeType = MagnitudeType.Flat,
                            DurationTurns = Math.Max(1, spell.CrowdControlDuration.Value),
                            StackingRule = StackingRule.Refresh
                        });
                    }

                    AddLegacyBuffEffect(spell, spell.BuffDamPercent, "Damage");
                    AddLegacyBuffEffect(spell, spell.BuffPercentHaste, "Haste");
                    AddLegacyBuffEffect(spell, spell.BuffPercentHealth, "Health");
                    AddLegacyBuffEffect(spell, spell.BuffPercentDodge, "Dodge");
                    AddLegacyBuffEffect(spell, spell.BuffPercentBlock, "Block");
                    AddLegacyBuffEffect(spell, spell.BuffPercentSpeed, "Speed");
                    AddLegacyBuffEffect(spell, spell.BuffPercentArmor, "Armor");
                    AddLegacyBuffEffect(spell, spell.BuffPercentParry, "Parry");
                    AddLegacyBuffEffect(spell, spell.BuffPercentCrit, "Crit");
                    AddLegacyBuffEffect(spell, spell.BuffPercentVersatility, "Versatility");
                }
#pragma warning restore CS0618
            }
        }

        private static void AddLegacyBuffEffect(Spell spell, int? value, string stat)
        {
            if (!value.HasValue || value.Value == 0)
            {
                return;
            }

#pragma warning disable CS0618
            spell.Effects.Add(new SpellEffectData
            {
                EffectType = value.Value > 0 ? EffectType.StatBuff : EffectType.StatDebuff,
                Target = TargetType.Caster,
                Stat = stat,
                Magnitude = value.Value,
                MagnitudeType = MagnitudeType.Percent,
                DurationTurns = Math.Max(1, spell.BuffDuration ?? 1),
                StackingRule = StackingRule.Refresh
            });
#pragma warning restore CS0618
        }

        private static void ValidateSpellIds(List<Spell> spells, string filePath)
        {
            foreach (Spell spell in spells)
            {
                if (string.IsNullOrWhiteSpace(spell.SpellId))
                {
                    throw new InvalidDataException($"Spell '{spell.SpellName}' is missing required SpellId in {filePath}.");
                }
            }

            List<string> duplicateIds = spells
                .GroupBy(s => s.SpellId, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToList();

            if (duplicateIds.Count > 0)
            {
                throw new InvalidDataException($"Duplicate SpellId entries in {filePath}: {string.Join(", ", duplicateIds)}");
            }
        }
    }
}
