using AdventureRogueLikeForm.Logic;
using Newtonsoft.Json;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Every spell of a finished class must say what it does and actually do something in the data.
/// Classes are added to the list as Phase 6A finishes them.
/// </summary>
public class Phase6AClassCompletenessTests
{
    public static IEnumerable<object[]> FinishedClasses()
    {
        yield return new object[] { "Mage" };
        yield return new object[] { "Rogue" };
        yield return new object[] { "Priest" };
        yield return new object[] { "Hunter" };
        yield return new object[] { "Warlock" };
        yield return new object[] { "Paladin" };
    }

    [Theory]
    [MemberData(nameof(FinishedClasses))]
    public void EverySpell_HasADescriptionAndAnEffect(string className)
    {
        var spells = JsonConvert.DeserializeObject<List<Spell>>(File.ReadAllText(FindDataFile("spells.json")))!
            .Where(s => s.SpellClass == className).ToList();
        Assert.NotEmpty(spells);

        foreach (var spell in spells)
        {
            Assert.False(string.IsNullOrWhiteSpace(spell.Description), $"{className} {spell.SpellName} has no description");
            Assert.True(HasAnEffect(spell), $"{className} {spell.SpellName} does nothing in the data");
        }
    }

    [Theory]
    [MemberData(nameof(FinishedClasses))]
    public void EverySpell_HasAUniqueNameInItsClass_AndAnUnlockLevel(string className)
    {
        var spells = JsonConvert.DeserializeObject<List<Spell>>(File.ReadAllText(FindDataFile("spells.json")))!
            .Where(s => s.SpellClass == className).ToList();

        Assert.Equal(spells.Count, spells.Select(s => s.SpellName).Distinct().Count());
        Assert.All(spells, s => Assert.InRange(s.UnlockLevel, 1, 50));
    }

    private static bool HasAnEffect(Spell s)
        => (s.Damage ?? 0) > 0 || s.DotDamage.HasValue || s.HealAmount.HasValue || s.HealPercentMaxHp.HasValue
           || s.SpellIsBuff || !string.IsNullOrEmpty(s.CrowdControlEffect)
           || s.RestoreResourcePercent.HasValue || s.ResetsCooldowns || s.DispelsEnemyBuffs.HasValue
           || s.IsDebuff || s.RemovesOwnCC || s.SelfDamagePercentMaxHp.HasValue || s.ExtendsDotsByTurns.HasValue || s.DrainsEnemyResource.HasValue || (s.AttackPowerModifier ?? s.SpellPowerModifier ?? 0f) > 0f;

    private static string FindDataFile(string fileName)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            foreach (var path in new[]
            {
                Path.Combine(dir.FullName, "Data", fileName),
                Path.Combine(dir.FullName, "AdventureRogueLikeForm", "Data", fileName)
            })
            {
                if (File.Exists(path)) return path;
            }
            dir = dir.Parent;
        }
        throw new FileNotFoundException($"Could not find Data/{fileName}");
    }
}
