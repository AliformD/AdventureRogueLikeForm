using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Controllers;
using Newtonsoft.Json;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Druid is a full playable class (2026-12-16): class data, spells for every form, gear rules,
/// talents, and it holds its own in the fight simulator next to the other classes.
/// </summary>
[Collection("Enemy spell library")]   // loads the shared data libraries
public class DruidClassTests
{
    private static readonly string[] Forms = { "Caster", "Bear", "Cat", "Any", "Bear or Cat", "Moonkin" };

    private static List<Spell> DruidSpells()
        => FightSimulator.LoadGameData().Where(s => s.SpellClass == "Druid").ToList();

    [Fact]
    public void Druid_IsInTheClassData_AndStartsUnlocked()
    {
        FightSimulator.LoadGameData();
        var def = ClassDefinitionLoader.GetDefinition("Druid");
        Assert.NotNull(def);
        Assert.Contains("Druid", GameRun.BaseUnlockedClasses);

        var druid = GameRun.CreatePlayerForClass("Druid");
        Assert.Equal(ResourceType.Mana, druid.ResourceType);
        Assert.True(druid.MaxHp > 0 && druid.MaxMana > 0);
        Assert.True(druid.UsesDexterityForAttackPower);
    }

    [Fact]
    public void NewDruid_StartsWithWrathFirst_AndAHeal()
    {
        var starter = RunFlowController.StarterSpells("Druid", FightSimulator.LoadGameData());
        Assert.Equal("Wrath", starter[0].SpellName);
        Assert.Contains(starter, s => s.SpellName == "Healing Touch");
    }

    [Fact]
    public void EverySpell_NamesAValidForm_AndResource()
    {
        var spells = DruidSpells();
        Assert.True(spells.Count >= 30, $"only {spells.Count} Druid spells");
        foreach (var s in spells)
        {
            Assert.Contains(s.RequiredForm, Forms);
            Assert.Contains(s.ResourceType, new[] { "Mana", "Anger", "Energy" });
            Assert.InRange(s.UnlockLevel, 1, 50);
            Assert.False(string.IsNullOrWhiteSpace(s.Description), s.SpellName);
            if (s.RequiredForm == "Bear") Assert.Equal("Anger", s.ResourceType);
            if (s.RequiredForm == "Cat") Assert.Equal("Energy", s.ResourceType);
        }
        Assert.Equal(spells.Count, spells.Select(s => s.SpellName).Distinct().Count());
    }

    [Fact]
    public void Kit_HasBearAndCatForms_BuildersAndFinishers()
    {
        var spells = DruidSpells();
        Assert.Contains(spells, s => s.ShiftsToForm == "Bear");
        Assert.Contains(spells, s => s.ShiftsToForm == "Cat");
        Assert.Contains(spells, s => (s.ComboPointsGenerated ?? 0) > 0);
        Assert.Contains(spells, s => s.SpendsComboPoints);
        // Bear is reachable early (Classic level 10 -> game level 8).
        Assert.Contains(spells, s => s.RequiredForm == "Bear" && s.UnlockLevel <= 8);
    }

    [Fact]
    public void TalentOnlySpells_AreNotGivenToEveryDruid()
    {
        var baseline = DruidSpells().Select(s => s.SpellName).ToHashSet();
        string path = FightSimulator.FindDataFile("talent_spells.json");
        var talentSpells = JsonConvert.DeserializeObject<List<Spell>>(File.ReadAllText(path))!;
        Assert.NotEmpty(talentSpells);
        foreach (var s in talentSpells.Where(s => s.SpellClass == "Druid"))
            Assert.DoesNotContain(s.SpellName, baseline);
        foreach (var name in new[] { "Moonkin Form", "Swiftmend", "Nature's Swiftness", "Feral Charge", "Insect Swarm" })
            Assert.DoesNotContain(name, baseline);
    }

    [Fact]
    public void Druid_WearsLeather_NotMail()
    {
        var druid = GameRun.CreatePlayerForClass("Druid");
        druid.Level = 50;
        var leather = new GearItem { ItemName = "Hide Vest", Material = "Leather", Slot = "Chest" };
        var mail = new GearItem { ItemName = "Chain Vest", Material = "Chainmail", Slot = "Chest" };
        Assert.Null(leather.CannotEquipReason(druid));
        Assert.NotNull(mail.CannotEquipReason(druid));
    }

    [Fact]
    public void DruidWeapon_KeepsItsClass_AfterSaveAndLoad()
    {
        var druid = GameRun.CreatePlayerForClass("Druid");
        var gen = new LootGenerator(new Random(7));
        GearItem? weapon = null;
        for (int i = 0; i < 400 && weapon == null; i++)
        {
            var item = gen.Generate(druid);
            if (item.Slot == "Weapon" && item.AllowedClasses?.Count == 1) weapon = item;
        }
        Assert.NotNull(weapon);
        var back = LootGenerator.DecodeItemId(weapon!.ItemId);
        Assert.NotNull(back);
        Assert.Equal(new[] { "Druid" }, back!.AllowedClasses);
    }

    [Fact]
    public void Druid_TalentSpells_UseTheFormEngine_AndAreNotBaseline()
    {
        var talentSpells = JsonConvert.DeserializeObject<List<Spell>>(File.ReadAllText(FightSimulator.FindDataFile("talent_spells.json")))!;
        var moonkin = talentSpells.Single(s => s.SpellName == "Moonkin Form");
        Assert.Equal("Moonkin", moonkin.ShiftsToForm);   // a real form, not a plain buff

        var baseline = JsonConvert.DeserializeObject<List<Spell>>(File.ReadAllText(FightSimulator.FindDataFile("spells.json")))!
            .Where(s => s.SpellClass == "Druid").Select(s => s.SpellName).ToHashSet();
        Assert.DoesNotContain(talentSpells.Where(s => s.SpellClass == "Druid"), s => baseline.Contains(s.SpellName));
    }

    [Fact]
    public void Druid_HoldsItsOwn_InTheSimulator()
    {
        var spells = FightSimulator.LoadGameData();
        foreach (var variant in new[] { "Druid", "Druid/Bear", "Druid/Cat" })
            foreach (int level in new[] { 20, 40 })
            {
                var r = FightSimulator.Simulate(variant, level, 120, spells, seed: 42 + level);
                Assert.InRange(r.WinRate, 45, 100);
            }
    }
}
