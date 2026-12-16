using System;
using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic
{
    public class Character
    {
        // Game Stats
        public int Level { get; set; }
        public int startinglevel { get; set; }
        public int MaxLevel { get; set; }
        public string Name { get; set; } = default!;
        public string Description { get; set; } = default!;
        /// <summary>Unspent Talent Points (1 per level). Spent on the Talents screen.</summary>
        public int TalentPoints { get; set; }
        /// <summary>Talent id to ranks bought (see TalentLibrary). This is all a save keeps about talents.</summary>
        public Dictionary<string, int> TalentRanks { get; set; } = new();
        /// <summary>How many times talents were reset this run (the first reset is free, then gold doubles).</summary>
        public int TalentRespecs { get; set; }
        /// <summary>
        /// What stat talents add right now (stat name to amount), already included in the stats below.
        /// Worked out from <see cref="TalentRanks"/> by TalentEffects.RefreshStatLayer and never saved.
        /// </summary>
        public Dictionary<string, int> TalentStatLayer { get; set; } = new();
        /// <summary>Crafting materials (name to count), kept apart from the bag. See CraftingLibrary.</summary>
        public Dictionary<string, int> Materials { get; set; } = new();
        public int GoldCoins { get; set; }
        public int SilverCoins { get; set; }
        public int CopperCoins { get; set; }

        // Progression
        public int XP { get; set; }
        public int Experience { get => XP; set => XP = value; }
        public int XPToNextLevel { get; set; } = 100;

        // Inventory
        public int InventorySize { get; set; } = 54;
        public List<object> Bag { get; set; } = new List<object>();

        // ::  Combat stats  ::

        public int Hp { get; set; }
        public int MaxHp { get; set; }
        //              Resource (generic energy: Mana, Rage, Energy, Focus)
        public ResourceType ResourceType { get; set; } = ResourceType.Mana;
        public int Mana { get; set; }
        public int MaxMana { get; set; }
        public int ManaRegen { get; set; }
        public int HpRegen   { get; set; }
        public int Spirit    { get; set; }

        /// <summary>Display name for the character's resource type (e.g. "Mana", "Rage").</summary>
        public string ResourceName => ResourceType.ToString();

        // ── Raw rating stats (passed to CombatStatScaler to produce final percentages) ──
        //
        // These store raw integer ratings, NOT final percentages.
        // Use CombatStatScaler.Default.Get*() to convert a rating to its final value.
        //
        // Example:
        //   double dodgeChance = CombatStatScaler.Default.GetDodgeChance(Level, DodgeRating);
        //   // dodgeChance is now 0.0–0.35 decimal, safe to compare with _rng.NextDouble()

        public int Armor       { get; set; } // raw armor rating → physical mitigation via scaler
        public int DodgeRating { get; set; } // raw dodge rating → dodge chance via scaler
        public int ParryRating { get; set; } // raw parry rating → parry chance via scaler (physical only)
        public int Block       { get; set; } // raw block rating → block chance and block value (physical hits)
        public int MasteryRating    { get; set; } // raw mastery rating → proc chance bonus via scaler
        public int CritRating       { get; set; } // raw crit rating → crit chance via scaler
        public int CritEffectRating { get; set; } // raw crit effect rating → crit multiplier via scaler (1.50–2.75)
        public int HitRating        { get; set; } // raw hit rating → hit chance via scaler (floor 70%)
        public int Haste            { get; set; } // raw integer stat for turn-order (not a conversion stat)

        // Versatility: linear primary stat — NOT routed through the DR framework.
        // Every 6 Versatility → +1 AttackPower, +1 SpellPower, +4 HealingPower.
        // Applied in UpdateCombatStats().
        public int Versatility { get; set; }

        public float Speed { get; set; }
        public int Leech { get; set; } // raw leech rating → leech % via scaler

        // Primary stats (from gear; all classes start at 0)
        public int Intellect { get; set; }
        public int Strength { get; set; }
        public int Dexterity { get; set; }

        // Derived stats
        public int BonusSpellPower { get; set; }
        public int BonusAttackPower { get; set; }
        public int SpellPower { get; set; }
        public int AttackPower { get; set; }

        // Effective speed used internally by the combat engine for turn order.
        // Derived from base Speed (class base) plus Haste (integer stat from gear/levels).
        public float EffectiveSpeed => Speed + Haste;

        // ── Derived final percentages (read-only, calculated via scaler) ────
        // These expose final combat values for UI, tooltips, or non-combat reads.
        // Raw rating is the source of truth; these are computed on demand.
        public double CritChance      => CombatStatScaler.Default.GetCritChance(Level, CritRating);
        public double CritMultiplier  => CombatStatScaler.Default.GetCritEffectMultiplier(Level, CritEffectRating);
        public double DodgeChance     => CombatStatScaler.Default.GetDodgeChance(Level, DodgeRating);
        public double ParryChance     => CombatStatScaler.Default.GetParryChance(Level, ParryRating);
        public double HitChance       => CombatStatScaler.Default.GetHitChance(Level, HitRating);
        public double LeechPercent    => CombatStatScaler.Default.GetLeechPercent(Level, Leech);

        // Status flags
        public bool IsInCombat { get; set; }
        public bool HasDebuff { get; set; }
        public bool HasBuff { get; set; }
        public List<string> Buffs { get; set; }
        public List<string> Debuffs { get; set; }
        public bool IsStunned { get; set; }
        public bool IsFeared { get; set; }
        public bool IsIncapacitated { get; set; }
        public bool IsAlive { get; set; }

        // Class type
        public string ClassType { get; set; } = default!;

        /// <summary>
        /// Per-level stat growth template loaded from ClassDefinitions.json.
        /// Assigned by GameRun.CreatePlayerForClass(). LevelUp() reads this to apply
        /// class-appropriate stat gains rather than a flat value.
        /// </summary>
        public ClassLevelUpGrowth GrowthTemplate { get; set; } = null!;
        public List<Spell> ClassSpells { get; set; } = new List<Spell>();
        // Active spell loadout for combat (max 6)
        public List<Spell> EquippedSpells { get; set; } = new List<Spell>();
        // Currently worn gear (applied stats)
        public List<GearItem> EquippedGear { get; set; } = new List<GearItem>();

        // Crafting stats
        public int PlayerCraftingLevel { get; set; }

        // Gear slots
        public bool CanEquipPrimaryWeapon { get; set; }
        public bool PrimaryWeaponIsEquipped { get; set; }
        public bool CanEquipOffHand { get; set; }
        public bool OffHandIsEquipped { get; set; }

        public bool FeetAreEquipped { get; set; }
        public bool CanEquipFeet { get; set; }

        public bool LegsAreEquipped { get; set; }
        public bool CanEquipLegs { get; set; }

        public bool PantsAreEquipped { get; set; }
        public bool CanEquipPants { get; set; }

        public bool BeltIsEquipped { get; set; }
        public bool CanEquipBelt { get; set; }

        public bool ChestIsEquipped { get; set; }
        public bool CanEquipChest { get; set; }

        public bool ShouldersAreEquipped { get; set; }
        public bool CanEquipShoulders { get; set; }

        public bool HeadIsEquipped { get; set; }
        public bool CanEquipHead { get; set; }

        public bool WristIsEquipped { get; set; }
        public bool CanEquipWrist { get; set; }

        public bool HandsAreEquipped { get; set; }
        public bool CanEquipHands { get; set; }

        // Constructor
        public Character()
        {
            DebugLogger.Log();
            IsAlive = true;
            Buffs = new List<string>();
            Debuffs = new List<string>();
            XPToNextLevel = XpNeededForLevel(1);
        }

        /// <summary>XP numbers are 10x bigger than they used to be, so enemy level can change them in small steps.</summary>
        public const int XpScale = 10;

        /// <summary>XP needed to go from this level to the next (level 1 = 30, about 3 even-level fights).</summary>
        public static int XpNeededForLevel(int level)
            => XpScale * (int)Math.Round(0.0725 * level * level + 0.1978 * level + 2.9644);

        public void SetClassType(string classType)
        {
            DebugLogger.Log();
            ClassType = classType;
            Console.WriteLine($"Character class set to {ClassType}");
        }

        // ── Progression ────────────────────────────────────────────────────────
        public void GainXP(int amount)
        {
            DebugLogger.Log();
            // At level cap convert XP to gold instead
            if (MaxLevel > 0 && Level >= MaxLevel)
            {
                GoldCoins += Math.Max(1, amount / (5 * XpScale));
                return;
            }
            XP += amount;
            while (XP >= XPToNextLevel && (MaxLevel <= 0 || Level < MaxLevel))
            {
                XP -= XPToNextLevel;
                LevelUp();
            }
        }

        public void LevelUp()
        {
            DebugLogger.Log();
            if (MaxLevel > 0 && Level >= MaxLevel) return;
            Level++;
            TalentPoints++;

            if (GrowthTemplate != null)
            {
                // Integer stats — added directly each level
                MaxHp            += GrowthTemplate.Hp;
                MaxMana          += GrowthTemplate.Mana;
                Armor            += GrowthTemplate.Armor;
                Intellect        += GrowthTemplate.Intellect;
                Strength         += GrowthTemplate.Strength;
                Dexterity        += GrowthTemplate.Dexterity;
                Block            += GrowthTemplate.Block;

                // Rating stats — added directly as raw rating increments per level.
                // These values are in the JSON as direct rating gains, not ×0.001f fractions.
                DodgeRating      += GrowthTemplate.Dodge;
                CritRating       += GrowthTemplate.Crit;
                ParryRating      += GrowthTemplate.Parry;
                CritEffectRating += GrowthTemplate.CritEffect;
                Versatility      += GrowthTemplate.Versatility;
                MasteryRating    += GrowthTemplate.Mastery;

                // Haste is a raw integer stat (like Strength/Dexterity), not a percent fraction.
                Haste            += GrowthTemplate.Haste;

                HitRating        += GrowthTemplate.HitRating;
            }
            else
            {
                // Fallback: flat HP gain if no template was loaded
                MaxHp += 20;
            }

            Hp = MaxHp;
            UpdateCombatStats();
            XPToNextLevel = XpNeededForLevel(Level);
            Console.WriteLine($"{Name} reached level {Level}! " +
                $"[HP:{MaxHp} {ResourceName}:{MaxMana} Armor:{Armor} STR:{Strength} INT:{Intellect} DEX:{Dexterity}]");
        }

        /// <summary>Classes whose Attack Power comes from Dexterity instead of Strength.</summary>
        private static readonly HashSet<string> DexterityAttackClasses =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Rogue", "Hunter", "Monk", "Druid" };

        /// <summary>True for Rogue, Hunter, Monk and Druid (Bear and Cat attacks use Dexterity).</summary>
        public bool UsesDexterityForAttackPower =>
            ClassType != null && DexterityAttackClasses.Contains(ClassType);

        /// <summary>
        /// Recalculates derived combat power stats from primary stats, gear bonuses,
        /// and the Versatility linear contribution.
        /// Call after any change to Strength, Dexterity, Intellect, BonusAttackPower, BonusSpellPower,
        /// or Versatility (i.e. on level-up, equip, unequip, or character creation).
        /// </summary>
        public void UpdateCombatStats()
        {
            // Stat talents (max HP %, armor %...) are worked out from the ranks every time.
            TalentEffects.RefreshStatLayer(this);

            // Versatility was removed (Classic-style stats), so it adds nothing here.
            // Agility classes (Rogue, Hunter, Monk) get Attack Power from Dexterity.
            // Everyone else gets it from Strength.
            int primaryAttackStat = UsesDexterityForAttackPower ? Dexterity : Strength;
            AttackPower = primaryAttackStat + BonusAttackPower;
            SpellPower  = Intellect + BonusSpellPower;

            // Talents that raise Attack Power by a percent, or turn Spirit into Spell Power.
            double apPct = TalentEffects.StatTotal(this, "AttackPowerPct");
            if (apPct != 0) AttackPower += (int)Math.Round(AttackPower * apPct / 100.0);
            double spiritToSp = TalentEffects.StatTotal(this, "SpellPowerFromSpiritPct");
            if (spiritToSp != 0) SpellPower += (int)Math.Round(Spirit * spiritToSp / 100.0);
        }
    }
}
