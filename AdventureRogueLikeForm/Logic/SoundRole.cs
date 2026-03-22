namespace AdventureRogueLikeForm.Logic
{
    /// <summary>Identifies every distinct sound or music track the game can play.</summary>
    public enum SoundRole
    {
        // ── Combat SFX ───────────────────────────────────────────
        PlayerDodge,
        PlayerParry,
        PlayerCrit,
        PlayerMiss,
        PlayerHitByCrit,
        ConditionalSpellReady,

        // ── Music / Songs ────────────────────────────────────────
        PlayerDeathSong,
        PlayerLevelUpSong,
        GameStartSong,
        LegendaryEnemyEnters,
        EliteEnemyEnters,
        BossBattleTheme,

        // ── UI SFX ───────────────────────────────────────────────
        EnterRestMenu,
        LeaveRestMenu,
        OpenSettingsMenu,
        UseConsumable,
        MenuButtonClick,
        SpellButtonUnavailable,
        TooltipHover,
        ButtonHover,
        EquipGear,
        PurchaseItem,
    }

    /// <summary>Volume channel categories — each has an independent volume slider.</summary>
    public enum AudioChannel
    {
        Combat,
        Music,
        UI,
    }

    public static class SoundRoleExtensions
    {
        /// <summary>Returns the volume channel a given sound role belongs to.</summary>
        public static AudioChannel GetChannel(this SoundRole role) => role switch
        {
            SoundRole.PlayerDodge           => AudioChannel.Combat,
            SoundRole.PlayerParry           => AudioChannel.Combat,
            SoundRole.PlayerCrit            => AudioChannel.Combat,
            SoundRole.PlayerMiss            => AudioChannel.Combat,
            SoundRole.PlayerHitByCrit       => AudioChannel.Combat,
            SoundRole.ConditionalSpellReady => AudioChannel.Combat,

            SoundRole.PlayerDeathSong       => AudioChannel.Music,
            SoundRole.PlayerLevelUpSong     => AudioChannel.Music,
            SoundRole.GameStartSong         => AudioChannel.Music,
            SoundRole.LegendaryEnemyEnters  => AudioChannel.Music,
            SoundRole.EliteEnemyEnters      => AudioChannel.Music,
            SoundRole.BossBattleTheme       => AudioChannel.Music,

            _ => AudioChannel.UI,
        };

        /// <summary>Returns true for roles that should be played through the music channel (one-at-a-time, supports looping).</summary>
        public static bool IsMusic(this SoundRole role) => role.GetChannel() == AudioChannel.Music;
    }
}
