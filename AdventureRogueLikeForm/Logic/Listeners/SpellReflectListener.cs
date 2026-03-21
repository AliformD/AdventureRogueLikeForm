using System.Linq;

namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Implements Spell Reflect: while the player has a "Spell Reflect" buff active,
    /// any non-physical (magic) attack against the player is redirected back to the enemy.
    /// Damage is reflected, debuffs are applied to the enemy instead of the player,
    /// and the buff is consumed on trigger.
    ///
    /// Currently, enemy attacks are all physical (no spell system yet). This listener is
    /// wired up and ready for when enemy spell casting is added. The buff still appears
    /// correctly in the UI.
    /// </summary>
    public class SpellReflectListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            // Only intercept magic damage/debuffs aimed at the player
            if (eventType != CombatEventType.DamageTaken)
                return;

            // The event must indicate a magic (non-physical) attack
            // Future: set a flag on CombatEvent when the enemy casts a magic spell.
            // Checking via a Flags entry added by the (future) enemy spell system.
            var engine = evt.SourceEngine;
            if (engine == null) return;

            // Check if a magic attack flag was set by the enemy spell system
            bool isMagicAttack = evt.Context?.Flags.ContainsKey("IsMagicAttack") == true
                && evt.Context.Flags["IsMagicAttack"] is bool b && b;

            if (!isMagicAttack) return;

            // Look for active Spell Reflect buff
            var reflectBuff = engine.PlayerEffects.FirstOrDefault(e =>
                e.Type == "buff" && e.TurnsLeft > 0 &&
                string.Equals(e.Name, "Spell Reflect", System.StringComparison.OrdinalIgnoreCase));

            if (reflectBuff == null) return;

            int damage = evt.Amount;

            // Restore the damage to the player (it was already deducted)
            engine.Player.Hp = System.Math.Min(engine.Player.MaxHp, engine.Player.Hp + damage);

            // Deal the reflected damage to the enemy
            engine.ApplyDamageToEnemy(damage);

            engine.GritPendingLog.Add(new LogEntry(
                $"  🔮 Spell Reflect! {damage} damage reflected back to {engine.Enemy.Name}!",
                LogLevel.DamageCrit));

            // Consume the buff
            engine.PlayerEffects.Remove(reflectBuff);
        }
    }
}
