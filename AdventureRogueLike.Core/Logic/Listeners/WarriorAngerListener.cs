namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Generates Anger for the Warrior when the player takes damage.
    /// Normal hits: +20 Anger.  Critical hits: +25 Anger.
    /// Like Classic rage, hitting with a physical attack also builds Anger: +10 per hit
    /// (Phase 7E-2). Warriors start at 0 Anger, so the free Strike gets them going.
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
        public const int AngerPerAttackHit = 10;

        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType == CombatEventType.SpellCastCompleted)
            {
                OnPlayerAttack(evt.Context);
                return;
            }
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
                Enrage(engine, engine.GritPendingLog);
        }

        /// <summary>A physical attack by a Warrior that hits and deals damage builds Anger.</summary>
        private static void OnPlayerAttack(ActionContext? ctx)
        {
            if (ctx?.Spell == null || ctx.Engine == null) return;
            var player = ctx.Engine.Player;
            if (player == null || player.ResourceType != ResourceType.Anger) return;
            if (ctx.Spell.School != SpellSchool.Physical || !ctx.IsHit || ctx.FinalDamage <= 0) return;
            if (player.Mana >= player.MaxMana) return;

            int before = player.Mana;
            player.Mana = System.Math.Min(player.MaxMana, player.Mana + AngerPerAttackHit);
            ctx.Log.Add(new LogEntry($"  ⚡ Anger: +{player.Mana - before} from your hit. ({player.Mana}/{player.MaxMana})", LogLevel.Resource));
            if (player.Mana >= player.MaxMana)
                Enrage(ctx.Engine, ctx.Log);
        }

        private static void Enrage(CombatEngine engine, System.Collections.Generic.List<LogEntry> log)
        {
            if (engine.PlayerForm != null) return;   // a Druid's Bear Form builds Anger, but Enraged is the Warrior's
            var enrageEffect = new ActiveEffect("Enraged", "buff", 35, 3, isBuff: true);
            enrageEffect.SkipNextTick = true;
            engine.ApplyOrRefreshEffect(engine.PlayerEffects, enrageEffect, log);
            log.Add(new LogEntry(
                "  🔥 Anger maxed! Enrage activates! (+35% damage for 3 turns)",
                LogLevel.System));
        }
    }
}
