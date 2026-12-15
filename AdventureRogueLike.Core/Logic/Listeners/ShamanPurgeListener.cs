using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Purge listener:
    /// Removes ALL debuffs and CC from the caster.
    /// Removes ALL buffs from the target.
    /// </summary>
    public class ShamanPurgeListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellCastCompleted)
                return;

            var ctx = evt.Context;
            if (ctx?.Spell == null) return;
            if (!string.Equals(ctx.Spell.SpellName, "Purge", StringComparison.OrdinalIgnoreCase))
                return;

            // Remove debuffs and CC from self (skip system/totem effects)
            var playerDebuffs = ctx.Engine.PlayerEffects
                .Where(e => !e.IsBuff && e.Type != "totem" && e.Type != "system")
                .ToList();
            foreach (var debuff in playerDebuffs)
            {
                ctx.Engine.PlayerEffects.Remove(debuff);
                ctx.Log.Add(new LogEntry(
                    $"     → Purge cleanses {debuff.Name}!", LogLevel.System));
            }

            // Remove buffs from enemy
            var enemyBuffs = ctx.Engine.EnemyEffects
                .Where(e => e.IsBuff)
                .ToList();
            foreach (var buff in enemyBuffs)
            {
                ctx.Engine.EnemyEffects.Remove(buff);
                ctx.Log.Add(new LogEntry(
                    $"     → Purge strips {buff.Name} from {ctx.Target.Name}!", LogLevel.System));
            }

            if (playerDebuffs.Count == 0 && enemyBuffs.Count == 0)
            {
                ctx.Log.Add(new LogEntry(
                    "     → Purge: nothing to cleanse or strip.", LogLevel.Dim));
            }
        }
    }
}
