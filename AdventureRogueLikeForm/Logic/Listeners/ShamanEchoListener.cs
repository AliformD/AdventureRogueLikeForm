using System;
using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Passive echo listener: when Totem of Echoing Streams is active,
    /// each Shaman damage spell has a 60% chance to Echo after dealing damage.
    /// </summary>
    public class ShamanEchoListener : ICombatListener
    {
        private readonly Random _rng = GameRandom.Create("Combat:ShamanEcho");

        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.DamageApplied)
                return;

            if (!evt.ActorIsPlayer || evt.Amount <= 0)
                return;

            var ctx = evt.Context;
            var engine = ctx?.Engine ?? evt.SourceEngine;
            if (engine?.TotemManager == null)
                return;

            // Only for Shaman spells
            if (ctx?.Spell == null || !string.Equals(ctx.Spell.SpellClass, "Shaman", StringComparison.OrdinalIgnoreCase))
                return;

            // Skip if this is already an echo (prevent double-triggering from the same listener)
            if (ctx.Flags.ContainsKey("IsEcho"))
                return;

            if (!engine.TotemManager.IsTotemActive("Totem of Echoing Streams"))
                return;

            if (_rng.NextDouble() < 0.60)
            {
                var log = ctx.Log;
                ShamanEchoHelper.TryEcho(engine, evt.Amount, ctx.Spell.SpellName, log);
            }
        }
    }
}
