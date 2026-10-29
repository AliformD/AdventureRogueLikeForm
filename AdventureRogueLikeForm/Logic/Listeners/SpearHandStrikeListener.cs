using System;
using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Spear Hand Strike listener:
    /// 1. On hit, checks if the enemy is channeling a spell.
    ///    - If channeling: uses engine.InterruptChannel to interrupt,
    ///      stun enemy 2 turns, enemy loses 50% resource,
    ///      locks the channeled spell for 10 turns, and grants the Monk up to 3 Chi stacks.
    /// </summary>
    public class SpearHandStrikeListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.SpellCastCompleted)
                return;

            var ctx = evt.Context;
            if (ctx == null || !ctx.IsHit) return;

            if (!string.Equals(ctx.Spell.SpellName, "Spear Hand Strike",
                StringComparison.OrdinalIgnoreCase))
                return;

            // Check if enemy is channeling
            if (ctx.Engine.IsEnemyChanneling)
            {
                // Interrupt the channel (stuns 2 turns, loses 50% resource)
                var interruptedSpell = ctx.Engine.InterruptChannel(isPlayer: false, ctx.Log);

                if (interruptedSpell != null)
                {
                    ctx.Log.Add(new LogEntry(
                        $"     → Spear Hand Strike interrupts {interruptedSpell.SpellName}!",
                        LogLevel.DamageCrit));

                    // Lock the interrupted spell for 10 turns
                    var spellLock = new ActiveEffect($"Spell Lock: {interruptedSpell.SpellName}", "debuff", 0, 10, isBuff: false);
                    spellLock.Description = $"{interruptedSpell.SpellName} locked for 10 rounds";
                    ctx.Engine.ApplyOrRefreshEffect(ctx.Engine.EnemyEffects, spellLock, ctx.Log);

                    // Gain up to 3 Chi stacks
                    ChiHelper.AddChi(ctx.Engine, ctx.Log, 3);
                    ctx.Log.Add(new LogEntry(
                        "     → Channel interrupted! Gained up to 3 Chi stacks!",
                        LogLevel.Heal));
                }
            }
            else
            {
                ctx.Log.Add(new LogEntry(
                    "     → Spear Hand Strike: No active channel to interrupt.",
                    LogLevel.System));
            }
        }
    }
}
