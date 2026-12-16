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
        /// <summary>
        /// The round so far (log lines and finished beats up to this moment), so the screen can
        /// play what already happened before it shows the QTE. Read it only while React is running.
        /// </summary>
        public CombatActionResult? RoundSoFar { get; init; }
        /// <summary>
        /// Set by whoever answers: how big the prompt was that the player saw.
        /// Big prompts (several steps, like a combo or drawing a rune) pay out more. Default: Quick.
        /// </summary>
        public QteSize Size { get; set; } = QteSize.Quick;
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
    /// The sizes of the reaction bonuses. Angel (2026-12-16) wants hitting a QTE to be rewarded
    /// heavily: a lot more damage dealt and a lot less taken. Big prompts (several steps) pay more
    /// than quick ones. Missing never hurts: it just means no bonus, so QTEs are never needed to win.
    /// QteTests checks how much stronger an always-Perfect player ends up.
    /// </summary>
    public static class ReactionRules
    {
        // Quick prompts (one press, one click, one swipe).
        public static double PerfectAttackBonus = 0.20;
        public static double GoodAttackBonus = 0.08;
        public static double PerfectDefenseReduction = 0.30;
        public static double GoodDefenseReduction = 0.12;

        // Big prompts (combos, drawing, mashing, rhythm...).
        public static double BigPerfectAttackBonus = 0.35;
        public static double BigGoodAttackBonus = 0.14;
        public static double BigPerfectDefenseReduction = 0.50;
        public static double BigGoodDefenseReduction = 0.20;

        /// <summary>Same as the other Apply, for a quick prompt.</summary>
        public static int Apply(ReactionKind kind, ReactionResult result, int amount) => Apply(kind, result, amount, QteSize.Quick);

        /// <summary>The bonus (attack/heal) or reduction (defense) as a share, e.g. 0.2 = 20%.</summary>
        public static double Bonus(ReactionKind kind, ReactionResult result, QteSize size)
        {
            bool big = size == QteSize.Big;
            if (kind == ReactionKind.Defense)
                return result switch
                {
                    ReactionResult.Perfect => big ? BigPerfectDefenseReduction : PerfectDefenseReduction,
                    ReactionResult.Good => big ? BigGoodDefenseReduction : GoodDefenseReduction,
                    _ => 0,
                };
            return result switch
            {
                ReactionResult.Perfect => big ? BigPerfectAttackBonus : PerfectAttackBonus,
                ReactionResult.Good => big ? BigGoodAttackBonus : GoodAttackBonus,
                _ => 0,
            };
        }

        /// <summary>The amount after the reaction. Attack/Heal go up, Defense goes down. Never worse than no reaction.</summary>
        public static int Apply(ReactionKind kind, ReactionResult result, int amount, QteSize size)
        {
            if (amount <= 0) return amount;
            double bonus = Bonus(kind, result, size);
            if (bonus == 0) return amount;
            double mult = kind == ReactionKind.Defense ? 1.0 - bonus : 1.0 + bonus;
            int after = (int)System.Math.Round(amount * mult);
            // A good press always does something, even on a tiny hit (7% of 3 would round to nothing).
            if (kind == ReactionKind.Defense) return System.Math.Max(0, System.Math.Min(after, amount - 1));
            return System.Math.Max(amount + 1, after);
        }

        /// <summary>
        /// What the defense press is called for a class (plan section 6):
        /// Parry for Warrior/Paladin, Dodge for Rogue/Monk/Hunter, Ward for casters.
        /// </summary>
        public static string DefenseName(string className) => className switch
        {
            "Warrior" or "Paladin" or "Death Knight" => "Parry",
            "Rogue" or "Monk" or "Hunter" or "Druid" => "Dodge",
            _ => "Ward",
        };

        /// <summary>The short line the combat log shows, e.g. "PERFECT! +4 damage.".</summary>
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

    /// <summary>The QTE setting. Off = no presses and no bonus (numbers exactly as before QTEs).</summary>
    public enum QteMode { Off, Assist, Normal, Hard }

    /// <summary>
    /// QTE timing (Godot plan E4.1): a ring closes on the target over <see cref="RingSeconds"/>.
    /// Pressing close to the moment it closes is Perfect, a bit off is Good, else Miss.
    /// Kept here (not in the Godot screen) so tests can check it.
    /// </summary>
    public static partial class QteTiming
    {
        /// <summary>How long the ring takes to close. Boss "big hits" give more warning.</summary>
        public static double RingSeconds(ReactionKind kind, bool bigHit)
            => bigHit ? 1.3 : kind == ReactionKind.Defense ? 0.75 : 0.9;

        /// <summary>How far from the close (either side, in seconds) still counts as Perfect / Good.</summary>
        public static (double perfect, double good) Windows(QteMode mode, bool bigHit)
        {
            var (p, g) = mode switch
            {
                QteMode.Assist => (0.11, 0.26),
                QteMode.Hard => (0.045, 0.11),
                _ => (0.07, 0.17),
            };
            return bigHit ? (p * 1.3, g * 1.3) : (p, g);
        }

        /// <summary>Judges one press. offset = press time minus close time (negative = early). null = never pressed.</summary>
        public static ReactionResult Judge(double? offset, QteMode mode, bool bigHit)
        {
            if (mode == QteMode.Off) return ReactionResult.None;
            if (offset == null) return ReactionResult.Miss;
            var (perfect, good) = Windows(mode, bigHit);
            double off = System.Math.Abs(offset.Value);
            return off <= perfect ? ReactionResult.Perfect : off <= good ? ReactionResult.Good : ReactionResult.Miss;
        }

        /// <summary>After the close, how long the ring waits for a late press before it counts as a Miss.</summary>
        public static double LateLimit(QteMode mode, bool bigHit) => Windows(mode, bigHit).good;

        // ── Other prompt types (all judged against the same Perfect / Good windows, so no type is a free win) ──

        /// <summary>Hold-and-release: how long the bar takes to fill from empty to full.</summary>
        public const double HoldFillSeconds = 1.25;

        /// <summary>Where the gold mark sits on the hold bar (0..1). Random per prompt so it can't be learned by rhythm.</summary>
        public static double HoldTarget(System.Random rng) => 0.62 + rng.NextDouble() * 0.23;

        /// <summary>
        /// Judges a hold-and-release. release = how full the bar was when let go (0..1), null = never held.
        /// The distance from the mark is turned back into seconds so it uses the normal timing windows.
        /// </summary>
        public static ReactionResult JudgeHold(double? release, double target, QteMode mode, bool bigHit)
        {
            if (mode == QteMode.Off) return ReactionResult.None;
            if (release == null) return ReactionResult.Miss;
            return Judge((release.Value - target) * HoldFillSeconds, mode, bigHit);
        }

        /// <summary>Combo: how many arrow keys to press, and how long you get for all of them.</summary>
        public static int ComboLength(QteMode mode) => mode == QteMode.Hard ? 4 : 3;
        public static double ComboSeconds(QteMode mode) => mode switch
        {
            QteMode.Assist => 3.0,
            QteMode.Hard => 1.7,
            _ => 2.2,
        };

        /// <summary>
        /// Judges a combo. A wrong key or running out of time is a Miss. Finishing with at least
        /// 40% of the time left is Perfect, otherwise Good.
        /// </summary>
        public static ReactionResult JudgeCombo(bool allCorrect, double secondsUsed, QteMode mode)
        {
            if (mode == QteMode.Off) return ReactionResult.None;
            double limit = ComboSeconds(mode);
            if (!allCorrect || secondsUsed > limit) return ReactionResult.Miss;
            return secondsUsed <= limit * 0.6 ? ReactionResult.Perfect : ReactionResult.Good;
        }

        /// <summary>Dodge: how long the arrow can take to flash up after the warning (min, max seconds).</summary>
        public static (double min, double max) DodgeDelay(bool bigHit) => bigHit ? (0.6, 1.1) : (0.4, 0.9);

        /// <summary>Dodge: how fast (seconds after the arrow flashes) still counts as Perfect / Good.</summary>
        public static (double perfect, double good) DodgeReaction(QteMode mode, bool bigHit)
        {
            var (p, g) = mode switch
            {
                QteMode.Assist => (0.60, 1.00),
                QteMode.Hard => (0.36, 0.60),
                _ => (0.46, 0.78),
            };
            return bigHit ? (p * 1.2, g * 1.2) : (p, g);
        }

        /// <summary>
        /// Judges a dodge. reaction = seconds from the arrow flashing to the press; null = no press
        /// (or a press before the flash). A wrong arrow is a Miss.
        /// </summary>
        public static ReactionResult JudgeDodge(double? reaction, bool correctKey, QteMode mode, bool bigHit)
        {
            if (mode == QteMode.Off) return ReactionResult.None;
            if (reaction == null || !correctKey || reaction < 0) return ReactionResult.Miss;
            var (perfect, good) = DodgeReaction(mode, bigHit);
            return reaction <= perfect ? ReactionResult.Perfect : reaction <= good ? ReactionResult.Good : ReactionResult.Miss;
        }

        /// <summary>Which kind of prompt to show (a random one that fits). See <see cref="QteCatalog"/>.</summary>
        public static QtePrompt PickPrompt(ReactionKind kind, QteMode mode, System.Random rng)
            => QteCatalog.Pick(kind, mode, rng, System.Array.Empty<QtePrompt>());

        /// <summary>The next setting when the player taps the QTE button: Normal → Hard → Off → Assist → Normal.</summary>
        public static QteMode Next(QteMode mode) => mode switch
        {
            QteMode.Normal => QteMode.Hard,
            QteMode.Hard => QteMode.Off,
            QteMode.Off => QteMode.Assist,
            _ => QteMode.Normal,
        };
    }
}
