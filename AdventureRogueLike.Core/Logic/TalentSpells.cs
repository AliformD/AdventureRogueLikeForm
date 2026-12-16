using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Spells that only a talent gives (Data/talent_spells.json), like Bloodthirst or Ice Barrier.
    /// They are not in the shop and not in spells.json. You get one as soon as you buy a rank of its
    /// talent, and lose it again if you undo that rank or reset your talents.
    /// </summary>
    public static class TalentSpells
    {
        /// <summary>Every talent-only spell, for every class.</summary>
        public static List<Spell> All { get; private set; } = new();

        /// <summary>Loads talent_spells.json. A missing or broken file just means no talent spells.</summary>
        public static void Load(string path)
        {
            try { All = File.Exists(path) ? SpellLoader.LoadSpellsFromJsonFile(path) : new List<Spell>(); }
            catch { All = new List<Spell>(); }
            foreach (var s in All) s.TalentGranted = true;
        }

        /// <summary>Use these spells (tests).</summary>
        public static void Use(List<Spell> spells)
        {
            All = spells ?? new List<Spell>();
            foreach (var s in All) s.TalentGranted = true;
        }

        /// <summary>The talent-only spells this player has right now (from talents with a rank).</summary>
        public static List<Spell> Owned(Character player)
        {
            var names = new HashSet<string>(
                TalentEffects.Active(player, "GrantSpell").Select(a => a.Effect.Spell).Where(n => !string.IsNullOrEmpty(n))!,
                StringComparer.OrdinalIgnoreCase);
            return All.Where(s => string.Equals(s.SpellClass, player.ClassType, StringComparison.OrdinalIgnoreCase)
                                  && names.Contains(s.SpellName)).ToList();
        }

        /// <summary>Finds a talent spell by its save key (for loading a saved loadout).</summary>
        public static Spell? FindByKey(string key) => All.FirstOrDefault(s => s.GetStableKey() == key);

        /// <summary>
        /// Keeps the loadout in step with the talents: talent spells you no longer own are taken out,
        /// and spells you got since <paramref name="ownedBefore"/> go into a free slot (max 6).
        /// Returns the spells that were added.
        /// </summary>
        public static List<Spell> SyncLoadout(Character player, List<Spell>? ownedBefore = null)
        {
            player.EquippedSpells ??= new List<Spell>();
            var owned = Owned(player);
            player.EquippedSpells.RemoveAll(s => s != null && s.TalentGranted
                && !owned.Any(o => string.Equals(o.SpellName, s.SpellName, StringComparison.OrdinalIgnoreCase)));

            var added = new List<Spell>();
            if (ownedBefore == null) return added;
            foreach (var spell in owned.Where(o => !ownedBefore.Any(b => b.SpellName == o.SpellName)))
            {
                if (player.EquippedSpells.Count >= 6) break;
                if (player.EquippedSpells.Any(s => s.SpellName == spell.SpellName)) continue;
                player.EquippedSpells.Add(spell);
                added.Add(spell);
            }
            return added;
        }
    }
}
