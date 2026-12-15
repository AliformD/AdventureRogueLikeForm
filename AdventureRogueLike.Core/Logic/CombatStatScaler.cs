using System;
using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Convenience layer used by combat code to convert raw stat ratings into
    /// final game values. Handles band resolution, stat rule lookup, and
    /// dispatches to StatScalingMath for the actual math.
    ///
    /// Responsibilities:
    ///   - Resolve level → ProgressionBand
    ///   - Look up BandScalingProfile (target rating per stat)
    ///   - Look up StatScalingRule (floor, cap, DR factor, scaling type)
    ///   - Dispatch to ScaleWithDiminishingReturns or ScaleLinearlyToCap
    ///   - Return the final usable value (decimal 0.0–1.0 for chance/mitigation,
    ///     multiplier 1.50–2.75 for CritEffect)
    ///
    /// NOT responsible for:
    ///   - Gear generation or loot values
    ///   - Enemy raw stat generation
    ///   - Damage formulas or attack sequencing
    ///   - Deciding if an attack is physical or magical
    ///   - Deciding if a spell supports mastery (check spell.HasSecondaryEffect before calling)
    /// </summary>
    public class CombatStatScaler
    {
        // ── Stat rules ──────────────────────────────────────────────────────
        // Floor, cap, and DR factor for each conversion stat.
        // These are game constants and do not vary by band.
        private static readonly Dictionary<ScaledStatType, StatScalingRule> Rules =
            new Dictionary<ScaledStatType, StatScalingRule>
        {
            [ScaledStatType.Armor] = new StatScalingRule
            {
                StatType = ScaledStatType.Armor,
                Floor = 0.0, Cap = 0.60, DrFactor = 0.18,
                UsesDiminishingReturns = true
            },
            [ScaledStatType.Block] = new StatScalingRule
            {
                StatType = ScaledStatType.Block,
                Floor = 0.0, Cap = 0.60, DrFactor = 0.18,
                UsesDiminishingReturns = true
            },
            [ScaledStatType.Hit] = new StatScalingRule
            {
                // The BONUS hit chance from rating, added on top of BaseHitChance.
                // Like Classic: 0 rating = 95% vs a same-level enemy, full rating = 100%.
                StatType = ScaledStatType.Hit,
                Floor = 0.0, Cap = 0.05, DrFactor = 0.15,
                UsesDiminishingReturns = true
            },
            [ScaledStatType.CritChance] = new StatScalingRule
            {
                StatType = ScaledStatType.CritChance,
                Floor = 0.0, Cap = 0.40, DrFactor = 0.22,
                UsesDiminishingReturns = true
            },
            [ScaledStatType.CritEffect] = new StatScalingRule
            {
                // Linear scaling — floor = 1.50× (150%), cap = 2.75× (275%)
                // Returns a multiplier value, not a percentage.
                StatType = ScaledStatType.CritEffect,
                Floor = 1.50, Cap = 2.75, DrFactor = 0.0,
                UsesDiminishingReturns = false
            },
            [ScaledStatType.Dodge] = new StatScalingRule
            {
                // Intentionally harsher DR than Hit — dodge is very powerful.
                StatType = ScaledStatType.Dodge,
                Floor = 0.0, Cap = 0.35, DrFactor = 0.30,
                UsesDiminishingReturns = true
            },
            [ScaledStatType.Parry] = new StatScalingRule
            {
                // Slightly harsher DR than Dodge — parry only blocks physical.
                StatType = ScaledStatType.Parry,
                Floor = 0.0, Cap = 0.35, DrFactor = 0.35,
                UsesDiminishingReturns = true
            },
            [ScaledStatType.Leech] = new StatScalingRule
            {
                StatType = ScaledStatType.Leech,
                Floor = 0.0, Cap = 0.50, DrFactor = 0.15,
                UsesDiminishingReturns = true
            },
            [ScaledStatType.Mastery] = new StatScalingRule
            {
                // GetMasteryBonusChance() returns the bonus from rating (no cap here).
                // The 80% cap applies to the FINAL proc chance in GetFinalMasteryProcChance().
                StatType = ScaledStatType.Mastery,
                Floor = 0.0, Cap = 0.80, DrFactor = 0.15,
                UsesDiminishingReturns = true
            },
        };

        // ── Shared default instance ─────────────────────────────────────────
        /// <summary>
        /// Default instance backed by DefaultBandScalingProfileProvider.
        /// Use this in combat code unless a custom profile provider is needed.
        /// </summary>
        public static readonly CombatStatScaler Default =
            new CombatStatScaler(new DefaultBandScalingProfileProvider());

        // ── Construction ────────────────────────────────────────────────────
        private readonly IBandScalingProfileProvider _profileProvider;

        public CombatStatScaler(IBandScalingProfileProvider profileProvider)
        {
            _profileProvider = profileProvider ?? throw new ArgumentNullException(nameof(profileProvider));
        }

        // ── Core generic method ─────────────────────────────────────────────
        /// <summary>
        /// Converts a raw stat rating to its final scaled value for the given level.
        /// Returns a decimal (0.0–1.0 for most stats; 1.50–2.75 for CritEffect).
        /// </summary>
        public double GetScaledValue(int level, ScaledStatType statType, double rating)
        {
            var rule    = Rules[statType];
            double targetRating = GetTargetRating(level, statType);

            return rule.UsesDiminishingReturns
                ? StatScalingMath.ScaleWithDiminishingReturns(rating, targetRating, rule.Floor, rule.Cap, rule.DrFactor)
                : StatScalingMath.ScaleLinearlyToCap(rating, targetRating, rule.Floor, rule.Cap);
        }

        /// <summary>
        /// The rating that gives the stat's cap at this level.
        /// The four bands give the target at levels 15, 30, 45 and 50. Levels in between
        /// slide smoothly from one to the next, so a rating is never worth far less just
        /// because you levelled up (the old level 16/31/46 cliffs). Levels 1-15 use the
        /// first band's target.
        /// </summary>
        public double GetTargetRating(int level, ScaledStatType statType)
        {
            double Target(ProgressionBand band) => _profileProvider.GetProfile(band).TargetRatings[statType];
            var bands = new[] { ProgressionBand.Band15, ProgressionBand.Band30, ProgressionBand.Band45, ProgressionBand.Band50 };

            var first = _profileProvider.GetProfile(bands[0]);
            if (level <= first.BandTargetLevel) return Target(bands[0]);

            for (int i = 1; i < bands.Length; i++)
            {
                var from = _profileProvider.GetProfile(bands[i - 1]);
                var to   = _profileProvider.GetProfile(bands[i]);
                if (level > to.BandTargetLevel) continue;

                double t = (double)(level - from.BandTargetLevel) / (to.BandTargetLevel - from.BandTargetLevel);
                return Target(bands[i - 1]) + (Target(bands[i]) - Target(bands[i - 1])) * t;
            }
            return Target(bands[^1]);   // above the last band
        }

        // ── Named helpers (for combat readability) ──────────────────────────

        /// <summary>Classic-style crits: always double damage. Crit Power gear no longer exists.</summary>
        public const double CritDamageMultiplier = 2.0;

        /// <summary>
        /// Physical damage mitigation from armor.
        /// Returns 0.0 (no mitigation) to 0.60 (60% reduction).
        /// Apply ONLY to physical damage.
        /// </summary>
        public double GetArmorMitigation(int level, double armorRating)
            => GetScaledValue(level, ScaledStatType.Armor, armorRating);

        /// <summary>
        /// Spell/non-physical damage mitigation from block.
        /// Returns 0.0 to 0.60.
        /// Apply ONLY to non-physical spell damage.
        /// </summary>
        public double GetBlockMitigation(int level, double blockRating)
            => GetScaledValue(level, ScaledStatType.Block, blockRating);

        /// <summary>Chance to hit a same-level target with no Hit rating (Classic: 5% miss).</summary>
        public const double BaseHitChance = 0.95;

        /// <summary>
        /// Hit chance against a target of the same level. 0.95 with no rating, up to 1.00.
        /// Use in any accuracy check: roll < GetHitChance means the attack lands.
        /// </summary>
        public double GetHitChance(int level, double hitRating)
            => GetHitChance(level, hitRating, level);

        /// <summary>
        /// Hit chance against a target of another level, Classic-style:
        /// 95% base, plus up to 5% from Hit rating, minus a penalty when the target is higher level.
        /// </summary>
        public double GetHitChance(int attackerLevel, double hitRating, int defenderLevel)
        {
            double bonus = GetScaledValue(attackerLevel, ScaledStatType.Hit, hitRating);
            return Math.Clamp(BaseHitChance + bonus - LevelGapMissPenalty(defenderLevel - attackerLevel), 0.40, 1.0);
        }

        /// <summary>
        /// Extra miss chance when the target is above your level.
        /// +1 level: 1%, +2: 2%, then 5% more for each level after that (Classic's "skull" jump).
        /// A target at or below your level gives no penalty.
        /// </summary>
        public static double LevelGapMissPenalty(int levelsAbove)
        {
            if (levelsAbove <= 0) return 0.0;
            if (levelsAbove <= 2) return 0.01 * levelsAbove;
            return 0.02 + 0.05 * (levelsAbove - 2);
        }

        /// <summary>
        /// Critical strike chance.
        /// Returns 0.0 to 0.40 as a decimal.
        /// </summary>
        public double GetCritChance(int level, double critChanceRating)
            => GetScaledValue(level, ScaledStatType.CritChance, critChanceRating);

        /// <summary>
        /// Critical hit damage multiplier. Always <see cref="CritDamageMultiplier"/> (x2);
        /// the level and rating are ignored.
        /// Use directly as: finalDamage = baseDamage * GetCritEffectMultiplier(...).
        /// </summary>
        public double GetCritEffectMultiplier(int level, double critEffectRating)
            => CritDamageMultiplier;

        /// <summary>
        /// Dodge chance. Applies to ALL attack types.
        /// Returns 0.0 to 0.35 as a decimal.
        /// </summary>
        public double GetDodgeChance(int level, double dodgeRating)
            => GetScaledValue(level, ScaledStatType.Dodge, dodgeRating);

        /// <summary>
        /// Parry chance. Applies ONLY to physical attacks.
        /// Returns 0.0 to 0.35 as a decimal.
        /// </summary>
        public double GetParryChance(int level, double parryRating)
            => GetScaledValue(level, ScaledStatType.Parry, parryRating);

        /// <summary>
        /// Leech — fraction of dealt damage returned as healing.
        /// Returns 0.0 to 0.50.
        /// Usage: healing = damageDealt * GetLeechPercent(...)
        /// </summary>
        public double GetLeechPercent(int level, double leechRating)
            => GetScaledValue(level, ScaledStatType.Leech, leechRating);

        /// <summary>
        /// Mastery bonus proc chance from rating alone (no clamp applied here).
        /// Add this to the spell's BaseSecondaryProcChance, then call
        /// GetFinalMasteryProcChance() to apply the 80% total cap.
        ///
        /// Only call for spells where HasSecondaryEffect == true.
        /// </summary>
        public double GetMasteryBonusChance(int level, double masteryRating)
            => GetScaledValue(level, ScaledStatType.Mastery, masteryRating);

        /// <summary>
        /// Computes the final proc chance for a spell's secondary effect after
        /// adding mastery bonus to the spell's base proc chance.
        ///
        ///   FinalProcChance = clamp(baseSpellProcChance + masteryBonus, 0, 0.80)
        ///
        /// The 80% cap applies to the TOTAL proc chance, not to mastery bonus alone.
        ///
        /// IMPORTANT: Only call this when spell.HasSecondaryEffect == true.
        /// Do not call for spells with no secondary effect.
        /// </summary>
        public double GetFinalMasteryProcChance(int level, double masteryRating, double baseSpellProcChance)
        {
            double masteryBonus = GetMasteryBonusChance(level, masteryRating);
            return StatScalingMath.GetFinalMasteryProcChance(baseSpellProcChance, masteryBonus);
        }
    }
}
