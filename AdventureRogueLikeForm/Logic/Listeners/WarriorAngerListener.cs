namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Generates Anger for the Warrior when the player takes damage.
    /// Normal hits: +20 Anger.  Critical hits: +25 Anger.
    /// Warriors start at 0 Anger and can only generate it by being hit.
    ///
    /// If the anger gained brings the warrior to max anger, the Enrage buff
    /// (Frenzied Rage) is automatically applied for 3 turns (+35% damage).
    ///
    /// Note: logging is written directly by CombatEngine.ExecuteEnemyTurn after the
    /// DamageTaken event fires, because that event has no ActionContext for listeners to
    /// append to. This listener handles the stat mutation; the engine handles the log.
    /// </summary>
    public class WarriorAngerListener : ICombatListener
    {
        public const int AngerPerNormalHit = 20;
        public const int AngerPerCritHit = 25;

        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.DamageTaken)
                return;

            var engine = evt.SourceEngine;
            if (engine == null) return;

            var player = engine.Player;
            if (player == null || player.ResourceType != ResourceType.Anger)
                return;

            if (player.Mana >= player.MaxMana)
                return;

            int generated = evt.IsCritical ? AngerPerCritHit : AngerPerNormalHit;
            int newMana = System.Math.Min(player.MaxMana, player.Mana + generated);
            bool hitMax = newMana >= player.MaxMana;
            player.Mana = newMana;

            if (hitMax)
            {
                var enrageEffect = new ActiveEffect("Frenzied Rage", "buff", 35, 3, isBuff: true);
                enrageEffect.SkipNextTick = true;
                engine.ApplyOrRefreshEffect(engine.PlayerEffects, enrageEffect, engine.GritPendingLog);
                engine.GritPendingLog.Add(new LogEntry(
                    "  🔥 Anger maxed! Enrage activates! (+35% damage for 3 turns)",
                    LogLevel.System));
            }
        }
    }
}
