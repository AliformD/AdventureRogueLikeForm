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
        Incapacitate,   // Polymorph, Hex, Sleep, Sap — lose your turn, breaks on any damage
        Fear,           // Fear, Horror — lose your turn, breaks after enough damage
        Freeze,         // Frozen (Frost Nova) — a root that also counts as "frozen"
        Slow,           // Snare, Daze — can still act, but slower
        Root,           // Root, Entangling Roots — melee can't reach, casters are fine
        Silence,        // Silence, Spell Lock — no magic, physical attacks still work
        Disarm,         // Disarm — physical damage halved
        Disorient,      // Blind, Scatter Shot — random move and 25% extra miss
        Charm,          // Charm, Mind Control — attacks itself
        Interrupt       // Counterspell — locked out of one spell school
    }

    /// <summary>How an enemy attacks. Decides which CC stops it (root vs silence).</summary>
    public enum AttackStyle { Melee, Ranged, Caster }

    /// <summary>
    /// Shared rules for crowd control: which family an effect belongs to,
    /// whether it stops the target from acting, and diminishing returns (DR).
    /// </summary>
    public static class CrowdControl
    {
        /// <summary>Rounds after a CC ends before its family's DR resets to full.
        /// Long enough that you can't wait out the DR and chain the same CC again
        /// in a normal fight.</summary>
        public const int DrResetRounds = 6;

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
            ["Freezing Trap"]    = CcFamily.Incapacitate,

            ["Fear"]             = CcFamily.Fear,
            ["Horror"]           = CcFamily.Fear,

            ["Freeze"]           = CcFamily.Freeze,
            ["Frozen"]           = CcFamily.Freeze,

            ["Snare"]            = CcFamily.Slow,
            ["Daze"]             = CcFamily.Slow,
            ["Slow"]             = CcFamily.Slow,

            ["Root"]             = CcFamily.Root,
            ["Rooted"]           = CcFamily.Root,
            ["Entangling Roots"] = CcFamily.Root,
            ["Net"]              = CcFamily.Root,

            ["Silence"]          = CcFamily.Silence,
            ["Spell Lock"]       = CcFamily.Silence,

            ["Disarm"]           = CcFamily.Disarm,
            ["Dismantle"]        = CcFamily.Disarm,

            ["Disorient"]        = CcFamily.Disorient,
            ["Blind"]            = CcFamily.Disorient,
            ["Scatter Shot"]     = CcFamily.Disorient,

            ["Charm"]            = CcFamily.Charm,
            ["Seduction"]        = CcFamily.Charm,
            ["Mind Control"]     = CcFamily.Charm,

            ["Interrupt"]        = CcFamily.Interrupt,
            ["Counterspell"]     = CcFamily.Interrupt,
            ["Counter Spell"]    = CcFamily.Interrupt,
            ["Lockout"]          = CcFamily.Interrupt,
        };

        /// <summary>A Fear breaks once the target has taken this share of its max HP.</summary>
        public const double FearBreakPercent = 0.20;

        /// <summary>Share of max HP healed each round while incapacitated (like Polymorph).</summary>
        public const double IncapacitateHealPercent = 0.10;

        /// <summary>Extra miss chance while disoriented (Blind).</summary>
        public const double DisorientMissChance = 0.25;

        /// <summary>
        /// Returns the CC family for an effect name. Unknown CC names count as
        /// Stun, so a new CC spell always does something.
        /// </summary>
        public static CcFamily GetFamily(string effectName)
        {
            if (string.IsNullOrWhiteSpace(effectName)) return CcFamily.None;
            return FamilyByName.TryGetValue(effectName, out var family) ? family : CcFamily.Stun;
        }

        /// <summary>True when this family makes the target lose its whole turn.</summary>
        public static bool PreventsAction(CcFamily family)
            => family == CcFamily.Stun || family == CcFamily.Incapacitate ||
               family == CcFamily.Fear;

        /// <summary>True when an active effect makes the target lose its turn.</summary>
        public static bool PreventsAction(ActiveEffect fx)
            => IsActive(fx) && PreventsAction(GetFamily(fx.Name));

        /// <summary>True for a CC effect that is still running (not faded or broken).</summary>
        public static bool IsActive(ActiveEffect fx)
            => fx.Type == "cc" && fx.TurnsLeft > 0 && !fx.Broken;

        /// <summary>Root and Freeze both hold the target in place.</summary>
        public static bool IsRoot(CcFamily family)
            => family == CcFamily.Root || family == CcFamily.Freeze;

        /// <summary>True when this family has WoW-style diminishing returns.
        /// Slows and interrupts don't.</summary>
        public static bool HasDiminishingReturns(CcFamily family)
            => family != CcFamily.None && family != CcFamily.Slow && family != CcFamily.Interrupt;

        /// <summary>The DR group a family counts toward. Freeze shares the Root group, like WoW.</summary>
        public static CcFamily DrCategory(CcFamily family)
            => family == CcFamily.Freeze ? CcFamily.Root : family;

        /// <summary>True when damage can break this family (unless the effect is unbreakable).</summary>
        public static bool BreaksOnDamage(CcFamily family)
            => family == CcFamily.Incapacitate || family == CcFamily.Fear;

        /// <summary>
        /// Works out if an enemy class fights in melee, at range, or with spells.
        /// </summary>
        public static AttackStyle GetAttackStyle(string enemyClass) => enemyClass switch
        {
            "Shaman" or "Mage" or "Cleric" or "Necromancer" or "Druid" or "Sorcerer" => AttackStyle.Caster,
            "Archer" or "Hunter" => AttackStyle.Ranged,
            _ => AttackStyle.Melee
        };

        /// <summary>The spell school an enemy's attacks use. Non-casters hit with Physical.</summary>
        public static SpellSchool GetAttackSchool(string enemyClass) => enemyClass switch
        {
            "Shaman" or "Druid" => SpellSchool.Nature,
            "Mage"              => SpellSchool.Frost,
            "Cleric"            => SpellSchool.Holy,
            "Necromancer"       => SpellSchool.Shadow,
            "Sorcerer"          => SpellSchool.Arcane,
            _                   => SpellSchool.Physical
        };

        /// <summary>
        /// Diminishing returns for the same type of CC: 1st full length, 2nd half
        /// (rounded down, at least 1 round), 3rd immune. A 3-round stun goes 3, then 1,
        /// then doesn't work. Different types (stun, fear, blind...) don't share DR.
        /// Returns 0 when the target is immune.
        /// </summary>
        public static int GetDiminishedDuration(int baseDuration, int timesAlreadyApplied)
        {
            if (baseDuration <= 0) return 0;
            return timesAlreadyApplied switch
            {
                0 => baseDuration,
                1 => Math.Max(1, baseDuration / 2),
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
            CcFamily.Root         => "rooted",
            CcFamily.Silence      => "silenced",
            CcFamily.Disarm       => "disarmed",
            CcFamily.Disorient    => "disoriented",
            CcFamily.Charm        => "charmed",
            CcFamily.Interrupt    => "locked out",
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
