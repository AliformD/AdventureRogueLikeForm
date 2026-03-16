namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Identifies the conversion-based stats that are scaled through the rating framework.
    /// Offensive linear stats (Strength, Intellect, Dexterity, Spirit, Versatility) are
    /// NOT part of this enum — they do not go through rating conversion.
    /// </summary>
    public enum ScaledStatType
    {
        Armor,
        Block,
        Hit,
        CritChance,
        CritEffect,
        Dodge,
        Parry,
        Leech,
        Mastery
    }
}
