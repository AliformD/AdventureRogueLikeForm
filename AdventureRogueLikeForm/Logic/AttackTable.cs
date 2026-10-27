using System;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>What happened to one attack.</summary>
    public enum AttackOutcome { Miss, Dodge, Parry, Block, Crit, Hit }

    /// <summary>
    /// WoW Classic's "one roll" attack table for physical attacks.
    ///
    /// One number from 0 to 100 is rolled and looked up in this order:
    ///   Miss → Dodge → Parry → Block → Crit → Hit
    /// Each outcome takes a slice of the 100. Whatever is left over is a normal Hit.
    /// If the slices before Crit add up to a lot, Crit gets pushed off the table,
    /// exactly like Classic (that is why high dodge/parry also lowers crits taken).
    ///
    /// Spells use two rolls instead: one for hit/miss, then one for crit.
    /// </summary>
    public readonly struct AttackTable
    {
        public double Miss { get; }
        public double Dodge { get; }
        public double Parry { get; }
        public double Block { get; }
        public double Crit { get; }

        public AttackTable(double miss, double dodge = 0, double parry = 0, double block = 0, double crit = 0)
        {
            Miss = Clamp(miss);
            Dodge = Clamp(dodge);
            Parry = Clamp(parry);
            Block = Clamp(block);
            Crit = Clamp(crit);
        }

        /// <summary>Where the Crit slice starts (everything before it is miss, dodge, parry or block).</summary>
        public double CritStart => Math.Min(1.0, Miss + Dodge + Parry + Block);

        /// <summary>Looks up a roll from 0 (inclusive) to 1 (exclusive) on the table.</summary>
        public AttackOutcome Roll(double roll)
        {
            double edge = Miss;
            if (roll < edge) return AttackOutcome.Miss;
            edge += Dodge;
            if (roll < edge) return AttackOutcome.Dodge;
            edge += Parry;
            if (roll < edge) return AttackOutcome.Parry;
            edge += Block;
            if (roll < edge) return AttackOutcome.Block;
            edge += Crit;
            if (roll < edge) return AttackOutcome.Crit;
            return AttackOutcome.Hit;
        }

        /// <summary>True when the roll lands in the Crit slice.</summary>
        public bool IsCritRoll(double roll, double critChance)
            => roll >= CritStart && roll < CritStart + Math.Max(0, critChance);

        private static double Clamp(double v) => Math.Clamp(v, 0.0, 1.0);

        public override string ToString()
            => $"miss {Miss:P0} · dodge {Dodge:P0} · parry {Parry:P0} · block {Block:P0} · crit {Crit:P0}";
    }
}
