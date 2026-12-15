using System;
using System.Collections.Generic;

namespace AdventureRogueLikeForm.Logic.Controllers
{
    public class SpellPurchaseResult
    {
        public bool Success { get; init; }
        public string SpellName { get; init; } = string.Empty;
    }

    /// <summary>
    /// Stateless controller for spell-book operations (equip/remove/reorder/purchase).
    /// Delegates to <see cref="SaveSystem"/> and direct list manipulation.
    /// </summary>
    public class SpellBookController
    {
        /// <summary>
        /// Equips <paramref name="spell"/> if there is a free slot (max 6) and it is not
        /// already equipped, or removes it if already in the loadout (minimum 2 spells).
        /// Returns <c>true</c> when the loadout was modified.
        /// </summary>
        public bool ToggleSpell(Character player, Spell spell)
        {
            ArgumentNullException.ThrowIfNull(player);
            ArgumentNullException.ThrowIfNull(spell);

            var loadout = player.EquippedSpells ?? new List<Spell>();
            if (loadout.Contains(spell))
            {
                if (loadout.Count <= 2) return false;
                loadout.Remove(spell);
            }
            else
            {
                if (loadout.Count >= 6) return false;
                loadout.Add(spell);
            }
            player.EquippedSpells = loadout;
            return true;
        }

        public void MoveSpellUp(Character player, int index)
        {
            ArgumentNullException.ThrowIfNull(player);
            var loadout = player.EquippedSpells;
            if (loadout == null || index <= 0 || index >= loadout.Count) return;
            (loadout[index - 1], loadout[index]) = (loadout[index], loadout[index - 1]);
            player.EquippedSpells = loadout;
        }

        public void MoveSpellDown(Character player, int index)
        {
            ArgumentNullException.ThrowIfNull(player);
            var loadout = player.EquippedSpells;
            if (loadout == null || index < 0 || index >= loadout.Count - 1) return;
            (loadout[index + 1], loadout[index]) = (loadout[index], loadout[index + 1]);
            player.EquippedSpells = loadout;
        }

        public bool RemoveSpell(Character player, Spell spell)
        {
            ArgumentNullException.ThrowIfNull(player);
            ArgumentNullException.ThrowIfNull(spell);
            var loadout = player.EquippedSpells;
            if (loadout == null || loadout.Count <= 2) return false;
            loadout.Remove(spell);
            player.EquippedSpells = loadout;
            return true;
        }

        public SpellPurchaseResult TryPurchaseSpell(Character player, ProfileStateDto profile, Spell spell)
        {
            ArgumentNullException.ThrowIfNull(player);
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentNullException.ThrowIfNull(spell);

            bool bought = SaveSystem.TryPurchaseSpell(spell, player, profile);
            return new SpellPurchaseResult { Success = bought, SpellName = spell.SpellName };
        }
    }
}
