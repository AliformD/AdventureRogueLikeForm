namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Rolling Thunder listener:
    /// The buff application (2 stacks, 99t duration) is handled by BuffApplicationListener.
    /// Echo consumption is handled by ShamanEchoHelper checking for the "Rolling Thunder" effect.
    /// This listener is a placeholder for any additional Rolling Thunder behavior.
    /// </summary>
    public class ShamanRollingThunderListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            // Rolling Thunder buff application is handled by the generic BuffApplicationListener.
            // Echo consumption logic is in ShamanEchoHelper.TryEcho() which checks for
            // the "Rolling Thunder" effect and consumes stacks.
            // No additional listener logic needed at this time.
        }
    }
}
