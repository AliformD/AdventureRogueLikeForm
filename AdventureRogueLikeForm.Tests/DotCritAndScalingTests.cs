using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// DoT and bleed ticks can crit, damage scales off the right stat for each class,
/// and the Warlock spells follow their roles (Corruption steady, Immolate front-loaded).
/// </summary>
public class DotCritAndScalingTests
{
    /// <summary>Every roll comes out as 0, so any crit chance above 0 crits.</summary>
    private sealed class LowRandom : Random
    {
        protected override double Sample() => 0.0;
        public override double NextDouble() => 0.0;
        public override int Next() => 0;
        public override int Next(int maxValue) => 0;
        public override int Next(int minValue, int maxValue) => minValue;
    }

    private static Character MakePlayer(string cls = "Warlock") => new Character
    {
        Name = "Hero", ClassType = cls, Level = 10,
        Hp = 5000, MaxHp = 5000, Mana = 100, MaxMana = 100, Speed = 20,
    };

    private static Enemy MakeEnemy()
        => new Enemy("Test Wolf", "Warrior", "Beast", 100000, 1, 0, 10, false);

    private static CombatEngine Start(Character p)
    {
        var engine = new CombatEngine(new LowRandom());
        engine.StartCombat(p, MakeEnemy(), new List<Spell>());
        return engine;
    }

    private static void AddCritBuff(CombatEngine engine)
        => engine.PlayerEffects.Add(new ActiveEffect("Focus", "buff", 0, 5, true) { CritModPercent = 50 });

    [Fact]
    public void YourDotTicks_CanCrit()
    {
        var engine = Start(MakePlayer());
        AddCritBuff(engine);
        engine.ApplyOrRefreshEffect(engine.EnemyEffects, new ActiveEffect("Corruption DoT", "dot", 20, 3, false), new List<LogEntry>());

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.Contains(result.Log, l => l.Text.Contains("Corruption DoT") && l.Text.Contains("CRITICAL"));
    }

    [Fact]
    public void GritDelayedDamage_NeverCrits()
    {
        var engine = Start(MakePlayer("Warrior"));
        var grit = new ActiveEffect("Grit (DoT)", "dot", 5, 3, false) { CanCrit = false };
        engine.ApplyOrRefreshEffect(engine.PlayerEffects, grit, new List<LogEntry>());

        var result = engine.ExecuteRound(PlayerAction.Wait());

        Assert.DoesNotContain(result.Log, l => l.Text.Contains("Grit (DoT)") && l.Text.Contains("CRITICAL"));
    }

    [Theory]
    [InlineData("Warrior", "Strength")]
    [InlineData("Paladin", "Strength")]
    [InlineData("Shaman", "Strength")]
    [InlineData("Rogue", "Dexterity")]
    [InlineData("Hunter", "Dexterity")]
    [InlineData("Monk", "Dexterity")]
    public void AttackPower_ComesFromTheClassMainStat(string cls, string stat)
    {
        var c = new Character { ClassType = cls, Strength = 10, Dexterity = 30, Intellect = 50 };
        c.UpdateCombatStats();
        Assert.Equal(stat == "Strength" ? 10 : 30, c.AttackPower);
    }

    [Theory]
    [InlineData("Warlock")]
    [InlineData("Mage")]
    [InlineData("Priest")]
    public void SpellPower_ComesFromIntellect(string cls)
    {
        var c = new Character { ClassType = cls, Intellect = 50, BonusSpellPower = 7 };
        c.UpdateCombatStats();
        Assert.Equal(57, c.SpellPower);
    }

    [Fact]
    public void WarlockSpells_FollowTheirRoles()
    {
        var spells = SpellLoader.LoadSpellsFromJsonFile(FindDataFile("spells.json")).Where(s => s.SpellClass == "Warlock").ToDictionary(s => s.SpellName);
        var corruption = spells["Corruption"];
        var immolate = spells["Immolate"];
        var shadowBolt = spells["Shadow Bolt"];
        var agony = spells["Bane of Agony"];

        // Corruption: no hit up front, a long steady DoT.
        Assert.True((corruption.Damage ?? 0) == 0);
        Assert.True(corruption.DotDamageDuration > immolate.DotDamageDuration);
        Assert.True(corruption.DotDamage > immolate.DotDamage);

        // Immolate: a real hit up front, then a short, weaker burn.
        Assert.True(immolate.Damage > 0);

        // Shadow Bolt and Immolate's hit scale hard with Spell Power; DoT ticks only a little.
        Assert.True(shadowBolt.SpellPowerModifier >= 0.8f);
        Assert.True(immolate.SpellPowerModifier >= 0.8f);
        Assert.True(corruption.DotDamageSPModifier <= 0.15f);
        Assert.True(agony.DotDamageSPModifier <= 0.15f);

        // DoTs are the mana-efficient choice if they run their full length (at level 10 spell power).
        const int sp = 38;
        double boltPerMana = (shadowBolt.Damage!.Value + shadowBolt.SpellPowerModifier!.Value * sp) / shadowBolt.ManaCost;
        double corruptionPerMana = corruption.DotDamageDuration!.Value * (corruption.DotDamage!.Value + corruption.DotDamageSPModifier!.Value * sp) / corruption.ManaCost;
        Assert.True(corruptionPerMana > boltPerMana, $"Corruption {corruptionPerMana:F1}/mana vs Shadow Bolt {boltPerMana:F1}/mana");
    }

    private static string FindDataFile(string fileName)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            string inOutput = Path.Combine(dir.FullName, "Data", fileName);
            if (File.Exists(inOutput)) return inOutput;
            string inSource = Path.Combine(dir.FullName, "AdventureRogueLikeForm", "Data", fileName);
            if (File.Exists(inSource)) return inSource;
            dir = dir.Parent;
        }
        throw new FileNotFoundException(fileName);
    }
}
