using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Seeded randomness for one run, following docs/REFERENCE_Seeded_Event_Key_RNG.md.
    /// Every roll comes from the run seed plus an EventKey (a string that names the
    /// decision, like "Combat:T3:Enemy:HitRoll"). The same seed and key always give the same number.
    /// </summary>
    public class RunRng
    {
        private readonly string _seed;

        /// <summary>The seed as players see and share it (trimmed and lower-cased).</summary>
        public string Seed => _seed;

        public RunRng(string seed)
        {
            _seed = Normalize(seed);
        }

        public static RunRng FromInt(int seed) => new RunRng(seed.ToString());

        /// <summary>Trims and lower-cases a seed so "ABC " and "abc" are the same run.</summary>
        public static string Normalize(string seed) => (seed ?? string.Empty).Trim().ToLowerInvariant();

        /// <summary>A random-looking seed for a new run, like "7f3a9c21".</summary>
        public static string NewSeedText() => Random.Shared.Next().ToString("x8");

        // ── Core rolls ──────────────────────────────────────────────────

        /// <summary>A number from 0 (included) to 1 (not included).</summary>
        public double Roll01(string eventKey)
        {
            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(_seed + "|" + eventKey));
            ulong value = BitConverter.ToUInt64(hash, 0);
            return (value >> 11) / (double)(1UL << 53);   // top 53 bits: exact in a double, never reaches 1.0
        }

        /// <summary>A whole number from min to max, both included.</summary>
        public int RollInt(string eventKey, int minInclusive, int maxInclusive)
        {
            if (maxInclusive <= minInclusive) return minInclusive;
            long range = (long)maxInclusive - minInclusive + 1;
            return minInclusive + (int)(Roll01(eventKey) * range);
        }

        public bool RollBool(string eventKey, double probability01) => Roll01(eventKey) < probability01;

        public T RollPick<T>(string eventKey, IReadOnlyList<T> items)
        {
            if (items.Count == 0) throw new ArgumentException("Cannot pick from an empty list.", nameof(items));
            return items[RollInt(eventKey, 0, items.Count - 1)];
        }

        /// <summary>Picks by weight. A bigger weight is picked more often.</summary>
        public T RollPick<T>(string eventKey, IReadOnlyList<T> items, IReadOnlyList<int> weights)
        {
            if (items.Count == 0) throw new ArgumentException("Cannot pick from an empty list.", nameof(items));
            int total = 0;
            foreach (int w in weights) total += Math.Max(0, w);
            if (total <= 0) return items[0];

            int roll = RollInt(eventKey, 0, total - 1);
            int acc = 0;
            for (int i = 0; i < items.Count; i++)
            {
                acc += Math.Max(0, weights[i]);
                if (roll < acc) return items[i];
            }
            return items[items.Count - 1];
        }

        /// <summary>Returns a shuffled copy. Each position has its own key, so the order is repeatable.</summary>
        public List<T> RollShuffle<T>(string eventKey, IReadOnlyList<T> items)
        {
            var copy = new List<T>(items);
            for (int i = copy.Count - 1; i > 0; i--)
            {
                int j = RollInt($"{eventKey}:Swap{i}", 0, i);
                (copy[i], copy[j]) = (copy[j], copy[i]);
            }
            return copy;
        }

        /// <summary>A new seed derived from this one, to branch a run ("fork") without changing the original.</summary>
        public string Fork(string forkKey) => SeedFrom(Roll01("Fork|" + forkKey));

        private static string SeedFrom(double value) => ((long)(value * long.MaxValue)).ToString("x16");
    }

    /// <summary>
    /// A <see cref="Random"/> that reads its numbers from a <see cref="RunRng"/>.
    /// Each number has its own key ("{scope}:Roll{n}"), so the same scope always gives the same
    /// list of numbers. This lets older code that takes a Random work with seeded runs.
    /// </summary>
    public sealed class KeyedRandom : Random
    {
        private readonly RunRng _rng;
        private readonly string _scope;
        private int _count;

        public KeyedRandom(RunRng rng, string scope)
        {
            _rng = rng;
            _scope = scope;
        }

        private double Next01() => _rng.Roll01($"{_scope}:Roll{_count++}");

        protected override double Sample() => Next01();
        public override double NextDouble() => Next01();
        public override float NextSingle() => (float)Next01();
        public override int Next() => (int)(Next01() * int.MaxValue);
        public override int Next(int maxValue) => maxValue <= 0 ? 0 : (int)(Next01() * maxValue);
        public override int Next(int minValue, int maxValue)
            => maxValue <= minValue ? minValue : minValue + (int)(Next01() * ((long)maxValue - minValue));
        public override long NextInt64() => (long)(Next01() * long.MaxValue);
        public override long NextInt64(long maxValue) => maxValue <= 0 ? 0 : (long)(Next01() * maxValue);
        public override long NextInt64(long minValue, long maxValue)
            => maxValue <= minValue ? minValue : minValue + (long)(Next01() * (maxValue - minValue));
        public override void NextBytes(byte[] buffer)
        {
            for (int i = 0; i < buffer.Length; i++) buffer[i] = (byte)(Next01() * 256);
        }
        public override void NextBytes(Span<byte> buffer)
        {
            for (int i = 0; i < buffer.Length; i++) buffer[i] = (byte)(Next01() * 256);
        }
    }

    /// <summary>
    /// Hands out repeatable Randoms for one run. Each one is a <see cref="KeyedRandom"/> whose
    /// key holds the run's adventure step and a use counter.
    /// </summary>
    public sealed class RunRandomSource
    {
        private readonly object _lock = new();
        private readonly Dictionary<string, int> _uses = new(StringComparer.Ordinal);

        public RunRng Rng { get; }

        /// <summary>How many adventure steps the run has taken. Saved with the run.</summary>
        public int StepIndex { get; private set; }

        public RunRandomSource(string seed, int stepIndex = 0)
        {
            Rng = new RunRng(seed);
            StepIndex = Math.Max(0, stepIndex);
        }

        /// <summary>Call once each time the player takes an adventure step.</summary>
        public void AdvanceStep()
        {
            lock (_lock)
            {
                StepIndex++;
                _uses.Clear();
            }
        }

        /// <summary>
        /// A Random for one job, like "Loot:Generator". Asking again for the same job in the same
        /// step gives the next stream, so two enemies in a row differ but are still repeatable.
        /// </summary>
        public Random Create(string name)
        {
            lock (_lock)
            {
                _uses.TryGetValue(name, out int used);
                _uses[name] = used + 1;
                return new KeyedRandom(Rng, $"{name}:Step{StepIndex}:Use{used}");
            }
        }
    }

    /// <summary>
    /// The place gameplay code asks for a Random. While a seeded run is on you get a repeatable
    /// one. With no run (menus, tests) you get a normal Random.
    /// </summary>
    public static class GameRandom
    {
        private static volatile RunRandomSource? _current;

        public static RunRandomSource? Current => _current;

        /// <summary>The run's seed, or null if no seeded run is on.</summary>
        public static string? Seed => _current?.Rng.Seed;

        /// <summary>The run's adventure step, or 0 if no seeded run is on.</summary>
        public static int StepIndex => _current?.StepIndex ?? 0;

        /// <summary>Starts (or resumes, with a saved step) a seeded run.</summary>
        public static void Begin(string seed, int stepIndex = 0) => _current = new RunRandomSource(seed, stepIndex);

        /// <summary>Back to normal unseeded randomness.</summary>
        public static void End() => _current = null;

        public static void AdvanceStep() => _current?.AdvanceStep();

        public static Random Create(string name)
        {
            var source = _current;
            return source == null ? new Random() : source.Create(name);
        }
    }
}
