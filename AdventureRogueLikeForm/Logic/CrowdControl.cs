using System;
using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// CC families, like World of Warcraft's diminishing-returns categories.
    /// The engine checks the family, not the spell's name, so every CC
    /// that shares a family behaves the same way and shares one DR timer.
    /// </summary>
    public enum CcFamily
    {
        None,
        Stun,           // Stun, Knockdown, Paralyzed — lose your turn
        Incapacitate,   // Polymorph, Hex, Sleep, Sap — lose your turn
        Fear,           // Fear, Horror — lose your turn
        Freeze,         // Freeze, Frozen — lose your turn
        Slow            // Snare, Daze — can still act, but slower
    }

    /// <summary>
    /// Shared rules for crowd control: which family an effect belongs to,
    /// whether it stops the target from acting, and diminishing returns (DR).
    /// </summary>
    public static class CrowdControl
    {
        /// <summary>Rounds after a CC ends before its family's DR resets to full.</summary>
        public const int DrResetRounds = 3;

        // Effect name → family. Add new CC names here.
        private static readonly Dictionary<string, CcFamily> FamilyByName =
            new Dictionary<string, CcFamily>(StringComparer.OrdinalIgnoreCase)
        {
            ["Stun"]             = CcFamily.Stun,
            ["Knockdown"]        = CcFamily.Stun,
            ["Paralyzed"]        = CcFamily.Stun,
            ["Interrupted Stun"] = CcFamily.Stun,

            ["Incapacitate"]     = CcFamily.Incapacitate,
            ["Polymorph"]        = CcFamily.Incapacitate,
            ["Hex"]              = CcFamily.Incapacitate,
            ["Sleep"]            = CcFamily.Incapacitate,
            ["Sap"]              = CcFamily.Incapacitate,

            ["Fear"]             = CcFamily.Fear,
            ["Horror"]           = CcFamily.Fear,

            ["Freeze"]           = CcFamily.Freeze,
            ["Frozen"]           = CcFamily.Freeze,

            ["Snare"]            = CcFamily.Slow,
            ["Daze"]             = CcFamily.Slow,
            ["Slow"]             = CcFamily.Slow,
        };

        /// <summary>
        /// Returns the CC family for an effect name. Unknown CC names count as
        /// Stun, so a new CC spell always does something.
        /// </summary>
        public static CcFamily GetFamily(string effectName)
        {
            if (string.IsNullOrWhiteSpace(effectName)) return CcFamily.None;
            return FamilyByName.TryGetValue(effectName, out var family) ? family : CcFamily.Stun;
        }

        /// <summary>True when this family makes the target lose its turn.</summary>
        public static bool PreventsAction(CcFamily family)
            => family == CcFamily.Stun || family == CcFamily.Incapacitate ||
               family == CcFamily.Fear || family == CcFamily.Freeze;

        /// <summary>True when an active effect makes the target lose its turn.</summary>
        public static bool PreventsAction(ActiveEffect fx)
            => fx.Type == "cc" && fx.TurnsLeft > 0 && PreventsAction(GetFamily(fx.Name));

        /// <summary>
        /// WoW-style diminishing returns: 1st CC full length, 2nd half, 3rd quarter,
        /// 4th immune. Rounds down, so a short CC can reach immune sooner.
        /// Returns 0 when the target is immune.
        /// </summary>
        public static int GetDiminishedDuration(int baseDuration, int timesAlreadyApplied)
        {
            if (baseDuration <= 0) return 0;
            return timesAlreadyApplied switch
            {
                0 => baseDuration,
                1 => baseDuration / 2,
                2 => baseDuration / 4,
                _ => 0
            };
        }

        /// <summary>Plain word for the combat log, e.g. "feared".</summary>
        public static string Describe(CcFamily family) => family switch
        {
            CcFamily.Incapacitate => "incapacitated",
            CcFamily.Fear         => "feared",
            CcFamily.Freeze       => "frozen",
            CcFamily.Slow         => "slowed",
            _                     => "stunned"
        };
    }

    /// <summary>
    /// Tracks DR for one combatant. One entry per CC family.
    /// </summary>
    public class CcDiminishingReturns
    {
        private class Entry
        {
            public int TimesApplied;
            public int ResetAtTurn;
        }

        private readonly Dictionary<CcFamily, Entry> _entries = new();

        /// <summary>
        /// Works out the DR duration for a new CC and records it.
        /// Returns 0 when the target is immune (nothing is recorded then).
        /// </summary>
        public int Apply(CcFamily family, int baseDuration, int currentTurn)
        {
            if (!_entries.TryGetValue(family, out var entry))
            {
                entry = new Entry();
                _entries[family] = entry;
            }

            if (currentTurn >= entry.ResetAtTurn)
                entry.TimesApplied = 0;

            int duration = CrowdControl.GetDiminishedDuration(baseDuration, entry.TimesApplied);
            if (duration <= 0)
                return 0;

            entry.TimesApplied++;
            entry.ResetAtTurn = currentTurn + duration + CrowdControl.DrResetRounds;
            return duration;
        }

        public void Clear() => _entries.Clear();
    }
}
