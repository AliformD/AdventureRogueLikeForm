using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Tremor Totem listener:
    /// - SpellCastCompleted: places totem (5 turns) and applies Tremor Protection (2 stacks)
    /// - StatusApplied: when CC is applied to the player, if Tremor Protection has stacks,
    ///   prevents the CC and consumes a stack
    /// </summary>
    public class ShamanTremorTotemListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType == CombatEventType.SpellCastCompleted)
                HandlePlacement(evt);
            else if (eventType == CombatEventType.StatusApplied)
                HandleCCPrevention(evt);
        }

        private void HandlePlacement(CombatEvent evt)
        {
            var ctx = evt.Context;
            if (ctx?.Spell == null) return;
            if (!string.Equals(ctx.Spell.SpellName, "Tremor Totem", StringComparison.OrdinalIgnoreCase))
                return;
            if (ctx.Engine.TotemManager == null) return;

            ctx.Engine.TotemManager.PlaceTotem("Tremor Totem", 5, ctx.Engine, ctx.Log);

            // Apply Tremor Protection buff
            var protection = new ActiveEffect("Tremor Protection", "buff", 0, 5, true)
            {
                SkipNextTick = true,
                MaxStacks = 2,
                StackCount = 2,
                Description = "Prevents up to 2 CC effects."
            };
            ctx.Engine.PlayerEffects.Add(protection);
            ctx.Log.Add(new LogEntry(
                "     → Tremor Protection active! (2 CC effects will be prevented)", LogLevel.System));
        }

        private void HandleCCPrevention(CombatEvent evt)
        {
            // Only process CC applied to the player
            if (evt.TargetIsPlayer != true) return;

            var fx = evt.Status;
            if (fx == null || fx.Type != "cc") return;

            var engine = evt.SourceEngine ?? evt.Context?.Engine;
            if (engine == null) return;

            var protection = engine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "Tremor Protection", StringComparison.OrdinalIgnoreCase) &&
                e.StackCount > 0);
            if (protection == null) return;

            var log = evt.Context?.Log ?? new System.Collections.Generic.List<LogEntry>();

            // Prevent the CC
            engine.PlayerEffects.Remove(fx);
            protection.StackCount--;
            log.Add(new LogEntry(
                $"     → Tremor Protection absorbs {fx.Name}! ({protection.StackCount} charges remaining)",
                LogLevel.System));

            if (protection.StackCount <= 0)
            {
                engine.PlayerEffects.Remove(protection);
                log.Add(new LogEntry("  Tremor Protection fades.", LogLevel.Dim));
            }
        }
    }
}
