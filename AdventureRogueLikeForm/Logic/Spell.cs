using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace AdventureRogueLikeForm.Logic
{
    [JsonConverter(typeof(StringEnumConverter))]
    public enum EffectType
    {
        [EnumMember(Value = "None")] None,
        [EnumMember(Value = "Damage")] Damage,
        [EnumMember(Value = "Heal")] Heal,
        [EnumMember(Value = "DamageOverTime")] DamageOverTime,
        [EnumMember(Value = "HealOverTime")] HealOverTime,
        [EnumMember(Value = "StatBuff")] StatBuff,
        [EnumMember(Value = "StatDebuff")] StatDebuff,
        [EnumMember(Value = "CrowdControl")] CrowdControl,
        [EnumMember(Value = "ResourceRestore")] ResourceRestore,
        [EnumMember(Value = "ExecuteBonus")] ExecuteBonus
    }

    [JsonConverter(typeof(StringEnumConverter))]
    public enum ConditionType
    {
        [EnumMember(Value = "None")] None,
        [EnumMember(Value = "TargetHpBelowPercent")] TargetHpBelowPercent,
        [EnumMember(Value = "CasterHpBelowPercent")] CasterHpBelowPercent,
        [EnumMember(Value = "TargetHasEffect")] TargetHasEffect,
        [EnumMember(Value = "CasterHasEffect")] CasterHasEffect,
        [EnumMember(Value = "RequiresCombo")] RequiresCombo
    }

    [JsonConverter(typeof(StringEnumConverter))]
    public enum TargetType
    {
        [EnumMember(Value = "Caster")] Caster,
        [EnumMember(Value = "Target")] Target,
        [EnumMember(Value = "Both")] Both
    }

    [JsonConverter(typeof(StringEnumConverter))]
    public enum MagnitudeType
    {
        [EnumMember(Value = "Flat")] Flat,
        [EnumMember(Value = "Percent")] Percent
    }

    [JsonConverter(typeof(StringEnumConverter))]
    public enum StackingRule
    {
        [EnumMember(Value = "Refresh")] Refresh,
        [EnumMember(Value = "Additive")] Additive,
        [EnumMember(Value = "NonStacking")] NonStacking,
        [EnumMember(Value = "Replace")] Replace
    }

    public class SpellEffectData
    {
        public EffectType EffectType { get; set; } = EffectType.None;
        public TargetType Target { get; set; } = TargetType.Caster;
        public string Stat { get; set; } = string.Empty;
        public float Magnitude { get; set; }
        public MagnitudeType MagnitudeType { get; set; } = MagnitudeType.Percent;
        public int DurationTurns { get; set; }
        public StackingRule StackingRule { get; set; } = StackingRule.Refresh;
    }

    public class SpellConditionData
    {
        public ConditionType ConditionType { get; set; } = ConditionType.None;
        public TargetType Target { get; set; } = TargetType.Target;
        public string Stat { get; set; } = string.Empty;
        public MagnitudeType MagnitudeType { get; set; } = MagnitudeType.Percent;
        public float Value { get; set; }
        public string Description { get; set; } = string.Empty;
    }

    public class Spell
    {
        // Core metadata
        public string SpellId { get; set; } = default!;
        public string SpellName { get; set; } = default!;

        [JsonProperty("ClassType")]
        public string SpellClass { get; set; } = default!;

        public string SpellRange { get; set; } = default!;
        public int Cooldown { get; set; }
        public int ManaCost { get; set; }
        public string ResourceType { get; set; } = "Mana";

        // Optional metadata still used by UI/loader.
        public string SpellType { get; set; } = default!;
        public string Description { get; set; } = default!;
        public bool IsBlockable { get; set; }
        public bool IsDodgeable { get; set; }
        public bool PiercesArmor { get; set; }
        public bool SpellConnected { get; set; }

        // New behavior model.
        public List<SpellEffectData> Effects { get; set; } = new();
        public List<SpellConditionData> Conditions { get; set; } = new();

        // Legacy behavior fields. New spells should use Effects/Conditions.
        [Obsolete("Use Effects instead.")] public int? Damage { get; set; }
        [Obsolete("Use Effects instead.")] public float ScalingModifier { get; set; } = 0.5f;
        [Obsolete("Use Effects instead.")] public bool IsDamageOverTime { get; set; }
        [Obsolete("Use Effects instead.")] public int? DotDamageDuration { get; set; }
        [Obsolete("Use Effects instead.")] public int? HealAmount { get; set; }
        [Obsolete("Use Effects instead.")] public bool IsHealOverTime { get; set; }
        [Obsolete("Use Effects instead.")] public int? HotHealDuration { get; set; }
        [Obsolete("Use Effects instead.")] public bool SpellIsBuff { get; set; }
        [Obsolete("Use Effects instead.")] public int? BuffDuration { get; set; }
        [Obsolete("Use Effects instead.")] public int? BuffDamPercent { get; set; }
        [Obsolete("Use Effects instead.")] public int? BuffPercentHaste { get; set; }
        [Obsolete("Use Effects instead.")] public int? BuffPercentHealth { get; set; }
        [Obsolete("Use Effects instead.")] public int? BuffPercentDodge { get; set; }
        [Obsolete("Use Effects instead.")] public int? BuffPercentBlock { get; set; }
        [Obsolete("Use Effects instead.")] public int? BuffPercentSpeed { get; set; }
        [Obsolete("Use Effects instead.")] public int? BuffPercentArmor { get; set; }
        [Obsolete("Use Effects instead.")] public int? BuffPercentParry { get; set; }
        [Obsolete("Use Effects instead.")] public int? BuffPercentCrit { get; set; }
        [Obsolete("Use Effects instead.")] public int? BuffPercentVersatility { get; set; }
        [Obsolete("Use Effects instead.")] public string CrowdControlEffect { get; set; } = default!;
        [Obsolete("Use Effects instead.")] public int? CrowdControlDuration { get; set; }

        public bool HasSecondaryEffect { get; set; }
        public double BaseSecondaryProcChance { get; set; }
        public int UnlockLevel { get; set; } = 1;

        public Spell()
        {
            DebugLogger.Log();
        }

        public string GetStableKey()
        {
            DebugLogger.Log();
            return SpellId;
        }

        public override string ToString()
        {
            DebugLogger.Log();
            return $"Spell Name: {SpellName}\nType: {SpellType}\nRange: {SpellRange}\nDescription: {Description}\nCooldown: {Cooldown} turns";
        }
    }
}
