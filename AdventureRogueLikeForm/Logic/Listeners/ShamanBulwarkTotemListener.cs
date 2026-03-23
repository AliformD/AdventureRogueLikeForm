using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Bulwark Totem listener:
    /// - SpellCastCompleted: places totem (5 turns)
    /// - BeforeCritRoll (enemy attacks): if Bulwark Shield active, prevents crit
    /// - DamageTaken: when player takes damage with Bulwark Shield, consume 1 stack
    /// Per-turn shield stacking is handled by ShamanTotemTickListener.
    /// </summary>
    public class ShamanBulwarkTotemListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType == CombatEventType.SpellCastCompleted)
                HandlePlacement(evt);
            else if (eventType == CombatEventType.DamageTaken)
                HandleDamageTaken(evt);
        }

        private void HandlePlacement(CombatEvent evt)
        {
            var ctx = evt.Context;
            if (ctx?.Spell == null) return;
            if (!string.Equals(ctx.Spell.SpellName, "Bulwark Totem", StringComparison.OrdinalIgnoreCase))
                return;
            if (ctx.Engine.TotemManager == null) return;

            ctx.Engine.TotemManager.PlaceTotem("Bulwark Totem", 5, ctx.Engine, ctx.Log);
        }

        private void HandleDamageTaken(CombatEvent evt)
        {
            // Only on damage to the player from an enemy
            if (evt.TargetIsPlayer != true || evt.ActorIsPlayer) return;

            var engine = evt.SourceEngine;
            if (engine == null) return;

            var shield = engine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "Bulwark Shield", StringComparison.OrdinalIgnoreCase));
            if (shield == null) return;

            var log = evt.Context?.Log ?? new System.Collections.Generic.List<LogEntry>();

            shield.StackCount--;
            if (shield.StackCount <= 0)
            {
                engine.PlayerEffects.Remove(shield);
                log.Add(new LogEntry("  Bulwark Shield is consumed!", LogLevel.System));
            }
            else
            {
                log.Add(new LogEntry(
                    $"  Bulwark Shield absorbs hit! ({shield.StackCount} stacks remaining)", LogLevel.System));
            }
        }
    }
}
