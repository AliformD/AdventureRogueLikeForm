using AdventureRogueLikeForm.Logic;
using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>Talent chance effects (procs), rule changes and quick-time talents in real fights.</summary>
[Collection("Enemy spell library")]   // TalentLibrary is shared (static)
public class TalentProcTests
{
    private sealed class Press : ICombatReactions
    {
        private readonly ReactionResult _result;
        public Press(ReactionResult result) => _result = result;
        public ReactionResult React(ReactionRequest request) => _result;
    }

    private static Dictionary<string, Spell> Spells()
    {
        string data = Path.GetDirectoryName(FightSimulator.FindDataFile("spells.json"))!;
        TalentLibrary.LoadFolder(Path.Combine(data, "Talents"));
        TalentEffects.KnownSpellNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return SpellLoader.LoadSpellsFromJsonFile(Path.Combine(data, "spells.json"))
            .GroupBy(s => s.SpellName).ToDictionary(g => g.Key, g => g.First());
    }

    private static Character Hero(string cls, ResourceType res, params (string id, int rank)[] ranks)
    {
        var c = new Character
        {
            ClassType = cls, Level = 20, MaxHp = 400, Hp = 400, MaxMana = 100, Mana = 100, ResourceType = res,
            Strength = 40, Intellect = 40, Speed = 1,
        };
        foreach (var (id, rank) in ranks) c.TalentRanks[id] = rank;
        c.UpdateCombatStats();
        return c;
    }

    private static Enemy Dummy(int atk = 1, int spd = 1) => new("Dummy", "Warrior", "Wolf", 50000, atk, 0, spd, false);

    [Fact]
    public void DeepWounds_MakesCritsBleed()
    {
        var spells = Spells();
        var strike = spells["Mortal Strike"];
        strike.CanSpellMiss = false;
        bool sawCrit = false;
        for (int seed = 0; seed < 200 && !sawCrit; seed++)
        {
            var c = Hero("Warrior", ResourceType.Anger, ("war_deep_wounds", 3));
            c.CritRating = 400;
            var engine = new CombatEngine(new Random(seed));
            engine.StartCombat(c, Dummy(), new List<Spell> { strike });
            c.Mana = c.MaxMana;
            var result = engine.ExecuteRound(PlayerAction.Cast(0));
            if (result.Log.Any(l => l.Text.Contains("CRITICAL!") && l.Text.Contains("damage dealt")))
            {
                sawCrit = true;
                Assert.Contains(result.Log, l => l.Text.Contains("Deep Wounds"));
            }
        }
        Assert.True(sawCrit, "no crit in 200 tries");
    }

    [Fact]
    public void AngerManagement_GivesAngerEveryRound()
    {
        var spells = Spells();
        int AngerAfterWait(Character c)
        {
            var engine = new CombatEngine(new Random(3));
            engine.StartCombat(c, Dummy(atk: 0), new List<Spell> { spells["Heroic Strike"] });
            c.Mana = 0;
            engine.ExecuteRound(PlayerAction.Wait());
            return c.Mana;
        }
        int plain = AngerAfterWait(Hero("Warrior", ResourceType.Anger));
        int talented = AngerAfterWait(Hero("Warrior", ResourceType.Anger, ("war_anger_management", 1)));
        Assert.Equal(plain + 3, talented);
    }

    [Fact]
    public void BrainFreeze_PerfectPressFreezes_GoodPressDoesNot()
    {
        var spells = Spells();
        bool Frozen(ReactionResult press)
        {
            var bolt = spells["Frostbolt"];
            bolt.CanSpellMiss = false;
            bolt.CrowdControlEffect = null!;   // only the talent may freeze
            var engine = new CombatEngine(new Random(5)) { Reactions = new Press(press) };
            engine.StartCombat(Hero("Mage", ResourceType.Mana, ("mag_brain_freeze", 2)), Dummy(), new List<Spell> { bolt });
            var result = engine.ExecuteRound(PlayerAction.Cast(0));
            return result.Log.Any(l => l.Text.Contains("is frozen for"));   // the freeze wears off at round end
        }
        Assert.True(Frozen(ReactionResult.Perfect));
        Assert.False(Frozen(ReactionResult.Good));
    }

    [Fact]
    public void PerfectGuard_PerfectPressBlocksTheWholeHit()
    {
        var spells = Spells();
        int DamageTaken(params (string, int)[] ranks)
        {
            int total = 0;
            for (int seed = 0; seed < 20; seed++)
            {
                var c = Hero("Warrior", ResourceType.Anger, ranks);
                var engine = new CombatEngine(new Random(seed)) { Reactions = new Press(ReactionResult.Perfect) };
                engine.StartCombat(c, Dummy(atk: 30), new List<Spell> { spells["Heroic Strike"] });
                engine.ExecuteRound(PlayerAction.Wait());
                total += 400 - c.Hp;
            }
            return total;
        }
        Assert.True(DamageTaken() > 0);
        Assert.Equal(0, DamageTaken(("war_perfect_guard", 2)));
    }

    [Fact]
    public void QuickTimeTalents_UseTheirFallbackChance_WhenQtesAreOff()
    {
        var spells = Spells();
        int fired = 0;
        for (int seed = 0; seed < 400; seed++)
        {
            var bolt = spells["Frostbolt"];
            bolt.CanSpellMiss = false;
            bolt.CrowdControlEffect = null!;
            var engine = new CombatEngine(new Random(seed));   // Reactions null = QTEs off
            engine.StartCombat(Hero("Mage", ResourceType.Mana, ("mag_brain_freeze", 2)), Dummy(), new List<Spell> { bolt });
            var result = engine.ExecuteRound(PlayerAction.Cast(0));
            if (result.Log.Any(l => l.Text.Contains("is frozen for"))) fired++;
        }
        Assert.InRange(fired / 400.0, 0.13, 0.27);   // fallback 20% at 2 ranks
    }

    [Fact]
    public void Initiative_FirstActionAlwaysGoesFirst()
    {
        var spells = Spells();
        var strike = spells["Mortal Strike"];
        var c = Hero("Rogue", ResourceType.Energy, ("rog_initiative", 3));
        var engine = new CombatEngine(new Random(1));
        engine.StartCombat(c, Dummy(spd: 999), new List<Spell> { strike });
        c.Mana = c.MaxMana;
        var result = engine.ExecuteRound(PlayerAction.Cast(0));
        Assert.Contains(result.Log, l => l.Text.Contains("Initiative"));
    }

    [Fact]
    public void SpiritOfRedemption_SavesYouOnce()
    {
        var spells = Spells();
        var c = Hero("Priest", ResourceType.Mana, ("pri_spirit_of_redemption", 1));
        c.Hp = 1;
        var engine = new CombatEngine(new Random(2));
        engine.StartCombat(c, Dummy(atk: 500), new List<Spell> { spells["Smite"] });
        var result = engine.ExecuteRound(PlayerAction.Wait());
        Assert.False(result.CombatEnded && !result.Victory && c.Hp <= 0, "should have survived the first killing blow");
        Assert.Contains(result.Log, l => l.Text.Contains("Spirit of Redemption"));
    }

    [Fact]
    public void ProcRuleAndQteTalents_AreMarkedWorking()
    {
        Spells();
        foreach (var id in new[] { "war_deep_wounds", "war_anger_management", "mag_brain_freeze", "war_perfect_guard", "rog_initiative", "pri_spirit_of_redemption" })
            Assert.True(TalentEffects.IsWorking(TalentLibrary.Find(id)!), id);
    }
}
