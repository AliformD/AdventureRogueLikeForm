using System;
using System.Collections.Generic;
using AdventureRogueLike.Spells;
using AdventureRogueLike.Items;

namespace AdventureRogueLike
{
    public class Character
    {
        // Game Stats
        public int Level { get; set; }
        public int startinglevel { get; set; }
        public int MaxLevel { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string UnspentTalenPoints { get; set; }
        public int TalenPoints { get; set; }
        public int GoldCoins { get; set; }
        public int SilverCoins { get; set; }
        public int CopperCoins { get; set; }

        // Progression
        public int XP { get; set; }
        public int Experience { get => XP; set => XP = value; }
        public int XPToNextLevel { get; set; } = 100;

        // Inventory
        public int InventorySize { get; set; } = 16;
        public List<object> Bag { get; set; } = new List<object>();

        // ::  Combat stats  :: 
        public int Hp { get; set; }
        public int MaxHp { get; set; }
        //              Mana
        public int Mana { get; set; }
        public int MaxMana { get; set; }
        public int ManaRegen { get; set; }
        //         Combat Stats 
        public int Armor { get; set; } // mitigates physical damage
        public float Dodge { get; set; } // chance to dodge an attack completely
        public float Parry { get; set; } // chance to parry a physical attack, negating it. 
        public int Block { get; set; }// chance to completely block a non physical attack
        public float Mastery { get; set; } // chance 
        public float Crit { get; set; }
        public float CritEffect { get; set; }
        public float Haste { get; set; }
        public float Versatility { get; set; }
        public float Speed { get; set; }
        public float Leech { get; set; }

        // Primary stats (from gear; all classes start at 0)
        public int Intellect { get; set; }
        public int Strength { get; set; }
        public int Dexterity { get; set; }

        // Derived stats
        public int BonusSpellPower { get; set; }
        public int BonusAttackPower { get; set; }
        public int SpellPower { get; set; }
        public int AttackPower { get; set; }

        // Effective speed with Haste conversion (1 Haste = +3 Speed)
        public float EffectiveSpeed { get; set; }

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
        public string ClassType { get; set; }
        public List<Spell> ClassSpells { get; set; }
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
            XPToNextLevel = 80; // Level 1 threshold (= 50 + 1*30)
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
            // instead of gaining 20 hp per level, we need to have an actual curve that is based on the players chosen class. For example, a warrior would gain more hp per level than a mage, but a mage would gain more mana per level than a warrior. 
            MaxHp += 20;
            Hp = MaxHp;
            XPToNextLevel = 50 + Level * 22; // flatter curve: Lv2=110, Lv10=350, Lv50=1550
            Console.WriteLine($"{Name} reached level {Level}!");
        }
    }
}
