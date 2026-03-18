namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Blackout Kick's DoT deals +5% damage per stack beyond 1.
    /// This is unique to Blackout Kick — the generic TickEffects loop
    /// has no stack-scaling logic; this listener applies it exclusively.
    /// </summary>
    public class BlackoutKickListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.BeforeEffectTick)
                return;

            var fx = evt.Status;
            if (fx == null || !string.Equals(fx.Name, "Blackout Kick DoT",
                    StringComparison.OrdinalIgnoreCase))
                return;

            if (fx.StackCount > 1)
                evt.DamageMultiplier = 1.0 + (fx.StackCount - 1) * 0.05;
        }
    }
}
