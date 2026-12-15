namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Pre-resolution listener: guarantees that self-targeting spells (heals, buffs)
    /// always connect by setting CanMiss = false before the hit roll is evaluated.
    ///
    /// You cannot miss yourself — any spell with IsSelfCast = true bypasses the
    /// normal hit-chance RNG entirely and is treated as an automatic hit.
    /// </summary>
    public class SelfCastListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (eventType != CombatEventType.BeforeHitRoll)
                return;

            var ctx = evt.Context;
            if (ctx == null || !ctx.Spell.IsSelfCast)
                return;

            ctx.CanMiss = false;
            ctx.Log.Add(new LogEntry(
                "     → Self-cast — guaranteed to connect.",
                LogLevel.System));
        }
    }
}
