using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    public sealed class CombatAiContext
    {
        public Enemy Enemy { get; init; } = null!;
        public Character Player { get; init; } = null!;
        public int EnemyCurrentHP { get; init; }
        public int EnemyMaxHP { get; init; }
        public int EnemyCurrentResource { get; init; }
        public int PlayerCurrentHP { get; init; }
        public int PlayerMaxHP { get; init; }
        public IReadOnlyList<EnemyActionCandidate> Candidates { get; init; } = Array.Empty<EnemyActionCandidate>();
    }

    public sealed class EnemyActionCandidate
    {
        public Spell Spell { get; init; } = null!;
        public int ResourceCost { get; init; }
        public int CooldownRemaining { get; init; }
        public bool IsValid { get; init; }
    }

    public interface ICombatAiPolicy
    {
        Spell? ChooseAction(CombatAiContext context);
    }

    public class DefaultCombatAiPolicy : ICombatAiPolicy
    {
        public virtual Spell? ChooseAction(CombatAiContext context)
        {
            return context.Candidates.Where(c => c.IsValid)
                .OrderByDescending(c => ScoreSpell(context, c.Spell))
                .ThenBy(c => c.Spell.Cooldown)
                .Select(c => c.Spell)
                .FirstOrDefault();
        }

        protected virtual double ScoreSpell(CombatAiContext context, Spell spell)
        {
            double score = 0;
            if (spell.Damage.HasValue && spell.Damage.Value > 0) score += spell.Damage.Value;
            if (spell.IsDamageOverTime && spell.DotDamageDuration.HasValue) score += (spell.Damage ?? 0) * 0.6;
            if (spell.HealAmount.HasValue && spell.HealAmount.Value > 0)
            {
                double missingHpPct = 1.0 - (double)context.EnemyCurrentHP / Math.Max(1, context.EnemyMaxHP);
                score += spell.HealAmount.Value * missingHpPct;
            }
            if (!string.IsNullOrEmpty(spell.CrowdControlEffect) && spell.CrowdControlDuration.HasValue)
                score += 12 * spell.CrowdControlDuration.Value;
            score -= Math.Max(0, spell.ManaCost - context.EnemyCurrentResource) * 4;
            score -= spell.Cooldown * 0.75;
            return score;
        }
    }

    public sealed class WarriorAiPolicy : DefaultCombatAiPolicy
    {
        protected override double ScoreSpell(CombatAiContext context, Spell spell)
        {
            double score = base.ScoreSpell(context, spell);
            if (string.Equals(spell.SpellRange, "Melee", StringComparison.OrdinalIgnoreCase)) score += 14;
            if (spell.Damage.HasValue && spell.Damage.Value > 0) score += 10;
            if (spell.IsDamageOverTime) score += 5;
            if (spell.HealAmount.HasValue && spell.HealAmount.Value > 0) score -= 8;
            return score;
        }
    }

    public sealed class WarlockAiPolicy : DefaultCombatAiPolicy
    {
        protected override double ScoreSpell(CombatAiContext context, Spell spell)
        {
            double score = base.ScoreSpell(context, spell);
            if (spell.IsDamageOverTime) score += 16;
            if (!string.IsNullOrEmpty(spell.CrowdControlEffect)) score += 12;
            if (string.Equals(spell.SpellRange, "Ranged", StringComparison.OrdinalIgnoreCase)) score += 6;
            if (spell.HealAmount.HasValue && spell.HealAmount.Value > 0)
            {
                double lowHpBonus = context.EnemyCurrentHP <= (int)(context.EnemyMaxHP * 0.45) ? 1.2 : 0.4;
                score += spell.HealAmount.Value * lowHpBonus;
            }
            return score;
        }
    }

    public static class CombatAiPolicyFactory
    {
        public static ICombatAiPolicy CreateForClass(string enemyClass)
        {
            if (string.Equals(enemyClass, "Warrior", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(enemyClass, "Berserker", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(enemyClass, "Paladin", StringComparison.OrdinalIgnoreCase))
            {
                return new WarriorAiPolicy();
            }

            if (string.Equals(enemyClass, "Warlock", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(enemyClass, "Mage", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(enemyClass, "Necromancer", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(enemyClass, "Shaman", StringComparison.OrdinalIgnoreCase))
            {
                return new WarlockAiPolicy();
            }

            return new DefaultCombatAiPolicy();
        }
    }
}
