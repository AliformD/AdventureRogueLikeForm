using System;
using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Lightning Bolt listener (the Shaman's no-cooldown filler):
    /// - SpellCastCompleted: 10% chance to paralyze (1-turn stun), and
    ///   Lightning Overload: 20% chance (40% on a crit) to fire a second bolt at 50% damage
    /// - CriticalHit: refunds mana cost, sets LightningCritThisTurn flag for Capacitor Totem
    /// </summary>
    public class ShamanLightningBoltListener : ICombatListener
    {
        public const double OverloadChance = 0.20;
        public const double OverloadChanceOnCrit = 0.40;
        public const double OverloadDamagePercent = 0.50;

        private readonly Random _rng = GameRandom.Create("Combat:ShamanLightningBolt");

        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            var ctx = evt.Context;
            if (ctx?.Spell == null) return;
            if (!string.Equals(ctx.Spell.SpellName, "Lightning Bolt", StringComparison.OrdinalIgnoreCase))
                return;

            if (eventType == CombatEventType.SpellCastCompleted)
            {
                HandleParalyze(ctx);
                HandleOverload(ctx);
            }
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
                        $"     → Lightning Bolt paralyzes {ctx.Target.Name} for 1 round!", LogLevel.CC));
            }
        }

        /// <summary>Lightning Overload: a chance for a free second bolt, like the Classic/TBC talent.</summary>
        private void HandleOverload(ActionContext ctx)
        {
            if (!ctx.IsHit || ctx.FinalDamage <= 0 || ctx.Flags.ContainsKey("IsEcho")) return;

            double chance = ctx.IsCrit ? OverloadChanceOnCrit : OverloadChance;
            if (_rng.NextDouble() < chance)
                ShamanEchoHelper.TryEcho(ctx.Engine, ctx.FinalDamage, "Lightning Bolt", ctx.Log,
                    minDamagePercent: OverloadDamagePercent, echoName: "Lightning Overload");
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
        }
    }
}
