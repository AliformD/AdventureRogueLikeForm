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

        // Damage resolution
        public bool IsPhysical { get; set; }
        public int BaseDamage { get; set; }
        public int FinalDamage { get; set; }

        // Healing
        public int HealAmount { get; set; }

        // Listeners can append log entries here
        public List<LogEntry> Log { get; } = new();

        // Extensible metadata for cross-listener communication
        public Dictionary<string, object> Flags { get; } = new();

        // Read-only reference to engine state (effects, cooldowns, etc.)
        public CombatEngine Engine { get; set; } = null!;
    }
}
