using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;
using AdventureRogueLikeForm.Logic.Controllers;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// Displays and manages the player's spell loadout, owned spells, and purchasable spells.
    /// </summary>
    internal class SpellBookScreen
    {
        public event Action? OnBack;
        /// <summary>Fired when the player purchases a spell; carries the spell name for a main menu notification.</summary>
        public event Action<string>? OnSpellPurchased;

        private readonly SpellBookController _spellBookController;
        private Panel _pnlList = null!;

        // Layout constants
        private const int RowH = 60;
        private const int RowGap = 8;
        private const int RowW = 1500;
        private const int RowButtonX = 1200;
        private const int ActionBtnW = 150;
        private const int ActionBtnH = 44;
        private const int BtnGap = 9;
        private const int BtnY = 7;
        private const int ArrowBtnW = 60;
        private const int ArrowBtnH = 42;

        public SpellBookScreen(SpellBookController spellBookController)
        {
            _spellBookController = spellBookController;
        }

        public Panel Build()
        {
            DebugLogger.Log();
            var pnl = ScreenHelpers.MakeScreenPanel();
            ScreenHelpers.AddTitle(pnl, "✨  SPELL BOOK", 20);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 120), Size = new Size(1920, 4) };
            pnl.Controls.Add(sep);

            _pnlList = new Panel
            {
                Location = new Point(40, 130),
                Size = new Size(1800, 800),
                BackColor = Color.Transparent,
                AutoScroll = true,
            };
            pnl.Controls.Add(_pnlList);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 70, BackColor = Color.Transparent };
            pnl.Controls.Add(footer);

            var btnDone = UITheme.MakeActionButton("← Done", 40, 12, 140, 40,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnDone.Click += (s, e) => OnBack?.Invoke();
            footer.Controls.Add(btnDone);

            return pnl;
        }

        public void Show(GameRun run, List<Spell> allSpells, ProfileStateDto profile)
        {
            Refresh(run, allSpells, profile);
        }

        private void Refresh(GameRun run, List<Spell> allSpells, ProfileStateDto profile)
        {
            DebugLogger.Log();
            UiFit.ClearAndDispose(_pnlList);
            if (run == null) return;

            var loadout = run.Player.EquippedSpells ?? new List<Spell>();
            var levelAvailable = allSpells
                .Where(s => s.SpellClass == run.Player.ClassType && s.UnlockLevel <= run.Player.Level)
                .OrderBy(s => s.UnlockLevel)
                .ThenBy(s => s.SpellName)
                .ToList();

            var purchased = levelAvailable
                .Where(s => SaveSystem.IsSpellUsableForPlayer(s, run.Player, profile))
                .Concat(TalentSpells.Owned(run.Player))   // spells your talents give you
                .ToList();
            var forSale = levelAvailable
                .Where(s => !SaveSystem.IsSpellUsableForPlayer(s, run.Player, profile))
                .ToList();

            int y = 0;

            ScreenHelpers.Add(_pnlList, $"Current Loadout ({loadout.Count}/6): reorder with ↑/↓",
                0, y, 900, 28, new Font("Segoe UI", 12f, FontStyle.Italic), UITheme.COL_GOLD);
            y += 28;

            if (loadout.Count == 0)
            {
                ScreenHelpers.Add(_pnlList, "No spells equipped.", 0, y, 700, 22,
                    new Font("Segoe UI", 9.5f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
                y += 30;
            }
            else
            {
                for (int i = 0; i < loadout.Count; i++)
                    AddLoadoutRow(_pnlList, ref y, run, profile, allSpells, loadout, i);
            }

            y += 10;
            ScreenHelpers.Add(_pnlList, "Owned Spells: Equip/Remove while resting",
                0, y, 900, 30, new Font("Segoe UI", 12f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
            y += 30;

            foreach (var spell in purchased)
            {
                bool isEquipped = loadout.Contains(spell);
                AddAvailableSpellRow(_pnlList, ref y, run, profile, allSpells, spell, isEquipped);
            }

            if (purchased.Count == 0)
            {
                ScreenHelpers.Add(_pnlList, "No spells owned yet.", 0, y, 600, 28,
                    new Font("Segoe UI", 12f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
                y += 30;
            }

            if (forSale.Count > 0)
            {
                y += 10;
                ScreenHelpers.Add(_pnlList, "Available to Purchase:",
                    0, y, 900, 30, new Font("Segoe UI", 12f, FontStyle.Italic), UITheme.COL_GOLD);
                y += 30;

                foreach (var spell in forSale)
                    AddPurchasableSpellRow(_pnlList, ref y, run, profile, allSpells, spell);
            }
        }

        private void AddLoadoutRow(Panel parent, ref int y, GameRun run, ProfileStateDto profile, List<Spell> allSpells, List<Spell> loadout, int index)
        {
            DebugLogger.Log();
            var spell = loadout[index];
            var row = new Panel
            {
                Location = new Point(0, y),
                Size = new Size(RowW, RowH),
                BackColor = Color.FromArgb(20, 40, 20),
            };

            row.Controls.Add(new Label
            {
                Text = $"{index + 1}. {spell.SpellName} (Lv {spell.UnlockLevel})",
                Location = new Point(4, 10),
                Size = new Size(500, 30),
                Font = new Font("Segoe UI", 12f),
                ForeColor = UITheme.COL_HP_GREEN,
                BackColor = Color.Transparent,
            });

            var btnUp = UITheme.MakeActionButton("↑", RowButtonX, BtnY, ArrowBtnW, ArrowBtnH,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnUp.Enabled = index > 0;
            btnUp.Click += (s, e) =>
            {
                _spellBookController.MoveSpellUp(run.Player, index);
                Refresh(run, allSpells, profile);
            };
            row.Controls.Add(btnUp);

            var btnDown = UITheme.MakeActionButton("↓", RowButtonX + ArrowBtnW + BtnGap, BtnY, ArrowBtnW, ArrowBtnH,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnDown.Enabled = index < loadout.Count - 1;
            btnDown.Click += (s, e) =>
            {
                _spellBookController.MoveSpellDown(run.Player, index);
                Refresh(run, allSpells, profile);
            };
            row.Controls.Add(btnDown);

            bool canRemove = loadout.Count > 2;
            var sp = spell;
            var btnRemove = UITheme.MakeActionButton("Remove",
                RowButtonX + (ArrowBtnW * 2) + (BtnGap * 2), BtnY, ActionBtnW, ActionBtnH,
                canRemove ? UITheme.COL_RED_LIGHT : UITheme.COL_TEXT_DIM, UITheme.COL_PANEL2);
            btnRemove.Enabled = canRemove;
            btnRemove.Click += (s, e) =>
            {
                _spellBookController.RemoveSpell(run.Player, sp);
                Refresh(run, allSpells, profile);
            };
            row.Controls.Add(btnRemove);

            parent.Controls.Add(row);
            y += RowH + RowGap;
        }

        private void AddAvailableSpellRow(Panel parent, ref int y, GameRun run, ProfileStateDto profile, List<Spell> allSpells, Spell spell, bool isEquipped)
        {
            DebugLogger.Log();
            var row = new Panel
            {
                Location = new Point(0, y),
                Size = new Size(RowW, RowH),
                BackColor = isEquipped ? Color.FromArgb(20, 40, 20) : Color.Transparent,
            };

            string dmg = spell.Damage.HasValue && spell.Damage > 0 ? $"  [{spell.Damage} dmg]" : "";
            string heal = spell.HealAmount.HasValue && spell.HealAmount > 0 ? $"  [+{spell.HealAmount} HP]" : "";
            string cc = !string.IsNullOrEmpty(spell.CrowdControlEffect) ? $"  [{spell.CrowdControlEffect}]" : "";

            row.Controls.Add(new Label
            {
                Text = (isEquipped ? "✓ " : "  ") + spell.SpellName + $" (Lv {spell.UnlockLevel})" + dmg + heal + cc + $"  CD:{spell.Cooldown} rounds",
                Location = new Point(4, 10),
                Size = new Size(700, 30),
                Font = new Font("Segoe UI", 12f),
                ForeColor = isEquipped ? UITheme.COL_HP_GREEN : UITheme.COL_TEXT,
                BackColor = Color.Transparent,
            });

            var currentLoadout = run.Player.EquippedSpells ?? new List<Spell>();
            bool wouldRemove = isEquipped;
            bool canAct = !wouldRemove || currentLoadout.Count > 2;
            var sp = spell;
            var btnToggle = UITheme.MakeActionButton(isEquipped ? "Remove" : "Equip",
                RowButtonX + (ArrowBtnW * 2) + (BtnGap * 2), BtnY, ActionBtnW, ActionBtnH,
                canAct ? (isEquipped ? UITheme.COL_RED_LIGHT : UITheme.COL_HP_GREEN) : UITheme.COL_TEXT_DIM,
                UITheme.COL_PANEL2);
            btnToggle.Enabled = canAct;
            btnToggle.Click += (s, e) =>
            {
                _spellBookController.ToggleSpell(run.Player, sp);
                Refresh(run, allSpells, profile);
            };
            row.Controls.Add(btnToggle);

            parent.Controls.Add(row);
            y += RowH + RowGap;
        }

        private void AddPurchasableSpellRow(Panel parent, ref int y, GameRun run, ProfileStateDto profile, List<Spell> allSpells, Spell spell)
        {
            DebugLogger.Log();
            int cost = SaveSystem.GetSpellPurchaseCost(spell);

            var row = new Panel
            {
                Location = new Point(0, y),
                Size = new Size(RowW, RowH),
                BackColor = Color.FromArgb(38, 29, 20),
            };

            string dmg = spell.Damage.HasValue && spell.Damage > 0 ? $"  [{spell.Damage} dmg]" : "";
            string heal = spell.HealAmount.HasValue && spell.HealAmount > 0 ? $"  [+{spell.HealAmount} HP]" : "";
            string cc = !string.IsNullOrEmpty(spell.CrowdControlEffect) ? $"  [{spell.CrowdControlEffect}]" : "";

            row.Controls.Add(new Label
            {
                Text = $"  {spell.SpellName} (Lv {spell.UnlockLevel})" + dmg + heal + cc + $"  CD:{spell.Cooldown} rounds  — {cost}g",
                Location = new Point(4, 10),
                Size = new Size(700, 30),
                Font = new Font("Segoe UI", 12f),
                ForeColor = UITheme.COL_GOLD,
                BackColor = Color.Transparent,
            });

            bool canAfford = run.Player.GoldCoins >= cost;
            var sp = spell;
            var btnBuy = UITheme.MakeActionButton($"Buy ({cost}g)",
                RowButtonX + (ArrowBtnW * 2) + (BtnGap * 2), BtnY, ActionBtnW + 20, ActionBtnH,
                canAfford ? UITheme.COL_MANA_BLUE : UITheme.COL_TEXT_DIM, UITheme.COL_PANEL2);
            btnBuy.Enabled = canAfford;
            btnBuy.Click += (s, e) =>
            {
                var result = _spellBookController.TryPurchaseSpell(run.Player, profile, sp);
                if (result.Success)
                {
                    if (AudioManager.IsInitialized)
                        AudioManager.Instance.PlaySound(SoundRole.PurchaseItem);
                    Refresh(run, allSpells, profile);
                    OnSpellPurchased?.Invoke(result.SpellName ?? sp.SpellName);
                }
            };
            row.Controls.Add(btnBuy);

            parent.Controls.Add(row);
            y += RowH + RowGap;
        }
    }
}
