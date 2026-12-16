using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic
{
    public class ActionContext
    {
        public Character Caster { get; set; } = null!;
        public Enemy Target { get; set; } = null!;
        public Spell Spell { get; set; } = null!;

        // Hit resolution
        public bool CanMiss { get; set; } = true;
        public bool IsHit { get; set; }

        // Crit resolution
        public bool CritGuaranteed { get; set; }
        public double BonusCritChance { get; set; }
        public bool IsCrit { get; set; }

        // ── Classic one-roll attack table (physical attacks only) ──
        /// <summary>The single attack-table roll (0-1), or null when the spell used separate rolls.</summary>
        public double? AttackTableRoll { get; set; }
        /// <summary>Where the Crit slice starts on the attack table.</summary>
        public double AttackTableCritStart { get; set; }
        /// <summary>The target blocked: the hit still lands but for less, and it can't crit.</summary>
        public bool Blocked { get; set; }

        // Damage resolution
        public bool IsPhysical { get; set; }
        public int BaseDamage { get; set; }
        public int FinalDamage { get; set; }

        // Healing
        public int HealAmount { get; set; }

        /// <summary>Combo points a finisher spends on this cast (0 for anything else).</summary>
        public int ComboPointsSpent { get; set; }

        // Listeners can append log entries here
        public List<LogEntry> Log { get; } = new();

        // Extensible metadata for cross-listener communication
        public Dictionary<string, object> Flags { get; } = new();

        // Read-only reference to engine state (effects, cooldowns, etc.)
        public CombatEngine Engine { get; set; } = null!;
    }
}
