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
        public string UnspentTalenPoints { get; set; } = default!;
        public int TalenPoints { get; set; }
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
        //              Mana
        public int Mana { get; set; }
        public int MaxMana { get; set; }
        public int ManaRegen { get; set; }
        public int HpRegen   { get; set; }
        public int Spirit    { get; set; }
        //         Combat Stats
        public int Armor { get; set; } // mitigates physical damage
        public float Dodge { get; set; } // chance to dodge an attack completely
        public float Parry { get; set; } // chance to parry a physical attack, negating it. 
        public int Block { get; set; }// chance to completely block a non physical attack
        public float Mastery { get; set; } // chance 
        public float Crit { get; set; }
        public float CritEffect { get; set; }
        public int Haste { get; set; }
        public float Versatility { get; set; }
        public float Speed { get; set; }
        public int Leech { get; set; }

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
            XPToNextLevel = (int)Math.Round(0.0725 * 1 * 1 + 0.1978 * 1 + 2.9644); // Level 1 = 3 enemies to level up
        }

        public void SetClassType(string classType)
        {
            DebugLogger.Log();
            ClassType = classType;
            Console.WriteLine($"Character class set to {ClassType}");
        }

        // ── Progression ────────────────────────────────────────────
        public void GainXP(int amount)
        {
            DebugLogger.Log();
            // At level cap convert XP to gold instead
            if (MaxLevel > 0 && Level >= MaxLevel)
            {
                GoldCoins += Math.Max(1, amount / 5);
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
            TalenPoints++;

            if (GrowthTemplate != null)
            {
                // Integer stats — added directly each level
                MaxHp        += GrowthTemplate.Hp;
                MaxMana      += GrowthTemplate.Mana;
                Armor        += GrowthTemplate.Armor;
                Intellect    += GrowthTemplate.Intellect;
                Strength     += GrowthTemplate.Strength;
                Dexterity    += GrowthTemplate.Dexterity;
                Block        += GrowthTemplate.Block;

                // Percent-based float stats — each unit in the JSON equals 0.001f
                // (e.g. 5 in JSON = +0.005 per level, so Rogue reaches ~25% extra crit by level 50)
                Dodge        += GrowthTemplate.Dodge        * 0.001f;
                Crit         += GrowthTemplate.Crit         * 0.001f;
                Versatility  += GrowthTemplate.Versatility  * 0.001f;
                Mastery      += GrowthTemplate.Mastery      * 0.001f;

                // Haste is a raw integer stat (like Strength/Dexterity), not a percent fraction.
                Haste        += GrowthTemplate.Haste;
            }
            else
            {
                // Fallback: flat HP gain if no template was loaded
                MaxHp += 20;
            }

            Hp = MaxHp;
            UpdateCombatStats();
            XPToNextLevel = (int)Math.Round(0.0725 * Level * Level + 0.1978 * Level + 2.9644);
            Console.WriteLine($"{Name} reached level {Level}! " +
                $"[HP:{MaxHp} Mana:{MaxMana} Armor:{Armor} STR:{Strength} INT:{Intellect} DEX:{Dexterity}]");
        }

        /// <summary>
        /// Recalculates derived combat power stats from primary stats and gear bonuses.
        /// Call after any change to Strength, Intellect, BonusAttackPower, or BonusSpellPower
        /// (i.e. on level-up, equip, unequip, or character creation).
        /// </summary>
        public void UpdateCombatStats()
        {
            AttackPower = Strength + BonusAttackPower;
            SpellPower  = Intellect + BonusSpellPower;
        }
    }
}
