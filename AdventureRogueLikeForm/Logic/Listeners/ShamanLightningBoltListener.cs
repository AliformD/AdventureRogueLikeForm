using System;
using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Lightning Bolt listener:
    /// - SpellCastCompleted: 10% chance to paralyze (1-turn stun)
    /// - CriticalHit: refunds mana cost, 40% chance to Echo,
    ///   sets LightningCritThisTurn flag for Capacitor Totem
    /// </summary>
    public class ShamanLightningBoltListener : ICombatListener
    {
        private readonly Random _rng = GameRandom.Create("Combat:ShamanLightningBolt");

        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            var ctx = evt.Context;
            if (ctx?.Spell == null) return;
            if (!string.Equals(ctx.Spell.SpellName, "Lightning Bolt", StringComparison.OrdinalIgnoreCase))
                return;

            if (eventType == CombatEventType.SpellCastCompleted)
                HandleParalyze(ctx);
            else if (eventType == CombatEventType.CriticalHit)
                HandleCrit(ctx);
        }

        private void HandleParalyze(ActionContext ctx)
        {
            if (!ctx.IsHit) return;

            if (_rng.NextDouble() < 0.10)
            {
                var stun = new ActiveEffect("Paralyzed", "cc", 0, 1, false)
                {
                    Description = "Paralyzed by Lightning Bolt!"
                };
                var applied = ctx.Engine.ApplyOrRefreshEffect(ctx.Engine.EnemyEffects, stun, ctx.Log);
                if (applied.TurnsLeft > 0)
                    ctx.Log.Add(new LogEntry(
                        $"     → Lightning Bolt paralyzes {ctx.Target.Name} for 1 turn!", LogLevel.CC));
            }
        }

        private void HandleCrit(ActionContext ctx)
        {
            // Refund mana
            int refund = ctx.Spell.ManaCost;
            ctx.Engine.Player.Mana = Math.Min(ctx.Engine.Player.MaxMana, ctx.Engine.Player.Mana + refund);
            ctx.Log.Add(new LogEntry(
                $"     → Lightning Bolt crit: +{refund} mana refunded! ({ctx.Engine.Player.Mana}/{ctx.Engine.Player.MaxMana})",
                LogLevel.Resource));

            // Set flag for Capacitor Totem
            ctx.Flags["LightningCritThisTurn"] = true;

            // 40% chance to Echo
            if (ctx.FinalDamage > 0 && _rng.NextDouble() < 0.40)
            {
                ShamanEchoHelper.TryEcho(ctx.Engine, ctx.FinalDamage, "Lightning Bolt", ctx.Log);
            }
        }
    }
}
