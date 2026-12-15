using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Tigers Lust listener:
    /// On cast, grants 80 instant energy and applies energy regen buff
    /// (30% energy per turn for 2 turns).
    /// The haste buff is handled by the generic BuffApplicationListener.
    /// </summary>
    public class TigersLustListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType == CombatEventType.SpellCastCompleted)
            {
                HandleCast(evt);
                return;
            }

            if (eventType == CombatEventType.TurnStart && evt.ActorIsPlayer)
            {
                HandleEnergyRegen(evt);
            }
        }

        private void HandleCast(CombatEvent evt)
        {
            var ctx = evt.Context;
            if (ctx == null) return;

            if (!string.Equals(ctx.Spell.SpellName, "Tigers Lust",
                StringComparison.OrdinalIgnoreCase))
                return;

            // Grant 80 instant energy
            ctx.Caster.Mana = Math.Min(ctx.Caster.MaxMana, ctx.Caster.Mana + 80);
            ctx.Log.Add(new LogEntry(
                $"     → Tigers Lust: +80 energy! ({ctx.Caster.Mana}/{ctx.Caster.MaxMana})",
                LogLevel.Resource));

            // Apply energy regen buff (30% per turn for 2 turns)
            var regenBuff = new ActiveEffect("Tigers Lust Regen", "buff", 30, 2, isBuff: true);
            regenBuff.SkipNextTick = true;
            regenBuff.Description = "Regenerates 30% energy per turn";
            ctx.Engine.ApplyOrRefreshEffect(ctx.Engine.PlayerEffects, regenBuff, ctx.Log);
        }

        private void HandleEnergyRegen(CombatEvent evt)
        {
            if (evt.SourceEngine == null) return;

            var regenBuff = evt.SourceEngine.PlayerEffects.FirstOrDefault(e =>
                string.Equals(e.Name, "Tigers Lust Regen", StringComparison.OrdinalIgnoreCase) &&
                e.TurnsLeft > 0);

            if (regenBuff == null) return;

            // Regen 30% of max energy per turn
            int regen = (int)(evt.SourceEngine.Player.MaxMana * 0.30);
            evt.SourceEngine.Player.Mana = Math.Min(
                evt.SourceEngine.Player.MaxMana,
                evt.SourceEngine.Player.Mana + regen);

            var log = evt.Context?.Log ?? new System.Collections.Generic.List<LogEntry>();
            log.Add(new LogEntry(
                $"     → Tigers Lust Regen: +{regen} energy! ({evt.SourceEngine.Player.Mana}/{evt.SourceEngine.Player.MaxMana})",
                LogLevel.Resource));
        }
    }
}
