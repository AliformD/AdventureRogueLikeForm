using Newtonsoft.Json;
using System;

namespace AdventureRogueLike.Spells
{
    public class Spell
    {
        // General spell properties
        public string SpellName { get; set; }
        [JsonProperty("ClassType")]
        public string SpellClass { get; set; }
        public string SpellType { get; set; }
        public string SpellRange { get; set; } // Melee or Ranged
        public string Description { get; set; }
        public int Cooldown { get; set; }
        public bool IsBlockable { get; set; }
        public bool IsDodgeable { get; set; }
        public bool PiercesArmor { get; set; }
        public bool SpellConnected { get; set; }
        public string ResourceType { get; set; }

        // Damage, healing, and CC components
        public int? Damage { get; set; }  // Nullable int for damage (optional)
        public bool IsDamageOverTime { get; set; }  // Flag for DoT  
        public int? DotDamageDuration { get; set; }  // Duration in turns for DoT
        public int? HealAmount { get; set; }  // Nullable int for healing (optional)
        public bool IsHealOverTime { get; set; }  // Flag for HoT  
        public int? HotHealDuration { get; set; }  // Duration in turns for HoT

        // Buffs for Caster or Target
        public bool SpellIsBuff { get; set; }
        public int? BuffDuration { get; set; }
        public int? BuffDamPercent { get; set; }
        public int? BuffPercentHaste { get; set; }
        public int? BuffPercentHealth { get; set; }
        public int? BuffPercentDodge { get; set; }
        public int? BuffPercentSpeed { get; set; }
        public int? BuffPercentArmor { get; set; }
        public int? BuffPercentParry { get; set; }
        public int? BuffPercentCrit { get; set; }
        public int? BuffPercentVersatility { get; set; }

        public string CrowdControlEffect { get; set; }  // Example: "Stun", "Fear", etc.
        public int? CrowdControlDuration { get; set; }  // Duration in turns for CC

        // Minimum character level required to unlock / display this spell
        public int UnlockLevel { get; set; } = 1;

        // Constructor
        public Spell()
        {
            // Default values can be set here if necessary
        }

        // Override ToString to display spell details
        public override string ToString()
        {
            string spellInfo = $"Spell Name: {SpellName}\n" +
                               $"Type: {SpellType}\n" +
                               $"Range: {SpellRange}\n" +
                               $"Description: {Description}\n" +
                               $"Cooldown: {Cooldown} turns\n" +
                               $"Blockable: {IsBlockable}\n" +
                               $"Dodgeable: {IsDodgeable}\n" +
                               $"Pierces Armor: {PiercesArmor}";

            if (Damage.HasValue && Damage.Value > 0)
            {
                spellInfo += IsDamageOverTime && DotDamageDuration.HasValue
                    ? $"\nDamage: {Damage.Value} over {DotDamageDuration.Value} turns"
                    : $"\nDamage: {Damage.Value}";
            }

            if (HealAmount.HasValue && HealAmount.Value > 0)
                {
                spellInfo += IsHealOverTime && HotHealDuration.HasValue
                    ? $"\nHeals: {HealAmount.Value} over {HotHealDuration.Value} turns"
                    : $"\nHeals: {HealAmount.Value} HP";
            }

            if (!string.IsNullOrEmpty(CrowdControlEffect) && CrowdControlDuration.HasValue)
            {
                spellInfo += $"\nCrowd Control: {CrowdControlEffect} for {CrowdControlDuration.Value} turns";
            }

            if (SpellIsBuff)
            {
                spellInfo += $"\nBuff Duration: {BuffDuration} turns\n" +
                             $"Buff Damage Percent: {BuffDamPercent}%\n" +
                             $"Buff Haste Percent: {BuffPercentHaste}%\n" +
                             $"Buff Health Percent: {BuffPercentHealth}%\n" +
                             $"Buff Dodge Percent: {BuffPercentDodge}%\n" +
                             $"Buff Speed Percent: {BuffPercentSpeed}%\n" +
                             $"Buff Armor Percent: {BuffPercentArmor}%\n" +
                             $"Buff Parry Percent: {BuffPercentParry}%\n" +
                             $"Buff Crit Percent: {BuffPercentCrit}%\n" +
                             $"Buff Versatility Percent: {BuffPercentVersatility}%";
            }

            return spellInfo;
        }
    }
}
