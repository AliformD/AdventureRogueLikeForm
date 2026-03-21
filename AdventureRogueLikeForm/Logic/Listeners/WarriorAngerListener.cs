namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Generates Anger (Rage) for the Warrior when the player takes damage.
    /// Normal hits: +20 Anger.  Critical hits: +25 Anger.
    /// Warriors start at 0 Anger and can only generate it by being hit.
    ///
    /// Note: logging is written directly by CombatEngine.ExecuteEnemyTurn after the
    /// DamageTaken event fires, because that event has no ActionContext for listeners to
    /// append to. This listener handles the stat mutation; the engine handles the log.
    /// </summary>
    public class WarriorAngerListener : ICombatListener
    {
        public const int AngerPerNormalHit = 20;
        public const int AngerPerCritHit   = 25;

        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.DamageTaken)
                return;

            var engine = evt.SourceEngine;
            if (engine == null) return;

            var player = engine.Player;
            if (player == null || player.ResourceType != ResourceType.Rage)
                return;

            if (player.Mana >= player.MaxMana)
                return;

            int generated = evt.IsCritical ? AngerPerCritHit : AngerPerNormalHit;
            player.Mana   = System.Math.Min(player.MaxMana, player.Mana + generated);
        }
    }
}
