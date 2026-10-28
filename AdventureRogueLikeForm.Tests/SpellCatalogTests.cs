using System.Globalization;
using AdventureRogueLikeForm.Logic;
using ClosedXML.Excel;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// The spell spreadsheet docs/spells/spell_sheet.xlsx (a "Summary" tab and a "Spells" tab).
///
/// It is made from spells.json. This test fails when the saved file no longer matches the
/// spells, so the sheet can't quietly go out of date. To refresh it after changing spells, run:
///   UPDATE_SPELL_SHEET=1 dotnet test --filter SpellCatalogTests
/// </summary>
public class SpellCatalogTests
{
    private const string FileName = "spell_sheet.xlsx";
    private const string Refresh = "Run: UPDATE_SPELL_SHEET=1 dotnet test --filter SpellCatalogTests";

    private static string DocsFolder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AdventureRogueLikeForm.slnx")))
            dir = dir.Parent;
        Assert.True(dir != null, "Could not find the repo folder (AdventureRogueLikeForm.slnx).");
        return Path.Combine(dir!.FullName, "docs", "spells");
    }

    private static void Fill(IXLWorksheet sheet, (string[] Header, List<string[]> Rows) table)
    {
        for (int c = 0; c < table.Header.Length; c++)
            sheet.Cell(1, c + 1).Value = table.Header[c];
        for (int r = 0; r < table.Rows.Count; r++)
            for (int c = 0; c < table.Rows[r].Length; c++)
            {
                string text = table.Rows[r][c];
                var cell = sheet.Cell(r + 2, c + 1);
                // Numbers go in as real numbers so Excel can sum, average and sort them.
                if (text.Length > 0 && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double n))
                    cell.Value = n;
                else
                    cell.Value = text;
            }

        var header = sheet.Row(1);
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#E8D9B0");
        sheet.SheetView.FreezeRows(1);
        sheet.Range(1, 1, Math.Max(2, table.Rows.Count + 1), table.Header.Length).SetAutoFilter();
        sheet.Columns().AdjustToContents(1, 60);
        foreach (var col in sheet.ColumnsUsed()) if (col.Width > 60) col.Width = 60;
    }

    private static XLWorkbook Build(IEnumerable<Spell> spells)
    {
        var book = new XLWorkbook();
        var spellList = spells.ToList();
        Fill(book.AddWorksheet("Summary"), SpellCatalog.SummaryTable(spellList));
        Fill(book.AddWorksheet("Spells"), SpellCatalog.SheetTable(spellList));
        return book;
    }

    /// <summary>What a cell shows, so numbers read the same whichever way they were stored.</summary>
    private static string Shown(IXLCell cell)
        => cell.DataType == XLDataType.Number
            ? cell.GetDouble().ToString("0.##", CultureInfo.InvariantCulture)
            : cell.GetString();

    private static void AssertSame(IXLWorksheet saved, (string[] Header, List<string[]> Rows) expected)
    {
        string name = saved.Name;
        Assert.True(saved.LastRowUsed()?.RowNumber() == expected.Rows.Count + 1
                    && saved.LastColumnUsed()?.ColumnNumber() == expected.Header.Length,
                    $"docs/spells/{FileName} (tab {name}) is out of date. {Refresh}");
        for (int c = 0; c < expected.Header.Length; c++)
            Assert.True(Shown(saved.Cell(1, c + 1)) == expected.Header[c], $"Tab {name} header is out of date. {Refresh}");
        for (int r = 0; r < expected.Rows.Count; r++)
            for (int c = 0; c < expected.Header.Length; c++)
                Assert.True(Shown(saved.Cell(r + 2, c + 1)) == expected.Rows[r][c],
                    $"docs/spells/{FileName} (tab {name}, row {r + 2}, {expected.Header[c]}) is out of date. {Refresh}");
    }

    [Fact]
    public void SpellSheetFile_IsUpToDate()
    {
        var spells = FightSimulator.LoadGameData().ToList();
        string path = Path.Combine(DocsFolder(), FileName);
        if (Environment.GetEnvironmentVariable("UPDATE_SPELL_SHEET") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var book = Build(spells);
            book.SaveAs(path);
            return;
        }
        Assert.True(File.Exists(path), $"{FileName} is missing. {Refresh}");
        using var saved = new XLWorkbook(path);
        AssertSame(saved.Worksheet("Summary"), SpellCatalog.SummaryTable(spells));
        AssertSame(saved.Worksheet("Spells"), SpellCatalog.SheetTable(spells));
    }

    [Fact]
    public void Sheet_HasOneRowPerSpell()
    {
        var spells = new List<Spell>
        {
            new() { SpellName = "Big, Bad \"Bolt\"", SpellClass = "Mage", SpellType = "Damage", SpellRange = "Ranged", Description = "a, b", Cooldown = 3, ManaCost = 20, Damage = 10 },
            new() { SpellName = "Mend", SpellClass = "Priest", SpellType = "Heal", SpellRange = "Self", Cooldown = 1, ManaCost = 10, HealAmount = 30 },
        };
        var table = SpellCatalog.SheetTable(spells);
        Assert.Equal(2, table.Rows.Count);
        Assert.Equal("Big, Bad \"Bolt\"", table.Rows[0][1]);
        Assert.Equal(table.Header.Length, table.Rows[0].Length);
    }

    [Fact]
    public void Summary_CountsAndAveragesPerClass_AndTotals()
    {
        var spells = new List<Spell>
        {
            new() { SpellName = "A", SpellClass = "Mage", SpellType = "Damage", SpellRange = "Ranged", Cooldown = 2, ManaCost = 10, IsDamageOverTime = true, DotDamage = 5, DotDamageDuration = 3 },
            new() { SpellName = "B", SpellClass = "Mage", SpellType = "Heal", SpellRange = "Self", Cooldown = 4, ManaCost = 20, HealAmount = 5 },
        };
        var (header, rows) = SpellCatalog.SummaryTable(spells);
        Assert.Equal(2, rows.Count); // Mage + ALL CLASSES
        Assert.Equal("Mage", rows[0][0]);
        Assert.Equal("3", rows[0][Array.IndexOf(header, "Average Cooldown")]); // (2+4)/2
        Assert.Equal("1", rows[0][Array.IndexOf(header, "With DoT")]);
        Assert.Equal("ALL CLASSES", rows[1][0]);
    }
}
