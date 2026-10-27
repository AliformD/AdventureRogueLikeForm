using System.Text;
using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// The spell spreadsheets in docs/spells/ (spell_sheet.csv and spell_summary.csv).
///
/// They are made from spells.json. These tests fail when the saved files no longer match
/// the spells, so the sheets can't quietly go out of date. To refresh them after changing
/// spells, run:   UPDATE_SPELL_SHEET=1 dotnet test --filter SpellCatalogTests
/// </summary>
public class SpellCatalogTests
{
    private static string DocsFolder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AdventureRogueLikeForm.slnx")))
            dir = dir.Parent;
        Assert.True(dir != null, "Could not find the repo folder (AdventureRogueLikeForm.slnx).");
        return Path.Combine(dir!.FullName, "docs", "spells");
    }

    // Git may change line endings on checkout, and ReadAllText drops the byte order mark, so ignore both.
    private static string Plain(string text) => text.TrimStart('\uFEFF').Replace("\r\n", "\n");

    private static void CheckFile(string fileName, string expected)
    {
        string path = Path.Combine(DocsFolder(), fileName);
        if (Environment.GetEnvironmentVariable("UPDATE_SPELL_SHEET") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, expected, new UTF8Encoding(false)); // the BOM is already in the text
            return;
        }
        Assert.True(File.Exists(path), $"{fileName} is missing. Run: UPDATE_SPELL_SHEET=1 dotnet test --filter SpellCatalogTests");
        // ReadAllText drops the byte order mark when it reads, so compare without it.
        Assert.True(Plain(File.ReadAllText(path)) == Plain(expected),
            $"docs/spells/{fileName} is out of date. Run: UPDATE_SPELL_SHEET=1 dotnet test --filter SpellCatalogTests");
    }

    [Fact]
    public void SpellSheet_IsUpToDate() => CheckFile("spell_sheet.csv", SpellCatalog.BuildSheet(FightSimulator.LoadGameData()));

    [Fact]
    public void SpellSummary_IsUpToDate() => CheckFile("spell_summary.csv", SpellCatalog.BuildSummary(FightSimulator.LoadGameData()));

    [Fact]
    public void Sheet_HasOneRowPerSpell_AndQuotesCommas()
    {
        var spells = new List<Spell>
        {
            new() { SpellName = "Big, Bad \"Bolt\"", SpellClass = "Mage", SpellType = "Damage", SpellRange = "Ranged", Description = "a, b", Cooldown = 3, ManaCost = 20, Damage = 10 },
            new() { SpellName = "Mend", SpellClass = "Priest", SpellType = "Heal", SpellRange = "Self", Cooldown = 1, ManaCost = 10, HealAmount = 30 },
        };
        var lines = SpellCatalog.BuildSheet(spells).TrimEnd().Split("\r\n");
        Assert.Equal(3, lines.Length); // header + 2 spells
        Assert.Contains("\"Big, Bad \"\"Bolt\"\"\"", lines[1]);
    }

    [Fact]
    public void Summary_CountsAndAveragesPerClass_AndTotals()
    {
        var spells = new List<Spell>
        {
            new() { SpellName = "A", SpellClass = "Mage", SpellType = "Damage", SpellRange = "Ranged", Cooldown = 2, ManaCost = 10, IsDamageOverTime = true, DotDamage = 5, DotDamageDuration = 3 },
            new() { SpellName = "B", SpellClass = "Mage", SpellType = "Heal", SpellRange = "Self", Cooldown = 4, ManaCost = 20, HealAmount = 5 },
        };
        var lines = SpellCatalog.BuildSummary(spells).TrimEnd().Split("\r\n");
        Assert.Equal(3, lines.Length); // header + Mage + ALL CLASSES
        Assert.StartsWith("Mage,", lines[1].TrimStart('﻿'));
        Assert.Contains(",3,", lines[1] + ","); // average cooldown (2+4)/2
        Assert.StartsWith("ALL CLASSES", lines[2]);
    }
}
