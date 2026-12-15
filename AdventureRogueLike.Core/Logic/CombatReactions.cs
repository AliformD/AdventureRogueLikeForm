using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic
{
    // ═════════════════════════════════════════════════════════════════════════
    //  Reaction hook (Godot plan E1.3): the place where a quick-time event (QTE)
    //  can change a hit or a heal. The rules code asks "how did the player react?"
    //  at the exact moment a number is decided; the screen answers.
    //
    //  Nothing answers yet (Reactions is null), so every number stays exactly as before.
    //  Phase 4 plugs the Godot QTE ring into this.
    // ═════════════════════════════════════════════════════════════════════════

    /// <summary>What the player is reacting to.</summary>
    public enum ReactionKind
    {
        /// <summary>The player's damage spell is landing on the enemy.</summary>
        Attack,
        /// <summary>The player's direct heal is landing.</summary>
        Heal,
        /// <summary>An enemy hit is about to land on the player (Parry / Dodge / Ward).</summary>
        Defense,
    }

    /// <summary>How well the player timed the press. None = no QTE was shown (QTEs off).</summary>
    public enum ReactionResult { None, Miss, Good, Perfect }

    /// <summary>Everything the screen needs to show one QTE.</summary>
    public sealed class ReactionRequest
    {
        public ReactionKind Kind { get; init; }
        /// <summary>The player's spell (Attack/Heal) or the enemy's spell (Defense; null = plain attack).</summary>
        public Spell? Spell { get; init; }
        /// <summary>Who is acting: the player's name or the enemy's name.</summary>
        public string SourceName { get; init; } = "";
        /// <summary>The damage or healing before the reaction.</summary>
        public int Amount { get; init; }
        /// <summary>Was this hit already a critical?</summary>
        public bool IsCritical { get; init; }
        /// <summary>A boss "big hit": the screen should telegraph it and give a longer window.</summary>
        public bool IsBigHit { get; init; }
    }

    /// <summary>
    /// Answers reaction requests. The Godot game implements this with its QTE ring;
    /// tests and the simulator can implement it with a fixed answer.
    /// </summary>
    public interface ICombatReactions
    {
        ReactionResult React(ReactionRequest request);
    }

    /// <summary>One reaction that happened in a round (kept on the beat it happened in).</summary>
    public sealed record ReactionRecord(ReactionKind Kind, ReactionResult Result, int AmountBefore, int AmountAfter);

    /// <summary>
    /// The sizes of the reaction bonuses (starting values from the plan, section 6; Design tunes them in D4.1).
    /// Missing never hurts: it just means no bonus.
    /// </summary>
    public static class ReactionRules
    {
        public static double PerfectAttackBonus = 0.15;
        public static double GoodAttackBonus = 0.05;
        public static double PerfectDefenseReduction = 0.50;
        public static double GoodDefenseReduction = 0.20;

        /// <summary>The amount after the reaction. Attack/Heal go up, Defense goes down. Never worse than no reaction.</summary>
        public static int Apply(ReactionKind kind, ReactionResult result, int amount)
        {
            if (amount <= 0) return amount;
            double mult = kind == ReactionKind.Defense
                ? result switch
                {
                    ReactionResult.Perfect => 1.0 - PerfectDefenseReduction,
                    ReactionResult.Good => 1.0 - GoodDefenseReduction,
                    _ => 1.0,
                }
                : result switch
                {
                    ReactionResult.Perfect => 1.0 + PerfectAttackBonus,
                    ReactionResult.Good => 1.0 + GoodAttackBonus,
                    _ => 1.0,
                };
            if (mult == 1.0) return amount;
            int after = (int)System.Math.Round(amount * mult);
            return kind == ReactionKind.Defense ? System.Math.Max(0, after) : System.Math.Max(amount, after);
        }

        /// <summary>The short line the combat log shows, e.g. "PERFECT! +15% damage".</summary>
        public static string Describe(ReactionKind kind, ReactionResult result, int before, int after)
        {
            string word = result == ReactionResult.Perfect ? "PERFECT" : "GOOD";
            return kind switch
            {
                ReactionKind.Defense => $"     ✦ {word} defense! {before - after} damage avoided.",
                ReactionKind.Heal => $"     ✦ {word}! +{after - before} healing.",
                _ => $"     ✦ {word}! +{after - before} damage.",
            };
        }
    }
}
