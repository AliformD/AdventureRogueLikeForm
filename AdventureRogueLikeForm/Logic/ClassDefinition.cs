using Newtonsoft.Json;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Represents the full definition of a playable class loaded from ClassDefinitions.json.
    /// </summary>
    public class ClassDefinition
    {
        [JsonProperty("className")]
        public string ClassName { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("baseStats")]
        public ClassBaseStats BaseStats { get; set; }

        [JsonProperty("levelUpGrowth")]
        public ClassLevelUpGrowth LevelUpGrowth { get; set; }
    }

    /// <summary>
    /// Starting stats applied when the class is selected at the beginning of a run.
    /// </summary>
    public class ClassBaseStats
    {
        [JsonProperty("maxHp")]      public int MaxHp { get; set; }
        [JsonProperty("maxMana")]    public int MaxMana { get; set; }
        [JsonProperty("armor")]      public int Armor { get; set; }
        [JsonProperty("speed")]      public float Speed { get; set; }
        [JsonProperty("crit")]       public float Crit { get; set; }
        [JsonProperty("critEffect")] public float CritEffect { get; set; }
        [JsonProperty("dodge")]      public float Dodge { get; set; }
        [JsonProperty("parry")]      public float Parry { get; set; }
        [JsonProperty("block")]      public int Block { get; set; }
        [JsonProperty("mastery")]    public float Mastery { get; set; }
        [JsonProperty("haste")]      public float Haste { get; set; }
        [JsonProperty("versatility")]public float Versatility { get; set; }
        [JsonProperty("leech")]      public float Leech { get; set; }
        [JsonProperty("manaRegen")]  public int ManaRegen { get; set; }
        [JsonProperty("hpRegen")]    public int HpRegen   { get; set; }
        [JsonProperty("spirit")]     public int Spirit    { get; set; }
        [JsonProperty("intellect")]  public int Intellect { get; set; }
        [JsonProperty("strength")]   public int Strength { get; set; }
        [JsonProperty("dexterity")]  public int Dexterity { get; set; }
    }

    /// <summary>
    /// Stat increments applied each time a character of this class gains a level.
    /// Integer stats (Hp, Mana, Armor, Intellect, Strength, Dexterity, Block) are added directly.
    /// Float-based percent stats (Dodge, Crit, Haste, Versatility, Mastery) are stored as integers
    /// in the JSON for readability; each unit equals 0.001f when applied (e.g. 5 = +0.005 per level).
    /// </summary>
    public class ClassLevelUpGrowth
    {
        [JsonProperty("hp")]          public int Hp { get; set; }
        [JsonProperty("mana")]        public int Mana { get; set; }
        [JsonProperty("armor")]       public int Armor { get; set; }
        [JsonProperty("intellect")]   public int Intellect { get; set; }
        [JsonProperty("strength")]    public int Strength { get; set; }
        [JsonProperty("dexterity")]   public int Dexterity { get; set; }
        [JsonProperty("block")]       public int Block { get; set; }

        // Stored as integer units; multiply by 0.001f when applied to the Character.
        [JsonProperty("dodge")]       public int Dodge { get; set; }
        [JsonProperty("crit")]        public int Crit { get; set; }
        [JsonProperty("haste")]       public int Haste { get; set; }
        [JsonProperty("versatility")] public int Versatility { get; set; }
        [JsonProperty("mastery")]     public int Mastery { get; set; }
    }
}
