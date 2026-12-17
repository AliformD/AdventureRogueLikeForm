using System;
using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Every kind of quick-time prompt. To add a new one:
    ///   1. add its name here,
    ///   2. add one line to <see cref="QteCatalog.All"/> (name, how-to text, size, when it can show up),
    ///   3. in the Godot project, add a class in scripts/Combat/Qte/ and one line to QteGames.Create.
    /// Judging rules that need numbers go in <see cref="QteTiming"/> so the tests can check them.
    /// </summary>
    public enum QtePrompt
    {
        // ── The first four ──
        /// <summary>A ring shrinks onto a circle: press Space (or click) as it closes.</summary>
        Ring,
        /// <summary>Hold Space (or the mouse), a bar fills, let go on the gold mark.</summary>
        Hold,
        /// <summary>Press the arrow keys shown, in order, before the time runs out.</summary>
        Combo,
        /// <summary>Wait for the arrow to flash, then press that arrow fast.</summary>
        Dodge,

        // ── Keyboard ──
        /// <summary>A letter key flashes up: press that exact key, fast.</summary>
        QuickKey,
        /// <summary>Mash Space (or click) to fill a bar before time runs out.</summary>
        Mash,
        /// <summary>A marker swings back and forth along a bar: press when it is in the gold zone (golf swing).</summary>
        Sweep,
        /// <summary>A needle spins around a dial: press when it passes the gold notch (lock pick).</summary>
        Dial,
        /// <summary>Arrows flash one by one, then you repeat them from memory.</summary>
        Simon,
        /// <summary>Notes slide toward a line: press Space as each one crosses it (rhythm game).</summary>
        Rhythm,
        /// <summary>A needle wobbles: keep it in the zone with the left/right keys (fishing / balance).</summary>
        Balance,
        /// <summary>Type the word shown, fast. A wrong letter misses.</summary>
        TypeWord,

        // ── Mouse ──
        /// <summary>A weak spot glows somewhere on the target: click it, fast.</summary>
        WeakSpot,
        /// <summary>Targets pop up one after another: click each before it fades (whack-a-mole).</summary>
        Whack,
        /// <summary>Grab the rune and drag it into the circle.</summary>
        Drag,
        /// <summary>Hold the mouse button and trace through the dots in order to draw a shape.</summary>
        Rune,
        /// <summary>Swipe the mouse across the target along the arrow, in one quick slash.</summary>
        Slash,
        /// <summary>Spin the mouse around the target, round and round (crank it!).</summary>
        Crank,
    }

    /// <summary>How big a prompt is. Big prompts take more work and pay out more (see <see cref="ReactionRules"/>).</summary>
    public enum QteSize { Quick, Big }

    /// <summary>
    /// One line of the QTE list: what it is called, the short how-to shown on screen,
    /// how big it is, and when it can show up.
    /// </summary>
    /// <param name="Announce">
    /// The very short "what to do" shown big for a moment BEFORE the prompt starts (Angel, 2026-12-17):
    /// a verb and a button, readable at a glance ("HOLD SPACE", "SPIN THE MOUSE").
    /// </param>
    /// <param name="OneButton">Only needs Space or one mouse button, so Assist mode can use it.</param>
    /// <param name="Weight">How often it comes up compared with the others (1 = normal).</param>
    public sealed record QteInfo(
        QtePrompt Prompt, string Name, string Announce, string HowTo, QteSize Size, bool OneButton,
        bool Attack, bool Heal, bool Defense, double Weight = 1.0)
    {
        public bool Fits(ReactionKind kind) => kind switch
        {
            ReactionKind.Attack => Attack,
            ReactionKind.Heal => Heal,
            _ => Defense,
        };
    }

    /// <summary>
    /// The list of all QTEs and the picker that keeps them a surprise:
    /// it picks at random from the ones that fit, and avoids the ones you saw most recently.
    /// </summary>
    public static class QteCatalog
    {
        private const QteSize Q = QteSize.Quick, B = QteSize.Big;

        //                                 prompt              name         announce (big, first)  how-to (small line)                               size  1-btn  atk    heal   def
        public static readonly IReadOnlyList<QteInfo> All = new[]
        {
            new QteInfo(QtePrompt.Ring,     "Ring",      "PRESS SPACE",         "Press Space as the ring closes",               Q, true,  true,  true,  true, 1.2),
            new QteInfo(QtePrompt.Hold,     "Hold",      "HOLD SPACE",          "Hold Space, let go on the mark",               Q, true,  true,  true,  false),
            new QteInfo(QtePrompt.Combo,    "Combo",     "PRESS THE ARROWS",    "Combo! Press the arrows",                      B, false, true,  false, true),
            new QteInfo(QtePrompt.Dodge,    "Dodge",     "PRESS THE ARROW",     "Wait for the arrow...",                        Q, false, false, false, true, 1.2),
            new QteInfo(QtePrompt.QuickKey, "Quick Key", "PRESS THE KEY",       "Get ready to press the key...",                Q, false, true,  false, true),
            new QteInfo(QtePrompt.Mash,     "Mash",      "MASH SPACE",          "MASH Space!",                                  B, true,  true,  true,  true),
            new QteInfo(QtePrompt.Sweep,    "Sweep",     "PRESS SPACE",         "Press Space in the gold zone",                 Q, true,  true,  true,  true),
            new QteInfo(QtePrompt.Dial,     "Dial",      "PRESS SPACE",         "Press Space on the gold notch",                Q, true,  true,  true,  true),
            new QteInfo(QtePrompt.Simon,    "Memory",    "WATCH, THEN REPEAT",  "Watch the arrows...",                          B, false, true,  true,  false, 0.8),
            new QteInfo(QtePrompt.Rhythm,   "Rhythm",    "TAP TO THE BEAT",     "Press Space on each beat",                     B, true,  true,  true,  false),
            new QteInfo(QtePrompt.Balance,  "Balance",   "STEER A / D",         "Keep the needle in the zone (A / D)",          B, false, false, false, true),
            new QteInfo(QtePrompt.TypeWord, "Type It",   "TYPE THE WORD",       "Type the word!",                               B, false, true,  true,  true, 0.8),
            new QteInfo(QtePrompt.WeakSpot, "Weak Spot", "CLICK THE SPOT",      "Click the weak spot!",                         Q, false, true,  false, false),
            new QteInfo(QtePrompt.Whack,    "Whack",     "CLICK THE TARGETS",   "Click every target!",                          B, false, true,  false, false),
            new QteInfo(QtePrompt.Drag,     "Drag",      "DRAG WITH THE MOUSE", "Drag the rune into the circle",                Q, false, true,  true,  false),
            new QteInfo(QtePrompt.Rune,     "Draw Rune", "DRAW WITH THE MOUSE", "Hold the mouse and draw through the dots",     B, false, true,  true,  false),
            new QteInfo(QtePrompt.Slash,    "Slash",     "SWIPE THE MOUSE",     "Swipe along the arrow!",                       Q, false, true,  false, true),
            new QteInfo(QtePrompt.Crank,    "Crank",     "SPIN THE MOUSE",      "Spin the mouse around!",                       B, false, true,  true,  false),
        };

        public static QteInfo Info(QtePrompt prompt) => All.First(i => i.Prompt == prompt);

        /// <summary>The prompts that can show up for this reaction in this mode. Assist keeps to one-button prompts.</summary>
        public static IEnumerable<QteInfo> Choices(ReactionKind kind, QteMode mode)
            => All.Where(i => i.Fits(kind) && (mode != QteMode.Assist || i.OneButton));

        /// <summary>
        /// Picks a prompt at random from the ones that fit, skipping the ones in <paramref name="recent"/>
        /// (newest first) while there is still something else to pick, so you never see the same one twice in a row.
        /// </summary>
        public static QtePrompt Pick(ReactionKind kind, QteMode mode, Random rng, IReadOnlyCollection<QtePrompt> recent)
        {
            var choices = Choices(kind, mode).ToList();
            // Avoid the newest recent ones that could show here, but always leave at least one to pick.
            var avoid = recent.Where(r => choices.Any(c => c.Prompt == r)).Take(choices.Count - 1).ToHashSet();
            choices = choices.Where(c => !avoid.Contains(c.Prompt)).ToList();
            double roll = rng.NextDouble() * choices.Sum(c => c.Weight);
            foreach (var c in choices)
            {
                roll -= c.Weight;
                if (roll < 0) return c.Prompt;
            }
            return choices[^1].Prompt;
        }
    }

    /// <summary>
    /// How often prompts show up and how long the "what to do" announcement stays up.
    /// Angel (2026-12-17): QTEs should come up often but not every time, so you stay alert;
    /// and each one first flashes a short instruction so you know what to do before the clock starts.
    /// </summary>
    public static class QtePacing
    {
        /// <summary>The chance a hit (attack, heal or enemy hit on you) shows a prompt. 0.72 = 72%.</summary>
        public static double Chance = 0.72;

        /// <summary>
        /// Seconds the announcement ("HOLD SPACE") shows before the prompt is drawn and the timer starts.
        /// Angel's range: 0.4 to 0.8. Start at 0.8 and lower it if it feels slow.
        /// </summary>
        public static double AnnounceSeconds = 0.8;

        /// <summary>Rolls the dice: true = show a prompt this time.</summary>
        public static bool Roll(Random rng, double chance) => rng.NextDouble() < chance;
        public static bool Roll(Random rng) => Roll(rng, Chance);
    }

    /// <summary>
    /// Remembers the last few prompts shown so the next one is a surprise.
    /// The Godot fight screen keeps one of these for the whole fight.
    /// </summary>
    public sealed class QteDeck
    {
        private readonly Random _rng;
        private readonly LinkedList<QtePrompt> _recent = new();
        /// <summary>How many recent prompts to avoid.</summary>
        public int Memory { get; }

        public QteDeck(Random rng, int memory = 5) { _rng = rng; Memory = memory; }

        public QtePrompt Next(ReactionKind kind, QteMode mode)
        {
            var pick = QteCatalog.Pick(kind, mode, _rng, _recent);
            _recent.AddFirst(pick);
            while (_recent.Count > Memory) _recent.RemoveLast();
            return pick;
        }
    }

    /// <summary>The judging rules of the newer prompt types (the first four are in CombatReactions.cs).</summary>
    public static partial class QteTiming
    {
        /// <summary>
        /// How much extra time each mode gives on the newer prompts: time limits are multiplied by this.
        /// Assist 1.5x, Normal 1x, Hard 0.7x.
        /// </summary>
        public static double Slack(QteMode mode) => mode switch
        {
            QteMode.Assist => 1.5,
            QteMode.Hard => 0.7,
            _ => 1.0,
        };

        /// <summary>
        /// Judges a "finish it in time" prompt (Mash, Memory, Type It, Draw Rune, Crank...).
        /// Not finished, or a mistake = Miss. Finished using at most <paramref name="perfectShare"/> of the
        /// time = Perfect, otherwise Good.
        /// </summary>
        public static ReactionResult JudgeRace(bool finished, double secondsUsed, double limit, QteMode mode, double perfectShare = 0.6)
        {
            if (mode == QteMode.Off) return ReactionResult.None;
            if (!finished || secondsUsed > limit) return ReactionResult.Miss;
            return secondsUsed <= limit * perfectShare ? ReactionResult.Perfect : ReactionResult.Good;
        }

        /// <summary>
        /// Judges a prompt scored out of 1 (Whack: share of targets hit; Rhythm: points per note;
        /// Balance: share of time in the zone). 85% or more = Perfect, 55% or more = Good.
        /// </summary>
        public static ReactionResult JudgeScore(double score, QteMode mode)
        {
            if (mode == QteMode.Off) return ReactionResult.None;
            return score >= 0.85 ? ReactionResult.Perfect : score >= 0.55 ? ReactionResult.Good : ReactionResult.Miss;
        }

        /// <summary>Rhythm: points for one note. Perfect = 1, Good = 0.5, Miss = 0 (same windows as the ring).</summary>
        public static double NotePoints(double? offset, QteMode mode)
            => Judge(offset, mode, false) switch { ReactionResult.Perfect => 1.0, ReactionResult.Good => 0.5, _ => 0.0 };

        // ── Mash ──
        public static int MashPresses(QteMode mode) => mode switch { QteMode.Assist => 8, QteMode.Hard => 14, _ => 11 };
        public static double MashSeconds(QteMode mode) => 2.2 * Slack(mode);

        // ── Sweep and Dial ──
        /// <summary>Sweep: seconds for the marker to cross the bar once. It goes back and forth twice, then it's a miss.</summary>
        public const double SweepCrossSeconds = 0.8;
        /// <summary>Dial: seconds for one full turn of the needle. Two turns, then it's a miss.</summary>
        public const double DialTurnSeconds = 1.1;

        /// <summary>Sweep: where the marker is (0..1) after t seconds (bounces off both ends).</summary>
        public static double SweepPosition(double t)
        {
            double k = t / SweepCrossSeconds % 2.0;
            return k <= 1.0 ? k : 2.0 - k;
        }

        /// <summary>
        /// Sweep: judges a press. The distance from the zone's middle is turned into seconds
        /// (how long the marker takes to travel it) so the normal ring windows apply.
        /// </summary>
        public static ReactionResult JudgeSweep(double position, double target, QteMode mode, bool bigHit)
            => Judge((position - target) * SweepCrossSeconds, mode, bigHit);

        /// <summary>Dial: judges a press. Angles in turns (0..1); the gap is turned into seconds.</summary>
        public static ReactionResult JudgeDial(double needle, double notch, QteMode mode, bool bigHit)
        {
            double gap = ((needle - notch) % 1.0 + 1.5) % 1.0 - 0.5;   // -0.5..0.5 turns, the short way round
            return Judge(gap * DialTurnSeconds, mode, bigHit);
        }

        // ── Memory (Simon) ──
        public static int SimonLength(QteMode mode) => mode == QteMode.Hard ? 5 : 4;
        public const double SimonFlashSeconds = 0.5;
        public static double SimonSeconds(QteMode mode) => 2.6 * Slack(mode);

        // ── Rhythm ──
        public static int RhythmNotes(QteMode mode) => mode == QteMode.Hard ? 5 : 4;

        // ── Balance ──
        public static double BalanceSeconds => 2.4;
        /// <summary>Half the width of the safe zone (bar is 0..1).</summary>
        public static double BalanceZone(QteMode mode) => mode switch { QteMode.Hard => 0.11, _ => 0.15 };

        // ── Type It ──
        public static readonly string[] AttackWords = { "SLASH", "SMITE", "BURN", "CRUSH", "PIERCE", "STRIKE", "BLAST" };
        public static readonly string[] HealWords = { "MEND", "HEAL", "CURE", "BLESS", "RENEW" };
        public static readonly string[] DefenseWords = { "BLOCK", "GUARD", "DUCK", "WARD", "PARRY" };
        public static string PickWord(ReactionKind kind, QteMode mode, Random rng)
        {
            var list = kind switch { ReactionKind.Heal => HealWords, ReactionKind.Defense => DefenseWords, _ => AttackWords };
            var fits = list.Where(w => mode == QteMode.Hard ? w.Length >= 5 : w.Length <= 5).ToArray();
            return (fits.Length > 0 ? fits : list)[rng.Next(fits.Length > 0 ? fits.Length : list.Length)];
        }
        /// <summary>Seconds for a word: a base plus a little per letter.</summary>
        public static double TypeSeconds(string word, QteMode mode) => (0.9 + 0.38 * word.Length) * Slack(mode);

        // ── Weak spot / Quick key ──
        /// <summary>Clicking takes a moment longer than a key, so the weak spot gets 30% more time than a dodge.</summary>
        public static ReactionResult JudgeClick(double? reaction, bool onTarget, QteMode mode)
        {
            if (mode == QteMode.Off) return ReactionResult.None;
            if (reaction == null || !onTarget || reaction < 0) return ReactionResult.Miss;
            var (p, g) = DodgeReaction(mode, false);
            return reaction <= p * 1.3 ? ReactionResult.Perfect : reaction <= g * 1.3 ? ReactionResult.Good : ReactionResult.Miss;
        }

        /// <summary>Keys the Quick Key prompt can ask for (not the arrow keys; those are the Dodge's).</summary>
        public static readonly string QuickKeys = "QERTFGZXCVBJKL";

        // ── Whack ──
        public static int WhackTargets(QteMode mode) => mode == QteMode.Hard ? 5 : 4;
        /// <summary>How long each target stays up.</summary>
        public static double WhackTargetSeconds(QteMode mode) => 0.85 * Slack(mode);

        // ── Drag ──
        public static double DragSeconds(QteMode mode) => 2.0 * Slack(mode);
        /// <summary>
        /// Drag: dropped inside the inner ring, fast = Perfect; inside the outer ring in time = Good.
        /// distance = how far from the circle's middle it was dropped.
        /// </summary>
        public static ReactionResult JudgeDrop(double distance, double inner, double outer, double secondsUsed, QteMode mode)
        {
            if (mode == QteMode.Off) return ReactionResult.None;
            double limit = DragSeconds(mode);
            if (distance > outer || secondsUsed > limit) return ReactionResult.Miss;
            return distance <= inner && secondsUsed <= limit * 0.65 ? ReactionResult.Perfect : ReactionResult.Good;
        }

        // ── Draw rune ──
        public static double RuneSeconds(int dots, QteMode mode) => (1.2 + 0.4 * dots) * Slack(mode);

        // ── Slash ──
        /// <summary>
        /// Slash: judges a swipe. angleOff = how far (degrees) the swipe's direction is from the arrow;
        /// lengthShare = swipe length / line length; seconds = how long the swipe took.
        /// </summary>
        public static ReactionResult JudgeSlash(double angleOff, double lengthShare, double seconds, QteMode mode)
        {
            if (mode == QteMode.Off) return ReactionResult.None;
            if (angleOff > 35 || lengthShare < 0.6) return ReactionResult.Miss;
            double s = Slack(mode);
            return seconds <= 0.3 * s && angleOff <= 20 ? ReactionResult.Perfect : seconds <= 0.7 * s ? ReactionResult.Good : ReactionResult.Miss;
        }
        public static double SlashSeconds(QteMode mode) => 2.0 * Slack(mode);

        // ── Crank ──
        public static double CrankTurns(QteMode mode) => mode == QteMode.Hard ? 4 : 3;
        public static double CrankSeconds(QteMode mode) => 2.6 * Slack(mode);
    }
}
