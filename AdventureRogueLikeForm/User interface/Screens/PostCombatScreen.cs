using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// Displays the post-combat results screen: XP, gold, level-ups, and loot drops.
    /// </summary>
    internal class PostCombatScreen
    {
        /// <summary>Fired when the player clicks Continue to return to the main menu.</summary>
        public event Action? OnContinue;

        private Panel _pnlContent = null!;
        private readonly ToolTip _itemTooltip = new ToolTip { ShowAlways = true, AutoPopDelay = 8000, InitialDelay = 300, ReshowDelay = 100 };

        public Panel Build()
        {
            DebugLogger.Log();
            var pnl = ScreenHelpers.MakeScreenPanel();
            ScreenHelpers.AddTitle(pnl, "⚔  VICTORY!", 20);

            _pnlContent = new Panel
            {
                Location = new Point(100, 100),
                Size = new Size(1300, 750),
                BackColor = Color.Transparent,
                AutoScroll = true,
            };
            pnl.Controls.Add(_pnlContent);

            var btnContinue = UITheme.MakeActionButton("Continue →", 900, 540, 200, 60,
                UITheme.COL_GOLD, UITheme.COL_PANEL2);
            btnContinue.Click += (s, e) => OnContinue?.Invoke();
            btnContinue.Dock = DockStyle.Bottom;
            pnl.Controls.Add(btnContinue);

            return pnl;
        }

        public void Show(GameRun run, List<Spell> allSpells, Enemy enemy, LootResult loot, int levelBefore, int levelAfter, string combatLogRtf = "")
        {
            DebugLogger.Log();
            _pnlContent.Controls.Clear();

            int y = 0;
            int panelWidth = _pnlContent.Width > 0 ? _pnlContent.Width - 20 : 1920;

            ScreenHelpers.Add(_pnlContent, $"{enemy.Name} has been defeated!", 0, y, panelWidth, 40,
                new Font("Segoe UI", 18f, FontStyle.Bold), UITheme.COL_GOLD_LIGHT);
            y += 48;

            ScreenHelpers.Add(_pnlContent, $"XP gained:  +{loot.XPGained}", 0, y, panelWidth, 40,
                new Font("Segoe UI", 16f), UITheme.COL_HP_GREEN);
            y += 48;

            ScreenHelpers.Add(_pnlContent, $"Gold gained:  +{loot.GoldGained}", 0, y, panelWidth, 40,
                new Font("Segoe UI", 16f), UITheme.COL_GOLD);
            y += 48;

            bool atCap = run.Player.MaxLevel > 0 && run.Player.Level >= run.Player.MaxLevel;
            string xpStr = atCap ? "MAX LEVEL" : $"{run.Player.XP}/{run.Player.XPToNextLevel} XP";
            ScreenHelpers.Add(_pnlContent, $"Level: {run.Player.Level}  ({xpStr})", 0, y, panelWidth, 40,
                new Font("Segoe UI", 16f), UITheme.COL_TEXT_DIM);
            y += 48;

            // ── LEVEL UP ──────────────────────────────────────────────────
            if (levelAfter > levelBefore)
            {
                if (AudioManager.IsInitialized)
                    AudioManager.Instance.PlayMusic(SoundRole.PlayerLevelUpSong);
                int levelsGained = levelAfter - levelBefore;
                y += 8;

                ScreenHelpers.Add(_pnlContent,
                    levelsGained == 1
                        ? $"🎉  LEVEL UP!  You are now Level {levelAfter}!"
                        : $"🎉  LEVEL UP x{levelsGained}!  You are now Level {levelAfter}!",
                    0, y, panelWidth, 48,
                    new Font("Segoe UI", 20f, FontStyle.Bold), UITheme.COL_GOLD);
                y += 56;

                ScreenHelpers.Add(_pnlContent,
                    levelsGained == 1 ? "+1 Talent Point" : $"+{levelsGained} Talent Points",
                    20, y, panelWidth - 20, 32,
                    new Font("Segoe UI", 14f, FontStyle.Bold), UITheme.COL_GOLD_LIGHT);
                y += 36;

                var gt = run.Player.GrowthTemplate;
                if (gt != null)
                {
                    ScreenHelpers.Add(_pnlContent, "Stat gains per level:", 20, y, panelWidth - 20, 32,
                        new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_TEXT);
                    y += 32;

                    var statGains = new List<string>();
                    if (gt.Hp > 0)          statGains.Add($"+{gt.Hp * levelsGained} HP");
                    if (gt.Mana > 0)        statGains.Add($"+{gt.Mana * levelsGained} {run.Player.ResourceName}");
                    if (gt.Armor > 0)       statGains.Add($"+{gt.Armor * levelsGained} Armor");
                    if (gt.Strength > 0)    statGains.Add($"+{gt.Strength * levelsGained} Strength");
                    if (gt.Intellect > 0)   statGains.Add($"+{gt.Intellect * levelsGained} Intellect");
                    if (gt.Dexterity > 0)   statGains.Add($"+{gt.Dexterity * levelsGained} Dexterity");
                    if (gt.Block > 0)       statGains.Add($"+{gt.Block * levelsGained} Block");
                    if (gt.Haste > 0)       statGains.Add($"+{gt.Haste * levelsGained} Haste");
                    if (gt.Dodge > 0)       statGains.Add($"+{gt.Dodge * levelsGained} Dodge Rating");
                    if (gt.Crit > 0)        statGains.Add($"+{gt.Crit * levelsGained} Crit Rating");
                    if (gt.Versatility > 0) statGains.Add($"+{gt.Versatility * levelsGained} Versatility");
                    if (gt.Mastery > 0)     statGains.Add($"+{gt.Mastery * levelsGained} Mastery Rating");

                    ScreenHelpers.Add(_pnlContent, string.Join("   ", statGains), 40, y, panelWidth - 40, 32,
                        new Font("Segoe UI", 12f), UITheme.COL_HP_GREEN);
                    y += 36;
                }

                if (allSpells != null)
                {
                    var newSpells = allSpells
                        .Where(s => s.SpellClass == run.Player.ClassType
                                 && s.UnlockLevel > levelBefore
                                 && s.UnlockLevel <= levelAfter)
                        .OrderBy(s => s.UnlockLevel)
                        .ThenBy(s => s.SpellName)
                        .ToList();

                    if (newSpells.Count > 0)
                    {
                        ScreenHelpers.Add(_pnlContent, "Spells now available to purchase:", 20, y, panelWidth - 20, 32,
                            new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_TEXT);
                        y += 32;

                        foreach (var spell in newSpells)
                        {
                            int cost = SaveSystem.GetSpellPurchaseCost(spell);
                            ScreenHelpers.Add(_pnlContent,
                                $"📖  {spell.SpellName}  (Lv {spell.UnlockLevel}) — {cost}g  [visit Spellbook to learn]",
                                40, y, panelWidth - 40, 32,
                                new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_GOLD);
                            y += 36;
                        }
                    }
                }
                y += 8;
            }

            // ── LOOT ──────────────────────────────────────────────────────
            if (loot.HasItems)
            {
                ScreenHelpers.Add(_pnlContent, "Items dropped:", 0, y, panelWidth, 40,
                    new Font("Segoe UI", 16f, FontStyle.Bold), UITheme.COL_TEXT);
                y += 48;

                foreach (var item in loot.DroppedItems)
                {
                    var lbl = new Label
                    {
                        Text      = $"  ·  {item.ItemName}  [{item.Rarity}]  ({item.Slot})  Lv{item.LevelRequired}",
                        Location  = new Point(0, y),
                        Size      = new Size(panelWidth, 40),
                        Font      = new Font("Segoe UI", 16f),
                        ForeColor = UITheme.RarityColor(item.Rarity),
                        BackColor = Color.Transparent,
                        Cursor    = Cursors.Default,
                        AutoSize  = false,
                        TextAlign = ContentAlignment.MiddleLeft,
                    };
                    string tipText = ScreenHelpers.BuildItemTooltipText(item);
                    lbl.MouseEnter += (s, e) => { UIAudioHelper.PlayTooltipSound(); _itemTooltip.Show(tipText, lbl, 0, lbl.Height); };
                    lbl.MouseLeave += (s, e) => _itemTooltip.Hide(lbl);
                    _pnlContent.Controls.Add(lbl);
                    y += 48;
                }
            }
            else
            {
                ScreenHelpers.Add(_pnlContent, "No items dropped.", 0, y, panelWidth, 40,
                    new Font("Segoe UI", 14f, FontStyle.Italic), UITheme.COL_TEXT_DIM);
                y += 48;
            }

            // ── COMBAT LOG TOGGLE ──────────────────────────────────────────
            if (!string.IsNullOrEmpty(combatLogRtf))
            {
                y += 24;

                var sepLog = new Panel
                {
                    Location  = new Point(0, y),
                    Size      = new Size(panelWidth, 1),
                    BackColor = UITheme.COL_BORDER,
                };
                _pnlContent.Controls.Add(sepLog);
                y += 12;

                var rtbCombatLog = new RichTextBox
                {
                    Location    = new Point(0, y + 44),
                    Size        = new Size(panelWidth, 350),
                    ReadOnly    = true,
                    ScrollBars  = RichTextBoxScrollBars.Vertical,
                    BackColor   = UITheme.COL_PANEL2,
                    ForeColor   = UITheme.COL_TEXT,
                    BorderStyle = BorderStyle.FixedSingle,
                    Visible     = false,
                };
                try { rtbCombatLog.Rtf = combatLogRtf; }
                catch { rtbCombatLog.Text = "(Combat log unavailable)"; }

                var btnToggleLog = new Button
                {
                    Text      = "▶  Show Combat Log",
                    Location  = new Point(0, y),
                    Size      = new Size(280, 36),
                    Font      = new Font("Segoe UI", 11f),
                    ForeColor = UITheme.COL_TEXT_DIM,
                    BackColor = UITheme.COL_PANEL2,
                    FlatStyle = FlatStyle.Flat,
                    Cursor    = Cursors.Hand,
                };
                btnToggleLog.FlatAppearance.BorderColor = UITheme.COL_BORDER;
                btnToggleLog.Click += (s, e) =>
                {
                    rtbCombatLog.Visible = !rtbCombatLog.Visible;
                    btnToggleLog.Text = rtbCombatLog.Visible ? "▼  Hide Combat Log" : "▶  Show Combat Log";
                };

                _pnlContent.Controls.Add(btnToggleLog);
                _pnlContent.Controls.Add(rtbCombatLog);
            }
        }
    }
}
