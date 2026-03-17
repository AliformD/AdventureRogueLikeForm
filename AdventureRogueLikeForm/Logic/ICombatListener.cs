namespace AdventureRogueLikeForm.Logic
{
    public interface ICombatListener
    {
        void OnEvent(CombatEventType eventType, CombatEvent evt);
    }
}
