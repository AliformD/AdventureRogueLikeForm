using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// The words and order for the WoW-style buff/debuff bar (Work Notes 7).
    /// Kept out of the UI so it can be tested.
    /// </summary>
    public static class AuraInfo
    {
        /// <summary>True for crowd control on someone (stun, fear, root, silence...).</summary>
        public static bool IsCc(ActiveEffect fx) => fx.Type == "cc" && !fx.IsBuff;

        /// <summary>
        /// Order on the bar, like WoW: crowd control first (most important), then debuffs
        /// and damage over time, then buffs. Shortest time left first inside each group.
        /// </summary>
        public static List<ActiveEffect> Order(IEnumerable<ActiveEffect> effects)
            => effects.Where(fx => !CombatInfo.IsHidden(fx))
                      .OrderBy(fx => IsCc(fx) ? 0 : fx.IsBuff ? 2 : 1)
                      .ThenBy(fx => fx.TurnsLeft)
                      .ToList();

        // Words that say what kind of effect it is, not which one ("Corruption DoT" → "Co").
        private static readonly HashSet<string> NoiseWords = new(StringComparer.OrdinalIgnoreCase) { "DoT", "HoT", "Buff", "Debuff" };

        /// <summary>One or two letters drawn on the icon: "Frost Nova" → "FN", "Silence" → "Si".</summary>
        public static string Initials(string name)
        {
            var words = name.Split(new[] { ' ', '-', '_' }, StringSplitOptions.RemoveEmptyEntries)
                            .Where(w => char.IsLetter(w[0]) && !NoiseWords.Contains(w)).ToArray();
            if (words.Length == 0) return "?";
            if (words.Length == 1)
                return words[0].Length > 1 ? $"{char.ToUpperInvariant(words[0][0])}{char.ToLowerInvariant(words[0][1])}" : words[0].ToUpperInvariant();
            return $"{char.ToUpperInvariant(words[0][0])}{char.ToUpperInvariant(words[1][0])}";
        }

        /// <summary>The big word shown on the card while someone is crowd controlled.</summary>
        public static string CcWord(CcFamily family) => family switch
        {
            CcFamily.Stun         => "STUNNED",
            CcFamily.Incapacitate => "INCAPACITATED",
            CcFamily.Fear         => "FEARED",
            CcFamily.Freeze       => "FROZEN",
            CcFamily.Slow         => "SLOWED",
            CcFamily.Root         => "ROOTED",
            CcFamily.Silence      => "SILENCED",
            CcFamily.Disarm       => "DISARMED",
            CcFamily.Disorient    => "DISORIENTED",
            CcFamily.Charm        => "CHARMED",
            CcFamily.Interrupt    => "LOCKED OUT",
            _                     => "CONTROLLED",
        };

        /// <summary>
        /// "STUNNED · 2 turns" (or "SILENCED + ROOTED · 1 turn"), or null when not crowd controlled.
        /// </summary>
        public static string? CcBanner(IEnumerable<ActiveEffect> effects)
        {
            var cc = effects.Where(fx => IsCc(fx) && !CombatInfo.IsHidden(fx) && fx.TurnsLeft > 0).ToList();
            if (cc.Count == 0) return null;
            var words = cc.Select(fx => CcWord(CrowdControl.GetFamily(fx.Name))).Distinct();
            int turns = cc.Max(fx => fx.TurnsLeft);
            return $"{string.Join(" + ", words)}  ·  {turns} round{(turns == 1 ? "" : "s")}";
        }

        /// <summary>True when the crowd control makes you lose your turn (shown in a stronger colour).</summary>
        public static bool CcStopsTurn(IEnumerable<ActiveEffect> effects)
            => effects.Any(fx => IsCc(fx) && fx.TurnsLeft > 0 && CrowdControl.PreventsAction(fx));
    }
}
