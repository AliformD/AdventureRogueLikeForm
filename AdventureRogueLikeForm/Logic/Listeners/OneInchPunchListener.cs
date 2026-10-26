using System;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// 1 Inch Punch listener:
    /// 1. 20% proc chance to deal 8x damage.
    /// 2. On connect (hit), add a stack of Chi.
    /// </summary>
    public class OneInchPunchListener : ICombatListener
    {
        private readonly Random _rng = GameRandom.Create("Combat:OneInch");

        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType == CombatEventType.BeforeDamageCalculated)
            {
                HandleDamageProc(evt);
                return;
            }

            if (eventType == CombatEventType.SpellCastCompleted)
            {
                HandleChiOnConnect(evt);
            }
        }

        private void HandleDamageProc(CombatEvent evt)
        {
            var ctx = evt.Context;
            if (ctx == null) return;

            if (!string.Equals(ctx.Spell.SpellName, "1 Inch Punch",
                StringComparison.OrdinalIgnoreCase))
                return;

            // 20% chance to deal 8x damage
            if (_rng.NextDouble() < 0.20)
            {
                evt.DamageMultiplier *= 8.0;
                ctx.Log.Add(new LogEntry(
                    "     → 1 Inch Punch MASSIVE HIT! 8x damage!",
                    LogLevel.DamageCrit));
            }
        }

        private void HandleChiOnConnect(CombatEvent evt)
        {
            var ctx = evt.Context;
            if (ctx == null || !ctx.IsHit) return;

            if (!string.Equals(ctx.Spell.SpellName, "1 Inch Punch",
                StringComparison.OrdinalIgnoreCase))
                return;

            ChiHelper.AddChi(ctx.Engine, ctx.Log);
        }
    }
}
