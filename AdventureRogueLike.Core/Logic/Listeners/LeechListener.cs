using System;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Post-resolution listener: heals the caster for a percentage of damage dealt
    /// based on their Leech stat rating.
    /// </summary>
    public class LeechListener : ICombatListener
    {
        private static readonly CombatStatScaler _scaler = CombatStatScaler.Default;

        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.DamageApplied)
                return;

            var ctx = evt.Context;
            if (ctx == null || ctx.FinalDamage <= 0)
                return;

            if (ctx.Caster.Leech <= 0)
                return;

            double leechPct = _scaler.GetLeechPercent(ctx.Caster.Level, ctx.Caster.Leech);
            int healing = Math.Max(0, (int)(ctx.FinalDamage * leechPct));
            if (healing <= 0)
                return;

            ctx.Caster.Hp = Math.Min(ctx.Caster.MaxHp, ctx.Caster.Hp + healing);
            ctx.Log.Add(new LogEntry($"     → Leech: +{healing} HP restored.", LogLevel.Heal));
        }
    }
}
