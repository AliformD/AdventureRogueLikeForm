using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>Spells that only a talent gives (Data/talent_spells.json): you get them, lose them, save them, cast them.</summary>
[Collection("Enemy spell library")]   // TalentLibrary and TalentSpells are shared (static)
public class TalentSpellTests
{
    private static readonly string[] Classes =
        { "Warrior", "Mage", "Rogue", "Monk", "Priest", "Shaman", "Hunter", "Warlock", "Paladin", "Druid" };

    private static List<Spell> Load()
    {
        string data = Path.GetDirectoryName(FightSimulator.FindDataFile("spells.json"))!;
        TalentLibrary.LoadFolder(Path.Combine(data, "Talents"));
        TalentSpells.Load(Path.Combine(data, "talent_spells.json"));
        var spells = SpellLoader.LoadSpellsFromJsonFile(Path.Combine(data, "spells.json"));
        TalentEffects.KnownSpellNames = new HashSet<string>(
            spells.Concat(TalentSpells.All).Select(s => s.SpellName), StringComparer.OrdinalIgnoreCase);
        return spells;
    }

    /// <summary>A level 20 warrior with 10 points in Protection rows 1-2, so row 3 (Last Stand) is open.</summary>
    private static Character ProtWarrior(List<Spell> spells, int loadoutSize = 2)
    {
        var c = new Character
        {
            ClassType = "Warrior", Level = 20, TalentPoints = 5, MaxHp = 300, Hp = 300, MaxMana = 100, Mana = 100,
            ResourceType = ResourceType.Anger, Strength = 40, Speed = 1,
        };
        var tree = TalentLibrary.Find("war_last_stand")!.Tree;
        int left = 10;
        foreach (var t in tree.Talents.Where(t => t.Row <= 2 && string.IsNullOrEmpty(t.Requires)))
        {
            int r = Math.Min(t.MaxRank, left);
            c.TalentRanks[t.Id] = r;
            left -= r;
            if (left == 0) break;
        }
        Assert.Equal(0, left);
        c.EquippedSpells = spells.Where(s => s.SpellClass == "Warrior").Take(loadoutSize).ToList();
        c.UpdateCombatStats();
        return c;
    }

    [Fact]
    public void EveryTalentThatGivesASpell_HasThatSpell_AndItIsNotInTheShop()
    {
        var spells = Load();
        Assert.True(TalentSpells.All.Count >= 70);
        foreach (var cls in Classes)
            foreach (var t in TalentLibrary.GetTalents(cls))
                foreach (var e in t.Effects.Where(e => e.Type == "GrantSpell"))
                {
                    Assert.Contains(TalentSpells.All, s => s.SpellClass == cls && s.SpellName == e.Spell);
                    Assert.True(TalentEffects.IsWorking(e), $"{t.Id} gives {e.Spell} but it is not marked working");
                    Assert.DoesNotContain(spells, s => s.SpellClass == cls && s.SpellName == e.Spell);   // not sold
                }
        Assert.All(TalentSpells.All, s => Assert.True(s.TalentGranted));
    }

    [Fact]
    public void BuyingTheTalent_GivesTheSpell_AndUndoOrResetTakesItAway()
    {
        var spells = Load();
        var c = ProtWarrior(spells);
        Assert.DoesNotContain(TalentSpells.Owned(c), s => s.SpellName == "Last Stand");

        Assert.True(TalentLibrary.TrySpend(c, "war_last_stand"));
        Assert.Contains(TalentSpells.Owned(c), s => s.SpellName == "Last Stand");
        Assert.Contains(c.EquippedSpells, s => s.SpellName == "Last Stand");   // went into a free slot

        Assert.True(TalentLibrary.TryRemoveRank(c, "war_last_stand"));
        Assert.DoesNotContain(c.EquippedSpells, s => s.SpellName == "Last Stand");

        Assert.True(TalentLibrary.TrySpend(c, "war_last_stand"));
        Assert.True(TalentLibrary.TryRespec(c));
        Assert.DoesNotContain(c.EquippedSpells, s => s.TalentGranted);
        Assert.Empty(TalentSpells.Owned(c));
    }

    [Fact]
    public void FullLoadout_KeepsTheSpellInOwnedSpells_WithoutPushingAnythingOut()
    {
        var spells = Load();
        var c = ProtWarrior(spells, loadoutSize: 6);
        var before = c.EquippedSpells.ToList();
        Assert.True(TalentLibrary.TrySpend(c, "war_last_stand"));
        Assert.Equal(before, c.EquippedSpells);
        Assert.Contains(TalentSpells.Owned(c), s => s.SpellName == "Last Stand");
    }

    [Fact]
    public void SavedLoadout_KeepsTheTalentSpell_AndDropsItWhenTheTalentIsGone()
    {
        var spells = Load();
        var c = ProtWarrior(spells);
        Assert.True(TalentLibrary.TrySpend(c, "war_last_stand"));

        var dto = SaveSystem.CaptureCharacter(c);
        var back = SaveSystem.HydrateCharacter(dto, spells);
        Assert.Contains(back.EquippedSpells, s => s.SpellName == "Last Stand");

        dto.TalentRanks.Remove("war_last_stand");   // e.g. a save from before this talent existed
        var without = SaveSystem.HydrateCharacter(dto, spells);
        Assert.DoesNotContain(without.EquippedSpells, s => s.SpellName == "Last Stand");
    }

    [Fact]
    public void EveryTalentSpell_CanBeCastInAFight()
    {
        Load();
        foreach (var spell in TalentSpells.All)
        {
            var c = new Character
            {
                ClassType = spell.SpellClass, Level = 40, MaxHp = 400, Hp = 200, MaxMana = 500, Mana = 500,
                ResourceType = ResourceType.Mana, Strength = 40, Intellect = 40, Speed = 1,
            };
            c.UpdateCombatStats();
            c.Mana = 500;
            var engine = new CombatEngine(new Random(1));
            engine.StartCombat(c, new Enemy("Dummy", "Warrior", "Wolf", 5000, 5, 0, 1, false), new List<Spell> { spell });
            var ex = Record.Exception(() =>
            {
                for (int round = 0; round < 3; round++)
                    if (engine.ExecuteRound(PlayerAction.Cast(0)).CombatEnded) break;
            });
            Assert.True(ex == null, $"{spell.SpellClass} {spell.SpellName} crashed: {ex}");
        }
    }

    [Fact]
    public void HoverText_DescribesTheNewSpell()
    {
        Load();
        var c = new Character { ClassType = "Warrior", Level = 20, ResourceType = ResourceType.Anger };
        var lines = TalentText.Describe(c, TalentLibrary.Find("war_last_stand")!, false);
        Assert.Contains(lines, l => l.StartsWith("New spell: Last Stand"));
        Assert.DoesNotContain(lines, l => l.Contains("not in the game", StringComparison.OrdinalIgnoreCase));
    }
}
