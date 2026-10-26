using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Icefury listener:
    /// - BeforeDamageCalculated: if target has Frosted, consume it for +30% damage
    /// - SpellCastCompleted: if target has Hail DoT, 60% chance to Echo
    /// </summary>
    public class ShamanIcefuryListener : ICombatListener
    {
        private readonly Random _rng = GameRandom.Create("Combat:ShamanIcefury");

        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            var ctx = evt.Context;
            if (ctx?.Spell == null) return;
            if (!string.Equals(ctx.Spell.SpellName, "Icefury", StringComparison.OrdinalIgnoreCase))
                return;

            if (eventType == CombatEventType.BeforeDamageCalculated)
            {
                var frosted = ctx.Engine.EnemyEffects.FirstOrDefault(e =>
                    string.Equals(e.Name, "Frosted", StringComparison.OrdinalIgnoreCase));
                if (frosted != null)
                {
                    ctx.FinalDamage = (int)(ctx.FinalDamage * 1.30);
                    ctx.Engine.EnemyEffects.Remove(frosted);
                    ctx.Log.Add(new LogEntry(
                        "     → Icefury consumes Frosted: +30% damage!", LogLevel.Damage));
                }
            }
            else if (eventType == CombatEventType.SpellCastCompleted)
            {
                if (!ctx.IsHit || ctx.FinalDamage <= 0) return;

                var hail = ctx.Engine.EnemyEffects.FirstOrDefault(e =>
                    string.Equals(e.Name, "Hail DoT", StringComparison.OrdinalIgnoreCase));
                if (hail != null && _rng.NextDouble() < 0.60)
                {
                    ctx.Log.Add(new LogEntry(
                        "     → Hail synergy — Icefury Echoes!", LogLevel.System));
                    ShamanEchoHelper.TryEcho(ctx.Engine, ctx.FinalDamage, "Icefury", ctx.Log);
                }
            }
        }
    }
}
