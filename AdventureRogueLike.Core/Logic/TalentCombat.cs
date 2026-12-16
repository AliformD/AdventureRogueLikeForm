using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// What talents change in a fight.
    ///
    /// At the start of each fight the player's 6 spells are copied and the copies get the
    /// talent changes (<see cref="ModifyLoadout"/>): cost, cooldown, how long effects last,
    /// and extra damage / healing / crit numbers the combat engine reads. The spell book itself
    /// never changes, so a respec is always clean.
    ///
    /// Talents that depend on the moment (the enemy's HP, Frozen targets, your dodge when
    /// the enemy attacks) are asked for by the combat engine when it needs them.
    /// </summary>
    public static class TalentCombat
    {
        /// <summary>SpellMod fields the game can apply today.</summary>
        public static readonly HashSet<string> SupportedSpellFields = new(StringComparer.OrdinalIgnoreCase)
        {
            "DamagePct", "DotDamagePct", "HealPct", "CostFlat", "CostPct", "Cooldown", "Duration", "CcDuration",
            "Crit", "BuffPct", "DebuffPct", "AbsorbPct", "RestorePct", "MaxStacks", "ProcChancePct", "AddCc",
            "Priority", "HealMaxHpPct",
        };

        /// <summary>"Chance" stats the game can apply today.</summary>
        public static readonly HashSet<string> SupportedChances = new(StringComparer.OrdinalIgnoreCase)
        {
            "Crit", "Hit", "Dodge", "Parry", "Block", "CritTaken", "EnemyHit", "HealCrit", "SpellPenetration",
            "CcResist", "SpellResist",
        };

        // ── Creature kinds for "+X% damage vs beasts" talents ──────────────
        private static readonly Dictionary<string, string[]> CreatureKinds = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Beast"] = new[] { "Wolf", "Bear", "Lion", "Tiger", "Leopard", "Hyena", "Crocodile", "Alligator", "Shark",
                "Orca", "Komodo Dragon", "Boar", "Wolverine", "Honey Badger", "Rattlesnake", "Cobra", "Scorpion",
                "Tarantula", "Eagle", "Falcon", "Hawk", "Jaguar", "Cougar", "Bull", "Ram", "Piranha", "Tasmanian Devil",
                "Moray Eel", "Baboon", "Frostfang", "Basilisk", "Griffin", "Chimera", "Kraken", "Serpent", "Shadowbeast",
                "Unicorn", "Phoenix" },
            ["Humanoid"] = new[] { "Goblin", "Troll", "Ogre", "Naga", "Harpy", "Werewolf", "Minotaur" },
            ["Giant"] = new[] { "Cyclops", "Yeti", "Golem", "Construct" },
            ["Dragonkin"] = new[] { "Dragon", "Wyvern" },
        };

        /// <summary>True when the enemy counts as one of these kinds (Beast, Humanoid, Giant, Dragonkin).</summary>
        public static bool EnemyIs(Enemy? enemy, IEnumerable<string>? kinds)
        {
            if (kinds == null) return true;
            if (enemy == null) return false;
            foreach (var kind in kinds)
                if (CreatureKinds.TryGetValue(kind, out var types) && types.Any(t => string.Equals(t, enemy.Type, StringComparison.OrdinalIgnoreCase)))
                    return true;
            return false;
        }

        /// <summary>The player's main weapon, if any.</summary>
        public static GearItem? MainWeapon(Character p)
            => p.EquippedGear?.FirstOrDefault(g => g.IsWeapon && !string.IsNullOrEmpty(g.WeaponType) && g.WeaponType != "None");

        public static bool IsTwoHanded(GearItem? w)
            => w != null && (w.WeaponType.StartsWith("Two-Handed", StringComparison.OrdinalIgnoreCase)
                             || w.WeaponType is "Polearm" or "Staff");

        private static bool IsHeal(Spell s) => (s.HealAmount ?? 0) > 0 || s.HealPercentMaxHp.HasValue || s.IsHealOverTime;

        private static bool IsRanged(Spell s) => string.Equals(s.SpellRange, "Ranged", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Does this effect's filter (spells, school, weapon, creature, damage-over-time kind) cover the spell?
        /// Filters that depend on the moment (enemy HP, Frozen) are not checked here.
        /// </summary>
        public static bool Covers(TalentEffect e, Spell s, Character p, Enemy? enemy)
        {
            if (e.Spells is { Count: > 0 } && !e.Spells.Any(n => string.Equals(n, s.SpellName, StringComparison.OrdinalIgnoreCase)))
                return false;
            if (e.School != null && !string.Equals(e.School, s.School.ToString(), StringComparison.OrdinalIgnoreCase))
                return false;
            if (e.Heals && !IsHeal(s)) return false;
            if (e.Dot != null && !string.Equals(e.Dot, s.DotType.ToString(), StringComparison.OrdinalIgnoreCase)) return false;
            if (e.VsCreature != null && !EnemyIs(enemy, e.VsCreature)) return false;
            switch (e.Weapon)
            {
                case null: break;
                case "TwoHand": if (!s.UsesWeapon || !IsTwoHanded(MainWeapon(p))) return false; break;
                case "OneHand": if (!s.UsesWeapon || MainWeapon(p) == null || IsTwoHanded(MainWeapon(p))) return false; break;
                case "Melee": if (!string.Equals(s.SpellRange, "Melee", StringComparison.OrdinalIgnoreCase) || s.IsSelfCast) return false; break;
                case "Ranged": if (!IsRanged(s) || s.School != SpellSchool.Physical) return false; break;
                default: return false;
            }
            return true;
        }

        /// <summary>
        /// Copies the loadout and applies the player's talents to the copies (see the class summary).
        /// Returns the same list untouched when the player has no talents.
        /// </summary>
        public static List<Spell> ModifyLoadout(Character player, Enemy? enemy, List<Spell> loadout)
        {
            if (player.TalentRanks.Count == 0 || !player.TalentRanks.Values.Any(v => v > 0)) return loadout;
            var copies = new List<Spell>(loadout.Count);
            foreach (var spell in loadout)
            {
                if (spell == null) { copies.Add(spell!); continue; }
                var s = spell.CloneForCombat();
                foreach (var (e, v, _, _) in TalentEffects.Active(player, "SpellMod"))
                    if (Covers(e, s, player, enemy)) ApplySpellMod(s, e, v);
                foreach (var (e, v, _, _) in TalentEffects.Active(player, "Damage"))
                    if (e.TargetBelowPct == null && Covers(e, s, player, enemy)) { s.TalentDamagePct += v; s.TalentDotDamagePct += v; }
                foreach (var (e, v, _, _) in TalentEffects.Active(player, "Healing"))
                    if (Covers(e, s, player, enemy)) s.TalentHealPct += v;
                foreach (var (e, v, _, _) in TalentEffects.Active(player, "CritDamage"))
                    if (Covers(e, s, player, enemy)) s.TalentCritDamagePct += v;
                foreach (var (e, v, _, _) in TalentEffects.Active(player, "Cost"))
                    if (e.WhenResourceBelow == null && Covers(e, s, player, enemy) && s.ManaCost > 0)
                        s.ManaCost = Math.Max(0, (int)Math.Round(s.ManaCost * (1.0 - v / 100.0)));
                foreach (var (e, v, _, _) in TalentEffects.Active(player, "Chance"))
                {
                    if (e.Stat == "Hit" && Covers(e, s, player, enemy)) s.TalentHitPct += v;
                    if (e.Stat == "Crit" && e.TargetHas == null && e.TargetAbovePct == null && Covers(e, s, player, enemy)) s.TalentCritPct += v;
                }
                copies.Add(s);
            }
            return copies;
        }

        private static int Scale(int value, double pct) => (int)Math.Round(value * (1.0 + pct / 100.0));
        private static int? Scale(int? value, double pct) => value.HasValue ? Scale(value.Value, pct) : null;

        /// <summary>Applies one SpellMod effect (a talent changing one field of a spell) to a spell copy.</summary>
        public static void ApplySpellMod(Spell s, TalentEffect e, double v)
        {
            int n = (int)Math.Round(v);
            switch (e.Field)
            {
                case "DamagePct": s.TalentDamagePct += v; s.TalentDotDamagePct += v; break;
                case "DotDamagePct": s.TalentDotDamagePct += v; break;
                case "HealPct": s.TalentHealPct += v; break;
                case "Crit": s.TalentCritPct += v; break;
                case "CostFlat": s.ManaCost = Math.Max(0, s.ManaCost + n); break;
                case "CostPct": s.ManaCost = Math.Max(0, Scale(s.ManaCost, v)); break;
                case "Cooldown": if (s.Cooldown > 0) s.Cooldown = Math.Max(0, s.Cooldown + n); break;
                case "Duration":
                    if (s.IsDamageOverTime && s.DotDamageDuration.HasValue) s.DotDamageDuration = Math.Max(1, s.DotDamageDuration.Value + n);
                    if (s.IsHealOverTime && s.HotHealDuration.HasValue) s.HotHealDuration = Math.Max(1, s.HotHealDuration.Value + n);
                    if (s.BuffDuration.HasValue) s.BuffDuration = Math.Max(1, s.BuffDuration.Value + n);
                    if (s.DebuffDuration.HasValue) s.DebuffDuration = Math.Max(1, s.DebuffDuration.Value + n);
                    foreach (var fx in s.Effects) if (fx.DurationTurns > 0) fx.DurationTurns = Math.Max(1, fx.DurationTurns + n);
                    break;
                case "CcDuration":
                    if (s.CrowdControlDuration.HasValue) s.CrowdControlDuration = Math.Max(1, s.CrowdControlDuration.Value + n);
                    break;
                case "BuffPct":
                    s.BuffDamPercent = Scale(s.BuffDamPercent, v);
                    s.BuffPercentHaste = Scale(s.BuffPercentHaste, v);
                    s.BuffPercentHealth = Scale(s.BuffPercentHealth, v);
                    s.BuffPercentDodge = Scale(s.BuffPercentDodge, v);
                    s.BuffPercentBlock = Scale(s.BuffPercentBlock, v);
                    s.BuffPercentArmor = Scale(s.BuffPercentArmor, v);
                    s.BuffPercentParry = Scale(s.BuffPercentParry, v);
                    s.BuffPercentCrit = Scale(s.BuffPercentCrit, v);
                    s.BuffPercentSpeed = Scale(s.BuffPercentSpeed, v);
                    s.BuffSpiritRating = Scale(s.BuffSpiritRating, v);
                    foreach (var fx in s.Effects) fx.Magnitude = (float)(fx.Magnitude * (1.0 + v / 100.0));
                    break;
                case "DebuffPct":
                    if (s.DebuffMagnitude.HasValue) s.DebuffMagnitude = (float)(s.DebuffMagnitude.Value * (1.0 + v / 100.0));
                    s.DebuffDamageDealtPercent = Scale(s.DebuffDamageDealtPercent, v);
                    foreach (var fx in s.Effects) fx.Magnitude = (float)(fx.Magnitude * (1.0 + v / 100.0));
                    break;
                case "AbsorbPct":
                    s.AbsorbAmount = Scale(s.AbsorbAmount, v);
                    s.AbsorbPercentMaxHp = Scale(s.AbsorbPercentMaxHp, v);
                    s.AbsorbPercentMaxMana = Scale(s.AbsorbPercentMaxMana, v);
                    break;
                case "RestorePct": s.RestoreResourcePercent = Scale(s.RestoreResourcePercent, v); break;
                case "MaxStacks": if (s.MaxDotStackSize.HasValue) s.MaxDotStackSize += n; break;
                case "ProcChancePct":
                    if (s.DebuffApplicationChance.HasValue) s.DebuffApplicationChance = Math.Min(100, s.DebuffApplicationChance.Value + (float)v);
                    if (s.SecondaryEffectChance.HasValue) s.SecondaryEffectChance = Math.Min(100, s.SecondaryEffectChance.Value + v);
                    if (s.CrowdControlChance.HasValue) s.CrowdControlChance = Math.Min(100, s.CrowdControlChance.Value + n);
                    break;
                case "AddCc":
                    // Only when the spell has no crowd control of its own.
                    if (string.IsNullOrEmpty(s.CrowdControlEffect) && e.Cc != null)
                    {
                        s.CrowdControlEffect = e.Cc.ToString();
                        s.CrowdControlDuration = e.Rounds ?? 1;
                        s.CrowdControlChance = n >= 100 ? null : n;
                    }
                    break;
                case "Priority": if (v > 0) s.StrikesFirst = true; break;
                case "HealMaxHpPct": s.HealPercentMaxHp = (s.HealPercentMaxHp ?? 0) + n; break;
            }
        }

        // ── Asked for by the combat engine during a fight ──────────────────

        /// <summary>Extra crit chance (0-1) for this hit: the spell's own talent crit plus moment-based talents.</summary>
        public static double CritBonus(Character p, Spell s, Enemy enemy, double enemyHpFraction, Func<string, bool> enemyHas)
        {
            double pct = s.TalentCritPct;
            foreach (var (e, v, _, _) in TalentEffects.Active(p, "Chance"))
            {
                if (e.Stat != "Crit" || (e.TargetHas == null && e.TargetAbovePct == null)) continue;
                if (!Covers(e, s, p, enemy)) continue;
                if (e.TargetHas != null && !enemyHas(e.TargetHas)) continue;
                if (e.TargetAbovePct != null && enemyHpFraction * 100 <= e.TargetAbovePct) continue;
                pct += v;
            }
            return pct / 100.0;
        }

        /// <summary>Damage multiplier for talents that depend on the enemy's HP right now (e.g. Molten Fury).</summary>
        public static double MomentDamageMultiplier(Character p, Spell s, Enemy enemy, double enemyHpFraction)
        {
            double pct = 0;
            foreach (var (e, v, _, _) in TalentEffects.Active(p, "Damage"))
                if (e.TargetBelowPct != null && enemyHpFraction * 100 < e.TargetBelowPct && Covers(e, s, p, enemy))
                    pct += v;
            return 1.0 + pct / 100.0;
        }

        /// <summary>Sum of a "Chance" stat with no spell filter (e.g. Dodge, Parry), as 0-1.</summary>
        public static double Chance(Character? p, string stat)
            => p == null ? 0 : TalentEffects.Active(p, "Chance")
                .Where(a => string.Equals(a.Effect.Stat, stat, StringComparison.OrdinalIgnoreCase)
                            && a.Effect.School == null && a.Effect.Spells == null)
                .Sum(a => a.Value) / 100.0;

        /// <summary>Chance (0-1) to resist a crowd control of this family.</summary>
        public static double CcResist(Character? p, CcFamily family)
        {
            if (p == null || family == CcFamily.None) return 0;
            double pct = 0;
            foreach (var (e, v, _, _) in TalentEffects.Active(p, "Chance"))
            {
                if (!string.Equals(e.Stat, "CcResist", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var name in e.CcNames())
                    if (CrowdControl.GetFamily(name) == family
                        || (family == CcFamily.Freeze && CrowdControl.GetFamily(name) == CcFamily.Root))
                    { pct += v; break; }
            }
            return pct / 100.0;
        }

        /// <summary>Resistance points the player's spells ignore (Arcane Subtlety).</summary>
        public static int ResistIgnored(Character? p) => (int)Math.Round(Chance(p, "SpellPenetration") * 100);
    }
}
