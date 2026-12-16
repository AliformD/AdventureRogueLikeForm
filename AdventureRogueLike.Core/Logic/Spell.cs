using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using System;
using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>The magic school of a spell, like in WoW. Silence and interrupts check this.</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public enum SpellSchool { Physical, Holy, Fire, Nature, Frost, Shadow, Arcane }

    /// <summary>
    /// What kind of ability this is. Silence and interrupts only stop Spells.
    /// Physical abilities (weapon strikes, Monk punches and kicks) still work while silenced.
    /// </summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public enum AbilityKind { Spell, Physical }

    /// <summary>What kind of damage over time an ability leaves behind.</summary>
    public enum DotKind { None, Magic, Bleed, Poison }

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

    /// <summary>
    /// A bonus a spell gets when the target has a certain status, e.g. Shatter:
    /// Ice Lance always crits a Frozen target. Checked on every cast.
    /// </summary>
    public class SpellBonusData
    {
        /// <summary>"CritIfTargetHas" or "DamageIfTargetHas".</summary>
        public string BonusType { get; set; } = "";
        /// <summary>An effect name on the target (e.g. "Flameshock"), or a CC family (e.g. "Freeze").</summary>
        public string TargetStatus { get; set; } = "";
        /// <summary>CritIfTargetHas: extra crit damage in %. DamageIfTargetHas: extra damage in %.</summary>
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

        /// <summary>True for spells only a talent gives (Data/talent_spells.json): never sold in the shop.</summary>
        [JsonProperty("talentGranted")]
        public bool TalentGranted { get; set; }

        /// <summary>Id of the talent that gives this spell (talent spells only).</summary>
        [JsonProperty("grantedBy")]
        public string? GrantedBy { get; set; }
        public string SpellType { get; set; } = default!;
        public string SpellRange { get; set; } = default!; // Melee or Ranged
        /// <summary>Spell school (Fire, Frost, Shadow…). Physical for weapon attacks.</summary>
        public SpellSchool School { get; set; } = SpellSchool.Physical;
        public string Description { get; set; } = default!;
        public int Cooldown { get; set; }
        public int ManaCost { get; set; }

        /// <summary>Alias for ManaCost — generic name for the resource cost of this spell.</summary>
        [JsonIgnore]
        public int ResourceCost { get => ManaCost; set => ManaCost = value; }
        public bool IsBlockable { get; set; }
        public bool IsDodgeable { get; set; }
        public bool PiercesArmor { get; set; }
        /// <summary>
        /// True if this spell targets only the caster (heals, buffs, self-restoration).
        /// Spells with this flag will never miss — the hit roll is skipped entirely.
        /// </summary>
        public bool IsSelfCast { get; set; }
        public bool CanSpellMiss { get; set; } = true;  // False = guaranteed hit (e.g. OverPower)
        public bool CanBeParried { get; set; }
        public bool SpellConnected { get; set; }
        public string ResourceType { get; set; } = default!;

        // Damage, healing, and CC components
        public int? Damage { get; set; }  // Nullable int for damage (optional)
        public float ScalingModifier { get; set; } = 0.5f; // Legacy fallback — prefer AttackPowerModifier / SpellPowerModifier
        public float? AttackPowerModifier { get; set; }  // AP scaling (0–1.5), used for physical spells
        public float? SpellPowerModifier { get; set; }   // SP scaling (0–1.5), used for magic spells
        public bool IsDamageOverTime { get; set; }  // Flag for DoT
        public int? DotDamageDuration { get; set; }  // Duration in turns for DoT
        public int? DotDamage { get; set; }           // Per-tick DoT damage (separate from base Damage)
        public float? DotDamageAPModifier { get; set; } // AP scaling for DoT ticks
        public float? DotDamageSPModifier { get; set; } // SP scaling for DoT ticks
        public bool IsDotStackable { get; set; }        // Can the DoT stack?
        public int? MaxDotStackSize { get; set; }       // Max DoT stacks
        public bool DotRampsEachTick { get; set; }      // DoT gains a stack every tick (e.g. Bane of Agony); damage = per-tick × stacks
        public int? DotBonusPerOtherDotPercent { get; set; } // Haunt: each tick +X% for every other DoT on the target
        public bool DotBurstsAtEnd { get; set; }        // Doom: no damage while ticking, one big hit when it ends
        public float DotBurstMultiplier { get; set; } = 1.5f; // Doom's big hit = per-tick × duration × this
        public int? HealAmount { get; set; }  // Nullable int for healing (optional)
        public int? HealPercentMaxHp { get; set; }  // Heal as % of caster max HP (e.g. 50 = 50%)
        public bool IsHealOverTime { get; set; }  // Flag for HoT
        /// <summary>Pure heal over time (Rejuvenation): no instant heal, healAmount is spread over the rounds.</summary>
        public bool HealOverTimeOnly { get; set; }
        public int? HotHealDuration { get; set; }  // Duration in turns for HoT

        // Buffs for Caster or Target
        public bool SpellIsBuff { get; set; }
        public string BuffEffectName { get; set; }  // Optional override for the ActiveEffect name (defaults to SpellName)
        public int? BuffDuration { get; set; }
        public int? BuffDamPercent { get; set; }
        public int? BuffPercentHaste { get; set; }
        public int? BuffPercentHealth { get; set; }
        public int? BuffPercentDodge { get; set; }
        public int? BuffPercentBlock { get; set; }
        /// <summary>
        /// Which damage buffDamPercent raises. Not set = physical damage only (old behaviour).
        /// Set to a school (Fire, Holy...) to raise that school only.
        /// </summary>
        public SpellSchool? BuffSchool { get; set; }
        /// <summary>When true, buffDamPercent raises all your damage, whatever the school.</summary>
        public bool BuffAllDamage { get; set; }
        /// <summary>Costs you this % of your max HP when cast (Life Tap). You are never killed by it.</summary>
        public int? SelfDamagePercentMaxHp { get; set; }
        /// <summary>Adds this many turns to every damage-over-time effect you have on the target (Drain Soul).</summary>
        public int? ExtendsDotsByTurns { get; set; }
        /// <summary>Takes this much of the target's resource (its 100 point pool) away (Drain Mana).</summary>
        public int? DrainsEnemyResource { get; set; }
        /// <summary>Debuff only: the target deals this % more damage. Negative = less (Curse of Weakness).</summary>
        public int? DebuffDamageDealtPercent { get; set; }
        /// <summary>Removes up to this many beneficial effects from the target (Spell Steal, Purge).</summary>
        public int? DispelsEnemyBuffs { get; set; }
        /// <summary>Damage you take while the buff lasts, in %. Negative = less damage (-50 = half, -100 = none).</summary>
        public int? BuffDamageTakenPercent { get; set; }
        /// <summary>Shield: absorbs this much damage while the buff lasts (needs spellIsBuff and buffDuration).</summary>
        public int? AbsorbAmount { get; set; }
        /// <summary>Shield size as % of the caster's max HP (added to AbsorbAmount).</summary>
        public int? AbsorbPercentMaxHp { get; set; }
        /// <summary>Shield size as % of the caster's max mana/resource (added to AbsorbAmount).</summary>
        public int? AbsorbPercentMaxMana { get; set; }
        /// <summary>Gives back this % of the caster's max mana/resource when cast.</summary>
        public int? RestoreResourcePercent { get; set; }
        /// <summary>When true, casting this resets all your other spell cooldowns.</summary>
        public bool ResetsCooldowns { get; set; }
        public int? BuffPercentSpeed { get; set; }
        public int? BuffPercentArmor { get; set; }
        public int? BuffPercentParry { get; set; }
        public int? BuffPercentCrit { get; set; }
        public int? BuffPercentVersatility { get; set; }
        public int? BuffSpiritRating { get; set; }
        public int? BuffLeech { get; set; }
        public int? BuffMastery { get; set; }
        public bool IsBuffStackable { get; set; }
        public int? BuffStackSizeMax { get; set; }
       
        /// <summary>
        /// When true the spell always executes in Phase 1 (before the enemy), regardless of speed.
        /// Used by Raging Blow.
        /// </summary>
        public bool StrikesFirst { get; set; }

        /// <summary>
        /// When true, casting this spell removes all CC effects currently on the caster.
        /// Used by Charge.
        /// </summary>
        public bool RemovesOwnCC { get; set; }

        // ── Druid shapeshift forms, combo points and slow casts (2026-12-16) ──
        /// <summary>
        /// The form you must be in to use this: "Caster", "Bear", "Cat", "Moonkin", "Any", or "Bear or Cat".
        /// Empty for every non-Druid spell. Picking a spell for another form shifts you first, in the same round.
        /// </summary>
        public string? RequiredForm { get; set; }

        /// <summary>Form spells (Bear Form, Cat Form...): casting it only changes your form.</summary>
        public string? ShiftsToForm { get; set; }

        /// <summary>A slow cast (Starfire, Healing Touch): you always act after the enemy this round.</summary>
        public bool ActsLast { get; set; }

        /// <summary>Builders (Claw, Shred...): combo points gained when the attack hits (max 5).</summary>
        public int? ComboPointsGenerated { get; set; }

        /// <summary>Finishers (Rip, Ferocious Bite): need at least 1 combo point and spend them all on a hit.</summary>
        public bool SpendsComboPoints { get; set; }
        /// <summary>Finisher hit: extra base damage for each combo point spent.</summary>
        public int? DamagePerComboPoint { get; set; }
        /// <summary>Finisher hit: extra attack power scaling for each combo point spent.</summary>
        public float? AttackPowerPerComboPoint { get; set; }
        /// <summary>Finisher DoT (Rip): extra damage per round for each combo point spent.</summary>
        public int? DotDamagePerComboPoint { get; set; }
        /// <summary>Finisher DoT (Rip): extra attack power scaling per round for each combo point spent.</summary>
        public float? DotAttackPowerPerComboPoint { get; set; }

        /// <summary>Openers (Ravage, Pounce): only in the first round of a fight, while you are still hidden.</summary>
        public bool OpenerOnly { get; set; }

        /// <summary>Thorns: while this buff lasts, an enemy that hits you in melee takes this much Nature damage.</summary>
        public int? ThornsDamage { get; set; }
        /// <summary>Thorns: spell power scaling of that damage.</summary>
        public float? ThornsSpellPowerModifier { get; set; }

        /// <summary>Removes damage over time effects of this kind from you ("Poison", "Magic", "Bleed").</summary>
        public string? CleansesDotKind { get; set; }

        public string CrowdControlEffect { get; set; } = default!;  // Example: "Stun", "Fear", etc.
        public int? CrowdControlDuration { get; set; }  // Duration in turns for CC
        public int? CrowdControlChance { get; set; }    // 0-100. When set, the CC only lands on a successful roll (e.g. Ice Lance 20%)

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
        public string SecondaryEffectCondition { get; set; }  // Freeform text describing secondary trigger
        public double? SecondaryEffectChance { get; set; }    // Explicit percentage (0-100)

        // Freeform spell condition (from spreadsheet — coexists with structured Conditions list)
        public string SpellCondition { get; set; }            // e.g. "Enemy is below 35% HP"
        public double? SpellConditionFrequency { get; set; }  // Percentage chance (0-100)

        // ── Debuff system ────────────────────────────────────────────────
        public bool IsDebuff { get; set; }
        public string DebuffName { get; set; }             // e.g. "Trauma", "Deep Wounds"
        public int? DebuffDuration { get; set; }           // Duration in turns
        public string DebuffEffects { get; set; }          // Text description of debuff effects
        public bool IsDebuffStackable { get; set; }
        public int? DebuffStackSizeMax { get; set; }
        public float? DebuffMagnitude { get; set; }  // e.g. 50 = 50% more damage taken
        public SpellSchool? DebuffSchool { get; set; }       // Set = the debuff only raises damage of this school (Brittle: Frost)
        public float? DebuffApplicationChance { get; set; }  // 0-100; if set, debuff only applies on a successful roll

        // Data-driven hooks for future flexible spell effects/requirements.
        // Combat logic now evaluates Conditions, and passive modifiers can react to combat events.
        public List<SpellEffectData> Effects { get; set; } = new List<SpellEffectData>();
        public List<SpellConditionData> Conditions { get; set; } = new List<SpellConditionData>();
        public List<SpellPassiveModifierData> PassiveModifiers { get; set; } = new List<SpellPassiveModifierData>();
        public List<SpellBonusData> Bonuses { get; set; } = new List<SpellBonusData>();

        // Minimum character level required to unlock / display this spell
        public int UnlockLevel { get; set; } = 1;

        // ── Talent changes (set on the fight's copy of the spell by TalentCombat, never saved) ──
        /// <summary>Extra % damage from talents on direct hits.</summary>
        [JsonIgnore] public double TalentDamagePct { get; set; }
        /// <summary>Extra % damage from talents on damage-over-time ticks.</summary>
        [JsonIgnore] public double TalentDotDamagePct { get; set; }
        /// <summary>Extra % healing from talents.</summary>
        [JsonIgnore] public double TalentHealPct { get; set; }
        /// <summary>Extra crit chance from talents, in % points.</summary>
        [JsonIgnore] public double TalentCritPct { get; set; }
        /// <summary>Extra crit damage from talents, in % (added to the crit multiplier: 50 = x1.5 becomes x2.0).</summary>
        [JsonIgnore] public double TalentCritDamagePct { get; set; }
        /// <summary>Extra hit chance from talents, in % points.</summary>
        [JsonIgnore] public double TalentHitPct { get; set; }

        /// <summary>A copy for one fight, so talents can change it without touching the spell book.</summary>
        public Spell CloneForCombat()
        {
            var copy = (Spell)MemberwiseClone();
            copy.Effects = Effects.Select(e => new SpellEffectData
            {
                EffectType = e.EffectType, Target = e.Target, Stat = e.Stat, Magnitude = e.Magnitude,
                MagnitudeType = e.MagnitudeType, DurationTurns = e.DurationTurns, StackingRule = e.StackingRule,
            }).ToList();
            copy.Conditions = new List<SpellConditionData>(Conditions);
            copy.PassiveModifiers = new List<SpellPassiveModifierData>(PassiveModifiers);
            copy.Bonuses = new List<SpellBonusData>(Bonuses);
            return copy;
        }

        // Constructor
        public Spell()
        {
            DebugLogger.Log();


        }

        /// <summary>
        /// True for a melee attack that needs you to reach the target.
        /// A rooted player can't use these. Melee buffs and totems still work.
        /// </summary>
        // ── Ability tags (Work Notes 10 + 11) ────────────────────────────
        // Most abilities get their tags worked out from their school and class.
        // spells.json can set "abilityKind" / "usesWeapon" to override that.

        /// <summary>Optional override from spells.json. Leave out to work it out from the school.</summary>
        [JsonProperty("abilityKind")]
        public AbilityKind? AbilityKindOverride { get; set; }

        /// <summary>Optional override from spells.json. Leave out to work it out from kind and class.</summary>
        [JsonProperty("usesWeapon")]
        public bool? UsesWeaponOverride { get; set; }

        /// <summary>Classes whose physical attacks are punches and kicks, so Disarm does nothing to them.</summary>
        private static readonly HashSet<string> UnarmedClasses = new(StringComparer.OrdinalIgnoreCase) { "Monk", "Druid" };

        /// <summary>Spell (silence and interrupts stop it) or Physical (they don't). Physical school = Physical.</summary>
        [JsonIgnore]
        public AbilityKind Kind =>
            AbilityKindOverride ?? (School == SpellSchool.Physical ? AbilityKind.Physical : AbilityKind.Spell);

        /// <summary>True for a cast spell: Silence stops it and an interrupt can lock out its school.</summary>
        [JsonIgnore]
        public bool IsSpellCast => Kind == AbilityKind.Spell;

        /// <summary>
        /// True when the ability is done with a weapon, so Disarm weakens it.
        /// Monk punches and kicks, spells and self buffs don't use a weapon.
        /// </summary>
        [JsonIgnore]
        public bool UsesWeapon =>
            UsesWeaponOverride ??
            (Kind == AbilityKind.Physical &&
             !UnarmedClasses.Contains(SpellClass ?? "") &&
             !string.Equals(SpellRange, "Self", StringComparison.OrdinalIgnoreCase) &&
             !IsSelfCast);

        /// <summary>Bleed (physical), Poison, or Magic damage over time; None if it has no DoT.</summary>
        [JsonIgnore]
        public DotKind DotType =>
            !IsDamageOverTime ? DotKind.None
            : (SpellName ?? "").Contains("Poison", StringComparison.OrdinalIgnoreCase) ? DotKind.Poison
            : Kind == AbilityKind.Physical ? DotKind.Bleed
            : DotKind.Magic;

        /// <summary>Short tag line for tooltips, e.g. "Physical · Weapon · Bleed" or "Spell · Fire".</summary>
        [JsonIgnore]
        public string TagLine
        {
            get
            {
                var tags = new List<string>();
                if (Kind == AbilityKind.Physical)
                {
                    tags.Add("Physical");
                    tags.Add(UsesWeapon ? "Weapon" : "Non-weapon");
                    if (School != SpellSchool.Physical) tags.Add(School.ToString());
                }
                else
                {
                    tags.Add("Spell");
                    tags.Add(School.ToString());
                }
                if (DotType != DotKind.None) tags.Add(DotType == DotKind.Magic ? "Damage over time" : DotType.ToString());
                return string.Join(" · ", tags);
            }
        }

        [JsonIgnore]
        public bool IsMeleeAttack =>
            string.Equals(SpellRange, "Melee", StringComparison.OrdinalIgnoreCase) &&
            !IsSelfCast &&
            ((Damage ?? 0) > 0 || string.Equals(SpellType, "Damage", StringComparison.OrdinalIgnoreCase) ||
             !string.IsNullOrEmpty(CrowdControlEffect));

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
                               $"Cooldown: {Cooldown} rounds\n" +
                               $"Blockable: {IsBlockable}\n" +
                               $"Dodgeable: {IsDodgeable}\n" +
                               $"Pierces Armor: {PiercesArmor}";

            if (Damage.HasValue && Damage.Value > 0)
            {
                spellInfo += IsDamageOverTime && DotDamageDuration.HasValue
                    ? $"\nDamage: {Damage.Value} over {DotDamageDuration.Value} rounds"
                    : $"\nDamage: {Damage.Value}";
            }

            if (HealAmount.HasValue && HealAmount.Value > 0)
                {
                spellInfo += IsHealOverTime && HotHealDuration.HasValue
                    ? $"\nHeals: {HealAmount.Value} over {HotHealDuration.Value} rounds"
                    : $"\nHeals: {HealAmount.Value} HP";
            }

            if (!string.IsNullOrEmpty(CrowdControlEffect) && CrowdControlDuration.HasValue)
            {
                spellInfo += $"\nCrowd Control: {CrowdControlEffect} for {CrowdControlDuration.Value} rounds";
            }

            if (SpellIsBuff)
            {
                spellInfo += $"\nBuff Duration: {BuffDuration} rounds\n" +
                             $"Buff Damage Percent: {BuffDamPercent}%\n" +
                             $"Buff Haste Percent: {BuffPercentHaste}%\n" +
                             $"Buff Health Percent: {BuffPercentHealth}%\n" +
                             $"Buff Dodge Percent: {BuffPercentDodge}%\n" +
                             $"Buff Speed Percent: {BuffPercentSpeed}%\n" +
                             $"Buff Armor Percent: {BuffPercentArmor}%\n" +
                             $"Buff Parry Percent: {BuffPercentParry}%\n" +
                             $"Buff Crit Percent: {BuffPercentCrit}%\n" +
                             $"Buff Versatility Percent: {BuffPercentVersatility}%\n" +
                             $"Buff Spirit Rating: {BuffSpiritRating}\n" +
                             $"Buff Leech: {BuffLeech}\n" +
                             $"Buff Mastery: {BuffMastery}";
            }

            return spellInfo;
        }
    }
}
