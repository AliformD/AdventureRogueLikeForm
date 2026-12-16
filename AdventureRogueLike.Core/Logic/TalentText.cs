using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>Plain-language text for the talent screen: what a talent is, what it gives now and at the next rank.</summary>
    public static class TalentText
    {
        /// <summary>A friendly name for a talent's kind (its first tag).</summary>
        public static string KindName(Talent t) => t.Tag switch
        {
            "Stat" => "Stat bonus",
            "Mod" => "Spell upgrade",
            "Spell" => "New spell",
            "Proc" => "Chance effect",
            "Rule" => "Rule change",
            "QTE" => "Quick-time talent",
            _ => t.Tag,
        };

        /// <summary>
        /// One short line per effect with a number, at a rank. Example: "Parry +3%", "Rend damage +30%".
        /// Effects without a number (new spells, custom ones) give no line.
        /// </summary>
        public static List<string> EffectLines(Talent t, int rank)
        {
            var lines = new List<string>();
            if (rank <= 0) return lines;
            foreach (var e in t.Effects)
            {
                if (e.Type is "GrantSpell" or "Custom") continue;
                if (e.Value == null && e.Fallback == null) continue;
                double v = e.Type == "QteBonus" ? e.FallbackAt(rank) : e.ValueAt(rank);
                if (v == 0) continue;
                lines.Add(Line(e, rank, v));
            }
            return lines;
        }

        private static string Num(double v) => Math.Abs(v).ToString(v % 1 == 0 ? "0" : "0.#", CultureInfo.InvariantCulture);
        private static string Signed(double v, string unit = "%") => (v >= 0 ? "+" : "-") + Num(v) + unit;

        private static string Line(TalentEffect e, int rank, double v)
        {
            string spells = e.Spells is { Count: > 0 } ? string.Join(", ", e.Spells) + " " : "";
            string school = e.School != null ? e.School + " " : "";
            switch (e.Type)
            {
                case "Stat":
                    return e.Stat switch
                    {
                        "MaxHpPct" => $"Max HP {Signed(v)}",
                        "MaxManaPct" => $"Max mana {Signed(v)}",
                        "MaxResourceFlat" => $"Max resource {Signed(v, "")}",
                        "ArmorPct" => $"Armor {Signed(v)}",
                        "SpiritPct" => $"Spirit {Signed(v)}",
                        "IntellectPct" => $"Intellect {Signed(v)}",
                        "DexterityPct" => $"Dexterity {Signed(v)}",
                        "AttackPowerPct" => $"Attack Power {Signed(v)}",
                        "SpellPowerFromSpiritPct" => $"Spell Power from Spirit {Signed(v)}",
                        _ => $"{e.Stat} {Signed(v)}",
                    };
                case "Chance":
                    string what = e.Stat switch
                    {
                        "CritTaken" => "Enemy crit chance on you",
                        "EnemyHit" => "Enemy hit chance on you",
                        "CcResist" => "Resist " + string.Join("/", e.CcNames()),
                        "HealCrit" => "Heal crit",
                        "ActFirst" => "Chance to act first",
                        "SpellPenetration" => "Enemy resists",
                        "SpellResist" => "Resist spells",
                        _ => e.Stat ?? "",
                    };
                    if (e.Stat is "CritTaken" or "EnemyHit" or "SpellPenetration") v = -v;
                    return $"{spells}{school}{what} {Signed(v)}".Trim();
                case "Damage": return $"{spells}{school}damage {Signed(v)}".Trim();
                case "Healing": return $"{spells}healing {Signed(v)}".Trim();
                case "CritDamage": return $"{spells}{school}crit damage {Signed(v)}".Trim();
                case "Cost": return $"{spells}{school}cost -{Num(v)}%".Trim();
                case "SpellMod":
                    return e.Field switch
                    {
                        "DamagePct" => $"{spells}damage {Signed(v)}",
                        "DotDamagePct" => $"{spells}damage over time {Signed(v)}",
                        "HealPct" => $"{spells}healing {Signed(v)}",
                        "CostFlat" => $"{spells}cost {Signed(v, "")}",
                        "CostPct" => $"{spells}cost {Signed(v)}",
                        "Cooldown" => $"{spells}cooldown {Signed(v, Math.Abs(v) == 1 ? " round" : " rounds")}",
                        "Duration" => $"{spells}lasts {Signed(v, Math.Abs(v) == 1 ? " round" : " rounds")}",
                        "CcDuration" => $"{spells}control lasts {Signed(v, Math.Abs(v) == 1 ? " round" : " rounds")}",
                        "Crit" => $"{spells}crit chance {Signed(v)}",
                        "BuffPct" => $"{spells}effect {Signed(v)}",
                        "DebuffPct" => $"{spells}effect {Signed(v)}",
                        "AbsorbPct" => $"{spells}shield {Signed(v)}",
                        "RestorePct" => $"{spells}restores {Signed(v)}",
                        "MaxStacks" => $"{spells}max stacks {Signed(v, "")}",
                        "ProcChancePct" => $"{spells}proc chance {Signed(v)}",
                        "AddCc" => $"{spells}{e.Cc} chance {Num(v)}%",
                        "Priority" => $"{spells}acts first",
                        _ => $"{spells}{e.Field} {Signed(v, "")}",
                    };
                case "Proc":
                    double chance = e.ChanceAt(rank);
                    string head = chance < 100 ? $"{Num(chance)}% chance" : "Always";
                    return $"{head}: {e.Action} {Num(v)}";
                case "QteBonus":
                    return $"Without quick-time presses: {Num(v)}% chance";
                case "Rule":
                    return $"{e.Rule} {Num(v)}";
                default:
                    return $"{e.Type} {Num(v)}";
            }
        }

        /// <summary>"New spell: Bloodthirst (30 Anger, 3-round cooldown). It ..." for a talent that gives a spell.</summary>
        private static string SpellLine(Character player, string name)
        {
            var spell = TalentSpells.All.FirstOrDefault(s => string.Equals(s.SpellName, name, StringComparison.OrdinalIgnoreCase)
                                                         && string.Equals(s.SpellClass, player.ClassType, StringComparison.OrdinalIgnoreCase))
                        ?? TalentSpells.All.FirstOrDefault(s => string.Equals(s.SpellName, name, StringComparison.OrdinalIgnoreCase));
            if (spell == null) return $"New spell: {name}.";
            var bits = new List<string>();
            if (spell.ManaCost > 0) bits.Add($"{spell.ManaCost} {player.ResourceName}");
            if (spell.Cooldown >= 99) bits.Add("once per fight");
            else if (spell.Cooldown > 0) bits.Add($"{spell.Cooldown}-round cooldown");
            string extra = bits.Count > 0 ? $" ({string.Join(", ", bits)})" : "";
            return $"New spell: {spell.SpellName}{extra}. {spell.Description} It goes into a free spell slot when you learn it.";
        }

        /// <summary>A few words for an effect that isn't working yet.</summary>
        private static string MissingPart(TalentEffect e) => e.Type switch
        {
            "Custom" => e.What ?? "one part",
            "GrantSpell" => $"the new spell {e.Spell}",
            "Proc" => "the chance effect",
            "Rule" => "the rule change",
            "QteBonus" => "the quick-time bonus",
            _ => "one part",
        };

        /// <summary>
        /// The whole hover text for a talent, line by line: name and kind, rank, description,
        /// now / next rank numbers, and why it can't be bought (if it can't).
        /// </summary>
        public static List<string> Describe(Character player, Talent t, bool relicsUnlocked)
        {
            int rank = TalentLibrary.GetRank(player, t.Id);
            var lines = new List<string>
            {
                $"{t.Name}{(t.Relic ? "  (Relic)" : "")}",
                $"{KindName(t)}  ·  Rank {rank}/{t.MaxRank}  ·  Row {t.Row}",
                t.Description,
            };
            var now = EffectLines(t, rank);
            var next = rank < t.MaxRank ? EffectLines(t, rank + 1) : new List<string>();
            var numbers = new List<string>();
            if (now.Count > 0) numbers.Add("Now: " + string.Join(", ", now));
            if (next.Count > 0) numbers.Add("Next rank: " + string.Join(", ", next));
            if (numbers.Count > 0) lines.Add(string.Join("     ", numbers));
            foreach (var e in t.Effects.Where(e => e.Type == "GrantSpell" && TalentEffects.IsWorking(e)))
                lines.Add(SpellLine(player, e.Spell!));
            if (TalentEffects.IsPartlyWorking(t))
                lines.Add("Partly in the game: " + string.Join(", ", t.Effects.Where(e => !TalentEffects.IsWorking(e)).Select(MissingPart)) + " is not working yet.");
            else if (!TalentEffects.IsWorking(t))
                lines.Add("Not in the game yet: you can plan with it, but it does nothing for now.");
            string? why = TalentLibrary.WhyCannotSpend(player, t, relicsUnlocked);
            if (why != null && rank < t.MaxRank) lines.Add(why);
            else if (why == null) lines.Add("Left click: buy a rank.");
            return lines;
        }
    }
}
