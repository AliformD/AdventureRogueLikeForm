namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Represents an active totem placed by the Shaman.
    /// Totems have their own HP (default 20) and can be attacked/destroyed by enemies.
    /// </summary>
    public class Totem
    {
        public string Name { get; set; }
        public int Hp { get; set; }
        public int MaxHp { get; set; }
        public int TurnsLeft { get; set; }
        public ActiveEffect AssociatedEffect { get; set; }

        public Totem(string name, int turnsLeft, ActiveEffect associatedEffect, int maxHp = 20)
        {
            Name = name;
            Hp = maxHp;
            MaxHp = maxHp;
            TurnsLeft = turnsLeft;
            AssociatedEffect = associatedEffect;
        }

        public bool IsAlive => Hp > 0;
    }
}
