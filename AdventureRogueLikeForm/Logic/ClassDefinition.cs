using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// The type of resource a class uses to cast abilities.
    /// Each type can have different UI colour, label, and regeneration behaviour.
    /// </summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public enum ResourceType
    {
        Mana,
        Anger,
        Energy,
        Focus
    }

    /// <summary>
    /// Represents the full definition of a playable class loaded from ClassDefinitions.json.
    /// </summary>
    public class ClassDefinition
    {
        [JsonProperty("className")]
        public string ClassName { get; set; } = default!;

        [JsonProperty("description")]
        public string Description { get; set; } = default!;

        [JsonProperty("resourceType")]
        public ResourceType ResourceType { get; set; } = ResourceType.Mana;

        [JsonProperty("baseStats")]
        public ClassBaseStats BaseStats { get; set; } = default!;

        [JsonProperty("levelUpGrowth")]
        public ClassLevelUpGrowth LevelUpGrowth { get; set; } = default!;
    }

    /// <summary>
    /// Starting stats applied when the class is selected at the beginning of a run.
    ///
    /// Conversion-based rating stats (CritRating, CritEffectRating, DodgeRating,
    /// ParryRating, MasteryRating, Versatility) should start at 0 for all classes.
    /// The scaling framework's floor values provide the gameplay baseline
    /// (e.g. Hit floor = 70%, CritEffect floor = 1.50×).
    /// A class may intentionally start with non-zero raw rating, but that must
    /// be a deliberate design choice, not a legacy artifact.
    /// </summary>
    public class ClassBaseStats
    {
        [JsonProperty("maxHp")]          public int   MaxHp       { get; set; }
        [JsonProperty("maxMana")]        public int   MaxMana     { get; set; }
        [JsonProperty("armor")]          public int   Armor       { get; set; }
        [JsonProperty("speed")]          public float Speed       { get; set; }
        [JsonProperty("crit")]           public int   Crit        { get; set; }  // raw CritRating
        [JsonProperty("critEffect")]     public int   CritEffect  { get; set; }  // raw CritEffectRating
        [JsonProperty("dodge")]          public int   Dodge       { get; set; }  // raw DodgeRating
        [JsonProperty("parry")]          public int   Parry       { get; set; }  // raw ParryRating
        [JsonProperty("block")]          public int   Block       { get; set; }
        [JsonProperty("mastery")]        public int   Mastery     { get; set; }  // raw MasteryRating
        [JsonProperty("haste")]          public int   Haste       { get; set; }
        [JsonProperty("versatility")]    public int   Versatility { get; set; }  // raw Versatility (linear)
        [JsonProperty("leech")]          public int   Leech       { get; set; }
        [JsonProperty("manaRegen")]      public int   ManaRegen   { get; set; }
        [JsonProperty("hpRegen")]        public int   HpRegen     { get; set; }
        [JsonProperty("spirit")]         public int   Spirit      { get; set; }
        [JsonProperty("intellect")]      public int   Intellect   { get; set; }
        [JsonProperty("strength")]       public int   Strength    { get; set; }
        [JsonProperty("dexterity")]      public int   Dexterity   { get; set; }
        [JsonProperty("hitRating")]      public int   HitRating   { get; set; }
    }

    /// <summary>
    /// Stat increments applied each time a character of this class gains a level.
    ///
    /// Integer stats (Hp, Mana, Armor, Intellect, Strength, Dexterity, Block, Haste)
    /// are added directly. Rating stats (Dodge, Crit, Parry, CritEffect, Versatility,
    /// Mastery) are also added directly as raw rating increments — NOT multiplied by
    /// any fraction. These values represent how many rating points the class gains
    /// per level in that stat.
    /// </summary>
    public class ClassLevelUpGrowth
    {
        [JsonProperty("hp")]            public int Hp          { get; set; }
        [JsonProperty("mana")]          public int Mana        { get; set; }
        [JsonProperty("armor")]         public int Armor       { get; set; }
        [JsonProperty("intellect")]     public int Intellect   { get; set; }
        [JsonProperty("strength")]      public int Strength    { get; set; }
        [JsonProperty("dexterity")]     public int Dexterity   { get; set; }
        [JsonProperty("block")]         public int Block       { get; set; }

        // Rating gains per level — added directly to the corresponding rating property.
        [JsonProperty("dodge")]         public int Dodge       { get; set; }
        [JsonProperty("crit")]          public int Crit        { get; set; }
        [JsonProperty("parry")]         public int Parry       { get; set; }
        [JsonProperty("critEffect")]    public int CritEffect  { get; set; }
        [JsonProperty("haste")]         public int Haste       { get; set; }
        [JsonProperty("versatility")]   public int Versatility { get; set; }
        [JsonProperty("mastery")]       public int Mastery     { get; set; }
        [JsonProperty("hitRating")]     public int HitRating   { get; set; }
    }
}
