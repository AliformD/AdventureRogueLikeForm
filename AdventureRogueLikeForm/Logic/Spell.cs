using Newtonsoft.Json;
using System;
using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic
{
    public class SpellEffectData
    {
        public string EffectType { get; set; } = ""; // e.g. StatBuff, StatDebuff, ExecuteBonus, ResourceRestore
        public string Target { get; set; } = "Caster"; // Caster or Target
        public string Stat { get; set; } = ""; // e.g. AttackPower, SpellPower, Speed, Mana, Armor
        public float Magnitude { get; set; }
        public string MagnitudeType { get; set; } = "Percent"; // Flat or Percent
        public int DurationTurns { get; set; }
        public string StackingRule { get; set; } = "Refresh"; // Refresh, Additive, NonStacking
    }

    public class SpellConditionData
    {
        public string ConditionType { get; set; } = ""; // e.g. TargetHpBelowPercent
        public float Value { get; set; }
        public string Description { get; set; } = "";
    }

    public class SpellPassiveModifierData
    {
        public string Name { get; set; } = "";
        public string TriggerEventType { get; set; } = "";
        public float ProcChance { get; set; } = 1.0f;
        public bool ConsumeStack { get; set; }
        public int RefreshDurationTurns { get; set; }
        public int ReduceCooldownTurns { get; set; }
        public string TargetSpellId { get; set; } = "";
    }

    public class Spell
    {
        // Stable identifier for save/load.
        // If missing in JSON we fall back to Class:SpellName key.
        public string SpellId { get; set; } = string.Empty;

        // General spell properties
        public string SpellName { get; set; } = default!;
        [JsonProperty("ClassType")]
        public string SpellClass { get; set; } = default!;
        public string SpellType { get; set; } = default!;
        public string SpellRange { get; set; } = default!; // Melee or Ranged
        public string Description { get; set; } = default!;
        public int Cooldown { get; set; }
        public int ManaCost { get; set; }
        public bool IsBlockable { get; set; }
        public bool IsDodgeable { get; set; }
        public bool PiercesArmor { get; set; }
        /// <summary>
        /// True if this spell targets only the caster (heals, buffs, self-restoration).
        /// Spells with this flag will never miss — the hit roll is skipped entirely.
        /// </summary>
        public bool IsSelfCast { get; set; }
        public bool SpellConnected { get; set; }
        public string ResourceType { get; set; } = default!;

        // Damage, healing, and CC components
        public int? Damage { get; set; }  // Nullable int for damage (optional)
        public float ScalingModifier { get; set; } = 0.5f; // 0 < modifier <= 1.5; scales with SpellPower or AttackPower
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
        public int? BuffPercentBlock { get; set; }
        public int? BuffPercentSpeed { get; set; }
        public int? BuffPercentArmor { get; set; }
        public int? BuffPercentParry { get; set; }
        public int? BuffPercentCrit { get; set; }
        public int? BuffPercentVersatility { get; set; }

        public string CrowdControlEffect { get; set; } = default!;  // Example: "Stun", "Fear", etc.
        public int? CrowdControlDuration { get; set; }  // Duration in turns for CC

        // ── Secondary effect / mastery ────────────────────────────────────
        /// <summary>
        /// True if this spell has a secondary proc effect that mastery can enhance.
        /// Mastery logic (CombatStatScaler.GetFinalMasteryProcChance) must ONLY be
        /// called for spells where this is true.
        /// </summary>
        public bool HasSecondaryEffect { get; set; }

        /// <summary>
        /// The spell's base chance to trigger its secondary effect (0.0–1.0 decimal),
        /// before mastery bonus is applied.
        /// Only meaningful when HasSecondaryEffect == true.
        /// </summary>
        public double BaseSecondaryProcChance { get; set; }

        // Data-driven hooks for future flexible spell effects/requirements.
        // Combat logic now evaluates Conditions, and passive modifiers can react to combat events.
        public List<SpellEffectData> Effects { get; set; } = new List<SpellEffectData>();
        public List<SpellConditionData> Conditions { get; set; } = new List<SpellConditionData>();
        public List<SpellPassiveModifierData> PassiveModifiers { get; set; } = new List<SpellPassiveModifierData>();

        // Minimum character level required to unlock / display this spell
        public int UnlockLevel { get; set; } = 1;

        // Constructor
        public Spell()
        {
            DebugLogger.Log();
            // Default values can be set here if necessary

             /*
                    Need to add spell attributes
                     1.SpelliD
                     2. Base Dot Damage per turn
                     3. Dot Duration
                    4.Spell Effect Dependency
                    5.GuarenteedCrit? (LavaBurst)
                    6.Spell Combo(amount of consecutive Casts)
                    7. Conditional BaseDamag
                    8. Channeled Spell Concept
                    9.Echo'ing spells (Shaman)
                    10.[Wound] reduced healing recieved
                    11.Priority
                    12. Reduce Armor/Block
                    13. Never Miss Spells
                    14. Conditional spell usage (after block,dodge,parry)
                    15.Conditoin Enemy Hp
                    16. Spell types: Ranged,melee, Crowd Control, DOt, Hot
                    17.Spell Schools: Fire, Ice,Earth, Magic, Holy, UNholy, Nature,Curse, Shadow, Fel
                    18. Spell Reflect? 

                    */


        }

        public string GetStableKey()
        {
            DebugLogger.Log();
            if (!string.IsNullOrWhiteSpace(SpellId)) return SpellId;
            return $"{SpellClass}:{SpellName}";
        }

        // Override ToString to display spell details
        public override string ToString()
        {
            DebugLogger.Log();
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
