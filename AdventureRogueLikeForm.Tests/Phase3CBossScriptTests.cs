using AdventureRogueLikeForm.Logic;
using Newtonsoft.Json;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests for Phase 3C: every boss has a script of 3-5 moves and uses them in order.
/// </summary>
public class Phase3CBossScriptTests
{
    private static Character MakePlayer() => new Character
    {
        Name = "Hero",
        ClassType = "Warrior",
        Level = 10,
        Hp = 5000,
        MaxHp = 5000,
        Mana = 50,
        MaxMana = 100,
        Speed = 100,
    };

    private static Spell Move(string name, int cd = 0) => new()
    {
        SpellName = name,
        SpellType = "Damage",
        SpellRange = "Ranged",
        School = SpellSchool.Fire,
        ManaCost = 0,
        Cooldown = cd,
        SpellPowerModifier = 1.0f,
    };

    private static Enemy ScriptedBoss(params Spell[] moves)
    {
        var boss = new Enemy("Test Boss", "Boss", "Boss", 5000, 20, 10, 10, true) { UsesScript = true };
        boss.Spells.AddRange(moves);
        return boss;
    }

    private static List<string> CastNames(CombatEngine engine, int rounds)
    {
        var names = new List<string>();
        for (int i = 0; i < rounds; i++)
        {
            var result = engine.ExecuteRound(PlayerAction.Wait());
            foreach (var entry in result.Log)
            {
                int at = entry.Text.IndexOf(" casts ", StringComparison.Ordinal);
                if (at >= 0) names.Add(entry.Text[(at + 7)..].TrimEnd('!'));
            }
        }
        return names;
    }

    [Fact]
    public void Boss_UsesItsMovesInOrder_ThenRepeats()
    {
        var boss = ScriptedBoss(Move("A"), Move("B"), Move("C"));
        var engine = new CombatEngine(new Random(1));
        engine.StartCombat(MakePlayer(), boss, new List<Spell>());

        Assert.Equal(new[] { "A", "B", "C", "A", "B" }, CastNames(engine, 5));
    }

    [Fact]
    public void Boss_SkipsAMoveThatIsOnCooldown_AndCarriesOn()
    {
        var boss = ScriptedBoss(Move("A", cd: 10), Move("B"));
        var engine = new CombatEngine(new Random(1));
        engine.StartCombat(MakePlayer(), boss, new List<Spell>());

        Assert.Equal(new[] { "A", "B", "B", "B" }, CastNames(engine, 4));
    }

    [Fact]
    public void BossFile_EveryBossHasThreeToFiveRealMoves()
    {
        var file = JsonConvert.DeserializeObject<EnemySpellFile>(File.ReadAllText(FindDataFile("enemy_spells.json")))!;
        var known = file.Spells.Select(s => s.SpellName).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var name in BossRegistry.All.Select(b => b.BossName).Distinct())
        {
            Assert.True(file.Bosses.TryGetValue(name, out var moves), $"{name} has no script");
            Assert.InRange(moves!.Count, 3, 5);
            foreach (var move in moves)
                Assert.Contains(move, known);
        }
    }

    [Fact]
    public void CreatedBoss_GetsItsScript()
    {
        var file = JsonConvert.DeserializeObject<EnemySpellFile>(File.ReadAllText(FindDataFile("enemy_spells.json")))!;
        EnemySpellLibrary.Use(file);

        var boss = BossRegistry.CreateBoss(BossRegistry.All.First(b => b.BossName == "Ice Wyrm"), "Boss");

        Assert.True(boss.UsesScript);
        Assert.Equal(file.Bosses["Ice Wyrm"].Count, boss.Spells.Count);
    }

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
