using AdventureRogueLike.Spells;
using System.Security.Cryptography.X509Certificates;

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
        public int GoldCoins {  get; set; }
        public int SilverCoins {  get; set; }
        public int CopperCoins {  get; set; }
        // inventory stats
        
       
        public bool BagSlot1Empty { get; set; }
        public bool BagSlot2Empty { get; set; }
        public bool BagSlot3Empty { get; set; }
        public bool BagSlot4Empty { get; set; }
        public bool BagSlot5Empty { get; set; }
        public bool BagSlot6Empty { get; set; }
        public int InventorySize { get; set; } = 16;

        // Combat stats
        public int Hp { get; set; }
        public int MaxHp { get; set; }
        public int Mana { get; set; }
        public int MaxMana { get; set; }
        public int Armor { get; set; }
        public float Dodge { get; set; }
        public float Parry { get; set; }
        public int Block { get; set; }
        public float Mastery { get; set; }
        public float Crit { get; set; }
        public float CritEffect { get; set; }
        public float Haste { get; set; }
        public float Versatility { get; set; }
        public float Speed { get; set; }
        public float Leech { get; set; }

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
           
            IsAlive = true;
            Buffs = new List<string>();
            Debuffs = new List<string>();
        }
        public void SetClassType(string classType)
        {
            ClassType = classType;
            Console.WriteLine($"Character class set to {ClassType}");
        }
    }
}
