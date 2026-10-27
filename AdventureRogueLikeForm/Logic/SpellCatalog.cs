using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Turns the game's spell list into spreadsheet files (CSV, opens in Excel or Google Sheets).
    /// One row per spell with every attribute, plus a summary with counts and averages per class.
    /// No UI code here, so it can be tested.
    /// </summary>
    public static class SpellCatalog
    {
        private static readonly string[] SheetColumns =
        {
            "Class", "Spell", "Unlock Level", "Type", "School", "Range", "Tags",
            "Resource", "Cost", "Cooldown",
            "Base Damage", "Attack Power Scaling", "Spell Power Scaling",
            "DoT Kind", "DoT Damage Per Turn", "DoT Turns", "DoT Total",
            "Direct Heal", "Heal % Max HP", "HoT Turns",
            "Shield", "Buff Turns", "Buff Effects",
            "Crowd Control", "CC Turns", "CC Chance %",
            "Debuff", "Debuff Turns",
            "Self Cast", "Pierces Armor", "Strikes First", "Description",
        };

        private static readonly string[] SummaryColumns =
        {
            "Class", "Resource", "Spells", "Damage", "Heal", "Buff", "Debuff", "Crowd Control", "Utility",
            "With DoT", "With HoT", "With Direct Heal", "With Crowd Control", "With Shield",
            "Spells (Magic)", "Physical (Weapon)", "Physical (Non-weapon)",
            "Average Cooldown", "Average Cost", "Highest Cost", "No Cooldown (fillers)",
        };

        /// <summary>The "Spells" sheet: one row per spell, sorted by class then unlock level then name.</summary>
        public static string BuildSheet(IEnumerable<Spell> spells)
        {
            var rows = new List<string[]>();
            foreach (var s in Sorted(spells))
                rows.Add(SheetRow(s));
            return ToCsv(SheetColumns, rows);
        }

        /// <summary>The "Summary" sheet: how many spells each class has and averages, with a totals row.</summary>
        public static string BuildSummary(IEnumerable<Spell> spells)
        {
            var all = Sorted(spells);
            var rows = new List<string[]>();
            foreach (var group in all.GroupBy(s => s.SpellClass).OrderBy(g => g.Key, StringComparer.Ordinal))
                rows.Add(SummaryRow(group.Key, group.ToList()));
            rows.Add(SummaryRow("ALL CLASSES", all));
            return ToCsv(SummaryColumns, rows);
        }

        private static List<Spell> Sorted(IEnumerable<Spell> spells)
            => spells.OrderBy(s => s.SpellClass, StringComparer.Ordinal)
                     .ThenBy(s => s.UnlockLevel)
                     .ThenBy(s => s.SpellName, StringComparer.Ordinal)
                     .ToList();

        private static string[] SheetRow(Spell s)
        {
            int dotTotal = s.IsDamageOverTime && s.DotDamage.HasValue && s.DotDamageDuration.HasValue
                ? s.DotDamage.Value * s.DotDamageDuration.Value : 0;
            return new[]
            {
                s.SpellClass, s.SpellName, Num(s.UnlockLevel), s.SpellType, s.School.ToString(), s.SpellRange, s.TagLine,
                ResourceOf(s.SpellClass), Num(s.ResourceCost), Num(s.Cooldown),
                Num(s.Damage), Num(s.AttackPowerModifier), Num(s.SpellPowerModifier),
                s.DotType == DotKind.None ? "" : s.DotType.ToString(), s.IsDamageOverTime ? Num(s.DotDamage) : "",
                s.IsDamageOverTime ? Num(s.DotDamageDuration) : "", dotTotal > 0 ? Num(dotTotal) : "",
                Num(s.HealAmount), Num(s.HealPercentMaxHp), s.IsHealOverTime ? Num(s.HotHealDuration) : "",
                ShieldText(s), s.SpellIsBuff ? Num(s.BuffDuration) : "", BuffText(s),
                s.CrowdControlEffect ?? "", Num(s.CrowdControlDuration), Num(s.CrowdControlChance),
                s.IsDebuff ? (s.DebuffName ?? "") : "", s.IsDebuff ? Num(s.DebuffDuration) : "",
                Yes(s.IsSelfCast), Yes(s.PiercesArmor), Yes(s.StrikesFirst), s.Description ?? "",
            };
        }

        private static string[] SummaryRow(string name, List<Spell> list)
        {
            int Count(Func<Spell, bool> test) => list.Count(test);
            bool IsType(Spell s, string type) => string.Equals(s.SpellType, type, StringComparison.OrdinalIgnoreCase);
            bool HasHeal(Spell s) => (s.HealAmount ?? 0) > 0 || (s.HealPercentMaxHp ?? 0) > 0;

            return new[]
            {
                name, name == "ALL CLASSES" ? "" : ResourceOf(name), Num(list.Count),
                Num(Count(s => IsType(s, "Damage"))), Num(Count(s => IsType(s, "Heal"))), Num(Count(s => IsType(s, "Buff"))),
                Num(Count(s => IsType(s, "Debuff"))), Num(Count(s => IsType(s, "Crowd Control"))), Num(Count(s => IsType(s, "Utility"))),
                Num(Count(s => s.IsDamageOverTime)), Num(Count(s => s.IsHealOverTime)), Num(Count(HasHeal)),
                Num(Count(s => !string.IsNullOrEmpty(s.CrowdControlEffect))), Num(Count(s => ShieldText(s).Length > 0)),
                Num(Count(s => s.Kind == AbilityKind.Spell)), Num(Count(s => s.Kind == AbilityKind.Physical && s.UsesWeapon)),
                Num(Count(s => s.Kind == AbilityKind.Physical && !s.UsesWeapon)),
                list.Count == 0 ? "" : Num(Math.Round(list.Average(s => s.Cooldown), 1)),
                list.Count == 0 ? "" : Num(Math.Round(list.Average(s => s.ResourceCost), 1)),
                list.Count == 0 ? "" : Num(list.Max(s => s.ResourceCost)), Num(Count(s => s.Cooldown == 0)),
            };
        }

        /// <summary>The resource a class's spells cost (Mana, Energy, Anger, Focus), from the class definitions.</summary>
        private static string ResourceOf(string? className)
            => ClassDefinitionLoader.GetDefinition(className ?? "")?.ResourceType.ToString() ?? "";

        private static string ShieldText(Spell s)
        {
            var parts = new List<string>();
            if ((s.AbsorbAmount ?? 0) > 0) parts.Add($"{s.AbsorbAmount}");
            if ((s.AbsorbPercentMaxHp ?? 0) > 0) parts.Add($"{s.AbsorbPercentMaxHp}% max HP");
            if ((s.AbsorbPercentMaxMana ?? 0) > 0) parts.Add($"{s.AbsorbPercentMaxMana}% max resource");
            return string.Join(" + ", parts);
        }

        private static string BuffText(Spell s)
        {
            var parts = new List<string>();
            void Add(string label, int? v) { if (v.HasValue && v.Value != 0) parts.Add($"{label} {Signed(v.Value)}%"); }
            Add(s.BuffAllDamage ? "All damage" : s.BuffSchool.HasValue ? $"{s.BuffSchool} damage" : "Physical damage", s.BuffDamPercent);
            Add("Haste", s.BuffPercentHaste); Add("Speed", s.BuffPercentSpeed); Add("Health", s.BuffPercentHealth);
            Add("Dodge", s.BuffPercentDodge); Add("Block", s.BuffPercentBlock); Add("Parry", s.BuffPercentParry);
            Add("Armor", s.BuffPercentArmor); Add("Crit", s.BuffPercentCrit); Add("Versatility", s.BuffPercentVersatility);
            Add("Damage taken", s.BuffDamageTakenPercent);
            return string.Join(", ", parts);
        }

        private static string Signed(int v) => v > 0 ? $"+{v}" : v.ToString(CultureInfo.InvariantCulture);
        private static string Yes(bool v) => v ? "Yes" : "";
        private static string Num(int? v) => v.HasValue ? v.Value.ToString(CultureInfo.InvariantCulture) : "";
        private static string Num(int v) => v.ToString(CultureInfo.InvariantCulture);
        private static string Num(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        private static string Num(float? v) => v.HasValue ? Num((double)v.Value) : "";
        private static string Num(double? v) => v.HasValue ? Num(v.Value) : "";

        // ── CSV ─────────────────────────────────────────────────────────────
        // A byte order mark at the front makes Excel read the file as UTF-8, so
        // characters like "—" and "×" in descriptions don't turn into garbage.
        private const char ByteOrderMark = '﻿';

        private static string ToCsv(string[] header, List<string[]> rows)
        {
            var sb = new StringBuilder();
            sb.Append(ByteOrderMark);
            sb.Append(string.Join(",", header.Select(Quote))).Append("\r\n");
            foreach (var row in rows)
                sb.Append(string.Join(",", row.Select(Quote))).Append("\r\n");
            return sb.ToString();
        }

        private static string Quote(string field)
        {
            field ??= "";
            return field.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0
                ? "\"" + field.Replace("\"", "\"\"") + "\""
                : field;
        }
    }
}
