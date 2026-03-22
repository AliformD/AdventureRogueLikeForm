namespace AdventureRogueLikeForm.Logic.Listeners
{
    /// <summary>
    /// Plays combat sound effects in response to combat events.
    /// Registered alongside other listeners in CombatEngine.Initialize().
    /// </summary>
    public class CombatAudioListener : ICombatListener
    {
        public void OnEvent(CombatEventType eventType, CombatEvent evt)
        {
            if (!AudioManager.IsInitialized) return;

            switch (eventType)
            {
                case CombatEventType.Dodge when evt.ActorIsPlayer:
                    AudioManager.Instance.PlaySound(SoundRole.PlayerDodge);
                    break;

                case CombatEventType.Parry when evt.ActorIsPlayer:
                    AudioManager.Instance.PlaySound(SoundRole.PlayerParry);
                    break;

                case CombatEventType.CriticalHit when evt.ActorIsPlayer:
                    AudioManager.Instance.PlaySound(SoundRole.PlayerCrit);
                    break;

                case CombatEventType.SpellMiss when evt.ActorIsPlayer:
                    AudioManager.Instance.PlaySound(SoundRole.PlayerMiss);
                    break;

                case CombatEventType.CriticalHit when evt.TargetIsPlayer == true:
                    AudioManager.Instance.PlaySound(SoundRole.PlayerHitByCrit);
                    break;
            }
        }
    }
}
