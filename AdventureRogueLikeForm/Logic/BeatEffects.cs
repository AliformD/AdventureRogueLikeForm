using System.Collections.Generic;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>What a floating combat number shows.</summary>
    public enum FxKind { Damage, Heal, Miss }

    /// <summary>One floating number (or "Miss") over a combat card.</summary>
    public record BeatFx(bool OnPlayer, FxKind Kind, int Amount, bool Crit, string Text);

    /// <summary>
    /// Works out the animations for one step ("beat") of a round, from how HP changed
    /// and what the log says. No UI code here, so it can be tested.
    /// </summary>
    public static class BeatEffects
    {
        public static List<BeatFx> For(CombatSnapshot before, CombatSnapshot after, IReadOnlyList<LogEntry> entries)
        {
            var list = new List<BeatFx>();
            bool crit = entries.Any(e => e.Level == LogLevel.DamageCrit || e.Text.Contains("CRITICAL"));

            Add(list, onPlayer: false, after.EnemyHp - before.EnemyHp, crit);
            Add(list, onPlayer: true, after.PlayerHp - before.PlayerHp, crit);

            // Nobody's HP moved but an attack missed: say so over whoever was attacked.
            if (list.Count == 0)
            {
                var miss = entries.FirstOrDefault(e => e.Level is LogLevel.Miss or LogLevel.Dodge or LogLevel.Parry
                                                       || e.Text.Contains(" misses") || e.Text.Contains("dodge"));
                if (miss != null)
                {
                    string t = miss.Text.ToLowerInvariant();
                    bool onPlayer = t.Contains("misses you") || t.Contains("you dodge") || t.Contains("you parry");
                    string word = t.Contains("dodge") ? "Dodge" : t.Contains("parr") ? "Parry" : "Miss";
                    list.Add(new BeatFx(onPlayer, FxKind.Miss, 0, false, word));
                }
            }
            return list;
        }

        private static void Add(List<BeatFx> list, bool onPlayer, int change, bool crit)
        {
            if (change < 0)
                list.Add(new BeatFx(onPlayer, FxKind.Damage, -change, crit, crit ? $"-{-change}!" : $"-{-change}"));
            else if (change > 0)
                list.Add(new BeatFx(onPlayer, FxKind.Heal, change, false, $"+{change}"));
        }
    }
}
