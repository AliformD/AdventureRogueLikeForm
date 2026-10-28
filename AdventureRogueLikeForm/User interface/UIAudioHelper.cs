using System;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// Helpers for wiring audio feedback (hover/click sounds) to buttons.
    /// Shared across all screen classes.
    /// </summary>
    internal static class UIAudioHelper
    {
        private static DateTime _lastTooltipSoundTime = DateTime.MinValue;
        private const int TooltipSoundCooldownMs = 200;

        /// <summary>Attaches a hover sound to a button.</summary>
        public static void WireHoverSound(Button btn)
        {
            if (btn is MmoButton) return; // plays its own sounds
            btn.MouseEnter += (s, e) =>
            {
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlaySound(SoundRole.ButtonHover);
            };
        }

        /// <summary>Attaches a click sound to a button.</summary>
        public static void WireClickSound(Button btn)
        {
            if (btn is MmoButton) return; // plays its own sounds
            btn.Click += (s, e) =>
            {
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlaySound(SoundRole.MenuButtonClick);
            };
        }

        /// <summary>Plays the tooltip hover sound with a cooldown to prevent rapid-fire spam.</summary>
        public static void PlayTooltipSound()
        {
            if (!AudioManager.IsInitialized) return;
            var now = DateTime.UtcNow;
            if ((now - _lastTooltipSoundTime).TotalMilliseconds >= TooltipSoundCooldownMs)
            {
                _lastTooltipSoundTime = now;
                AudioManager.Instance.PlaySound(SoundRole.TooltipHover);
            }
        }
    }
}
