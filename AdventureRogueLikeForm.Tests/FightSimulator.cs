using System.Text;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Controllers;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Plays lots of automatic fights so class balance can be judged with numbers.
///
/// The "player" is a simple bot: it heals when low, otherwise casts the ready spell that
/// looks strongest. It has no gear and no potions, so the numbers are a baseline and
/// show how the classes compare to each other, not how a real run goes.
/// </summary>
public static class FightSimulator
{
    public const int MaxRounds = 60;

    public static readonly string[] Classes =
        { "Warrior", "Paladin", "Hunter", "Rogue", "Monk", "Shaman", "Priest", "Mage", "Warlock", "Druid" };

    /// <summary>Extra rows for the full simulator run: a Druid that stays in Bear, and one that stays in Cat.</summary>
    public static readonly string[] DruidVariants = { "Druid/Bear", "Druid/Cat" };

    public class Result
    {
        public string Class = "";
        public int Level;
        public int Fights;
        public int Wins;
        public int Timeouts;
        public long RoundsTotal;
        public long HpLeftPercentOnWins;
        public long DamageDealt;
        public long DamageTaken;

        public double WinRate => Fights == 0 ? 0 : 100.0 * Wins / Fights;
        public double AverageRounds => Fights == 0 ? 0 : (double)RoundsTotal / Fights;
        public double AverageHpLeft => Wins == 0 ? 0 : (double)HpLeftPercentOnWins / Wins;
    }

    /// <summary>Loads the game's data files once so enemies, classes and spells match the real game.</summary>
    public static List<Spell> LoadGameData()
    {
        ClassDefinitionLoader.LoadFromJson(FindDataFile("ClassDefinitions.json"));
        var spells = SpellLoader.LoadSpellsFromJsonFile(FindDataFile("spells.json"));
        EnemyAttributes.Load(FindDataFile("enemy_attributes.json"));
        EnemySpellLibrary.Load(FindDataFile("enemy_spells.json"), spells);
        return spells;
    }

    public static Result Simulate(string className, int level, int fights, List<Spell> allSpells, int seed,
        Func<int, ICombatReactions?>? reactions = null)
    {
        var result = new Result { Class = className, Level = level };
        var rng = new Random(seed);

        for (int i = 0; i < fights; i++)
        {
            var player = CreatePlayer(className, level, allSpells, out var loadout);
            var enemy = EnemyGenerator.GenerateEnemy(level, player, rng: new Random(rng.Next()));
            var engine = new CombatEngine(new Random(rng.Next()));
            engine.Reactions = reactions?.Invoke(i);
            engine.StartCombat(player, enemy, loadout);

            int rounds = 0;
            bool won = false, over = false;
            for (int guard = 0; guard < MaxRounds * 4 && !over; guard++)
            {
                var action = ChooseAction(engine, player, loadout);
                int turnBefore = engine.TurnCount;
                var snap = engine.TakeSnapshot();
                var round = engine.ExecuteRound(action);
                var after = engine.TakeSnapshot();
                result.DamageDealt += Math.Max(0, snap.EnemyHp - after.EnemyHp);
                result.DamageTaken += Math.Max(0, snap.PlayerHp - after.PlayerHp);
                if (round.NotEnoughResource && action.Kind != PlayerActionKind.Wait)
                    round = engine.ExecuteRound(PlayerAction.Wait());   // move not allowed (CC, etc.): skip the turn

                if (engine.TurnCount != turnBefore || round.CombatEnded) rounds++;   // a fight can end mid-round
                else if (action.Kind == PlayerActionKind.Wait && !round.CombatEnded) rounds++;   // never get stuck

                if (round.CombatEnded) { over = true; won = round.Victory; }
                else if (rounds >= MaxRounds) break;
            }

            result.Fights++;
            result.RoundsTotal += rounds;
            if (!over) result.Timeouts++;
            else if (won)
            {
                result.Wins++;
                result.HpLeftPercentOnWins += 100L * Math.Max(0, player.Hp) / Math.Max(1, player.MaxHp);
            }
        }
        return result;
    }

    /// <summary>
    /// "Druid/Bear" or "Druid/Cat" plays a Druid that sticks to one animal form (plus Any-form buffs and one
    /// caster heal), like a Feral player would. Plain "Druid" plays a caster (Balance/Restoration).
    /// </summary>
    private static (string cls, string? form) SplitVariant(string className)
    {
        int slash = className.IndexOf('/');
        return slash < 0 ? (className, null) : (className[..slash], className[(slash + 1)..]);
    }

    private static List<Spell> DruidSpells(List<Spell> unlocked, string? form)
    {
        form ??= "Caster";
        var mine = unlocked.Where(s => string.Equals(s.RequiredForm, form, StringComparison.OrdinalIgnoreCase)).ToList();
        if (mine.Count == 0) form = "Caster";   // the form isn't learned yet at this level
        if (form == "Caster") return unlocked.Where(s => s.RequiredForm is "Caster" or "Any" && string.IsNullOrEmpty(s.ShiftsToForm)).ToList();
        // Animal forms: their attacks, plus the best caster heal for emergencies.
        var heal = unlocked.Where(s => s.RequiredForm == "Caster" && (s.HealAmount.HasValue || s.HealPercentMaxHp.HasValue))
            .OrderByDescending(s => (s.HealAmount ?? 0) + (s.HealPercentMaxHp ?? 0) * 5).Take(1);
        return mine.Concat(heal).ToList();
    }

    private static Character CreatePlayer(string variant, int level, List<Spell> allSpells, out List<Spell> loadout)
    {
        var (className, form) = SplitVariant(variant);
        var player = GameRun.CreatePlayerForClass(className);
        while (player.Level < level) player.LevelUp();
        player.UpdateCombatStats();
        player.Hp = player.MaxHp;
        if (player.ResourceType != ResourceType.Anger) player.Mana = player.MaxMana;

        // Level 1 uses the real new-character loadout. Higher levels pick like a sensible
        // player would: the filler, the best heal (if the class has one), then the
        // hardest-hitting spells. (Taking the first 6 unlocked spells filled slots with
        // buffs and utility, which made some classes look much weaker than they are.)
        loadout = level <= 1
            ? RunFlowController.StarterSpells(className, allSpells)
            : PickLoadout(className == "Druid"
                ? DruidSpells(allSpells.Where(s => s.SpellClass == className && s.UnlockLevel <= level).ToList(), form)
                : allSpells.Where(s => s.SpellClass == className && s.UnlockLevel <= level).ToList());
        player.EquippedSpells = loadout;
        return player;
    }

    private static List<Spell> PickLoadout(List<Spell> unlocked)
    {
        var picked = new List<Spell>();
        var filler = unlocked
            .Where(s => s.Cooldown == 0 && (s.Damage ?? 0) > 0)
            .OrderBy(s => s.ResourceCost).ThenByDescending(Score)
            .FirstOrDefault();
        if (filler != null) picked.Add(filler);

        var heal = unlocked
            .Where(s => s.HealAmount.HasValue || s.HealPercentMaxHp.HasValue)
            .OrderByDescending(s => (s.HealAmount ?? 0) + (s.HealPercentMaxHp ?? 0) * 100)
            .FirstOrDefault();
        if (heal != null && !picked.Contains(heal)) picked.Add(heal);

        picked.AddRange(unlocked
            .Where(s => !picked.Contains(s) && ((s.Damage ?? 0) > 0 || (s.DotDamage ?? 0) > 0))
            .OrderByDescending(Score)
            .Take(6 - picked.Count));
        return picked;
    }

    public static PlayerAction ChooseAction(CombatEngine engine, Character player, List<Spell> loadout)
    {
        var candidates = new List<(int slot, double score)>();
        bool lowHp = player.Hp * 100 < player.MaxHp * 35;

        for (int slot = 0; slot < loadout.Count; slot++)
        {
            var spell = loadout[slot];
            if (engine.SpellCooldowns[slot] > 0) continue;
            if (!engine.CanAffordSpell(spell)) continue;
            if (!engine.AreConditionsMet(spell, true)) continue;

            bool heals = spell.HealAmount.HasValue || spell.HealPercentMaxHp.HasValue;
            double score = Score(spell);
            // Druid finishers: worth more with more combo points, so wait for a few.
            if (spell.SpendsComboPoints)
                score = engine.ComboPoints < 3 ? 1 : score + engine.ComboPoints *
                    ((spell.DamagePerComboPoint ?? 0) + (spell.AttackPowerPerComboPoint ?? 0f) * 20
                     + (spell.DotDamagePerComboPoint ?? 0) * (spell.DotDamageDuration ?? 0));
            // Like a real player: don't keep re-casting a DoT that is still ticking.
            if ((spell.DotDamage ?? 0) > 0 && engine.EnemyEffects.Any(e => e.Name == $"{spell.SpellName} DoT" && e.TurnsLeft > 1))
                score -= (spell.DotDamage ?? 0) * (spell.DotDamageDuration ?? 0);
            if (heals) score = lowHp ? 1000 : 0;          // heal only when hurt
            else if (spell.SpellIsBuff) score = 5;          // buffs: low priority
            if (score > 0) candidates.Add((slot, score));
        }

        if (candidates.Count == 0) return PlayerAction.Wait();
        return PlayerAction.Cast(candidates.OrderByDescending(c => c.score).First().slot);
    }

    private static double Score(Spell spell)
    {
        double damage = (spell.Damage ?? 0) + (spell.AttackPowerModifier ?? spell.SpellPowerModifier ?? 0f) * 20;
        double dot = (spell.DotDamage ?? 0) * (spell.DotDamageDuration ?? 0);
        double control = string.IsNullOrEmpty(spell.CrowdControlEffect) ? 0 : 10;
        // Druid finishers: judge them at 3 combo points. Openers only work once, so they count for less.
        if (spell.SpendsComboPoints)
            damage += 3 * ((spell.DamagePerComboPoint ?? 0) + (spell.AttackPowerPerComboPoint ?? 0f) * 20
                           + (spell.DotDamagePerComboPoint ?? 0) * (spell.DotDamageDuration ?? 0));
        if (spell.OpenerOnly) return Math.Max(1, (damage + dot + control) / 3);
        return Math.Max(1, damage + dot + control);
    }

    public static string ToMarkdown(IEnumerable<Result> results, int fightsEach)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Fight simulator ({fightsEach} fights per class per level, no gear, no potions)");
        sb.AppendLine();
        var levels = results.Select(r => r.Level).Distinct().OrderBy(l => l).ToList();
        sb.AppendLine("| Class | " + string.Join(" | ", levels.Select(l => $"Lv {l}")) + " |");
        sb.AppendLine("|---|" + string.Join("|", levels.Select(_ => "---")) + "|");
        foreach (var cls in results.Select(r => r.Class).Distinct())
        {
            var cells = levels.Select(l =>
            {
                var r = results.FirstOrDefault(x => x.Class == cls && x.Level == l);
                return r == null ? "-" : $"{r.WinRate:F0}% ({r.AverageRounds:F1} rds, {r.AverageHpLeft:F0}% HP left)";
            });
            sb.AppendLine($"| {cls} | {string.Join(" | ", cells)} |");
        }
        return sb.ToString();
    }

    public static string FindDataFile(string fileName)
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
