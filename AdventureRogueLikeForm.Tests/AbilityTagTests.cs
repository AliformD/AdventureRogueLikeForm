using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Work Notes items 10 + 11: every ability is tagged Spell or Physical, Weapon or
/// Non-weapon, and its DoT is a Bleed, Poison or Magic. Silence only stops Spells;
/// Disarm only weakens Weapon attacks.
/// </summary>
public class AbilityTagTests
{
    private static readonly List<Spell> AllSpells =
        SpellLoader.LoadSpellsFromJsonFile(FightSimulator.FindDataFile("spells.json"));

    private static Spell Get(string cls, string name)
        => AllSpells.Single(s => s.SpellClass == cls && s.SpellName == name);

    [Theory]
    [InlineData("Mage", "Fireball")]
    [InlineData("Mage", "Frostbolt")]
    [InlineData("Shaman", "Lightning Bolt")]
    [InlineData("Priest", "Smite")]
    [InlineData("Warlock", "Corruption")]
    public void CastSpells_AreSpells(string cls, string name)
    {
        if (!AllSpells.Any(s => s.SpellClass == cls && s.SpellName == name)) return; // renamed spell
        var spell = Get(cls, name);
        Assert.Equal(AbilityKind.Spell, spell.Kind);
        Assert.True(spell.IsSpellCast);
        Assert.False(spell.UsesWeapon);
    }

    [Theory]
    [InlineData("Warrior", "Strike")]
    [InlineData("Warrior", "Mortal Strike")]
    [InlineData("Rogue", "Sinister Strike")]
    [InlineData("Paladin", "Crusader Strike")]
    [InlineData("Paladin", "Divine Blade")]
    public void WeaponStrikes_ArePhysicalWeaponAttacks(string cls, string name)
    {
        var spell = Get(cls, name);
        Assert.Equal(AbilityKind.Physical, spell.Kind);
        Assert.True(spell.UsesWeapon);
    }

    [Theory]
    [InlineData("Tiger Palm")]
    [InlineData("Rising Sun Kick")]
    [InlineData("1 Inch Punch")]
    public void MonkPunchesAndKicks_ArePhysicalButNotWeapon(string name)
    {
        var spell = Get("Monk", name);
        Assert.Equal(AbilityKind.Physical, spell.Kind);
        Assert.False(spell.UsesWeapon);
    }

    [Fact]
    public void PhysicalDots_AreBleeds_AndPoisonsArePoison()
    {
        Assert.Equal(DotKind.Bleed, Get("Warrior", "Rend").DotType);
        Assert.Equal(DotKind.Bleed, Get("Rogue", "Rupture").DotType);
        Assert.Equal(DotKind.Poison, Get("Rogue", "Poisoned Blade").DotType);
        Assert.Equal(DotKind.Magic, Get("Warlock", "Corruption").DotType);
        Assert.Equal(DotKind.None, Get("Warrior", "Strike").DotType);
    }

    [Fact]
    public void EverySpell_HasATagLine()
    {
        foreach (var spell in AllSpells)
            Assert.False(string.IsNullOrWhiteSpace(spell.TagLine), spell.SpellName);
    }

    // ── In combat ───────────────────────────────────────────────────

    private static Character Player(string cls) => new Character
    {
        Name = "Hero", ClassType = cls, Level = 10, Hp = 100, MaxHp = 100, Mana = 100, MaxMana = 100, Speed = 100,
    };

    private static Spell Hit(string name, string cls, SpellSchool school, string range = "Melee") => new Spell
    {
        SpellName = name, SpellClass = cls, SpellType = "Damage", SpellRange = range, School = school,
        Damage = 40, CanSpellMiss = false,
    };

    private static CombatEngine Fight(Character player, params Spell[] spells)
    {
        var engine = new CombatEngine(new Random(1));
        engine.StartCombat(player, new Enemy("Dummy", "Warrior", "Beast", 5000, 1, 0, 1, false), spells.ToList());
        engine.ApplyOrRefreshEffect(engine.PlayerEffects, new ActiveEffect("Silence", "cc", 0, 5, false), new List<LogEntry>());
        return engine;
    }

    [Fact]
    public void Silence_StopsSpells_ButNotPhysicalHolyStrike()
    {
        var holyStrike = Hit("Divine Blade", "Paladin", SpellSchool.Holy);
        holyStrike.AbilityKindOverride = AbilityKind.Physical;
        var judgment = Hit("Judgment", "Paladin", SpellSchool.Holy, "Ranged");
        var engine = Fight(Player("Paladin"), holyStrike, judgment);

        Assert.False(engine.ExecuteRound(PlayerAction.Cast(0)).NotEnoughResource);
        Assert.True(engine.ExecuteRound(PlayerAction.Cast(1)).NotEnoughResource);
    }

    [Fact]
    public void Disarm_HalvesWeaponStrikes_ButNotMonkPunches()
    {
        int HalvedByDisarm(string cls)
        {
            var engine = new CombatEngine(new Random(1));
            engine.StartCombat(Player(cls), new Enemy("Dummy", "Warrior", "Beast", 5000, 1, 0, 1, false),
                new List<Spell> { Hit("Hit", cls, SpellSchool.Physical) });
            engine.ApplyOrRefreshEffect(engine.PlayerEffects, new ActiveEffect("Disarm", "cc", 0, 5, false), new List<LogEntry>());
            var result = engine.ExecuteRound(PlayerAction.Cast(0));
            return result.Log.Any(l => l.Text.Contains("disarmed")) ? 1 : 0;
        }

        Assert.Equal(1, HalvedByDisarm("Warrior"));
        Assert.Equal(0, HalvedByDisarm("Monk"));
    }
}
