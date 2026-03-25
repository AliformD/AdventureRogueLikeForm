using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using AdventureRogueLikeForm.Logic;

namespace AdventureRogueLikeForm.Screens
{
    /// <summary>
    /// Three-slot save file management screen.
    /// Handles loading, deleting, and starting new games in slots.
    /// </summary>
    internal class SaveSlotScreen
    {
        /// <summary>Fired when the player wants to load a slot. Carries the loaded run and profile.</summary>
        public event Action<int, GameRun, ProfileStateDto>? OnSlotLoaded;

        /// <summary>Fired when the player wants to start a new game in a slot. Carries the slot number.</summary>
        public event Action<int>? OnNewGameInSlot;

        /// <summary>Fired when a slot is deleted. Carries the slot number and whether it was the active slot.</summary>
        public event Action<int, bool>? OnSlotDeleted;

        /// <summary>Fired when the back button is pressed.</summary>
        public event Action? OnBack;

        private readonly Func<int, string> _getSlotPath;
        private readonly List<Spell> _allSpells;
        private Label _lblContext = null!;
        private (Panel card, Label info, Button load, Button delete)[] _slotCards = null!;
        private bool _forNewGame;
        private int _activeSaveSlot;
        private int _screenWidth;

        public SaveSlotScreen(Func<int, string> getSlotPath, List<Spell> allSpells)
        {
            _getSlotPath = getSlotPath;
            _allSpells = allSpells;
        }

        public Panel Build(int screenWidth)
        {
            DebugLogger.Log();
            _screenWidth = screenWidth;
            var pnl = ScreenHelpers.MakeScreenPanel();
            ScreenHelpers.AddTitle(pnl, "💾  SAVE SLOTS", 20);

            var sep = new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 120), Size = new Size(screenWidth, 4) };
            pnl.Controls.Add(sep);

            _lblContext = UITheme.MakeLabel("Select a slot to load your run.",
                160, 140, screenWidth - 320, 40,
                new Font("Segoe UI", 14f, FontStyle.Italic),
                UITheme.COL_TEXT_DIM, ContentAlignment.MiddleCenter);
            pnl.Controls.Add(_lblContext);

            var btnBack = UITheme.MakeActionButton("← Back", 40, 80, 140, 40,
                UITheme.COL_TEXT_DIM, UITheme.COL_PANEL2);
            btnBack.Click += (s, e) => OnBack?.Invoke();
            pnl.Controls.Add(btnBack);

            int cardW = 560, cardH = 280, cardGap = 50;
            int totalW = cardW * 3 + cardGap * 2;
            int startX = (screenWidth - totalW) / 2;
            int cardY = 220;

            _slotCards = new (Panel, Label, Button, Button)[3];

            for (int i = 0; i < 3; i++)
            {
                int slotNum = i + 1;
                int cardX = startX + i * (cardW + cardGap);

                var card = new Panel
                {
                    Location = new Point(cardX, cardY),
                    Size = new Size(cardW, cardH),
                    BackColor = UITheme.COL_PANEL2,
                };
                pnl.Controls.Add(card);

                card.Controls.Add(UITheme.MakeLabel($"SAVE SLOT {slotNum}", 10, 10, cardW - 20, 30,
                    new Font("Segoe UI", 13f, FontStyle.Bold), UITheme.COL_GOLD, ContentAlignment.MiddleCenter));

                card.Controls.Add(new Panel { BackColor = UITheme.COL_BORDER, Location = new Point(0, 46), Size = new Size(cardW, 2) });

                var lblInfo = UITheme.MakeLabel("Empty", 10, 58, cardW - 20, 130,
                    new Font("Segoe UI", 11f), UITheme.COL_TEXT_DIM, ContentAlignment.MiddleCenter);
                card.Controls.Add(lblInfo);

                int capturedSlot = slotNum;
                var btnLoad = UITheme.MakeActionButton("▶  Load", 20, 210, (cardW / 2) - 30, 44,
                    UITheme.COL_HP_GREEN, UITheme.COL_PANEL2);
                btnLoad.Click += (s, e) =>
                {
                    if (_forNewGame) StartNewGameInSlot(capturedSlot);
                    else LoadSlot(capturedSlot);
                };
                card.Controls.Add(btnLoad);

                var btnDelete = UITheme.MakeActionButton("🗑  Delete", (cardW / 2) + 10, 210, (cardW / 2) - 30, 44,
                    UITheme.COL_RED_LIGHT, UITheme.COL_PANEL2);
                btnDelete.Click += (s, e) => DeleteSlot(capturedSlot);
                card.Controls.Add(btnDelete);

                _slotCards[i] = (card, lblInfo, btnLoad, btnDelete);
            }

            return pnl;
        }

        public void Show(bool forNewGame, int activeSaveSlot)
        {
            _forNewGame = forNewGame;
            _activeSaveSlot = activeSaveSlot;
            Refresh();
        }

        private void Refresh()
        {
            DebugLogger.Log();
            if (_slotCards == null) return;

            bool allFull = Enumerable.Range(1, 3).All(i => SaveSystem.GetSlotInfo(_getSlotPath(i)).HasSave);

            if (_forNewGame)
            {
                _lblContext.Text = allFull
                    ? "All slots are full. Delete a save slot to start a new game, or go back to cancel."
                    : "Choose an empty slot for your new run, or overwrite an existing one.";
                _lblContext.ForeColor = allFull ? UITheme.COL_RED_LIGHT : UITheme.COL_TEXT_DIM;
            }
            else
            {
                _lblContext.Text = "Select a slot to load your run.";
                _lblContext.ForeColor = UITheme.COL_TEXT_DIM;
            }

            for (int i = 0; i < 3; i++)
            {
                int slotNum = i + 1;
                var (card, lblInfo, btnLoad, btnDelete) = _slotCards[i];
                var info = SaveSystem.GetSlotInfo(_getSlotPath(slotNum));

                if (info.HasSave)
                {
                    string progress = info.WorldBossesDefeated >= 3
                        ? "Final boss cleared!"
                        : $"World Boss {info.WorldBossesDefeated}/3 defeated";
                    lblInfo.Text = $"{info.CharacterName}  ·  {info.ClassName}\n" +
                                   $"Level {info.Level}  ·  {progress}\n" +
                                   $"Last saved: {info.LastSaved.ToLocalTime():MMM d, yyyy h:mm tt}";
                    lblInfo.ForeColor = UITheme.COL_TEXT;

                    btnLoad.Visible = true;
                    btnLoad.Text = _forNewGame ? "▶  Start Here" : "▶  Load";
                    btnLoad.ForeColor = _forNewGame ? UITheme.COL_GOLD : UITheme.COL_HP_GREEN;
                    btnLoad.FlatAppearance.BorderColor = _forNewGame ? UITheme.COL_GOLD : UITheme.COL_HP_GREEN;
                    btnDelete.Visible = true;
                    card.Tag = "occupied";
                }
                else
                {
                    lblInfo.Text = "— Empty —";
                    lblInfo.ForeColor = UITheme.COL_TEXT_DIM;
                    btnLoad.Visible = _forNewGame;
                    btnLoad.Text = "▶  Start Here";
                    btnLoad.ForeColor = UITheme.COL_HP_GREEN;
                    btnLoad.FlatAppearance.BorderColor = UITheme.COL_HP_GREEN;
                    btnDelete.Visible = false;
                    card.Tag = "empty";
                }

                card.Paint -= OnSlotCardPaint;
                card.Tag = (info.HasSave ? "occupied" : "empty") + (slotNum == _activeSaveSlot ? ":active" : "");
                card.Paint += OnSlotCardPaint;
                card.Invalidate();
            }
        }

        private void LoadSlot(int slot)
        {
            DebugLogger.Log();
            try
            {
                var loaded = SaveSystem.LoadFromFile(_getSlotPath(slot), _allSpells);

                if (loaded.Run == null)
                {
                    MessageBox.Show("No run data found in that slot.", "Load Game",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                OnSlotLoaded?.Invoke(slot, loaded.Run, loaded.Profile);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to load game.\n\n{ex.Message}", "Load Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void StartNewGameInSlot(int slot)
        {
            var info = SaveSystem.GetSlotInfo(_getSlotPath(slot));
            if (info.HasSave)
            {
                var result = MessageBox.Show(
                    $"Slot {slot} already has a save ({info.CharacterName}, Lv.{info.Level} {info.ClassName}).\n\nOverwrite it with a new game?",
                    "Overwrite Save?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (result != DialogResult.Yes) return;
            }
            OnNewGameInSlot?.Invoke(slot);
        }

        private void DeleteSlot(int slot)
        {
            var info = SaveSystem.GetSlotInfo(_getSlotPath(slot));
            string desc = info.HasSave
                ? $"{info.CharacterName} (Lv.{info.Level} {info.ClassName})"
                : $"Slot {slot}";

            var result = MessageBox.Show(
                $"Delete save slot {slot} — {desc}?\n\nThis cannot be undone.",
                "Delete Save", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result != DialogResult.Yes) return;

            string path = _getSlotPath(slot);
            if (File.Exists(path)) File.Delete(path);

            bool wasActive = (_activeSaveSlot == slot);
            if (wasActive) _activeSaveSlot = 0;

            OnSlotDeleted?.Invoke(slot, wasActive);
            Refresh();

            if (_forNewGame)
            {
                var freed = MessageBox.Show(
                    $"Slot {slot} deleted. Start a new game in this slot?",
                    "Start New Game?", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (freed == DialogResult.Yes)
                    StartNewGameInSlot(slot);
            }
        }

        private static void OnSlotCardPaint(object? sender, PaintEventArgs e)
        {
            if (sender is not Panel card) return;
            string tag = card.Tag as string ?? "";
            Color borderColor = tag.Contains(":active") ? UITheme.COL_HP_GREEN
                              : tag.StartsWith("occupied") ? UITheme.COL_GOLD
                              : UITheme.COL_BORDER;
            using var pen = new Pen(borderColor, 2);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        }
    }
}
