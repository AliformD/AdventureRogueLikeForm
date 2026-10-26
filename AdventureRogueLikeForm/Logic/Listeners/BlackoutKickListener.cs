using System;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Blackout Kick listener:
    /// 1. DoT deals +5% damage per stack beyond 1 (BeforeEffectTick).
    /// 2. On hit, 70% chance to generate a Chi stack (SpellCastCompleted).
    /// </summary>
    public class BlackoutKickListener : ICombatListener
    {
        private readonly Random _rng = GameRandom.Create("Combat:Blackout");

        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType == CombatEventType.BeforeEffectTick)
            {
                HandleDotScaling(evt);
                return;
            }

            if (eventType == CombatEventType.SpellCastCompleted)
            {
                HandleChiGeneration(evt);
            }
        }

        private void HandleDotScaling(CombatEvent evt)
        {
            var fx = evt.Status;
            if (fx == null || !string.Equals(fx.Name, "Blackout Kick DoT",
                    StringComparison.OrdinalIgnoreCase))
                return;

            if (fx.StackCount > 1)
                evt.DamageMultiplier = 1.0 + (fx.StackCount - 1) * 0.05;
        }

        private void HandleChiGeneration(CombatEvent evt)
        {
            var ctx = evt.Context;
            if (ctx == null || !ctx.IsHit)
                return;

            if (!string.Equals(ctx.Spell.SpellName, "Blackout Kick",
                StringComparison.OrdinalIgnoreCase))
                return;

            // 70% chance to generate Chi
            if (_rng.NextDouble() < 0.70)
            {
                ChiHelper.AddChi(ctx.Engine, ctx.Log);
            }
        }
    }
}
