using System.Collections.Generic;
using AdventureRogueLike;
using AdventureRogueLike.Spells;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// Shared state object passed between all forms.
    /// One instance lives for the entire run.
    /// </summary>
    public class GameState
    {
        public Character Player { get; set; }
        public List<Spell> AllSpells { get; set; } = new();

        // ── Run progress ───────────────────────────────────────────
        public int KillCount     { get; set; } = 0;   // resets after rest
        public int TotalKills    { get; set; } = 0;   // never resets
        public int BossesDefeated { get; set; } = 0;

        // ── Rest gate ─────────────────────────────────────────────
        public bool CanRest => KillCount >= 3;

        // ── Unlocked classes ──────────────────────────────────────
        // These are the classes available from the start.
        // Later runs can unlock more by adding to this list.
        public static readonly List<string> UnlockedClasses = new()
        {
            "Monk",
            "Warrior",
            "Mage",
            "Priest",
        };
    }

    /// <summary>
    /// Result returned from the CombatForm to AdventureForm.
    /// </summary>
    public enum CombatOutcome
    {
        Victory,
        Defeat,
        Fled,
    }
}
