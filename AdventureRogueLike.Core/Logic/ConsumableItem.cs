using System;

namespace AdventureRogueLikeForm.Logic
{
    public enum ConsumableType
    {
        HealthPotion,
        ManaPotion
    }

    public class ConsumableItem
    {
        public string ItemName { get; set; } = default!;
        public string Description { get; set; } = default!;
        public ConsumableType ItemType { get; set; }
        public int HealAmount { get; set; }
        public int ManaAmount { get; set; }
        public int BuyPrice { get; set; }
        public int SellPrice { get; set; }
        public int MaxStack { get; set; } = 20;
        public int StackCount { get; set; } = 1;
        public bool IsSellable { get; set; } = true;
        public int MinPlayerLevel { get; set; }

        public bool IsConsumable => true;
        public bool IsStackable => true;

        public string DisplayName => StackCount > 1 ? $"{ItemName} x{StackCount}" : ItemName;

        /// <summary>
        /// Applies the consumable effect to the character, decrements the stack,
        /// and returns a description of what happened (for the combat log).
        /// </summary>
        public string Use(Character character)
        {
            DebugLogger.Log();
            string result = "";

            if (HealAmount > 0)
            {
                int before = character.Hp;
                character.Hp = Math.Min(character.Hp + HealAmount, character.MaxHp);
                int healed = character.Hp - before;
                result = $"Restored {healed} HP.";
            }

            if (ManaAmount > 0)
            {
                int before = character.Mana;
                character.Mana = Math.Min(character.Mana + ManaAmount, character.MaxMana);
                int restored = character.Mana - before;
                result += (result.Length > 0 ? " " : "") + $"Restored {restored} Mana.";
            }

            StackCount--;
            return result;
        }

        /// <summary>Creates a copy of this consumable (for shop stock generation).</summary>
        public ConsumableItem Clone()
        {
            return new ConsumableItem
            {
                ItemName = ItemName,
                Description = Description,
                ItemType = ItemType,
                HealAmount = HealAmount,
                ManaAmount = ManaAmount,
                BuyPrice = BuyPrice,
                SellPrice = SellPrice,
                MaxStack = MaxStack,
                StackCount = 1,
                IsSellable = IsSellable,
                MinPlayerLevel = MinPlayerLevel,
            };
        }
    }
}
