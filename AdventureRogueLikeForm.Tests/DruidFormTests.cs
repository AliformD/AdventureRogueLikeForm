using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Druid shapeshift forms: "shift and act" in one round, Anger in Bear, Energy and combo
/// points in Cat, Mana kept aside, slow casts, Thorns, and everything undone after the fight.
/// </summary>
public class DruidFormTests
{
    private sealed class FixedRandom : Random
    {
        private readonly double _value;
        public FixedRandom(double value) { _value = value; }
        protected override double Sample() => _value;
        public override double NextDouble() => _value;
        public override int Next() => 0;
        public override int Next(int maxValue) => 0;
        public override int Next(int minValue, int maxValue) => minValue;
    }

    private static Character MakeDruid(int mana = 100) => new Character
    {
        Name = "Hero",
        ClassType = "Druid",
        Level = 10,
        Hp = 200,
        MaxHp = 200,
        Mana = mana,
        MaxMana = 100,
        Speed = 20,
        AttackPower = 20,
        SpellPower = 20,
        ResourceType = ResourceType.Mana,
    };

    private static Enemy MakeEnemy(int hp = 2000, int spd = 5)
        => new Enemy("Test Wolf", "Warrior", "Beast", hp, 20, 10, spd, false);

    private static Spell Wrath() => new() { SpellName = "Wrath", SpellClass = "Druid", RequiredForm = "Caster", School = SpellSchool.Nature,
        SpellRange = "Ranged", Damage = 20, ManaCost = 10, ResourceType = "Mana", CanSpellMiss = false };
    private static Spell Maul() => new() { SpellName = "Maul", SpellClass = "Druid", RequiredForm = "Bear", School = SpellSchool.Physical,
        SpellRange = "Melee", Damage = 20, ManaCost = 15, ResourceType = "Anger", CanSpellMiss = false };
    private static Spell Claw() => new() { SpellName = "Claw", SpellClass = "Druid", RequiredForm = "Cat", School = SpellSchool.Physical,
        SpellRange = "Melee", Damage = 15, ManaCost = 40, ResourceType = "Energy", ComboPointsGenerated = 1, CanSpellMiss = false };
    private static Spell Bite() => new() { SpellName = "Ferocious Bite", SpellClass = "Druid", RequiredForm = "Cat", School = SpellSchool.Physical,
        SpellRange = "Melee", Damage = 10, ManaCost = 35, ResourceType = "Energy", SpendsComboPoints = true, DamagePerComboPoint = 100, CanSpellMiss = false };
    private static Spell Barkskin() => new() { SpellName = "Barkskin", SpellClass = "Druid", RequiredForm = "Any", School = SpellSchool.Nature,
        SpellRange = "Ranged", ManaCost = 20, ResourceType = "Mana", IsSelfCast = true, SpellIsBuff = true, BuffDuration = 3, BuffDamageTakenPercent = -25 };
    private static Spell BearForm() => new() { SpellName = "Bear Form", SpellClass = "Druid", RequiredForm = "Any", ShiftsToForm = "Bear",
        School = SpellSchool.Physical, SpellRange = "Melee", IsSelfCast = true };

    private static CombatEngine Start(Character p, params Spell[] loadout)
    {
        var engine = new CombatEngine(new FixedRandom(0.5));
        engine.StartCombat(p, MakeEnemy(), loadout.ToList());
        return engine;
    }

    [Fact]
    public void Druid_StartsInCasterForm_OtherClassesHaveNoForm()
    {
        var druid = Start(MakeDruid(), Wrath());
        Assert.Equal(DruidForms.Caster, druid.PlayerForm);

        var warrior = MakeDruid();
        warrior.ClassType = "Warrior";
        var engine = new CombatEngine(new FixedRandom(0.5));
        engine.StartCombat(warrior, MakeEnemy(), new List<Spell> { Wrath() });
        Assert.Null(engine.PlayerForm);
    }

    [Fact]
    public void BearSpell_ShiftsAndAttacks_InTheSameRound()
    {
        var p = MakeDruid();
        var engine = Start(p, Wrath(), Maul());

        var result = engine.ExecuteRound(PlayerAction.Cast(1));

        Assert.False(result.NotEnoughResource);
        Assert.Equal(DruidForms.Bear, engine.PlayerForm);
        Assert.Equal(ResourceType.Anger, p.ResourceType);
        Assert.Contains(result.Log, e => e.Text.Contains("shift into Bear Form"));
        Assert.Contains(result.Log, e => e.Text.Contains("You cast Maul"));
        // 8% of 100 max mana to shift, then mana is kept aside (plus a round of regen).
        Assert.InRange(engine.StoredMana, 92, 100);
        Assert.Contains(engine.PlayerEffects, e => e.Name == "Bear Form" && e.ArmorModPercent > 0);
        Assert.True(p.MaxHp > 200);   // Bear Form: more max HP
    }

    [Fact]
    public void ManaSpell_InBearForm_IsPaidFromStoredMana_WithoutLeavingBear()
    {
        var p = MakeDruid();
        var engine = Start(p, Maul(), Barkskin());
        engine.ExecuteRound(PlayerAction.Cast(0));
        int storedBefore = engine.StoredMana;
        int angerBefore = p.Mana;

        engine.ExecuteRound(PlayerAction.Cast(1));

        Assert.Equal(DruidForms.Bear, engine.PlayerForm);
        Assert.True(engine.StoredMana < storedBefore + 5);   // paid 20, got a little regen back
        Assert.True(p.Mana >= angerBefore - 0);              // Anger untouched by the Mana spell (hits can add some)
    }

    [Fact]
    public void CasterSpell_FromBear_ShiftsBack_AndRestoresManaBar()
    {
        var p = MakeDruid();
        var engine = Start(p, Maul(), Wrath());
        engine.ExecuteRound(PlayerAction.Cast(0));
        Assert.Equal(ResourceType.Anger, p.ResourceType);

        engine.ExecuteRound(PlayerAction.Cast(1));

        Assert.Equal(DruidForms.Caster, engine.PlayerForm);
        Assert.Equal(ResourceType.Mana, p.ResourceType);
        Assert.Equal(100, p.MaxMana);
        Assert.Equal(200, p.MaxHp);
        Assert.DoesNotContain(engine.PlayerEffects, e => e.Name == "Bear Form");
    }

    [Fact]
    public void CatForm_ClawBuildsComboPoints_BiteSpendsThem()
    {
        var p = MakeDruid();
        var engine = Start(p, Claw(), Bite());

        Assert.False(engine.CanAffordSpell(Bite()));   // no combo points yet

        engine.ExecuteRound(PlayerAction.Cast(0));
        Assert.Equal(DruidForms.Cat, engine.PlayerForm);
        Assert.Equal(ResourceType.Energy, p.ResourceType);
        Assert.Equal(1, engine.ComboPoints);

        p.Mana = 100;   // full Energy for the finisher
        int enemyBefore = engine.EnemyCurrentHP;
        engine.ExecuteRound(PlayerAction.Cast(1));
        Assert.Equal(0, engine.ComboPoints);
        Assert.True(enemyBefore - engine.EnemyCurrentHP > 60);   // 1 combo point added 100 base damage
    }

    [Fact]
    public void Shifting_NeedsMana()
    {
        var p = MakeDruid(mana: 3);
        var engine = Start(p, Maul());

        Assert.False(engine.CanAffordSpell(Maul(), out string reason));
        Assert.Contains("mana", reason);
        var result = engine.ExecuteRound(PlayerAction.Cast(0));
        Assert.True(result.NotEnoughResource);
        Assert.Equal(DruidForms.Caster, engine.PlayerForm);
    }

    [Fact]
    public void FormSpell_OnlyShifts_AndCantBeRecastInTheSameForm()
    {
        var p = MakeDruid();
        var engine = Start(p, BearForm());
        int enemyBefore = engine.EnemyCurrentHP;

        engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.Equal(DruidForms.Bear, engine.PlayerForm);
        Assert.Equal(enemyBefore, engine.EnemyCurrentHP);
        Assert.False(engine.CanAffordSpell(BearForm()));
        Assert.Equal("8 Mana", engine.SpellCostText(BearForm()));
    }

    [Fact]
    public void CostText_ShowsTheFormChange()
    {
        var engine = Start(MakeDruid(), Wrath(), Maul());
        Assert.Equal("10 Mana", engine.SpellCostText(Wrath()));
        Assert.Equal("Bear · 15 Anger", engine.SpellCostText(Maul()));
    }

    [Fact]
    public void FightEnd_PutsTheDruidBackToNormal()
    {
        var p = MakeDruid();
        var engine = new CombatEngine(new FixedRandom(0.5));
        engine.StartCombat(p, MakeEnemy(hp: 1), new List<Spell> { Maul() });

        var result = engine.ExecuteRound(PlayerAction.Cast(0));

        Assert.True(result.Victory);
        Assert.Equal(ResourceType.Mana, p.ResourceType);
        Assert.Equal(100, p.MaxMana);
        Assert.Equal(200, p.MaxHp);
        Assert.InRange(p.Mana, 1, 100);
        Assert.DoesNotContain(engine.PlayerEffects, e => e.Name == "Bear Form");
    }

    [Fact]
    public void SlowCast_ActsAfterTheEnemy()
    {
        var slow = Wrath();
        slow.ActsLast = true;
        var engine = Start(MakeDruid(), slow);

        var result = engine.ExecuteRound(PlayerAction.Cast(0));

        int enemyTurn = result.Log.FindIndex(e => e.Text.Contains("Test Wolf's turn"));
        int yourTurn = result.Log.FindIndex(e => e.Text.Contains("Your turn"));
        Assert.True(enemyTurn >= 0 && enemyTurn < yourTurn);
    }

    [Fact]
    public void Thorns_HurtsAMeleeAttacker()
    {
        var thorns = new Spell { SpellName = "Thorns", SpellClass = "Druid", RequiredForm = "Any", School = SpellSchool.Nature, SpellRange = "Ranged",
            ManaCost = 0, IsSelfCast = true, SpellIsBuff = true, BuffDuration = 99, ThornsDamage = 30 };
        var engine = new CombatEngine(new FixedRandom(0.9));   // high roll: the enemy hits
        var enemy = MakeEnemy();
        engine.StartCombat(MakeDruid(), enemy, new List<Spell> { thorns });

        var result = engine.ExecuteRound(PlayerAction.Cast(0));
        engine.ExecuteRound(PlayerAction.Wait());

        Assert.True(engine.EnemyCurrentHP < 2000);
    }

    [Fact]
    public void OpenerOnly_WorksInRoundOneOnly()
    {
        var ravage = Claw();
        ravage.SpellName = "Ravage";
        ravage.OpenerOnly = true;
        var engine = Start(MakeDruid(), ravage, Wrath());

        Assert.True(engine.CanAffordSpell(ravage));
        engine.ExecuteRound(PlayerAction.Cast(1));
        Assert.False(engine.CanAffordSpell(ravage));
    }
}
