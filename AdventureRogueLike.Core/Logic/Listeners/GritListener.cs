using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Implements the Grit mechanic: when the player has the "Grit" buff active and takes damage,
    /// 75% of that damage is absorbed and redistributed as a DoT on the player over 7 turns.
    /// The player only takes 25% of the original burst damage immediately.
    /// </summary>
    public class GritListener : ICombatListener
    {
        private const double AbsorbFraction = 0.75;
        private const int DotTurns = 7;

        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.DamageTaken)
                return;

            var engine = evt.SourceEngine;
            if (engine == null) return;

            // Check for active Grit buff on the player
            var gritEffect = engine.PlayerEffects.FirstOrDefault(e =>
                e.Type == "buff" && e.TurnsLeft > 0 &&
                string.Equals(e.Name, "Grit", System.StringComparison.OrdinalIgnoreCase));

            if (gritEffect == null) return;

            int totalDamage = evt.Amount;
            if (totalDamage <= 0) return;

            // Calculate absorbed portion
            int absorbed = (int)(totalDamage * AbsorbFraction);
            int remaining = totalDamage - absorbed;

            // Restore the absorbed damage to the player's HP (it was already deducted)
            engine.Player.Hp = System.Math.Min(engine.Player.MaxHp, engine.Player.Hp + absorbed);

            // Apply the absorbed damage as a DoT over DotTurns
            int dotPerTurn = System.Math.Max(1, absorbed / DotTurns);
            var dotEffect = new ActiveEffect("Grit (DoT)", "dot", dotPerTurn, DotTurns, isBuff: false);
            dotEffect.CanCrit = false;   // it's your own delayed damage, not an attack
            engine.ApplyOrRefreshEffect(engine.PlayerEffects, dotEffect, engine.GritPendingLog);

            engine.GritPendingLog.Add(new LogEntry(
                $"  🛡 Grit absorbs {absorbed} damage! Taking {remaining} now, {dotPerTurn}/round × {DotTurns} rounds.",
                LogLevel.System));

            // Consume the Grit buff immediately (one-use reactive)
            engine.PlayerEffects.Remove(gritEffect);
        }
    }
}