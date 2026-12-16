using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>Talents doing things in fights: spell upgrades, damage, crit, dodge/parry/block, costs.</summary>
[Collection("Enemy spell library")]   // TalentLibrary is shared (static)
public class TalentCombatTests
{
    private static Dictionary<string, Spell> Spells()
    {
        string data = Path.GetDirectoryName(FightSimulator.FindDataFile("spells.json"))!;
        TalentLibrary.LoadFolder(Path.Combine(data, "Talents"));
        TalentEffects.KnownSpellNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return SpellLoader.LoadSpellsFromJsonFile(Path.Combine(data, "spells.json"))
            .GroupBy(s => s.SpellName).ToDictionary(g => g.Key, g => g.First());
    }

    private static Character Hero(string cls, params (string id, int rank)[] ranks)
    {
        var c = new Character { ClassType = cls, Level = 30, MaxHp = 500, Hp = 500, MaxMana = 100, Mana = 100 };
        foreach (var (id, rank) in ranks) c.TalentRanks[id] = rank;   // set directly: these tests check effects, not buying
        c.UpdateCombatStats();
        return c;
    }

    private static Enemy Dummy(string type = "Wolf") => new("Dummy", "Warrior", type, 5000, 1, 0, 1, false);

    [Fact]
    public void SpellUpgrades_ChangeTheFightCopy_NotTheSpellBook()
    {
        var spells = Spells();
        var rend = spells["Rend"];
        var heroic = spells["Heroic Strike"];
        int rendDuration = rend.DotDamageDuration!.Value, heroicCost = heroic.ManaCost;

        var c = Hero("Warrior", ("war_improved_rend", 3), ("war_improved_heroic_strike", 3));
        var copies = TalentCombat.ModifyLoadout(c, Dummy(), new List<Spell> { rend, heroic });

        Assert.Equal(rendDuration + 1, copies[0].DotDamageDuration);
        Assert.Equal(45, copies[0].TalentDamagePct);
        Assert.Equal(heroicCost - 3, copies[1].ManaCost);
        // The spell book is untouched.
        Assert.Equal(rendDuration, rend.DotDamageDuration);
        Assert.Equal(heroicCost, heroic.ManaCost);
        Assert.Equal(0, rend.TalentDamagePct);
    }

    [Fact]
    public void NoTalents_MeansTheSameSpells()
    {
        var spells = Spells();
        var list = new List<Spell> { spells["Rend"] };
        Assert.Same(list, TalentCombat.ModifyLoadout(Hero("Warrior"), Dummy(), list));
    }

    [Fact]
    public void CooldownTalents_NeverGoBelowZero_AndMinRankWaits()
    {
        var spells = Spells();
        var ms = spells["Mortal Strike"];
        var c4 = Hero("Warrior", ("war_improved_mortal_strike", 4));
        var c5 = Hero("Warrior", ("war_improved_mortal_strike", 5));
        Assert.Equal(ms.Cooldown, TalentCombat.ModifyLoadout(c4, Dummy(), new() { ms })[0].Cooldown);
        Assert.Equal(Math.Max(0, ms.Cooldown - 1), TalentCombat.ModifyLoadout(c5, Dummy(), new() { ms })[0].Cooldown);
    }

    [Fact]
    public void SchoolTalents_OnlyCoverThatSchool()
    {
        var spells = Spells();
        var c = Hero("Mage", ("mag_fire_power", 5), ("mag_critical_mass", 3));
        var copies = TalentCombat.ModifyLoadout(c, Dummy(), new() { spells["Pyroblast"], spells["Frostbolt"] });
        Assert.Equal(10, copies[0].TalentDamagePct);
        Assert.Equal(6, copies[0].TalentCritPct);
        Assert.Equal(0, copies[1].TalentDamagePct);
        Assert.Equal(0, copies[1].TalentCritPct);
    }

    [Fact]
    public void CreatureTalents_CountOnlyAgainstThatKind()
    {
        var spells = Spells();
        var c = Hero("Hunter", ("hun_humanoid_slaying", 3));
        Assert.Equal(3, TalentCombat.ModifyLoadout(c, Dummy("Goblin"), new() { spells["Steady Shot"] })[0].TalentDamagePct);
        Assert.Equal(0, TalentCombat.ModifyLoadout(c, Dummy("Wolf"), new() { spells["Steady Shot"] })[0].TalentDamagePct);
    }

    [Fact]
    public void DefenceTalents_ChangeTheEnemyAttackTable()
    {
        Spells();   // loads the talent trees
        var plain = new CombatEngine(new Random(1));
        plain.StartCombat(Hero("Warrior"), Dummy(), new List<Spell>());
        var before = plain.GetEnemyAttackTable();

        var engine = new CombatEngine(new Random(1));
        engine.StartCombat(Hero("Warrior", ("war_deflection", 5), ("war_anticipation", 5), ("war_shield_specialization", 5)), Dummy(), new List<Spell>());
        var after = engine.GetEnemyAttackTable();

        Assert.Equal(before.Parry + 0.05, after.Parry, 3);
        Assert.Equal(before.Dodge + 0.05, after.Dodge, 3);
        Assert.Equal(before.Block + 0.05, after.Block, 3);
    }

    [Fact]
    public void DamageTalents_HitHarderInARealFight()
    {
        var spells = Spells();
        var strike = spells["Mortal Strike"];
        strike.CanSpellMiss = false;   // no miss / dodge noise
        int Total(Character c)
        {
            int sum = 0;
            for (int seed = 0; seed < 40; seed++)
            {
                var engine = new CombatEngine(new Random(seed));
                var enemy = Dummy();
                engine.StartCombat(c, enemy, new List<Spell> { strike });
                c.Mana = c.MaxMana = 1000;
                int hp = engine.EnemyCurrentHP;
                engine.ExecuteRound(PlayerAction.Cast(0));
                sum += hp - engine.EnemyCurrentHP;
            }
            return sum;
        }
        var plain = Hero("Warrior"); plain.Strength = 60; plain.UpdateCombatStats();
        var talented = Hero("Warrior", ("war_improved_mortal_strike", 5)); talented.Strength = 60; talented.UpdateCombatStats();
        int a = Total(plain), b = Total(talented);
        Assert.InRange(b / (double)a, 1.06, 1.14);   // +10% damage
    }

    [Fact]
    public void WorkingTalents_AreMarked_AndCustomOnesAreNot()
    {
        Spells();
        Assert.True(TalentEffects.IsWorking(TalentLibrary.Find("war_deflection")!));
        Assert.True(TalentEffects.IsWorking(TalentLibrary.Find("war_improved_rend")!));
        Assert.False(TalentEffects.IsWorking(TalentLibrary.Find("war_tactical_mastery")!));   // needs one-off code

        // A spell upgrade only works when its spell is in the game.
        TalentEffects.KnownSpellNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Rend" };
        try
        {
            Assert.True(TalentEffects.IsWorking(TalentLibrary.Find("war_improved_rend")!));
            Assert.False(TalentEffects.IsWorking(TalentLibrary.Find("war_improved_heroic_strike")!));
        }
        finally { TalentEffects.KnownSpellNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase); }
    }

    [Fact]
    public void MostNumberTalents_WorkWithTheRealSpells()
    {
        string data = Path.GetDirectoryName(FightSimulator.FindDataFile("spells.json"))!;
        TalentLibrary.LoadFolder(Path.Combine(data, "Talents"));
        TalentEffects.KnownSpellNames = new(SpellLoader.LoadSpellsFromJsonFile(Path.Combine(data, "spells.json")).Select(s => s.SpellName), StringComparer.OrdinalIgnoreCase);
        try
        {
            // Druid's spells come with the Druid class, so Druid is not counted here.
            foreach (var cls in new[] { "Warrior", "Mage", "Rogue", "Monk", "Priest", "Shaman", "Hunter", "Warlock", "Paladin" })
                Assert.True(TalentLibrary.GetTalents(cls).Count(TalentEffects.IsWorking) >= 15, $"{cls} has too few working talents");
        }
        finally { TalentEffects.KnownSpellNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase); }
    }
}
