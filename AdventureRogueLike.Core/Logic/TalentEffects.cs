using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Works out what the player's talents do, from their ranks.
    ///
    /// Stat talents (like "+10% max HP") form a "layer" on top of the character's own stats:
    /// <see cref="RefreshStatLayer"/> takes the old layer off, works out the new one from the
    /// current ranks, and puts it on. Saves write the stats without the layer (see SaveSystem),
    /// so talent bonuses are never baked into a save.
    /// </summary>
    public static class TalentEffects
    {
        /// <summary>
        /// Effect types the game runs today. A talent whose effects are all in this list works;
        /// any other talent is shown as "Not in the game yet".
        /// </summary>
        public static readonly HashSet<string> SupportedTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "Stat", "Chance", "Damage", "Healing", "CritDamage", "Cost", "SpellMod", "Proc", "Rule", "QteBonus", "GrantSpell",
        };

        /// <summary>Proc actions, rules and quick-time actions the combat engine runs (CombatEngine.Talents.cs).</summary>
        public static readonly HashSet<string> SupportedProcActions = new(StringComparer.OrdinalIgnoreCase)
        {
            "GainResource", "GainResourcePct", "Clearcasting", "NextSpellsCheaper", "Stun", "Daze", "Bleed", "Burn",
            "HealPctOfDamage", "ActFirstBuff", "NextSpellDamage", "DoubleHeal", "ArmorBuff", "RefundCostPct",
            "HealMaxHpPct", "DamageBuff", "HealOverTime", "HealPctOfHitOverTime", "BlockBuff", "ReflectPctOfHit",
            "Thorns", "StunNextAttack",
        };
        public static readonly HashSet<string> SupportedProcTriggers = new(StringComparer.OrdinalIgnoreCase)
        {
            "OnHit", "OnCrit", "OnCast", "OnHeal", "OnHealCrit", "OnDamaged", "OnCritTaken", "OnBlock", "OnAvoid",
        };
        public static readonly HashSet<string> SupportedRules = new(StringComparer.OrdinalIgnoreCase)
        {
            "ResourcePerRound", "HealPerRound", "FirstActionPriority", "FirstActionCrit", "FirstActionDamage", "HitCombo",
            "DamagePerDot", "FearNoBreak", "LowHpDamageTaken", "ShorterCc", "CheatDeath", "PotionHealing", "CastingRegen",
        };
        public static readonly HashSet<string> SupportedQteActions = new(StringComparer.OrdinalIgnoreCase)
        {
            "ExtraHit", "ApplyCc", "GainResource", "HealSameAmount", "ResetCooldown", "Cleanse", "ExtendHot", "FullBlock", "Dodge",
        };

        /// <summary>
        /// Names of every spell in the game (filled in by GameData.LoadAll). A spell upgrade talent only
        /// works when one of its spells exists. Empty = don't check (tests).
        /// </summary>
        public static HashSet<string> KnownSpellNames { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        private static bool SpellsExist(TalentEffect e)
            => e.Spells == null || e.Spells.Count == 0 || KnownSpellNames.Count == 0 || e.Spells.Any(KnownSpellNames.Contains);

        /// <summary>Stats the layer can raise, and the Character stat each one changes.</summary>
        private static readonly Dictionary<string, string> LayerStats = new(StringComparer.OrdinalIgnoreCase)
        {
            ["MaxHpPct"] = nameof(Character.MaxHp),
            ["MaxManaPct"] = nameof(Character.MaxMana),
            ["MaxResourceFlat"] = nameof(Character.MaxMana),
            ["ArmorPct"] = nameof(Character.Armor),
            ["SpiritPct"] = nameof(Character.Spirit),
            ["IntellectPct"] = nameof(Character.Intellect),
            ["DexterityPct"] = nameof(Character.Dexterity),
        };

        /// <summary>True when every effect of the talent is something the game can do today.</summary>
        public static bool IsWorking(Talent talent)
            => talent.Effects.Count > 0 && talent.Effects.All(IsWorking);

        /// <summary>True when some, but not all, of the talent's effects work.</summary>
        public static bool IsPartlyWorking(Talent talent)
            => talent.Effects.Any(IsWorking) && !IsWorking(talent);

        public static bool IsWorking(TalentEffect effect)
        {
            if (!SupportedTypes.Contains(effect.Type)) return false;
            switch (effect.Type)
            {
                case "Stat":
                    return effect.Stat != null && (LayerStats.ContainsKey(effect.Stat) || PowerStats.Contains(effect.Stat));
                case "Chance":
                    return effect.Stat != null && TalentCombat.SupportedChances.Contains(effect.Stat) && SpellsExist(effect);
                case "Cost":
                    return effect.WhenResourceBelow == null && SpellsExist(effect);
                case "SpellMod":
                    return effect.Field != null && TalentCombat.SupportedSpellFields.Contains(effect.Field) && SpellsExist(effect);
                case "Proc":
                    return effect.Action != null && effect.Trigger != null && SupportedProcActions.Contains(effect.Action)
                           && SupportedProcTriggers.Contains(effect.Trigger) && SpellsExist(effect);
                case "Rule":
                    return effect.Rule != null && SupportedRules.Contains(effect.Rule);
                case "QteBonus":
                    return effect.Action != null && SupportedQteActions.Contains(effect.Action) && SpellsExist(effect);
                case "GrantSpell":
                    return effect.Spell != null && TalentSpells.All.Any(s => string.Equals(s.SpellName, effect.Spell, StringComparison.OrdinalIgnoreCase));
                default:
                    return SpellsExist(effect);
            }
        }

        /// <summary>Stats worked out inside Character.UpdateCombatStats (they are rebuilt there each time).</summary>
        private static readonly HashSet<string> PowerStats = new(StringComparer.OrdinalIgnoreCase)
        {
            "AttackPowerPct", "SpellPowerFromSpiritPct",
        };

        /// <summary>Every working effect of a given type the player has, with its number at their rank.</summary>
        public static IEnumerable<(TalentEffect Effect, double Value, Talent Talent, int Rank)> Active(Character? player, string type)
        {
            if (player == null || player.TalentRanks.Count == 0) yield break;
            foreach (var (talent, rank) in TalentLibrary.Owned(player))
            {
                // Each effect that works counts, even when another effect of the same talent isn't in the game yet.
                foreach (var e in talent.Effects)
                    if (e.Type.Equals(type, StringComparison.OrdinalIgnoreCase) && IsWorking(e))
                    {
                        double v = e.ValueAt(rank);
                        if (v != 0 || e.Value == null) yield return (e, v, talent, rank);
                    }
            }
        }

        /// <summary>Total of a "Stat" effect (e.g. "MaxHpPct") over all talents.</summary>
        public static double StatTotal(Character player, string stat)
            => Active(player, "Stat").Where(a => string.Equals(a.Effect.Stat, stat, StringComparison.OrdinalIgnoreCase)).Sum(a => a.Value);

        /// <summary>
        /// Takes the old talent layer off the stats, works out the new one from the ranks, and puts it on.
        /// When max HP or max resource goes up, current HP / resource go up by the same amount
        /// (like buying the talent today); when they go down they are capped at the new max.
        /// </summary>
        public static void RefreshStatLayer(Character c)
        {
            var old = c.TalentStatLayer;
            var fresh = new Dictionary<string, int>();

            // Base stats = stats without the old layer.
            int Base(string stat) => GetStat(c, stat) - (old.TryGetValue(stat, out int v) ? v : 0);

            foreach (var (effect, value, _, _) in Active(c, "Stat"))
            {
                if (effect.Stat == null || !LayerStats.TryGetValue(effect.Stat, out string? target)) continue;
                int add = effect.Stat.EndsWith("Flat", StringComparison.OrdinalIgnoreCase)
                    ? (int)Math.Round(value)
                    : (int)Math.Round(Base(target) * value / 100.0);
                fresh[target] = (fresh.TryGetValue(target, out int sum) ? sum : 0) + add;
            }

            foreach (var stat in LayerStats.Values.Distinct())
            {
                int before = old.TryGetValue(stat, out int o) ? o : 0;
                int after = fresh.TryGetValue(stat, out int n) ? n : 0;
                if (before == after) continue;
                SetStat(c, stat, GetStat(c, stat) - before + after);
                int delta = after - before;
                if (stat == nameof(Character.MaxHp))
                    c.Hp = Math.Clamp(c.Hp + Math.Max(0, delta), 0, c.MaxHp);
                else if (stat == nameof(Character.MaxMana))
                    c.Mana = Math.Clamp(c.Mana + Math.Max(0, delta), 0, c.MaxMana);
            }
            c.TalentStatLayer = fresh;
        }

        /// <summary>How much of a stat comes from talents right now (0 if none).</summary>
        public static int LayerAmount(Character c, string stat)
            => c.TalentStatLayer.TryGetValue(stat, out int v) ? v : 0;

        private static int GetStat(Character c, string stat) => stat switch
        {
            nameof(Character.MaxHp) => c.MaxHp,
            nameof(Character.MaxMana) => c.MaxMana,
            nameof(Character.Armor) => c.Armor,
            nameof(Character.Spirit) => c.Spirit,
            nameof(Character.Intellect) => c.Intellect,
            nameof(Character.Dexterity) => c.Dexterity,
            _ => 0,
        };

        private static void SetStat(Character c, string stat, int value)
        {
            switch (stat)
            {
                case nameof(Character.MaxHp): c.MaxHp = value; break;
                case nameof(Character.MaxMana): c.MaxMana = value; break;
                case nameof(Character.Armor): c.Armor = value; break;
                case nameof(Character.Spirit): c.Spirit = value; break;
                case nameof(Character.Intellect): c.Intellect = value; break;
                case nameof(Character.Dexterity): c.Dexterity = value; break;
            }
        }

        /// <summary>Short text for the effect's number at a rank, for tooltips ("+3%", "-1 round").</summary>
        public static string DescribeValue(TalentEffect e, int rank)
        {
            double v = e.ValueAt(rank);
            string num = v.ToString(v % 1 == 0 ? "0" : "0.#", System.Globalization.CultureInfo.InvariantCulture);
            string sign = v > 0 ? "+" : "";
            bool percent = e.Type is "Chance" or "Damage" or "Healing" or "CritDamage" or "Cost"
                || (e.Stat?.EndsWith("Pct", StringComparison.OrdinalIgnoreCase) ?? false)
                || (e.Field?.EndsWith("Pct", StringComparison.OrdinalIgnoreCase) ?? false)
                || e.Field is "Crit" or "AddCc";
            if (e.Type == "Cost") sign = v > 0 ? "-" : "+";
            if (e.Type == "Cost") num = Math.Abs(v).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            return sign + num + (percent ? "%" : "");
        }
    }
}
